using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

/// <summary>Owns normal temple rounds. Training and FerryRace own their own clocks.</summary>
public partial class MatchManager
{
    private GameObject waitingRoom;
    private bool deployed, paused;
    private float previousScale;
    private static int rematchIndex = -1;
    public bool Finished { get; private set; }
    public float Countdown { get; private set; }
    public PointOwner Winner { get; private set; }
    public int BlueKills { get; private set; }
    public int RedKills { get; private set; }
    public string FinalScore { get; private set; }

    private void OnEnable() => CapturePoint.Secured += FinishRound;
    private void OnDisable()
    {
        CapturePoint.Secured -= FinishRound;
        ResumeClock();
    }

    private bool ValidSpawns()
    {
        if (teamASpawns.Length > 0 && teamBSpawns.Length > 0) return true;
        Debug.LogError("Each team needs at least one OlympusSpawnPoint.", this);
        return false;
    }

    public bool InputLocked => Countdown > 0f || Finished;

    private void DeployBots()
    {
        if (deployed || !ValidSpawns()) return;
        deployed = true;
        SetupAIs();
    }

    private void BeginMapTraining()
    {
        if (!ValidSpawns()) throw new System.InvalidOperationException("Missing team spawn.");
        var point = FindFirstObjectByType<CapturePoint>();
        var objective = SquadSession.Current.map == "styx" ? GameObject.FindWithTag("Objective")
            : point ? point.gameObject : null;
        if (!objective) throw new System.InvalidOperationException("No objective to train on.");
        TrainingArena.FromScene(this, objective.transform);
    }

    private void PauseRound(float duration)
    {
        if (!paused) previousScale = Time.timeScale;
        paused = true;
        Time.timeScale = 0f;
        Countdown = duration;
        if (duration > 0f) StartCoroutine(CountIn());
    }

    private IEnumerator CountIn()
    {
        while (Countdown > 0f)
        {
            yield return null;
            Countdown = Mathf.Max(0, Countdown - Time.unscaledDeltaTime);
        }
        if (!Finished) ResumeClock();
    }

    private void ResumeClock()
    {
        if (paused) Time.timeScale = previousScale;
        paused = false;
    }

    public static void NotifyElimination(GameObject victim, GameObject killer)
    {
        if (!killer || !killer.TryGetComponent<TeamMember>(out var member) ||
            member.Arena || !member.IsEnemy(victim)) return;
        MatchManager match = victim.TryGetComponent<PlayerHealth>(out var human) ? human.matchManager :
            victim.TryGetComponent<EnemyHealth>(out var bot) ? bot.matchManager : null;
        if (!match || match.Finished) return;
        if (member.team == Team.TeamA) match.BlueKills++; else match.RedKills++;
    }

    private void FinishRound(CapturePoint point, PointOwner winner)
    {
        if (Finished || point.gameObject.scene != gameObject.scene || SquadSession.Current.World) return;
        Finished = true;
        Winner = winner;
        FinalScore = $"{point.teamAScore:0}    /    {point.teamBScore:0}";
        StopAllCoroutines();
        PauseRound(0);
        foreach (var actor in FindObjectsByType<TeamMember>(FindObjectsSortMode.None))
        {
            if (actor.TryGetComponent<AbilityManager>(out var abilities)) abilities.enabled = false;
            if (actor.TryGetComponent<PlayerController>(out var player)) player.enabled = false;
            if (actor.GetComponentInChildren<MouseLook>() is MouseLook look) look.enabled = false;
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Rematch()
    {
        var heroes = characterDatabase.GetAllHeroes();
        for (int i = 0; i < heroes.Count; i++)
            if (heroes[i] == _savedPlayerHero) rematchIndex = i;
        Reload();
    }

    public void ReturnToSelection() { rematchIndex = -1; Reload(); }

    private void Reload()
    {
        ResumeClock();
        SceneManager.LoadScene(gameObject.scene.path, LoadSceneMode.Single);
    }
}
