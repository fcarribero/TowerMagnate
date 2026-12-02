using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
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

    /// <summary>The daily 00:00 crew plan and the system that walks the crews through their day (TS `VenueStaffSystems`).</summary>
    public sealed class VenueStaffSystems
    {
        public VenueStaffSystems(ScheduledHook planHook, SimulationSystem system)
        {
            PlanHook = planHook;
            System = system;
        }

        public ScheduledHook PlanHook { get; }
        public SimulationSystem System { get; }
    }

    /// <summary>
    /// Port of venue-staff.ts: the crews of shops and venues, who come in before opening, work until
    /// closing, leave the day's pile of bags and walk out.
    /// </summary>
    /// <remarks>
    /// TS `writableUnit` copies a unit the first time a step call writes it, and `StartClosing` posts
    /// the garbage notice only when its write made that copy. `StepCopy.WritableUnit` answers the same
    /// question for the in-place C# step, so the notice comes exactly when TS posts it.
    /// </remarks>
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

        private static bool IsStaffedType(string type) => PeopleSchedules.VenueStaff.ContainsKey(type);

        private sealed class StaffCounts
        {
            public StaffCounts(double step, double people)
            {
                Step = step;
                People = people;
            }

            public double Step { get; }
            public double People { get; }
            public Dictionary<double, double> Crew { get; } = new Dictionary<double, double>();
            public Dictionary<double, double> Working { get; } = new Dictionary<double, double>();
        }

        private static readonly ConditionalWeakTable<PersonPool, StaffCounts> CountsByPool = new ConditionalWeakTable<PersonPool, StaffCounts>();

        private static StaffCounts CountStaff(PersonPool pool, double step)
        {
            var counts = new StaffCounts(step, pool.Id.Count);
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!IsStaff(pool, slot)) continue;
                var home = pool.HomeUnit[slot];
                counts.Crew.TryGetValue(home, out var crew);
                counts.Crew[home] = crew + 1;
                if (StaffRoutineAt(pool, slot)?.Phase == "working")
                {
                    counts.Working.TryGetValue(home, out var working);
                    counts.Working[home] = working + 1;
                }
            }
            return counts;
        }

        /// <summary>Counts per unit, rebuilt when the step or the number of people changed and when a worker starts or stops working.</summary>
        private static StaffCounts CountsOf(TowerState state)
        {
            var pool = state.People;
            if (CountsByPool.TryGetValue(pool, out var cached) && cached.Step == state.Step && cached.People == pool.Id.Count) return cached;
            var fresh = CountStaff(pool, state.Step);
            CountsByPool.Remove(pool);
            CountsByPool.Add(pool, fresh);
            return fresh;
        }

        private static void ForgetCounts(PersonPool pool) => CountsByPool.Remove(pool);

        /// <summary>How many crew members belong to the unit.</summary>
        public static double CrewOf(TowerState state, Unit unit) =>
            CountsOf(state).Crew.TryGetValue(Units.UnitNumber(unit.Id), out var crew) ? crew : 0;

        private static void StayOutside(PersonPool pool, int slot)
        {
            pool.Trip[slot] = People.NoTrip;
            pool.DueStep[slot] = People.NothingDue;
        }

        private static double DayStartOf(double step) => Math.Floor(step / Clock.StepsPerDay) * Clock.StepsPerDay;

        private static double CloseStepOf(Unit unit, double step)
        {
            var day = Math.Floor(step / Clock.StepsPerDay);
            var minute = PeopleSchedules.ClosingMinute(unit.Type, PeopleSchedules.VenueHoursOf(unit.Type, unit.Hours).Close, unit.Id, day);
            return DayStartOf(step) + minute * Calendar.StepsPerMinute;
        }

        private static double DrawEarlyMinutes(TowerState state) =>
            Rng.NextInt(state.Rng, PeopleSchedules.StaffEarlyArrival.From, PeopleSchedules.StaffEarlyArrival.To);

        private static Unit? StaffUnitOf(TowerState state, int slot)
        {
            var id = "u" + JsNumber.ToJsString(state.People.HomeUnit[slot]);
            return state.Units.TryGetValue(id, out var unit) && IsStaffedType(unit.Type) ? unit : null;
        }

        /// <summary>Plans the day for one crew member who has none yet: arrive at open time minus a draw, or now if that is past.</summary>
        private static void PlanRestOfDay(TowerState state, int slot)
        {
            var pool = state.People;
            var unit = StaffUnitOf(state, slot);
            StayOutside(pool, slot);
            if (unit == null) return;
            var earlyStep = DayStartOf(state.Step) + (PeopleSchedules.VenueHoursOf(unit.Type, unit.Hours).Open - DrawEarlyMinutes(state)) * Calendar.StepsPerMinute;
            var arrival = JsMath.Max(earlyStep, state.Step + 1);
            if (arrival >= CloseStepOf(unit, state.Step)) return;
            pool.Trip[slot] = EncodeStaffRoutine(new StaffRoutine("outside", false));
            pool.DueStep[slot] = arrival;
        }

        /// <summary>Whether the unit should have a crew: a shop only has one while it has a tenant.</summary>
        private static bool NeedsCrew(Unit unit)
        {
            if (!IsStaffedType(unit.Type)) return false;
            if (!unit.ActiveToday) return false;
            return unit.Type != "retail-shop" || unit.Lease != null;
        }

        /// <summary>
        /// Hires the crew members the unit is missing, placed inside it. With `planToday`, each one gets
        /// a plan for the rest of today when there is still time. Returns the new person ids.
        /// </summary>
        public static List<string> AddCrew(TowerState state, string unitId, bool planToday = true)
        {
            var created = new List<string>();
            state.Units.TryGetValue(unitId, out var unit);
            var homeUnit = People.ParseUnitNumber(unitId);
            if (unit == null || homeUnit == null || !NeedsCrew(unit) || !IsStaffedType(unit.Type)) return created;
            var missing = PeopleSchedules.VenueStaff[unit.Type].Crew - CrewOf(state, unit);
            var width = Balance.UnitCatalog[unit.Type].Width;
            for (var index = 0; index < missing; index++)
            {
                var column = unit.X + Rng.NextInt(state.Rng, 0, width - 1);
                var id = People.AddPerson(state, new NewPerson { Kind = "staff", HomeUnit = homeUnit.Value, Level = unit.Level, Column = column });
                created.Add(People.PersonEntityId(id));
                if (planToday) PlanRestOfDay(state, state.People.Id.Count - 1);
            }
            ForgetCounts(state.People);
            return created;
        }

        /// <summary>True for a crew member or a cleaner carrying a black garbage bag.</summary>
        public static bool IsCarryingBag(PersonPool pool, int slot) =>
            StaffRoutineAt(pool, slot)?.Phase == "carrying" || Cleaning.IsCleanerCarrying(pool, slot);

        /// <summary>
        /// True when the venue may open: it has no crew at all (units from old saves and tests), or every
        /// crew member is inside it working. Units that are not crew venues are always staffed.
        /// </summary>
        public static bool IsVenueStaffed(TowerState state, Unit unit)
        {
            if (!IsStaffedType(unit.Type)) return true;
            var counts = CountsOf(state);
            var number = Units.UnitNumber(unit.Id);
            var crew = counts.Crew.TryGetValue(number, out var crewCount) ? crewCount : 0;
            var working = counts.Working.TryGetValue(number, out var workingCount) ? workingCount : 0;
            return crew == 0 || working >= crew;
        }

        /// <summary>
        /// Units whose crew is still closing at the 00:00 plan: a venue that closes at 24:00 has its crew
        /// carrying out the garbage or waiting for the last customer when the new day starts.
        /// </summary>
        private static HashSet<double> UnitsStillClosing(TowerState state, double step)
        {
            var pool = state.People;
            var closing = new HashSet<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!IsStaff(pool, slot)) continue;
                var phase = StaffRoutineAt(pool, slot)?.Phase;
                var atClosing = phase == "working" && pool.DueStep[slot] <= step;
                if (phase == "toPile" || phase == "carrying" || phase == "leaving" || atClosing) closing.Add(pool.HomeUnit[slot]);
            }
            return closing;
        }

        /// <summary>
        /// At 00:00 venues missing crew get them (this covers old saves), then every crew member gets
        /// today's arrival, in increasing person id. Anyone still on a trip stops where they are.
        /// </summary>
        private static void PlanDay(StepContext context, HookOccurrence occurrence)
        {
            var state = context.State;
            var pool = state.People;
            var units = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (NeedsCrew(unit)) units.Add(unit);
            }
            JsArray.StableSort(units, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            foreach (var unit in units) AddCrew(state, unit.Id, planToday: false);
            // A pile stays until the cleaners carry it out (cleaning.ts); the crew never does.
            var closing = UnitsStillClosing(state, occurrence.Step);
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!IsStaff(pool, slot)) continue;
                if (closing.Contains(pool.HomeUnit[slot])) continue;
                if (Trek.IsOnTrek(pool, slot)) Trek.CancelTrek(context, slot);
                StayOutside(pool, slot);
                var unit = StaffUnitOf(state, slot);
                if (unit == null) continue;
                var arrivalMinute = PeopleSchedules.VenueHoursOf(unit.Type, unit.Hours).Open - DrawEarlyMinutes(state);
                pool.Trip[slot] = EncodeStaffRoutine(new StaffRoutine("outside", false));
                pool.DueStep[slot] = occurrence.Step + arrivalMinute * Calendar.StepsPerMinute;
            }
            ForgetCounts(pool);
        }

        private sealed class Worker
        {
            public Worker(StepContext context, int slot, StaffRoutine routine, Unit unit)
            {
                Context = context;
                Slot = slot;
                Routine = routine;
                Unit = unit;
            }

            public StepContext Context { get; }
            public TowerState State => Context.State;
            public int Slot { get; }
            public StaffRoutine Routine { get; }
            public Unit Unit { get; }
        }

        private static void Save(Worker worker, double dueStep)
        {
            var pool = worker.State.People;
            var wasWorking = StaffRoutineAt(pool, worker.Slot)?.Phase == "working";
            pool.Trip[worker.Slot] = EncodeStaffRoutine(worker.Routine);
            pool.DueStep[worker.Slot] = dueStep;
            if (wasWorking != (worker.Routine.Phase == "working")) ForgetCounts(pool);
        }

        /// <summary>Puts the person at `from`, then walks them to `to` in `phase`; false, with nothing changed, when there is no route.</summary>
        private static bool Walk(Worker worker, string phase, TrekPlace to, TrekPlace? from = null, double? outTo = null)
        {
            var state = worker.State;
            var slot = worker.Slot;
            var routine = worker.Routine;
            var pool = state.People;
            var previous = routine.Phase;
            var previousLevel = pool.Level[slot];
            var previousColumn = pool.Column[slot];
            routine.Phase = phase;
            if (from != null)
            {
                pool.Level[slot] = from.Value.Level;
                pool.Column[slot] = from.Value.Column;
            }
            Save(worker, People.NothingDue);
            if (Trek.StartTrek(worker.Context, slot, to, outTo)) return true;
            routine.Phase = previous;
            pool.Level[slot] = previousLevel;
            pool.Column[slot] = previousColumn;
            Save(worker, People.NothingDue);
            return false;
        }

        private static double GarbageOf(Unit unit) => unit.Venue?.Garbage ?? 0;

        /// <summary>Whether any cleaning room is built to carry the venues' garbage out.</summary>
        private static bool HasCleaningRoom(TowerState state)
        {
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type == "cleaning-room") return true;
            }
            return false;
        }

        private static TrekPlace PlaceOf((double Level, double Column) place) => new TrekPlace(place.Level, place.Column);

        private static void StartArrival(Worker worker)
        {
            var state = worker.State;
            var routine = worker.Routine;
            var closeStep = CloseStepOf(worker.Unit, state.Step);
            if (state.Step >= closeStep)
            {
                StayOutside(state.People, worker.Slot);
                return;
            }
            routine.EntranceOnRight = Rng.Chance(state.Rng, 0.5);
            var entrance = OfficeRoutine.EntrancePlace(state, routine.EntranceOnRight);
            var street = PlaceOf(Street.StreetPlace(routine.EntranceOnRight));
            if (entrance != null && Walk(worker, "walkingIn", PlaceOf(OfficeRoutine.UnitPlace(worker.Unit)), street)) return;
            var retry = state.Step + PeopleSchedules.RouteRetrySteps;
            if (retry >= closeStep) StayOutside(state.People, worker.Slot);
            else Save(worker, retry);
        }

        private static void SettleWorking(Worker worker)
        {
            var state = worker.State;
            worker.Routine.Phase = "working";
            Save(worker, JsMath.Max(CloseStepOf(worker.Unit, state.Step), state.Step));
        }

        /// <summary>Walks out by the lobby end the worker came in by, or the other one; false when neither can be reached.</summary>
        private static bool WalkToExit(Worker worker, string phase)
        {
            var state = worker.State;
            var routine = worker.Routine;
            foreach (var onRight in new[] { routine.EntranceOnRight, !routine.EntranceOnRight })
            {
                var exit = OfficeRoutine.EntrancePlace(state, onRight);
                if (exit != null && Walk(worker, phase, PlaceOf(exit.Value), null, Street.StreetColumn(onRight))) return true;
            }
            return false;
        }

        /// <summary>
        /// The shift is over and the worker is out of the tower. One that finishes after midnight missed
        /// the 00:00 plan, so today's arrival is planned here.
        /// </summary>
        private static void FinishShift(Worker worker)
        {
            var state = worker.State;
            var pool = state.People;
            StayOutside(pool, worker.Slot);
            var dayStart = DayStartOf(state.Step);
            if (state.Step - dayStart >= 3 * Calendar.StepsPerHour) return;
            var arrival = dayStart + (PeopleSchedules.VenueHoursOf(worker.Unit.Type, worker.Unit.Hours).Open - DrawEarlyMinutes(state)) * Calendar.StepsPerMinute;
            if (arrival <= state.Step) return;
            pool.Trip[worker.Slot] = EncodeStaffRoutine(new StaffRoutine("outside", false));
            pool.DueStep[worker.Slot] = arrival;
        }

        /// <summary>
        /// Closing: waits until the last customer has left, then the first worker to get here makes the
        /// day's pile of bags and everyone walks out. Only the cleaners carry the bags out.
        /// </summary>
        private static void StartClosing(Worker worker)
        {
            var state = worker.State;
            var unit = worker.Unit;
            if (VenueVisitors.CustomersInsideVenue(state, Units.UnitNumber(unit.Id)) > 0)
            {
                Save(worker, state.Step + Calendar.StepsPerMinute);
                return;
            }
            var today = Math.Floor(state.Step / Clock.StepsPerDay);
            // TS `current !== unit`: true only when this write is the one that made TS copy the unit.
            var copiedNow = false;
            if (unit.Venue != null && unit.Venue.GarbageDay != today)
            {
                copiedNow = StepCopy.WritableUnit(state, unit);
                unit.Venue.Garbage = PeopleSchedules.VenueStaff[unit.Type].Bags;
                unit.Venue.GarbageDay = today;
            }
            if (copiedNow && GarbageOf(unit) > 0 && !HasCleaningRoom(state))
            {
                worker.Context.Events.AddRange(News.EmitNews(state, "news.garbageNoCleaning"));
            }
            if (WalkToExit(worker, "leaving")) return;
            worker.Routine.Phase = "working";
            Save(worker, state.Step + PeopleSchedules.RouteRetrySteps);
        }

        /// <summary>At the pile, from a save made when the crew still carried bags: leave it and walk out.</summary>
        private static void ArriveAtPile(Worker worker)
        {
            if (!WalkToExit(worker, "leaving")) FinishShift(worker);
        }

        /// <summary>At the street with a bag, from a save made when the crew still carried bags: done.</summary>
        private static void ArriveWithBag(Worker worker) => FinishShift(worker);

        private static void Advance(Worker worker)
        {
            switch (worker.Routine.Phase)
            {
                case "outside":
                    StartArrival(worker);
                    break;
                case "walkingIn":
                    SettleWorking(worker);
                    break;
                case "working":
                    StartClosing(worker);
                    break;
                case "toPile":
                    ArriveAtPile(worker);
                    break;
                case "carrying":
                    ArriveWithBag(worker);
                    break;
                case "leaving":
                    FinishShift(worker);
                    break;
            }
        }

        private static void RunWorker(StepContext context, int slot)
        {
            var state = context.State;
            var pool = state.People;
            if (!IsStaff(pool, slot)) return;
            while (pool.DueStep[slot] == state.Step)
            {
                var routine = StaffRoutineAt(pool, slot);
                var unit = StaffUnitOf(state, slot);
                if (routine == null || unit == null)
                {
                    StayOutside(pool, slot);
                    ForgetCounts(pool);
                    return;
                }
                Advance(new Worker(context, slot, routine, unit));
            }
        }

        /// <summary>The daily 00:00 crew plan and the system that walks the crews through their day.</summary>
        public static VenueStaffSystems CreateVenueStaff() =>
            new VenueStaffSystems(
                new ScheduledHook("venue-staff-plans", HookSchedule.EveryDay(0, 0), PlanDay),
                People.CreatePeopleSystem(RunWorker));

        /// <summary>
        /// At 00:00 a fast food takes on the player's switch for the whole day. One that goes inactive
        /// loses its crew and its pending customers; one that turns active gets a crew.
        /// </summary>
        public static readonly ScheduledHook VenueSwitchHook = new ScheduledHook(
            "venue-switch",
            HookSchedule.EveryDay(0, 0),
            (context, _) =>
            {
                var state = context.State;
                var changed = new List<Unit>();
                foreach (var unit in state.Units.Values)
                {
                    if (unit.Type == "fast-food" && unit.ActiveToday != unit.Enabled) changed.Add(unit);
                }
                foreach (var unit in changed)
                {
                    StepCopy.WritableUnit(state, unit);
                    unit.ActiveToday = unit.Enabled;
                    if (unit.ActiveToday)
                    {
                        AddCrew(state, unit.Id, planToday: false);
                        continue;
                    }
                    People.RemovePeopleOfUnit(state, unit.Id);
                    if (unit.Venue != null) unit.Venue.Customers = new List<double>();
                    ForgetCounts(state.People);
                }
            });
    }
}
