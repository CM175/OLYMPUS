using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Olympus.Tests
{
    /// <summary>Exercise imported assets and real Unity collider queries in an isolated patch of space.</summary>
    public sealed class IntegrationTests
    {
        readonly Vector3 origin = new Vector3(1100, 250, 1000);
        GameObject root;
        GameCatalog data;
        Battle battle;

        sealed class Idle : ICommandSource
        {
            public Intent Read(HeroController hero, Battle model, float dt) => new Intent { Aim = hero.Aim };
        }
        [SetUp]
        public void SetUp()
        {
            data = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/Olympus/Content/GameCatalog.asset");
            Assert.IsNotNull(data);
            root = new GameObject("Olympus test fixtures");
            battle = new Battle(data, origin);
        }
        [TearDown]
        public void TearDown()
        {
            if (root) Object.DestroyImmediate(root);
            Physics.SyncTransforms();
        }
        HeroController Add(God god, Team team, float z)
        {
            var spawn = new GameObject("Test spawn").transform;
            spawn.SetParent(root.transform);
            spawn.position = origin + Vector3.forward * z;
            spawn.rotation = Quaternion.LookRotation(team == Team.Azure ? Vector3.forward : Vector3.back);
            var h = new HeroController(data.Find(god), team, battle.Heroes.Count, spawn, new Idle(), root.transform, 0);
            battle.Add(h); battle.LineupChanged();
            Physics.SyncTransforms();
            return h;
        }
        void Wall(float z)
        {
            var wall = new GameObject("Solid cover").AddComponent<BoxCollider>();
            wall.transform.SetParent(root.transform);
            wall.transform.position = origin + Vector3.up + Vector3.forward * z;
            wall.size = new Vector3(4, 4, .4f);
            Physics.SyncTransforms();
        }

        [Test]
        public void ImportedRosterResolvesAllFourKitsAndThreePairs()
        {
            int playable = 0;
            foreach (var h in data.heroes)
            {
                Assert.IsNotNull(h.Kit);
                if (!h.playable) continue;
                playable++;
                Assert.IsNotNull(h.weapon);
                Assert.IsNotNull(h.passive);
                Assert.IsNotNull(h.ultimate);
                Assert.That(h.abilities.Length, Is.InRange(2, 3));
                foreach (var a in h.abilities)
                {
                    Assert.Greater(a.cooldown, 0);
                    Assert.GreaterOrEqual(a.charges, 1);
                }
            }
            Assert.AreEqual(4, playable);
            Assert.AreEqual(3, data.synergies.Length);
            foreach (var s in data.synergies)
            {
                Assert.IsNotNull(data.Find(s.A));
                Assert.IsNotNull(data.Find(s.B));
            }
        }

        [Test]
        public void FriendlyCapsulesDoNotBlockWisdomButCoverDoes()
        {
            var actor = Add(God.Athena, Team.Azure, 0);
            Add(God.Hermes, Team.Azure, 2);
            var foe = Add(God.Zeus, Team.Ember, 7);
            Assert.IsTrue(actor.Skills.Cast(ActionSlot.Primary, default, battle));
            Assert.Less(foe.Life.Health, foe.Life.Max);
            float left = foe.Life.Health;
            Wall(4);
            actor.Skills.Tick(battle, 1);
            actor.Skills.Cast(ActionSlot.Primary, default, battle);
            Assert.AreEqual(left, foe.Life.Health);
        }
        [TestCase(false)]
        [TestCase(true)]
        public void BoltsSweepAgainstCapsulesAndCover(bool block)
        {
            var h = Add(God.Zeus, Team.Azure, 0);
            var foe = Add(God.Hermes, Team.Ember, 7);
            if (block) Wall(4);
            h.Skills.Cast(ActionSlot.Primary, default, battle);
            Assert.AreEqual(1, battle.Shots.Count);
            for (int i = 0; i < 10; i++) battle.Tick(.02f);
            Assert.AreEqual(0, battle.Shots.Count);
            Assert.AreEqual(!block, foe.Life.Health < foe.Life.Max);
        }
        [Test]
        public void HealingIsTargetGatedAndTheAuraExcludesSelf()
        {
            var actor = Add(God.Athena, Team.Azure, 0);
            var friend = Add(God.Achilles, Team.Azure, 5);
            Assert.AreEqual(1.25f, battle.Haste(friend));
            Assert.AreEqual(1, battle.Haste(actor));
            Assert.IsFalse(actor.Skills.Cast(ActionSlot.Second, default, battle));
            Assert.AreEqual(2, actor.Skills[ActionSlot.Second].Charges);
            friend.Life.Damage(new Hit(75, -1));
            Assert.IsTrue(actor.Skills.Cast(ActionSlot.Second, default, battle));
            Assert.AreEqual(friend.Life.Max, friend.Life.Health);
            Assert.AreEqual(75, actor.HealingDone);
        }
        [Test]
        public void LiveWaveFiresOnceThenLosesItsLinkOnDeath()
        {
            var actor = Add(God.Zeus, Team.Azure, 0);
            var partner = Add(God.Poseidon, Team.Azure, -5);
            var foe = Add(God.Hermes, Team.Ember, 6);
            battle.TryWave(actor);
            battle.TryWave(actor);
            Assert.AreEqual(32, foe.Life.Max - foe.Life.Health);
            battle.Fall(partner);
            Assert.IsFalse(battle.Synergies.Active(Team.Azure, PairEffect.StormTsunami));
            partner.Revival = .01f;
            battle.Tick(.02f);
            Assert.IsTrue(partner.Alive);
            Assert.IsTrue(battle.Synergies.Active(Team.Azure, PairEffect.StormTsunami));
        }
        [Test]
        public void BackstabDealsTripleFromBehind()
        {
            var actor = Add(God.Hermes, Team.Azure, 0);
            var foe = Add(God.Zeus, Team.Azure, 2);
            // Use an inverted spawn for the victim without mutating aim state.
            foe.Spawn.rotation = Quaternion.identity;
            battle.Fall(foe); foe.Revival = .01f;
            battle.Tick(.02f);
            foe.Effects.Clear();
            Physics.SyncTransforms();
            Assert.IsTrue(actor.Skills.Cast(ActionSlot.Second, default, battle));
            Assert.AreEqual(174, foe.Life.Max - foe.Life.Health);
        }
    }
}
