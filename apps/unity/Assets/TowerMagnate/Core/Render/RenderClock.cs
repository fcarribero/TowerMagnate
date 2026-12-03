using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The step the main thread draws, one publish behind the simulation, and the lerp factor T
    /// between a frame's PeopleFromStep and PeopleStep (the span its people records lerp over). Main thread, updated once per rendered frame. Within a
    /// tower the render step never goes backwards; a new TowerEpoch starts it again at the frame's
    /// step.
    /// </summary>
    public sealed class RenderClock
    {
        /// <summary>A publish more than this many steps times the game speed snaps (CAR_SNAP_GAP_STEPS).</summary>
        public const double SnapGapSteps = 6;

        bool started;
        int lastEpoch;

        public double RenderStep { get; private set; }

        /// <summary>0 at the frame's PeopleFromStep, 1 at its PeopleStep.</summary>
        public float T { get; private set; } = 1f;

        /// <param name="towerEpoch">The taken frame's TowerEpoch.</param>
        /// <param name="nominalStep">GameClock.NominalStep of now.</param>
        /// <param name="lagSteps">The taken frame's LagSteps: how far the simulation was behind the nominal clock when it published.</param>
        /// <param name="stepsPerSecond">GameClock.StepsPerSecond: 0 while paused or held.</param>
        /// <param name="fromStep">The taken frame's PeopleFromStep.</param>
        /// <param name="step">The taken frame's PeopleStep.</param>
        /// <param name="dtSeconds">Real seconds since the last update.</param>
        /// <param name="speed">The game speed multiplier (1, 2, 5, 10 or 20; 0 when paused).</param>
        public void Update(int towerEpoch, double nominalStep, double lagSteps, double stepsPerSecond, double fromStep, double step, double dtSeconds, int speed)
        {
            if (!started || towerEpoch != lastEpoch)
            {
                // A new tower (F-keys, load, new, server wins): start at its step.
                started = true;
                lastEpoch = towerEpoch;
                RenderStep = step;
                T = 1f;
                return;
            }
            var span = Math.Max(1, step - fromStep);
            if (stepsPerSecond == 0)
            {
                // Paused or held: finish the current publish.
                Finish(step);
                return;
            }
            if (step - fromStep > SnapGapSteps * Math.Max(speed, 1))
            {
                // A long stall or a catch-up jump.
                Finish(step);
                return;
            }
            // Paced on the frame stream: the nominal clock moved back by the lag the frame was published
            // with, which is the frame's step plus the time since. Without the lag, a simulation that runs
            // behind leaves the nominal step past every frame's step, so the render step would jump to
            // each new step at the ease limit and hold there until the next people fill.
            var wanted = nominalStep - lagSteps - span;
            var limit = RenderStep + 2 * stepsPerSecond * dtSeconds;
            var next = Math.Min(Math.Min(Math.Max(wanted, RenderStep), limit), step);
            RenderStep = Math.Max(RenderStep, next);
            T = (float)Math.Min(Math.Max((RenderStep - fromStep) / span, 0), 1);
        }

        /// <summary>Draws the frame's step. Steps only grow within a tower; the max keeps the render step from going back even so.</summary>
        void Finish(double step)
        {
            RenderStep = Math.Max(RenderStep, step);
            T = 1f;
        }
    }
}
