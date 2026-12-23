
using System.Collections;
using System.Collections.Generic;
using Unity.InferenceEngine;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using Random = UnityEngine.Random;

/// <summary>
/// One training cell with a configurable roster
/// and the bounds they fight in.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class TrainingArena : MonoBehaviour
{
    [Header("Training Match")]
    [SerializeField] private TrainingMatchManager matchManager;

    public TrainingMatchManager MatchManager => matchManager;

    [Header("Spawned by the arena as scene roots")]
    public RLEnemyCombatAgent agentPrefab;
    public RLEnemyCombatAgent opponentPrefab;

    [Header("Objects in the scene")]
    public RLEnemyCombatAgent agent;
    public RLEnemyCombatAgent opponent;

    [Header("Optional")]
    [Tooltip("Defaults to the arena centre; used as the agent's fallback objective.")]
    [SerializeField] private Transform objective;

    public CharacterDatabase characterDatabase;
    public int heroIndex = -1;

    [Header("Bounds (local space, metres, measured inside the walls)")]
    public Vector2 halfExtents = new Vector2(14f, 14f);
    public float spawnMargin = 2f;
    public Vector2 spawnDistanceRange = new Vector2(6f, 18f);

    private GameObject _spawnHolder;
    private readonly List<RLEnemyCombatAgent> members = new();
    private readonly List<GameObject> spawned = new();
    private readonly List<GameObject> obstacles = new();
    private readonly List<BaseProjectile> projectiles = new();
    private MatchManager world;
    private SquadSession settings;
    private int pairIndex;
    private string benchmarkFile;
    private float previousTimeScale;
    private int spawnAnchor;
    private Vector3 initialObjective;
    public Transform Objective => objective ? objective : transform;
    public IReadOnlyList<RLEnemyCombatAgent> Members => members;
    public bool Contains(Transform t) => t && t.root.TryGetComponent<TeamMember>(out var member) && member.Arena == this;
    public void Track(BaseProjectile projectile) => projectiles.Add(projectile);

    public static void FromScene(MatchManager match, Transform point)
    {
        var root = new GameObject("Training | Live arena");
        root.SetActive(false);
        var arena = root.AddComponent<TrainingArena>();
        arena.world = match;
        arena.objective = point;
        arena.agentPrefab = arena.opponentPrefab = match.aiBotRootPrefab.GetComponent<RLEnemyCombatAgent>();
        arena.characterDatabase = match.characterDatabase;
        arena.matchManager = root.AddComponent<TrainingMatchManager>();
        if (point.TryGetComponent<CapturePoint>(out var cp)) cp.WorldTraining = arena;
        root.SetActive(true);
        if (SquadSession.Current.map == "styx")
        {
            var voyage = FindFirstObjectByType<OlympusDawn.Styx.StyxVoyage>();
            if (!voyage) throw new System.InvalidOperationException("Styx failed to initialise.");
            voyage.BindTraining(arena.matchManager);
        }
    }

    private void Awake()
    {
        settings = SquadSession.Current;
        if (settings.World != (world != null))
            throw new System.InvalidOperationException("Wrong scene for the selected training map.");
        if (!settings.ClaimCell()) { gameObject.SetActive(false); return; }
        if (settings.benchmark > 0)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 5f;
            benchmarkFile = Path.Combine(Application.persistentDataPath,
                $"OlympusBenchmark-{System.DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}.csv");
        }
        AbilityVfx.Suppressed = true;
        if (!matchManager) matchManager = GetComponent<TrainingMatchManager>();
        if (!matchManager) matchManager = gameObject.AddComponent<TrainingMatchManager>();
        initialObjective = Objective.position;
        for (int slot = 0; slot < settings.players; slot++)
        {
            var blue = Register(slot == 0 ? opponent : null, opponentPrefab, Team.TeamA, slot);
            var red = Register(slot == 0 ? agent : null, agentPrefab, Team.TeamB, slot);
            if (slot == 0) { opponent = blue; agent = red; }
        }
    }

    private RLEnemyCombatAgent Register(RLEnemyCombatAgent actor, RLEnemyCombatAgent prefab, Team side, int slot)
    {
        if (!actor)
        {
            if (!prefab) throw new System.InvalidOperationException("Missing enemy prefab in " + name);
            actor = SpawnDormant(prefab, transform.position, $"{name}_{side}_{slot}");
            spawned.Add(actor.gameObject);
        }
        var member = actor.GetComponent<TeamMember>();
        member.team = side;
        member.Arena = this;
        actor.SetArena(this);
        actor.GetComponent<EnemyHealth>().isTrainingDummy = true;
        var bp = actor.GetComponent<BehaviorParameters>();
        bp.TeamId = (int)side;
        if (settings.squad)
        {
            var id = settings.benchmark == 0 ? "SquadAgent" : side == Team.TeamB ? "SquadOpponent" : "SquadCandidate";
            var model = settings.benchmark > 0 ? Resources.Load<ModelAsset>(id) : null;
            if (settings.benchmark > 0 && !model) throw new System.InvalidOperationException("Missing Resources/" + id);
            bp.DeterministicInference = settings.benchmark > 0;
            actor.ConfigureSquad(model, id);
        }
        members.Add(actor);
        return actor;
    }

    private void Start()
    {
        if (!characterDatabase || characterDatabase.CharacterCount < 1)
            throw new System.InvalidOperationException("Missing hero roster.");
        PrepareLessonSpawn(settings.squad ? 3 : 0);
        foreach (var actor in members)
        {
            if (!PrepareSpawnOnNavMesh(actor))
                throw new System.InvalidOperationException("Invalid arena NavMesh " + name);
            actor.transform.SetParent(null, true);
        }
        if (_spawnHolder) Destroy(_spawnHolder);
        RerollHeroes();
    }

    private bool PrepareSpawnOnNavMesh(RLEnemyCombatAgent character)
    {
        if (character == null)
            return false;

        GetSpawnPose(
            character,
            out Vector3 position,
            out Quaternion rotation
        );

        NavMeshAgent navAgent = character.GetComponent<NavMeshAgent>();

        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = navAgent != null
                ? navAgent.agentTypeID
                : 0,

            areaMask = navAgent != null
                ? navAgent.areaMask
                : NavMesh.AllAreas
        };

        if (!NavMesh.SamplePosition(
            position,
            out NavMeshHit hit,
            5f,
            filter))
        {
            Debug.LogError(
                $"[{character.name}] Cannot spawn: " +
                $"No valid NavMesh found near {position}. " +
                "Check that the arena NavMesh is baked and registered.",
                character
            );

            return false;
        }

        character.transform.SetPositionAndRotation(
            hit.position,
            rotation
        );

        return true;
    }

    /// <summary>
    /// Instantiates under an inactive holder so the clone's
    /// Awake/OnEnable don't run until the arena has configured it.
    /// </summary>
    private RLEnemyCombatAgent SpawnDormant(
        RLEnemyCombatAgent prefab,
        Vector3 position,
        string objectName)
    {
        if (_spawnHolder == null)
        {
            _spawnHolder = new GameObject(name + "_SpawnHolder");
            _spawnHolder.SetActive(false);
        }

        RLEnemyCombatAgent instance = Instantiate(
            prefab,
            position,
            transform.rotation,
            _spawnHolder.transform
        );

        instance.name = objectName;

        return instance;
    }

    private void OnDestroy()
    {
        if (benchmarkFile != null) Time.timeScale = previousTimeScale;
        foreach (var actor in spawned) if (actor) Destroy(actor);
        if (_spawnHolder) Destroy(_spawnHolder);
    }

    public void ClearShots()
    {
        foreach (var shot in projectiles)
            if (shot) { shot.gameObject.SetActive(false); Destroy(shot.gameObject); }
        projectiles.Clear();
    }

    public void RerollHeroes()
    {
        int count = characterDatabase.CharacterCount;
        for (int i = 0; i < members.Count; i++)
        {
            var actor = members[i];
            int hero = heroIndex < 0 ? Random.Range(0, count) : (heroIndex + i) % count;
            if (settings.benchmark > 0)
                hero = (pairIndex / 2 + (i ^ (pairIndex % 2))) % count;
            actor.GetComponent<HeroManager>().LoadHero(characterDatabase.GetHeroAtIndex(hero));
            actor.ResyncAfterHeroChange();
        }
    }

    public bool CompleteTrial(Team? winner, float seconds, int a, int b)
    {
        if (settings.benchmark <= 0) return false;
        string file = benchmarkFile;
        if (pairIndex == 0) File.WriteAllText(file, "match,pair,candidateResult,seconds,candidateKills,opponentKills\n");
        string result = !winner.HasValue ? "draw" : winner.Value == Team.TeamA ? "win" : "loss";
        File.AppendAllText(file, System.FormattableString.Invariant($"{pairIndex},{pairIndex / 2},{result},{seconds:F2},{a},{b}\n"));
        if (++pairIndex < settings.benchmark) return false;
        Debug.Log("Benchmark saved to " + file);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
        return true;
    }

    private Vector3 _lessonOffset;

    /// <summary>Share a single mirrored spawn pair per match, including respawns.</summary>
    public void PrepareLessonSpawn(int lesson)
    {
        if (world) { spawnAnchor = Random.Range(0, 100); return; }
        var state = Random.state;
        if (settings.benchmark > 0) Random.InitState(settings.seed + pairIndex / 2);
        float low = Mathf.Max(2f, spawnDistanceRange.x);
        float gap = lesson == 1 ? Random.Range(low, Mathf.Max(low, spawnDistanceRange.y))
            : lesson == 2 ? Random.Range(20f, 38f) : Random.Range(44f, 84f);
        float limit = Mathf.Max(1f, Mathf.Min(halfExtents.x, halfExtents.y) - spawnMargin - 6f);
        _lessonOffset = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.right * Mathf.Min(gap * .5f, limit);
        if (settings.cover)
        {
            var side = Vector3.Cross(Vector3.up, _lessonOffset.normalized);
            Objective.position = initialObjective + transform.TransformDirection(side) * Random.Range(-3f, 3f);
            PlaceCover(side);
        }
        if (settings.benchmark > 0) Random.state = state;
    }

    private void PlaceCover(Vector3 side)
    {
        // Paired blocks leave a clear corridor at the point and clear spawn lanes.
        while (obstacles.Count < 8)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "Training cover";
            block.transform.SetParent(transform, false);
            block.layer = LayerMask.NameToLayer("Ground");
            var cut = block.AddComponent<NavMeshObstacle>();
            cut.shape = NavMeshObstacleShape.Box;
            cut.size = Vector3.one;
            cut.carving = true;
            cut.carveOnlyStationary = false;
            obstacles.Add(block);
        }
        for (int i = 0; i < 4; i++)
        {
            float along = (i < 2 ? .42f : .73f) * _lessonOffset.magnitude;
            float across = i % 2 == 0 ? Random.Range(2f, 5f) : -Random.Range(6f, 10f);
            float height = Random.value < .35f ? 1f : 3f;
            var centre = _lessonOffset.normalized * along + side * across;
            for (int j = 0; j < 2; j++)
            {
                var block = obstacles[i * 2 + j];
                bool clear = (centre - _lessonOffset).magnitude > 7f && centre.magnitude > 8f;
                block.SetActive(clear);
                var t = block.transform;
                t.localPosition = centre * (j == 0 ? 1 : -1) + Vector3.up * height * .5f;
                t.localScale = new Vector3(4, height, .8f);
                t.localRotation = Quaternion.LookRotation(_lessonOffset.normalized);
            }
        }
    }

    public void GetSpawnPose(RLEnemyCombatAgent actor, out Vector3 position, out Quaternion rotation)
    {
        int index = members.IndexOf(actor);
        int slot = index / 2;
        bool blue = index % 2 == 0;
        if (world)
        {
            var points = blue ? world.teamASpawns : world.teamBSpawns;
            var spawn = points[(spawnAnchor + slot) % points.Length].transform;
            position = spawn.position;
            rotation = spawn.rotation;
            return;
        }
        float lateral = (slot - (settings.players - 1) * .5f) * 2.3f;
        var side = Vector3.Cross(Vector3.up, _lessonOffset.normalized);
        var offset = _lessonOffset + side * lateral;
        if (settings.benchmark > 0 && pairIndex % 2 != 0) blue = !blue;
        position = transform.TransformPoint(blue ? -offset : offset);
        if (NavMesh.SamplePosition(position, out var hit, 4f, NavMesh.AllAreas)) position = hit.position;
        Vector3 toPoint = Objective.position - position;
        toPoint.y = 0;
        rotation = toPoint.sqrMagnitude > .001f ? Quaternion.LookRotation(toPoint) : transform.rotation;
    }

    public void ResetObjectiveState()
    {
        CapturePoint point = Objective != null
            ? Objective.GetComponent<CapturePoint>()
            : null;

        if (point != null)
            point.ResetForTraining();
    }

    public Vector3 ClampToBounds(Vector3 world)
    {
        if (this.world) return world;
        Vector3 local = transform.InverseTransformPoint(world);

        local.x = Mathf.Clamp(
            local.x,
            -halfExtents.x,
            halfExtents.x
        );

        local.z = Mathf.Clamp(
            local.z,
            -halfExtents.y,
            halfExtents.y
        );

        return transform.TransformPoint(local);
    }

}
