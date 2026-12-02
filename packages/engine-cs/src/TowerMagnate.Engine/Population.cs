using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    public sealed class PopulationBreakdown
    {
        public double Offices { get; set; }
        public double Condos { get; set; }
        public double Hotel { get; set; }
        public double Venues { get; set; }
        public double Total { get; set; }

        public override bool Equals(object? obj) =>
            obj is PopulationBreakdown other &&
            Offices == other.Offices && Condos == other.Condos && Hotel == other.Hotel &&
            Venues == other.Venues && Total == other.Total;

        public override int GetHashCode() => System.HashCode.Combine(Offices, Condos, Hotel, Venues, Total);
    }

    /// <summary>Port of population.ts.</summary>
    public static class Population
    {
        private const double VipPopulation = 1;

        private static readonly HashSet<string> CountedVenueTypes = new HashSet<string>(System.StringComparer.Ordinal)
        {
            "fast-food",
            "restaurant",
            "retail-shop",
        };

        private static double OfficePopulation(Unit unit) =>
            unit.Type == "office" && unit.Lease != null ? Balance.OfficePopulation : 0;

        /// <summary>The people of a sold condo, children included; CONDO_POPULATION when none are in the pool.</summary>
        private static double CondoPopulation(TowerState state, Unit unit)
        {
            if (unit.Type != "condo" || unit.Sale == null) return 0;
            var counted = People.CountPeopleOfUnit(state.People, unit.Id);
            return counted != 0 ? counted : Balance.CondoPopulation;
        }

        private static double HotelPopulation(TowerState state, Unit unit)
        {
            if (!Balance.HotelPartySize.ContainsKey(unit.Type) || unit.Hotel?.StayEndStep == null) return 0;
            return Vip.IsVipStay(state, unit.Id) ? VipPopulation : Balance.HotelPartySize[unit.Type];
        }

        private static double VenuePopulation(Unit unit)
        {
            if (!CountedVenueTypes.Contains(unit.Type) || unit.Venue == null) return 0;
            return unit.Venue.PreviousDayCount;
        }

        [ThreadStatic]
        private static Func<TowerState, PopulationBreakdown?>? _testReplacement;

        /// <summary>
        /// For tests only, the C# stand-in for the vi.mock of population.ts in wedding.test.ts: while set,
        /// PopulationOf returns what the function gives, or the real population when it gives null. It
        /// holds for the calling thread only, so tests that run in parallel on other threads do not see it.
        /// </summary>
        internal static void ReplaceForTests(Func<TowerState, PopulationBreakdown?>? replacement) =>
            _testReplacement = replacement;

        /// <summary>Population at the current step, computed from the tower's state (stars.md 3).</summary>
        public static PopulationBreakdown PopulationOf(TowerState state)
        {
            var replacement = _testReplacement;
            if (replacement != null)
            {
                var replaced = replacement(state);
                if (replaced != null) return replaced;
            }
            var breakdown = new PopulationBreakdown();
            foreach (var unit in state.Units.Values)
            {
                breakdown.Offices += OfficePopulation(unit);
                breakdown.Condos += CondoPopulation(state, unit);
                breakdown.Hotel += HotelPopulation(state, unit);
                breakdown.Venues += VenuePopulation(unit);
            }
            breakdown.Total = breakdown.Offices + breakdown.Condos + breakdown.Hotel + breakdown.Venues;
            return breakdown;
        }
    }
}
