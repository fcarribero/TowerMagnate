using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of outside-tower.ts.</summary>
    public static class OutsideTower
    {
        private static readonly double OfficeWorkerKind = Array.IndexOf(Shared.People.PersonKinds, "officeWorker");
        private static readonly double ResidentKind = Array.IndexOf(Shared.People.PersonKinds, "resident");
        private static readonly double StaffKind = Array.IndexOf(Shared.People.PersonKinds, "staff");

        private static double TripAt(PersonPool pool, int slot) => slot < pool.Trip.Count ? pool.Trip[slot] : People.NoTrip;

        /// <summary>
        /// A worker is out of the tower before arriving, after giving up, and whenever they have no
        /// plan: on weekends, after leaving for the day and from move-in until the next daily plan.
        /// </summary>
        private static bool OfficeWorkerIsOutside(PersonPool pool, int slot)
        {
            var phase = OfficeRoutine.RoutinePhaseAt(pool, slot);
            return phase == null || phase == "waitingToArrive" || phase == "givingUpArrival";
        }

        private static bool ResidentIsOutside(PersonPool pool, int slot) =>
            ResidentRoutine.ResidentPhaseOf(TripAt(pool, slot)) == "outside";

        /// <summary>True for a resident or hotel guest who is in bed.</summary>
        public static bool IsAsleep(PersonPool pool, int slot)
        {
            var kind = pool.Kind[slot];
            if (kind == ResidentKind || kind == Children.ChildKind)
            {
                // A child's trip number is a copy of the guardian's, so the child sleeps and goes out with them.
                return ResidentRoutine.ResidentPhaseOf(TripAt(pool, slot)) == "sleeping";
            }
            return HotelGuestTrip.GuestPhaseAt(pool, slot) == "sleeping";
        }

        /// <summary>
        /// True for someone who has a plan for today but is not in the tower yet, or has gone out.
        /// The pool still holds the place they last stood, usually a lobby end, so they must not be drawn.
        /// </summary>
        public static bool IsOutsideTower(PersonPool pool, int slot)
        {
            if (Trek.IsOnTrek(pool, slot)) return false;
            var kind = pool.Kind[slot];
            if (kind == OfficeWorkerKind) return OfficeWorkerIsOutside(pool, slot);
            if (kind == ResidentKind || kind == Children.ChildKind) return ResidentIsOutside(pool, slot);
            if (kind == StaffKind) return VenueStaff.IsStaffOutside(pool, slot);
            if (PolicePhase.IsPolice(pool, slot)) return PolicePhase.PolicePhaseAt(pool, slot) == "off";
            return HotelGuestTrip.GuestPhaseAt(pool, slot) == "outside";
        }
    }
}
