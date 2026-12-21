using System.Collections.Generic;
using UnityEngine;

namespace Olympus
{
    /// <summary>Local authoritative match. A fixed tick advances all actors, ordnance and the point.</summary>
    public sealed class Battle
    {
        public readonly GameCatalog Config;
        public readonly EventBus Bus = new EventBus();
        public readonly TempleMatch Match;
        public readonly SynergyResolver Synergies;
        public readonly Vector3 Point;
        public readonly List<HeroController> Heroes = new List<HeroController>(10);
        public readonly List<Shot> Shots = new List<Shot>();
        public readonly List<Storm> Storms = new List<Storm>();
        public HeroController Player => Heroes[0];
        readonly Dictionary<Collider, HeroController> bodies = new Dictionary<Collider, HeroController>();
        readonly RaycastHit[] hits = new RaycastHit[32];
        readonly Collider[] contacts = new Collider[16];
        const int World = 1, Bodies = 1 << CharacterMotor.BodyLayer;
        int first;

        public Battle(GameCatalog catalog, Vector3 point)
        {
            Config = catalog; Point = point;
            Match = new TempleMatch(Bus, catalog.captureTime, catalog.scoreGoal, catalog.timeLimit, catalog.overtime);
            Synergies = new SynergyResolver(catalog.synergies, Bus);
        }
        public void Add(HeroController h)
        {
            Heroes.Add(h);
            bodies.Add(h.Motor.Capsule, h);
        }
        public void LineupChanged() => Synergies.Resolve(Heroes);
        public bool InZone(HeroController h) => h.Alive && Mathf.Abs(h.Position.y - Point.y) < 3 &&
            HeroController.Flat(h.Position - Point).sqrMagnitude <= Config.captureRadius * Config.captureRadius;

        public void Tick(float dt)
        {
            if (Match.Phase == MatchPhase.Complete || dt <= 0) return;
            Physics.SyncTransforms();
            for (int i = 0; i < Heroes.Count; i++) Heroes[(i + first) % Heroes.Count].Step(this, dt);
            first = (first + 1) % Heroes.Count;
            AdvanceAttacks(dt);
            int blue = 0, red = 0;
            foreach (var h in Heroes)
                if (InZone(h)) { if (h.Team == Team.Azure) blue++; else red++; }
            Match.Tick(dt, blue, red);
        }

        public static bool Clear(Vector3 a, Vector3 b) =>
            !Physics.Linecast(a, b, World, QueryTriggerInteraction.Ignore);
        public static float Facing(HeroController h, Vector3 origin) =>
            Vector3.Dot(h.Forward, HeroController.Flat(origin - h.Position).normalized);

        public float Haste(HeroController recipient)
        {
            float bonus = 0;
            foreach (var ally in Heroes)
            {
                var passive = ally.Kit.passive;
                if (!ally.Alive || ally.Team != recipient.Team || recipient == ally || passive.trait != Trait.Recovery) continue;
                if ((ally.Center - recipient.Center).sqrMagnitude <= passive.radius * passive.radius)
                    bonus = Mathf.Max(bonus, passive.strength);
            }
            return 1 + bonus;
        }

        public HeroController FindAlly(HeroController h, AttackDefinition skill)
        {
            float best = .92f;
            HeroController choice = null;
            foreach (var ally in Heroes)
            {
                if (!ally.Alive || ally == h || ally.Team != h.Team) continue;
                if (skill.effect == Effect.Heal && ally.Life.Health >= ally.Life.Max) continue;
                if (skill.effect == Effect.Protect && ally.Life.Barrier >= skill.power) continue;
                Vector3 delta = ally.Center - h.Eye;
                float score = Vector3.Dot(h.Aim, delta.normalized);
                if (delta.sqrMagnitude > skill.range * skill.range || score <= best || !Clear(h.Eye, ally.Center)) continue;
                best = score; choice = ally;
            }
            return choice;
        }

