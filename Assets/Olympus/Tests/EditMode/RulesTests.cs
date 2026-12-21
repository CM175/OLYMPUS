using NUnit.Framework;

namespace Olympus.Tests
{
    /// <summary>Pure simulation tests, runnable in Unity EditMode or with NUnit outside the engine.</summary>
    public sealed class RulesTests
    {
        const float Tolerance = .0002f;

        [Test]
        public void TwoChargesRefillSeriallyWithOvershoot()
        {
            var a = new AbilityState(4, 2);
            Assert.IsTrue(a.TrySpend());
            Assert.AreEqual(AbilityPhase.Recovering, a.Phase);
            a.Tick(1);
            Assert.IsTrue(a.TrySpend());
            Assert.IsFalse(a.TrySpend());
            a.Tick(4);
            Assert.AreEqual(1, a.Charges);
            Assert.AreEqual(3, a.Remaining, Tolerance);
            a.Tick(50);
            Assert.AreEqual(2, a.Charges);
            a.TrySpend();
            Assert.AreEqual(4, a.Remaining, Tolerance);
        }

        [Test]
        public void CooldownAcceptsHasteAndIgnoresNegativeTime()
        {
            var a = new AbilityState(5);
            a.TrySpend(); a.Tick(-10);
            Assert.AreEqual(5, a.Remaining);
            for (int i = 0; i < 200; i++) a.Tick(.02f, 1.25f);
            Assert.IsTrue(a.Ready);
        }

        [Test]
        public void UltimateRequiresBothCooldownAndEnergy()
        {
            var a = new AbilityState(4, 1, true);
            Assert.IsFalse(a.TrySpend());
            a.Charge(200);
            Assert.AreEqual(100, a.Energy);
            Assert.IsTrue(a.TrySpend());
            Assert.AreEqual(0, a.Energy);
            a.Charge(100);
            Assert.IsFalse(a.TrySpend());
            a.Tick(4);
            Assert.IsTrue(a.TrySpend());
        }

        [TestCase(1f, 70f)]
        [TestCase(.5f, 70f)]
        [TestCase(.49f, 100f)]
        [TestCase(-1f, 100f)]
        public void FrontalArcIsInclusive(float dot, float expected)
        {
            var v = new Vitality(305, .3f, .5f);
            Assert.AreEqual(expected, v.Damage(new Hit(100, dot)), Tolerance);
        }

        [Test]
        public void MitigationPrecedesAbsorptionAndHealingClamps()
        {
            var v = new Vitality(305, .3f);
            v.Protect(40, 2);
            v.Damage(new Hit(100, 1, .8f));
            Assert.AreEqual(0, v.Barrier);
            Assert.AreEqual(289, v.Health, Tolerance);
            Assert.AreEqual(16, v.Heal(100), Tolerance);
            Assert.AreEqual(0, v.Heal(-20));
        }

        [Test]
        public void BarrierExpiryAndDeathCannotBeBypassed()
        {
            var v = new Vitality(100);
            v.Protect(80, 2); v.Protect(20, 5);
            Assert.AreEqual(80, v.Barrier);
            v.Tick(2);
            Assert.AreEqual(0, v.Barrier);
            Assert.AreEqual(100, v.Damage(new Hit(800, 0)));
            Assert.AreEqual(0, v.Heal(100));
            v.Protect(100, 2);
            Assert.AreEqual(0, v.Barrier);
            v.Reset();
            Assert.IsTrue(v.Alive);
        }

        [Test]
        public void FuryCleansesAndRejectsStunUntilItExpires()
        {
            var effects = new Effects();
            effects.Grant(Status.Stun, .8f);
            effects.Grant(Status.Fury, 2, .4f);
            effects.Grant(Status.Stun, .8f);
            Assert.IsFalse(effects.Has(Status.Stun));
            effects.Tick(2);
            effects.Grant(Status.Stun, .8f);
            Assert.IsTrue(effects.Has(Status.Stun));
        }

        sealed class Member : ISynergyContributor
        {
            public God God { get; }
            public Team Team { get; set; }
            public bool Alive { get; set; } = true;
            public Member(God god, Team team = Team.Azure) { God = god; Team = team; }
        }
        sealed class Rule : ISynergyRule
        {
            public God A { get; set; }
            public God B { get; set; }
            public PairEffect Effect { get; set; }
            public float Strength { get; set; }
            public float Defense { get; set; }
        }
        static SynergyResolver Pairs(EventBus bus) => new SynergyResolver(new ISynergyRule[] {
            new Rule { A = God.Zeus, B = God.Poseidon, Effect = PairEffect.StormTsunami, Strength = 32 },
            new Rule { A = God.Athena, B = God.Ares, Effect = PairEffect.WarStrategy, Strength = .1f, Defense = .1f },
            new Rule { A = God.Apollo, B = God.Artemis, Effect = PairEffect.TwinHunt, Strength = .35f }
        }, bus);

        [Test]
        public void CrossTeamPairsDoNotActivateAndDuplicatesDoNotStack()
        {
            var bus = new EventBus();
            var r = Pairs(bus);
            int changes = 0;
            bus.Listen<PairChanged>(e => changes++);
            var group = new[] { new Member(God.Zeus), new Member(God.Poseidon, Team.Ember), new Member(God.Zeus) };
            r.Resolve(group);
            Assert.AreEqual(0, changes);
            group[1].Team = Team.Azure;
            r.Resolve(group); r.Resolve(group);
            Assert.AreEqual(1, changes);
            Assert.AreEqual(32, r.For(Team.Azure, God.Zeus).WaveDamage);
            Assert.AreEqual(0, r.For(Team.Azure, God.Hermes).WaveDamage);
            group[0].Alive = false;
            r.Resolve(group);
            Assert.AreEqual(1, changes);
            group[1].Alive = false;
            r.Resolve(group);
            Assert.AreEqual(2, changes);
            Assert.AreEqual(0, r.For(Team.Azure, God.Zeus).WaveDamage);
        }

