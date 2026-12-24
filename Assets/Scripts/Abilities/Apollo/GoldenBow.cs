using UnityEngine;

public class GoldenBow : Attack
{
    public override bool HealsAllies => true;
    public override float ChargeDuration => maxChargeTime;
    public override float ShotSpeed => ProjectileSpeed(arrowPrefab);
    public override bool UsesGravity => true;
    public override float LaunchSpeed(float heldSeconds) =>
        arrowPrefab && arrowPrefab.TryGetComponent<SolarArrow>(out var arrow)
            ? arrow.SpeedAt(heldSeconds / Mathf.Max(.01f, ChargeDuration)) : ShotSpeed;
    [Header("Charge Settings")]
    public float maxChargeTime = 1.5f;
    private float _chargeStartTime;
    private bool _isCharging;

    [Header("Prefabs")]
    public GameObject arrowPrefab;

    public override void AbortHold() => _isCharging = false;

    public override void Cancel()
    {
        _isCharging = false;
        base.Cancel();
    }

    public override void OnPress()
    {
        _isCharging = true;
        _chargeStartTime = Time.time;
    }

    public override void OnRelease()
    {
        if (!_isCharging) return;
        _isCharging = false;
        if (!CanUse()) return;

        float chargeTime = Time.time - _chargeStartTime;
        float chargePercent = Mathf.Clamp01(chargeTime / maxChargeTime);
        RecordAttack(chargePercent);
        FireArrow(chargePercent);
        StartCooldown();

        _isCharging = false;
    }

    private void FireArrow(float chargePercent)
    {
        Transform root = transform.root;
        Vector3 spawnPos;
        Quaternion spawnRot;

        if (playerCamera != null)
        {
            spawnPos = playerCamera.transform.position + playerCamera.transform.forward;
            spawnRot = playerCamera.transform.rotation;
        }
        else
        {
            Vector3 aim = movementController != null ? movementController.GetAimDirection() : root.forward;
            spawnPos = root.position + Vector3.up * 1.5f + aim;
            spawnRot = Quaternion.LookRotation(aim);
        }

        AbilityVfx.Muzzle(spawnPos, spawnRot * Vector3.forward, AbilityVfx.Gold, 0.6f + chargePercent);

        GameObject arrow = Instantiate(arrowPrefab, spawnPos, spawnRot);
        SolarArrow arrowScript = arrow.GetComponent<SolarArrow>();
        arrowScript?.SetAttacker(root.gameObject, this);
        arrowScript?.SetCharge(chargePercent);
    }
}