        /// <summary>Filter allies before choosing the nearest solid. Include initial overlaps for close melee.</summary>
        public HeroController Trace(HeroController h, Vector3 from, Vector3 dir, float range, float radius, out Vector3 at) =>
            Trace(h, from, dir, range, radius, out at, out _);

        HeroController Trace(HeroController h, Vector3 from, Vector3 dir, float range, float radius,
                             out Vector3 at, out bool stopped)
        {
            stopped = false;
            int overlaps = Physics.OverlapSphereNonAlloc(from, Mathf.Max(.01f, radius), contacts, Bodies,
                                                       QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps; i++)
                if (bodies.TryGetValue(contacts[i], out var close) && close.Team != h.Team && close.Alive &&
                    Vector3.Dot(close.Center - from, dir) >= -.04f && Clear(from, close.Center))
                { at = from; stopped = true; return close; }
            int count = radius > 0 ?
                Physics.SphereCastNonAlloc(from, radius, dir, hits, range, World | Bodies, QueryTriggerInteraction.Ignore) :
                Physics.RaycastNonAlloc(from, dir, hits, range, World | Bodies, QueryTriggerInteraction.Ignore);
            float nearest = range;
            at = from + dir * range;
            HeroController victim = null;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance > nearest) continue;
                bodies.TryGetValue(hit.collider, out var candidate);
                if (candidate != null && (candidate.Team == h.Team || !candidate.Alive)) continue;
                // A wide melee sweep can begin inside a wall. Confirm the actual contact is visible.
                if (candidate != null && radius > .35f && !Clear(from, hit.point)) continue;
                nearest = hit.distance; stopped = true; at = hit.point; victim = candidate;
            }
            return victim;
        }

        public float Hit(HeroController source, HeroController victim, float power, Vector3 at,
                         Sound sound, bool precision = false, Vector3? origin = null)
        {
            if (!victim.Alive || source.Team == victim.Team || victim.Effects.Has(Status.Spawn)) return 0;
            var atk = Synergies.For(source.Team, source.God);
            var def = Synergies.For(victim.Team, victim.God);
            float bonus = atk.DamageBonus + source.Effects.Value(Status.Rally) + source.Effects.Value(Status.Fury)
                          + source.Effects.Value(Status.Strategy);
            if (precision && at.y - victim.Position.y >= 1.55f) power *= 1.5f + atk.PrecisionBonus;
            float incoming = (1 - def.Reduction) * (1 - victim.Effects.Value(Status.Strategy));
            float done = victim.Life.Damage(new Hit(power * (1 + bonus), Facing(victim, origin ?? source.Position), incoming));
            if (done <= 0) return 0;
            source.DamageDone += done;
            source.Skills.Ultimate.Charge(done * Config.damageCharge);
            Bus.Publish(new CombatCue(CueKind.Impact, source, victim, at, sound, done));
            if (!victim.Alive) Down(victim, source);
            return done;
        }
        public void Heal(HeroController source, HeroController target, float power)
        {
            if (source.Team != target.Team) return;
            float applied = target.Life.Heal(power);
            source.HealingDone += applied;
            source.Skills.Ultimate.Charge(applied * Config.healCharge);
            Bus.Publish(new CombatCue(CueKind.Heal, source, target, target.Center, Sound.Heal, applied));
        }
        public void Fall(HeroController h)
        {
            if (!h.Alive) return;
            h.Life.Damage(new Hit(h.Life.Health + h.Life.Barrier + 1, -1));
            Down(h, null);
        }
        void Down(HeroController h, HeroController killer)
        {
            h.Deaths++; h.Revival = Config.respawn;
            h.Motor.Capsule.enabled = false;
            h.Effects.Clear();
            if (killer != null) killer.Kills++;
            LineupChanged();
            Bus.Publish(new CombatCue(CueKind.Death, killer, h, h.Center, Sound.Roar));
        }

        public sealed class Shot
        {
            public HeroController Owner;
            public AttackDefinition Skill;
            public Vector3 Position, Direction, Origin;
            public float Left;
        }
        public sealed class Storm
        {
            public HeroController Owner;
            public AttackDefinition Skill;
            public Vector3 Center;
            public int Pulses;
            public float Next;
        }
        public void Fire(HeroController h, AttackDefinition skill)
        {
            Shots.Add(new Shot { Owner = h, Skill = skill, Direction = h.Aim,
                Position = h.Eye, Origin = h.Position, Left = skill.range });
        }
        public Vector3 PlaceStorm(HeroController h, AttackDefinition skill)
        {
            Trace(h, h.Eye, h.Aim, skill.range, 0, out var aim);
            Vector3 p = aim - h.Aim * .25f;
            if (Physics.Raycast(p + Vector3.up * .35f, Vector3.down, out var floor, 12, World))
                p = floor.point + Vector3.up * .9f;
            Storms.Add(new Storm { Owner = h, Skill = skill, Center = p,
                Pulses = Mathf.CeilToInt(skill.duration / Mathf.Max(.05f, skill.secondary)) });
            return p;
        }
        public void Area(HeroController owner, Vector3 center, float radius, float power, Sound sound)
        {
            foreach (var h in Heroes)
                if (h.Alive && h.Team != owner.Team && (h.Center - center).sqrMagnitude <= radius * radius &&
                    Clear(center, h.Center)) Hit(owner, h, power, h.Center, sound, false, center);
        }

        public void TryWave(HeroController hero)
        {
            float power = Synergies.For(hero.Team, hero.God).WaveDamage;
            if (power <= 0 || hero.WaveTimer > 0) return;
            hero.WaveTimer = Config.waveCooldown;
            Vector3 origin = hero.Center;
            Vector3 end = origin + hero.Forward * Config.waveRange;
            if (Physics.Raycast(origin, hero.Forward, out var wall, Config.waveRange, World)) end = wall.point;
            foreach (var h in Heroes)
            {
                if (!h.Alive || h.Team == hero.Team) continue;
                Vector3 delta = h.Center - origin;
                float t = Vector3.Dot(delta, hero.Forward);
                if (t > 0 && t <= Vector3.Distance(origin, end) &&
                    (delta - hero.Forward * t).magnitude <= Config.waveWidth && Clear(origin, h.Center))
                    Hit(hero, h, power, h.Center, Sound.Thunder);
            }
            Bus.Publish(new CombatCue(CueKind.Wave, hero, null, end, Sound.Thunder));
        }

        void AdvanceAttacks(float dt)
        {
            for (int i = Shots.Count - 1; i >= 0; i--)
            {
                var shot = Shots[i];
                var a = shot.Skill;
                float step = Mathf.Min(shot.Left, a.projectileSpeed * dt);
                Vector3 next = shot.Position + shot.Direction * step;
                var hit = Trace(shot.Owner, shot.Position, shot.Direction, step, a.radius, out var at, out bool stopped);
                shot.Left -= step;
                if (hit != null) Hit(shot.Owner, hit, a.power, at, a.sound, true, shot.Origin);
                if (stopped || shot.Left <= 0) Shots.RemoveAt(i);
                else shot.Position = next;
            }
            for (int i = Storms.Count - 1; i >= 0; i--)
            {
                var storm = Storms[i];
                storm.Next -= dt;
                while (storm.Next <= 0 && storm.Pulses > 0)
                {
                    Area(storm.Owner, storm.Center, storm.Skill.radius, storm.Skill.power, Sound.Thunder);
                    Bus.Publish(new CombatCue(CueKind.Pulse, storm.Owner, null, storm.Center, Sound.Thunder, 0, storm.Skill));
                    storm.Next += Mathf.Max(.05f, storm.Skill.secondary);
                    storm.Pulses--;
                }
                if (storm.Pulses == 0) Storms.RemoveAt(i);
            }
        }
    }
}
