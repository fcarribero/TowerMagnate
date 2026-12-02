using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>What one resident is doing today, kept in the person's `trip` number (TS `ResidentRoutine`, people spec 7).</summary>
    public sealed class ResidentRoutineData
    {
        /// <summary>"works", "staysHome" or "weekend".</summary>
        public string Plan { get; set; } = "";
        /// <summary>One of `ResidentRoutine.ResidentPhases`, or "sleeping".</summary>
        public string Phase { get; set; } = "";
        /// <summary>Unit number of the venue being visited, or 0.</summary>
        public double Venue { get; set; }
        /// <summary>
        /// Weekdays out: leave, return, dinner. Weekdays at home: shopping, unused, dinner.
        /// Weekends: morning trip, afternoon trip, dinner. A value is a minute of the day plus one; 0 means none left.
        /// </summary>
        public double[] Slots { get; set; } = new double[3];
    }

    /// <summary>A venue chosen for a visit and the planned steps of the trip there.</summary>
    public sealed class VenueChoice
    {
        public VenueChoice(Unit unit, double steps)
        {
            Unit = unit;
            Steps = steps;
        }

        public Unit Unit { get; }
        public double Steps { get; }
    }

    /// <summary>Port of resident-routine.ts: the day of the people who live in condos (people spec 7).</summary>
    public static class ResidentRoutine
    {
        private static readonly string[] PlanKinds = { "works", "staysHome", "weekend" };

        /// <summary>
        /// Phases stored as their index plus one. `sleeping` is stored as 0, the one code the packing
        /// leaves free, so saves made before sleep existed still read the same.
        /// </summary>
        public static readonly string[] ResidentPhases =
        {
            "home",
            "toExit",
            "outside",
            "toHome",
            "toVenue",
            "atVenue",
            "fromVenue",
        };

        private const double SlotRange = 1441;
        private const double VenueRange = 100_000;
        private const double PhaseRange = 8;
        private const double SleepingCode = 0;
        /// <summary>A sleeping routine keeps this venue so that its packed number is never 0, which means no trip.</summary>
        private const double SleepingMark = 1;

        private static readonly SleepWindows BedWindows = new SleepWindows(PeopleSchedules.ResidentBed, PeopleSchedules.ResidentWeekendBed);
        private static readonly SleepWindows WakeWindows = new SleepWindows(PeopleSchedules.ResidentWake, PeopleSchedules.ResidentWeekendWake);
        private const double NoSlot = 0;
        private static readonly double ResidentKind = Array.IndexOf(Shared.People.PersonKinds, "resident");
        private const int ReturnSlot = 1;

        /// <summary>What each of the three slots of a plan stands for: "leave", "return", "outing" or "dinner".</summary>
        private static string[] IntentionsOf(string plan) =>
            plan == "works" ? new[] { "leave", "return", "dinner" } : new[] { "outing", "outing", "dinner" };

        /// <summary>Packs the routine into a positive integer; a routine always has a phase, so it is never 0.</summary>
        public static double EncodeResidentRoutine(ResidentRoutineData routine)
        {
            double packed = Array.IndexOf(PlanKinds, routine.Plan);
            packed = ((packed * SlotRange + routine.Slots[0]) * SlotRange + routine.Slots[1]) * SlotRange + routine.Slots[2];
            var sleeping = routine.Phase == "sleeping";
            packed = packed * VenueRange + (sleeping ? SleepingMark : routine.Venue);
            return packed * PhaseRange + (sleeping ? SleepingCode : Array.IndexOf(ResidentPhases, routine.Phase) + 1);
        }

        /// <summary>The phase of a packed routine, or null (the `phase` of `DecodeResidentRoutine`, without the object).</summary>
        public static string? ResidentPhaseOf(double trip)
        {
            if (trip == People.NoTrip) return null;
            var code = trip % PhaseRange;
            string? phase;
            if (code == SleepingCode)
            {
                phase = "sleeping";
            }
            else
            {
                var index = code - 1;
                phase = index >= 0 && index < ResidentPhases.Length && JsMath.IsInteger(index) ? ResidentPhases[(int)index] : null;
            }
            if (phase == null) return null;
            // The plan sits on top of the slots; a number past the plan kinds decodes to nothing.
            var rest = Math.Floor(trip / PhaseRange);
            rest = Math.Floor(rest / VenueRange);
            rest = Math.Floor(rest / SlotRange);
            rest = Math.Floor(rest / SlotRange);
            var plan = Math.Floor(rest / SlotRange);
            if (plan < 0 || plan >= PlanKinds.Length) return null;
            return phase;
        }

        public static ResidentRoutineData? DecodeResidentRoutine(double trip)
        {
            var phase = ResidentPhaseOf(trip);
            if (phase == null) return null;
            var rest = Math.Floor(trip / PhaseRange);
            var venue = phase == "sleeping" ? 0 : rest % VenueRange;
            rest = Math.Floor(rest / VenueRange);
            var third = rest % SlotRange;
            rest = Math.Floor(rest / SlotRange);
            var second = rest % SlotRange;
            rest = Math.Floor(rest / SlotRange);
            var first = rest % SlotRange;
            var plan = PlanKinds[(int)Math.Floor(rest / SlotRange)];
            return new ResidentRoutineData { Plan = plan, Phase = phase, Venue = venue, Slots = new[] { first, second, third } };
        }

        private static double TripAt(PersonPool pool, int slot) => slot < pool.Trip.Count ? pool.Trip[slot] : People.NoTrip;

        private static bool IsResident(PersonPool pool, int slot) => pool.Kind[slot] == ResidentKind;

        private static double StepOfSlot(double dayStart, double slotValue) => dayStart + (slotValue - 1) * Calendar.StepsPerMinute;

        private static double WindowSlot(TowerState state, IReadOnlyList<WindowPart> parts) => TimeWindows.DrawMinuteFromWindow(state.Rng, parts) + 1;

        private static double[] WithSlot(double[] slots, int index, double value)
        {
            var next = new[] { slots[0], slots[1], slots[2] };
            next[index] = value;
            return next;
        }

        private static (string Plan, double[] Slots) DrawWorksPlan(TowerState state)
        {
            var first = WindowSlot(state, PeopleSchedules.ResidentLeave);
            var second = WindowSlot(state, PeopleSchedules.ResidentReturn);
            var dinner = Rng.Chance(state.Rng, PeopleSchedules.ResidentWeekdayDinnerChance) ? WindowSlot(state, PeopleSchedules.ResidentWeekdayDinner) : NoSlot;
            return ("works", new[] { first, second, dinner });
        }

        private static (string Plan, double[] Slots) DrawWeekdayPlan(TowerState state)
        {
            if (Rng.Chance(state.Rng, PeopleSchedules.ResidentWorkdayChance)) return DrawWorksPlan(state);
            var first = Rng.Chance(state.Rng, PeopleSchedules.ResidentWeekdayShoppingChance) ? WindowSlot(state, PeopleSchedules.ResidentWeekdayShopping) : NoSlot;
            var dinner = Rng.Chance(state.Rng, PeopleSchedules.ResidentWeekdayDinnerChance) ? WindowSlot(state, PeopleSchedules.ResidentWeekdayDinner) : NoSlot;
            return ("staysHome", new[] { first, NoSlot, dinner });
        }

        /// <summary>Saturday: some residents work with the weekday windows, the rest follow the weekend plan.</summary>
        private static (string Plan, double[] Slots) DrawSaturdayPlan(TowerState state) =>
            Rng.Chance(state.Rng, PeopleSchedules.ResidentSaturdayWorkdayChance) ? DrawWorksPlan(state) : DrawWeekendPlan(state);

        private static (string Plan, double[] Slots) DrawWeekendPlan(TowerState state)
        {
            var morning = Rng.Chance(state.Rng, PeopleSchedules.ResidentWeekendMorningChance) ? WindowSlot(state, PeopleSchedules.ResidentWeekendMorning) : NoSlot;
            var afternoon = Rng.Chance(state.Rng, PeopleSchedules.ResidentWeekendAfternoonChance) ? WindowSlot(state, PeopleSchedules.ResidentWeekendAfternoon) : NoSlot;
            var dinner = Rng.Chance(state.Rng, PeopleSchedules.ResidentWeekendDinnerChance) ? WindowSlot(state, PeopleSchedules.ResidentWeekendDinner) : NoSlot;
            return ("weekend", new[] { morning, afternoon, dinner });
        }

        private static Unit? HomeUnitOf(TowerState state, int slot) =>
            state.Units.TryGetValue("u" + JsNumber.ToJsString(state.People.HomeUnit[slot]), out var unit) ? unit : null;

        private sealed class PendingIntention
        {
            public PendingIntention(int index, double slotValue, string kind)
            {
                Index = index;
                SlotValue = slotValue;
                Kind = kind;
            }

            public int Index { get; }
            public double SlotValue { get; }
            public string Kind { get; }
        }

        /// <summary>The pending intention with the earliest time, or null when the day's plan is used up.</summary>
        private static PendingIntention? NextIntention(ResidentRoutineData routine)
        {
            PendingIntention? best = null;
            for (var index = 0; index < routine.Slots.Length; index++)
            {
                var slotValue = routine.Slots[index];
                if (slotValue == NoSlot) continue;
                if (best == null || slotValue < best.SlotValue) best = new PendingIntention(index, slotValue, IntentionsOf(routine.Plan)[index]);
            }
            return best;
        }

        /// <summary>
        /// The resident is home with nothing running. Intentions whose time passed while they were away
        /// are skipped (people spec 7.2); then they wait for the next one. With none left they wait for
        /// a bed time drawn now.
        /// </summary>
        private static void SettleHome(TowerState state, int slot, ResidentRoutineData routine, double dayStart, double now)
        {
            var pool = state.People;
            routine.Phase = "home";
            routine.Venue = 0;
            var next = NextIntention(routine);
            while (next != null && StepOfSlot(dayStart, next.SlotValue) < now)
            {
                routine.Slots = WithSlot(routine.Slots, next.Index, NoSlot);
                next = NextIntention(routine);
            }
            pool.Trip[slot] = EncodeResidentRoutine(routine);
            pool.DueStep[slot] = next != null ? StepOfSlot(dayStart, next.SlotValue) : Sleep.DrawBedStep(state, now, BedWindows);
        }

        /// <summary>
        /// A resident at home who is awake and waiting for bed time rather than for an intention: the due
        /// step is not the time of their next intention.
        /// </summary>
        private static double? BedTimeOf(PersonPool pool, int slot, double dayStart)
        {
            var routine = DecodeResidentRoutine(TripAt(pool, slot));
            var due = pool.DueStep[slot];
            if (routine?.Phase != "home" || due == People.NothingDue) return null;
            var next = NextIntention(routine);
            return next != null && StepOfSlot(dayStart, next.SlotValue) == due ? (double?)null : due;
        }

        private static (string Plan, double[] Slots) DrawDayPlan(TowerState state, double weekday)
        {
            if (weekday == Calendar.Weekdays.Saturday) return DrawSaturdayPlan(state);
            return Calendar.IsWeekendDay(weekday) ? DrawWeekendPlan(state) : DrawWeekdayPlan(state);
        }

        /// <summary>
        /// Draws today's plan for every resident (people spec 7), in increasing person id. Anyone still
        /// out from yesterday is put back in the condo first, awake. A sleeper keeps sleeping and a
        /// resident waiting for bed time keeps that time; their plan starts after they wake.
        /// </summary>
        private static void DrawPlans(StepContext context, HookOccurrence occurrence)
        {
            var state = context.State;
            var pool = state.People;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!IsResident(pool, slot)) continue;
                var before = DecodeResidentRoutine(TripAt(pool, slot));
                var sleeping = before?.Phase == "sleeping";
                var keptBed = sleeping ? null : BedTimeOf(pool, slot, occurrence.Step - Clock.StepsPerDay);
                double? keptWake = sleeping ? pool.DueStep[slot] : (double?)null;
                if (!sleeping && keptBed == null && Trek.IsOnTrek(pool, slot)) Trek.CancelTrek(context, slot);
                var home = HomeUnitOf(state, slot);
                if (home == null)
                {
                    pool.Trip[slot] = People.NoTrip;
                    pool.DueStep[slot] = People.NothingDue;
                    continue;
                }
                if (!sleeping)
                {
                    var place = OfficeRoutine.UnitPlace(home);
                    pool.Level[slot] = place.Level;
                    pool.Column[slot] = place.Column;
                }
                var drawn = DrawDayPlan(state, occurrence.Weekday);
                var routine = new ResidentRoutineData { Plan = drawn.Plan, Slots = drawn.Slots, Phase = "home", Venue = 0 };
                if (keptWake != null)
                {
                    routine.Phase = "sleeping";
                    pool.Trip[slot] = EncodeResidentRoutine(routine);
                    pool.DueStep[slot] = keptWake.Value;
                    continue;
                }
                SettleHome(state, slot, routine, occurrence.Step, occurrence.Step);
                if (keptBed != null) pool.DueStep[slot] = keptBed.Value;
                else if (NextIntention(routine) != null) pool.DueStep[slot] = Sleep.DrawBedStep(state, occurrence.Step, BedWindows);
            }
        }

        private sealed class Resident
        {
            public Resident(StepContext context, bool treks, int slot, ResidentRoutineData routine, TrekPlace home, double dayStart, RoutineRoutes routes)
            {
                Context = context;
                State = context.State;
                Treks = treks;
                Slot = slot;
                Routine = routine;
                Home = home;
                DayStart = dayStart;
                Routes = routes;
            }

            public StepContext Context { get; }
            public TowerState State { get; }
            /// <summary>Whether trips are walked by the trek system or only timed by the route planner.</summary>
            public bool Treks { get; }
            public int Slot { get; }
            public ResidentRoutineData Routine { get; }
            public TrekPlace Home { get; }
            public double DayStart { get; }
            public RoutineRoutes Routes { get; }
        }

        private static void Save(Resident resident, double dueStep)
        {
            var pool = resident.State.People;
            pool.Trip[resident.Slot] = EncodeResidentRoutine(resident.Routine);
            pool.DueStep[resident.Slot] = dueStep;
        }

        private static void Settle(Resident resident) =>
            SettleHome(resident.State, resident.Slot, resident.Routine, resident.DayStart, resident.State.Step);

        private static void ArriveAt(Resident resident, TrekPlace place)
        {
            var pool = resident.State.People;
            pool.Level[resident.Slot] = place.Level;
            pool.Column[resident.Slot] = place.Column;
        }

        /// <summary>
        /// Starts a trip that ends in `phase`. With treks the person walks it and is due on arrival;
        /// without, the planner's step count is the whole trip. With no route the phase is put back and
        /// false is returned. `streetOnRight` is set for a trip out of the tower: the side of the street
        /// the person walks out to after the door.
        /// </summary>
        private static bool BeginTravel(Resident resident, string phase, TrekPlace from, TrekPlace to, double estimatedSteps, bool? streetOnRight = null)
        {
            var state = resident.State;
            var slot = resident.Slot;
            var routine = resident.Routine;
            var previous = routine.Phase;
            routine.Phase = phase;
            ArriveAt(resident, from);
            if (!resident.Treks)
            {
                Save(resident, state.Step + estimatedSteps);
                return true;
            }
            Save(resident, People.NothingDue);
            var street = streetOnRight == null ? (double?)null : Street.StreetColumn(streetOnRight.Value);
            if (Trek.StartTrek(resident.Context, slot, to, street)) return true;
            routine.Phase = previous;
            state.People.Trip[slot] = EncodeResidentRoutine(routine);
            return false;
        }

        private static double MinuteOfDay(Resident resident) => Math.Floor((resident.State.Step - resident.DayStart) / Calendar.StepsPerMinute);

        private static double MinuteOfStep(double step) => Math.Floor((step % Clock.StepsPerDay) / Calendar.StepsPerMinute);

        /// <summary>
        /// Whether a venue of the type is open at this minute: by the unit's own hours when a unit is
        /// given, by the listed hours of the type otherwise. A unit switched off for the day is closed.
        /// </summary>
        public static bool IsVenueOpen(string type, double minute, Unit? unit = null)
        {
            if (unit != null && !unit.ActiveToday) return false;
            var hours = unit != null ? PeopleSchedules.VenueHoursOf(unit.Type, unit.Hours) : PeopleSchedules.VenueHours[type];
            return minute >= hours.Open && minute < hours.Close;
        }

        /// <summary>Everyone inside the venue right now: office diners, residents, hotel guests and outside customers.</summary>
        public static double VisitorsAt(TowerState state, string type, double venue)
        {
            var pool = state.People;
            var count = type == "fast-food" ? OfficeRoutine.OfficeDinersAt(state, venue) : 0;
            count += VenueVisitors.CustomersInsideVenue(state, venue);
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (HotelGuestTrip.IsGuestAtVenue(pool, slot, venue)) count += 1;
                if (!IsResident(pool, slot)) continue;
                var routine = DecodeResidentRoutine(TripAt(pool, slot));
                if (routine?.Phase == "atVenue" && routine.Venue == venue) count += 1;
            }
            return count;
        }

        /// <summary>A venue takes visitors only while its whole crew is inside and it has room.</summary>
        public static bool VenueHasRoom(TowerState state, Unit unit, string type)
        {
            if (!VenueStaff.IsVenueStaffed(state, unit)) return false;
            return VisitorsAt(state, type, Units.UnitNumber(unit.Id)) < PeopleSchedules.VenueCapacity[type];
        }

        private static List<Unit> OpenVenues(TowerState state, string type, double minute)
        {
            var open = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type == type) open.Add(unit);
            }
            open = open.FindAll(unit => IsVenueOpen(type, minute, unit));
            open = open.FindAll(unit => type != "retail-shop" || unit.Lease != null);
            open = open.FindAll(unit => VenueHasRoom(state, unit, type));
            JsArray.StableSort(open, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            return open;
        }

        private static readonly PriceTable RetailPriceAttraction = new PriceTable
        {
            High = PeopleSchedules.RetailPriceAttraction["high"],
            Normal = PeopleSchedules.RetailPriceAttraction["normal"],
            Low = PeopleSchedules.RetailPriceAttraction["low"],
            Minimum = PeopleSchedules.RetailPriceAttraction["minimum"],
        };

        private static double Attraction(Unit unit) =>
            unit.Type == "retail-shop" ? Pricing.ByPriceRatio("retail-shop", RetailPriceAttraction, Pricing.PriceRatio(unit)) : 1;

        private static Unit DrawByAttraction(TowerState state, List<Unit> units)
        {
            double total = 0;
            foreach (var unit in units) total += Attraction(unit);
            var target = (Rng.NextInt(state.Rng, 1, 1000) / 1000) * total;
            foreach (var unit in units)
            {
                target -= Attraction(unit);
                if (target <= 0) return unit;
            }
            return units[units.Count - 1];
        }

        /// <summary>True when at least one venue of the type is open and not full right now (people spec 5).</summary>
        public static bool HasVenueCandidate(TowerState state, string type) =>
            OpenVenues(state, type, MinuteOfStep(state.Step)).Count > 0;

        /// <summary>
        /// Draws up to three distinct open venues by attraction; the cheapest reachable one from `from`
        /// wins, ties go to the lower id (people spec 5).
        /// </summary>
        public static VenueChoice? ChooseVenue(StepContext context, RoutineRoutes routes, TrekPlace from, string type)
        {
            var state = context.State;
            var remaining = OpenVenues(state, type, MinuteOfStep(state.Step));
            var drawn = new List<Unit>();
            while (drawn.Count < PeopleSchedules.VenueCandidatesDrawn && remaining.Count > 0)
            {
                var picked = DrawByAttraction(state, remaining);
                remaining.RemoveAt(remaining.IndexOf(picked));
                drawn.Add(picked);
            }
            JsArray.StableSort(drawn, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            VenueChoice? best = null;
            foreach (var unit in drawn)
            {
                var steps = routes(state, from, OfficeRoutine.UnitTrekPlace(unit), context);
                if (steps != null && (best == null || steps.Value < best.Steps)) best = new VenueChoice(unit, steps.Value);
            }
            return best;
        }

        private static Unit? VenueUnit(TowerState state, double venue) =>
            state.Units.TryGetValue("u" + JsNumber.ToJsString(venue), out var unit) ? unit : null;

        private static string DrawVenueType(Resident resident, string kind)
        {
            if (kind == "dinner") return "restaurant";
            return Rng.Chance(resident.State.Rng, PeopleSchedules.ResidentRetailTripChance) ? "retail-shop" : "fast-food";
        }

        private static void StartVisit(Resident resident, string kind)
        {
            var type = DrawVenueType(resident, kind);
            var choice = ChooseVenue(resident.Context, resident.Routes, resident.Home, type);
            if (choice == null)
            {
                Settle(resident);
                return;
            }
            resident.Routine.Venue = Units.UnitNumber(choice.Unit.Id);
            if (!BeginTravel(resident, "toVenue", resident.Home, OfficeRoutine.UnitTrekPlace(choice.Unit), choice.Steps)) Settle(resident);
        }

        private static TrekPlace? EntranceTrekPlace(TowerState state, bool onRight)
        {
            var place = OfficeRoutine.EntrancePlace(state, onRight);
            return place == null ? (TrekPlace?)null : new TrekPlace(place.Value.Level, place.Value.Column);
        }

        /// <summary>A resident who cannot get out stays home and skips the evening return as well.</summary>
        private static void StartLeaving(Resident resident)
        {
            var state = resident.State;
            var routine = resident.Routine;
            var onRight = Rng.Chance(state.Rng, 0.5);
            var exit = EntranceTrekPlace(state, onRight);
            var steps = exit != null ? resident.Routes(state, resident.Home, exit.Value, resident.Context) : null;
            if (exit != null && steps != null)
            {
                if (BeginTravel(resident, "toExit", resident.Home, exit.Value, steps.Value, onRight)) return;
            }
            routine.Slots = WithSlot(routine.Slots, ReturnSlot, NoSlot);
            Settle(resident);
        }

        /// <summary>The way home is required, so with no route it is tried again later.</summary>
        private static void StartReturnHome(Resident resident)
        {
            var state = resident.State;
            var routine = resident.Routine;
            var onRight = Rng.Chance(state.Rng, 0.5);
            var entrance = EntranceTrekPlace(state, onRight);
            var steps = entrance != null ? resident.Routes(state, entrance.Value, resident.Home, resident.Context) : null;
            routine.Slots = WithSlot(routine.Slots, ReturnSlot, NoSlot);
            var street = Street.StreetPlace(onRight);
            var walking = entrance != null && steps != null &&
                BeginTravel(resident, "toHome", new TrekPlace(street.Level, street.Column), resident.Home, steps.Value);
            if (walking) return;
            routine.Phase = "outside";
            Save(resident, state.Step + PeopleSchedules.RouteRetrySteps);
        }

        private static void StartWalkHome(Resident resident, TrekPlace from)
        {
            var steps = resident.Routes(resident.State, from, resident.Home, resident.Context);
            if (steps == null || !BeginTravel(resident, "fromVenue", from, resident.Home, steps.Value))
            {
                Save(resident, resident.State.Step + PeopleSchedules.RouteRetrySteps);
            }
        }

        /// <summary>The resident reached the venue: go in if it is still open and has room, otherwise walk home.</summary>
        private static void ArriveAtVenue(Resident resident)
        {
            var state = resident.State;
            var routine = resident.Routine;
            var venue = VenueUnit(state, routine.Venue);
            if (venue != null) UnitEvaluation.FileShopVisit(state, venue, state.People.Id[resident.Slot]);
            var type = venue?.Type;
            if (venue == null || type == null || !IsVenueOpen(type, MinuteOfDay(resident), venue) || !VenueHasRoom(state, venue, type))
            {
                StartWalkHome(resident, venue != null ? OfficeRoutine.UnitTrekPlace(venue) : resident.Home);
                return;
            }
            ArriveAt(resident, OfficeRoutine.UnitTrekPlace(venue));
            Venues.CountVenueVisit(state, venue, TripLedger.StressOfTripEndedNow(state, resident.Slot), "resident");
            routine.Phase = "atVenue";
            Save(resident, state.Step + PeopleSchedules.VenueVisitMinutes[type] * Calendar.StepsPerMinute);
        }

        /// <summary>A resident at home is due for their next intention, or else for bed.</summary>
        private static bool IntentionIsDue(Resident resident)
        {
            var next = NextIntention(resident.Routine);
            return next != null && StepOfSlot(resident.DayStart, next.SlotValue) == resident.State.Step;
        }

        private static void GoToSleep(Resident resident)
        {
            var state = resident.State;
            resident.Routine.Phase = "sleeping";
            resident.Routine.Venue = 0;
            Save(resident, Sleep.DrawWakeStep(state, state.Step, WakeWindows));
        }

        /// <summary>Nothing of the day's plan starts before the resident has been up for a while.</summary>
        private static void WakeUp(Resident resident)
        {
            var state = resident.State;
            var routine = resident.Routine;
            var dayStart = resident.DayStart;
            var ready = state.Step + Sleep.DrawWakeDelay(state);
            var readyMinute = Math.Floor((ready - dayStart) / Calendar.StepsPerMinute) + 1;
            var slots = new double[3];
            for (var index = 0; index < 3; index++)
            {
                var slotValue = routine.Slots[index];
                slots[index] = slotValue != NoSlot && StepOfSlot(dayStart, slotValue) < ready ? readyMinute : slotValue;
            }
            routine.Slots = slots;
            Settle(resident);
        }

        private static void StartIntention(Resident resident)
        {
            var next = NextIntention(resident.Routine);
            if (next == null)
            {
                Settle(resident);
                return;
            }
            resident.Routine.Slots = WithSlot(resident.Routine.Slots, next.Index, NoSlot);
            if (next.Kind == "leave") StartLeaving(resident);
            else if (next.Kind == "return") Settle(resident);
            else StartVisit(resident, next.Kind);
        }

        private static void FinishExit(Resident resident)
        {
            var routine = resident.Routine;
            var state = resident.State;
            routine.Phase = "outside";
            var returnStep = StepOfSlot(resident.DayStart, routine.Slots[ReturnSlot]);
            Save(resident, JsMath.Max(returnStep, state.Step));
        }

        private static void Advance(Resident resident)
        {
            var routine = resident.Routine;
            switch (routine.Phase)
            {
                case "home":
                    if (IntentionIsDue(resident)) StartIntention(resident);
                    else GoToSleep(resident);
                    break;
                case "sleeping":
                    WakeUp(resident);
                    break;
                case "toExit":
                    FinishExit(resident);
                    break;
                case "outside":
                    StartReturnHome(resident);
                    break;
                case "toHome":
                case "fromVenue":
                    ArriveAt(resident, resident.Home);
                    Settle(resident);
                    break;
                case "toVenue":
                    ArriveAtVenue(resident);
                    break;
                case "atVenue":
                    {
                        var venue = VenueUnit(resident.State, routine.Venue);
                        StartWalkHome(resident, venue != null ? OfficeRoutine.UnitTrekPlace(venue) : resident.Home);
                        break;
                    }
            }
        }

        private static void RunResident(StepContext context, int slot, RoutineRoutes routes, bool treks)
        {
            var state = context.State;
            var pool = state.People;
            if (!IsResident(pool, slot)) return;
            var homeUnit = HomeUnitOf(state, slot);
            var dayStart = Math.Floor(state.Step / Clock.StepsPerDay) * Clock.StepsPerDay;
            while (pool.DueStep[slot] == state.Step)
            {
                var routine = DecodeResidentRoutine(TripAt(pool, slot));
                if (routine == null || homeUnit == null)
                {
                    pool.Trip[slot] = People.NoTrip;
                    pool.DueStep[slot] = People.NothingDue;
                    return;
                }
                var home = OfficeRoutine.UnitTrekPlace(homeUnit);
                Advance(new Resident(context, treks, slot, routine, home, dayStart, routes));
            }
        }

        /// <summary>The daily 00:00 plan and the system that walks residents through it (people spec 7).</summary>
        public static RoutineSystems CreateResidentRoutine(RoutineRoutes routes, bool treks = false) =>
            new RoutineSystems(
                new ScheduledHook("resident-plans", HookSchedule.EveryDay(0, 0), DrawPlans),
                People.CreatePeopleSystem((context, slot) => RunResident(context, slot, routes, treks)));
    }
}
