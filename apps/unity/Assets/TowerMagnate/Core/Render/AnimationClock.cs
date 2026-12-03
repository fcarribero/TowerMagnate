namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The clock of the animations that do not come from the simulation: people inside units, walk
    /// and idle frames, events, clouds. Port of apps/web/src/render/animationClock.ts. It runs as many
    /// times faster as the game speed, stops while the game is paused and carries on from the same
    /// moment afterwards. Main thread.
    /// </summary>
    public sealed class AnimationClock
    {
        /// <summary>WrappedMs wraps here, 2^22 ms (about 70 minutes), so a float keeps 0.5 ms precision in the shader.</summary>
        public const double WrapMs = 4_194_304;

        readonly ITickSource ticks;
        bool paused;
        double speed = 1;
        /// <summary>Ticks and animation time at the last pause, resume or speed change.</summary>
        long anchorTicks;
        double anchorMs;

        public AnimationClock(ITickSource ticks)
        {
            this.ticks = ticks;
            anchorTicks = ticks.Now;
        }

        /// <summary>Milliseconds on a clock that runs at the game speed and does not count the time spent paused.</summary>
        public double NowMs => paused ? anchorMs : anchorMs + (ticks.Now - anchorTicks) * 1000.0 / ticks.TicksPerSecond * speed;

        /// <summary>NowMs modulo WrapMs, for the shader's _AnimMs.</summary>
        public float WrappedMs
        {
            get
            {
                var now = NowMs;
                return (float)(now - WrapMs * System.Math.Floor(now / WrapMs));
            }
        }

        public bool Paused => paused;

        /// <summary>How many times faster than real time the clock runs.</summary>
        public double Speed => speed;

        public void SetPaused(bool next)
        {
            if (next == paused) return;
            Reanchor();
            paused = next;
        }

        /// <summary>Changes the rate; 0 and below are ignored (pause with SetPaused).</summary>
        public void SetSpeed(double multiplier)
        {
            if (multiplier == speed || multiplier <= 0) return;
            Reanchor();
            speed = multiplier;
        }

        void Reanchor()
        {
            anchorMs = NowMs;
            anchorTicks = ticks.Now;
        }
    }
}
