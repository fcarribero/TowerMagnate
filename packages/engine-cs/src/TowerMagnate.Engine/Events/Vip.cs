using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of events/vip.ts.</summary>
    public static class Vip
    {
        private static double DayOf(double step) => Math.Floor(step / Clock.StepsPerDay);

        private static string NewVisitId(TowerState state)
        {
            var id = "e" + JsNumber.ToJsString(state.NextId);
            state.NextId += 1;
            return id;
        }

        /// <summary>
        /// Starts a VIP visit whose suite is booked at 12:00 on `day`. Returns null while another visit is
        /// in progress. The daily roll and the debug hook both open visits through here.
        /// </summary>
        public static VipVisit? OpenVipVisit(TowerState state, double day)
        {
            if (state.VipVisit != null) return null;
            var visit = new VipVisit
            {
                Id = NewVisitId(state),
                Day = day,
                StartedAtStars = state.Stars,
                UnitId = null,
                PersonId = null,
                Outcome = "pending",
            };
            state.VipVisit = visit;
            return visit;
        }

        /// <summary>A visit forced now books today if 12:00 is still ahead, otherwise tomorrow.</summary>
        public static VipVisit? OpenVipVisitNow(TowerState state)
        {
            var minute = Math.Floor(state.Step % Clock.StepsPerDay / Calendar.StepsPerMinute);
            var today = DayOf(state.Step);
            return OpenVipVisit(state, minute < PeopleSchedules.HotelBookingRollMinute ? today : today + 1);
        }

        /// <summary>Events spec 6.1: the chance in percent of the next roll, 100 on the guarantee day.</summary>
        public static double VipRollPercent(double dryDays)
        {
            if (dryDays + 1 >= Balance.VipGuaranteeDay) return 100;
            return Balance.VipBasePercent + Balance.VipStepPercent * dryDays;
        }

        /// <summary>
        /// Events spec 6.1: at 00:00, at exactly 3 stars with no visit in progress, roll with a chance that
        /// rises with each roll since the last VIP day.
        /// </summary>
        public static void RollVipVisit(StepContext context)
        {
            var state = context.State;
            if (state.Step % Clock.StepsPerDay != 0) return;
            if (state.Stars != Balance.VipStars || state.VipVisit != null) return;
            if (Rng.NextInt(state.Rng, 0, 99) >= VipRollPercent(state.VipDryDays))
            {
                state.VipDryDays += 1;
                return;
            }
            state.VipDryDays = 0;
            OpenVipVisit(state, DayOf(state.Step));
        }

        private static bool IsFreeCleanSuite(Unit unit)
        {
            var hotel = unit.Hotel;
            return unit.Type == "suite" &&
                hotel != null &&
                hotel.State == "clean" &&
                hotel.StayEndStep == null &&
                hotel.ArrivalStep == null;
        }

        private static Unit? LowestFreeSuite(TowerState state)
        {
            Unit? best = null;
            foreach (var unit in state.Units.Values)
            {
                if (!IsFreeCleanSuite(unit)) continue;
                if (best == null || Units.UnitNumber(unit.Id) < Units.UnitNumber(best.Id)) best = unit;
            }
            return best;
        }

        /// <summary>People spec 9: at 12:00 on the VIP day, before the hotel rolls, the VIP books a suite.</summary>
        private static void BookSuite(StepContext context)
        {
            var state = context.State;
            var visit = state.VipVisit;
            if (visit == null || visit.UnitId != null || visit.Day != DayOf(state.Step)) return;
            var free = LowestFreeSuite(state);
            if (free?.Hotel == null)
            {
                state.VipVisit = null;
                context.Events.AddRange(News.EmitNews(state, "news.vipNoSuite", new NewsTarget { EventId = visit.Id }));
                return;
            }
            StepCopy.WritableUnit(state, free);
            var suite = free;
            if (suite.Hotel == null) return;
            visit.UnitId = suite.Id;
            suite.Hotel.RollDue = false;
            var dayStart = visit.Day * Clock.StepsPerDay;
            suite.Hotel.ArrivalStep = dayStart + TimeWindows.DrawMinuteFromWindow(state.Rng, PeopleSchedules.VipArrival) * Calendar.StepsPerMinute;
            context.Events.AddRange(News.EmitNews(state, "news.vipArrives", new NewsTarget { EventId = visit.Id, UnitId = suite.Id }));
        }

        public static readonly ScheduledHook VipBookingHook = new ScheduledHook(
            "vip-booking",
            HookSchedule.EveryDay(Math.Floor(PeopleSchedules.HotelBookingRollMinute / 60), PeopleSchedules.HotelBookingRollMinute % 60),
            (context, _) => BookSuite(context));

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

        private static HotelRoom? HotelOf(TowerState state, string unitId) =>
            state.Units.TryGetValue(unitId, out var unit) ? unit.Hotel : null;

        private static bool IsStillBooked(TowerState state, string unitId)
        {
            var hotel = HotelOf(state, unitId);
            return hotel?.ArrivalStep != null || hotel?.StayEndStep != null;
        }

        /// <summary>The VIP is gone without leaving through an entrance, or will never come.</summary>
        private static bool IsVisitLost(TowerState state, VipVisit visit)
        {
            if (visit.UnitId == null) return false;
            if (visit.PersonId == null) return !IsStillBooked(state, visit.UnitId);
            return People.SlotOfPerson(state.People, visit.PersonId.Value) < 0;
        }

        private static bool StayGoesOn(TowerState state, VipVisit visit)
        {
            if (visit.UnitId == null || visit.PersonId == null) return false;
            return HotelOf(state, visit.UnitId)?.StayEndStep != null;
        }

        /// <summary>
        /// Events phase: rejects a visit whose VIP was removed or gave up, and forgets a judged visit once
        /// the VIP's stay is over. A visit that missed its 12:00 booking is dropped the next day.
        /// </summary>
        public static void RunVipVisit(StepContext context)
        {
            var state = context.State;
            var visit = state.VipVisit;
            if (visit == null) return;
            if (visit.UnitId == null)
            {
                if (DayOf(state.Step) > visit.Day) state.VipVisit = null;
                return;
            }
            if (visit.Outcome == "pending" && IsVisitLost(state, visit)) EndVipVisit(context, false);
            if (visit.Outcome != "pending" && !StayGoesOn(state, visit)) state.VipVisit = null;
        }

        /// <summary>Stars spec S-01: the VIP's stay counts 1 person instead of the suite's party of 2.</summary>
        public static bool IsVipStay(TowerState state, string unitId)
        {
            var visit = state.VipVisit;
            return visit != null && visit.UnitId == unitId && visit.PersonId != null;
        }
    }
}
