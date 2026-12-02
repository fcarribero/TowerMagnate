using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of housekeeping.test.ts. The C# step changes the state in place, so a run that TS starts
    /// twice from the same state starts here from a clone.
    /// </summary>
    public class HousekeepingTests
    {
        private static double At(double day, double hour, double minute = 0, double second = 0) =>
            day * Clock.StepsPerDay + (hour * 60 + minute) * Calendar.StepsPerMinute + second / 10;

        private sealed class RoomPlan
        {
            public RoomPlan(string name, string type, double level, double x)
            {
                Name = name;
                Type = type;
                Level = level;
                X = x;
            }

            public string Name { get; }
            public string Type { get; }
            public double Level { get; }
            public double X { get; }
        }

        private sealed class HotelTower
        {
            public HotelTower(TowerState state, Dictionary<string, string> rooms, List<string> units)
            {
                State = state;
                Rooms = rooms;
                Units = units;
            }

            public TowerState State { get; }
            public Dictionary<string, string> Rooms { get; }
            public List<string> Units { get; }
        }

        /// <summary>Hotel spec 9.1: housekeeping H1 on level 10 at x = 100 and stairs s1 from 10 to 11 at x = 120.</summary>
        private static readonly RoomPlan[] ExampleRooms =
        {
            new RoomPlan("r1", "single-room", 11, 100),
            new RoomPlan("r2", "single-room", 11, 104),
            new RoomPlan("r3", "double-room", 11, 108),
            new RoomPlan("r4", "single-room", 11, 130),
            new RoomPlan("r5", "single-room", 10, 140),
        };

        private static PlannedFlight ExampleStairs() => new PlannedFlight { Type = "stairs", X = 120, Level = 10 };

        private static HotelTower MakeHotelTower(
            IReadOnlyList<RoomPlan> rooms,
            List<PlannedFlight>? flights = null,
            List<PlannedShaft>? shafts = null,
            (double Level, double X)[]? housekeeping = null)
        {
            var units = housekeeping ?? new[] { (10.0, 100.0) };
            var plan = TowerBuilder.PlainTowerPlan(16, 0, 299);
            foreach (var (level, x) in units) plan.Units.Add(new PlannedUnit { Type = "housekeeping", Level = level, X = x });
            foreach (var room in rooms) plan.Units.Add(new PlannedUnit { Type = room.Type, Level = room.Level, X = room.X });
            plan.Flights = flights ?? new List<PlannedFlight> { ExampleStairs() };
            plan.Shafts = shafts ?? new List<PlannedShaft>();
            var built = TowerBuilder.BuildTower(plan);
            var ids = new Dictionary<string, string>();
            for (var index = 0; index < rooms.Count; index++) ids[rooms[index].Name] = built.UnitIds[units.Length + index];
            return new HotelTower(built.State, ids, built.UnitIds.Take(units.Length).ToList());
        }

        private static void SetRoom(TowerState state, string id, string roomState)
        {
            var hotel = state.Units[id].Hotel ?? throw new InvalidOperationException(id + " is not a room");
            hotel.State = roomState;
            hotel.RollDue = false;
            hotel.StayEndStep = roomState == "occupied" ? At(30, 10) : (double?)null;
        }

        private static StepResult RunUntil(TowerState state, double target) =>
            Step.Run(state, Array.Empty<QueuedCommand>(), (int)(target - state.Step));

        private static double? CleanedAt(IEnumerable<EngineEvent> events, string id) =>
            events.OfType<RoomStateChangedEvent>().FirstOrDefault(e => e.UnitId == id && e.State == "clean")?.Step;

        private static List<MaidTask> MaidTasks(TowerState state)
        {
            var tasks = new List<MaidTask>();
            for (var slot = 0; slot < state.People.Id.Count; slot++)
            {
                var task = Housekeeping.MaidTaskAt(state.People, slot);
                if (task != null) tasks.Add(task);
            }
            return tasks;
        }

        private static int MaidCount(TowerState state) => MaidTasks(state).Count;

        private static double RoomNumber(string id) => double.Parse(id.Substring(1), System.Globalization.CultureInfo.InvariantCulture);

        private static void AssertTask(MaidTask? task, string phase, double room, double cleanings)
        {
            Assert.NotNull(task);
            Assert.Equal((phase, room, cleanings), (task!.Phase, task.Room, task.Cleanings));
        }

        [Fact(DisplayName = "round-trips every phase and is never zero")]
        public void RoundTrips()
        {
            var tasks = new List<MaidTask>
            {
                new MaidTask("waiting", 0, 0),
                new MaidTask("toRoom", 346, 7),
                new MaidTask("cleaning", 12, 8),
                new MaidTask("finished", 0, 8),
            };
            tasks.AddRange(new[] { "arriving", "changingIn", "changingOut", "leaving" }.Select(phase => new MaidTask(phase, 0, 3)));
            foreach (var task in tasks)
            {
                Assert.True(Housekeeping.EncodeMaidTask(task) > 0);
                AssertTask(Housekeeping.DecodeMaidTask(Housekeeping.EncodeMaidTask(task)), task.Phase, task.Room, task.Cleanings);
            }
            Assert.Null(Housekeeping.DecodeMaidTask(0));
        }

        [Fact(DisplayName = "starts 6 maids per unit at 06:00 at their door when no route leads in from the street")]
        public void StartsAtDoor()
        {
            var tower = MakeHotelTower(Array.Empty<RoomPlan>(), housekeeping: new[] { (10.0, 100.0), (12.0, 0.0) });
            var before = RunUntil(tower.State, At(0, 5, 59, 50)).State;
            Assert.Equal(0, MaidCount(before));
            var appeared = RunUntil(before, At(0, 6)).State;
            Assert.Equal(12, MaidCount(appeared));
            for (var slot = 0; slot < 6; slot++)
            {
                Assert.Equal(10, appeared.People.Level[slot]);
                Assert.Equal(107, appeared.People.Column[slot]);
            }
            Assert.Equal(12, appeared.People.Level[6]);
            Assert.Equal(7, appeared.People.Column[6]);
            var summary = Housekeeping.HousekeepingSummary(appeared, tower.Units[0]);
            Assert.Equal((0.0, 6.0, 0.0), (summary.Working, summary.Maids, summary.DirtyRooms));
            var afternoon = RunUntil(appeared, At(0, 17, 30)).State;
            Assert.Equal(0, MaidCount(afternoon));
        }

        [Fact(DisplayName = "does not count maids in population and records no stress")]
        public void NoPopulationNoStress()
        {
            var tower = MakeHotelTower(ExampleRooms);
            SetRoom(tower.State, tower.Rooms["r4"], "dirty");
            var run = RunUntil(tower.State, At(0, 10, 5));
            Assert.Equal(0, Population.PopulationOf(run.State).Total);
            Assert.All(run.State.People.Stress, stress => Assert.Equal(0, stress));
            Assert.Equal(0, run.State.TripLedger.Count);
        }

        /// <summary>m2 and m3 get off the stairs at their right end, closer to their rooms than the old x + 4 stop (5 steps for r2, 3 for r4).</summary>
        private static readonly double R2Cleaned = At(0, 10, 37, 50) + 1 - 4;

        private static HotelTower Morning()
        {
            var tower = MakeHotelTower(ExampleRooms);
            SetRoom(tower.State, tower.Rooms["r1"], "occupied");
            SetRoom(tower.State, tower.Rooms["r3"], "occupied");
            foreach (var name in new[] { "r2", "r4", "r5" })
            {
                var hotel = tower.State.Units[tower.Rooms[name]].Hotel!;
                hotel.State = "occupied";
                hotel.StayEndStep = At(0, 10);
            }
            return tower;
        }

        [Fact(DisplayName = "sends m1 to r5, m2 to r4 and m3 to r2, nearest to the housekeeping unit first, and leaves m4 to m6 idle")]
        public void MorningClaims()
        {
            var tower = Morning();
            var run = RunUntil(tower.State, At(0, 10, 1));
            var tasks = MaidTasks(run.State);
            Assert.Equal(new[] { RoomNumber(tower.Rooms["r5"]), RoomNumber(tower.Rooms["r4"]), RoomNumber(tower.Rooms["r2"]), 0, 0, 0 }, tasks.Select(task => task.Room));
            Assert.All(tasks.Take(3), task => Assert.Equal("toRoom", task.Phase));
        }

        [Fact(DisplayName = "starts each cleaning on arrival and makes the room clean 30 minutes later")]
        public void CleansIn30Minutes()
        {
            var tower = Morning();
            var run = RunUntil(tower.State, At(0, 11));
            Assert.Equal(At(0, 10, 35, 50), CleanedAt(run.Events, tower.Rooms["r5"]));
            Assert.Equal(R2Cleaned, CleanedAt(run.Events, tower.Rooms["r2"]));
            Assert.Equal(At(0, 10, 36, 10) + 2 - 4, CleanedAt(run.Events, tower.Rooms["r4"]));
            foreach (var name in new[] { "r2", "r4", "r5" }) Assert.Equal(0, run.State.Units[tower.Rooms[name]].Hotel?.DirtyChecks);
            var tasks = MaidTasks(run.State);
            Assert.Equal(new double[] { 1, 1, 1, 0, 0, 0 }, tasks.Select(task => task.Cleanings));
            Assert.All(tasks, task => Assert.Equal("waiting", task.Phase));
        }

        [Fact(DisplayName = "cleans r5 at 10:05:50 arrival: the maid stands at its door while cleaning")]
        public void StandsAtDoorWhileCleaning()
        {
            var tower = Morning();
            var run = RunUntil(tower.State, At(0, 10, 5, 50));
            Assert.Equal(10, run.State.People.Level[0]);
            Assert.Equal(142, run.State.People.Column[0]);
            var first = MaidTasks(run.State)[0];
            Assert.Equal(("cleaning", 1.0), (first.Phase, first.Cleanings));
            Assert.Equal("dirty", run.State.Units[tower.Rooms["r5"]].Hotel?.State);
            var summary = Housekeeping.HousekeepingSummary(run.State, tower.Units[0]);
            Assert.Equal((3.0, 6.0, 3.0), (summary.Working, summary.Maids, summary.DirtyRooms));
        }

        [Fact(DisplayName = "gives the same result after a save and restore in the middle of a cleaning")]
        public void SaveRestoreMidCleaning()
        {
            var tower = Morning();
            var straight = RunUntil(tower.State.Clone(), At(0, 11));
            var half = RunUntil(tower.State, At(0, 10, 20));
            var restored = Serialization.DeserializeState(Serialization.SerializeState(half.State));
            var resumed = RunUntil(restored, At(0, 11));
            Assert.Equal(R2Cleaned, CleanedAt(resumed.Events, tower.Rooms["r2"]));
            Assert.Equal(Serialization.SerializeState(straight.State), Serialization.SerializeState(resumed.State));
        }

        [Fact(DisplayName = "gives the same result after a save and restore at 12:00 with maids mid-cleaning")]
        public void SaveRestoreAtNoon()
        {
            var tower = MakeHotelTower(ExampleRooms);
            var before = RunUntil(tower.State, At(0, 11, 29));
            foreach (var id in tower.Rooms.Values) SetRoom(before.State, id, "dirty");
            var straight = RunUntil(Serialization.DeserializeState(Serialization.SerializeState(before.State)), At(0, 13, 30));
            var noon = RunUntil(before.State, At(0, 12));
            Assert.Contains(MaidTasks(noon.State), task => task.Phase == "cleaning");
            var resumed = RunUntil(Serialization.DeserializeState(Serialization.SerializeState(noon.State)), At(0, 13, 30));
            Assert.Equal(Serialization.SerializeState(straight.State), Serialization.SerializeState(resumed.State));
        }

        [Fact(DisplayName = "never offers a room 5 stair floors away, and a service elevator makes it reachable")]
        public void FarRoomNeedsServiceElevator()
        {
            var rooms = new[] { new RoomPlan("r6", "single-room", 15, 200) };
            List<PlannedFlight> Flights() => new[] { 10.0, 11, 12, 13, 14 }
                .Select(level => new PlannedFlight { Type = "stairs", X = level % 2 == 0 ? 120 : 130, Level = level }).ToList();
            var far = MakeHotelTower(rooms, Flights());
            SetRoom(far.State, far.Rooms["r6"], "dirty");
            var farRun = RunUntil(far.State, At(0, 16));
            Assert.Equal("dirty", farRun.State.Units[far.Rooms["r6"]].Hotel?.State);
            Assert.All(MaidTasks(farRun.State), task => Assert.Equal(0, task.Cleanings));

            var served = MakeHotelTower(rooms, Flights(), new List<PlannedShaft> { new PlannedShaft { Type = "service", X = 150, Bottom = 10, Top = 15 } });
            SetRoom(served.State, served.Rooms["r6"], "dirty");
            var servedRun = RunUntil(served.State, At(0, 12));
            Assert.Equal("clean", servedRun.State.Units[served.Rooms["r6"]].Hotel?.State);
        }

        [Fact(DisplayName = "rides a passenger elevator when the tower has no service elevator")]
        public void RidesPassengerElevator()
        {
            var rooms = new[] { new RoomPlan("r6", "single-room", 15, 200) };
            var tower = MakeHotelTower(rooms, new List<PlannedFlight>(), new List<PlannedShaft> { new PlannedShaft { Type = "standard", X = 150, Bottom = 10, Top = 15 } });
            SetRoom(tower.State, tower.Rooms["r6"], "dirty");
            var run = RunUntil(tower.State, At(0, 16));
            Assert.Equal("clean", run.State.Units[tower.Rooms["r6"]].Hotel?.State);
        }

        [Fact(DisplayName = "asks again at once when the claimed room is demolished")]
        public void AsksAgainOnDemolish()
        {
            var tower = MakeHotelTower(ExampleRooms);
            SetRoom(tower.State, tower.Rooms["r5"], "dirty");
            var claimed = RunUntil(tower.State, At(0, 6, 1));
            Assert.Equal(RoomNumber(tower.Rooms["r5"]), MaidTasks(claimed.State)[0].Room);
            SetRoom(claimed.State, tower.Rooms["r4"], "dirty");
            var demolished = Step.Run(claimed.State, new[]
            {
                new QueuedCommand { Id = "c1", Command = new DemolishCommand { Target = new DemolishUnit { Id = tower.Rooms["r5"] } } },
            }, 1);
            Assert.True(demolished.Results[0].Ok);
            var tasks = MaidTasks(demolished.State);
            AssertTask(tasks[0], "toRoom", RoomNumber(tower.Rooms["r4"]), 0);
            Assert.All(tasks.Skip(1), task => Assert.Equal("waiting", task.Phase));
        }

        [Fact(DisplayName = "removes the maids of a demolished unit and leaves their room dirty")]
        public void RemovesMaidsOfDemolishedUnit()
        {
            var tower = MakeHotelTower(ExampleRooms);
            SetRoom(tower.State, tower.Rooms["r5"], "dirty");
            var claimed = RunUntil(tower.State, At(0, 6, 1)).State;
            People.RemovePeopleOfUnit(claimed, tower.Units[0]);
            var later = RunUntil(claimed, At(0, 7));
            Assert.Equal("dirty", later.State.Units[tower.Rooms["r5"]].Hotel?.State);
            Assert.Equal(0, MaidCount(later.State));
        }

        [Fact(DisplayName = "sends the first maid to the room with the shortest walk, not the one on her own floor")]
        public void ShortestWalkFirst()
        {
            var rooms = new[]
            {
                new RoomPlan("sameFloorFar", "single-room", 10, 220),
                new RoomPlan("upstairsNear", "single-room", 11, 124),
            };
            var tower = MakeHotelTower(rooms, new List<PlannedFlight> { new PlannedFlight { Type = "stairs", X = 120, Level = 10 } }, housekeeping: new[] { (10.0, 100.0) });
            foreach (var id in tower.Rooms.Values) SetRoom(tower.State, id, "dirty");
            var run = RunUntil(tower.State, At(0, 6, 31));
            var tasks = MaidTasks(run.State);
            Assert.Equal(RoomNumber(tower.Rooms["upstairsNear"]), tasks[0].Room);
            Assert.Equal(RoomNumber(tower.Rooms["sameFloorFar"]), tasks[1].Room);
        }

        private static HotelTower DirtyRooms()
        {
            var rooms = new[]
            {
                new RoomPlan("a", "single-room", 10, 140),
                new RoomPlan("b", "single-room", 10, 160),
                new RoomPlan("c", "single-room", 10, 180),
            };
            var tower = MakeHotelTower(rooms);
            foreach (var id in tower.Rooms.Values) SetRoom(tower.State, id, "dirty");
            return tower;
        }

        [Fact(DisplayName = "takes the room nearest to where the maid stands before the one nearest to her unit")]
        public void NearestToMaidFirst()
        {
            var tower = DirtyRooms();
            var ids = tower.Rooms;
            // The maid stands by c, at the far end; a is the nearest to the housekeeping unit.
            var fromMaid = new Dictionary<string, double> { [ids["a"]] = 40, [ids["b"]] = 20, [ids["c"]] = 2 };
            var fromHome = new Dictionary<string, double> { [ids["a"]] = 40, [ids["b"]] = 60, [ids["c"]] = 80 };
            var order = Housekeeping.RoomsInPickOrder(tower.State, new HashSet<double>(), room =>
                new RoomDistance(fromMaid.TryGetValue(room.Id, out var maid) ? maid : (double?)null, fromHome.TryGetValue(room.Id, out var home) ? home : (double?)null));
            Assert.Equal(new[] { ids["c"], ids["b"], ids["a"] }, order.Select(room => room.Id));
        }

        [Fact(DisplayName = "breaks a tie in distance from the maid by distance from her unit, then by unit id")]
        public void TieBreaks()
        {
            var tower = DirtyRooms();
            var ids = tower.Rooms;
            var fromHome = new Dictionary<string, double> { [ids["a"]] = 50, [ids["b"]] = 30, [ids["c"]] = 50 };
            var order = Housekeeping.RoomsInPickOrder(tower.State, new HashSet<double>(), room =>
                new RoomDistance(10, fromHome.TryGetValue(room.Id, out var home) ? home : (double?)null));
            Assert.Equal(new[] { ids["b"], ids["a"], ids["c"] }, order.Select(room => room.Id));
        }

        [Fact(DisplayName = "puts a room with no route from the maid last")]
        public void NoRouteLast()
        {
            var tower = DirtyRooms();
            var ids = tower.Rooms;
            var order = Housekeeping.RoomsInPickOrder(tower.State, new HashSet<double>(), room =>
                new RoomDistance(room.Id == ids["a"] ? (double?)null : 10, room.Id == ids["a"] ? 1 : 10));
            Assert.Equal(ids["a"], order[order.Count - 1].Id);
        }

        [Fact(DisplayName = "sends a maid who just cleaned a far room to the dirty room next to it, not the one by her unit")]
        public void NextToFarRoom()
        {
            var rooms = new[]
            {
                new RoomPlan("byUnit", "single-room", 10, 135),
                new RoomPlan("far", "single-room", 10, 240),
                new RoomPlan("nextToFar", "single-room", 10, 250),
            };
            var tower = MakeHotelTower(rooms);
            var ids = tower.Rooms;
            SetRoom(tower.State, ids["far"], "dirty");
            SetRoom(tower.State, ids["byUnit"], "occupied");
            SetRoom(tower.State, ids["nextToFar"], "occupied");
            var current = RunUntil(tower.State, At(0, 6, 35)).State;
            // Keep only the maid on her way to the far room.
            var pool = current.People;
            var others = new List<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var task = Housekeeping.MaidTaskAt(pool, slot);
                if (task != null && task.Room != RoomNumber(ids["far"])) others.Add(pool.Id[slot]);
            }
            Assert.Equal(5, others.Count);
            foreach (var id in others) People.RemovePerson(current, id);
            SetRoom(current, ids["byUnit"], "dirty");
            SetRoom(current, ids["nextToFar"], "dirty");
            // She asks again the moment the far room is clean, standing at its door.
            while (current.Units[ids["far"]].Hotel?.State == "dirty" && current.Step < At(0, 9))
            {
                current = RunUntil(current, current.Step + 1).State;
            }
            Assert.NotEqual("dirty", current.Units[ids["far"]].Hotel?.State);
            Assert.Equal(RoomNumber(ids["nextToFar"]), MaidTasks(current)[0].Room);
        }

        private static (StepResult Run, string Id) DirtyAt(double minuteStep, string name)
        {
            var tower = MakeHotelTower(new[] { new RoomPlan(name, "single-room", 10, 122) });
            var id = tower.Rooms[name];
            var run = RunUntil(tower.State, minuteStep);
            var room = run.State.Units[id].Hotel ?? throw new InvalidOperationException("room missing");
            room.State = "dirty";
            room.DirtyChecks = 2;
            room.RollDue = false;
            room.ArrivalStep = null;
            return (run, id);
        }

        [Fact(DisplayName = "does not start a room after 17:00 and leaves its dirty checks alone")]
        public void NoStartAfter17()
        {
            var (start, id) = DirtyAt(At(0, 17, 5), "late");
            var run = RunUntil(start.State, At(0, 18, 0));
            Assert.Equal(("dirty", 2.0), (run.State.Units[id].Hotel!.State, run.State.Units[id].Hotel!.DirtyChecks));
            Assert.All(MaidTasks(run.State), task => Assert.Equal(0, task.Cleanings));
        }

        [Fact(DisplayName = "finishes a cleaning that started before 17:00 even when the shift ends meanwhile")]
        public void FinishesLateCleaning()
        {
            var (start, id) = DirtyAt(At(0, 16, 54), "last");
            var run = start;
            bool? cleaningAt17 = null;
            while (run.State.Step < At(0, 17, 40))
            {
                run = Step.Run(run.State, Array.Empty<QueuedCommand>(), 1);
                if (run.State.Step == At(0, 17, 5))
                {
                    cleaningAt17 = MaidTasks(run.State).Any(task => task.Phase == "cleaning" && task.Room == RoomNumber(id));
                }
            }
            Assert.True(cleaningAt17);
            Assert.Equal("clean", run.State.Units[id].Hotel?.State);
        }

        [Fact(DisplayName = "has no daily limit: the maids keep cleaning until 17:00")]
        public void NoDailyLimit()
        {
            var rooms = new List<RoomPlan>();
            for (var index = 0; index < 96; index++)
            {
                var level = 10 + Math.Floor(index / 48.0);
                rooms.Add(new RoomPlan("r" + index, "single-room", level, 104 + (index % 48) * 4));
            }
            var tower = MakeHotelTower(rooms, new List<PlannedFlight> { new PlannedFlight { Type = "stairs", X = 100, Level = 10 } }, housekeeping: new[] { (10.0, 0.0) });
            foreach (var id in tower.Rooms.Values) SetRoom(tower.State, id, "dirty");
            var run = RunUntil(tower.State, At(0, 17, 30));
            var cleaned = tower.Rooms.Values.Count(id => run.State.Units[id].Hotel?.State == "clean");
            Assert.True(cleaned > 60);
        }

        /// <summary>A 3-floor hotel with stairs from the lobby to level 2, where the housekeeping room and two rooms are.</summary>
        private static (TowerState State, string Unit, List<string> Rooms) ConnectedHotel()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 119);
            plan.Units.Add(new PlannedUnit { Type = "housekeeping", Level = 2, X = 20 });
            plan.Units.Add(new PlannedUnit { Type = "single-room", Level = 2, X = 60 });
            plan.Units.Add(new PlannedUnit { Type = "single-room", Level = 2, X = 70 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 10, Level = 1 });
            var built = TowerBuilder.BuildTower(plan);
            return (built.State, built.UnitIds[0], new List<string> { built.UnitIds[1], built.UnitIds[2] });
        }

        private static List<int> MaidSlots(TowerState state)
        {
            var slots = new List<int>();
            for (var slot = 0; slot < state.People.Id.Count; slot++)
            {
                if (Housekeeping.MaidTaskAt(state.People, slot) != null) slots.Add(slot);
            }
            return slots;
        }

        private static bool AtMapEdge(double column) => column <= 1 || column >= Levels.LastColumn - 1;

        [Fact(DisplayName = "appear at a map edge at 06:00 in civilian clothes, never inside the tower")]
        public void AppearAtMapEdge()
        {
            var (state, _, _) = ConnectedHotel();
            var before = RunUntil(state, At(0, 6) - 1).State;
            Assert.Equal(0, MaidCount(before));
            var appeared = RunUntil(before, At(0, 6)).State;
            Assert.Equal(6, MaidCount(appeared));
            foreach (var slot in MaidSlots(appeared))
            {
                Assert.Equal(1, appeared.People.Level[slot]);
                // They have taken at most their first step along the ground.
                Assert.True(AtMapEdge(appeared.People.Column[slot]));
                Assert.Equal("arriving", Housekeeping.MaidTaskAt(appeared.People, slot)?.Phase);
                Assert.Null(Outfit.OutfitOf(appeared.People, slot));
            }
        }

        [Fact(DisplayName = "reach the door, spend 2 steps changing in civilian clothes, then work in uniform")]
        public void ChangeInAtDoor()
        {
            var (state, _, _) = ConnectedHotel();
            var current = RunUntil(state, At(0, 6)).State;
            var changing = new Dictionary<double, int>();
            for (var count = 0; count < 900; count++)
            {
                current = Step.Run(current, Array.Empty<QueuedCommand>(), 1).State;
                foreach (var slot in MaidSlots(current))
                {
                    var task = Housekeeping.MaidTaskAt(current.People, slot);
                    var id = current.People.Id[slot];
                    if (task?.Phase == "changingIn")
                    {
                        changing[id] = (changing.TryGetValue(id, out var steps) ? steps : 0) + 1;
                        Assert.Equal(2, current.People.Level[slot]);
                        Assert.Equal(27, current.People.Column[slot]);
                        Assert.Null(Outfit.OutfitOf(current.People, slot));
                    }
                    if (task?.Phase == "waiting") Assert.Equal("uniform", Outfit.OutfitOf(current.People, slot));
                }
            }
            Assert.Equal(6, changing.Count);
            Assert.All(changing.Values, steps => Assert.Equal(2, steps));
            Assert.All(MaidTasks(current), task => Assert.Equal("waiting", task.Phase));
        }

        [Fact(DisplayName = "clean each room one by one as it is freed by a check-out")]
        public void CleanAfterCheckOut()
        {
            var (state, _, rooms) = ConnectedHotel();
            var ends = new[] { At(0, 7, 30), At(0, 9) };
            for (var index = 0; index < rooms.Count; index++)
            {
                var hotel = state.Units[rooms[index]].Hotel!;
                hotel.State = "occupied";
                hotel.RollDue = false;
                hotel.StayEndStep = ends[index];
            }
            var run = RunUntil(state, At(0, 11));
            for (var index = 0; index < rooms.Count; index++)
            {
                var cleaned = CleanedAt(run.Events, rooms[index]);
                Assert.NotNull(cleaned);
                Assert.True(cleaned > ends[index] + 30 * Calendar.StepsPerMinute);
                Assert.True(cleaned < ends[index] + 45 * Calendar.StepsPerMinute);
            }
        }

        [Fact(DisplayName = "change back at 13:00 in their room and walk out to a map edge, never vanishing")]
        public void ChangeBackAndWalkOut()
        {
            var (state, _, _) = ConnectedHotel();
            var current = RunUntil(state, At(0, 12, 59, 50)).State;
            var ids = MaidSlots(current).Select(slot => current.People.Id[slot]).ToList();
            Assert.Equal(6, ids.Count);
            var lastSeen = new Dictionary<double, (double Level, double Column, string Phase)>();
            var firstGone = new Dictionary<double, double>();
            var uniformSteps = new Dictionary<double, int>();
            var sawCivilianLeaving = new HashSet<double>();
            for (var count = 0; count < 3000 && MaidCount(current) > 0; count++)
            {
                current = Step.Run(current, Array.Empty<QueuedCommand>(), 1).State;
                var present = new HashSet<double>();
                foreach (var slot in MaidSlots(current))
                {
                    var id = current.People.Id[slot];
                    present.Add(id);
                    var phase = Housekeeping.MaidTaskAt(current.People, slot)!.Phase;
                    lastSeen[id] = (current.People.Level[slot], current.People.Column[slot], phase);
                    if (phase == "changingOut")
                    {
                        uniformSteps[id] = (uniformSteps.TryGetValue(id, out var steps) ? steps : 0) + 1;
                        Assert.Equal("uniform", Outfit.OutfitOf(current.People, slot));
                        Assert.Equal(2, current.People.Level[slot]);
                        Assert.Equal(27, current.People.Column[slot]);
                    }
                    if (phase == "leaving")
                    {
                        Assert.Null(Outfit.OutfitOf(current.People, slot));
                        sawCivilianLeaving.Add(id);
                    }
                }
                foreach (var id in ids)
                {
                    if (!present.Contains(id) && !firstGone.ContainsKey(id)) firstGone[id] = current.Step;
                }
            }
            Assert.Equal(0, MaidCount(current));
            foreach (var id in ids)
            {
                Assert.Equal(2, uniformSteps[id]);
                Assert.Contains(id, sawCivilianLeaving);
                // Gone only once they stood on the ground level at a map edge, long after 13:00.
                var seen = lastSeen[id];
                Assert.Equal(1, seen.Level);
                Assert.True(AtMapEdge(seen.Column));
                Assert.True(firstGone[id] > At(0, 13) + 30);
            }
        }
    }
}
