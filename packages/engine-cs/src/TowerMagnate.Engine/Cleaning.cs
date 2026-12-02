using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// What a cleaner is doing, kept in the person's `trip` number with a target: the unit number of a
    /// garbage pile, the cell of a dirty spot, or the bags carried.
    /// </summary>
    public sealed class CleanerTask
    {
        public CleanerTask(string phase, double target, double? shift)
        {
            Phase = phase;
            Target = target;
            Shift = shift;
        }

        /// <summary>
        /// "arriving", "changingIn", "choosing", "toPile", "carrying", "toSpot", "cleaning", "idle",
        /// "returning", "changingOut" or "leaving".
        /// </summary>
        public string Phase { get; }
        public double Target { get; }
        /// <summary>The shift the cleaner works; null for a cleaner saved before there were shifts.</summary>
        public double? Shift { get; }
    }

    /// <summary>Port of cleaning.ts.</summary>
    public static class Cleaning
    {
        private static readonly double CleanerKind = Array.IndexOf(Shared.People.PersonKinds, "cleaner");
        private static readonly double Columns = Levels.LastColumn + 1;
        private static readonly double ShiftStartStep = PeopleSchedules.CleanerShiftStartMinute * Calendar.StepsPerMinute;
        private static readonly double ShiftSteps = PeopleSchedules.CleanerShiftMinutes * Calendar.StepsPerMinute;
        private static readonly double Shifts = JsMath.Round(Clock.StepsPerDay / ShiftSteps);
        private static readonly double LastStartStep = ShiftSteps - PeopleSchedules.CleanerLastStartMinutes * Calendar.StepsPerMinute;
        private static readonly double ChangeSteps = PeopleSchedules.CleanerChangeMinutes * Calendar.StepsPerMinute;
        private static readonly double SpotSteps = PeopleSchedules.CleanerSpotMinutes * Calendar.StepsPerMinute;
        private static readonly double IdleSteps = PeopleSchedules.CleanerIdleMinutes * Calendar.StepsPerMinute;
        /// <summary>A spot with less dirt than this is clean; the cleaner moves on.</summary>
        private const double CleanEnough = 0.05;
        /// <summary>Spots chosen by one cleaner keep the others this many columns away on the same level.</summary>
        private const double SpotGap = 3;
        /// <summary>The dirtiest spots a cleaner tries, in order, before waiting in the room.</summary>
        private const int SpotTries = 5;

        private static readonly string[] Phases =
        {
            "arriving", "changingIn", "choosing", "toPile", "carrying", "toSpot", "cleaning", "idle",
            "returning", "changingOut", "leaving",
        };

        /// <summary>Targets stay under this; the shift is packed above them, so old saves read as no shift.</summary>
        private const double TargetRange = 4194304; // 2 ** 22
        private static readonly double ShiftUnit = TargetRange * Phases.Length;

        public static double EncodeCleanerTask(CleanerTask task)
        {
            var shift = task.Shift == null ? 0 : task.Shift.Value + 1;
            return shift * ShiftUnit + task.Target * Phases.Length + Array.IndexOf(Phases, task.Phase) + 1;
        }

        public static CleanerTask? DecodeCleanerTask(double trip)
        {
            if (trip <= People.NoTrip) return null;
            var code = (trip - 1) % ShiftUnit;
            var shift = Math.Floor((trip - 1) / ShiftUnit);
            var index = code % Phases.Length;
            if (double.IsNaN(index) || index < 0 || index != Math.Floor(index)) return null;
            return new CleanerTask(Phases[(int)index], Math.Floor(code / Phases.Length), shift == 0 ? (double?)null : shift - 1);
        }

        /// <summary>The shift under way at a step, and how far into it the step is.</summary>
        private static (double Shift, double Into) ShiftAt(double step)
        {
            var time = (step - ShiftStartStep + Clock.StepsPerDay) % Clock.StepsPerDay;
            return (Math.Floor(time / ShiftSteps) % Shifts, time % ShiftSteps);
        }

        public static bool IsCleaner(PersonPool pool, int slot) => pool.Kind[slot] == CleanerKind;

        private static CleanerTask? TaskAt(PersonPool pool, int slot) => DecodeCleanerTask(pool.Trip[slot]);

        /// <summary>True for a cleaner carrying garbage bags to a recycling center or out of the tower.</summary>
        public static bool IsCleanerCarrying(PersonPool pool, int slot) =>
            pool.Kind[slot] == CleanerKind && TaskAt(pool, slot)?.Phase == "carrying";

        /// <summary>True while the cleaner wears work clothes: from changing in to the end of changing out.</summary>
        public static bool CleanerWearsUniform(PersonPool pool, int slot)
        {
            var phase = TaskAt(pool, slot)?.Phase;
            return phase != null && phase != "arriving" && phase != "changingIn" && phase != "leaving";
        }

        /// <summary>The cell code of a spot: dense level index times the columns, plus the column.</summary>
        public static double SpotCode(double level, double column) => Levels.LevelToIndex(level) * Columns + column;

        private static TrekPlace SpotPlace(double code) =>
            new TrekPlace(Levels.IndexToLevel(Math.Floor(code / Columns)), code % Columns);

        private static double UpgradeLevel(Unit? unit, string id) =>
            unit?.Upgrades != null && unit.Upgrades.TryGetValue(id, out var level) ? level : 0;

        /// <summary>Cleaners a room sends: the base crew plus a few for each level of staff.</summary>
        public static double CleanerCrewSize(Unit room) =>
            PeopleSchedules.CleanerCrewSize + PeopleSchedules.CleanerStaffBonus * UpgradeLevel(room, "staff");

        /// <summary>Dirt one cleaner of the room takes off each cell it cleans in a minute.</summary>
        public static double CleanerRate(Unit? room) =>
            PeopleSchedules.CleanerDirtMinute * (1 + PeopleSchedules.CleanerSpeedShare * UpgradeLevel(room, "collectionSpeed"));

        private static Unit? UnitOf(TowerState state, double number) =>
            state.Units.TryGetValue("u" + JsNumber.ToJsString(number), out var unit) ? unit : null;

        private static Unit? RoomOf(TowerState state, PersonPool pool, int slot)
        {
            var unit = UnitOf(state, pool.HomeUnit[slot]);
            return unit?.Type == "cleaning-room" ? unit : null;
        }

        private static TrekPlace DoorOf(Unit unit) =>
            new TrekPlace(unit.Level, unit.X + Math.Floor(Balance.UnitCatalog[unit.Type].Width / 2));

        private static TrekPlace PileOf(Unit unit) =>
            new TrekPlace(unit.Level, unit.X + Math.Floor(Balance.UnitCatalog[unit.Type].Width * PeopleSchedules.GarbagePilePosition));

        /// <summary>Whether the cleaner's own shift is still under way.</summary>
        private static bool IsOnShift(PersonPool pool, int slot, double step) => TaskAt(pool, slot)?.Shift == ShiftAt(step).Shift;

        private static bool IsCrewStartTime(double step) => step % Calendar.StepsPerMinute == 0 && ShiftAt(step).Into < LastStartStep;

        /// <summary>
        /// TS keeps the list by units record (a WeakMap); the record's identity is
        /// `StepCopy.UnitsRecordToken`, so a list TS would still reuse is reused here too.
        /// </summary>
        private static readonly ConditionalWeakTable<object, List<Unit>> RoomsMemo = new ConditionalWeakTable<object, List<Unit>>();

        /// <summary>The cleaning rooms of the tower, by unit number; kept while the units record is the same.</summary>
        private static List<Unit> RoomsOf(TowerState state)
        {
            var token = StepCopy.UnitsRecordToken(state);
            if (RoomsMemo.TryGetValue(token, out var kept)) return kept;
            var rooms = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type == "cleaning-room") rooms.Add(unit);
            }
            JsArray.StableSort(rooms, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            RoomsMemo.AddOrUpdate(token, rooms);
            return rooms;
        }

        private sealed class DirtySpot
        {
            public DirtySpot(double code, double level, double column, double dirt)
            {
                Code = code;
                Level = level;
                Column = column;
                Dirt = dirt;
            }

            public double Code { get; }
            public double Level { get; }
            public double Column { get; }
            public double Dirt { get; }
        }

        private sealed class SharedWork
        {
            public SharedWork(StepContext context, HashSet<double> piles, HashSet<double> spots)
            {
                Context = context;
                Piles = piles;
                Spots = spots;
            }

            public StepContext Context { get; }
            /// <summary>Pile unit numbers held by a cleaner heading to them.</summary>
            public HashSet<double> Piles { get; }
            /// <summary>Spot codes held by a cleaner heading to them or cleaning them.</summary>
            public HashSet<double> Spots { get; }
            /// <summary>Every cell with enough dirt this step, worked out on first need.</summary>
            public List<DirtySpot>? Dirty { get; set; }
            /// <summary>Those cells best first for each cleaning room, by room unit number, worked out on first need.</summary>
            public Dictionary<double, List<double>> Ranked { get; } = new Dictionary<double, List<double>>();
        }

        private sealed class Cleaner
        {
            public Cleaner(SharedWork shared, int slot)
            {
                Shared = shared;
                Slot = slot;
            }

            public SharedWork Shared { get; }
            public int Slot { get; }
        }

        private static PersonPool PoolOf(Cleaner cleaner) => cleaner.Shared.Context.State.People;

        /// <summary>Keeps the cleaner's phase and target; the shift stays the one they came in for.</summary>
        private static void Save(Cleaner cleaner, string phase, double target)
        {
            var pool = PoolOf(cleaner);
            var shift = TaskAt(pool, cleaner.Slot)?.Shift;
            pool.Trip[cleaner.Slot] = EncodeCleanerTask(new CleanerTask(phase, target, shift));
        }

        private static TrekPlace Here(Cleaner cleaner)
        {
            var pool = PoolOf(cleaner);
            return new TrekPlace(pool.Level[cleaner.Slot], pool.Column[cleaner.Slot]);
        }

        private static bool IsAt(Cleaner cleaner, TrekPlace place)
        {
            var at = Here(cleaner);
            return at.Level == place.Level && at.Column == place.Column;
        }

        private static void StopTrek(Cleaner cleaner)
        {
            if (Trek.IsOnTrek(PoolOf(cleaner), cleaner.Slot)) Trek.CancelTrek(cleaner.Shared.Context, cleaner.Slot);
        }

        /// <summary>Walks to the street by a lobby end and leaves the tower there; with no way out, leaves at once.</summary>
        private static bool WalkOut(Cleaner cleaner, string phase, double target)
        {
            var context = cleaner.Shared.Context;
            var onRight = Rng.Chance(context.State.Rng, 0.5);
            foreach (var side in new[] { onRight, !onRight })
            {
                var exit = OfficeRoutine.EntrancePlace(context.State, side);
                if (exit == null) break;
                Save(cleaner, phase, target);
                if (Trek.StartTrek(context, cleaner.Slot, new TrekPlace(exit.Value.Level, exit.Value.Column), Street.StreetColumn(side))) return true;
            }
            return false;
        }

        private static void Leave(Cleaner cleaner)
        {
            StopTrek(cleaner);
            if (WalkOut(cleaner, "leaving", 0)) return;
            var pool = PoolOf(cleaner);
            People.RemovePerson(cleaner.Shared.Context.State, pool.Id[cleaner.Slot]);
        }

        private static void StartChanging(Cleaner cleaner, string phase)
        {
            Save(cleaner, phase, 0);
            var state = cleaner.Shared.Context.State;
            state.People.DueStep[cleaner.Slot] = state.Step + ChangeSteps;
        }

        /// <summary>The shift is over: walk back to the room to change, or straight out when the room is gone.</summary>
        private static void GoHome(Cleaner cleaner)
        {
            var state = cleaner.Shared.Context.State;
            var pool = state.People;
            var room = RoomOf(state, pool, cleaner.Slot);
            if (room == null || !CleanerWearsUniform(pool, cleaner.Slot))
            {
                Leave(cleaner);
                return;
            }
            StopTrek(cleaner);
            var door = DoorOf(room);
            if (IsAt(cleaner, door))
            {
                StartChanging(cleaner, "changingOut");
                return;
            }
            Save(cleaner, "returning", 0);
            if (!Trek.StartTrek(cleaner.Shared.Context, cleaner.Slot, door)) Leave(cleaner);
        }

        /// <summary>Nothing to do: wait at the room door for a while, then look again.</summary>
        private static void Idle(Cleaner cleaner)
        {
            var context = cleaner.Shared.Context;
            var pool = context.State.People;
            var room = RoomOf(context.State, pool, cleaner.Slot);
            StopTrek(cleaner);
            Save(cleaner, "idle", 0);
            pool.DueStep[cleaner.Slot] = context.State.Step + IdleSteps;
            if (room != null && !IsAt(cleaner, DoorOf(room))) Trek.StartTrek(context, cleaner.Slot, DoorOf(room));
        }

        /// <summary>JS `x - y || u - v` as a comparison, for numbers that are never NaN.</summary>
        private static int CompareThen(double first, double second)
        {
            if (first != 0) return first < 0 ? -1 : 1;
            return second < 0 ? -1 : second > 0 ? 1 : 0;
        }

        /// <summary>The venue piles with bags in them, nearest level first, then by unit number.</summary>
        private static List<Unit> PilesInOrder(TowerState state, double level)
        {
            var piles = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (unit.Venue != null && unit.Venue.Garbage > 0) piles.Add(unit);
            }
            JsArray.StableSort(piles, (a, b) => CompareThen(
                Math.Abs(a.Level - level) - Math.Abs(b.Level - level),
                Units.UnitNumber(a.Id) - Units.UnitNumber(b.Id)));
            return piles;
        }

        /// <summary>Every built cell with enough dirt to be worth the walk.</summary>
        private static List<DirtySpot> DirtySpots(TowerState state)
        {
            var found = new List<DirtySpot>();
            var rows = state.Heat?.Dirt;
            if (rows == null) return found;
            foreach (var key in rows.Keys)
            {
                var row = rows[key];
                var level = double.Parse(key, NumberStyles.Float, CultureInfo.InvariantCulture);
                var start = Levels.LevelToIndex(level) * Columns;
                for (var column = 0; column < row.Count; column++)
                {
                    var dirt = row[column];
                    if (dirt >= PeopleSchedules.CleanerMinDirt) found.Add(new DirtySpot(start + column, level, column, dirt));
                }
            }
            return found;
        }

        /// <summary>How much a cleaner of the room wants a spot: its dirt, less the farther it is from the room.</summary>
        public static double SpotScore(double dirt, double levelsAway, double columnsAway) =>
            dirt / (1 + PeopleSchedules.CleanerLevelWeight * levelsAway + PeopleSchedules.CleanerColumnWeight * columnsAway);

        /// <summary>The dirty spots best first for the cleaners of a room: dirtiest and nearest the room door.</summary>
        private static List<double> RankSpots(List<DirtySpot> spots, Unit room)
        {
            var door = DoorOf(room);
            var scored = spots.ConvertAll(spot => (spot.Code, Score: SpotScore(
                spot.Dirt,
                Math.Abs(spot.Level - door.Level),
                Math.Abs(spot.Column - door.Column))));
            JsArray.StableSort(scored, (a, b) => CompareThen(b.Score - a.Score, a.Code - b.Code));
            return scored.ConvertAll(spot => spot.Code);
        }

        private static List<double> RankedFor(SharedWork shared, Unit room)
        {
            var number = Units.UnitNumber(room.Id);
            if (!shared.Ranked.TryGetValue(number, out var ranked))
            {
                shared.Dirty ??= DirtySpots(shared.Context.State);
                ranked = RankSpots(shared.Dirty, room);
                shared.Ranked[number] = ranked;
            }
            return ranked;
        }

        private static bool IsNearHeldSpot(HashSet<double> spots, double code)
        {
            for (var gap = -SpotGap; gap <= SpotGap; gap++)
            {
                if (spots.Contains(code + gap)) return true;
            }
            return false;
        }

        /// <summary>
        /// Takes the nearest pile nobody holds, else the best spot nobody is near (dirty and close to the
        /// room), else waits.
        /// </summary>
        private static void Choose(Cleaner cleaner)
        {
            var shared = cleaner.Shared;
            var context = shared.Context;
            var state = context.State;
            StopTrek(cleaner);
            foreach (var unit in PilesInOrder(state, Here(cleaner).Level))
            {
                var number = Units.UnitNumber(unit.Id);
                if (shared.Piles.Contains(number)) continue;
                var pile = PileOf(unit);
                if (IsAt(cleaner, pile))
                {
                    shared.Piles.Add(number);
                    Save(cleaner, "toPile", number);
                    TakeBags(cleaner, number);
                    return;
                }
                if (Trek.StartTrek(context, cleaner.Slot, pile))
                {
                    shared.Piles.Add(number);
                    Save(cleaner, "toPile", number);
                    return;
                }
            }
            var room = RoomOf(state, state.People, cleaner.Slot);
            if (room == null)
            {
                Idle(cleaner);
                return;
            }
            var tries = 0;
            foreach (var code in RankedFor(shared, room))
            {
                if (IsNearHeldSpot(shared.Spots, code)) continue;
                if (tries++ >= SpotTries) break;
                var spot = SpotPlace(code);
                if (IsAt(cleaner, spot))
                {
                    StartCleaning(cleaner, code);
                    return;
                }
                if (Trek.StartTrek(context, cleaner.Slot, spot))
                {
                    shared.Spots.Add(code);
                    Save(cleaner, "toSpot", code);
                    return;
                }
            }
            Idle(cleaner);
        }

        private static void StartCleaning(Cleaner cleaner, double code)
        {
            var state = cleaner.Shared.Context.State;
            cleaner.Shared.Spots.Add(code);
            Save(cleaner, "cleaning", code);
            state.People.DueStep[cleaner.Slot] = state.Step + SpotSteps;
        }

        /// <summary>The recycling centers, nearest level to `level` first, then by unit number.</summary>
        private static List<Unit> RecyclingInOrder(TowerState state, double level)
        {
            var centers = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type == "recycling-center") centers.Add(unit);
            }
            JsArray.StableSort(centers, (a, b) => CompareThen(
                Math.Abs(a.Level - level) - Math.Abs(b.Level - level),
                Units.UnitNumber(a.Id) - Units.UnitNumber(b.Id)));
            return centers;
        }

        /// <summary>Carries the bags to the nearest recycling center it can reach, or else out to the street.</summary>
        private static bool CarryBags(Cleaner cleaner, double bags)
        {
            var context = cleaner.Shared.Context;
            foreach (var center in RecyclingInOrder(context.State, Here(cleaner).Level))
            {
                Save(cleaner, "carrying", bags);
                if (Trek.StartTrek(context, cleaner.Slot, DoorOf(center))) return true;
            }
            return WalkOut(cleaner, "carrying", bags);
        }

        /// <summary>
        /// At the pile: take as many bags as the tools allow and carry them to a recycling center, or out
        /// to the street when the tower has none.
        /// </summary>
        private static void TakeBags(Cleaner cleaner, double number)
        {
            var state = cleaner.Shared.Context.State;
            var unit = UnitOf(state, number);
            var garbage = unit?.Venue?.Garbage ?? 0;
            if (unit == null || garbage <= 0)
            {
                Choose(cleaner);
                return;
            }
            var room = RoomOf(state, state.People, cleaner.Slot);
            var bags = JsMath.Min(garbage, 1 + UpgradeLevel(room, "tools"));
            if (!CarryBags(cleaner, bags))
            {
                Idle(cleaner);
                return;
            }
            StepCopy.WritableUnit(state, unit);
            unit.Venue!.Garbage -= bags;
        }

        /// <summary>Takes dirt off the spot and, with materials, the cells beside it; true when the spot is clean.</summary>
        private static bool Clean(Cleaner cleaner, double code)
        {
            var state = cleaner.Shared.Context.State;
            var spot = SpotPlace(code);
            List<double>? row = null;
            if (state.Heat == null || !state.Heat.Dirt.TryGetValue(JsNumber.ToJsString(spot.Level), out row)) return true;
            var room = RoomOf(state, state.People, cleaner.Slot);
            var rate = CleanerRate(room);
            var reach = UpgradeLevel(room, "materials");
            for (var column = spot.Column - reach; column <= spot.Column + reach; column++)
            {
                if (column < 0 || column > Levels.LastColumn) continue;
                row[(int)column] = JsMath.Max(0, row[(int)column] - rate);
            }
            return row[(int)spot.Column] < CleanEnough;
        }

        /// <summary>A trip that found no way on ends where the cleaner stands, and the cleaner waits.</summary>
        private static bool IsStuck(Cleaner cleaner)
        {
            if (Trek.TrekPhaseAt(PoolOf(cleaner), cleaner.Slot) != "noRoute") return false;
            Idle(cleaner);
            return true;
        }

        private static void AdvanceCleaner(Cleaner cleaner)
        {
            var context = cleaner.Shared.Context;
            var state = context.State;
            var pool = state.People;
            var slot = cleaner.Slot;
            var task = TaskAt(pool, slot);
            if (task == null)
            {
                Leave(cleaner);
                return;
            }
            if (task.Shift == null)
            {
                // Saved before there were shifts: the cleaner works the shift under way.
                task = new CleanerTask(task.Phase, task.Target, ShiftAt(state.Step).Shift);
                pool.Trip[slot] = EncodeCleanerTask(task);
            }
            var onShift = IsOnShift(pool, slot, state.Step);
            var room = RoomOf(state, pool, slot);
            switch (task.Phase)
            {
                case "leaving":
                    if (!Trek.IsOnTrek(pool, slot)) People.RemovePerson(state, pool.Id[slot]);
                    return;
                case "arriving":
                    if (Trek.IsOnTrek(pool, slot)) return;
                    if (room == null || !onShift) Leave(cleaner);
                    else if (IsAt(cleaner, DoorOf(room))) StartChanging(cleaner, "changingIn");
                    else if (!Trek.StartTrek(context, slot, DoorOf(room))) Leave(cleaner);
                    return;
                case "changingIn":
                    if (state.Step < pool.DueStep[slot]) return;
                    pool.DueStep[slot] = People.NothingDue;
                    Save(cleaner, "choosing", 0);
                    if (onShift && room != null) Choose(cleaner);
                    else GoHome(cleaner);
                    return;
                case "returning":
                    if (Trek.IsOnTrek(pool, slot)) return;
                    if (room != null && IsAt(cleaner, DoorOf(room))) StartChanging(cleaner, "changingOut");
                    else Leave(cleaner);
                    return;
                case "changingOut":
                    if (state.Step < pool.DueStep[slot]) return;
                    pool.DueStep[slot] = People.NothingDue;
                    Leave(cleaner);
                    return;
            }
            if (room == null || !onShift)
            {
                // Bags already on the way are dropped at the recycling center or the street first.
                if (task.Phase == "carrying" && Trek.IsOnTrek(pool, slot)) return;
                GoHome(cleaner);
                return;
            }
            switch (task.Phase)
            {
                case "choosing":
                    Choose(cleaner);
                    return;
                case "toPile":
                    if (Trek.IsOnTrek(pool, slot))
                    {
                        IsStuck(cleaner);
                        return;
                    }
                    TakeBags(cleaner, task.Target);
                    return;
                case "carrying":
                    if (Trek.IsOnTrek(pool, slot))
                    {
                        IsStuck(cleaner);
                        return;
                    }
                    Choose(cleaner);
                    return;
                case "toSpot":
                    if (Trek.IsOnTrek(pool, slot))
                    {
                        IsStuck(cleaner);
                        return;
                    }
                    if (IsAt(cleaner, SpotPlace(task.Target))) StartCleaning(cleaner, task.Target);
                    else Choose(cleaner);
                    return;
                case "cleaning":
                    if (state.Step % Calendar.StepsPerMinute != 0) return;
                    if (Clean(cleaner, task.Target) || state.Step >= pool.DueStep[slot])
                    {
                        cleaner.Shared.Spots.Remove(task.Target);
                        pool.DueStep[slot] = People.NothingDue;
                        Choose(cleaner);
                    }
                    return;
                case "idle":
                    if (state.Step < pool.DueStep[slot]) return;
                    pool.DueStep[slot] = People.NothingDue;
                    Choose(cleaner);
                    return;
            }
        }

        private static List<int> CleanerSlots(PersonPool pool)
        {
            var slots = new List<int>();
            var kinds = pool.Kind;
            for (var slot = 0; slot < kinds.Count; slot++)
            {
                if (kinds[slot] == CleanerKind) slots.Add(slot);
            }
            return slots;
        }

        /// <summary>The piles and spots held right now by the cleaners walking to them or cleaning them.</summary>
        private static (HashSet<double> Piles, HashSet<double> Spots) HeldBy(PersonPool pool, List<int> slots)
        {
            var piles = new HashSet<double>();
            var spots = new HashSet<double>();
            foreach (var slot in slots)
            {
                var task = TaskAt(pool, slot);
                if (task?.Phase == "toPile") piles.Add(task.Target);
                if (task?.Phase == "toSpot" || task?.Phase == "cleaning") spots.Add(task!.Target);
            }
            return (piles, spots);
        }

        /// <summary>A room's crew comes in from the street in everyday clothes and walks to the room.</summary>
        private static void BringCrew(StepContext context, Unit room)
        {
            var state = context.State;
            var left = OfficeRoutine.EntrancePlace(state, false);
            var right = OfficeRoutine.EntrancePlace(state, true);
            if (left == null || right == null) return;
            var low = JsMath.Min(left.Value.Column, right.Value.Column);
            var high = JsMath.Max(left.Value.Column, right.Value.Column);
            var door = DoorOf(room);
            var size = CleanerCrewSize(room);
            for (var index = 0; index < size; index++)
            {
                var street = Street.StreetPlace(Rng.NextInt(state.Rng, low, high) * 2 > low + high);
                var id = People.AddPerson(state, new NewPerson
                {
                    Kind = "cleaner",
                    HomeUnit = Units.UnitNumber(room.Id),
                    Level = street.Level,
                    Column = street.Column,
                });
                var slot = state.People.Id.Count - 1;
                state.People.Trip[slot] = EncodeCleanerTask(new CleanerTask("arriving", 0, ShiftAt(state.Step).Shift));
                if (!Trek.StartTrek(context, slot, door)) People.RemovePerson(state, id);
            }
        }

        /// <summary>
        /// Each cleaning room sends its crew in at the start of each shift, or later in it while the room
        /// has no cleaners of that shift in the tower; then every cleaner moves on by one step. Without
        /// cleaning rooms the cleaners still in the tower are only looked at once a minute, on their way out.
        /// </summary>
        public static SimulationSystem CreateCleaningSystem() => context =>
        {
            var state = context.State;
            var rooms = RoomsOf(state);
            if (rooms.Count == 0 && state.Step % Calendar.StepsPerMinute != 0) return;
            var pool = state.People;
            var slots = CleanerSlots(pool);
            if (rooms.Count > 0 && IsCrewStartTime(state.Step))
            {
                var present = new HashSet<double>();
                foreach (var slot in slots)
                {
                    if (IsOnShift(pool, slot, state.Step)) present.Add(pool.HomeUnit[slot]);
                }
                var before = pool.Id.Count;
                foreach (var room in rooms)
                {
                    if (!present.Contains(Units.UnitNumber(room.Id))) BringCrew(context, room);
                }
                if (pool.Id.Count != before) slots = CleanerSlots(pool);
            }
            if (slots.Count == 0) return;
            var (piles, spots) = HeldBy(pool, slots);
            var shared = new SharedWork(context, piles, spots);
            // Backwards, because a cleaner who leaves the tower is removed from the pool.
            for (var index = slots.Count - 1; index >= 0; index--)
            {
                AdvanceCleaner(new Cleaner(shared, slots[index]));
            }
        };
    }
}
