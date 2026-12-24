// Perception: enemy/ally scan, candidate list, line of sight, target selection and target event subscriptions.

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
    private readonly Candidate[] _candidates = new Candidate[5];
    private readonly HashSet<Transform> _seenRoots = new HashSet<Transform>();
    private int _candidateCount;
    private int _alliesNearby, _enemiesNearby, _alliesOnPoint, _enemiesOnPoint;
    private float _nextPerceptionTime;
    [SerializeField, Min(0f)] private float commitmentSeconds = .55f;
    private float acquiredAt, woundedDistance;
    private int acquisitions, reacquisitions, focusDecisions;
    private Transform lostTarget;
    private float lostAt;

    private static float HealthRatio(IDamageable health) =>
        health == null ? 1f : health.CurrentHealth / (float)Mathf.Max(1, health.MaxHealth);

    private bool MaySelect(Candidate candidate)
    {
        if (!squad || !_currentTarget || candidate.root == _currentTarget) return true;
        float elapsed = Time.time - acquiredAt;
        if (elapsed >= commitmentSeconds) return true;
        float reach = GetCombatRange();
        return SquadCombatRules.MaySwitch(elapsed, commitmentSeconds, HealthRatio(_targetDamageable),
            HealthRatio(candidate.dmg), candidate.dmg is CombatHealth hp && hp.UnderFocus(_teamMember),
            Vector3.Distance(transform.position, _currentTarget.position) <= reach, candidate.dist <= reach);
    }

    // Never mask all options when the old target has just left the candidate list.
    private int LockedSlot()
    {
        if (squad && _currentTarget && Time.time - acquiredAt < commitmentSeconds)
            for (int i = 0; i < _candidateCount; i++)
                if (_candidates[i].root == _currentTarget) return i;
        return -1;
    }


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
            lostTarget = _currentTarget;
            lostAt = Time.time;
            SetTarget(null, null);
        }
    }

    private void ScanSurroundings()
    {
        _candidateCount = 0;
        ally = null;
        allyHealth = 2f;
        woundedDistance = HealthRatio(_selfDamageable) < .98f ? 0f : float.PositiveInfinity;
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

            bool friendly = !enemy && root.GetComponent<TeamMember>() != null;
            if (!enemy && !friendly) continue;
            if (enemy && !IsTargetVisible(root))
            {
                if (!_currentTarget && memoryUntil < Time.time &&
                    (root.position - transform.position).sqrMagnitude <= 144f &&
                    root.TryGetComponent<TeamMember>(out var heard) && !heard.Concealed &&
                    Time.time - heard.LastAttackTime < .3f)
                {
                    memoryPosition = heard.LastSound;
                    memoryUntil = Time.time + .8f;
                }
                continue;
            }
            bool onPoint = point != null ? point.IsOccupant(root.GetComponent<TeamMember>())
                : hasObjective && FlatDistance(root.position, defaultObjective.position) <= radius;
            if (friendly)
            {
                float hp = dmg.CurrentHealth / (float)Mathf.Max(1, dmg.MaxHealth);
                if (hp < .98f) woundedDistance = Mathf.Min(woundedDistance, Vector3.Distance(transform.position, root.position));
                if (hp < allyHealth) { ally = root; allyHealth = hp; }
                _alliesNearby++;
                if (onPoint) _alliesOnPoint++;
                continue;
            }

            _enemiesNearby++;
            if (onPoint) _enemiesOnPoint++;
            InsertCandidate(root, dmg, Vector3.Distance(transform.position, root.position));
        }

        for (int i = 0; i < _candidateCount; i++)
            _candidates[i].los = true;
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
        return !Physics.Raycast(origin, dir.normalized, dir.magnitude, lineOfSightBlockMask, QueryTriggerInteraction.Ignore);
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
            _hasAimTarget = false;
            _hasLineOfSight = false;
            return;
        }

        acquiredAt = Time.time;
        _lastTargetPosition = target.position;
        memoryPosition = target.position;
        memoryUntil = Time.time + 2.5f;

        _targetDamageable.OnDied += HandleTargetDeath;
        _hasLineOfSight = true;
    }

    // Branch 4. Target selection is independent of damage attribution.
    private void ApplyTargetChoice(int slot)
    {
        if (slot < 0 || slot >= _candidateCount) return;
        Candidate c = _candidates[slot];
        if (c.root == null || !c.root.gameObject.activeInHierarchy || c.dmg == null || c.dmg.IsDead || !IsTargetVisible(c.root)) return;

        if (LockedSlot() >= 0 && !MaySelect(c)) return;
        if (c.dmg is CombatHealth hp && hp.UnderFocus(_teamMember)) focusDecisions++;
        if (_candidateCount >= 2)
        {
            _epTargetDecisions++;
            if (slot > 0) _epNonNearest++;
        }
        if (c.root == _currentTarget) return;
        if (_currentTarget) _epTargetSwitches++;
        else if (c.root == lostTarget && Time.time - lostAt < 2.5f) reacquisitions++;
        else acquisitions++;
        lostTarget = null;
        SetTarget(c.root, c.dmg);
    }

    private void UpdateTargetVelocity()
    {
        if (_currentTarget == null) return;
        _targetVelocity = (_currentTarget.position - _lastTargetPosition) / Mathf.Max(Time.deltaTime, 0.0001f);
        _lastTargetPosition = _currentTarget.position;
        memoryPosition = _lastTargetPosition;
        var listener = (_selfDamageable as CombatHealth)?.HitListener;
        memoryUntil = Mathf.Max(Time.time + 2.5f, listener?.RememberUntil(_currentTarget) ?? 0f);
    }

    private void UpdateLineOfSight()
    {
        _hasLineOfSight = _currentTarget != null;
    }

    // Visibility is gameplay state. Renderers, trails and cosmetic attachments are irrelevant.
    private bool IsTargetVisible(Transform root) =>
        root && root.gameObject.activeInHierarchy && root.gameObject.layer != ShadowLayer
        && root.TryGetComponent<TeamMember>(out var member) && !member.Concealed
        && HasLineOfSightTo(root);
    private static int ShadowLayer => LayerMask.NameToLayer("ShadowRealm");

    private void UnsubscribeFromTarget()
    {
        if (_targetDamageable == null) return;

        _targetDamageable.OnDied -= HandleTargetDeath;
    }
}
