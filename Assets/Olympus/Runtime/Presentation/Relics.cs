using UnityEngine;
using UnityEngine.Rendering;

namespace Olympus
{
    /// <summary>Original primitive-based art. Generated visuals never enter combat queries.</summary>
    internal static class Relics
    {
        public static Transform Root(Transform parent, string name, Vector3 position = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false); t.localPosition = position;
            return t;
        }
        public static Transform Piece(Transform parent, Material m, Vector3 at, Vector3 scale,
                                      PrimitiveType kind = PrimitiveType.Cube)
        {
            var obj = GameObject.CreatePrimitive(kind);
            obj.name = m.name;
            var collider = obj.GetComponent<Collider>();
            collider.enabled = false; Object.Destroy(collider);
            var renderer = obj.GetComponent<Renderer>();
            renderer.sharedMaterial = m; renderer.shadowCastingMode = ShadowCastingMode.On;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = at; obj.transform.localScale = scale;
            return obj.transform;
        }
        public static Transform Line(Transform parent, Material m, Vector3 start, Vector3 end, float w)
        {
            var t = Piece(parent, m, Vector3.zero, Vector3.one);
            Stretch(t, start, end, w);
            return t;
        }
        public static void Stretch(Transform t, Vector3 a, Vector3 b, float w)
        {
            t.localPosition = (a + b) * .5f;
            t.localScale = new Vector3(w, w, (b - a).magnitude);
            if (a != b) t.localRotation = Quaternion.LookRotation(b - a);
        }
        public static Transform Ring(Transform parent, Material m, float r, float thickness, int count)
        {
            var root = Root(parent, "Ring");
            for (int i = 0; i < count; i++)
            {
                var q = Quaternion.Euler(0, i * 360f / count, 0);
                Piece(root, m, q * Vector3.forward * r, new Vector3(r * 5.8f / count, thickness, thickness)).localRotation = q;
            }
            return root;
        }
        public static void Weapons(Transform t, ArenaLayout a, Effect weapon, Material light)
        {
            bool lightning = weapon == Effect.Bolt;
            bool dagger = weapon == Effect.Daggers;
            bool shield = weapon == Effect.Thrust;
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 grip = new Vector3(.315f * side, -.255f, .545f);
                Vector3 elbow = new Vector3(.46f * side, -.52f, .14f);
                Line(t, a.night, elbow, grip, .116f);
                Line(t, a.gold, Vector3.Lerp(elbow, grip, .32f), Vector3.Lerp(elbow, grip, .76f), .14f);
                Line(t, light, Vector3.Lerp(elbow, grip, .61f), Vector3.Lerp(elbow, grip, .68f), .144f);
                Piece(t, a.night, grip, new Vector3(.128f, .129f, .14f), PrimitiveType.Sphere);
                if (side == -1 && shield)
                {
                    var plate = Root(t, "Aspis", grip + new Vector3(-.14f, -.02f, .095f));
                    plate.localRotation = Quaternion.Euler(-12, 25, 0);
                    foreach (var ring in new[] { (a.gold, .63f), (a.night, .56f), (a.gold, .31f), (light, .19f) })
                        Piece(plate, ring.Item1, Vector3.zero, new Vector3(ring.Item2, .04f + (.64f - ring.Item2) * .08f, ring.Item2),
                            PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0);
                }
                if (side < 0 && !dagger)
                {
                    if (lightning)
                        Piece(t, light, grip + Vector3.up * .097f, Vector3.one * .105f, PrimitiveType.Sphere);
                    continue;
                }
                if (lightning)
                {
                    Vector3 last = grip;
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 tip = grip + new Vector3(i % 2 == 0 ? -.103f : .018f, .089f * (i + 1), .054f * (i + 1));
                        Line(t, i % 2 == 0 ? light : a.glow, last, tip, .047f - i * .004f);
                        last = tip;
                    }
                    continue;
                }
                var blade = Root(t, dagger ? "Kopis" : "Dory", grip);
                blade.localRotation = Quaternion.Euler(dagger ? -37 : -23, -side * (dagger ? 16 : 4), 0);
                float neck = dagger ? .11f : .66f;
                Line(blade, a.night, Vector3.back * .25f, Vector3.forward * neck, .056f);
                for (int i = 0; i < 3; i++)
                    Piece(blade, a.gold, Vector3.forward * (neck - .05f * i), new Vector3(.076f, .076f, .023f));
                Piece(blade, a.gold, Vector3.forward * neck, new Vector3(.21f, .055f, .045f));
                float length = dagger ? .36f : .55f;
                for (int i = 0; i < 7; i++)
                {
                    float width = .119f * (1 - i / 7f);
                    Piece(blade, a.marble, Vector3.forward * (neck + length / 7 * (i + .5f)),
                        new Vector3(width, .036f, length / 6.8f)).localRotation = Quaternion.Euler(0, 0, 18);
                }
                Line(blade, light, new Vector3(0, .023f, neck), new Vector3(0, .023f, neck + length * .84f), .018f);
            }
        }
    }

    /// <summary>World model socket and state overlays. Swap mesh children without replacing the capsule.</summary>
    internal sealed class Avatar
    {
        readonly HeroController hero;
        readonly Transform body, armor, ring, halo, arms, left, right;
        readonly Material badge;
        readonly Renderer crest;

        public Avatar(HeroController h, ArenaLayout a)
        {
            hero = h;
            var team = h.Team == Team.Azure ? a.azure : a.ember;
            badge = h.Team == Team.Azure ? a.cyan : a.coral;
            body = Relics.Root(h.Motor.Capsule.transform, "Skin / " + h.Identity.cosmetics.skin);
            armor = Relics.Root(body, "Torso");
            bool tank = h.Kit.role == Role.Vanguard;
            bool swift = h.Kit.role == Role.Trickster;
            float width = tank ? .8f : swift ? .5f : .61f;
            Relics.Piece(armor, team, Vector3.up * 1.19f, new Vector3(width, .62f, .43f));
            Relics.Piece(armor, a.gold, Vector3.up * .94f, new Vector3(width + .03f, .095f, .47f));
            Relics.Piece(armor, a.night, Vector3.up * .8f, new Vector3(width, .21f, .45f));
            Relics.Piece(armor, team, new Vector3(0, .99f, -.29f), new Vector3(width, swift ? .48f : .96f, .09f))
                .localRotation = Quaternion.Euler(11, 0, 0);
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * width * .53f;
                Relics.Piece(armor, a.gold, new Vector3(x, 1.42f, 0), new Vector3(.3f, tank ? .29f : .17f, .48f));
                Relics.Line(armor, team, new Vector3(x, 1.35f, 0), new Vector3(x, 1.06f, .18f), .17f);
                Relics.Piece(armor, badge, new Vector3(0, 1.25f, s > 0 ? .224f : -.36f),
                    new Vector3(.18f, .18f, .035f)).localRotation = Quaternion.Euler(0, 0, 45);
            }
            Relics.Piece(armor, a.night, Vector3.up * 1.688f, new Vector3(.39f, .44f, .381f), PrimitiveType.Sphere);
            Relics.Piece(armor, tank ? a.marble : a.gold, Vector3.up * 1.81f, new Vector3(.44f, .28f, .45f), PrimitiveType.Sphere);
            crest = Relics.Piece(armor, badge, new Vector3(0, 1.7f, .18f), new Vector3(.32f, .06f, .04f)).GetComponent<Renderer>();
            if (tank) Relics.Piece(armor, a.marble, new Vector3(0, 1.53f, .18f), new Vector3(.32f, .26f, .18f), PrimitiveType.Sphere);
            else if (swift)
                foreach (int s in new[] { -1, 1 })
                    Relics.Line(armor, a.marble, new Vector3(.18f * s, 1.76f, 0), new Vector3(.41f * s, 1.97f, -.2f), .115f);
            else Relics.Piece(armor, team, new Vector3(0, 1.99f, -.06f), new Vector3(.135f, .25f, .52f));
            left = Leg(-1, a); right = Leg(1, a);
            arms = Relics.Root(armor, "Weapon socket", Vector3.up * 1.36f);
            Relics.Weapons(arms, a, h.Kit.weapon.effect, badge);
            ring = Relics.Ring(body, a.cyan, .73f, .063f, 12);
            halo = Relics.Ring(body, a.glow, .42f, .055f, 9);
            halo.localPosition = Vector3.up * 2.18f;
        }
        Transform Leg(int side, ArenaLayout a)
        {
            var joint = Relics.Root(body, "Hip", new Vector3(side * .158f, .73f, 0));
            Relics.Piece(joint, a.night, new Vector3(0, -.35f, 0), new Vector3(.205f, .69f, .225f));
            Relics.Piece(joint, a.gold, new Vector3(0, -.51f, 0), new Vector3(.218f, .27f, .24f));
            Relics.Piece(joint, a.night, new Vector3(0, -.659f, .055f), new Vector3(.21f, .136f, .34f));
            return joint;
        }
        public void Draw(float time, Team observer)
        {
            bool visible = hero.Alive && (hero.Team == observer || !hero.Effects.Has(Status.Veil));
            body.gameObject.SetActive(visible);
            if (!visible) return;
            float stride = hero.Moving ? Mathf.Sin(time * 13 + hero.Seat) : 0;
            left.localRotation = Quaternion.Euler(stride * 32, 0, 0);
            right.localRotation = Quaternion.Euler(-stride * 32, 0, 0);
            armor.localPosition = Vector3.up * Mathf.Abs(stride) * .038f;
            arms.localRotation = Quaternion.Euler(-Mathf.Asin(hero.Aim.y) * Mathf.Rad2Deg, 0, 0);
            ring.gameObject.SetActive(hero.Life.Barrier > 0 || hero.Effects.Has(Status.Spawn));
            ring.localPosition = Vector3.up * (1.18f + Mathf.Sin(time * 4) * .35f);
            halo.gameObject.SetActive(hero.Effects.Has(Status.Strategy) || hero.Effects.Has(Status.Fury)
                 || hero.Effects.Has(Status.Rally) || hero.Effects.Has(Status.Stun));
            crest.enabled = !hero.Effects.Has(Status.Veil);
        }
    }
}
