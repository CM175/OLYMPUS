using UnityEngine;

public class PlayerHealth : CombatHealth
{
    public Transform spawnPoint;
    [HideInInspector] public MatchManager matchManager;

    private void OnEnable() => PlayerRegistry.Register(transform);
    private void OnDisable() => PlayerRegistry.Unregister(transform);

    protected override void HandleDeath(GameObject attacker)
    {
        if (matchManager == null)
            matchManager = FindFirstObjectByType<MatchManager>();

        if (matchManager != null)
        {
            float charge = TryGetComponent<PlayerStats>(out var stats) ? stats.currentUltimateCharge : 0f;
            matchManager.RespawnPlayer(charge);
        }

        Destroy(gameObject);
    }
}
