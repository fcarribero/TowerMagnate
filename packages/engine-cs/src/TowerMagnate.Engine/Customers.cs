using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>The factors of one venue's outside customers for a day (TS `OutsideCustomerFactors`).</summary>
    public sealed class OutsideCustomerFactors
    {
        /// <summary>"fast-food", "restaurant" or "retail-shop".</summary>
        public string Type { get; set; } = "";
        /// <summary>Price over appraisal (pricing.ts).</summary>
        public double PriceRatio { get; set; }
        public bool Weekend { get; set; }
        /// <summary>Average trip stress of yesterday's visits in steps, or null when nobody walked there.</summary>
        public double? AverageStress { get; set; }
        public bool Subway { get; set; }
    }

    /// <summary>The 00:00 plan, the 03:00 send-home and the walking system of outside visitors (TS `CustomerSystems`).</summary>
    public sealed class CustomerSystems
    {
        public CustomerSystems(ScheduledHook planHook, ScheduledHook nightHook, SimulationSystem system)
        {
            PlanHook = planHook;
            NightHook = nightHook;
            System = system;
        }

        public ScheduledHook PlanHook { get; }
        public ScheduledHook NightHook { get; }
        /// <summary>Sends customers in at their appearance step and walks them through the visit.</summary>
        public SimulationSystem System { get; }
    }

    /// <summary>
    /// Port of customers.ts: outside customers of fast food, restaurants and retail shops (people spec 11),
    /// and the audience and guests of cinemas and party halls (12, 13).
    /// </summary>
    public static class Customers
    {
        private static readonly string[] CustomerVenueTypes = PeopleSchedules.CustomerArrival.Keys.ToArray();

        private static bool IsCustomerVenueType(string type) => Array.IndexOf(CustomerVenueTypes, type) >= 0;

        private static double Percent(double factor) => JsMath.Round(factor * 100);

        private static readonly PriceTable RetailPriceCustomerFactor = new PriceTable
        {
            High = PeopleSchedules.RetailPriceCustomerFactor["high"],
            Normal = PeopleSchedules.RetailPriceCustomerFactor["normal"],
            Low = PeopleSchedules.RetailPriceCustomerFactor["low"],
            Minimum = PeopleSchedules.RetailPriceCustomerFactor["minimum"],
        };

        /// <summary>
        /// Outside customers for one day, N = floor(base x price x stress x subway) (people spec 11.3).
        /// The factors are multiplied as whole percents so the floor never lands one short.
        /// </summary>
        public static double OutsideCustomerCount(OutsideCustomerFactors factors)
        {
            var bases = PeopleSchedules.OutsideCustomerBase[factors.Type];
            var baseCount = factors.Weekend ? bases.Weekend : bases.Weekday;
            var price = factors.Type == "retail-shop" ? Pricing.ByPriceRatio("retail-shop", RetailPriceCustomerFactor, factors.PriceRatio) : 1;
            var stress = factors.AverageStress == null ? 1 : PersonStress.VenueStressFactor(factors.AverageStress.Value);
            var subway = factors.Subway ? PeopleSchedules.SubwayVisitorFactor : 1;
            var product = baseCount * Percent(price) * Percent(stress) * Percent(subway);
            return Math.Floor(product / 1_000_000);
        }

        private static bool HasSubwayStation(TowerState state) => OutsideEntrances.SubwayStation(state) != null;

        private static List<Unit> VenuesById(TowerState state)
        {
            var venues = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (unit.Venue != null) venues.Add(unit);
            }
            JsArray.StableSort(venues, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            return venues;
        }

        private static bool GetsCustomers(Unit unit)
        {
            if (unit.Venue == null || !IsCustomerVenueType(unit.Type) || !unit.ActiveToday) return false;
            return unit.Type != "retail-shop" || unit.Lease != null;
        }

        /// <summary>
        /// When customers appear at a venue. A fast food with hours the player changed gets the standard
        /// windows stretched or squeezed over its own open hours, leaving the last 30 minutes before
        /// closing free of new arrivals.
        /// </summary>
        private static IReadOnlyList<WindowPart> ArrivalWindows(Unit unit)
        {
            var standard = PeopleSchedules.CustomerArrival[unit.Type];
            if (unit.Type != "fast-food") return standard;
            var hours = PeopleSchedules.VenueHoursOf(unit.Type, unit.Hours);
            var first = standard[0];
            var last = standard[standard.Length - 1];
            if (hours.Open == first.From && hours.Close == PeopleSchedules.VenueHours["fast-food"].Close) return standard;
            var to = JsMath.Max(hours.Open + 1, hours.Close - 30);
            var scale = (to - hours.Open) / (last.To - first.From);
            return standard.Select(part => new WindowPart(
                JsMath.Round(hours.Open + (part.From - first.From) * scale),
                JsMath.Max(
                    JsMath.Round(hours.Open + (part.From - first.From) * scale) + 1,
                    JsMath.Round(hours.Open + (part.To - first.From) * scale)),
                part.Weight)).ToArray();
        }

        /// <summary>Appearance steps for `count` customers, drawn from the venue's window, earliest first.</summary>
        private static List<double> DrawAppearanceSteps(TowerState state, Unit unit, double count, double dayStart)
        {
            var windows = ArrivalWindows(unit);
            var minutes = new List<double>();
            for (var index = 0; index < count; index++) minutes.Add(TimeWindows.DrawMinuteFromWindow(state.Rng, windows));
            JsArray.StableSort(minutes, (a, b) => a.CompareTo(b));
            return minutes.Select(minute => dayStart + minute * Calendar.StepsPerMinute).ToList();
        }

        /// <summary>Every show of the day gets the same number of visitors, from the venue's cap and yesterday's stress.</summary>
        private static List<double> PlanShowVisitors(TowerState state, Unit unit, double? averageStress, bool subway, double dayStart)
        {
            var cap = ShowVisitors.ShowCapacity(state, unit);
            var guestsPerShow = ShowVisitors.ShowGuestCount(new ShowGuestFactors { Cap = cap, AverageStress = averageStress, Subway = subway });
            return ShowVisitors.DrawShowArrivals(state, unit, guestsPerShow, dayStart);
        }

        /// <summary>
        /// At 00:00 every venue's day count rolls over (stars spec 3.2), then each food venue and each
        /// let shop gets the day's outside customers from yesterday's stress, in increasing unit id.
        /// </summary>
        private static void PlanCustomers(StepContext context, HookOccurrence occurrence)
        {
            var state = context.State;
            var weekend = Calendar.IsWeekendDay(occurrence.Weekday);
            var subway = HasSubwayStation(state);
            foreach (var unit in VenuesById(state))
            {
                StepCopy.WritableUnit(state, unit);
                var venue = unit.Venue!;
                var averageStress = Venues.RollVenueDay(venue);
                venue.Customers = new List<double>();
                if (ShowVisitors.IsShowVenue(unit))
                {
                    venue.Customers = PlanShowVisitors(state, unit, averageStress, subway, occurrence.Step);
                    continue;
                }
                if (!GetsCustomers(unit)) continue;
                var count = OutsideCustomerCount(new OutsideCustomerFactors
                {
                    Type = unit.Type,
                    PriceRatio = Pricing.PriceRatio(unit),
                    Weekend = weekend,
                    AverageStress = averageStress,
                    Subway = subway,
                });
                venue.Customers = DrawAppearanceSteps(state, unit, count, occurrence.Step);
            }
        }

        private static void SetPhase(TowerState state, int slot, string phase, CustomerEntrance entrance) =>
            state.People.Trip[slot] = VenueVisitors.EncodeCustomerTrip(new CustomerTrip(phase, entrance));

        /// <summary>Puts the customer at the entrance's door and starts the walk to the venue, if it has a route.</summary>
        private static bool EnterBy(StepContext context, int slot, Unit unit, CustomerEntrance entrance)
        {
            var state = context.State;
            var start = OutsideEntrances.EntranceStart(state, entrance);
            if (start == null) return false;
            state.People.Level[slot] = start.Value.Level;
            state.People.Column[slot] = start.Value.Column;
            SetPhase(state, slot, "toVenue", entrance);
            return Trek.StartTrek(context, slot, OfficeRoutine.UnitTrekPlace(unit));
        }

        /// <summary>
        /// A visitor with a vehicle and a free space appears next to the car and walks to the venue (people
        /// spec 17.2). The drawn entrance is kept for the way out, in case the car is gone by then.
        /// </summary>
        private static bool DriveIn(StepContext context, int slot, Unit unit, CustomerEntrance entrance)
        {
            var state = context.State;
            var car = Parking.ParkOnArrival(context, slot);
            if (car == null) return false;
            state.People.Level[slot] = car.Value.Level;
            state.People.Column[slot] = car.Value.Column;
            SetPhase(state, slot, "toVenue", entrance);
            if (Trek.StartTrek(context, slot, OfficeRoutine.UnitTrekPlace(unit))) return true;
            Parking.Unpark(state, state.People.Id[slot]);
            return false;
        }

        /// <summary>
        /// A customer appears at an entrance, or next to their car, and walks to the venue. A subway customer with no route
        /// switches to the street at once; with no route from the street either, they never come.
        /// </summary>
        private static void SendCustomer(StepContext context, Unit unit, Unit? station)
        {
            var state = context.State;
            var entrance = OutsideEntrances.DrawEntrance(state, station);
            var start = OutsideEntrances.EntranceStart(state, entrance);
            if (start == null) return;
            var personId = People.AddPerson(state, new NewPerson
            {
                Kind = ShowVisitors.IsShowVenue(unit) ? ShowVisitors.ShowVisitorKind(unit.Type) : "customer",
                HomeUnit = Units.UnitNumber(unit.Id),
                Level = start.Value.Level,
                Column = start.Value.Column,
            });
            var slot = People.SlotOfPerson(state.People, personId);
            if (DriveIn(context, slot, unit, entrance)) return;
            if (EnterBy(context, slot, unit, entrance)) return;
            if (entrance.Kind == "subway" && EnterBy(context, slot, unit, OutsideEntrances.StreetEntrance(state))) return;
            People.RemovePerson(state, personId);
        }

        private static void SendDueCustomers(StepContext context)
        {
            var state = context.State;
            if (state.Step % Calendar.StepsPerMinute != 0) return;
            var due = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                var customers = unit.Venue?.Customers;
                if (customers != null && customers.Count > 0 && customers[0] <= state.Step) due.Add(unit);
            }
            JsArray.StableSort(due, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            if (due.Count == 0) return;
            var station = OutsideEntrances.SubwayStation(state);
            foreach (var unit in due)
            {
                StepCopy.WritableUnit(state, unit);
                var customers = unit.Venue!.Customers;
                while (customers.Count > 0 && customers[0] <= state.Step)
                {
                    customers.RemoveAt(0);
                    SendCustomer(context, unit, station);
                }
            }
        }

        private static double MinuteOfDay(TowerState state) => Math.Floor((state.Step % Clock.StepsPerDay) / Calendar.StepsPerMinute);

        private static double ClosingMinuteOf(TowerState state, Unit unit)
        {
            var day = Math.Floor(state.Step / Clock.StepsPerDay);
            return PeopleSchedules.ClosingMinute(unit.Type, PeopleSchedules.VenueHoursOf(unit.Type, unit.Hours).Close, unit.Id, day);
        }

        private static bool IsOpen(TowerState state, Unit unit, double minute)
        {
            if (!unit.ActiveToday || !VenueStaff.IsVenueStaffed(state, unit)) return false;
            var hours = PeopleSchedules.VenueHoursOf(unit.Type, unit.Hours);
            var hasTenant = unit.Type != "retail-shop" || unit.Lease != null;
            var lastEntry = ClosingMinuteOf(state, unit) - PeopleSchedules.CustomerLastEntryMinutes;
            return hasTenant && minute >= hours.Open && minute < lastEntry;
        }

        /// <summary>True while a venue that takes customers is open for new ones, by the player's hours.</summary>
        public static bool IsVenueOpenNow(TowerState state, Unit unit) => GetsCustomers(unit) && IsOpen(state, unit, MinuteOfDay(state));

        private static Unit? CustomerVenueOf(TowerState state, int slot)
        {
            if (!state.Units.TryGetValue("u" + JsNumber.ToJsString(state.People.HomeUnit[slot]), out var unit)) return null;
            return unit.Venue != null && IsCustomerVenueType(unit.Type) ? unit : null;
        }

        /// <summary>A visitor who parked walks back to the car; they leave with it when they get there.</summary>
        private static bool DriveOut(StepContext context, int slot, CustomerEntrance entrance)
        {
            var state = context.State;
            var car = Parking.ParkedPlace(state, slot);
            if (car == null) return false;
            SetPhase(state, slot, "leaving", entrance);
            return Trek.StartTrek(context, slot, car.Value);
        }

        private static bool ExitBy(StepContext context, int slot, CustomerEntrance entrance)
        {
            var state = context.State;
            SetPhase(state, slot, "leaving", entrance);
            var door = OutsideEntrances.EntranceDoor(state, entrance);
            return door != null && Trek.StartTrek(context, slot, new TrekPlace(door.Value.Level, door.Value.Column), OutsideEntrances.EntranceStreetColumn(entrance));
        }

        /// <summary>
        /// Walks the customer out by the entrance they came in by. With no route to the subway they switch
        /// to the street at once; with no way out at all they leave at once.
        /// </summary>
        private static void LeaveTower(StepContext context, int slot, CustomerEntrance entrance)
        {
            var state = context.State;
            var personId = state.People.Id[slot];
            state.People.DueStep[slot] = People.NothingDue;
            if (DriveOut(context, slot, entrance)) return;
            if (ExitBy(context, slot, entrance)) return;
            if (entrance.Kind == "subway" && ExitBy(context, slot, OutsideEntrances.StreetEntrance(state))) return;
            People.RemovePerson(state, personId);
        }

        private static Unit? ShowVenueOf(TowerState state, int slot)
        {
            if (!state.Units.TryGetValue("u" + JsNumber.ToJsString(state.People.HomeUnit[slot]), out var unit)) return null;
            return ShowVisitors.IsShowVenue(unit) ? unit : null;
        }

        /// <summary>
        /// A visitor of a show waits inside until it starts and goes in until the entry time is over,
        /// when the show has room. The visit counts from the step they go in and lasts until the show ends.
        /// </summary>
        private static void ArriveAtShow(StepContext context, int slot, Unit unit, CustomerEntrance entrance)
        {
            var state = context.State;
            var stepOfDay = state.Step % Clock.StepsPerDay;
            var dayStart = state.Step - stepOfDay;
            var entry = ShowVisitors.ShowEntryAt(unit.Type, stepOfDay);
            if (entry.Kind == "wait")
            {
                state.People.DueStep[slot] = dayStart + entry.Until;
                return;
            }
            var venue = Units.UnitNumber(unit.Id);
            var full = VenueVisitors.CustomersInsideVenue(state, venue) >= ShowVisitors.ShowCapacity(state, unit);
            if (entry.Kind == "turnAway" || full || !VenueStaff.IsVenueStaffed(state, unit))
            {
                LeaveTower(context, slot, entrance);
                return;
            }
            Venues.CountVenueVisit(state, unit, TripLedger.StressOfLastTrip(state, slot));
            VenueVisitors.ChangeCustomersInside(state, venue, 1);
            SetPhase(state, slot, "atVenue", entrance);
            state.People.DueStep[slot] = dayStart + entry.EndsAt;
        }

        /// <summary>In if the venue is open and not full; the visit counts and lasts until its time or closing.</summary>
        private static void ArriveAtVenue(StepContext context, int slot, CustomerEntrance entrance)
        {
            var state = context.State;
            var show = ShowVenueOf(state, slot);
            if (show != null)
            {
                ArriveAtShow(context, slot, show, entrance);
                return;
            }
            var unit = CustomerVenueOf(state, slot);
            if (unit != null) UnitEvaluation.FileShopVisit(state, unit, state.People.Id[slot]);
            var canEnter =
                unit != null &&
                IsOpen(state, unit, MinuteOfDay(state)) &&
                ResidentRoutine.VisitorsAt(state, unit.Type, Units.UnitNumber(unit.Id)) < PeopleSchedules.VenueCapacity[unit.Type];
            if (unit == null || !canEnter)
            {
                LeaveTower(context, slot, entrance);
                return;
            }
            Venues.CountVenueVisit(state, unit, TripLedger.StressOfTripEndedNow(state, slot));
            VenueVisitors.ChangeCustomersInside(state, Units.UnitNumber(unit.Id), 1);
            SetPhase(state, slot, "atVenue", entrance);
            var stayEnds = state.Step + PeopleSchedules.CustomerStayMinutes[unit.Type] * Calendar.StepsPerMinute;
            state.People.DueStep[slot] = stayEnds;
        }

        private static void AdvanceCustomer(StepContext context, int slot)
        {
            var state = context.State;
            var trip = VenueVisitors.CustomerTripAt(state.People, slot);
            if (trip == null) return;
            switch (trip.Phase)
            {
                case "toVenue":
                    ArriveAtVenue(context, slot, trip.Entrance);
                    break;
                case "atVenue":
                    VenueVisitors.ChangeCustomersInside(state, state.People.HomeUnit[slot], -1);
                    LeaveTower(context, slot, trip.Entrance);
                    break;
                case "leaving":
                    People.RemovePerson(state, state.People.Id[slot]);
                    break;
            }
        }

        /// <summary>People spec 4.1: at 03:00 every customer, audience member and party guest still in the tower leaves the simulation.</summary>
        private static void SendCustomersHome(StepContext context, HookOccurrence occurrence)
        {
            var state = context.State;
            var pool = state.People;
            var leaving = new List<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (VenueVisitors.IsOutsideVisitor(pool, slot)) leaving.Add(pool.Id[slot]);
            }
            foreach (var personId in leaving) People.RemovePerson(state, personId);
            VenueVisitors.ForgetCustomersInside(state);
        }

        /// <summary>Outside customers of fast food, restaurants and retail shops (people spec 11), and the audience and guests of cinemas and party halls (12, 13).</summary>
        public static CustomerSystems CreateCustomers()
        {
            var walk = People.CreatePeopleSystem(AdvanceCustomer);
            return new CustomerSystems(
                new ScheduledHook("venue-customers", HookSchedule.EveryDay(0, 0), PlanCustomers),
                new ScheduledHook("customer-night-leave", HookSchedule.EveryDay(3, 0), SendCustomersHome),
                context =>
                {
                    SendDueCustomers(context);
                    walk(context);
                });
        }
    }
}
