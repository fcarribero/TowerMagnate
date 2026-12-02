using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of events/vip.ts. PARTIAL: `IsVipStay` (population) and the parts hotel-guests.ts calls
    /// (`IsVipBooking`, `VipTripStress`, `EndVipVisit`, `VipLeftTower`); the visit rolls, the booking
    /// hook and the events phase come with Task 14.
    /// </summary>
    public static class Vip
    {
        /// <summary>The VIP of the visit in progress who has not appeared yet and is due in this suite.</summary>
        public static bool IsVipBooking(TowerState state, string roomId)
        {
            var visit = state.VipVisit;
            return visit?.Outcome == "pending" && visit.UnitId == roomId && visit.PersonId == null;
        }

        /// <summary>People spec 9: the average stress of all the VIP's trips, including the trip out.</summary>
        public static double VipTripStress(TowerState state, double personId)
        {
            var trips = TripLedger.TripsOf(state, personId);
            if (trips.Count == 0) return 0;
            double sum = 0;
            foreach (var trip in trips) sum += trip.Stress;
            return sum / trips.Count;
        }

        /// <summary>
        /// Events spec 6.3: judges the visit once. An approval that started at 3 stars sets the flag; a
        /// rejection never clears it.
        /// </summary>
        public static void EndVipVisit(StepContext context, bool approved)
        {
            var state = context.State;
            var visit = state.VipVisit;
            if (visit == null || visit.Outcome != "pending") return;
            visit.Outcome = approved ? "approved" : "rejected";
            if (approved && visit.StartedAtStars == Balance.VipStars) state.VipApproved = true;
            var key = approved ? "news.vipApproved" : "news.vipRejected";
            context.Events.AddRange(News.EmitNews(state, key, new NewsTarget { EventId = visit.Id, UnitId = visit.UnitId }));
        }

        /// <summary>
        /// The VIP's last trip ended and they leave the tower. Only a VIP who left through an entrance with
        /// low stress approves the visit.
        /// </summary>
        public static void VipLeftTower(StepContext context, double personId, bool atEntrance)
        {
            var visit = context.State.VipVisit;
            if (visit?.PersonId != personId) return;
            var calm = VipTripStress(context.State, personId) < Balance.VipMaxStressSteps;
            EndVipVisit(context, atEntrance && calm);
        }

        /// <summary>Stars spec S-01: the VIP's stay counts 1 person instead of the suite's party of 2.</summary>
        public static bool IsVipStay(TowerState state, string unitId)
        {
            var visit = state.VipVisit;
            return visit != null && visit.UnitId == unitId && visit.PersonId != null;
        }
    }
}
