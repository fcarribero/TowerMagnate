namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// When a publish fills the people (PeopleFrameBuilder.Fill) instead of copying the last fill
    /// (Reuse). Filling costs about 3 ms for 15,000 people, so while publishes come fast only every
    /// EveryPublishes-th one fills; once MaxWaitSeconds passed since the last fill, the next publish
    /// fills whatever the count, so slow speeds still fill on every step. A publish without a last
    /// frame of the same tower, or with a new layout, always fills. Simulation thread only.
    /// </summary>
    public sealed class PeopleRefill
    {
        public const int EveryPublishes = 3;
        public const double MaxWaitSeconds = 0.1;

        readonly long maxWaitTicks;
        bool filled;
        long lastFill;
        int skipped;

        public PeopleRefill(long ticksPerSecond)
        {
            maxWaitTicks = (long)(ticksPerSecond * MaxWaitSeconds);
        }

        /// <summary>True when this publish fills; it then counts as the last fill.</summary>
        /// <param name="now">The time of the publish, in ticks.</param>
        /// <param name="hasLast">A last published frame of the same tower exists to copy from.</param>
        /// <param name="layoutChanged">The layout differs from the last published frame's.</param>
        public bool Due(long now, bool hasLast, bool layoutChanged)
        {
            if (filled && hasLast && !layoutChanged && skipped + 1 < EveryPublishes && now - lastFill < maxWaitTicks)
            {
                skipped++;
                return false;
            }
            filled = true;
            lastFill = now;
            skipped = 0;
            return true;
        }
    }
}
