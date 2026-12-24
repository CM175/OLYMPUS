using System.Collections;
using UnityEngine;

public class SoulChain : Ability, IInitializable
{
    internal override CastRule BotRule =>
        new CastRule(CastNeed.Enemy, chainRange, CastEffect.Control | CastEffect.Damage, .94f);

    [Header("Chain Projectile")]
    [SerializeField] private float chainSpeed = 90f;
    [SerializeField] private float chainRange = 20f;
    [SerializeField] private float chainRadius = 0.4f;

    [Header("Tether")]
    [SerializeField] private float tetherDuration = 1.6f;
    [SerializeField] private float breakDistance = 26f;   // tether snaps if the target gets dragged/knocked this far
    [SerializeField] private int hitDamage = 50;

    [Header("Visuals (optional LineRenderer prefab)")]
    [SerializeField] private LineRenderer chainLine;

    private Transform _rootTransform;
    private LineRenderer _line;
    private Transform _victim;
    private IMovementController _victimMove;
    private float _nextVfx;

    public void Initialize(GameObject playerRoot)
    {
        _rootTransform = playerRoot.transform;
    }

    protected override void Activate()
    {
        if (_rootTransform == null) _rootTransform = transform.root;
        StartCoroutine(ChainRoutine());
    }

    private IEnumerator ChainRoutine()
    {
        TeamMember myTeam = _rootTransform.GetComponent<TeamMember>();
        Vector3 end = playerCamera != null ? playerCamera.transform.position : _rootTransform.position + Vector3.up * 1.5f;
        Vector3 dir = playerCamera != null
            ? playerCamera.transform.forward
            : (movementController != null ? movementController.GetAimDirection() : _rootTransform.forward);
        dir.Normalize();

        if (chainLine != null)
        {
            _line = Instantiate(chainLine);
            _line.useWorldSpace = true;
            _line.positionCount = 2;
            _line.enabled = true;
        }

        // 1. Fly the chain end forward until it hits an enemy or level geometry
        float travelled = 0f;
        Transform victim = null;
        bool hasHit = false;
        exclusiveState = true;
        while (travelled < chainRange && victim == null && !hasHit)
        {
            
            float step = Mathf.Min(chainSpeed * Time.deltaTime, chainRange - travelled);

            if (ShotBarrier.Intercept(Owner, end, end + dir * step, out Vector3 block, hitDamage))
            {
                DrawChain(block);
                yield return null;
                break;
            }

            foreach (var hit in Physics.OverlapCapsule(end, end + dir * step, chainRadius, AbilityPhysics.HittableMask))
            {
                if (hit.TryGetComponent<ShotBarrier>(out _)) continue;
                Transform r = hit.transform.root;
                if (r == _rootTransform) continue;

                if (r.TryGetComponent<TeamMember>(out var tm))
                {
                    // characters: pass through allies and the dead, stop on the first valid enemy
                    if (!IsValidTarget(r, myTeam)) continue;
                    victim = r; 
                }
                else
                {
                    victim = null; 
                }
                hasHit = true; 
                break;   // geometry
            }

            end += dir * step;
            travelled += step;
            DrawChain(end);
            yield return null;
        }

        if (victim == null)
        {
            Debug.Log("Soulchain missed: no valid target hit.");
            DestroyLine();
            StartCooldown();   // missed: cooldown is spent, like a real skillshot
            yield break;
        }

        
        // 2. Tether: hold the target and block their movement abilities
        _victim = victim;
        _victimMove = victim.GetComponent<IMovementController>();
        IDamageable dmg = victim.GetComponent<IDamageable>();
        AbilityManager victimAbilities = victim.GetComponent<AbilityManager>();
        Vector3 impactPoint = victim.position + Vector3.up;

        if (hitDamage > 0) Deal(dmg, hitDamage);
        _victimMove?.HaltVelocity();
        _victimMove?.Root(tetherDuration + 0.1f);
        if (_victimMove != null && !dmg.IsDead && _victimMove.IsRooted) ReportEffect(CastEffect.Control, CastId);
        BlockMobility(victimAbilities, tetherDuration);
        AbilityVfx.Impact(impactPoint, AbilityVfx.Violet, 1f);
        AbilityVfx.Aura(victim, AbilityVfx.Violet, tetherDuration, 0.6f);
        StartCooldown();

        StartCoroutine(TetherRoutine(victimAbilities, impactPoint, dmg));
        
    }

