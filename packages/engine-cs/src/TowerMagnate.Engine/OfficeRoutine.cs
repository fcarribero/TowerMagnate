using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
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
    /// Steps a trip takes between two places, or null when there is no route (TS `RoutePlanner` of
    /// office-routine.ts; the name `RoutePlanner` is the routing planner here).
    /// </summary>
    public delegate double? RoutineRoutes(TowerState state, TrekPlace from, TrekPlace to, StepContext context);

    /// <summary>A daily 00:00 plan hook and the system that walks people through it (TS `OfficeRoutineSystems`, `ResidentRoutineSystems`).</summary>
    public sealed class RoutineSystems
    {
        public RoutineSystems(ScheduledHook planHook, SimulationSystem system)
        {
            PlanHook = planHook;
            System = system;
        }

        public ScheduledHook PlanHook { get; }
        public SimulationSystem System { get; }
    }

    /// <summary>Port of office-routine.ts: the working day of office workers (people spec 6).</summary>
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

        /// <summary>Until the routing system exists: every place is reachable, one step per column and six per level.</summary>
        public static readonly RoutineRoutes StraightLineRoutes = (_, from, to, __) =>
            Math.Abs(from.Column - to.Column) + 6 * Math.Abs(from.Level - to.Level);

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

        private static readonly double OfficeWorkerKind = Array.IndexOf(Shared.People.PersonKinds, "officeWorker");

        private static bool IsOfficeWorker(PersonPool pool, int slot) => pool.Kind[slot] == OfficeWorkerKind;

        private static double MinuteStep(double dayStart, double minute) => dayStart + minute * Calendar.StepsPerMinute;

        /// <summary>Marks the worker as having nothing to do until the next daily plan; any vehicle of theirs leaves too.</summary>
        private static void StayOutside(TowerState state, int slot)
        {
            var pool = state.People;
            Parking.Unpark(state, pool.Id[slot]);
            pool.Trip[slot] = People.NoTrip;
            pool.DueStep[slot] = People.NothingDue;
        }

        /// <summary>
        /// Draws today's plan for every office worker (people spec 6.1): arrival, lunch departure and
        /// leave time, in that order, in increasing person id. On weekends the plan is empty.
        /// </summary>
        private static void DrawPlans(StepContext context, HookOccurrence occurrence)
        {
            var state = context.State;
            var pool = state.People;
            var worksToday = !Calendar.IsWeekendDay(occurrence.Weekday);
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!IsOfficeWorker(pool, slot)) continue;
                if (Trek.IsOnTrek(pool, slot)) Trek.CancelTrek(context, slot);
                StayOutside(state, slot);
                if (!worksToday) continue;
                var arrivalMinute = TimeWindows.DrawMinuteFromWindow(state.Rng, PeopleSchedules.OfficeWorkerArrival);
                var lunchMinute = TimeWindows.DrawMinuteFromWindow(state.Rng, PeopleSchedules.OfficeWorkerLunchDeparture);
                var leaveMinute = TimeWindows.DrawMinuteFromWindow(state.Rng, PeopleSchedules.OfficeWorkerLeave);
                var medical = state.Stars >= 3 && Rng.Chance(state.Rng, Balance.MedicalVisitChance);
                pool.Trip[slot] = EncodeRoutine(new OfficeRoutineData
                {
                    Phase = "waitingToArrive",
                    LunchHandled = false,
                    EntranceOnRight = false,
                    Venue = 0,
                    Medical = medical,
                    LunchMinute = lunchMinute,
                    LeaveMinute = leaveMinute,
                });
                pool.DueStep[slot] = MinuteStep(occurrence.Step, arrivalMinute);
            }
        }

        /// <summary>The cell at one end of the main lobby, or null while the tower has no main lobby.</summary>
        public static (double Level, double Column)? EntrancePlace(TowerState state, bool onRight)
        {
            var ends = Street.MainLobbyEnds(state);
            if (ends == null) return null;
            return (1, onRight ? ends.Value.Right : ends.Value.Left);
        }

        private static TrekPlace? EntranceTrekPlace(TowerState state, bool onRight)
        {
            var place = EntrancePlace(state, onRight);
            return place == null ? (TrekPlace?)null : new TrekPlace(place.Value.Level, place.Value.Column);
        }

        private static bool IsFastFoodOpen(Unit unit, double minuteOfDay)
        {
            if (!unit.ActiveToday) return false;
            var hours = PeopleSchedules.VenueHoursOf(unit.Type, unit.Hours);
            return minuteOfDay >= hours.Open && minuteOfDay < hours.Close;
        }

        /// <summary>The door of a unit: its bottom level, at the middle column.</summary>
        public static (double Level, double Column) UnitPlace(double level, double x, string type) =>
            (level, x + Math.Floor(Balance.UnitCatalog[type].Width / 2));

        public static (double Level, double Column) UnitPlace(Unit unit) => UnitPlace(unit.Level, unit.X, unit.Type);

        /// <summary>`UnitPlace` as a trek place.</summary>
        public static TrekPlace UnitTrekPlace(Unit unit)
        {
            var place = UnitPlace(unit);
            return new TrekPlace(place.Level, place.Column);
        }

        private sealed class StepCounts
        {
            public StepCounts(double step, Dictionary<double, double> byVenue)
            {
                Step = step;
                ByVenue = byVenue;
            }

            public double Step { get; }
            /// <summary>Only looked up, never enumerated.</summary>
            public Dictionary<double, double> ByVenue { get; }
        }

        private static readonly ConditionalWeakTable<PersonPool, StepCounts> DinerCounts = new ConditionalWeakTable<PersonPool, StepCounts>();

        private static Dictionary<double, double> CountWorkersIn(PersonPool pool, string phase)
        {
            var byVenue = new Dictionary<double, double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!IsOfficeWorker(pool, slot)) continue;
                // The phase alone first: most workers are in another one, and need no decoded routine.
                if (RoutinePhaseAt(pool, slot) != phase) continue;
                var routine = RoutineAt(pool, slot)!;
                byVenue.TryGetValue(routine.Venue, out var count);
                byVenue[routine.Venue] = count + 1;
            }
            return byVenue;
        }

        private static Dictionary<double, double> CachedCounts(ConditionalWeakTable<PersonPool, StepCounts> table, TowerState state, string phase)
        {
            if (table.TryGetValue(state.People, out var cached) && cached.Step == state.Step) return cached.ByVenue;
            var byVenue = CountWorkersIn(state.People, phase);
            table.Remove(state.People);
            table.Add(state.People, new StepCounts(state.Step, byVenue));
            return byVenue;
        }

        private static double CountAt(Dictionary<double, double> byVenue, double venue) => byVenue.TryGetValue(venue, out var count) ? count : 0;

        private static void ChangeCount(Dictionary<double, double> byVenue, double venue, double change) =>
            byVenue[venue] = JsMath.Max(0, CountAt(byVenue, venue) + change);

        /// <summary>
        /// People eating at each fast food right now, by unit number. People still walking there do not
        /// count. The count is built once per step and kept up to date as workers sit down and leave.
        /// </summary>
        private static Dictionary<double, double> Diners(TowerState state) => CachedCounts(DinerCounts, state, "atLunch");

        /// <summary>Office workers eating at this fast food right now.</summary>
        public static double OfficeDinersAt(TowerState state, double venue) => CountAt(Diners(state), venue);

        private static void ChangeDiners(TowerState state, double venue, double change) => ChangeCount(Diners(state), venue, change);

        private sealed class UnitsOfTypeEntry
        {
            public UnitsOfTypeEntry(double step, List<Unit> units)
            {
                Step = step;
                Units = units;
            }

            public double Step { get; }
            public List<Unit> Units { get; }
        }

        /// <summary>
        /// Units of each venue type by units record, so a busy minute scans the tower once per step. The
        /// inner map is only looked up, never enumerated.
        /// </summary>
        private static readonly ConditionalWeakTable<JsRecord<Unit>, Dictionary<string, UnitsOfTypeEntry>> VenuesByRecord =
            new ConditionalWeakTable<JsRecord<Unit>, Dictionary<string, UnitsOfTypeEntry>>();

        private static bool IsCurrentIn(TowerState state, Unit unit) =>
            state.Units.TryGetValue(unit.Id, out var current) && ReferenceEquals(current, unit);

        /// <summary>The units of one type in increasing id.</summary>
        private static List<Unit> UnitsOfType(TowerState state, string type)
        {
            var byType = VenuesByRecord.GetValue(state.Units, _ => new Dictionary<string, UnitsOfTypeEntry>(StringComparer.Ordinal));
            if (byType.TryGetValue(type, out var known) && known.Step == state.Step && known.Units.TrueForAll(unit => IsCurrentIn(state, unit)))
            {
                return known.Units;
            }
            var units = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type == type) units.Add(unit);
            }
            JsArray.StableSort(units, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            byType[type] = new UnitsOfTypeEntry(state.Step, units);
            return units;
        }

        private static List<Unit> OpenFastFoods(TowerState state, double minuteOfDay)
        {
            var eating = Diners(state);
            return UnitsOfType(state, "fast-food").FindAll(unit =>
                IsFastFoodOpen(unit, minuteOfDay) &&
                CountAt(eating, Units.UnitNumber(unit.Id)) < PeopleSchedules.FastFoodCapacity &&
                VenueStaff.IsVenueStaffed(state, unit));
        }

        private sealed class VenueChoice
        {
            public VenueChoice(Unit unit, double steps)
            {
                Unit = unit;
                Steps = steps;
            }

            public Unit Unit { get; }
            public double Steps { get; }
        }

        /// <summary>Draws up to three distinct venues; the cheapest reachable one wins, ties go to the lower id.</summary>
        private static VenueChoice? ChooseVenue(StepContext context, TowerState state, RoutineRoutes routes, TrekPlace from, List<Unit> candidates)
        {
            var remaining = new List<Unit>(candidates);
            var drawn = new List<Unit>();
            while (drawn.Count < PeopleSchedules.VenueCandidatesDrawn && remaining.Count > 0)
            {
                var index = (int)Rng.NextInt(state.Rng, 0, remaining.Count - 1);
                drawn.Add(remaining[index]);
                remaining.RemoveAt(index);
            }
            JsArray.StableSort(drawn, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            VenueChoice? best = null;
            foreach (var unit in drawn)
            {
                var steps = routes(state, from, UnitTrekPlace(unit), context);
                if (steps != null && (best == null || steps.Value < best.Steps)) best = new VenueChoice(unit, steps.Value);
            }
            return best;
        }

        private static Unit? VenueUnit(TowerState state, double venue) =>
            state.Units.TryGetValue("u" + JsNumber.ToJsString(venue), out var unit) ? unit : null;

        private sealed class Worker
        {
            public Worker(StepContext context, bool treks, int slot, OfficeRoutineData routine, TrekPlace desk, double dayStart)
            {
                Context = context;
                State = context.State;
                Treks = treks;
                Slot = slot;
                Routine = routine;
                Desk = desk;
                DayStart = dayStart;
            }

            public StepContext Context { get; }
            public TowerState State { get; }
            /// <summary>Whether trips are walked by the trek system or only timed by the route planner.</summary>
            public bool Treks { get; }
            public int Slot { get; }
            public OfficeRoutineData Routine { get; }
            public TrekPlace Desk { get; }
            public double DayStart { get; }
        }

        /// <summary>
        /// Starts a trip that ends in `phase`. With treks the person walks it step by step and is due
        /// when they arrive; without, the planner's step count is the whole trip. When there is no
        /// route the phase is put back and false is returned. `streetOnRight` is set for a trip out of
        /// the tower: the side of the street the person walks out to after the door.
        /// </summary>
        private static bool BeginTravel(Worker worker, string phase, TrekPlace from, TrekPlace to, double estimatedSteps, bool? streetOnRight = null)
        {
            var state = worker.State;
            var slot = worker.Slot;
            var routine = worker.Routine;
            if (!worker.Treks)
            {
                routine.Phase = phase;
                Save(worker, state.Step + estimatedSteps);
                return true;
            }
            var pool = state.People;
            var previous = routine.Phase;
            routine.Phase = phase;
            pool.Level[slot] = from.Level;
            pool.Column[slot] = from.Column;
            Save(worker, People.NothingDue);
            var street = streetOnRight == null ? (double?)null : Street.StreetColumn(streetOnRight.Value);
            if (Trek.StartTrek(worker.Context, slot, to, street)) return true;
            routine.Phase = previous;
            pool.Trip[slot] = EncodeRoutine(routine);
            return false;
        }

        private static void Save(Worker worker, double dueStep)
        {
            var pool = worker.State.People;
            pool.Trip[worker.Slot] = EncodeRoutine(worker.Routine);
            pool.DueStep[worker.Slot] = dueStep;
        }

        private static double LeaveStep(Worker worker) => MinuteStep(worker.DayStart, worker.Routine.LeaveMinute);

        private static double LunchStep(Worker worker) => MinuteStep(worker.DayStart, worker.Routine.LunchMinute);

        /// <summary>A failed search of a required trip counts toward its stress, and the trip ends when it is given up.</summary>
        private static void CountFailedSearch(Worker worker)
        {
            if (worker.Treks) TripLedger.AddFailedSearch(worker.State.People, worker.Slot);
        }

        private static void GiveUpArrival(Worker worker)
        {
            var state = worker.State;
            var slot = worker.Slot;
            if (worker.Treks && TripLedger.HasPendingTrip(state.People, slot)) TripLedger.RecordTrip(state, slot);
            Parking.Unpark(state, state.People.Id[slot]);
            worker.Routine.Phase = "givingUpArrival";
            Save(worker, LeaveStep(worker));
        }

        /// <summary>A required trip with no route is tried again later; if leave time comes first, the worker stays outside.</summary>
        private static void RetryArrival(Worker worker)
        {
            var retryStep = worker.State.Step + PeopleSchedules.RouteRetrySteps;
            if (retryStep > LeaveStep(worker)) GiveUpArrival(worker);
            else Save(worker, retryStep);
        }

        /// <summary>
        /// A worker with a vehicle and a free space gets out of the car and walks to the desk from there
        /// (people spec 17.2). False when they did not come by car: no vehicle, no free space or no route.
        /// </summary>
        private static bool ArriveByCar(Worker worker, RoutineRoutes routes)
        {
            var state = worker.State;
            var slot = worker.Slot;
            var car = Parking.ParkOnArrival(worker.Context, slot);
            if (car == null) return false;
            var steps = routes(state, car.Value, worker.Desk, worker.Context);
            if (steps != null && state.Step + steps.Value > LeaveStep(worker))
            {
                GiveUpArrival(worker);
                return true;
            }
            if (steps != null && BeginTravel(worker, "walkingIn", car.Value, worker.Desk, steps.Value)) return true;
            Parking.Unpark(state, state.People.Id[slot]);
            return false;
        }

        private static void StartArrival(Worker worker, RoutineRoutes routes)
        {
            var state = worker.State;
            var routine = worker.Routine;
            if (ArriveByCar(worker, routes)) return;
            routine.EntranceOnRight = Rng.Chance(state.Rng, 0.5);
            var entrance = EntranceTrekPlace(state, routine.EntranceOnRight);
            var steps = entrance != null ? routes(state, entrance.Value, worker.Desk, worker.Context) : null;
            if (entrance == null || steps == null)
            {
                CountFailedSearch(worker);
                RetryArrival(worker);
                return;
            }
            if (state.Step + steps.Value > LeaveStep(worker))
            {
                GiveUpArrival(worker);
            }
            else
            {
                var street = Street.StreetPlace(routine.EntranceOnRight);
                if (!BeginTravel(worker, "walkingIn", new TrekPlace(street.Level, street.Column), worker.Desk, steps.Value))
                {
                    CountFailedSearch(worker);
                    RetryArrival(worker);
                }
            }
        }

        /// <summary>The worker is at the desk: wait for the lunch departure or the leave time, whichever is next.</summary>
        private static void SettleAtOffice(Worker worker)
        {
            var routine = worker.Routine;
            var state = worker.State;
            routine.Phase = "atOffice";
            routine.Venue = 0;
            if (!routine.LunchHandled && LunchStep(worker) < state.Step) routine.LunchHandled = true;
            var next = routine.LunchHandled ? LeaveStep(worker) : JsMath.Min(LunchStep(worker), LeaveStep(worker));
            Save(worker, JsMath.Max(next, state.Step));
        }

        private static double MinuteOfDay(Worker worker) => Math.Floor((worker.State.Step - worker.DayStart) / Calendar.StepsPerMinute);

        private static void StartLunch(Worker worker, RoutineRoutes routes)
        {
            var routine = worker.Routine;
            var state = worker.State;
            routine.LunchHandled = true;
            var goesOut = Rng.Chance(state.Rng, PeopleSchedules.OfficeWorkerLunchChance);
            var choice = goesOut ? ChooseVenue(worker.Context, state, routes, worker.Desk, OpenFastFoods(state, MinuteOfDay(worker))) : null;
            if (choice == null)
            {
                SettleAtOffice(worker);
                return;
            }
            var previousVenue = routine.Venue;
            routine.Venue = Units.UnitNumber(choice.Unit.Id);
            if (!BeginTravel(worker, "toLunch", worker.Desk, UnitTrekPlace(choice.Unit), choice.Steps))
            {
                routine.Venue = previousVenue;
                SettleAtOffice(worker);
            }
        }

        private static void StartLeaving(Worker worker, RoutineRoutes routes, TrekPlace? fromPlace = null)
        {
            var from = fromPlace ?? worker.Desk;
            var routine = worker.Routine;
            var state = worker.State;
            if (routine.Medical)
            {
                routine.Medical = false;
                if (StartMedicalVisit(worker, routes)) return;
            }
            var car = Parking.ParkedPlace(state, worker.Slot);
            var carSteps = car != null ? routes(state, from, car.Value, worker.Context) : null;
            if (car != null && carSteps != null && BeginTravel(worker, "leaving", from, car.Value, carSteps.Value)) return;
            foreach (var onRight in new[] { routine.EntranceOnRight, !routine.EntranceOnRight })
            {
                var exit = EntranceTrekPlace(state, onRight);
                var steps = exit != null ? routes(state, from, exit.Value, worker.Context) : null;
                if (exit != null && steps != null && BeginTravel(worker, "leaving", from, exit.Value, steps.Value, onRight)) return;
            }
            Save(worker, state.Step + PeopleSchedules.RouteRetrySteps);
        }

        private static List<Unit> MedicalCenters(TowerState state) => UnitsOfType(state, "medical-center");

        /// <summary>Today's visit counts and notices; a new day starts them over.</summary>
        private static MedicalDay MedicalDayOf(TowerState state)
        {
            var day = Math.Floor(state.Step / Clock.StepsPerDay);
            if (state.MedicalDay.Day != day) state.MedicalDay = new MedicalDay { Day = day, Visits = new JsRecord<double>(), Noticed = new List<string>() };
            return state.MedicalDay;
        }

        private static readonly ConditionalWeakTable<PersonPool, StepCounts> MedicalTravellerCounts = new ConditionalWeakTable<PersonPool, StepCounts>();

        /// <summary>
        /// Visits reserved at each medical center: the workers on their way there. Built from the saved
        /// routines once per step and kept up to date as workers choose a center and arrive.
        /// </summary>
        private static Dictionary<double, double> MedicalReservations(TowerState state) => CachedCounts(MedicalTravellerCounts, state, "toMedical");

        private static void ChangeReservations(TowerState state, double center, double change) => ChangeCount(MedicalReservations(state), center, change);

        private static double MedicalReservationsAt(TowerState state, double center) => CountAt(MedicalReservations(state), center);

        private static double VisitsToday(TowerState state, double center) =>
            MedicalDayOf(state).Visits.TryGetValue(JsNumber.ToJsString(center), out var visits) ? visits : 0;

        /// <summary>People spec 16: visits plus reservations below the daily limit.</summary>
        private static bool HasRoomToday(TowerState state, double center)
        {
            var booked = VisitsToday(state, center) + MedicalReservationsAt(state, center);
            return booked < Balance.MedicalCenterDailyVisits;
        }

        private static List<Unit> CentersWithRoom(TowerState state)
        {
            var centers = MedicalCenters(state).FindAll(unit => HasRoomToday(state, Units.UnitNumber(unit.Id)));
            JsArray.StableSort(centers, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            return centers;
        }

        /// <summary>Records the failed visit for the star check and shows the notice once a day.</summary>
        private static void FailMedicalVisit(Worker worker, bool full)
        {
            var state = worker.State;
            state.LastMedicalFailureStep = state.Step;
            var key = full ? "news.medicalFull" : "news.medicalDemanded";
            var today = MedicalDayOf(state);
            if (today.Noticed.Contains(key)) return;
            today.Noticed.Add(key);
            worker.Context.Events.AddRange(News.EmitNews(state, key));
        }

        /// <summary>Sends the worker to a medical center; on failure it is recorded and the worker goes home.</summary>
        private static bool StartMedicalVisit(Worker worker, RoutineRoutes routes)
        {
            var state = worker.State;
            var routine = worker.Routine;
            var open = CentersWithRoom(state);
            var choice = ChooseVenue(worker.Context, state, routes, worker.Desk, open);
            if (choice != null)
            {
                var previousVenue = routine.Venue;
                routine.Venue = Units.UnitNumber(choice.Unit.Id);
                if (BeginTravel(worker, "toMedical", worker.Desk, UnitTrekPlace(choice.Unit), choice.Steps))
                {
                    ChangeReservations(state, routine.Venue, 1);
                    return true;
                }
                routine.Venue = previousVenue;
            }
            FailMedicalVisit(worker, open.Count == 0 && MedicalCenters(state).Count > 0);
            return false;
        }

        /// <summary>The worker reached the center: enter if it still has room, otherwise the visit fails.</summary>
        private static void ArriveAtMedicalCenter(Worker worker, RoutineRoutes routes)
        {
            var routine = worker.Routine;
            var state = worker.State;
            var center = VenueUnit(state, routine.Venue);
            ChangeReservations(state, routine.Venue, -1);
            var full = VisitsToday(state, routine.Venue) >= Balance.MedicalCenterDailyVisits;
            if (center?.Type == "medical-center" && !full)
            {
                routine.Phase = "atMedical";
                var today = MedicalDayOf(state);
                var key = JsNumber.ToJsString(routine.Venue);
                today.Visits.Set(key, (today.Visits.TryGetValue(key, out var visits) ? visits : 0) + 1);
                Save(worker, state.Step + Balance.MedicalVisitMinutes * Calendar.StepsPerMinute);
                return;
            }
            FailMedicalVisit(worker, center?.Type == "medical-center");
            StartLeaving(worker, routes, center != null ? UnitTrekPlace(center) : worker.Desk);
        }

        private static void LeaveMedicalCenter(Worker worker, RoutineRoutes routes)
        {
            var center = VenueUnit(worker.State, worker.Routine.Venue);
            StartLeaving(worker, routes, center != null ? UnitTrekPlace(center) : worker.Desk);
        }

        /// <summary>The worker reached the fast food: enter if it is still open and has room, otherwise walk back.</summary>
        private static void ArriveAtFastFood(Worker worker, RoutineRoutes routes)
        {
            var routine = worker.Routine;
            var state = worker.State;
            var venue = VenueUnit(state, routine.Venue);
            var inside = CountAt(Diners(state), routine.Venue) + VenueVisitors.CustomersInsideVenue(state, routine.Venue);
            var canEnter =
                venue?.Type == "fast-food" &&
                VenueStaff.IsVenueStaffed(state, venue) &&
                IsFastFoodOpen(venue, MinuteOfDay(worker)) &&
                inside < PeopleSchedules.FastFoodCapacity;
            if (canEnter)
            {
                Venues.CountVenueVisit(state, venue!, TripLedger.StressOfTripEndedNow(state, worker.Slot), "office-worker");
                routine.Phase = "atLunch";
                ChangeDiners(state, routine.Venue, 1);
                Save(worker, state.Step + PeopleSchedules.FastFoodLunchMinutes * Calendar.StepsPerMinute);
            }
            else
            {
                StartReturn(worker, routes);
            }
        }

        private static void StartReturn(Worker worker, RoutineRoutes routes)
        {
            var routine = worker.Routine;
            var state = worker.State;
            var venue = VenueUnit(state, routine.Venue);
            var from = venue != null ? UnitTrekPlace(venue) : worker.Desk;
            var steps = routes(state, from, worker.Desk, worker.Context);
            if (steps == null || !BeginTravel(worker, "backFromLunch", from, worker.Desk, steps.Value))
            {
                Save(worker, state.Step + PeopleSchedules.RouteRetrySteps);
            }
        }

        private static void AtOfficeDue(Worker worker, RoutineRoutes routes)
        {
            var step = worker.State.Step;
            if (step >= LeaveStep(worker)) StartLeaving(worker, routes);
            else if (!worker.Routine.LunchHandled && step >= LunchStep(worker)) StartLunch(worker, routes);
            else SettleAtOffice(worker);
        }

        private static void Advance(Worker worker, RoutineRoutes routes)
        {
            switch (worker.Routine.Phase)
            {
                case "waitingToArrive":
                    StartArrival(worker, routes);
                    break;
                case "walkingIn":
                case "backFromLunch":
                    SettleAtOffice(worker);
                    break;
                case "givingUpArrival":
                case "leaving":
                    StayOutside(worker.State, worker.Slot);
                    break;
                case "atOffice":
                    AtOfficeDue(worker, routes);
                    break;
                case "toLunch":
                    ArriveAtFastFood(worker, routes);
                    break;
                case "toMedical":
                    ArriveAtMedicalCenter(worker, routes);
                    break;
                case "atMedical":
                    LeaveMedicalCenter(worker, routes);
                    break;
                case "atLunch":
                    ChangeDiners(worker.State, worker.Routine.Venue, -1);
                    StartReturn(worker, routes);
                    break;
            }
        }

        /// <summary>Where the worker's desk is. Without treks the person never moves, so their cell is the desk.</summary>
        private static TrekPlace DeskOf(TowerState state, int slot, bool treks)
        {
            var pool = state.People;
            Unit? home = null;
            if (treks) state.Units.TryGetValue("u" + JsNumber.ToJsString(pool.HomeUnit[slot]), out home);
            if (home != null) return UnitTrekPlace(home);
            return new TrekPlace(slot < pool.Level.Count ? pool.Level[slot] : 1, slot < pool.Column.Count ? pool.Column[slot] : 0);
        }

        private static void RunWorker(StepContext context, int slot, RoutineRoutes routes, bool treks)
        {
            var state = context.State;
            var pool = state.People;
            if (!IsOfficeWorker(pool, slot)) return;
            var dayStart = Math.Floor(state.Step / Clock.StepsPerDay) * Clock.StepsPerDay;
            var desk = DeskOf(state, slot, treks);
            while (pool.DueStep[slot] == state.Step)
            {
                var routine = RoutineAt(pool, slot);
                if (routine == null)
                {
                    StayOutside(state, slot);
                    return;
                }
                Advance(new Worker(context, treks, slot, routine, desk, dayStart), routes);
            }
        }

        /// <summary>The daily 00:00 plan and the system that walks office workers through it (people spec 6).</summary>
        public static RoutineSystems CreateOfficeRoutine(RoutineRoutes routes, bool treks = false) =>
            new RoutineSystems(
                new ScheduledHook("office-worker-plans", HookSchedule.EveryDay(0, 0), DrawPlans),
                People.CreatePeopleSystem((context, slot) => RunWorker(context, slot, routes, treks)));
    }
}
