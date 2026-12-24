using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Zeus' mobile lightning sphere. The detached shield cannot count as a character hitbox.</summary>
public class LightningBarrier : Ability
{
    internal override CastRule BotRule =>
        new CastRule(CastNeed.Free, 0, CastEffect.Block, window: duration);

    public float duration = 4f;
    public int contactDamage = 10;

    private GameObject bubble;
    private IDamageable health;
    private float expires;

    protected override void Activate()
    {
        if (!vfxPrefab || !vfxPrefab.GetComponent<ShotBarrier>() ||
            !vfxPrefab.GetComponent<SphereCollider>() || !vfxPrefab.GetComponent<BarrierDamage>())
        {
            Debug.LogError("Lightning Barrier needs a sphere with ShotBarrier and BarrierDamage.", this);
            isExecuting = false;
            return;
        }

        GameObject wearer = Owner;
        health = wearer.GetComponent<IDamageable>();
        expires = Time.time + duration;
        bubble = Instantiate(vfxPrefab, wearer.transform.position + Vector3.up, wearer.transform.rotation);
        if (bubble.scene != wearer.scene) SceneManager.MoveGameObjectToScene(bubble, wearer.scene);
        var barrier = bubble.GetComponent<ShotBarrier>();
        barrier.Bind(wearer);
        barrier.CreditTo(this);
        bubble.GetComponent<BarrierDamage>().damage = contactDamage;
    }

    private void FixedUpdate()
    {
        if (bubble) Follow();
    }

    private void LateUpdate()
    {
        if (!isExecuting) return;
        if (!bubble || Time.time >= expires || (health != null && health.IsDead) ||
            (movementController != null && movementController.IsStunned))
        {
            Cancel();
            return;
        }
        Follow();
    }

    private void Follow()
    {
        Transform wearer = transform.root;
        bubble.transform.SetPositionAndRotation(wearer.position + Vector3.up, wearer.rotation);
    }

    public override void Cancel()
    {
        if (bubble)
        {
            // Deregister immediately, before Unity's deferred Destroy.
            bubble.SetActive(false);
            Destroy(bubble);
            bubble = null;
        }
        if (isExecuting) StartCooldown();
    }

    private void OnDisable() => Cancel();
}
