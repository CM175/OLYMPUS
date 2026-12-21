using System;

namespace Olympus
{
    /// <summary>Signed capture meter. Empty points hold, contested points freeze, invaders deny score.</summary>
    public sealed class TempleMatch : IGameModeObjective
    {
        const double Epsilon = 0.000001;
        readonly EventBus events;
        readonly double captureSeconds, overtime;
        double meter, blue, red, clock;
        public float Target { get; }
        public float Remaining => (float)Math.Max(0, clock);
        public float Progress => (float)meter;
        public bool Contested { get; private set; }
        public Team Owner { get; private set; }
        public Team Winner { get; private set; }
        public MatchPhase Phase { get; private set; }
        public float Score(Team t) => (float)(t == Team.Azure ? blue : t == Team.Ember ? red : 0);

        public TempleMatch(EventBus bus, float capture = 6, float target = 600, float limit = 720, float extra = 60)
        {
            if (capture <= 0 || target <= 0 || limit <= 0 || extra <= 0)
                throw new ArgumentOutOfRangeException();
            events = bus; captureSeconds = capture; Target = target; clock = limit; overtime = extra;
        }

        public void Tick(float seconds, int azure, int ember)
        {
            if (seconds <= 0 || Phase == MatchPhase.Complete) return;
            bool oldContest = Contested;
            Contested = azure > 0 && ember > 0;
            int direction = Contested ? 0 : azure > 0 ? 1 : ember > 0 ? -1 : 0;
            double left = seconds;
            while (left > 0 && Phase != MatchPhase.Complete)
            {
                Team previous = Owner;
                MatchPhase prior = Phase;
                double dt = Math.Min(left, clock);
                if (!Contested) AdvancePoint(dt, direction);
                left -= dt;
                clock -= dt;
                Team leader = Math.Abs(blue - red) < Epsilon ? Team.None :
                    blue > red ? Team.Azure : Team.Ember;
                if (Math.Max(blue, red) + Epsilon >= Target) Finish(leader);
                else if (Phase == MatchPhase.Overtime && leader != Team.None && !Contested &&
                         (direction == 0 || (direction > 0 ? Team.Azure : Team.Ember) == leader))
                    Finish(leader);
                else if (clock < Epsilon)
                {
                    if (Phase == MatchPhase.Running && (Contested || leader == Team.None))
                    { Phase = MatchPhase.Overtime; clock = overtime; }
                    else Finish(leader);
                }
                if (previous != Owner || prior != Phase || oldContest != Contested)
                    events.Publish(new MatchChanged(this));
                oldContest = Contested;
            }
        }

        // Only the fraction left after a completed flip may contribute to score.
        void AdvancePoint(double seconds, int sign)
        {
            if (sign != 0)
            {
                bool defending = Owner == (sign > 0 ? Team.Azure : Team.Ember);
                double required = (1 - sign * meter) * captureSeconds;
                meter += sign * seconds / captureSeconds;
                if (sign * meter >= -Epsilon && (sign > 0 ? Owner == Team.Ember : Owner == Team.Azure))
                    Owner = Team.None;
                if (seconds + Epsilon >= required)
                {
                    meter = sign;
                    Owner = sign > 0 ? Team.Azure : Team.Ember;
                }
                if (!defending)
                {
                    if (Owner == Team.None || seconds + Epsilon < required) return;
                    seconds = Math.Max(0, seconds - required);
                }
            }
            if (Owner == Team.Azure) blue = Math.Min(Target, blue + seconds);
            if (Owner == Team.Ember) red = Math.Min(Target, red + seconds);
        }

        void Finish(Team winner) { Winner = winner; Phase = MatchPhase.Complete; }
    }
}
