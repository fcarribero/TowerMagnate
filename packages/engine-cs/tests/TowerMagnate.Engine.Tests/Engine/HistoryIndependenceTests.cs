using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// The result of the engine is a function of the state and the commands only: how the days are cut
    /// into step calls, and a save and load between days, change nothing.
    /// </summary>
    [Trait("Category", "Slow")]
    public class HistoryIndependenceTests
    {
        internal enum ChunkMode
        {
            /// <summary>One call per day, cut only where a command is queued.</summary>
            CallPerDay,
            /// <summary>One step per call.</summary>
            StepPerCall,
            /// <summary>One call per day, with a gzip save and load at the end of every day.</summary>
            SaveLoadDaily,
            /// <summary>One call per hour, with a gzip save and load after every call.</summary>
            SaveLoadHourly,
        }

        internal sealed class DayOutcome
        {
            public DayOutcome(string hash, string events)
            {
                Hash = hash;
                Events = events;
            }

            public string Hash { get; }
            public string Events { get; }
        }

        internal sealed class TimedCommand
        {
            public TimedCommand(double step, QueuedCommand queued)
            {
                Step = step;
                Queued = queued;
            }

            public double Step { get; }
            public QueuedCommand Queued { get; }
        }

        /// <summary>
        /// Plays `days` days from `start` with the commands at their steps, cutting the step calls as
        /// `mode` says, and returns each day's hash and events.
        /// </summary>
        internal static List<DayOutcome> Play(
            Func<StepFunction> newEngine,
            TowerState start,
            IReadOnlyList<TimedCommand> commands,
            int days,
            ChunkMode mode)
        {
            var engineStep = newEngine();
            var state = Serialization.DeserializeState(Serialization.SerializeState(start));
            var outcomes = new List<DayOutcome>();
            var next = 0;
            for (var day = 0; day < days; day++)
            {
                var target = (day + 1) * Clock.StepsPerDay;
                var events = new List<EngineEvent>();
                while (state.Step < target)
                {
                    var due = new List<QueuedCommand>();
                    while (next < commands.Count && commands[next].Step == state.Step)
                    {
                        due.Add(commands[next].Queued);
                        next++;
                    }
                    var stop = next < commands.Count ? Math.Min(commands[next].Step, target) : target;
                    if (mode == ChunkMode.SaveLoadHourly) stop = Math.Min(stop, (Math.Floor(state.Step / Calendar.StepsPerHour) + 1) * Calendar.StepsPerHour);
                    var steps = mode == ChunkMode.StepPerCall ? 1 : (int)(stop - state.Step);
                    var before = state.Step;
                    var outcome = engineStep(state, due, steps);
                    state = outcome.State;
                    events.AddRange(outcome.Events);
                    if (state.Step == before) throw new InvalidOperationException("The clock held at step " + before);
                    if (mode == ChunkMode.SaveLoadHourly) state = Serialization.FromGzip(Serialization.ToGzip(state));
                }
                outcomes.Add(new DayOutcome(Hash.HashState(state), CanonicalJson.Write(TraceRunner.EventsAsJson(events))));
                if (mode == ChunkMode.SaveLoadDaily) state = Serialization.FromGzip(Serialization.ToGzip(state));
            }
            return outcomes;
        }

        internal static void AssertSameDays(List<DayOutcome> expected, List<DayOutcome> actual, string what)
        {
            Assert.Equal(expected.Count, actual.Count);
            for (var day = 0; day < expected.Count; day++)
            {
                Assert.True(expected[day].Events == actual[day].Events, what + ": the events of day " + day + " differ\n  expected: " + expected[day].Events + "\n  actual:   " + actual[day].Events);
                Assert.True(expected[day].Hash == actual[day].Hash, what + ": the hash of day " + day + " differs");
            }
        }

        private const double GardenLevel = 3;
        private const double GardenX = 10;
        private const int Days = 4;

        private static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + hour * Calendar.StepsPerHour + minute * Calendar.StepsPerMinute;

        /// <summary>
        /// Two venues with crews and no cleaning room (garbage notices), a garden, a library and a lounge
        /// among offices (comfort), a shaft that is switched off and on, stairs to walk when it is off.
        /// </summary>
        private static (TowerState State, string ShaftId, string OfficeId) MixedTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(5, 0, 199);
            plan.Seed = 5;
            void Add(string type, double level, double x) => plan.Units.Add(new PlannedUnit { Type = type, Level = level, X = x });
            Add("restaurant", 1, 20);
            Add("fast-food", 1, 60);
            foreach (var x in new double[] { 10, 19, 28, 37, 120, 129 }) Add("office", 2, x);
            Add("garden", GardenLevel, GardenX);
            Add("library", 3, 30);
            foreach (var x in new double[] { 50, 59, 120 }) Add("office", 3, x);
            Add("lounge", 4, 10);
            foreach (var x in new double[] { 30, 39, 120 }) Add("office", 4, x);
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 100, Bottom = 1, Top = 5, Cars = 2 });
            for (double level = 1; level < 5; level++) plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 150 + (level % 2) * 8, Level = level });
            var built = TowerBuilder.BuildTower(plan);
            var state = built.State;
            foreach (var id in built.UnitIds)
            {
                var type = state.Units[id].Type;
                if (type == "office") People.AddPeopleForUnit(state, id);
                if (type == "restaurant" || type == "fast-food") VenueStaff.AddCrew(state, id, planToday: true);
            }
            state.Stars = 3;
            state.Money = 50_000_000;
            return (state, built.ShaftIds[0], built.UnitIds.First(id => state.Units[id].Type == "office"));
        }

        /// <summary>The full tower engine, with a bomb hidden in the garden at 09:00 of day 2.</summary>
        private static StepFunction GardenBombEngine()
        {
            BombRoll roll = context =>
            {
                if (Math.Floor(context.State.Step / Clock.StepsPerDay) != 2 || Decisions.HasActiveDisaster(context.State)) return;
                Decisions.OpenBombThreat(context, Balance.BombRansom(context.State.Stars), new BombCell { X = GardenX + 15, Level = GardenLevel });
            };
            var eventsPhase = TowerMagnate.Engine.Events.CreateEventsPhase(roll);
            var systems = Step.TowerSystems.Select(system => ReferenceEquals(system, TowerMagnate.Engine.Events.EventsPhase) ? eventsPhase : system).ToList();
            var engine = Step.CreateEngine(new EngineRules(Commands.TowerCommandHandlers, systems));
            return (state, commands, steps) => engine.Step(state, commands, steps);
        }

        private static List<TimedCommand> MixedCommands(string shaftId, string officeId)
        {
            TimedCommand Shaft(double step, string id, bool enabled) =>
                new TimedCommand(step, new QueuedCommand { Id = id, Command = new SetShaftEnabledCommand { ShaftId = shaftId, Enabled = enabled } });
            return new List<TimedCommand>
            {
                Shaft(At(1, 15), "off-1", false),
                Shaft(At(2, 11), "on-1", true),
                Shaft(At(2, 17), "off-2", false),
                Shaft(At(2, 17, 30), "on-2", true),
                new TimedCommand(At(3, 10), new QueuedCommand { Id = "demolish", Command = new DemolishCommand { Target = new DemolishUnit { Id = officeId } } }),
            };
        }

        [Fact(DisplayName = "gives the same days whether stepped a day or a step per call, or saved and loaded every day")]
        public void SameDaysWhateverTheCalls()
        {
            var (start, shaftId, officeId) = MixedTower();
            var commands = MixedCommands(shaftId, officeId);
            var perDay = Play(GardenBombEngine, start, commands, Days, ChunkMode.CallPerDay);
            var allEvents = string.Join("\n", perDay.Select(day => day.Events));
            Assert.Contains("news.garbageNoCleaning", allEvents);
            Assert.Contains("\"kind\":\"bomb\"", allEvents);
            Assert.Contains("\"type\":\"disaster\"", allEvents);
            AssertSameDays(perDay, Play(GardenBombEngine, start, commands, Days, ChunkMode.StepPerCall), "one step per call");
            AssertSameDays(perDay, Play(GardenBombEngine, start, commands, Days, ChunkMode.SaveLoadDaily), "save and load every day");
            AssertSameDays(perDay, Play(GardenBombEngine, start, commands, Days, ChunkMode.SaveLoadHourly), "save and load every hour");
        }

        private const double CinemaLevel = 5;
        private const double CinemaX = 10;
        private const double OfficeX = 41;

        /// <summary>The full tower engine, with unit `unitId` destroyed as by a fire or a bomb at step `at`.</summary>
        private static StepFunction DestroyingEngine(string unitId, double at)
        {
            SimulationSystem destroy = context =>
            {
                if (context.State.Step != at) return;
                Bomb.DestroyUnit(context.State, context.State.Units[unitId]);
                context.Graph?.Rebuild(context.State);
            };
            var systems = new List<SimulationSystem> { destroy };
            systems.AddRange(Step.TowerSystems);
            var engine = Step.CreateEngine(new EngineRules(Commands.TowerCommandHandlers, systems));
            return (state, commands, steps) => engine.Step(state, commands, steps);
        }

        /// <summary>Steps `state` to each target in turn and returns the hash and events at each.</summary>
        private static List<DayOutcome> RunTo(StepFunction engineStep, TowerState state, IEnumerable<double> targets)
        {
            var outcomes = new List<DayOutcome>();
            foreach (var target in targets)
            {
                var outcome = engineStep(state, new QueuedCommand[0], (int)(target - state.Step));
                state = outcome.State;
                outcomes.Add(new DayOutcome(Hash.HashState(state), CanonicalJson.Write(TraceRunner.EventsAsJson(outcome.Events))));
            }
            return outcomes;
        }

        /// <summary>
        /// A cinema on the top floor has no structure on its upper level; a leased office on a floor next to
        /// that upper level makes noise from 08:00 to 18:00. When the cinema is destroyed its upper level
        /// becomes floor and the office noise fades onto it. The save and the destroy are both off the
        /// ten-minute grid, so a memo refreshed every ten game minutes saw the new floor at a time that
        /// depended on when the tower was last loaded.
        /// </summary>
        [Fact(DisplayName = "gives the same days when saved and loaded off the ten-minute grid before a two-floor unit is destroyed")]
        public void SameDaysWhenSavedOffTheTenMinuteGrid()
        {
            var (tower, _, _) = MixedTower();
            var (withCinema, cinemaId) = DemolishTestKit.Build(tower, "cinema", CinemaX, CinemaLevel);
            var upper = Levels.LevelAbove(CinemaLevel)!.Value;
            Assert.Equal(2, ((FixedHeight)Balance.UnitCatalog["cinema"].Height).Floors);
            Assert.Null(Grid.StructureAt(withCinema.Grid, upper, CinemaX));
            var (built, officeId) = DemolishTestKit.Build(withCinema, "office", OfficeX, upper);
            built.Units[officeId].Lease = new Lease { AnchorStep = 0, NextDueStep = At(7, 0), WeekVisits = 0, Rent = 0 };
            var saveStep = At(1, 9, 7) + 3;
            var destroyStep = At(1, 9, 13) + 2;
            var engineStep = DestroyingEngine(cinemaId, destroyStep);
            var state = engineStep(built, new QueuedCommand[0], (int)(saveStep - built.Step)).State;
            var loaded = EngineApi.FromGzip(EngineApi.ToGzip(state));
            var targets = new[] { At(1, 9, 20), At(1, 10), At(2, 0), At(3, 0) };
            var straight = RunTo(engineStep, state, targets);
            Assert.False(state.Units.ContainsKey(cinemaId));
            Assert.NotNull(Grid.StructureAt(state.Grid, upper, CinemaX));
            AssertSameDays(straight, RunTo(engineStep, loaded, targets), "saved and loaded at " + saveStep);
        }

        public static IEnumerable<object[]> TraceModes()
        {
            foreach (var mode in new[] { ChunkMode.CallPerDay, ChunkMode.StepPerCall, ChunkMode.SaveLoadDaily })
            {
                yield return new object[] { "command-tour", mode };
            }
        }

        /// <summary>The TypeScript trace of command-tour, played with the step calls cut another way.</summary>
        [Theory(DisplayName = "matches the command-tour trace however the step calls are cut")]
        [MemberData(nameof(TraceModes))]
        internal void TraceWhateverTheCalls(string caseName, ChunkMode mode)
        {
            var trace = TraceFile.Load(caseName);
            Assert.Empty(trace.PreActions);
            var commands = trace.Commands
                .Select(command => new TimedCommand(command.Step, new QueuedCommand { Id = command.Id, Command = command.Command }))
                .ToList();
            var start = Serialization.DeserializeState(trace.InitialStateText);
            var days = Play(() => TraceRunner.StepFunctionOf(trace.Engine, trace.Actions, trace.ForcedEvents), start, commands, trace.DayCount, mode);
            var expected = trace.Days.Select(day => new DayOutcome(day.Hash, CanonicalJson.Write(day.Events))).ToList();
            AssertSameDays(expected, days, mode.ToString());
        }
    }
}
