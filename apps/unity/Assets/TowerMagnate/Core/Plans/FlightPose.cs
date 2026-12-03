namespace TowerMagnate.Client.Core
{
    /// <summary>Where a person on a flight is (`FlightPose` in flightMotion.ts).</summary>
    public readonly struct FlightPose
    {
        /// <summary>Column of the person's left edge; the feet are half a column further.</summary>
        public readonly double X;
        /// <summary>Dense level index as a float.</summary>
        public readonly double Position;
        public readonly bool FacingLeft;

        public FlightPose(double x, double position, bool facingLeft)
        {
            X = x;
            Position = position;
            FacingLeft = facingLeft;
        }
    }
}
