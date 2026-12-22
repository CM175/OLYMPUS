using UnityEngine;

public enum Team { TeamA, TeamB }

public class TeamMember : MonoBehaviour
{
    public Team team;
    public bool Concealed { get; set; }
    public TrainingArena Arena { get; internal set; }

    public float LastAttackTime { get; private set; } = -100f;
    public Vector3 LastSound { get; private set; }

    public void SignalAttack()
    {
        if (Concealed) return;
        LastAttackTime = Time.time;
        // Only a coarse cell is audible through cover, never a live enemy transform.
        Vector3 pos = transform.position;
        LastSound = new Vector3(Mathf.Round(pos.x / 5f) * 5f, pos.y, Mathf.Round(pos.z / 5f) * 5f);
    }

    public void ResetSound() => LastAttackTime = -100f;

    // Helper method to check if another object is an enemy
    public bool IsEnemy(GameObject other)
    {
        if (other.transform.root.TryGetComponent<TeamMember>(out var otherTeam))
        {
            return Arena == otherTeam.Arena && otherTeam.team != team;
        }
        return false;
    }
}