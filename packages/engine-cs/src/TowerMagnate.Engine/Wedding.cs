using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of wedding.ts.</summary>
    public static class Wedding
    {
        private static readonly double GuestKind = Array.IndexOf(Shared.People.PersonKinds, "weddingGuest");

        /// <summary>Where a wedding guest is, kept in the person's `trip` number.</summary>
        private const double GuestOutside = 1;
        public const double GuestOnTheWay = 2;
        public const double GuestInside = 3;

        private static readonly double WeddingPopulation = Balance.StarPopulationThresholds["5"];

        private static Unit? FindCathedral(TowerState state) =>
            state.Units.Values.FirstOrDefault(unit => unit.Type == "cathedral");

        private static double StepOfMinute(double day, double minute) => day * Clock.StepsPerDay + minute * Calendar.StepsPerMinute;

        private static double DeadlineStep(WeddingAttempt wedding) => StepOfMinute(wedding.Day, PeopleSchedules.WeddingDeadlineMinute);

        private static double LeaveStep(WeddingAttempt wedding) => StepOfMinute(wedding.Day, PeopleSchedules.WeddingGuestsLeaveMinute);

        private static List<double> DrawArrivals(TowerState state, double day)
        {
            var arrivals = new List<double>();
            for (var guest = 0; guest < PeopleSchedules.WeddingGuests; guest++)
            {
                arrivals.Add(StepOfMinute(day, TimeWindows.DrawMinuteFromWindow(state.Rng, PeopleSchedules.WeddingGuestArrival)));
            }
            JsArray.StableSort(arrivals, (a, b) => a.CompareTo(b));
            return arrivals;
        }

        private static void OpenWedding(TowerState state, Unit cathedral, double day)
        {
            state.Wedding = new WeddingAttempt
            {
                Day = day,
                Cathedral = cathedral.Id,
                Arrivals = DrawArrivals(state, day),
                Inside = 0,
                Outcome = "pending",
            };
            state.LastWeddingDay = day;
        }

        /// <summary>Stars spec 7.1: at 00:00 on a weekend day, after the counts roll, an attempt may be due.</summary>
        public static void StartWeddingAttempt(StepContext context, HookOccurrence occurrence)
        {
            var state = context.State;
            if (!Calendar.IsWeekendDay(occurrence.Weekday) || state.Stars != 5) return;
            var cathedral = FindCathedral(state);
            if (cathedral == null || Population.PopulationOf(state).Total < WeddingPopulation) return;
            OpenWedding(state, cathedral, occurrence.DayNumber);
        }

        /// <summary>
        /// Starts today's attempt on the built cathedral without the weekend, star and population checks.
        /// Returns null when there is no cathedral or an attempt is already running.
        /// </summary>
        public static WeddingAttempt? StartWeddingNow(TowerState state)
        {
            var cathedral = FindCathedral(state);
            if (cathedral == null || state.Wedding != null) return null;
            OpenWedding(state, cathedral, Math.Floor(state.Step / Clock.StepsPerDay));
            return state.Wedding;
        }

        public static readonly ScheduledHook WeddingAttemptHook = new ScheduledHook(
            "wedding-attempt",
            HookSchedule.EveryDay(0, 0),
            StartWeddingAttempt);

        private static void Fail(StepContext context, WeddingAttempt wedding)
        {
            wedding.Outcome = "failed";
            context.Events.AddRange(News.EmitNews(context.State, "news.weddingFailed"));
        }

        /// <summary>Stars spec 7.2: the 40th guest inside before 12:30 gives the Torre rank.</summary>
        private static void Complete(StepContext context, WeddingAttempt wedding)
        {
            var state = context.State;
            wedding.Outcome = "completed";
            state.Stars = 6;
            context.Events.Add(new StarsChangedEvent { Step = state.Step, Stars = 6, Unlocked = new List<string>() });
            context.Events.Add(new WeddingCompletedEvent { Step = state.Step });
            context.Events.AddRange(News.EmitNews(state, "news.towerRank"));
        }

        /// <summary>Every guest leaves the tower and the attempt is over.</summary>
        private static void EndAttempt(TowerState state, WeddingAttempt wedding)
        {
            People.RemovePeopleOfUnit(state, wedding.Cathedral);
            state.Wedding = null;
        }

        /// <summary>Guests appear at the street entrance; with no main lobby there is nowhere to appear.</summary>
        private static void AdmitGuests(TowerState state, WeddingAttempt wedding)
        {
            var homeUnit = People.ParseUnitNumber(wedding.Cathedral) ?? 0;
            while (wedding.Arrivals.Count > 0 && wedding.Arrivals[0] == state.Step)
            {
                wedding.Arrivals.RemoveAt(0);
                var onRight = Rng.Chance(state.Rng, 0.5);
                if (OfficeRoutine.EntrancePlace(state, onRight) == null) continue;
                var street = Street.StreetPlace(onRight);
                People.AddPerson(state, new NewPerson { Kind = "weddingGuest", HomeUnit = homeUnit, Level = street.Level, Column = street.Column });
                var newestSlot = state.People.Id.Count - 1;
                state.People.Trip[newestSlot] = GuestOutside;
                state.People.DueStep[newestSlot] = state.Step;
            }
        }

        /// <summary>Runs the attempt's clock: guests appear, the cathedral may go, 12:30 and 15:00 pass.</summary>
        private static void RunAttempt(StepContext context, WeddingAttempt wedding)
        {
            var state = context.State;
            if (!state.Units.ContainsKey(wedding.Cathedral))
            {
                if (wedding.Outcome == "pending") Fail(context, wedding);
                EndAttempt(state, wedding);
                return;
            }
            if (state.Step == LeaveStep(wedding))
            {
                EndAttempt(state, wedding);
                return;
            }
            if (state.Step == DeadlineStep(wedding) && wedding.Outcome == "pending") Fail(context, wedding);
            AdmitGuests(state, wedding);
        }

        /// <summary>
        /// A guest with a vehicle and a free space gets out next to the car and walks to the cathedral
        /// from there (people spec 17.2). False when they did not come by car.
        /// </summary>
        private static bool DriveIn(StepContext context, int slot, Unit cathedral)
        {
            var state = context.State;
            var pool = state.People;
            var streetLevel = pool.Level[slot];
            var streetColumn = pool.Column[slot];
            var car = Parking.ParkOnArrival(context, slot);
            if (car == null) return false;
            pool.Level[slot] = car.Value.Level;
            pool.Column[slot] = car.Value.Column;
            if (Trek.StartTrek(context, slot, OfficeRoutine.UnitTrekPlace(cathedral))) return true;
            Parking.Unpark(state, pool.Id[slot]);
            pool.Level[slot] = streetLevel;
            pool.Column[slot] = streetColumn;
            return false;
        }

        /// <summary>The trip to the cathedral is required: with no route the guest tries again later.</summary>
        private static void SetOff(StepContext context, int slot, WeddingAttempt wedding)
        {
            var state = context.State;
            var pool = state.People;
            var cathedral = state.Units[wedding.Cathedral];
            pool.DueStep[slot] = People.NothingDue;
            if (DriveIn(context, slot, cathedral) || Trek.StartTrek(context, slot, OfficeRoutine.UnitTrekPlace(cathedral)))
            {
                pool.Trip[slot] = GuestOnTheWay;
                return;
            }
            TripLedger.AddFailedSearch(pool, slot);
            pool.DueStep[slot] = state.Step + PeopleSchedules.RouteRetrySteps;
        }

        private static void EnterCathedral(StepContext context, int slot, WeddingAttempt wedding)
        {
            var pool = context.State.People;
            pool.Trip[slot] = GuestInside;
            pool.DueStep[slot] = People.NothingDue;
            wedding.Inside += 1;
            var allInside = wedding.Inside == PeopleSchedules.WeddingGuests;
            if (allInside && wedding.Outcome == "pending" && context.State.Step < DeadlineStep(wedding)) Complete(context, wedding);
        }

        private static readonly SimulationSystem GuestSystem = People.CreatePeopleSystem((context, slot) =>
        {
            var wedding = context.State.Wedding;
            var pool = context.State.People;
            if (wedding == null || pool.Kind[slot] != GuestKind) return;
            if (pool.Trip[slot] == GuestOutside) SetOff(context, slot, wedding);
            else if (pool.Trip[slot] == GuestOnTheWay) EnterCathedral(context, slot, wedding);
            else pool.DueStep[slot] = People.NothingDue;
        });

        /// <summary>
        /// The wedding of the day (people spec 15): guests appear, walk to the cathedral and leave at
        /// 15:00. Does nothing on a day without an attempt.
        /// </summary>
        public static void WeddingSystem(StepContext context)
        {
            var wedding = context.State.Wedding;
            if (wedding == null) return;
            RunAttempt(context, wedding);
            if (context.State.Wedding != null) GuestSystem(context);
        }
    }
}
