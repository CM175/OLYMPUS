// Actions: decoding the 5 discrete branches, action masking, aim, combat slots, primary hold, heuristic controls.

using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using System.Collections.Generic;
using UnityEngine.AI;

public partial class RLEnemyCombatAgent
{
    private Transform drawTarget;
    private bool drawingHeal, releaseRequested;
    private float aimYaw, pitchOffset;

    public override void WriteDiscreteActionMask(IDiscreteActionMask actionMask)
    {
        bool exclusiveLocked = _abilityManager.HasActiveExclusiveAbility();
        MaskAbilitySlot(actionMask, 1, _abilityManager.primaryAttack, exclusiveLocked);
        MaskAbilitySlot(actionMask, 2, _abilityManager.primaryAbility, exclusiveLocked);
        MaskAbilitySlot(actionMask, 3, _abilityManager.secondaryAbility, exclusiveLocked);
        MaskAbilitySlot(actionMask, 4, _abilityManager.mobilityAbility, exclusiveLocked);
        MaskAbilitySlot(actionMask, 5, _abilityManager.ultimateAbility, exclusiveLocked);

        // Never offer "hold primary" when nothing is in reach. Action 0 (release) stays enabled, so branch 1 is never fully masked.
        if (gatePrimaryByRange && !PrimaryInRange(primaryRangeSlack) && !CanSupport())
            actionMask.SetActionEnabled(1, 1, false);

        if (!allowMobilityWithoutTarget && _currentTarget == null)
            actionMask.SetActionEnabled(1, 4, false);   // slot 4 = mobility

        if (defaultObjective == null)
            actionMask.SetActionEnabled(3, IntentObjective, false);   // nothing to go to

        if (squad)
        {
            if (!ally) actionMask.SetActionEnabled(3, 3, false);
            if (_candidateCount == 0 && Time.time >= memoryUntil)
            {
                actionMask.SetActionEnabled(3, 2, false);
                actionMask.SetActionEnabled(3, 4, false);
            }
        }

        int locked = LockedSlot();
        for (int i = 0; i < TargetSlots; i++)
        {
            if (i == locked || (i == 0 && _candidateCount == 0)) continue;
            if (i >= _candidateCount || (locked >= 0 && !MaySelect(_candidates[i])))
                actionMask.SetActionEnabled(4, i, false);
        }
    }

    private void MaskAbilitySlot(IDiscreteActionMask actionMask, int actionIndex, Ability ability, bool exclusiveLocked)
    {
        bool unavailable = ability == null || exclusiveLocked || (actionIndex != 1 && (ability.IsOnCooldown() || ability.isExecuting));   // slot 1 = "hold attack": stays selectable while cooling down
        if (ability is Ultimate ultimate && !ultimate.IsReady()) unavailable = true;
        if (!unavailable && squad && actionIndex > 1)
        {
            if (_primaryHeld && drawTarget && ability.role == AbilityRole.Damage &&
                Time.time - _primaryHeldSince < _abilityManager.primaryAttack.MinimumDraw(
                    Vector3.Distance(transform.position, drawTarget.position))) unavailable = true;
            else if (!CanCastSkill(ability, false)) unavailable = true;
        }
        if (unavailable)
            actionMask.SetActionEnabled(1, actionIndex, false);
    }

    // The target branch is sampled with the cast branch. Recheck aimed casts against its actual choice.
    private bool CanCastSkill(Ability skill, bool committed)
    {
        var rule = skill.BotRule;
        bool rooted = _movement.IsRooted || _movement.IsDashing;
        if (rooted && skill == _abilityManager.mobilityAbility && skill.role == AbilityRole.Mobility) return false;
        if (rule.Allows(float.PositiveInfinity, -1f, woundedDistance, rooted)) return true;
        if (rule.Need == CastNeed.Wounded) return false;
        Vector3 pos = transform.position;
        int locked = LockedSlot();
        for (int i = 0; i < _candidateCount; i++)
        {
            Candidate c = _candidates[i];
            if (!c.root || c.dmg == null || c.dmg.IsDead) continue;
            if (rule.Facing > -1f && (committed ? c.root != _currentTarget : locked >= 0 && !MaySelect(c))) continue;
            Vector3 offset = c.root.position - pos;
            float dot = Vector3.Dot(transform.forward, Vector3.ProjectOnPlane(offset, Vector3.up).normalized);
            if (rule.Allows(offset.magnitude, dot, woundedDistance, rooted) &&
                (!committed || IsTargetVisible(c.root))) return true;
        }
        return false;
    }

