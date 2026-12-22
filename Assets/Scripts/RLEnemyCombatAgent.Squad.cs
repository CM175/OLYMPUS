using UnityEngine;
using UnityEngine.AI;
using Unity.InferenceEngine;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;

/// <summary>Optional policy contract configured on dormant prefabs, before Agent.OnEnable.</summary>
public partial class RLEnemyCombatAgent
{
    public const int SquadSize = 89 + 2 * CandidateFeatures + 20 + 4 + 4 + 4 + 3 + 3 + 6;
    private static readonly int[] SquadBranches = { 5, 6, 9, 5, 5, 5 };
    private bool squad;
    private Transform firepoint, ally;
    private float firePitch, allyHealth, memoryUntil;
    private Vector3 memoryPosition;
    private readonly Collider[] hazards = new Collider[96];

    public void ConfigureSquad(ModelAsset model = null, string policy = "SquadAgent")
    {
        if (gameObject.activeInHierarchy) throw new System.InvalidOperationException("Configure before activation.");
        squad = true;
        var bp = GetComponent<BehaviorParameters>();
        bp.BrainParameters.VectorObservationSize = SquadSize;
        bp.BrainParameters.ActionSpec = ActionSpec.MakeDiscrete((int[])SquadBranches.Clone());
        bp.BehaviorName = policy;
        bp.Model = model;
        bp.BehaviorType = model ? BehaviorType.InferenceOnly : BehaviorType.Default;
    }

    private bool TryTacticalMove()
    {
        if (_intent < 2) return false;
        Vector3 pos = transform.position;
        Vector3 enemy = _currentTarget ? _currentTarget.position : memoryPosition;
        Vector3 dir = Vector3.ProjectOnPlane(enemy - pos, Vector3.up).normalized;
        Vector3 goal;
        if (_intent == 3 && ally)
        {
            // Interpose between the most injured nearby ally and a visible attacker.
            goal = ally.position + (_currentTarget ? (enemy - ally.position).normalized : -ally.forward) * 2f;
        }
        else if (_intent != 3 && (_currentTarget || memoryUntil > Time.time))
        {
            Vector3 flank = Vector3.Cross(Vector3.up, dir) * (_moveAction < 5 ? 1f : -1f);
            goal = _intent == 2 ? pos - dir * 7f + flank * 2f : enemy + flank * 6f - dir * 2f;
        }
        else return false;
        if (_arena) goal = _arena.ClampToBounds(goal);
        if (!NavMesh.SamplePosition(goal, out var hit, 3f, _agent.areaMask)) return false;
        _agent.stoppingDistance = .6f;
        return _agent.SetDestination(hit.position);
    }

    private float RayFraction(Vector3 start, Vector3 direction, float distance) =>
        Physics.Raycast(start, direction, out var hit, distance, lineOfSightBlockMask,
            QueryTriggerInteraction.Ignore) ? hit.distance / distance : 1f;

    private void AddSquadObservations(VectorSensor sensor)
    {
        Vector3 eye = transform.position + Vector3.up * 1.25f;
        for (int i = 0; i < 12; i++)
            sensor.AddObservation(RayFraction(eye, Quaternion.Euler(0, i * 30, 0) * transform.forward, 12f));
        for (int i = 0; i < 4; i++)
        {
            Vector3 dir = Quaternion.Euler(0, i * 90, 0) * transform.forward;
            sensor.AddObservation(RayFraction(eye + dir * 2f, Vector3.down, 4f));
            sensor.AddObservation(RayFraction(eye, (dir + .5f * Vector3.up).normalized, 10f));
        }
        float memory = Mathf.Clamp01((memoryUntil - Time.time) / 2.5f);
        sensor.AddObservation(memory > 0 ? LocalOffset(memoryPosition) : Vector3.zero);
        sensor.AddObservation(memory);
        sensor.AddObservation(ally ? LocalOffset(ally.position) : Vector3.zero);
        sensor.AddObservation(ally ? allyHealth : -1f);
        AddThreats(sensor, eye);
        sensor.AddObservation(_abilityManager.ultimateAbility && _abilityManager.ultimateAbility.playerStats
            ? _abilityManager.ultimateAbility.playerStats.ultCharge() * .01f : 0f);
        var cp = defaultObjective ? defaultObjective.GetComponent<CapturePoint>() : null;
        float sign = _teamMember.team == Team.TeamA ? 1 : -1;
        sensor.AddObservation(cp ? sign * (cp.teamAScore - cp.teamBScore) * .01f : 0f);
        sensor.AddObservation(cp && cp.isOvertime ? 1f : 0f);
        for (int intent = 2; intent <= 4; intent++) sensor.AddObservation(_intent == intent ? 1f : 0f);
    }

    private Vector3 LocalOffset(Vector3 point) =>
        transform.InverseTransformDirection(Vector3.ClampMagnitude((point - transform.position) / 20f, 1f));

    private void AddThreats(VectorSensor sensor, Vector3 eye)
    {
        Vector3 incoming = default, trap = default, barrier = default;
        float soonest = 2f, trapRange = 225f, barrierRange = 225f;
        int count = Physics.OverlapSphereNonAlloc(eye, 15f, hazards, Physics.AllLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            var col = hazards[i];
            bool isWall = col.TryGetComponent<ShotBarrier>(out var wall);
            var shot = isWall ? null : col.GetComponent<BaseProjectile>();
            var owner = isWall ? wall.Owner : shot ? shot.Shooter : null;
            if (!owner || !_teamMember.IsEnemy(owner)) continue;
            var location = col.transform.position;
            if (Physics.Linecast(eye, location, lineOfSightBlockMask, QueryTriggerInteraction.Ignore)) continue;
            float distance = (location - eye).sqrMagnitude;
            if (isWall)
            {
                if (distance < barrierRange) { barrierRange = distance; barrier = LocalOffset(location); }
            }
            else if (shot is MoonlightTrap mine && mine.Armed)
            {
                if (distance < trapRange) { trapRange = distance; trap = LocalOffset(location); }
            }
            else
            {
                var velocity = shot.Velocity;
                float t = Vector3.Dot(eye - location, velocity) / Mathf.Max(.01f, velocity.sqrMagnitude);
                if (t <= 0f || t >= soonest || (location + velocity * t - eye).sqrMagnitude > 4f) continue;
                soonest = t;
                incoming = LocalOffset(location);
            }
        }
        sensor.AddObservation(incoming);
        sensor.AddObservation(soonest * .5f);
        sensor.AddObservation(trap);
        sensor.AddObservation(barrier);
    }
}
