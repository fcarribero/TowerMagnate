using System;
using System.Threading;

namespace TowerMagnate.Client.Core
{
    /// <summary>Immutable reference point of the clock. Replaced as a whole, never mutated.</summary>
    public sealed class ClockAnchor
    {
        public readonly long Ticks;
        public readonly double Step;
        /// <summary>Effective multiplier: 0 while paused or held.</summary>
        public readonly int Multiplier;

        public ClockAnchor(long ticks, double step, int multiplier)
        {
            Ticks = ticks;
            Step = step;
            Multiplier = multiplier;
        }
    }

    /// <summary>
    /// Turns real time into a target simulation step. SetSpeed, Hold and TargetStep run on the
    /// simulation thread only; the main thread reads Anchor, NominalStep and StepsPerSecond.
    /// </summary>
    public sealed class GameClock
    {
        public static readonly int[] Multipliers = { 0, 1, 2, 5, 10, 20 };
        public const double StepsPerRealSecond = 6;
        public const double MaxGapSeconds = 120;

        readonly ITickSource ticks;
        ClockAnchor anchor;
        long lastPoll;
        bool held;

        public GameClock(ITickSource ticks, int initialSpeed = 1)
        {
            if (initialSpeed < 0 || initialSpeed >= Multipliers.Length)
                throw new ArgumentOutOfRangeException(nameof(initialSpeed));
            this.ticks = ticks;
            speed = initialSpeed;
            lastPoll = ticks.Now;
            anchor = new ClockAnchor(lastPoll, 0, Multipliers[initialSpeed]);
        }

        int speed;

        public int Speed => Volatile.Read(ref speed);

        public ClockAnchor Anchor => Volatile.Read(ref anchor);

        public double StepsPerSecond => StepsPerRealSecond * Anchor.Multiplier;

        /// <summary>The tick time of the last TargetStep call. Simulation thread only.</summary>
        internal long LastPoll => lastPoll;

        public void SetSpeed(int newSpeed, double currentStep)
        {
            if (newSpeed < 0 || newSpeed >= Multipliers.Length)
                throw new ArgumentOutOfRangeException(nameof(newSpeed));
            Volatile.Write(ref speed, newSpeed);
            Reanchor(ticks.Now, currentStep);
        }

        public void Hold(bool isHeld, double currentStep)
        {
            held = isHeld;
            Reanchor(ticks.Now, currentStep);
        }

        public double TargetStep(double currentStep)
        {
            var now = ticks.Now;
            var tps = (double)ticks.TicksPerSecond;
            var gap = (now - lastPoll) / tps;
            lastPoll = now;
            if (gap > MaxGapSeconds) Reanchor(now, currentStep);

            var multiplier = Multipliers[speed];
            if (held || multiplier == 0)
            {
                Reanchor(now, currentStep);
                return currentStep;
            }

            var a = anchor;
            var target = a.Step + Math.Floor((now - a.Ticks) / tps * StepsPerRealSecond * multiplier);
            var maxDue = MaxGapSeconds * StepsPerRealSecond * multiplier;
            if (target - currentStep > maxDue)
            {
                Reanchor(now, currentStep + maxDue);
                target = currentStep + maxDue;
            }
            return target;
        }

        public double NominalStep(long nowTicks)
        {
            var a = Anchor;
            return a.Step + (nowTicks - a.Ticks) / (double)ticks.TicksPerSecond * StepsPerRealSecond * a.Multiplier;
        }

        void Reanchor(long now, double step)
        {
            Volatile.Write(ref anchor, new ClockAnchor(now, step, held ? 0 : Multipliers[speed]));
        }
    }
}
