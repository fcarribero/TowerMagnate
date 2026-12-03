using System.Threading;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The clock of the animations that do not come from the simulation: people inside units, walk
    /// and idle frames, events, clouds, a construction site's rise. Port of
    /// apps/web/src/render/animationClock.ts. It runs as many times faster as the game speed, stops
    /// while the game is paused and carries on from the same moment afterwards. The main thread sets
    /// it; NowMs may be read from any thread (the simulation thread stamps site reveals with it).
    /// </summary>
    public sealed class AnimationClock
    {
        /// <summary>WrappedMs wraps here, 2^22 ms (about 70 minutes), so a float keeps 0.5 ms precision in the shader.</summary>
        public const double WrapMs = 4_194_304;

        /// <summary>Ticks and animation time at the last pause, resume or speed change, with the rate after it. Never changed once made.</summary>
        sealed class Anchor
        {
            public readonly long Ticks;
            public readonly double Ms;
            public readonly double Speed;
            public readonly bool Paused;

            public Anchor(long ticks, double ms, double speed, bool paused)
            {
                Ticks = ticks;
                Ms = ms;
                Speed = speed;
                Paused = paused;
            }
        }

        readonly ITickSource ticks;
        /// <summary>Replaced whole on a pause, resume or speed change (rare), so a reader on another thread sees one consistent anchor.</summary>
        Anchor anchor;

        public AnimationClock(ITickSource ticks)
        {
            this.ticks = ticks;
            anchor = new Anchor(ticks.Now, 0, 1, false);
        }

        /// <summary>Milliseconds on a clock that runs at the game speed and does not count the time spent paused.</summary>
        public double NowMs => MsAt(Volatile.Read(ref anchor), ticks.Now);

        double MsAt(Anchor at, long now) => at.Paused ? at.Ms : at.Ms + (now - at.Ticks) * 1000.0 / ticks.TicksPerSecond * at.Speed;

        /// <summary>NowMs modulo WrapMs, for the shader's _AnimMs.</summary>
        public float WrappedMs
        {
            get
            {
                var now = NowMs;
                return (float)(now - WrapMs * System.Math.Floor(now / WrapMs));
            }
        }

        public bool Paused => Volatile.Read(ref anchor).Paused;

        /// <summary>How many times faster than real time the clock runs.</summary>
        public double Speed => Volatile.Read(ref anchor).Speed;

        public void SetPaused(bool next)
        {
            var at = anchor;
            if (next == at.Paused) return;
            var now = ticks.Now;
            Volatile.Write(ref anchor, new Anchor(now, MsAt(at, now), at.Speed, next));
        }

        /// <summary>Changes the rate; 0 and below are ignored (pause with SetPaused).</summary>
        public void SetSpeed(double multiplier)
        {
            var at = anchor;
            if (multiplier == at.Speed || multiplier <= 0) return;
            var now = ticks.Now;
            Volatile.Write(ref anchor, new Anchor(now, MsAt(at, now), multiplier, at.Paused));
        }
    }
}
