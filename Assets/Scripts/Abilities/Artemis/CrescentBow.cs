using UnityEngine;

public class CrescentBow : Attack
{
    public override float ChargeDuration => maxChargeTime / Mathf.Max(0.01f, _ultChargeSpeedMultiplier);
    public override float ShotSpeed => ProjectileSpeed(arrowPrefab);
    public override bool UsesGravity => true;
    public override float LaunchSpeed(float heldSeconds) =>
        arrowPrefab && arrowPrefab.TryGetComponent<StormArrow>(out var arrow)
            ? arrow.SpeedAt(heldSeconds / Mathf.Max(.01f, ChargeDuration)) : ShotSpeed;
    [Header("Charge Settings")]
    public float maxChargeTime = 1.5f;
    private float _chargeStartTime;
    private bool _isCharging;

    [Header("Projectile")]
    public GameObject arrowPrefab;
    private bool _isUltActive = false;
    private float _ultChargeSpeedMultiplier = 1f;

    public void SetUltimateModifications(bool active, float chargeSpeedMultiplier = 2.5f)
    {
        _isUltActive = active;
        _ultChargeSpeedMultiplier = active ? chargeSpeedMultiplier : 1f;
    }

    public override void OnPress()
    {
        if (!CanUse()) return;
        _isCharging = true;
        _chargeStartTime = Time.time;
    }

    public override void OnRelease()
    {
        if (!_isCharging) return;
        _isCharging = false;
        if (!CanUse()) return;
        float heldDuration = Time.time - _chargeStartTime;
        float effectiveChargeTime = heldDuration * _ultChargeSpeedMultiplier;
        float chargePercent = Mathf.Clamp01(effectiveChargeTime / maxChargeTime);
        TryFireCharged(chargePercent);
        _isCharging = false;
    }

    private void TryFireCharged(float chargePercent)
    {
        RecordAttack(chargePercent);
        FireArrow(chargePercent);
        StartCooldown();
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
            Vector3 aimDir = movementController != null ? movementController.GetAimDirection() : root.forward;
            spawnPos = root.position + Vector3.up * 1.5f + aimDir;
            spawnRot = Quaternion.LookRotation(aimDir);
        }

        GameObject arrow = Instantiate(arrowPrefab, spawnPos, spawnRot);
        StormArrow stormArrow = arrow.GetComponent<StormArrow>();
        if (stormArrow != null)
        {
            stormArrow.SetAttacker(root.gameObject, this);
            stormArrow.SetCharge(chargePercent);
            stormArrow.piercesTargets = _isUltActive;
        }
    }

    public override void AbortHold() => _isCharging = false;

    public override void Cancel()
    {
        base.Cancel();
        _isCharging = false;
    }
}