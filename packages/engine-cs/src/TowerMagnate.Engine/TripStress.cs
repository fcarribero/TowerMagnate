using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    public sealed class RideStress
    {
        /// <summary>"standard", "service" or "express".</summary>
        public string ShaftKind { get; set; } = "standard";
        public double WaitSteps { get; set; }
        public double RideSteps { get; set; }
        public double RideFloors { get; set; }
        /// <summary>"up" or "down".</summary>
        public string Direction { get; set; } = "up";
        /// <summary>Height of the lobby level the ride boards on, or null when it boards outside a lobby.</summary>
        public double? BoardingLobbyHeight { get; set; }
    }

    /// <summary>The leg data of one trip, as recorded from routing and elevators.</summary>
    public sealed class TripStressParts
    {
        public List<RideStress> Rides { get; set; } = new List<RideStress>();
        public double StairFloors { get; set; }
        public double EscalatorFloors { get; set; }
        public double FullQueueEvents { get; set; }
        public double FailedSearches { get; set; }
        /// <summary>True when the 03:00 night reset ended the trip.</summary>
        public bool NightReset { get; set; }
    }

    /// <summary>
    /// Port of trip-stress.ts. The TS function `tripStress` is `Of`, since a member cannot share its
    /// class's name.
    /// </summary>
    public static class TripStress
    {
        public static TripStressParts EmptyTripParts() => new TripStressParts();

        /// <summary>Wait steps a tall lobby takes off an up ride that boards in it.</summary>
        public static double TallLobbyCut(string direction, double? lobbyHeight)
        {
            if (direction != "up" || lobbyHeight == null) return 0;
            return Balance.StressTallLobbyCut.TryGetValue(JsNumber.ToJsString(lobbyHeight.Value), out var cut) ? cut : 0;
        }

        /// <summary>The wait counted for stress: an up ride from a tall lobby loses part of it, never below 0.</summary>
        private static double CountedWait(RideStress ride) =>
            JsMath.Max(0, ride.WaitSteps - TallLobbyCut(ride.Direction, ride.BoardingLobbyHeight));

        /// <summary>Standard and service ride floors plus stair floors; express and escalators add none.</summary>
        private static double SlowFloors(TripStressParts parts)
        {
            var floors = parts.StairFloors;
            foreach (var ride in parts.Rides)
            {
                if (ride.ShaftKind != "express") floors += ride.RideFloors;
            }
            return floors;
        }

        private static double LongTripExtra(double floors)
        {
            foreach (var row in Balance.StressLongTrip)
            {
                if (floors >= row.From) return row.Extra;
            }
            return 0;
        }

        private static double PartsSum(TripStressParts parts)
        {
            var failed = parts.FailedSearches + (parts.NightReset ? 1 : 0);
            var sum =
                parts.StairFloors * Balance.StressStairFloor +
                parts.EscalatorFloors * Balance.StressEscalatorFloor +
                parts.FullQueueEvents * Balance.StressQueueFull +
                failed * Balance.StressNoRoute;
            foreach (var ride in parts.Rides) sum += CountedWait(ride) + ride.RideSteps;
            return sum;
        }

        /// <summary>Stress so far for person stress: no long-trip extra, capped like a finished trip.</summary>
        public static double TripStressSoFar(TripStressParts parts) => CappedStress(PartsSum(parts));

        /// <summary>Stress so far from running totals, for a trip in progress.</summary>
        public static double CappedStress(double sum) => JsMath.Max(0, JsMath.Min(Balance.StressTripCap, sum));

        /// <summary>Trip stress T from the running totals of a finished trip; calm can take it down to 0, no lower.</summary>
        public static double FinishedTripStress(double sum, double slowFloorCount) =>
            JsMath.Max(0, JsMath.Min(Balance.StressTripCap, sum + LongTripExtra(slowFloorCount)));

        /// <summary>Trip stress T in steps (SE-01 to SE-05).</summary>
        public static double Of(TripStressParts parts) => FinishedTripStress(PartsSum(parts), SlowFloors(parts));
    }
}
