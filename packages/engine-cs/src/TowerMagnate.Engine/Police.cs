using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of police.ts.
    /// </summary>
    /// <remarks>
    /// TS keeps the roster by person pool and the watched cells by state, and the TS step works on a
    /// fresh copy of both on every call and after every accepted command, so neither memo outlives a
    /// step call. The C# step keeps the same objects, so the engine calls `ForgetCaches` at those two
    /// points to start from nothing as TS does.
    /// </remarks>
    public static class Police
    {
        private const double ShiftSteps = Balance.SecurityShiftHours * Calendar.StepsPerHour;
        private const double LeadSteps = Balance.SecurityArrivalLeadMinutes * Calendar.StepsPerMinute;
        private const double GraceSteps = Balance.SecurityReliefGraceMinutes * Calendar.StepsPerMinute;
        private const int PatrolTries = 8;
        /// <summary>How many columns either side of a unit a patrol looks for open floor to stop on.</summary>
        private const int HallwayReach = 40;

        /// <summary>Spots 0 to 2 stay inside the office, the others patrol the floors: "office" or "patrol".</summary>
        public static string SpotKindOf(double spot) => spot < Balance.SecurityOfficeSpots ? "office" : "patrol";

        /// <summary>The shift that is on now: 0 from 00:00, 1 from 08:00, 2 from 16:00.</summary>
        public static double CurrentShiftOf(double step) =>
            Math.Floor(step % Clock.StepsPerDay / ShiftSteps) % Balance.SecurityShifts;

        /// <summary>Drops the roster of the state's pool and its watched cells: TS would start a step call or a command on fresh copies.</summary>
        internal static void ForgetCaches(TowerState state)
        {
            // Nothing holds a roster between calls and commands, so its arrays are reused by the next build.
            if (Rosters.TryGetValue(state.People, out var old)) _spareRoster = old;
            Rosters.Remove(state.People);
            WatchedMemos.Remove(state);
        }

        /// <summary>
        /// The officers of each security office in id order: the first 7 are the first shift, the next 7
        /// the second, the last 7 the third. An officer's place in that list gives the shift and the spot
        /// (the position inside the shift), so the roster needs no stored fields and old saves fit it.
        /// </summary>
        private sealed class Roster
        {
            /// <summary>Starts the roster over for a pool of `length` people, keeping arrays that are long enough.</summary>
            public void Reset(int length, double nextId)
            {
                Length = length;
                NextId = nextId;
                if (Shift.Length < length)
                {
                    Shift = new byte[length];
                    Spot = new byte[length];
                    Relief = new int[length];
                }
                else
                {
                    Array.Clear(Shift, 0, length);
                    Array.Clear(Spot, 0, length);
                }
                for (var slot = 0; slot < length; slot++) Relief[slot] = -1;
                OfficeOrder.Clear();
                Offices.Clear();
                PoliceCount = 0;
            }

            public int Length { get; private set; }
            public double NextId { get; private set; }
            /// <summary>Office numbers in the order the TS map first saw them, for iteration.</summary>
            public List<double> OfficeOrder { get; } = new List<double>();
            public Dictionary<double, List<int>> Offices { get; } = new Dictionary<double, List<int>>();
            public byte[] Shift { get; private set; } = new byte[0];
            public byte[] Spot { get; private set; } = new byte[0];
            /// <summary>The slot of the officer who takes over this officer's spot, or -1.</summary>
            public int[] Relief { get; private set; } = new int[0];
            public double PoliceCount { get; set; }
        }

        private static readonly ConditionalWeakTable<PersonPool, Roster> Rosters = new ConditionalWeakTable<PersonPool, Roster>();

        /// <summary>The roster of the last call, given back by `ForgetCaches` for the next build to fill.</summary>
        [ThreadStatic]
        private static Roster? _spareRoster;

        private static Roster BuildRoster(PersonPool pool)
        {
            var length = pool.Id.Count;
            var roster = _spareRoster ?? new Roster();
            _spareRoster = null;
            roster.Reset(length, pool.NextId);
            for (var slot = 0; slot < length; slot++)
            {
                if (!PolicePhase.IsPolice(pool, slot)) continue;
                var office = pool.HomeUnit[slot];
                if (!roster.Offices.TryGetValue(office, out var list))
                {
                    list = new List<int>();
                    roster.Offices[office] = list;
                    roster.OfficeOrder.Add(office);
                }
                list.Add(slot);
                roster.PoliceCount += 1;
            }
            var baseCount = (int)(Balance.SecurityShifts * Balance.SecuritySpots);
            var shifts = (int)Balance.SecurityShifts;
            var spots = (int)Balance.SecuritySpots;
            foreach (var office in roster.OfficeOrder)
            {
                var list = roster.Offices[office];
                for (var index = 0; index < list.Count; index++)
                {
                    var slot = list[index];
                    int shift;
                    int spot;
                    int next;
                    if (index < baseCount)
                    {
                        shift = (index / spots) % shifts;
                        spot = index % spots;
                        next = ((shift + 1) % shifts) * spots + spot;
                    }
                    else
                    {
                        // Officers added by the guards upgrade come after the first 21, one per shift in turn.
                        var extra = index - baseCount;
                        shift = extra % shifts;
                        spot = spots + extra / shifts;
                        next = baseCount + (spot - spots) * shifts + ((shift + 1) % shifts);
                    }
                    // Uint8Array stores the number mod 256.
                    roster.Shift[slot] = unchecked((byte)shift);
                    roster.Spot[slot] = unchecked((byte)spot);
                    roster.Relief[slot] = next < list.Count ? list[next] : -1;
                }
            }
            return roster;
        }

        private static Roster RosterOf(PersonPool pool)
        {
            if (Rosters.TryGetValue(pool, out var known) && known.Length == pool.Id.Count && known.NextId == pool.NextId) return known;
            var fresh = BuildRoster(pool);
            Rosters.AddOrUpdate(pool, fresh);
            return fresh;
        }

        /// <summary>Where an officer's spot is inside the office, so the seven do not stand on one cell.</summary>
        public static TrekPlace PoliceBasePlace(PersonPool pool, int slot, Unit office)
        {
            double spot = RosterOf(pool).Spot[slot];
            var width = Balance.UnitCatalog[office.Type].Width;
            return new TrekPlace(office.Level, office.X + JsMath.Min(width - 1, 1 + 2 * spot));
        }

        private static bool IsInOffice(PersonPool pool, int slot, Unit office)
        {
            var column = pool.Column[slot];
            return pool.Level[slot] == office.Level &&
                column >= office.X &&
                column < office.X + Balance.UnitCatalog[office.Type].Width;
        }

        private static uint Shr(int value, int bits) => unchecked((uint)value) >> bits;

        /// <summary>A 32-bit hash of three numbers, Math.imul arithmetic as in TS.</summary>
        private static double Mix(double a, double b, double c)
        {
            unchecked
            {
                var hash = JsMath.Imul(JsMath.ToInt32(a) ^ (int)0x9e3779b9u, (int)0x85ebca6bu) ^
                    JsMath.Imul(JsMath.ToInt32(b + 0x7f4a7c15), (int)0xc2b2ae35u);
                hash = JsMath.Imul(hash ^ (int)Shr(hash, 15) ^ JsMath.Imul(JsMath.ToInt32(c), 0x27d4eb2f), 0x2c1b3c6d);
                hash = JsMath.Imul(hash ^ (int)Shr(hash, 12), 0x297a2d39);
                return (uint)(hash ^ (int)Shr(hash, 15));
            }
        }

        private static void SetPhase(PersonPool pool, int slot, string phase, double dueStep = People.NothingDue)
        {
            var previous = PolicePhase.DecodePoliceRoutine(pool.Trip[slot]);
            var routine = new PoliceRoutine(phase, previous?.EntranceOnRight ?? false);
            pool.Trip[slot] = PolicePhase.EncodePoliceRoutine(routine);
            pool.DueStep[slot] = dueStep;
        }

        private sealed class Officer
        {
            public Officer(StepContext context, int slot, Unit office, double shift, double spot, Roster roster, string phase)
            {
                Context = context;
                Slot = slot;
                Office = office;
                Shift = shift;
                Spot = spot;
                Roster = roster;
                Phase = phase;
            }

            public StepContext Context { get; }
            public int Slot { get; }
            public Unit Office { get; }
            public double Shift { get; }
            public double Spot { get; }
            public Roster Roster { get; }
            public string Phase { get; }
        }

        private static Unit? OfficeOf(TowerState state, int slot)
        {
            state.Units.TryGetValue("u" + JsNumber.ToJsString(state.People.HomeUnit[slot]), out var unit);
            return unit?.Type == "security" ? unit : null;
        }

        /// <summary>True when this officer's shift is over and the next one is the shift on now.</summary>
        private static bool IsOutgoing(Officer officer) =>
            officer.Shift == (CurrentShiftOf(officer.Context.State.Step) + Balance.SecurityShifts - 1) % Balance.SecurityShifts;

        /// <summary>Steps since the officer's shift ended, 0 for an officer whose shift is not over.</summary>
        private static double StepsSinceShiftEnd(Officer officer)
        {
            var end = (officer.Shift + 1) * ShiftSteps;
            return ((officer.Context.State.Step % Clock.StepsPerDay - end) % Clock.StepsPerDay + Clock.StepsPerDay) % Clock.StepsPerDay;
        }

        /// <summary>The officer comes in once the shift is within its arrival lead time or on.</summary>
        private static bool IsArrivalTime(Officer officer)
        {
            var ahead = (officer.Context.State.Step + LeadSteps) % Clock.StepsPerDay;
            return Math.Floor(ahead / ShiftSteps) % Balance.SecurityShifts == officer.Shift;
        }

        private static void StartArrival(Officer officer)
        {
            var context = officer.Context;
            var slot = officer.Slot;
            var state = context.State;
            var pool = state.People;
            var day = Math.Floor(state.Step / Clock.StepsPerDay);
            var onRight = ((uint)Mix(pool.Id[slot], day, 7) & 1) == 1;
            var street = Street.StreetPlace(onRight);
            pool.Level[slot] = street.Level;
            pool.Column[slot] = street.Column;
            pool.Trip[slot] = PolicePhase.EncodePoliceRoutine(new PoliceRoutine("arriving", onRight));
            pool.DueStep[slot] = People.NothingDue;
            if (Trek.StartTrek(context, slot, PoliceBasePlace(pool, slot, officer.Office))) return;
            // No way in from the street: try again later.
            SetPhase(pool, slot, "off", state.Step + PeopleSchedules.RouteRetrySteps);
        }

        private static void StartLeaving(Officer officer)
        {
            var context = officer.Context;
            var slot = officer.Slot;
            var state = context.State;
            var pool = state.People;
            var near = Street.NearestStreetColumn(pool.Column[slot]) != 0;
            SetPhase(pool, slot, "leaving");
            foreach (var onRight in new[] { near, !near })
            {
                var exit = OfficeRoutine.EntrancePlace(state, onRight);
                if (exit != null && Trek.StartTrek(context, slot, new TrekPlace(exit.Value.Level, exit.Value.Column), Street.StreetColumn(onRight))) return;
            }
            // No way out of the tower: the officer goes off where they stand.
            SetPhase(pool, slot, "off");
        }

        private static bool IsRelieved(Officer officer)
        {
            var relief = officer.Roster.Relief[officer.Slot];
            if (relief < 0) return true;
            return PolicePhase.IsPhaseOnDuty(PolicePhase.PolicePhaseAt(officer.Context.State.People, relief));
        }

        /// <summary>An officer waiting at the base for the shift to be taken over, who goes home once relieved.</summary>
        private static void MaybeGoHome(Officer officer)
        {
            var context = officer.Context;
            if (!IsRelieved(officer) && StepsSinceShiftEnd(officer) < GraceSteps) return;
            SetPhase(context.State.People, officer.Slot, "changingOut", context.State.Step + PeopleSchedules.ChangeClothesSteps);
        }

        private static void ReturnToBase(Officer officer)
        {
            var context = officer.Context;
            var slot = officer.Slot;
            var pool = context.State.People;
            if (Trek.IsOnTrek(pool, slot)) Trek.CancelTrek(context, slot);
            var basePlace = PoliceBasePlace(pool, slot, officer.Office);
            SetPhase(pool, slot, "returning");
            if (pool.Level[slot] == basePlace.Level && pool.Column[slot] == basePlace.Column)
            {
                SetPhase(pool, slot, "working");
                return;
            }
            if (!Trek.StartTrek(context, slot, basePlace))
            {
                // Nowhere to walk back to: the officer waits where they stand and tries again.
                SetPhase(pool, slot, "returning", context.State.Step + PeopleSchedules.RouteRetrySteps);
            }
        }

        /// <summary>True when the person stands on a cell covered by a unit (a patrol stop is always open floor).</summary>
        private static bool IsInsideUnit(TowerState state, PersonPool pool, int slot)
        {
            var here = Grid.OccupantAt(state.Grid, pool.Level[slot], pool.Column[slot]);
            return here != null && here.Kind == "unit";
        }

        /// <summary>
        /// TS compares the unit objects (police.ts `unit === own`). The office is always a security unit,
        /// whose patrol weight is 0, so the outcome does not depend on object identity.
        /// </summary>
        private static double PatrolWeight(Unit unit, Unit own)
        {
            if (ReferenceEquals(unit, own)) return 0;
            return Balance.SecurityPatrolWeights[unit.Type];
        }

        /// <summary>The unit picked from `roll` by weight, or null when no unit can be visited.</summary>
        private static Unit? PickPatrolUnit(TowerState state, Unit own, double roll)
        {
            double total = 0;
            foreach (var unit in state.Units.Values) total += PatrolWeight(unit, own);
            if (total == 0) return null;
            var left = roll % total;
            foreach (var unit in state.Units.Values)
            {
                left -= PatrolWeight(unit, own);
                if (left < 0) return unit;
            }
            return null;
        }

        /// <summary>
        /// Open floor next to a unit: the nearest column on the unit's level that has floor or lobby and
        /// nothing built on it. Patrols stop there and never walk into the unit.
        /// </summary>
        private static TrekPlace? HallwayPlace(TowerState state, Unit unit)
        {
            var width = Balance.UnitCatalog[unit.Type].Width;
            for (var reach = 0; reach < HallwayReach; reach++)
            {
                foreach (var column in new[] { unit.X - 1 - reach, unit.X + width + reach })
                {
                    if (column < 0 || column > Levels.LastColumn) continue;
                    var structure = Grid.StructureAt(state.Grid, unit.Level, column);
                    if ((structure == "floor" || structure == "lobby") && Grid.OccupantAt(state.Grid, unit.Level, column) == null)
                    {
                        return new TrekPlace(unit.Level, column);
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Picks the next patrol stop: a unit drawn by how much crime it draws (shops, food and cinemas
        /// most, never condos), then the open floor beside it. The officer walks, takes stairs, escalators
        /// and elevators. A unit with no route from where the officer stands is skipped. With nothing
        /// reachable the officer stays at the base and looks again later.
        /// </summary>
        private static void StartPatrol(Officer officer)
        {
            var context = officer.Context;
            var slot = officer.Slot;
            var state = context.State;
            var pool = state.People;
            var id = pool.Id[slot];
            SetPhase(pool, slot, "patrolling");
            for (var attempt = 0; attempt < PatrolTries; attempt++)
            {
                var unit = PickPatrolUnit(state, officer.Office, Mix(id, state.Step, attempt));
                if (unit == null) break;
                var stop = HallwayPlace(state, unit);
                if (stop != null && Trek.StartTrek(context, slot, stop.Value)) return;
            }
            SetPhase(pool, slot, "working", state.Step + PatrolTries * 10 * Calendar.StepsPerMinute);
        }

        private static void AdvanceOfficer(Officer officer)
        {
            var context = officer.Context;
            var slot = officer.Slot;
            var office = officer.Office;
            var state = context.State;
            var pool = state.People;
            switch (officer.Phase)
            {
                case "off":
                    if (pool.DueStep[slot] <= state.Step && IsArrivalTime(officer)) StartArrival(officer);
                    return;
                case "arriving":
                    if (Trek.IsOnTrek(pool, slot)) return;
                    if (IsInOffice(pool, slot, office))
                    {
                        SetPhase(pool, slot, "changingIn", state.Step + PeopleSchedules.ChangeClothesSteps);
                    }
                    else if (!Trek.StartTrek(context, slot, PoliceBasePlace(pool, slot, office)))
                    {
                        SetPhase(pool, slot, "off", state.Step + PeopleSchedules.RouteRetrySteps);
                    }
                    return;
                case "changingIn":
                    if (state.Step >= pool.DueStep[slot]) SetPhase(pool, slot, "working");
                    return;
                case "working":
                    if (pool.DueStep[slot] > state.Step) return;
                    if (IsOutgoing(officer)) MaybeGoHome(officer);
                    else if (officer.Shift == CurrentShiftOf(state.Step) && SpotKindOf(officer.Spot) == "patrol") StartPatrol(officer);
                    return;
                case "patrolling":
                    if (officer.Shift != CurrentShiftOf(state.Step))
                    {
                        ReturnToBase(officer);
                    }
                    else if (!Trek.IsOnTrek(pool, slot))
                    {
                        // The walk ended inside a unit (it was cut short): patrols only stop on open floor, so head back to the base.
                        if (IsInsideUnit(state, pool, slot))
                        {
                            ReturnToBase(officer);
                            return;
                        }
                        var stop = Balance.SecurityPatrolStopMinutes;
                        var minutes = stop.Min + Mix(pool.Id[slot], state.Step, 99) % (stop.Max - stop.Min + 1);
                        SetPhase(pool, slot, "lingering", state.Step + minutes * Calendar.StepsPerMinute);
                    }
                    return;
                case "lingering":
                    if (officer.Shift != CurrentShiftOf(state.Step) || IsInsideUnit(state, pool, slot)) ReturnToBase(officer);
                    else if (state.Step >= pool.DueStep[slot]) StartPatrol(officer);
                    return;
                case "returning":
                    if (Trek.IsOnTrek(pool, slot)) return;
                    if (pool.DueStep[slot] > state.Step) return;
                    if (IsInOffice(pool, slot, office)) SetPhase(pool, slot, "working");
                    else ReturnToBase(officer);
                    return;
                case "summoned":
                    // An event owns the officer until it sends them home; once back in the office they resume.
                    if (!Trek.IsOnTrek(pool, slot) && IsInOffice(pool, slot, office)) SetPhase(pool, slot, "working");
                    return;
                case "changingOut":
                    if (state.Step >= pool.DueStep[slot]) StartLeaving(officer);
                    return;
                case "leaving":
                    if (!Trek.IsOnTrek(pool, slot)) SetPhase(pool, slot, "off");
                    return;
            }
        }

        /// <summary>Runs every officer one step, after the trek system has moved them.</summary>
        public static SimulationSystem CreatePoliceSystem()
        {
            return context =>
            {
                var pool = context.State.People;
                var roster = RosterOf(pool);
                if (roster.PoliceCount == 0) return;
                for (var slot = 0; slot < pool.Id.Count; slot++)
                {
                    if (!PolicePhase.IsPolice(pool, slot)) continue;
                    var office = OfficeOf(context.State, slot);
                    if (office == null) continue;
                    AdvanceOfficer(new Officer(context, slot, office, roster.Shift[slot], roster.Spot[slot], roster, PolicePhase.PolicePhaseAt(pool, slot)));
                }
            };
        }

        /// <summary>
        /// Puts the first `limit` officers of the shift on now in their base places, in uniform and on
        /// duty (tests and tools). The rest of that shift stay off for a day instead of walking in.
        /// </summary>
        public static void SeatShiftOnDuty(TowerState state, double limit = Balance.SecuritySpots)
        {
            var pool = state.People;
            var roster = RosterOf(pool);
            var shift = CurrentShiftOf(state.Step);
            foreach (var officeNumber in roster.OfficeOrder)
            {
                var list = roster.Offices[officeNumber];
                if (!state.Units.TryGetValue("u" + JsNumber.ToJsString(officeNumber), out var office)) continue;
                foreach (var slot in list)
                {
                    if (roster.Shift[slot] != shift) continue;
                    if (roster.Spot[slot] >= limit)
                    {
                        SetPhase(pool, slot, "off", state.Step + Clock.StepsPerDay);
                        continue;
                    }
                    var basePlace = PoliceBasePlace(pool, slot, office);
                    pool.Level[slot] = basePlace.Level;
                    pool.Column[slot] = basePlace.Column;
                    SetPhase(pool, slot, "working");
                }
            }
        }

        /// <summary>At 00:00 every security office is brought up to its full roster (this covers old saves).</summary>
        public static readonly ScheduledHook PoliceRosterHook = new ScheduledHook(
            "police-roster",
            HookSchedule.EveryDay(0, 0),
            (context, _) =>
            {
                var state = context.State;
                foreach (var unit in state.Units.Values.ToList())
                {
                    if (unit.Type == "security") TopUpOffice(state, unit);
                }
            });

        /// <summary>
        /// Adds the officers an office lacks, off duty, so every office has its three shifts, and the
        /// officers its guards upgrade pays for (SECURITY_GUARDS_PER_LEVEL per shift and level).
        /// </summary>
        public static void TopUpOffice(TowerState state, Unit office)
        {
            var people = People.UnitPeople(office.Type);
            if (people == null || people.Value.Kind != "police") return;
            var homeUnit = Units.UnitNumber(office.Id);
            double guards = 0;
            office.Upgrades?.TryGetValue("guards", out guards);
            var have = PoliceRosterOf(state.People, homeUnit).Count;
            var extra = guards * Balance.SecurityGuardsPerLevel * Balance.SecurityShifts;
            for (double index = have; index < people.Value.Count + extra; index++)
            {
                var slot = state.People.Id.Count;
                People.AddPerson(state, new NewPerson { Kind = "police", HomeUnit = homeUnit, Level = office.Level, Column = office.X });
                state.People.Trip[slot] = PolicePhase.EncodePoliceRoutine(new PoliceRoutine("off", false));
            }
        }

        private static readonly List<int> NoOfficers = new List<int>();

        /// <summary>The slots of the officers of one office in roster order.</summary>
        public static IReadOnlyList<int> PoliceRosterOf(PersonPool pool, double officeNumber) =>
            RosterOf(pool).Offices.TryGetValue(officeNumber, out var list) ? list : NoOfficers;

        private sealed class WatchedMemo
        {
            public WatchedMemo(double step, Dictionary<double, byte[]>? watched)
            {
                Step = step;
                Watched = watched;
            }

            public double Step { get; }
            public Dictionary<double, byte[]>? Watched { get; }
        }

        private static readonly ConditionalWeakTable<TowerState, WatchedMemo> WatchedMemos = new ConditionalWeakTable<TowerState, WatchedMemo>();

        /// <summary>
        /// The cells that patrolling officers of offices with cameras watch at this step, by level, or null
        /// when there are none. Worked out once per state and step from where the officers stand.
        /// </summary>
        public static Dictionary<double, byte[]>? WatchedCells(TowerState state)
        {
            if (WatchedMemos.TryGetValue(state, out var kept) && kept.Step == state.Step) return kept.Watched;
            Dictionary<double, byte[]>? watched = null;
            var pool = state.People;
            var roster = RosterOf(pool);
            if (roster.PoliceCount > 0)
            {
                foreach (var officeNumber in roster.OfficeOrder)
                {
                    var list = roster.Offices[officeNumber];
                    double cameras = 0;
                    if (state.Units.TryGetValue("u" + JsNumber.ToJsString(officeNumber), out var office) && office.Type == "security")
                    {
                        cameras = office.Upgrades != null && office.Upgrades.TryGetValue("cameras", out var level) ? level : 0;
                    }
                    if (cameras <= 0) continue;
                    var reach = cameras * Balance.SecurityCameraColumns;
                    foreach (var slot in list)
                    {
                        var phase = PolicePhase.PolicePhaseAt(pool, slot);
                        if (phase != "patrolling" && phase != "lingering") continue;
                        var level = pool.Level[slot];
                        var column = pool.Column[slot];
                        if (watched == null) watched = new Dictionary<double, byte[]>();
                        if (!watched.TryGetValue(level, out var row))
                        {
                            row = new byte[(int)Levels.LastColumn + 1];
                            watched[level] = row;
                        }
                        Fill(row, JsMath.Max(0, column - reach), JsMath.Min(Levels.LastColumn, column + reach) + 1);
                    }
                }
            }
            WatchedMemos.AddOrUpdate(state, new WatchedMemo(state.Step, watched));
            return watched;
        }

        /// <summary>`Uint8Array.prototype.fill(1, start, end)`: whole indexes from start up to end.</summary>
        private static void Fill(byte[] row, double start, double end)
        {
            var from = (int)Math.Max(0, Math.Min(row.Length, Math.Truncate(start)));
            var to = (int)Math.Max(0, Math.Min(row.Length, Math.Truncate(end)));
            for (var index = from; index < to; index++) row[index] = 1;
        }
    }
}
