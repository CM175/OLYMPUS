using NUnit.Framework;
using UnityEngine;

// The gameplay scripts live in Assembly-CSharp, not the separate Olympus.Runtime prototype.
public sealed class CombatHealthTests
{
    private GameObject actor;
    private GameObject source;
    private PlayerStats stats;

    [SetUp]
    public void SetUp()
    {
        actor = new GameObject("Target");
        source = new GameObject("Source");
        stats = source.AddComponent<PlayerStats>();
        stats.maxUltimateCharge = 1000;
        stats.chargePerDamagePoint = 2;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(actor);
        Object.DestroyImmediate(source);
    }

    [TestCase(typeof(PlayerHealth))]
    [TestCase(typeof(EnemyHealth))]
    public void MitigationAndChargeUseActualHealthChanges(System.Type component)
    {
        var health = (CombatHealth)actor.AddComponent(component);
        health.ResetHealth();
        health.DamageReduction = 0.25f;
        int received = 0, prevented = 0;
        health.OnDamageReceived += (n, _) => received += n;
        health.OnDamageMitigated += (n, _) => prevented += n;
        health.TakeDamage(40, source);
        health.IsInvincible = true;
        health.TakeDamage(20, source);
        Assert.AreEqual(30, received);
        Assert.AreEqual(30, prevented);
        Assert.AreEqual(70, health.CurrentHealth);
        Assert.AreEqual(60, stats.currentUltimateCharge);

        health.ApplyHeal(80, source);
        health.ApplyHeal(80, source);
        Assert.AreEqual(100, health.CurrentHealth);
        Assert.AreEqual(120, stats.currentUltimateCharge);
    }

    [Test]
    public void FrontalArmorOnlyReducesIncomingFrontHits()
    {
        var health = actor.AddComponent<EnemyHealth>();
        var hero = actor.AddComponent<Hero>();
        hero.health = 100;
        hero.passiveAbility = actor.AddComponent<FrontalArmor>();
        health.OnHeroLoaded(hero);
        source.transform.position = Vector3.forward * 3;
        health.TakeDamage(20, source);
        Assert.AreEqual(85, health.CurrentHealth);
        source.transform.position = Vector3.back * 3;
        health.TakeDamage(20, source);
        health.TakeDamage(10, null);
        Assert.AreEqual(55, health.CurrentHealth);
    }

    [Test]
    public void LethalDamageIsCappedAndReportedOnceBeforeDeath()
    {
        var health = actor.AddComponent<EnemyHealth>();
        health.isTrainingDummy = true;
        health.ResetHealth();
        int damage = 0, deaths = 0;
        health.OnDamageReceived += (amount, _) => damage += amount;
        health.OnDied += killer =>
        {
            Assert.AreSame(source, killer);
            Assert.AreEqual(100, damage);
            deaths++;
        };
        health.DamageOverTime(150, 0f, source);
        health.TakeDamage(50, source);
        health.ApplyHeal(50, source);
        Assert.AreEqual(1, deaths);
        Assert.AreEqual(0, health.CurrentHealth);
        Assert.AreEqual(200, stats.currentUltimateCharge);
        health.ResetHealth();
        Assert.IsFalse(health.IsDead);
        Assert.AreEqual(100, health.CurrentHealth);
    }

    [Test]
    public void HeroWithoutUltimateCannotKeepPreviousChargeOrMultiplier()
    {
        var ability = source.AddComponent<AchillesFury>();
        ability.Initialize(stats);
        stats.AddCharge(60);
        stats.DamageMultiplier = 2f;
        stats.BindUltimate(null);
        stats.CreditHealthChange(20);
        Assert.IsNull(stats.ultimate);
        Assert.AreEqual(0, stats.currentUltimateCharge);
        Assert.AreEqual(0, stats.maxUltimateCharge);
        Assert.AreEqual(1, stats.DamageMultiplier);
    }

    [Test]
    public void NestedAttackRestoresOuterDamageSource()
    {
        using (new DamageContext(source))
        {
            using (new DamageContext(actor))
                Assert.AreSame(actor, DamageContext.CurrentAttacker);
            Assert.AreSame(source, DamageContext.CurrentAttacker);
        }
        Assert.IsNull(DamageContext.CurrentAttacker);
    }

    [Test]
    public void HymnHealsEachAlliedActorOnceRegardlessOfColliderCount()
    {
        var health = actor.AddComponent<EnemyHealth>();
        health.currentHealth = 10;
        actor.AddComponent<TeamMember>().team = Team.TeamA;
        source.AddComponent<TeamMember>().team = Team.TeamA;
        actor.AddComponent<BoxCollider>();
        actor.AddComponent<SphereCollider>();
        source.transform.position = actor.transform.position = new Vector3(1200, 800, 1200);
        Physics.SyncTransforms();
        var hymn = source.AddComponent<HymnOfRadiance>();
        hymn.healOrDamageDuration = 0;
        hymn.healAmount = 20;
        bool suppressed = AbilityVfx.Suppressed;
        try
        {
            AbilityVfx.Suppressed = true;
            hymn.Use();
        }
        finally { AbilityVfx.Suppressed = suppressed; }
        Assert.AreEqual(30, health.CurrentHealth);
        Assert.AreEqual(40, stats.currentUltimateCharge);
    }
}

public sealed class HealthEffectScheduleTests
{
    [TestCase(1, 0.016)]
    [TestCase(35, 0.033)]
    [TestCase(50, 0.28)]
    [TestCase(60, 2.5)]
    public void OvershootingLastFrameSpendsExactlyTheBudget(int total, double step)
    {
        var schedule = new HealthEffectSchedule(total, 1);
        int amount = 0;
        for (int i = 0; i < 100 && !schedule.Complete; i++)
            amount += schedule.Advance(step);
        Assert.IsTrue(schedule.Complete);
        Assert.AreEqual(total, amount);
        Assert.AreEqual(0, schedule.Advance(10));
    }

    [Test]
    public void FractionsAccumulateAcrossFramesAndPausingIssuesNothing()
    {
        var schedule = new HealthEffectSchedule(3, 1);
        Assert.AreEqual(0, schedule.Advance(0.25));
        Assert.AreEqual(1, schedule.Advance(0.25));
        Assert.AreEqual(0, schedule.Advance(0));
        Assert.AreEqual(2, schedule.Advance(0.75));
    }
}
