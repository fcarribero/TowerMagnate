namespace TowerMagnate.Client.Core
{
    /// <summary>Where the helicopter drops its water: over the middle of the span on the highest burning level.</summary>
    public readonly struct WaterTarget
    {
        public readonly int Level;
        /// <summary>World art pixels of the water sprite's left edge.</summary>
        public readonly int X;

        public WaterTarget(int level, int x)
        {
            Level = level;
            X = x;
        }
    }
}
