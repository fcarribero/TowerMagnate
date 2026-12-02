namespace TowerMagnate.Engine
{
    /// <summary>Port of clock.ts.</summary>
    public static class Clock
    {
        public const double SecondsPerStep = 10;
        public const double SecondsPerDay = 24 * 60 * 60;
        public const double StepsPerDay = SecondsPerDay / SecondsPerStep;
    }
}
