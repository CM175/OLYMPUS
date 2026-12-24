using UnityEngine;

public class MoonlightTrapAbility : Ability
{
    internal override CastRule BotRule =>
        new CastRule(CastNeed.Free, 0, CastEffect.Control, window: float.PositiveInfinity);

    public GameObject trapPrefab;
    public GameObject spawnedTrap;

    private Vector3 spawnPos;
    private Quaternion spawnRot;

    protected override bool CanUse()
    {
        if (!base.CanUse() || !trapPrefab) return false;
        Transform root = transform.root;

        if (playerCamera != null)
        {
            spawnPos = playerCamera.transform.position + playerCamera.transform.forward;
            spawnRot = playerCamera.transform.rotation;
        }
        else
        {
            Vector3 aim = movementController != null ? movementController.GetAimDirection() : root.forward;
            spawnPos = root.position + Vector3.up * 0.5f + aim;
            spawnRot = Quaternion.LookRotation(aim);
        }

        var origin = playerCamera ? playerCamera.transform.position : root.position + Vector3.up * .5f;
        int ground = LayerMask.GetMask("Ground");
        if (Physics.Linecast(origin, spawnPos, ground, QueryTriggerInteraction.Ignore) ||
            (trapPrefab.TryGetComponent<BoxCollider>(out var box) &&
             Physics.CheckBox(spawnPos + spawnRot * box.center, box.size * .5f, spawnRot, ground, QueryTriggerInteraction.Ignore)))
            return false;
        return true;
    }

    protected override void Activate()
    {
        if (spawnedTrap != null)
        {
            spawnedTrap.SetActive(false);
            Destroy(spawnedTrap);
        }

        spawnedTrap = Instantiate(trapPrefab, spawnPos, spawnRot);
        MoonlightTrap trap = spawnedTrap.GetComponent<MoonlightTrap>();
        if (trap != null)
        {
            trap.SetAttacker(Owner, this);
        }
        StartCooldown();
    }

    private void OnDestroy()
    {
        if (spawnedTrap != null)
        {
            Destroy(spawnedTrap.gameObject);
        }
    }
}