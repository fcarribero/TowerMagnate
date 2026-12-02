using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of infestation.test.ts.</summary>
    public class InfestationTests
    {
        private sealed class PlannedRoom
        {
            public PlannedRoom(string name, string type, double x, double? level = null)
            {
                Name = name;
                Type = type;
                X = x;
                Level = level;
            }

            public string Name { get; }
            public string Type { get; }
            public double X { get; }
            public double? Level { get; }
        }

        /// <summary>Room names to unit ids, in the order planned.</summary>
        private sealed class Ids : List<KeyValuePair<string, string>>
        {
            public string this[string name] => this.First(entry => entry.Key == name).Value;
        }

        private static (TowerState State, Ids Ids) TowerOf(double topLevel, params PlannedRoom[] rooms)
        {
            var plan = TowerBuilder.PlainTowerPlan(topLevel, 0, 60);
            foreach (var room in rooms) plan.Units.Add(new PlannedUnit { Type = room.Type, X = room.X, Level = room.Level ?? topLevel });
            var built = TowerBuilder.BuildTower(plan);
            var ids = new Ids();
            for (var index = 0; index < rooms.Length; index++) ids.Add(new KeyValuePair<string, string>(rooms[index].Name, built.UnitIds[index]));
            return (built.State, ids);
        }

        private static HotelRoom HotelOf(TowerState state, string id) =>
            state.Units[id].Hotel ?? throw new InvalidOperationException(id + " is not a room");

        private static void SetState(TowerState state, string id, string roomState) => HotelOf(state, id).State = roomState;

        private static void Demolish(TowerState state, string id)
        {
            var unit = state.Units[id];
            if (state.Grid.Levels.TryGetValue(JsNumber.ToJsString(unit.Level), out var row))
            {
                row.Occupants = row.Occupants.Where(span => !(span.Occupant is UnitOccupant occupant && occupant.Id == id)).ToList();
            }
            state.Units.Remove(id);
        }

        /// <summary>Runs the daily check once per call, on consecutive midnights.</summary>
        private sealed class Checks
        {
            private double _day;

            public Checks(TowerState state) => State = state;

            public TowerState State { get; }
            public List<EngineEvent> Events { get; } = new List<EngineEvent>();

            /// <summary>The levels of the news.cockroaches notices this check emitted, in order.</summary>
            public List<double> Next()
            {
                _day += 1;
                State.Step = _day * Clock.StepsPerDay;
                var context = new StepContext(State);
                Infestation.RunInfestationCheck(context);
                Events.AddRange(context.Events);
                return context.Events.OfType<NewsEvent>().Where(news => news.Key == "news.cockroaches").Select(news => news.Params.Level!.Value).ToList();
            }

            public List<string> Infested(IEnumerable<KeyValuePair<string, string>> ids) =>
                ids.Where(entry => State.Units.TryGetValue(entry.Value, out var unit) && unit.Hotel?.State == "infested")
                    .Select(entry => entry.Key).ToList();
        }

        private static readonly PlannedRoom[] Row =
        {
            new PlannedRoom("A", "single-room", 0),
            new PlannedRoom("B", "single-room", 4),
            new PlannedRoom("C", "double-room", 8),
            new PlannedRoom("D", "single-room", 14),
            new PlannedRoom("office", "office", 20),
            new PlannedRoom("E", "single-room", 30),
        };

        private static (TowerState State, Ids Ids, Checks Checks) RowTower()
        {
            var (state, ids) = TowerOf(30, Row);
            SetState(state, ids["A"], "dirty");
            return (state, ids, new Checks(state));
        }

        private static List<double> Levels(params double[] levels) => levels.ToList();

        [Fact(DisplayName = "counts a dirty check each day and infests the room at the fourth")]
        public void CountsDirtyChecks()
        {
            var (state, ids) = TowerOf(3, new PlannedRoom("a", "single-room", 0));
            var room = ids["a"];
            SetState(state, room, "dirty");
            var checks = new Checks(state);

            Assert.Empty(checks.Next());
            Assert.Equal(("dirty", 1.0), (HotelOf(state, room).State, HotelOf(state, room).DirtyChecks));
            Assert.Empty(checks.Next());
            Assert.Equal(("dirty", 2.0), (HotelOf(state, room).State, HotelOf(state, room).DirtyChecks));
            Assert.Empty(checks.Next());
            Assert.Equal(("dirty", 3.0), (HotelOf(state, room).State, HotelOf(state, room).DirtyChecks));
            Assert.Equal(Levels(3), checks.Next());
            Assert.Equal(("infested", 0.0), (HotelOf(state, room).State, HotelOf(state, room).DirtyChecks));
        }

        [Fact(DisplayName = "leaves clean and occupied rooms alone")]
        public void LeavesCleanAndOccupied()
        {
            var (state, ids) = TowerOf(3, new PlannedRoom("a", "single-room", 0), new PlannedRoom("b", "single-room", 10));
            SetState(state, ids["b"], "occupied");
            var checks = new Checks(state);
            for (var day = 0; day < 5; day++) Assert.Empty(checks.Next());
            Assert.Empty(checks.Infested(ids));
        }

        [Fact(DisplayName = "infests A to D from Friday to Monday and never E")]
        public void SpreadsAlongRow()
        {
            var (_, ids, checks) = RowTower();
            var rooms = ids.Where(entry => entry.Key != "office").ToList();
            var after = new List<List<string>>();
            var news = new List<List<double>>();
            for (var day = 0; day < 8; day++)
            {
                news.Add(checks.Next());
                after.Add(checks.Infested(rooms));
            }
            Assert.Equal(new List<List<string>>
            {
                new List<string>(),
                new List<string>(),
                new List<string>(),
                new List<string> { "A" },
                new List<string> { "A", "B" },
                new List<string> { "A", "B", "C" },
                new List<string> { "A", "B", "C", "D" },
                new List<string> { "A", "B", "C", "D" },
            }, after);
            Assert.Equal(new List<List<double>>
            {
                Levels(), Levels(), Levels(), Levels(30), Levels(30), Levels(30), Levels(30), Levels(),
            }, news);
        }

        [Fact(DisplayName = "does not spread from a room infested in the same check")]
        public void NoSpreadSameCheck()
        {
            var (_, ids, checks) = RowTower();
            for (var day = 0; day < 4; day++) checks.Next();
            Assert.Equal(new[] { "A" }, checks.Infested(ids));
            checks.Next();
            Assert.Equal(new[] { "A", "B" }, checks.Infested(ids));
        }

        [Fact(DisplayName = "reaches C on Friday when B is demolished on Thursday")]
        public void ReachesCWithoutB()
        {
            var (state, ids, checks) = RowTower();
            for (var day = 0; day < 4; day++) checks.Next();
            Demolish(state, ids["B"]);
            checks.Next();
            Assert.Equal(new[] { "A", "C" }, checks.Infested(ids));
        }

        [Fact(DisplayName = "stops when A is demolished on Thursday")]
        public void StopsWithoutA()
        {
            var (state, ids, checks) = RowTower();
            for (var day = 0; day < 4; day++) checks.Next();
            Demolish(state, ids["A"]);
            for (var day = 0; day < 4; day++) checks.Next();
            Assert.Empty(checks.Infested(ids));
        }

        [Fact(DisplayName = "does not spread from a room infested by the dirt phase in the same check")]
        public void NoSpreadFromDirtPhase()
        {
            var (state, ids) = TowerOf(3, new PlannedRoom("a", "single-room", 0), new PlannedRoom("b", "single-room", 4));
            SetState(state, ids["a"], "dirty");
            HotelOf(state, ids["a"]).DirtyChecks = 3;
            var checks = new Checks(state);
            checks.Next();
            Assert.Equal(new[] { "a" }, checks.Infested(ids));
            checks.Next();
            Assert.Equal(new[] { "a", "b" }, checks.Infested(ids));
        }

        [Fact(DisplayName = "does not cross a restaurant standing between two rooms")]
        public void RestaurantBlocks()
        {
            var (state, ids) = TowerOf(3,
                new PlannedRoom("a", "single-room", 0),
                new PlannedRoom("restaurant", "restaurant", 4),
                new PlannedRoom("b", "single-room", 50));
            SetState(state, ids["a"], "infested");
            var checks = new Checks(state);
            for (var day = 0; day < 3; day++) checks.Next();
            Assert.Equal(new[] { "a" }, checks.Infested(ids));
        }

        [Fact(DisplayName = "crosses empty floor to the next room in the row")]
        public void CrossesEmptyFloor()
        {
            var (state, ids) = TowerOf(3, new PlannedRoom("a", "single-room", 0), new PlannedRoom("b", "single-room", 30));
            SetState(state, ids["a"], "infested");
            new Checks(state).Next();
            Assert.Equal("infested", HotelOf(state, ids["b"]).State);
        }

        [Fact(DisplayName = "does not spread to another level")]
        public void SameLevelOnly()
        {
            var (state, ids) = TowerOf(4, new PlannedRoom("a", "single-room", 0, 3), new PlannedRoom("b", "single-room", 0, 4));
            SetState(state, ids["a"], "infested");
            new Checks(state).Next();
            Assert.Equal("clean", HotelOf(state, ids["b"]).State);
        }

        [Fact(DisplayName = "ends an occupied stay at once")]
        public void EndsOccupiedStay()
        {
            var (state, ids) = TowerOf(3, new PlannedRoom("a", "single-room", 0), new PlannedRoom("b", "single-room", 4));
            SetState(state, ids["a"], "infested");
            SetState(state, ids["b"], "occupied");
            HotelOf(state, ids["b"]).StayEndStep = 99_999;
            new Checks(state).Next();
            Assert.Equal("infested", HotelOf(state, ids["b"]).State);
            Assert.Null(HotelOf(state, ids["b"]).StayEndStep);
        }

        [Fact(DisplayName = "refunds nothing when the room was never used")]
        public void MarksUsed()
        {
            var (state, ids) = TowerOf(3, new PlannedRoom("a", "single-room", 0), new PlannedRoom("b", "single-room", 4));
            SetState(state, ids["a"], "infested");
            new Checks(state).Next();
            Assert.True(state.Units[ids["b"]].Used);
        }

        [Fact(DisplayName = "emits one notice per level in increasing level order")]
        public void NoticePerLevel()
        {
            var (state, ids) = TowerOf(6, new PlannedRoom("high", "single-room", 0, 6), new PlannedRoom("low", "single-room", 0, 3));
            SetState(state, ids["high"], "dirty");
            SetState(state, ids["low"], "dirty");
            HotelOf(state, ids["high"]).DirtyChecks = 3;
            HotelOf(state, ids["low"]).DirtyChecks = 3;
            Assert.Equal(Levels(3, 6), new Checks(state).Next());
        }

        [Fact(DisplayName = "infests a room made dirty on day 1 at 10:00 at midnight of day 5")]
        public void InStepLoop()
        {
            var (state, ids) = TowerOf(3, new PlannedRoom("a", "single-room", 0));
            var room = ids["a"];
            SetState(state, room, "dirty");
            state.Step = Calendar.StepOfDate(new CalendarDateTime { Year = 1, Month = 1, Day = 1, Hour = 10, Minute = 0 });

            var run = Step.RunDays(state, 4);

            Assert.Equal("infested", run.State.Units[room].Hotel?.State);
            Assert.Contains(run.Events, e => e is NewsEvent news && news.Key == "news.cockroaches");
        }
    }
}
