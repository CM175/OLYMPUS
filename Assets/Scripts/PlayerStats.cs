using UnityEngine;
using UnityEngine.Serialization;

public class PlayerStats : MonoBehaviour
{
    public float currentUltimateCharge;
    public float maxUltimateCharge;
    public Ultimate ultimate;

    [Header("Charge On Hit")]
    [FormerlySerializedAs("chargePerHit")]
    public int chargePerDamagePoint = 1;

    [Header("Passive Charge")]
    public float pointsPerSecond = 5f;

    private float _chargeAccumulator = 0f;

    /// <summary>
    /// Multiplier applied to all outgoing ability damage.
    /// 1 = normal. Set by BattleCry, AchillesFury, etc.
    /// </summary>
    public float DamageMultiplier { get; set; } = 1f;

    public void BindUltimate(Ultimate ability)
    {
        ultimate = ability;
        maxUltimateCharge = ability != null ? ability.cost : 0f;
        currentUltimateCharge = 0f;
        _chargeAccumulator = 0f;
        DamageMultiplier = 1f;
    }

    public void CreditHealthChange(int amount)
    {
        if (isActiveAndEnabled && amount > 0)
            AddCharge(amount * chargePerDamagePoint);
    }

    public void AddCharge(int points)
    {
        currentUltimateCharge = Mathf.Clamp(
            currentUltimateCharge + points, 0, maxUltimateCharge);
    }

    private void Update()
    {
        if (ultimate == null || currentUltimateCharge >= maxUltimateCharge || ultimate.isExecuting) return;
        if (TryGetComponent<CombatHealth>(out var health) && health.IsDead) return;

        _chargeAccumulator += pointsPerSecond * Time.deltaTime;

        if (_chargeAccumulator >= 1f)
        {
            int toAdd = Mathf.FloorToInt(_chargeAccumulator);
            _chargeAccumulator -= toAdd;
            AddCharge(toAdd);
        }
    }

    public bool ConsumeCharge(int points)
    {
        if (currentUltimateCharge >= points)
        {
            currentUltimateCharge -= points;
            return true;
        }
        return false;
    }

    public int ultCharge()
    {
        if (maxUltimateCharge <= 0) return 0;
        return Mathf.RoundToInt(currentUltimateCharge / maxUltimateCharge * 100);
    }
}