        [Test]
        public void WarBuffIsTeamwideAndHuntOnlyAppliesToTheTwins()
        {
            var r = Pairs(new EventBus());
            r.Resolve(new[] { new Member(God.Athena), new Member(God.Ares), new Member(God.Artemis), new Member(God.Apollo) });
            var ally = r.For(Team.Azure, God.Hermes);
            Assert.AreEqual(.1f, ally.DamageBonus);
            Assert.AreEqual(.1f, ally.Reduction);
            Assert.AreEqual(0, ally.PrecisionBonus);
            Assert.AreEqual(.35f, r.For(Team.Azure, God.Apollo).PrecisionBonus);
            Assert.AreEqual(.35f, r.For(Team.Azure, God.Artemis).PrecisionBonus);
            Assert.AreEqual(0, r.For(Team.Ember, God.Apollo).DamageBonus);
        }

        [Test]
        public void ContestFreezesCaptureAndEmptyDoesNotFlip()
        {
            var m = new TempleMatch(new EventBus());
            m.Tick(3, 4, 0);
            m.Tick(20, 1, 5);
            Assert.IsTrue(m.Contested);
            m.Tick(3, 0, 0);
            Assert.AreEqual(.5f, m.Progress, Tolerance);
            Assert.AreEqual(Team.None, m.Owner);
            Assert.AreEqual(0, m.Score(Team.Azure));
        }

        [Test]
        public void CaptureScoresOnlySurplusTimeAndContestStopsIncome()
        {
            var m = new TempleMatch(new EventBus());
            m.Tick(7.5f, 1, 0);
            Assert.AreEqual(1.5f, m.Score(Team.Azure), Tolerance);
            m.Tick(5, 1, 1);
            Assert.AreEqual(1.5f, m.Score(Team.Azure), Tolerance);
            m.Tick(2, 0, 0);
            Assert.AreEqual(3.5f, m.Score(Team.Azure), Tolerance);
            m.Tick(6, 0, 1);
            Assert.AreEqual(Team.None, m.Owner);
            Assert.AreEqual(0, m.Progress, Tolerance);
            m.Tick(8, 0, 5);
            Assert.AreEqual(Team.Ember, m.Owner);
            Assert.AreEqual(2, m.Score(Team.Ember), Tolerance);
        }

        [Test]
        public void DefendersScoreWhileRepairingAnOwnedPoint()
        {
            var match = new TempleMatch(new EventBus());
            match.Tick(6, 1, 0);
            match.Tick(2, 0, 1);
            match.Tick(1, 1, 0);
            Assert.AreEqual(1, match.Score(Team.Azure));
            Assert.AreEqual(5f / 6f, match.Progress, Tolerance);
        }

        [Test]
        public void TickPartitionDoesNotChangeFlipMath()
        {
            var a = new TempleMatch(new EventBus());
            var b = new TempleMatch(new EventBus());
            a.Tick(9, 2, 0); a.Tick(19, 0, 3);
            for (int i = 0; i < 450; i++) b.Tick(.02f, 2, 0);
            for (int i = 0; i < 950; i++) b.Tick(.02f, 0, 3);
            Assert.AreEqual(a.Owner, b.Owner);
            foreach (Team t in new[] { Team.Azure, Team.Ember })
                Assert.AreEqual(a.Score(t), b.Score(t), Tolerance);
        }

        [Test]
        public void TenMinuteGoalFinishesOnceAndStopsAllTicks()
        {
            var bus = new EventBus();
            int completed = 0;
            var subscription = bus.Listen<MatchChanged>(e => { if (e.Phase == MatchPhase.Complete) completed++; });
            var m = new TempleMatch(bus);
            for (int i = 0; i < 30302; i++) m.Tick(.02f, 1, 0);
            Assert.AreEqual(Team.Azure, m.Winner);
            Assert.AreEqual(600, m.Score(Team.Azure));
            m.Tick(300, 0, 5);
            Assert.AreEqual(1, completed);
            Assert.AreEqual(0, m.Score(Team.Ember));
            subscription.Dispose(); subscription.Dispose();
        }

        [Test]
        public void ContestedTimeoutExtendsUntilLeaderClears()
        {
            var m = new TempleMatch(new EventBus(), 2, 10, 6, 4);
            m.Tick(4, 0, 1);
            m.Tick(2, 1, 1);
            Assert.AreEqual(MatchPhase.Overtime, m.Phase);
            m.Tick(.1f, 0, 1);
            Assert.AreEqual(Team.Ember, m.Winner);
        }

        [Test]
        public void EmptyOvertimeIsABoundedDraw()
        {
            var m = new TempleMatch(new EventBus(), 2, 10, 6, 4);
            m.Tick(11, 0, 0);
            Assert.AreEqual(MatchPhase.Complete, m.Phase);
            Assert.AreEqual(Team.None, m.Winner);
        }

        [Test]
        public void BusDisposalStopsNotifications()
        {
            var bus = new EventBus();
            int total = 0;
            var sub = bus.Listen<int>(n => total += n);
            bus.Publish(2); sub.Dispose(); bus.Publish(3);
            Assert.AreEqual(2, total);
        }
    }
}
