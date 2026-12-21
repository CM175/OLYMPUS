using System;

namespace OlympusDawn.Styx
{
    /// <summary>Positive distance is a blue push. Occupants are living heroes, never colliders.</summary>
    public sealed class FerryRace
    {
        public enum Phase { Waiting, Crossing, Overtime, BlueWin, RedWin, Draw }
        public const float Gate = 28f, Radius = 5f, MaxHeight = 2.3f;
        public const float Seconds = 600f, Grace = 4f, ExtraLimit = 60f;
        const float Tie = .001f;
        public Phase State { get; private set; }
        public bool Finished => State == Phase.BlueWin || State == Phase.RedWin || State == Phase.Draw;
        public float Position => (float)distance;
        public float Clock => (float)remaining;
        public float Fuse => (float)grace;
        public int Blue { get; private set; }
        public int Red { get; private set; }
        public bool Contested => Blue > 0 && Red > 0;
        double remaining = Seconds, distance, grace = Grace;
        int regulationLeader;
        int Leader => distance > Tie ? 1 : distance < -Tie ? -1 : 0;

        public void Deploy()
        {
            if (State == Phase.Waiting) State = Phase.Crossing;
        }

        public bool InRange(float x, float y, float z)
        {
            float delta = z - Position;
            return y >= -.45f && y <= MaxHeight && x*x + delta*delta <= Radius*Radius;
        }

        void End(int winner)
        {
            State = winner == 0 ? Phase.Draw : winner > 0 ? Phase.BlueWin : Phase.RedWin;
        }

        /// <summary>Split the expiration frame at the buzzer so overtime gets only the surplus time.</summary>
        public void Tick(double dt, int blue, int red)
        {
            if (Finished || State == Phase.Waiting || !(dt > 0) || double.IsInfinity(dt)) return;
            Blue = Math.Max(0,blue);
            Red = Math.Max(0,red);
            int push = Contested ? 0 : Math.Sign(Blue - Red);
            double speed = push * (1.0 + .2 * Math.Min(2, Math.Max(Blue,Red) - 1));
            while (dt > 0 && !Finished)
            {
                bool extra = State == Phase.Overtime;
                double step = Math.Min(dt, remaining);
                bool challenging = regulationLeader > 0 ? Red > 0 : Blue > 0;
                if (extra && regulationLeader != 0 && !challenging) step = Math.Min(step, grace);
                distance = Math.Max(-Gate, Math.Min(Gate, distance + step * speed));
                remaining -= step;
                dt -= step;
                if (Math.Abs(distance) >= Gate) { End(Leader); return; }

                if (extra)
                {
                    // A tie at the horn means first uncontested movement wins.
                    if (Leader != 0 && Leader != regulationLeader) { End(Leader); return; }
                    if (regulationLeader != 0)
                    {
                        grace = challenging ? Grace : grace - step;
                        if (grace <= 0) { End(regulationLeader); return; }
                    }
                    if (remaining <= 0) End(Leader);
                }
                else if (remaining <= 0)
                {
                    regulationLeader = Leader;
                    if ((Leader > 0 && Red == 0) || (Leader < 0 && Blue == 0)) { End(Leader); return; }
                    State = Phase.Overtime;
                    remaining = ExtraLimit;
                }
            }
        }
    }
}