    private bool CanSupport() => squad && ally && allyHealth < .98f && _abilityManager.primaryAttack &&
        _abilityManager.primaryAttack.HealsAllies && HasLineOfSightTo(ally) &&
        Vector3.Distance(transform.position, ally.position) <= GetCombatRange();

    private bool PrimaryInRange(float slack)
    {
        if (_intent == 3 && CanSupport()) return true;
        if (_currentTarget == null) return false;
        return Vector3.Distance(transform.position, _currentTarget.position) <= Mathf.Max(GetCombatRange() * slack, 0.01f);
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        if (_isTrainingDead || !MatchLive) return;

        TrackDecision();

        if (_movement == null)
        {
            _hasAimTarget = false;
            return;
        }

        var discreteActions = actions.DiscreteActions;
        if (discreteActions.Length < ExpectedBranchSizes.Length)
        {
            Debug.LogError($"Agent requires {ExpectedBranchSizes.Length} discrete branches, but received {discreteActions.Length}.");
            return;
        }

        if (_movement.IsStunned || _movement.IsUnderExternalForce)
        {
            if (squad) AbortHold();
            _hasAimTarget = false;
            return;
        }

        // Branch 3: Intent. Applies even with no opponent in range, so the policy owns the fight-vs-objective call.
        _intent = Mathf.Clamp(discreteActions[3], 0, IntentActions - 1);
        if (_intent == IntentObjective) _epObjectiveIntent++;

        // Branch 2: Positioning. Read before the target check: movement matters with no opponent too (relative to the objective).
        _moveAction = Mathf.Clamp(discreteActions[2], 0, MoveActions - 1);

        ApplyObjectiveApproachShaping();
        ApplyRetreatShaping();

        // Branch 4: Target selection
        if (policyPicksTarget) ApplyTargetChoice(discreteActions[4]);

        bool healing = _intent == 3 && CanSupport() && discreteActions[1] <= 1;
        if (squad && _primaryHeld && drawTarget && discreteActions[1] <= 1)
        {
            if (!DrawValid()) AbortHold();
            else healing = drawingHeal;
        }
        Transform aimTarget = healing ? (_primaryHeld && drawTarget ? drawTarget : ally) : _currentTarget;
        if (!aimTarget)
        {
            _hasAimTarget = false;
            AbortHold();
            // Heals, shields and mobility don't need a target; only the primary attack does.
            int noTargetAction = discreteActions[1];
            bool blockedMobility = noTargetAction == 4 && !allowMobilityWithoutTarget;   // target may have been lost after the mask was written
            if (allowAbilitiesWithoutTarget && noTargetAction >= 2 && !blockedMobility) ExecuteCombatSlot(noTargetAction);
            return;
        }

        ApplyRangeShaping();   // was defined but never called; now only active while engaging and healthy

        // Branch 0: Aim
        int aimAction = discreteActions[0];
        float aimAngleOffset = (aimAction - 2) * (maxAimLeadAngle * 0.5f);   // 5 options: -max, -max/2, 0, +max/2, +max
        aimYaw = aimAngleOffset;
        pitchOffset = squad ? (discreteActions[5] - 2) * 3f : 0f;
        if (!_arena && SquadSession.Difficulty == 0) aimYaw += Random.Range(-5f, 5f);
        AimAt(aimTarget, healing, !squad || discreteActions[1] <= 1);

        // Branch 1: Combat
        int combatAction = discreteActions[1];
        if (gatePrimaryByRange && combatAction == 1 && !healing && !PrimaryInRange(primaryRangeSlack))
            combatAction = 0;   // target moved/switched after the mask was written
        ExecuteCombatSlot(combatAction);
        if (squad && combatAction == 1 && _primaryHeld && GetChargeTime(_abilityManager.primaryAttack) > 0f && !drawTarget)
        {
            drawingHeal = healing;
            drawTarget = aimTarget;
            releaseRequested = false;
        }

    }

