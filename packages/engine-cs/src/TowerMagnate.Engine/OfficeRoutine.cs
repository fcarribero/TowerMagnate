using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>What one office worker is doing today, kept in the person's `trip` number (TS `OfficeRoutine`).</summary>
    public sealed class OfficeRoutineData
    {
        /// <summary>One of `OfficeRoutine.RoutinePhases`.</summary>
        public string Phase { get; set; } = "";
        public bool LunchHandled { get; set; }
        /// <summary>The street entrance used to come in, so the worker leaves by the same one.</summary>
        public bool EntranceOnRight { get; set; }
        /// <summary>Unit number of the fast food or medical center being visited, or 0.</summary>
        public double Venue { get; set; }
        /// <summary>Whether the worker goes to a medical center before leaving.</summary>
        public bool Medical { get; set; }
        public double LunchMinute { get; set; }
        public double LeaveMinute { get; set; }
    }

    /// <summary>
    /// Port of office-routine.ts. So far `EntrancePlace` and `UnitPlace`, which unit-connections needs,
    /// and the routine encoding, which outside-tower needs (Task 10); the routine itself comes with Task 12.
    /// </summary>
    public static class OfficeRoutine
    {
        public static readonly string[] RoutinePhases =
        {
            "waitingToArrive",
            "walkingIn",
            "givingUpArrival",
            "atOffice",
            "toLunch",
            "atLunch",
            "backFromLunch",
            "toMedical",
            "atMedical",
            "leaving",
        };

        private const double MinutesPerDay = 24 * 60;
        private const double VenueRange = 1_000_000;
        private const double PhaseRange = 16;
        /// <summary>Everything packed below the medical flag, which sits on top so older saves still decode.</summary>
        private const double PackedRange = MinutesPerDay * MinutesPerDay * VenueRange * 2 * 2 * PhaseRange;

        /// <summary>Packs the routine into a positive integer; a routine always has a phase, so it is never 0.</summary>
        public static double EncodeRoutine(OfficeRoutineData routine)
        {
            double phase = Array.IndexOf(RoutinePhases, routine.Phase) + 1;
            var packed = routine.LunchMinute * MinutesPerDay + routine.LeaveMinute;
            packed = packed * VenueRange + routine.Venue;
            packed = packed * 2 + (routine.EntranceOnRight ? 1 : 0);
            packed = packed * 2 + (routine.LunchHandled ? 1 : 0);
            return (routine.Medical ? PackedRange : 0) + packed * PhaseRange + phase;
        }

        /// <summary>The phase of a packed routine, or null (the `phase` of `DecodeRoutine`, without the object).</summary>
        public static string? RoutinePhaseOf(double packedTrip)
        {
            if (packedTrip == People.NoTrip) return null;
            var trip = packedTrip >= PackedRange ? packedTrip - PackedRange : packedTrip;
            var index = (trip % PhaseRange) - 1;
            if (index < 0 || index >= RoutinePhases.Length || !JsMath.IsInteger(index)) return null;
            return RoutinePhases[(int)index];
        }

        public static OfficeRoutineData? DecodeRoutine(double packedTrip)
        {
            var phase = RoutinePhaseOf(packedTrip);
            if (phase == null) return null;
            var medical = packedTrip >= PackedRange;
            var trip = medical ? packedTrip - PackedRange : packedTrip;
            var rest = Math.Floor(trip / PhaseRange);
            var lunchHandled = rest % 2 == 1;
            rest = Math.Floor(rest / 2);
            var entranceOnRight = rest % 2 == 1;
            rest = Math.Floor(rest / 2);
            var venue = rest % VenueRange;
            var times = Math.Floor(rest / VenueRange);
            return new OfficeRoutineData
            {
                Phase = phase,
                LunchHandled = lunchHandled,
                EntranceOnRight = entranceOnRight,
                Venue = venue,
                Medical = medical,
                LunchMinute = Math.Floor(times / MinutesPerDay),
                LeaveMinute = times % MinutesPerDay,
            };
        }

        private static double TripAt(PersonPool pool, int slot) => slot >= 0 && slot < pool.Trip.Count ? pool.Trip[slot] : People.NoTrip;

        /// <summary>The routine of the person in this slot, or null while they have none.</summary>
        public static OfficeRoutineData? RoutineAt(PersonPool pool, int slot) => DecodeRoutine(TripAt(pool, slot));

        /// <summary>The phase of `RoutineAt`, without building the routine.</summary>
        public static string? RoutinePhaseAt(PersonPool pool, int slot) => RoutinePhaseOf(TripAt(pool, slot));

        /// <summary>The cell at one end of the main lobby, or null while the tower has no main lobby.</summary>
        public static (double Level, double Column)? EntrancePlace(TowerState state, bool onRight)
        {
            var ends = Street.MainLobbyEnds(state);
            if (ends == null) return null;
            return (1, onRight ? ends.Value.Right : ends.Value.Left);
        }

        /// <summary>The door of a unit: its bottom level, at the middle column.</summary>
        public static (double Level, double Column) UnitPlace(double level, double x, string type) =>
            (level, x + Math.Floor(Balance.UnitCatalog[type].Width / 2));

        public static (double Level, double Column) UnitPlace(Unit unit) => UnitPlace(unit.Level, unit.X, unit.Type);
    }
}
