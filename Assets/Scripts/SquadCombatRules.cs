using System;

/// <summary>Requirements checked before a squad bot selects a skill and again before it casts.</summary>
public enum CastNeed { Free, Enemy, Wounded, FightOrWounded }

[Flags]
public enum CastEffect { None = 0, Damage = 1, Control = 2, Healing = 4, Block = 8, EmpoweredHit = 16 }

/// <summary>Ranges and feedback are supplied by the ability that owns the tuning.</summary>
public readonly struct CastRule
{
    public readonly CastNeed Need;
    public readonly CastEffect Success;
    public readonly float Range, Facing, Window;
    public readonly bool MovesCaster;

    public CastRule(CastNeed need, float range, CastEffect success, float facing = -1f,
                    float window = 0f, bool moves = false)
    {
        Need = need;
        Range = range;
        Success = success;
        Facing = facing;
        Window = window;
        MovesCaster = moves;
    }

    public bool Allows(float enemyDistance, float forwardDot, float woundedDistance, bool rooted)
    {
        if (MovesCaster && rooted) return false;
        bool inReach = enemyDistance <= Range && forwardDot >= Facing;
        switch (Need)
        {
            case CastNeed.Enemy: return inReach;
            case CastNeed.Wounded: return woundedDistance <= Range;
            case CastNeed.FightOrWounded: return inReach || woundedDistance <= Range;
            default: return true;
        }
    }
}

/// <summary>Records one success per activation, including persistent effects such as traps.</summary>
public struct CastReceipt
{
    public int Id { get; private set; }
    public bool Succeeded { get; private set; }
    public CastReceipt(int id) { Id = id; Succeeded = false; }

    public bool Accept(int id, CastEffect expected, CastEffect effect)
    {
        if (id != Id || Succeeded || (expected & effect) == 0) return false;
        Succeeded = true;
        return true;
    }
}

/// <summary>Timing in simulation seconds. Pure rules shared by decision masks, execution and tests.</summary>
public static class SquadCombatRules
{
    public static bool MaySwitch(float elapsed, float commitment, float currentHealth,
                                 float nextHealth, bool focused, bool currentInRange, bool nextInRange)
    {
        if (elapsed >= commitment || (!currentInRange && nextInRange)) return true;
        if (currentHealth <= .25f || !nextInRange) return false;
        return nextHealth <= .25f || (focused && elapsed >= .2f && nextHealth < currentHealth);
    }

    public static float DrawFraction(float distance, float range)
    {
        float relative = Math.Max(0f, Math.Min(1f, distance / Math.Max(1f, range)));
        return .18f + .62f * relative;
    }

    public static float TridentDraw(float distance, float melee, float range, float threshold, float duration)
        => distance <= melee ? 0f : threshold + Math.Max(0f, duration - threshold) * DrawFraction(distance, range);

    public static float RetreatScore(float distanceFromThreat, float pathLength, bool cover,
                                     float allyDistance, bool regroup)
        => distanceFromThreat - pathLength * .35f + (cover ? 6f : 0f)
            - (regroup ? Math.Min(18f, allyDistance) * .65f : 0f);

    public static float ProjectileTime(float distance, float speed)
        => speed <= .01f ? 0f : Math.Min(1.25f, Math.Max(0f, distance - 1f) / speed);
}
