namespace TowerMagnate.Client.Core
{
    /// <summary>The footprint of a stair or escalator, with the dense index of the lower level it joins (`FlightSpan` in flightMotion.ts).</summary>
    public readonly struct FlightSpan
    {
        /// <summary>First column.</summary>
        public readonly int X;
        /// <summary>Width in columns.</summary>
        public readonly int Width;
        public readonly int LowerIndex;
        public readonly bool Escalator;

        public FlightSpan(int x, int width, int lowerIndex, bool escalator)
        {
            X = x;
            Width = width;
            LowerIndex = lowerIndex;
            Escalator = escalator;
        }
    }
}
