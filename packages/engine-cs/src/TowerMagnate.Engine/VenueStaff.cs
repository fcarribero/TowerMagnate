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

    /// <summary>
    /// Port of venue-staff.ts. PARTIAL: the routine encoding, `IsStaffOutside` (Task 10) and `AddCrew` with
    /// the crew counts and the first-day plan it uses (Task 11, called by buildUnit and completeSite);
    /// the crew system, the 00:00 plan hook and the switch hook come with Task 12.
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
    }
}
