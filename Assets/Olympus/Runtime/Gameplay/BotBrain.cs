using UnityEngine;

namespace Olympus
{
    /// <summary>Lane approach, engagement, flanking and support. No damage or cooldown privileges.</summary>
    public sealed class BotBrain : ICommandSource
    {
        readonly int seat;
        readonly float lane, phase;
        float elapsed, nextDecision, stuck;
        Vector3 lastPosition;
        HeroController target, ward;
        public BotBrain(int seat)
        {
            this.seat = seat;
            lane = (seat % 5 - 2) * 1.8f;
            phase = seat * 2.37f;
        }
        public Intent Read(HeroController h, Battle battle, float dt)
        {
            elapsed += dt;
            if (elapsed >= nextDecision)
            {
                nextDecision = elapsed + .17f + (seat % 3) * .035f;
                Choose(h, battle);
                if (Vector3.Distance(lastPosition, h.Position) < .18f) stuck += .2f;
                else stuck = 0;
                lastPosition = h.Position;
            }
            bool enemy = target != null && target.Alive && !target.Effects.Has(Status.Veil);
            float distance = enemy ? Vector3.Distance(target.Center, h.Eye) : 100;
            Vector3 point = battle.Point, local = h.Position - point;
            float side = h.Team == Team.Azure ? -1 : 1;
            bool approach = Mathf.Abs(local.z) > 9;
            // Keep the bridge approaches inside the clear central arcade.
            Vector3 goal = point + new Vector3(lane, 0, approach ? Mathf.Sign(local.z) * 5 : side * 1.7f);
            if (!approach)
            {
                goal.x += Mathf.Sin(elapsed * 1.3f + phase) * .9f;
                goal.z += Mathf.Cos(elapsed * 1.4f + phase) * 1.25f;
                if (enemy && distance < 10 && h.Kit.weapon.range < 6)
                    goal = target.Position - target.Forward * .9f;
                if (enemy && distance < 8 && h.Kit.role == Role.Trickster)
                    goal = target.Position - target.Forward * 1.9f;
            }
            Vector3 delta = HeroController.Flat(goal - h.Position);
            Vector3 move = delta.magnitude > .5f ? delta.normalized : Vector3.zero;
            if (stuck > .6f && move.sqrMagnitude > 0)
                move = (move + Vector3.right * (local.x > 0 ? -1.8f : 1.8f)).normalized;
            var cmd = new Intent { Move = move, Jump = stuck > .6f && delta.magnitude > 1 };
            bool help = ward != null && ward.Alive && h.Kit.role == Role.Mystic &&
                        ((h.Skills[ActionSlot.Second].Ready && ward.Life.Health < ward.Life.Max - 35) ||
                         (h.Skills[ActionSlot.First].Ready && ward.Life.Barrier <= 0 && enemy));
            Vector3 aim = help ? ward.Center - h.Eye : enemy ? target.Center - h.Eye : delta;
            if (!help && enemy)
            {
                float error = Mathf.Min(1.4f, distance * .056f);
                aim += new Vector3(Mathf.Sin(elapsed * 4.5f + phase), Mathf.Cos(elapsed * 3.8f + phase), 0) * error;
            }
            if (aim.sqrMagnitude < .01f) aim = h.Forward;
            cmd.Aim = Vector3.RotateTowards(h.Aim, aim.normalized, dt * 7, 0);
            bool focused = Vector3.Dot(cmd.Aim, aim.normalized) > .97f;
            cmd.Primary = !help && enemy && focused && distance <= h.Kit.weapon.range + .35f;
            for (int i = 1; i <= 4; i++)
            {
                var slot = (ActionSlot)i;
                var a = h.Kit.At(slot);
                if (!a || !h.Skills[slot].Ready) continue;
                bool cast;
                switch (a.effect)
                {
                    case Effect.Heal: case Effect.Protect: cast = help && focused; break;
                    case Effect.Blink: cast = approach && Mathf.Abs(local.z) > 16 && Mathf.Abs(local.x) < 4; break;
                    case Effect.Charge: cast = approach && focused && distance < 25 && distance > 10
                                       && Mathf.Abs(local.x) < 4 && Vector3.Dot(h.Forward, move) > .92f; break;
                    case Effect.Barrier: cast = enemy && distance < 22 && h.Life.Barrier < 40; break;
                    case Effect.Spear: cast = enemy && focused && distance <= 33; break;
                    case Effect.Bash: cast = focused && distance < a.range + 1; break;
                    case Effect.Backstab: cast = focused && distance < a.range; break;
                    case Effect.Veil: cast = distance < 16 && distance > 4; break;
                    case Effect.Storm: cast = focused && distance < a.range; break;
                    case Effect.Strategy: cast = distance < 20; break;
                    default: cast = distance < 9; break;
                }
                if (i == 1) cmd.First = cast;
                if (i == 2) cmd.Second = cast;
                if (i == 3) cmd.Third = cast;
                if (i == 4) cmd.Ultimate = cast;
            }
            if (h.Effects.Has(Status.Veil) || (cmd.Ultimate && h.Kit.ultimate.effect == Effect.Veil))
                cmd.Primary = distance <= 3;
            return cmd;
        }

        void Choose(HeroController h, Battle battle)
        {
            float best = 40, need = -1;
            target = ward = null;
            foreach (var other in battle.Heroes)
            {
                if (other == h || !other.Alive) continue;
                float d = Vector3.Distance(h.Eye, other.Center);
                if (other.Team == h.Team)
                {
                    if (h.Kit.role != Role.Mystic || d > 23) continue;
                    float missing = other.Life.Max - other.Life.Health;
                    if (missing > need && Battle.Clear(h.Eye, other.Center)) { need = missing; ward = other; }
                }
                else if (!other.Effects.Has(Status.Veil) && !other.Effects.Has(Status.Spawn))
                {
                    float score = d + other.Life.Health / other.Life.Max * 3;
                    if (score < best && Battle.Clear(h.Eye, other.Center)) { best = score; target = other; }
                }
            }
        }
    }
}
