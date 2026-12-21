using UnityEngine;
using UnityEngine.Events;

public class EnemyHealth : CombatHealth
{
    [Tooltip("Training owns respawns. Keep the actor in the scene after death.")]
    public bool isTrainingDummy;
    [HideInInspector] public Transform spawnPoint;
    [HideInInspector] public MatchManager matchManager;
    [HideInInspector] public Hero heroPrefab;
    [HideInInspector] public Team team;
    public UnityEvent<GameObject> OnDeathWithKiller;

    protected override void HandleDeath(GameObject attacker)
    {
        OnDeathWithKiller?.Invoke(attacker);
        if (isTrainingDummy) return;

        if (matchManager == null)
            matchManager = FindFirstObjectByType<MatchManager>();
        if (matchManager != null && heroPrefab != null && spawnPoint != null)
        {
            float charge = TryGetComponent<PlayerStats>(out var stats) ? stats.currentUltimateCharge : 0f;
            matchManager.RespawnAI(heroPrefab, team, spawnPoint, charge);
        }
        Destroy(gameObject);
    }
}
