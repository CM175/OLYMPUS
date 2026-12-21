using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Olympus
{
    /// <summary>Read-only presentation adapter. Pooled traces and projectiles never own hit logic.</summary>
    internal sealed class BattleView : IDisposable
    {
        readonly ArenaLayout arena;
        readonly Battle battle;
        readonly Transform root, hands, seal;
        readonly List<Avatar> avatars = new List<Avatar>();
        readonly List<Transform> shots = new List<Transform>();
        readonly Transform[] flashes = new Transform[112];
        readonly float[] expires = new float[112];
        readonly AudioClip[] clips = new AudioClip[7];
        readonly AudioSource speaker;
        readonly IDisposable cues, matchEvents;
        readonly float[] lastSound = new float[7];
        float recoil, clock;
        int cursor;
        public float HitTime, HurtTime, HealTime, FeedTime;
        public string Feed;
        public float LastDamage;
        public BattleView(ArenaLayout a, Battle model, Transform parent)
        {
            arena = a; battle = model; root = parent;
            for (int i = 1; i < model.Heroes.Count; i++) avatars.Add(new Avatar(model.Heroes[i], a));
            hands = Relics.Root(a.eyes.transform, "First person / weapon socket");
            hands.localScale = Vector3.one * .44f;
            Relics.Weapons(hands, a, model.Player.Kit.weapon.effect, a.cyan);
            seal = Relics.Ring(root, a.glow, a.catalog.captureRadius - .24f, .067f, 32);
            seal.position = model.Point + Vector3.up * .11f;
            speaker = parent.gameObject.AddComponent<AudioSource>();
            speaker.spatialBlend = 0; speaker.playOnAwake = false;
            for (int i = 0; i < clips.Length; i++) clips[i] = Synthesize((Sound)i);
            cues = model.Bus.Listen<CombatCue>(OnCue);
            matchEvents = model.Bus.Listen<MatchChanged>(OnMatch);
        }
        public void Dispose()
        {
            cues.Dispose(); matchEvents.Dispose();
            if (hands) Object.Destroy(hands.gameObject);
            if (speaker) speaker.Stop();
            foreach (var clip in clips) if (clip) Object.Destroy(clip);
        }
        void OnMatch(MatchChanged change)
        {
            Material mat = change.Contested || change.Owner == Team.None ? arena.glow :
                change.Owner == Team.Azure ? arena.cyan : arena.coral;
            foreach (var part in seal.GetComponentsInChildren<Renderer>()) part.sharedMaterial = mat;
            Play(Sound.Capture, .35f);
        }
        void Trace(Vector3 a, Vector3 b, Material m, float width, float seconds)
        {
            cursor = (cursor + 1) % flashes.Length;
            Transform t = flashes[cursor];
            if (!t) t = flashes[cursor] = Relics.Piece(root, m, Vector3.zero, Vector3.one);
            t.gameObject.SetActive(true); t.GetComponent<Renderer>().sharedMaterial = m;
            Relics.Stretch(t, a, b, width);
            expires[cursor] = clock + seconds;
        }
        void OnCue(CombatCue e)
        {
            HeroController p = battle.Player;
            bool own = e.Source == p;
            bool local = e.Target == p || own;
            float d = Vector3.Distance(e.Position, p.Position);
            if (local || d < 24) Play(e.Sound, local ? .35f : Mathf.Clamp01(1 - d / 24) * .11f);
            Material light = e.Source != null && e.Source.Team == Team.Ember ? arena.coral : arena.cyan;
            switch (e.Kind)
            {
                case CueKind.Cast:
                    if (own) recoil = 1;
                    if (e.Skill.effect == Effect.Wisdom || e.Skill.effect == Effect.Protect)
                        Trace(e.Source.Eye - Vector3.up * .17f + e.Source.Forward * .45f, e.Position, light, .05f, .095f);
                    break;
                case CueKind.Impact:
                    if (own) { HitTime = .18f; LastDamage = e.Amount; }
                    if (e.Target == p) HurtTime = .32f;
                    else Trace(e.Position - Vector3.up * .11f, e.Position + Vector3.up * .11f, arena.glow, .17f, .095f);
                    break;
                case CueKind.Heal:
                    if (e.Target == p || own) HealTime = .48f;
                    Trace(e.Source.Center, e.Position, arena.green, .065f, .23f);
                    Trace(e.Position, e.Position + Vector3.up * 2, arena.green, .24f, .25f);
                    break;
                case CueKind.Death:
                    Feed = (e.Source == null ? "THE ABYSS" : e.Source.God.ToString().ToUpperInvariant()) +
                           "    /    " + e.Target.God.ToString().ToUpperInvariant();
                    FeedTime = 3;
                    break;
                case CueKind.Pulse:
                    for (int i = 0; i < 8; i++)
                    {
                        var q = Quaternion.Euler(0, i * 45 + clock * 57, 0);
                        var edge = e.Position + q * Vector3.forward * e.Skill.radius;
                        Trace(edge, edge + Vector3.up * 8 + q * Vector3.right, light, .11f, .22f);
                        Trace(e.Position + Vector3.up * 10, edge, arena.glow, .047f, .115f);
                    }
                    break;
                case CueKind.Wave:
                    for (int i = -2; i <= 2; i++)
                    {
                        var side = Vector3.Cross(Vector3.up, e.Source.Forward) * i;
                        Trace(e.Source.Center + side, e.Position + side, arena.cyan, .17f, .22f);
                    }
                    break;
            }
        }

        public void Draw(Quaternion aim, float dt)
        {
            clock += dt; HitTime -= dt; HurtTime -= dt; FeedTime -= dt; HealTime -= dt;
            var p = battle.Player;
            var cam = arena.eyes.transform;
            if (p.Alive) cam.SetPositionAndRotation(p.Eye, aim);
            else
            {
                cam.position = new Vector3(5, 10, -13);
                cam.LookAt(battle.Point + Vector3.up * 1.5f);
            }
            foreach (var avatar in avatars) avatar.Draw(clock, p.Team);
            hands.gameObject.SetActive(p.Alive && !p.Effects.Has(Status.Veil));
            recoil = Mathf.MoveTowards(recoil, 0, dt * 6);
            float sway = Mathf.Sin(clock * (p.Moving ? 12 : 3)) * (p.Moving ? .009f : .003f);
            hands.localPosition = new Vector3(sway, Mathf.Abs(sway), recoil * .046f);
            hands.localRotation = Quaternion.Euler(-recoil * 8, 0, -recoil * 4);
            for (int i = 0; i < flashes.Length; i++)
                if (flashes[i] && expires[i] <= clock && flashes[i].gameObject.activeSelf) flashes[i].gameObject.SetActive(false);
            for (int i = 0; i < battle.Shots.Count; i++)
            {
                var shot = battle.Shots[i];
                if (i == shots.Count) shots.Add(Relics.Piece(root, arena.glow, Vector3.zero, Vector3.one));
                var t = shots[i];
                t.gameObject.SetActive(true);
                t.GetComponent<Renderer>().sharedMaterial = shot.Owner.Team == Team.Azure ? arena.cyan : arena.coral;
                Relics.Stretch(t, shot.Position, shot.Position - shot.Direction * .83f, shot.Skill.radius * .9f);
            }
            for (int i = battle.Shots.Count; i < shots.Count; i++) shots[i].gameObject.SetActive(false);
        }

        void Play(Sound sound, float volume)
        {
            int i = (int)sound;
            if (clock - lastSound[i] < .085f) return;
            lastSound[i] = clock; speaker.PlayOneShot(clips[i], volume);
        }

        // Short synthesized cues, generated once per session. Replace via CombatCue listeners.
        static AudioClip Synthesize(Sound sound)
        {
            const int rate = 22050;
            int n = sound == Sound.Thunder || sound == Sound.Roar || sound == Sound.Capture ? 13500 : 5900;
            var samples = new float[n];
            var rng = new System.Random(37 + (int)sound);
            float low = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, f = i / (float)n, w = t * Mathf.PI * 2;
                float noise = (float)rng.NextDouble() * 2 - 1;
                low = .89f * low + .11f * noise;
                float tone;
                switch (sound)
                {
                    case Sound.Thunder: tone = low * 2.4f + Mathf.Sin(w * (78 - f * 28)) * .38f + noise * Mathf.Exp(-t * 52); break;
                    case Sound.Metal: tone = noise * .35f + Mathf.Sin(681 * w) * .42f + Mathf.Sin(1127 * w) * .23f; break;
                    case Sound.Roar: tone = Mathf.Sin(w * (96 - f * 43) + 2 * low) * .67f + low; break;
                    case Sound.Wind: tone = low * 1.6f + noise * .09f; break;
                    case Sound.Heal: tone = Mathf.Sin(w * (510 + f * 162)) * .53f + Mathf.Sin(w * 759) * .3f; break;
                    case Sound.Capture: tone = (Mathf.Sin(w * 330) + Mathf.Sin(w * 495) + Mathf.Sin(w * 660)) * .28f; break;
                    default: tone = Mathf.Sin(w * (490 - 110 * f)) * .48f + Mathf.Sin(w * 735) * .27f; break;
                }
                samples[i] = Mathf.Clamp(tone, -1, 1) * Mathf.Min(1, i / 52f) * (1 - f) * (1 - f);
            }
            var clip = AudioClip.Create(sound.ToString(), n, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
