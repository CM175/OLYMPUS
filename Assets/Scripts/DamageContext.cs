using System;
using UnityEngine;

public readonly struct DamageContext : IDisposable
{
    private readonly GameObject _previous;
    public static GameObject CurrentAttacker { get; private set; }

    public DamageContext(GameObject attacker)
    {
        _previous = CurrentAttacker;
        CurrentAttacker = attacker;
    }

    public void Dispose()
    {
        CurrentAttacker = _previous;
    }
}
