using System;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>
    /// How far a person is along a stair or escalator flight. `Done` is the number of simulation
    /// steps already spent on the flight, `Steps` is how long the whole flight lasts and `Up` is
    /// true when the flight rises to the level above.
    /// </summary>
    public sealed class FlightProgress
    {
        public double Done { get; set; }
        public double Steps { get; set; }
        public bool Up { get; set; }
    }

    /// <summary>Port of flight.ts.</summary>
    public static class Flight
    {
        /// <summary>Longest flight the packed code can describe, in steps.</summary>
        public const double MaxFlightSteps = 31;

        private const double StepBase = 32;
        private const double UpFlag = StepBase * StepBase;

        /// <summary>Largest packed code; 0 is "not on a flight".</summary>
        public const double MaxFlightCode = UpFlag + StepBase * StepBase - 1;

        /// <summary>One positive integer for a flight in progress.</summary>
        public static double PackFlight(FlightProgress flight)
        {
            var steps = JsMath.Min(JsMath.Max(JsMath.Round(flight.Steps), 1), MaxFlightSteps);
            var done = JsMath.Min(JsMath.Max(JsMath.Round(flight.Done), 0), steps);
            return 1 + done + steps * StepBase + (flight.Up ? UpFlag : 0);
        }

        /// <summary>The flight a packed code describes, or null for 0 and for a missing code.</summary>
        public static FlightProgress? UnpackFlight(double? code)
        {
            if (code == null || code <= 0) return null;
            var value = code.Value - 1;
            var up = value >= UpFlag;
            var rest = up ? value - UpFlag : value;
            return new FlightProgress { Done = rest % StepBase, Steps = Math.Floor(rest / StepBase), Up = up };
        }
    }
}
