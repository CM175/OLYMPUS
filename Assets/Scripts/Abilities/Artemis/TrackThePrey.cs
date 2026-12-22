using UnityEngine;

/// <summary>Mark the last damaged opponent while visible. Never reveal stealth or track through walls.</summary>
public class TrackThePrey : PassiveAbility, IEnemyHitListener
{
    [SerializeField] private float duration = 4f;
    private TeamMember marked;
    private CombatHealth targetHealth;
    private Camera view;
    private float until;
    private int ground;

    protected override void Activate()
    {
        if (Owner.TryGetComponent<PlayerHealth>(out _)) view = Owner.GetComponentInChildren<Camera>(true);
        ground = LayerMask.GetMask("Ground");
        isExecuting = false;
    }

    public void OnEnemyHit(GameObject enemy)
    {
        if (!enemy.TryGetComponent<TeamMember>(out marked)) return;
        targetHealth = enemy.GetComponent<CombatHealth>();
        until = Time.time + duration;
    }

    public float RememberUntil(Transform enemy) =>
        marked && marked.transform == enemy && !marked.Concealed && targetHealth && !targetHealth.IsDead ? until : 0f;

    private void OnGUI()
    {
        if (!view || !view.isActiveAndEnabled || !marked || Time.time >= RememberUntil(marked.transform)) return;
        Vector3 centre = marked.transform.position + Vector3.up * 1.25f;
        if (Physics.Linecast(view.transform.position, centre, ground, QueryTriggerInteraction.Ignore)) return;
        var pos = view.WorldToScreenPoint(centre + Vector3.up * 1.2f);
        if (pos.z <= 0) return;
        Color previous = GUI.color;
        GUI.color = new Color(.65f,.9f,1f);
        GUI.Label(new Rect(pos.x - 36f, Screen.height - pos.y, 88f, 23f), "MARKED");
        GUI.color = previous;
    }
}
