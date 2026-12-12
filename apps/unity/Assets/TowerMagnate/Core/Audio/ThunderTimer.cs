using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// When a thunder clap sounds during rain. The first comes FirstMin to FirstMax real seconds after the
    /// rain starts, the next ones GapMin to GapMax seconds after the last; the times are picked at random.
    /// The clap is one of the clips at random, never the one that played last. When the rain stops the
    /// timer resets, so the next rain starts its own count.
    /// </summary>
    public sealed class ThunderTimer
    {
        public const double FirstMin = 10;
        public const double FirstMax = 30;
        public const double GapMin = 25;
        public const double GapMax = 70;

        readonly Random random;
        double untilNext = -1;
        int last = -1;

        public ThunderTimer(Random random)
        {
            this.random = random ?? throw new ArgumentNullException(nameof(random));
        }

        /// <summary>
        /// Moves the timer. Gives the index of the clip to play, 0 to clipCount - 1, or -1 when no
        /// thunder sounds now (also when it does not rain or there are no clips).
        /// </summary>
        public int Advance(double seconds, bool raining, int clipCount)
        {
            if (!raining || clipCount <= 0)
            {
                untilNext = -1;
                return -1;
            }
            if (untilNext < 0)
            {
                untilNext = Between(FirstMin, FirstMax);
                return -1;
            }
            untilNext -= Math.Max(0, seconds);
            if (untilNext > 0) return -1;
            untilNext = Between(GapMin, GapMax);
            var pick = clipCount == 1 ? 0 : random.Next(clipCount - 1);
            if (clipCount > 1 && pick >= last && last >= 0) pick++;
            last = pick;
            return pick;
        }

        double Between(double min, double max) => min + random.NextDouble() * (max - min);
    }
}
