using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>A maid's task, kept in the person's `trip` number.</summary>
    public sealed class MaidTask
    {
        public MaidTask(string phase, double room, double cleanings)
        {
            Phase = phase;
            Room = room;
            Cleanings = cleanings;
        }

        /// <summary>
        /// "waiting", "toRoom", "cleaning", "finished", "arriving", "changingIn", "changingOut" or "leaving".
        /// </summary>
        public string Phase { get; }
        /// <summary>Unit number of the claimed room, or 0 with no claim.</summary>
        public double Room { get; }
        /// <summary>Cleanings started today.</summary>
        public double Cleanings { get; }

        public MaidTask With(string? phase = null, double? room = null, double? cleanings = null) =>
            new MaidTask(phase ?? Phase, room ?? Room, cleanings ?? Cleanings);
    }

    /// <summary>Steps along the maid's routes to a room's door, from where she stands and from her unit's door.</summary>
    public sealed class RoomDistance
    {
        public RoomDistance(double? fromMaid, double? fromHome)
        {
            FromMaid = fromMaid;
            FromHome = fromHome;
        }

        public double? FromMaid { get; }
        public double? FromHome { get; }
    }

    /// <summary>What the Limpieza window shows for one housekeeping unit.</summary>
    public sealed class HousekeepingSummaryData
    {
        /// <summary>Maids of the unit holding a claim (hotel spec H-25).</summary>
        public double Working { get; set; }
        public double Maids { get; set; }
        /// <summary>Dirty rooms in the whole tower; infested rooms do not count.</summary>
        public double DirtyRooms { get; set; }
    }

    /// <summary>Port of housekeeping.ts.</summary>
    public static class Housekeeping
    {
        private static readonly double MaidKind = Array.IndexOf(Shared.People.PersonKinds, "maid");
        private static readonly double CleaningSteps = PeopleSchedules.CleaningMinutes * Calendar.StepsPerMinute;
        private static readonly double RetrySteps = PeopleSchedules.MaidRetryMinutes * Calendar.StepsPerMinute;
        private static readonly double AskFromStep = PeopleSchedules.CleaningStartFromMinute * Calendar.StepsPerMinute;
        private static readonly double AskBeforeStep = PeopleSchedules.CleaningStartBeforeMinute * Calendar.StepsPerMinute;
        private static readonly double AppearStep = PeopleSchedules.MaidAppearMinute * Calendar.StepsPerMinute;
        private static readonly double LeaveStep = PeopleSchedules.MaidLeaveMinute * Calendar.StepsPerMinute;

        /// <summary>
        /// What a maid is doing (hotel spec 4 and 5). Phases are stored by their index, so the first four
        /// keep the numbers they always had.
        /// </summary>
        private static readonly string[] Phases =
        {
            "waiting", "toRoom", "cleaning", "finished", "arriving", "changingIn", "changingOut", "leaving",
        };

        /// <summary>Room for the cleanings counter in a stored task: a maid fits far fewer starts than this in a shift.</summary>
        private const double CleaningsRange = 48;

        /// <summary>True while the maid wears her uniform: from the end of changing in to the end of changing out.</summary>
        public static bool MaidWearsUniform(MaidTask? task)
        {
            if (task == null) return false;
            return task.Phase == "waiting" ||
                task.Phase == "toRoom" ||
                task.Phase == "cleaning" ||
                task.Phase == "finished" ||
                task.Phase == "changingOut";
        }

        /// <summary>Packs the task into a positive integer, so a maid's trip is never NO_TRIP.</summary>
        public static double EncodeMaidTask(MaidTask task)
        {
            var packed = task.Room * CleaningsRange + task.Cleanings;
            return packed * Phases.Length + Array.IndexOf(Phases, task.Phase) + 1;
        }

        public static MaidTask? DecodeMaidTask(double trip)
        {
            if (trip == People.NoTrip) return null;
            var index = (trip - 1) % Phases.Length;
            if (double.IsNaN(index) || index < 0 || index != Math.Floor(index)) return null;
            var packed = Math.Floor((trip - 1) / Phases.Length);
            return new MaidTask(Phases[(int)index], Math.Floor(packed / CleaningsRange), packed % CleaningsRange);
        }

        public static bool IsMaid(PersonPool pool, int slot) => pool.Kind[slot] == MaidKind;

        public static MaidTask? MaidTaskAt(PersonPool pool, int slot)
        {
            if (!IsMaid(pool, slot)) return null;
            return DecodeMaidTask(pool.Trip[slot]);
        }

        private static bool HoldsClaim(MaidTask? task) => task != null && (task.Phase == "toRoom" || task.Phase == "cleaning");

        /// <summary>The door of a unit: the column in the middle of its footprint (routing 3).</summary>
        public static TrekPlace DoorOf(Unit unit) =>
            new TrekPlace(unit.Level, unit.X + Math.Floor(Balance.UnitCatalog[unit.Type].Width / 2));

        private static bool IsRoom(Unit? unit) => unit != null && Units.IsHotelRoomType(unit.Type) && unit.Hotel != null;

        private static Unit? UnitOf(TowerState state, double number) =>
            state.Units.TryGetValue("u" + JsNumber.ToJsString(number), out var unit) ? unit : null;

        private static Unit? RoomOf(TowerState state, double roomNumber)
        {
            var unit = UnitOf(state, roomNumber);
            return IsRoom(unit) ? unit : null;
        }

        private static double StepOfDay(double step) => step % Clock.StepsPerDay;

        private static bool IsAskingWindow(double step)
        {
            var time = StepOfDay(step);
            return time >= AskFromStep && time < AskBeforeStep;
        }

        /// <summary>The shift is over from the leave minute until the next morning's arrival.</summary>
        private static bool IsShiftOver(double step)
        {
            var time = StepOfDay(step);
            return time >= LeaveStep || time < AppearStep;
        }

        /// <summary>Every retry minute while the window is open (hotel spec 4.1).</summary>
        private static bool IsRetryStep(double step) =>
            IsAskingWindow(step) && (StepOfDay(step) - AskFromStep) % RetrySteps == 0;

        private static bool IsAt(PersonPool pool, int slot, TrekPlace place) =>
            pool.Level[slot] == place.Level && pool.Column[slot] == place.Column;

        private static bool IsHeadingTo(PersonPool pool, int slot, TrekPlace place) =>
            Trek.IsOnTrek(pool, slot) && pool.TrekLevel[slot] == place.Level && pool.TrekColumn[slot] == place.Column;

        /// <summary>Rooms claimed by any maid; the claim lives only on the maid, so it ends when she leaves.</summary>
        private static HashSet<double> ClaimedRooms(PersonPool pool)
        {
            var claimed = new HashSet<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var task = MaidTaskAt(pool, slot);
                if (HoldsClaim(task)) claimed.Add(task!.Room);
            }
            return claimed;
        }

        private static double OrderOf(double? steps) => steps ?? double.PositiveInfinity;

        private sealed class Candidate
        {
            public Candidate(Unit room, double fromMaid, double fromHome, double id)
            {
                Room = room;
                FromMaid = fromMaid;
                FromHome = fromHome;
                Id = id;
            }

            public Unit Room { get; }
            public double FromMaid { get; }
            public double FromHome { get; }
            public double Id { get; }
        }

        /// <summary>
        /// Dirty rooms nobody has claimed, in the order a maid tries them (hotel spec 4.2): the room
        /// nearest to where she stands first, and among rooms as near as that, the one nearest to her
        /// housekeeping unit. A room with no route comes last. Ties go to the lower unit id.
        /// </summary>
        public static List<Unit> RoomsInPickOrder(TowerState state, ISet<double> claimed, Func<Unit, RoomDistance> distanceTo)
        {
            var candidates = new List<Candidate>();
            foreach (var unit in state.Units.Values)
            {
                if (!IsRoom(unit) || unit.Hotel!.State != "dirty") continue;
                var id = Units.UnitNumber(unit.Id);
                if (claimed.Contains(id)) continue;
                var distance = distanceTo(unit);
                candidates.Add(new Candidate(unit, OrderOf(distance.FromMaid), OrderOf(distance.FromHome), id));
            }
            JsArray.StableSort(candidates, (a, b) =>
            {
                if (a.FromMaid != b.FromMaid) return a.FromMaid < b.FromMaid ? -1 : 1;
                if (a.FromHome != b.FromHome) return a.FromHome < b.FromHome ? -1 : 1;
                return a.Id.CompareTo(b.Id);
            });
            return candidates.ConvertAll(candidate => candidate.Room);
        }

        private sealed class Maid
        {
            public Maid(StepContext context, int slot, HashSet<double> claimed)
            {
                Context = context;
                Slot = slot;
                Claimed = claimed;
            }

            public StepContext Context { get; }
            public int Slot { get; }
            public HashSet<double> Claimed { get; }
        }

        private static void Save(Maid maid, MaidTask task) => maid.Context.State.People.Trip[maid.Slot] = EncodeMaidTask(task);

        private static void StopTrek(Maid maid)
        {
            if (Trek.IsOnTrek(maid.Context.State.People, maid.Slot)) Trek.CancelTrek(maid.Context, maid.Slot);
        }

        /// <summary>Walks back to her unit, or stays there; a maid with no route back stays where she is.</summary>
        private static void GoBack(Maid maid, MaidTask task)
        {
            var state = maid.Context.State;
            var pool = state.People;
            Save(maid, task);
            pool.DueStep[maid.Slot] = People.NothingDue;
            var unit = UnitOf(state, pool.HomeUnit[maid.Slot]);
            if (unit == null) return;
            var door = DoorOf(unit);
            if (IsHeadingTo(pool, maid.Slot, door)) return;
            StopTrek(maid);
            if (!IsAt(pool, maid.Slot, door)) Trek.StartTrek(maid.Context, maid.Slot, door);
        }

        /// <summary>
        /// Steps from the door of the maid's housekeeping unit to a room, remembered for the step it is
        /// asked in. TS keeps one module-wide memo keyed by the step; this one is kept per tower, which
        /// gives the same answers for a tower stepped one step at a time.
        /// </summary>
        private sealed class DistanceMemo
        {
            public double Step { get; set; } = -1;
            public Dictionary<string, double?> Distances { get; } = new Dictionary<string, double?>(StringComparer.Ordinal);
        }

        private static readonly ConditionalWeakTable<TowerState, DistanceMemo> DistanceMemos = new ConditionalWeakTable<TowerState, DistanceMemo>();

        private static double? StepsFromHome(Maid maid, Unit room)
        {
            var context = maid.Context;
            var home = HomeOf(maid);
            if (home == null) return null;
            var memo = DistanceMemos.GetValue(context.State, _ => new DistanceMemo());
            if (memo.Step != context.State.Step)
            {
                memo.Distances.Clear();
                memo.Step = context.State.Step;
            }
            var key = home.Id + ">" + room.Id;
            if (!memo.Distances.TryGetValue(key, out var steps))
            {
                steps = Trek.PlannedTripSteps(context, DoorOf(home), DoorOf(room), UserClasses.Maid);
                memo.Distances[key] = steps;
            }
            return steps;
        }

        /// <summary>Hotel spec 4.1 and 4.2: claims the first reachable room, or goes back to her unit.</summary>
        private static void Ask(Maid maid, double cleanings)
        {
            var state = maid.Context.State;
            if (!IsAskingWindow(state.Step))
            {
                GoBack(maid, new MaidTask("waiting", 0, cleanings));
                return;
            }
            var pool = state.People;
            var here = new TrekPlace(pool.Level[maid.Slot], pool.Column[maid.Slot]);
            var rooms = RoomsInPickOrder(state, maid.Claimed, room => new RoomDistance(
                Trek.PlannedTripSteps(maid.Context, here, DoorOf(room), UserClasses.Maid),
                StepsFromHome(maid, room)));
            if (rooms.Count > 0) StopTrek(maid);
            foreach (var room in rooms)
            {
                if (!Trek.StartTrek(maid.Context, maid.Slot, DoorOf(room))) continue;
                var roomNumber = Units.UnitNumber(room.Id);
                maid.Claimed.Add(roomNumber);
                Save(maid, new MaidTask("toRoom", roomNumber, cleanings));
                if (!Trek.IsOnTrek(state.People, maid.Slot)) ReachRoom(maid, room, cleanings);
                return;
            }
            GoBack(maid, new MaidTask("waiting", 0, cleanings));
        }

        private static void DropClaim(Maid maid, MaidTask task) => maid.Claimed.Remove(task.Room);

        /// <summary>Hotel spec 5: starts the cleaning before 17:00, otherwise releases the claim and goes back.</summary>
        private static void ReachRoom(Maid maid, Unit room, double cleanings)
        {
            var state = maid.Context.State;
            var roomNumber = Units.UnitNumber(room.Id);
            if (StepOfDay(state.Step) >= AskBeforeStep)
            {
                maid.Claimed.Remove(roomNumber);
                GoBack(maid, new MaidTask("waiting", 0, cleanings));
                return;
            }
            Save(maid, new MaidTask("cleaning", roomNumber, cleanings + 1));
            state.People.DueStep[maid.Slot] = state.Step + CleaningSteps;
        }

        private static void AdvanceToRoom(Maid maid, MaidTask task)
        {
            var pool = maid.Context.State.People;
            var room = RoomOf(maid.Context.State, task.Room);
            if (room == null || room.Hotel!.State != "dirty")
            {
                DropClaim(maid, task);
                Ask(maid, task.Cleanings);
                return;
            }
            if (IsShiftOver(maid.Context.State.Step))
            {
                DropClaim(maid, task);
                GoBack(maid, new MaidTask("waiting", 0, task.Cleanings));
                return;
            }
            if (Trek.TrekPhaseAt(pool, maid.Slot) == "noRoute")
            {
                DropClaim(maid, task);
                StopTrek(maid);
                Ask(maid, task.Cleanings);
                return;
            }
            if (Trek.IsOnTrek(pool, maid.Slot)) return;
            if (!IsAt(pool, maid.Slot, DoorOf(room)))
            {
                DropClaim(maid, task);
                Ask(maid, task.Cleanings);
                return;
            }
            ReachRoom(maid, room, task.Cleanings);
        }

        private static void AdvanceCleaning(Maid maid, MaidTask task)
        {
            var state = maid.Context.State;
            var room = RoomOf(state, task.Room);
            if (room == null || room.Hotel!.State != "dirty")
            {
                DropClaim(maid, task);
                Ask(maid, task.Cleanings);
                return;
            }
            if (state.Step < state.People.DueStep[maid.Slot]) return;
            Hotel.FinishCleaning(maid.Context, room.Id);
            DropClaim(maid, task);
            Ask(maid, task.Cleanings);
        }

        /// <summary>The housekeeping unit of the maid, or null when it is gone.</summary>
        private static Unit? HomeOf(Maid maid)
        {
            var state = maid.Context.State;
            return UnitOf(state, state.People.HomeUnit[maid.Slot]);
        }

        private static void StartChanging(Maid maid, string phase, MaidTask task)
        {
            var pool = maid.Context.State.People;
            Save(maid, task.With(phase: phase));
            pool.DueStep[maid.Slot] = maid.Context.State.Step + PeopleSchedules.ChangeClothesSteps;
        }

        private static void RemoveMaid(Maid maid)
        {
            var state = maid.Context.State;
            People.RemovePerson(state, state.People.Id[maid.Slot]);
        }

        /// <summary>She is out of uniform and walks to the nearest lobby end and on to the map edge, then home.</summary>
        private static void StartLeaving(Maid maid, MaidTask task)
        {
            var state = maid.Context.State;
            var pool = state.People;
            var near = Street.NearestStreetColumn(pool.Column[maid.Slot]) != 0;
            Save(maid, task.With(phase: "leaving", room: 0));
            pool.DueStep[maid.Slot] = People.NothingDue;
            foreach (var onRight in new[] { near, !near })
            {
                var exit = OfficeRoutine.EntrancePlace(state, onRight);
                if (exit != null && Trek.StartTrek(maid.Context, maid.Slot, new TrekPlace(exit.Value.Level, exit.Value.Column), Street.StreetColumn(onRight))) return;
            }
            // No way out of the tower: she is let go where she stands.
            RemoveMaid(maid);
        }

        /// <summary>The shift is over and she is waiting at her door: she changes back before walking out.</summary>
        private static void EndShift(Maid maid, MaidTask task)
        {
            var pool = maid.Context.State.People;
            var unit = HomeOf(maid);
            if (unit == null)
            {
                StartLeaving(maid, task);
                return;
            }
            var door = DoorOf(unit);
            if (IsAt(pool, maid.Slot, door) && !Trek.IsOnTrek(pool, maid.Slot))
            {
                StartChanging(maid, "changingOut", task);
                return;
            }
            if (!IsHeadingTo(pool, maid.Slot, door)) GoBack(maid, task.With(phase: "waiting", room: 0));
        }

        /// <summary>She has walked in from the street and stands at her door, or her walk failed.</summary>
        private static void AdvanceArriving(Maid maid, MaidTask task)
        {
            var pool = maid.Context.State.People;
            var unit = HomeOf(maid);
            if (unit == null)
            {
                RemoveMaid(maid);
                return;
            }
            if (Trek.IsOnTrek(pool, maid.Slot)) return;
            var door = DoorOf(unit);
            if (IsAt(pool, maid.Slot, door))
            {
                StartChanging(maid, "changingIn", task);
                return;
            }
            if (!Trek.StartTrek(maid.Context, maid.Slot, door)) RemoveMaid(maid);
        }

        private static void AdvanceMaid(Maid maid)
        {
            var task = MaidTaskAt(maid.Context.State.People, maid.Slot);
            if (task == null) return;
            var state = maid.Context.State;
            var pool = state.People;
            switch (task.Phase)
            {
                case "arriving":
                    AdvanceArriving(maid, task);
                    return;
                case "changingIn":
                    if (state.Step >= pool.DueStep[maid.Slot]) Ask(maid, task.Cleanings);
                    return;
                case "changingOut":
                    if (state.Step >= pool.DueStep[maid.Slot]) StartLeaving(maid, task);
                    return;
                case "leaving":
                    if (!Trek.IsOnTrek(pool, maid.Slot)) RemoveMaid(maid);
                    return;
                case "toRoom":
                    AdvanceToRoom(maid, task);
                    return;
                case "cleaning":
                    AdvanceCleaning(maid, task);
                    return;
                case "waiting":
                    if (IsShiftOver(state.Step)) EndShift(maid, task);
                    else if (IsRetryStep(state.Step)) Ask(maid, task.Cleanings);
                    return;
                case "finished":
                    if (IsShiftOver(state.Step)) EndShift(maid, task);
                    // Saved with the old daily limit: she goes back to work until the end of the shift.
                    else if (IsRetryStep(state.Step)) Ask(maid, task.Cleanings);
                    return;
            }
        }

        /// <summary>
        /// Moves every maid on by one step in increasing person id, after the trek system has moved her,
        /// so a maid with a lower id claims first (hotel spec 4.1). Maids exist from the morning arrival
        /// until they have walked out after the shift.
        /// </summary>
        public static SimulationSystem CreateMaidSystem() => context =>
        {
            var pool = context.State.People;
            HashSet<double>? claimed = null;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!IsMaid(pool, slot)) continue;
                claimed ??= ClaimedRooms(pool);
                var id = pool.Id[slot];
                AdvanceMaid(new Maid(context, slot, claimed));
                // A maid who walked out removed herself, which moved the next person into her slot.
                if (slot >= pool.Id.Count || pool.Id[slot] != id) slot -= 1;
            }
        };

        private static List<Unit> HousekeepingUnits(TowerState state)
        {
            var units = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type == "housekeeping") units.Add(unit);
            }
            JsArray.StableSort(units, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            return units;
        }

        private static double MaidsPerUnit => Balance.UnitCatalog["housekeeping"].Capacity?.People ?? 0;

        /// <summary>
        /// At the arrival minute the maids of every housekeeping unit come in from the street: each one
        /// appears at a map edge in civilian clothes and walks to the door of her unit.
        /// </summary>
        private static void BringMaids(StepContext context)
        {
            var state = context.State;
            var pool = state.People;
            // Anyone left from an earlier day, or from a save made before the shift changed, goes first.
            for (var slot = pool.Id.Count - 1; slot >= 0; slot--)
            {
                if (IsMaid(pool, slot)) People.RemovePerson(state, pool.Id[slot]);
            }
            var count = MaidsPerUnit;
            foreach (var unit in HousekeepingUnits(state))
            {
                var door = DoorOf(unit);
                for (var index = 0; index < count; index++)
                {
                    var onRight = Rng.Chance(state.Rng, 0.5);
                    var street = Street.StreetPlace(onRight);
                    People.AddPerson(state, new NewPerson
                    {
                        Kind = "maid",
                        HomeUnit = Units.UnitNumber(unit.Id),
                        Level = street.Level,
                        Column = street.Column,
                    });
                    var slot = state.People.Id.Count - 1;
                    state.People.Trip[slot] = EncodeMaidTask(new MaidTask("arriving", 0, 0));
                    if (Trek.StartTrek(context, slot, door)) continue;
                    // No route in from the street (no lobby): she starts in her room instead.
                    state.People.Level[slot] = door.Level;
                    state.People.Column[slot] = door.Column;
                }
            }
        }

        public static readonly ScheduledHook MaidArrivalHook = new ScheduledHook(
            "maid-arrival",
            HookSchedule.EveryDay(Math.Floor(PeopleSchedules.MaidAppearMinute / 60), PeopleSchedules.MaidAppearMinute % 60),
            (context, _) => BringMaids(context));

        /// <summary>What the Limpieza window shows for one housekeeping unit.</summary>
        public static HousekeepingSummaryData HousekeepingSummary(TowerState state, string unitId)
        {
            var homeUnit = Units.UnitNumber(unitId);
            var pool = state.People;
            double working = 0;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.HomeUnit[slot] == homeUnit && HoldsClaim(MaidTaskAt(pool, slot))) working += 1;
            }
            double dirtyRooms = 0;
            foreach (var unit in state.Units.Values)
            {
                if (IsRoom(unit) && unit.Hotel!.State == "dirty") dirtyRooms += 1;
            }
            return new HousekeepingSummaryData { Working = working, Maids = MaidsPerUnit, DirtyRooms = dirtyRooms };
        }
    }
}
