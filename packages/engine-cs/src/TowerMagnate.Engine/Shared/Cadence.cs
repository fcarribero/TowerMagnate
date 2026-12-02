namespace TowerMagnate.Engine.Shared
{
    /// <summary>Port of cadence.ts.</summary>
    public static class Cadence
    {
        /// <summary>Real milliseconds between two deltas when the tower runs at normal speed.</summary>
        public const double BaseDeltaIntervalMs = 200;

        /// <summary>Deltas never come closer together than this, however fast the tower runs.</summary>
        public const double FastestDeltaIntervalMs = 50;

        /// <summary>Real milliseconds between two deltas at a game speed.</summary>
        public static double DeltaIntervalMs(double speed)
        {
            if (speed <= 1) return BaseDeltaIntervalMs;
            return JsMath.Max(FastestDeltaIntervalMs, JsMath.Round(BaseDeltaIntervalMs / speed));
        }
    }
}