    private void AimAt(Transform target, bool healing, bool primary)
    {
        Vector3 origin = firepoint ? firepoint.position : transform.position + Vector3.up * 1.5f;
        Vector3 delta = target.position + Vector3.up * 1.2f - origin;
        var weapon = _abilityManager.primaryAttack;
        if (primary && weapon)
        {
            float speed = weapon.ShotSpeed;
            if (squad && weapon.ChargeDuration > 0f)
            {
                float held = _primaryHeld ? Time.time - _primaryHeldSince : 0f;
                speed = weapon.LaunchSpeed(Mathf.Max(held, weapon.MinimumDraw(delta.magnitude)));
            }
            Vector3 velocity = healing ? Vector3.zero : Vector3.ClampMagnitude(_targetVelocity, 14f);
            if (squad && healing && target.TryGetComponent<NavMeshAgent>(out var friend) && friend.enabled && friend.isOnNavMesh)
                velocity = Vector3.ClampMagnitude(friend.velocity, 14f);
            if (squad && speed > 0f)
            {
                float t = SquadCombatRules.ProjectileTime(delta.magnitude, speed);
                t = SquadCombatRules.ProjectileTime((delta + velocity * t).magnitude, speed);
                delta += velocity * t;
                if (weapon.UsesGravity) delta -= Physics.gravity * (.5f * t * t);
            }
            else if (speed > 0f) delta += velocity * Mathf.Min(.65f, delta.magnitude / speed);
        }
        float elevation = Mathf.Atan2(delta.y, new Vector2(delta.x, delta.z).magnitude) * Mathf.Rad2Deg;
        firePitch = Mathf.Clamp(-elevation + pitchOffset, -75f, 75f);
        if (firepoint) firepoint.localRotation = Quaternion.Euler(firePitch, 0, 0);
        delta.y = 0f;
        _hasAimTarget = delta.sqrMagnitude > .001f;
        if (_hasAimTarget) _desiredAimRotation = Quaternion.LookRotation(delta.normalized) * Quaternion.Euler(0, aimYaw, 0);
    }

    private bool DrawValid()
    {
        if (!drawTarget || !drawTarget.gameObject.activeInHierarchy || _movement.IsStunned ||
            _movement.IsUnderExternalForce || _abilityManager.HasActiveExclusiveAbility() ||
            Vector3.Distance(transform.position, drawTarget.position) > GetCombatRange() * primaryRangeSlack)
            return false;
        if (!drawingHeal) return drawTarget == _currentTarget && _targetDamageable != null &&
            !_targetDamageable.IsDead && IsTargetVisible(drawTarget);
        return drawTarget.TryGetComponent<CombatHealth>(out var friend) && !friend.IsDead &&
            friend.CurrentHealth < friend.MaxHealth && HasLineOfSightTo(drawTarget);
    }

