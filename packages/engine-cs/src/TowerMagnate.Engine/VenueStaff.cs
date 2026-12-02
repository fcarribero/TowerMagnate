using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>What one crew member is doing today, kept in the person's `trip` number.</summary>
    public sealed class StaffRoutine
    {
        public StaffRoutine(string phase, bool entranceOnRight)
        {
            Phase = phase;
            EntranceOnRight = entranceOnRight;
        }

        /// <summary>One of `VenueStaff.StaffPhases`.</summary>
        public string Phase { get; set; }
        /// <summary>The lobby end used to come in, tried first when walking out.</summary>
        public bool EntranceOnRight { get; set; }
    }

    /// <summary>
    /// Port of venue-staff.ts. So far only the routine encoding and `IsStaffOutside`, which
    /// outside-tower needs (Task 10); the crews themselves come with Task 12.
    /// </summary>
    public static class VenueStaff
    {
        /// <summary>
        /// What a crew member is doing: outside until the arrival step, walking in, working inside the
        /// unit until closing, or walking out. `toPile` and `carrying` are only read from saves made when
        /// the crew still carried the bags out themselves.
        /// </summary>
        public static readonly string[] StaffPhases =
        {
            "outside",
            "walkingIn",
            "working",
            "toPile",
            "carrying",
            "leaving",
        };

        private const double PhaseRange = 8;

        private static readonly double StaffKind = Array.IndexOf(Shared.People.PersonKinds, "staff");

        /// <summary>Packs the routine into a positive integer; a routine always has a phase, so it is never 0.</summary>
        public static double EncodeStaffRoutine(StaffRoutine routine) =>
            (routine.EntranceOnRight ? PhaseRange : 0) + Array.IndexOf(StaffPhases, routine.Phase) + 1;

        public static StaffRoutine? DecodeStaffRoutine(double packedTrip)
        {
            if (packedTrip == People.NoTrip) return null;
            var index = (packedTrip - 1) % PhaseRange;
            if (index < 0 || index >= StaffPhases.Length || !JsMath.IsInteger(index)) return null;
            return new StaffRoutine(StaffPhases[(int)index], packedTrip > PhaseRange);
        }

        private static bool IsStaff(PersonPool pool, int slot) => pool.Kind[slot] == StaffKind;

        /// <summary>The routine of the crew member in this slot, or null while they have none or are not crew.</summary>
        public static StaffRoutine? StaffRoutineAt(PersonPool pool, int slot) =>
            IsStaff(pool, slot) ? DecodeStaffRoutine(slot < pool.Trip.Count ? pool.Trip[slot] : People.NoTrip) : null;

        /// <summary>True for crew with no plan, or who are still waiting to arrive.</summary>
        public static bool IsStaffOutside(PersonPool pool, int slot)
        {
            var phase = StaffRoutineAt(pool, slot)?.Phase;
            return phase == null || phase == "outside";
        }
    }
}