    private IEnumerator TetherRoutine(AbilityManager victimAbilities, Vector3 impactPoint, IDamageable dmg)
    {
        float t = 0f;
        float nextBlock = 0f;
        bool brokeEarly = false;
        while (t < tetherDuration)
        {
            if (_victim == null || dmg == null || dmg.IsDead) { brokeEarly = true; break; }
            if (movementController != null && movementController.IsStunned) { brokeEarly = true; break; }
            if (Vector3.Distance(_rootTransform.position, _victim.position) > breakDistance) { brokeEarly = true; break; }

            if (Time.time >= nextBlock)
            {
                BlockMobility(victimAbilities, tetherDuration - t);   // re-applies in case they swapped/respawned abilities
                nextBlock = Time.time + 0.1f;
            }

            DrawChain(impactPoint, _victim.position + Vector3.up);
            t += Time.deltaTime;
            yield return null;
        }

        if (brokeEarly) ReleaseVictim();
        DestroyLine();
        _victim = null;
        _victimMove = null;
    }

    private bool IsValidTarget(Transform victimRoot, TeamMember myTeam)
    {
        if (victimRoot == _rootTransform) return false;
        if (myTeam != null && !myTeam.IsEnemy(victimRoot.gameObject)) return false;
        IDamageable d = victimRoot.GetComponent<IDamageable>();
        return d != null && !d.IsDead;
    }

    // Puts the target's mobility ability on cooldown for the tether, and cancels it if it's mid-dash.
    private static void BlockMobility(AbilityManager am, float duration)
    {
        Ability m = am != null ? am.mobilityAbility : null;
        if (m == null || duration <= 0f) return;
        if (m.isExecuting) m.Cancel();
        float end = Time.time + duration;
        if (m.lastUsedTime + m.cooldown < end) m.lastUsedTime = end - m.cooldown;
    }

    private void DrawChain(Vector3 end) => DrawChain(_rootTransform.position + Vector3.up * 1.2f, end);
    private void DrawChain(Vector3 start, Vector3 end)
    {

        if (_line != null)
        {
            _line.SetPosition(0, start);
            _line.SetPosition(1, end);
        }
        else if (Time.time >= _nextVfx)
        {
            _nextVfx = Time.time + 0.05f;
            AbilityVfx.Bolt(start, end, AbilityVfx.Violet, chainRadius, 0.08f, 0f);
        }
    }

    private void DestroyLine()
    {
        if (_line != null) { Destroy(_line.gameObject); _line = null; }
    }

    private void ReleaseVictim()
    {
        if (_victim != null && _victimMove != null)
            _victimMove.Unroot();
    }

    public override void Cancel()
    {
        ReleaseVictim();
        DestroyLine();
        _victim = null;
        _victimMove = null;
        base.Cancel();
    }

    private void OnDisable()
    {
        ReleaseVictim();
        DestroyLine();
    }

    private void OnDrawGizmosSelected()
    {
        if (_rootTransform == null) return;
        Vector3 end = _rootTransform.position + Vector3.up * 1.5f;
        Vector3 dir = playerCamera != null ? playerCamera.transform.forward : _rootTransform.forward;
        Gizmos.color = Color.magenta;
        
        Transform root = transform.root;
        Vector3 point1 = end + dir * chainRadius;
        Vector3 point2 = end + dir * chainRange;

        Gizmos.DrawWireSphere(point1, chainRadius);
        Gizmos.DrawWireSphere(point2, chainRadius);
        Gizmos.DrawLine(point1 + root.up * chainRadius, point2 + root.up * chainRadius);
        Gizmos.DrawLine(point1 - root.up * chainRadius, point2 - root.up * chainRadius);
        Gizmos.DrawLine(point1 + root.right * chainRadius, point2 + root.right * chainRadius);
        Gizmos.DrawLine(point1 - root.right * chainRadius, point2 - root.right * chainRadius);
    }
}