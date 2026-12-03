namespace TowerMagnate.Client.Core
{
    /// <summary>How far along a stair or escalator flight a person is (the fields `flightOf` returns in snapshot.ts).</summary>
    public readonly struct FlightInfo
    {
        /// <summary>Steps of the flight already walked, 0 to Steps.</summary>
        public readonly int Done;
        /// <summary>Steps the whole flight takes: 12 for stairs, 6 for an escalator.</summary>
        public readonly int Steps;
        /// <summary>True when the flight ends on a higher level.</summary>
        public readonly bool Up;

        public FlightInfo(int done, int steps, bool up)
        {
            Done = done;
            Steps = steps;
            Up = up;
        }
    }
}
