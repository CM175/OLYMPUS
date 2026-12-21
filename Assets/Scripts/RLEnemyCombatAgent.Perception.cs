// Perception: enemy/ally scan, candidate list, line of sight, target selection and target event subscriptions.
// Partial class split from the original RLEnemyCombatAgent.cs; behaviour is unchanged.

using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using System.Collections.Generic;
using UnityEngine.AI;

public partial class RLEnemyCombatAgent
{
    private struct Candidate
    {
        public Transform root;
        public IDamageable dmg;
        public float dist;
        public bool los;
    }
    private readonly Candidate[] _candidates = new Candidate[TargetSlots];
    private readonly HashSet<Transform> _seenRoots = new HashSet<Transform>();
    private int _candidateCount;
    private int _alliesNearby, _enemiesNearby, _alliesOnPoint, _enemiesOnPoint;
    private float _nextPerceptionTime;

    private readonly Collider[] _overlapBuffer = new Collider[256];   // other arenas inside detectionRange also land here; too small a buffer can drop the real opponent

    // ---- perception: one scan every perceptionInterval builds the nearest-enemy candidate list and the team counts ----
    private void RefreshPerception()
    {
        ValidateCurrentTarget();
        if (Time.time >= _nextPerceptionTime)
        {
            _nextPerceptionTime = Time.time + perceptionInterval;
            ScanSurroundings();
        }

        // Old behaviour, kept as an option: lock the nearest enemy whenever there is none.
        if (!policyPicksTarget && _currentTarget == null && _candidateCount > 0 && _candidates[0].root != null)
            SetTarget(_candidates[0].root, _candidates[0].dmg);
    }

    private void ValidateCurrentTarget()
    {
        if (_currentTarget == null) return;
        if (!_currentTarget.gameObject.activeInHierarchy
            || (_targetDamageable != null && _targetDamageable.IsDead)
            || !IsTargetVisible(_currentTarget)
            || Vector3.Distance(transform.position, _currentTarget.position) > detectionRange * 1.5f)
        {
            SetTarget(null, null);
        }
    }

    private void ScanSurroundings()
    {
        _candidateCount = 0;
        _alliesNearby = _enemiesNearby = _alliesOnPoint = _enemiesOnPoint = 0;
        _seenRoots.Clear();

        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, detectionRange, _overlapBuffer, searchMask);
        if (hitCount == _overlapBuffer.Length)
            Debug.LogWarning($"{name}: overlap buffer full ({hitCount}); the opponent may be missed. Space arenas further apart or raise the buffer size.", this);

        bool hasObjective = defaultObjective != null;
        var point = hasObjective ? defaultObjective.GetComponent<CapturePoint>() : null;
        float radius = GetObjectiveRadius();

        for (int c = 0; c < hitCount; c++)
        {
            var col = _overlapBuffer[c];
            if (col.gameObject == gameObject) continue;
            if (_arena != null && !_arena.Contains(col.transform)) continue;   // only fight inside our own arena

            Transform root = col.transform.root;
            if (root == transform.root || !_seenRoots.Add(root)) continue;

            IDamageable dmg = root.GetComponent<IDamageable>();
            if (dmg == null || dmg.IsDead) continue;

            bool enemy = _teamMember.IsEnemy(root.gameObject);

            bool ally = !enemy && root.GetComponent<TeamMember>() != null;
            if (!enemy && !ally) continue;
            if (enemy && !IsTargetVisible(root)) continue;
            bool onPoint = point != null ? point.IsOccupant(root.GetComponent<TeamMember>())
                : hasObjective && FlatDistance(root.position, defaultObjective.position) <= radius;
            if (ally)
            {
                _alliesNearby++;
                if (onPoint) _alliesOnPoint++;
                continue;
            }

            _enemiesNearby++;
            if (onPoint) _enemiesOnPoint++;
            InsertCandidate(root, dmg, Vector3.Distance(transform.position, root.position));
        }

        for (int i = 0; i < _candidateCount; i++)
            _candidates[i].los = HasLineOfSightTo(_candidates[i].root);
    }

    // Keeps the TargetSlots nearest enemies, sorted nearest first.
    private void InsertCandidate(Transform root, IDamageable dmg, float dist)
    {
        int pos = _candidateCount;
        if (pos == TargetSlots)
        {
            if (dist >= _candidates[TargetSlots - 1].dist) return;
            pos = TargetSlots - 1;
        }
        else _candidateCount++;

        while (pos > 0 && _candidates[pos - 1].dist > dist)
        {
            _candidates[pos] = _candidates[pos - 1];
            pos--;
        }
        _candidates[pos] = new Candidate { root = root, dmg = dmg, dist = dist };
    }

    private bool HasLineOfSightTo(Transform t)
    {
        Vector3 origin = transform.position + Vector3.up * 1.5f;
        Vector3 dir = (t.position + Vector3.up * 1.0f) - origin;
        return !Physics.Raycast(origin, dir.normalized, dir.magnitude, lineOfSightBlockMask);
    }

    private void SetTarget(Transform target, IDamageable damageable)
    {
        if (target == _currentTarget) return;
        UnsubscribeFromTarget();
        _currentTarget = target;
        _targetDamageable = damageable;
        _targetVelocity = Vector3.zero;
        _hasPrevPotential = false;
        if (target == null)
        {
            _trainingDummy = null;
            return;
        }

        _lastTargetPosition = target.position;
        _targetDamageable.OnDamageReceived += HandleTargetDamageTaken;
        _targetDamageable.OnDied += HandleTargetDeath;
        _targetHpKnown = _targetDamageable.CurrentHealth;
        _trainingDummy = target.TryGetComponent<EnemyHealth>(out var dummyHealth) && dummyHealth.isTrainingDummy ? dummyHealth : null;
    }

    // Branch 4. Damage rewards only flow from the CURRENT target, so a switch is a real commitment.
    private void ApplyTargetChoice(int slot)
    {
        if (slot < 0 || slot >= _candidateCount) return;
        Candidate c = _candidates[slot];
        if (c.root == null || !c.root.gameObject.activeInHierarchy || c.dmg == null || c.dmg.IsDead) return;

        if (_candidateCount >= 2)
        {
            _epTargetDecisions++;
            if (slot > 0) _epNonNearest++;
        }
        if (c.root == _currentTarget) return;
        SetTarget(c.root, c.dmg);
        _epTargetSwitches += 1f;
    }

    private void UpdateTargetVelocity()
    {
        if (_currentTarget == null) return;
        _targetVelocity = (_currentTarget.position - _lastTargetPosition) / Mathf.Max(Time.deltaTime, 0.0001f);
        _lastTargetPosition = _currentTarget.position;
    }

    private void UpdateLineOfSight()
    {
        _hasLineOfSight = _currentTarget != null && HasLineOfSightTo(_currentTarget);
    }

    private bool IsTargetVisible(Transform targetRoot)
    {
        if (targetRoot == null) return false;

        // Cache or avoid frequent GetComponentsInChildren allocations if needed,
        // though ScanSurroundings already runs on a 0.1s perceptionInterval.
        Renderer[] renderers = targetRoot.GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            // Ignore particle/trail VFX renderers so active aura VFX don't accidentally reveal them
            if (renderers[i] is ParticleSystemRenderer || renderers[i] is TrailRenderer)
                continue;

            if (renderers[i].enabled)
                return true;
        }

        return false;
    }

    private void UnsubscribeFromTarget()
    {
        if (_targetDamageable == null) return;
        _targetDamageable.OnDamageReceived -= HandleTargetDamageTaken;
        _targetDamageable.OnDied -= HandleTargetDeath;
    }
}