    private void ApplyAimRotation()
    {
        if (firepoint && !_hasAimTarget)
            firepoint.localRotation = Quaternion.RotateTowards(firepoint.localRotation, Quaternion.identity, 180f * Time.deltaTime);
        Quaternion desired;
        if (_hasAimTarget) desired = _desiredAimRotation;
        else if (!TryGetTravelRotation(out desired)) return;

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            desired,
            Time.deltaTime * aimTurnSpeed
        );
    }

    // With nothing to aim at, face where the NavMeshAgent is heading. updateRotation is off, so nothing else turns the agent,
    // and dashes, leaps and the local-frame observations all use transform.forward: a stale facing sends them the wrong way.
    private bool TryGetTravelRotation(out Quaternion rotation)
    {
        rotation = transform.rotation;
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return false;
        if (_movement != null && (_movement.IsStunned || _movement.IsUnderExternalForce)) return false;

        Vector3 v = _agent.desiredVelocity;
        v.y = 0f;
        if (v.sqrMagnitude < 0.05f) return false;   // standing still: keep the current facing
        rotation = Quaternion.LookRotation(v.normalized);
        return true;
    }

    private void ExecuteCombatSlot(int actionIndex)
    {
        Ability targetAbility = null;
        switch (actionIndex)
        {
            case 0:
                if (squad && _primaryHeld && drawTarget) releaseRequested = true;
                else ReleasePrimary();
                return;
            case 1:
                HoldPrimary();
                return;
            case 2: targetAbility = _abilityManager.primaryAbility; break;
            case 3: targetAbility = _abilityManager.secondaryAbility; break;
            case 4: targetAbility = _abilityManager.mobilityAbility; break;
            case 5: targetAbility = _abilityManager.ultimateAbility; break;
        }

        if (targetAbility == null) return;
        if (targetAbility.IsOnCooldown() || targetAbility.isExecuting || _abilityManager.HasActiveExclusiveAbility()) return;

        if (squad && !CanCastSkill(targetAbility, true)) return;
        if (squad && _primaryHeld && drawTarget) AbortHold();
        targetAbility.Use();

    }

    private void OnCastStarted(Ability ability)
    {
        if (!MatchLive || _isTrainingDead || (ability != _abilityManager.primaryAbility &&
            ability != _abilityManager.secondaryAbility && ability != _abilityManager.mobilityAbility &&
            ability != _abilityManager.ultimateAbility)) return;
        _epAbilityUses++;
        OpenAbilityWindow(ability);
    }

    // The primary attack is driven exactly like a player's mouse button: press starts it (Attack.Update then fires it
    // every cooldown), release stops it. Calling Use() directly left isExecuting stuck on, so plain attacks only fired
    // once per episode and the bows (which fire on release) never fired at all.
    private void HoldPrimary()
    {
        Attack atk = _abilityManager.primaryAttack;
        if (atk == null || _abilityManager.HasActiveExclusiveAbility()) return;
        if (_primaryHeld) return;                                    // keep holding; re-pressing would reset a bow's charge timer
        if (GetChargeTime(atk) > 0f && atk.IsOnCooldown()) return;   // charge weapons ignore presses while cooling down

        atk.OnPress();
        _primaryHeld = true;
        _primaryHeldSince = Time.time;

    }

    private void AbortHold()
    {
        if (!_primaryHeld) return;
        _primaryHeld = false;
        if (drawTarget) cancelledDraws++;
        drawTarget = null;
        if (_abilityManager.primaryAttack) _abilityManager.primaryAttack.AbortHold();
    }

    private void ReleasePrimary()
    {
        if (!_primaryHeld) return;
        _primaryHeld = false;
        drawTarget = null;
        if (_abilityManager.primaryAttack != null) _abilityManager.primaryAttack.OnRelease();
    }

    private void UpdatePrimaryHold()
    {
        if (!_primaryHeld) return;

        Attack atk = _abilityManager.primaryAttack;
        if (atk == null)
        {
            _primaryHeld = false;
            return;
        }

        if (squad && atk.ChargeDuration > 0f)
        {
            if (!DrawValid()) { AbortHold(); return; }
            float held = Time.time - _primaryHeldSince;
            float distance = Vector3.Distance(transform.position, drawTarget.position);
            AimAt(drawTarget, drawingHeal, true);
            if (held < atk.MinimumDraw(distance) || (!releaseRequested && held < atk.ChargeDuration)) return;
            // Wait for physical facing to catch the selected aim. Never hang on a blocked turn.
            if (_hasAimTarget && Quaternion.Angle(transform.rotation, _desiredAimRotation) <= 9f) ReleasePrimary();
            else if (held >= atk.ChargeDuration + .35f) AbortHold();
            return;
        }

        if ((!_currentTarget && !(_intent == 3 && CanSupport())) ||
            (gatePrimaryByRange && !PrimaryInRange(primaryRangeSlack * 1.25f)))
        {
            AbortHold();
            return;
        }

        float chargeTime = GetChargeTime(atk);
        if (chargeTime > 0f && Time.time - _primaryHeldSince >= chargeTime)
            ReleasePrimary();   // fully charged: loose the arrow
    }

    private static float GetChargeTime(Attack atk) => atk ? atk.ChargeDuration : 0f;

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        if (!_isInitialized) return;
        var discreteActions = actionsOut.DiscreteActions;

        if (discreteActions.Length > 0)
            discreteActions[0] = 2;

        if (discreteActions.Length > 1)
            discreteActions[1] = Input.GetKey(KeyCode.Space) ? 1 : 0;

        if (discreteActions.Length > 2)
        {
            // Arrow keys: up = toward the opponent, down = away, left/right = strafe
            float x = (Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            float z = (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            discreteActions[2] = (x == 0f && z == 0f)
                ? 0
                : (Mathf.RoundToInt(Mathf.Atan2(x, z) * Mathf.Rad2Deg / 45f) + 8) % 8 + 1;
        }

        if (discreteActions.Length > 3)
            discreteActions[3] = Input.GetKey(KeyCode.O) ? IntentObjective : IntentEngage;   // hold O = go to objective

        if (discreteActions.Length > 5) discreteActions[5] = 2;
        if (discreteActions.Length > 4)
            discreteActions[4] = 0;   // nearest enemy
    }
}