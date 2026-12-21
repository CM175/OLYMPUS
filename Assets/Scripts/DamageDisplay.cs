using UnityEngine;

public class DamageDisplay : MonoBehaviour
{
    [SerializeField] private bool logDamage;
    private CombatHealth _health;

    private void OnEnable()
    {
        _health = GetComponentInParent<CombatHealth>();
        if (_health != null) _health.OnDamageReceived += ShowDamage;
    }

    private void OnDisable()
    {
        if (_health != null) _health.OnDamageReceived -= ShowDamage;
    }

    private void ShowDamage(int damage, GameObject attacker)
    {
        if (logDamage)
            Debug.Log($"{_health.name} took {damage} damage. Health: {_health.CurrentHealth}", _health);
    }
}
