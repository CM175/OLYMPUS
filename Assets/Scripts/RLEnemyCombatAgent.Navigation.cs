// Navigation and geometry helpers: macro movement, move/objective destinations, objective and range queries.

using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using System.Collections.Generic;
using UnityEngine.AI;

public partial class RLEnemyCombatAgent
{
    private void ExecuteMacroNavigation()
    {
        if (_movement.IsUnderExternalForce || _movement.IsStunned)
            return;
        if (!_agent || !_agent.enabled || !_agent.isOnNavMesh) return;
        if (squad && TryTacticalMove()) return;

        bool hasObjective = defaultObjective != null;

        // Intent branch: the policy commits to the point. The NavMesh only does the walking.
        if (hasObjective && _intent == IntentObjective)
        {
            _agent.stoppingDistance = 0f;
            _agent.SetDestination(ComputeObjectiveDestination());
            return;
        }

        if (!_currentTarget && memoryUntil > Time.time && _intent == IntentEngage)
        {
            _agent.SetDestination(memoryPosition);
            return;
        }

        // Engage: movement chosen by the policy, relative to the opponent (or the objective when nobody is in range).
        if (_currentTarget != null || hasObjective)
        {
            _agent.stoppingDistance = 0f;
            _agent.SetDestination(ComputeMoveDestination(false));
            return;
        }

        // No target and no objective: wander so the agent still finds fights.
        if (!_agent.hasPath || _agent.remainingDistance < 1f)
        {
            Vector3 randomDirection = Random.insideUnitSphere * 15f + transform.position;
            if (NavMesh.SamplePosition(randomDirection, out NavMeshHit hit, 15f, NavMesh.AllAreas))
                _agent.SetDestination(hit.position);
        }
    }

    // Objective intent: walk to the point; once inside it, branch 2 becomes fine positioning that is clamped to stay on the point.
    private Vector3 ComputeObjectiveDestination()
    {
        Vector3 toCentre = defaultObjective.position - transform.position;
        toCentre.y = 0f;
        if (toCentre.magnitude > GetObjectiveRadius() * 0.9f)
            return defaultObjective.position;
        return ComputeMoveDestination(true);
    }

    // The policy picks a direction (relative to the opponent, else the objective) every decision and the NavMeshAgent
    // walks it. Nothing here knows about ideal range, cover or flanking; that all has to be learned.
    private Vector3 ComputeMoveDestination(bool clampToObjective)
    {
        Vector3 pos = transform.position;
        if (_moveAction <= 0) return pos;   // 0 = stand still

        Vector3 forward = GetReferenceDirection(pos);
        Vector3 dir = Quaternion.Euler(0f, (_moveAction - 1) * 45f, 0f) * forward;
        Vector3 dest = pos + dir * moveLookahead;

        if (clampToObjective && defaultObjective != null)
        {
            Vector3 offset = dest - defaultObjective.position;
            offset.y = 0f;
            float maxOffset = GetObjectiveRadius() * 0.9f;
            if (offset.magnitude > maxOffset)
                dest = defaultObjective.position + offset.normalized * maxOffset + Vector3.up * (dest.y - defaultObjective.position.y);
        }
        if (_arena != null) dest = _arena.ClampToBounds(dest);

        if (!NavMesh.SamplePosition(dest, out NavMeshHit sample, 2f, NavMesh.AllAreas))
            return pos;
        dest = sample.position;

        // Stop at the first edge or obstacle on the way instead of pathing around it, so a move never becomes a detour.
        if (NavMesh.Raycast(pos, dest, out NavMeshHit blocked, NavMesh.AllAreas))
            dest = blocked.position;
        return dest;
    }

    private Vector3 GetReferenceDirection(Vector3 pos)
    {
        Vector3 refPoint = _currentTarget != null
            ? _currentTarget.position
            : (defaultObjective != null ? defaultObjective.position : pos + transform.forward);
        Vector3 f = refPoint - pos;
        f.y = 0f;
        return f.sqrMagnitude > 0.001f ? f.normalized : transform.forward;
    }

    private float GetObjectiveRadius()
    {
        float radius = 2f;   // default if no BoxCollider is found
        if (defaultObjective != null && defaultObjective.TryGetComponent<BoxCollider>(out var box))
        {
            Vector3 scaledSize = Vector3.Scale(box.size, defaultObjective.localScale);
            radius = Mathf.Max(scaledSize.x, scaledSize.z) * 0.5f;
        }
        return radius;
    }

    private float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private bool IsOnPoint()
        => defaultObjective != null && FlatDistance(transform.position, defaultObjective.position) <= GetObjectiveRadius();

    private bool IsLowHealth()
        => _selfDamageable != null && _selfDamageable.CurrentHealth <= escapeHpThreshold * Mathf.Max(1, _selfDamageable.MaxHealth);

    private static PointOwner OwnerFor(Team team) => team == Team.TeamB ? PointOwner.TeamB : PointOwner.TeamA;

    private bool ObjectiveNeedsUs(CapturePoint capPoint)
        => capPoint.controllingTeam != OwnerFor(_teamMember.team) || _enemiesOnPoint > 0;

    private float GetCombatRange()
    {
        return _abilityManager != null && _abilityManager.primaryAttack != null
            ? Mathf.Max(.1f, _abilityManager.primaryAttack.MaximumRange)
            : 15f;
    }
}
