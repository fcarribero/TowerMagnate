using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>A graph as text: every node with its roles and the links each user class may take.</summary>
    internal static class GraphDump
    {
        public static List<string> Of(TransportGraph graph)
        {
            var lines = new List<string>();
            for (var id = 0; id < graph.NodeCount; id++)
            {
                var node = graph.Node(id);
                lines.Add(id + " " + node.Level + ":" + node.X + " run " + node.Run + " " + string.Join(",", node.Roles));
                foreach (var userClass in new[] { "maid", "worker", "other" })
                {
                    foreach (var link in graph.Neighbours(id, userClass))
                    {
                        lines.Add("  " + userClass + " -> " + link.To + " " + link.Kind + " " + link.Via + " " + link.Floors + " " + link.StopsPassed + " " + link.WorkersOnly);
                    }
                }
            }
            return lines;
        }
    }

    /// <summary>Port of step-graph.test.ts.</summary>
    public class StepGraphTests
    {
        private static QueuedCommand BuildStandardShaft() => new QueuedCommand
        {
            Id = "c1",
            Command = new BuildShaftCommand { ShaftType = "standard", X = 40, Bottom = 1, Top = 10 },
        };

        private static StepResult BuiltShaftStep()
        {
            var first = Step.Run(RoutingTowers.FullSiteTower(), new[] { BuildStandardShaft() }, 1);
            Assert.True(first.Results[0].Ok);
            return first;
        }

        private static QueuedCommand BadShaft() => new QueuedCommand
        {
            Id = "c2",
            Command = new BuildShaftCommand { ShaftType = "standard", X = 40, Bottom = 1, Top = 500 },
        };

        [Fact(DisplayName = "rebuilds the graph when a build command succeeds")]
        public void RebuildsOnBuild()
        {
            var first = Step.Run(RoutingTowers.FullSiteTower(), Array.Empty<QueuedCommand>(), 1);
            var firstGraph = first.Graph;
            var built = Step.Run(first.State, new[] { BuildStandardShaft() }, 1, firstGraph);
            Assert.NotSame(firstGraph, built.Graph);
            Assert.NotNull(built.Graph.NodeAtCell(1, 42));
        }

        [Fact(DisplayName = "keeps the same graph through steps that change nothing")]
        public void KeepsGraphThroughSteps()
        {
            var first = Step.Run(RoutingTowers.FullSiteTower(), Array.Empty<QueuedCommand>(), 1);
            var firstGraph = first.Graph;
            Assert.Same(firstGraph, Step.Run(first.State, Array.Empty<QueuedCommand>(), 20, firstGraph).Graph);
        }

        [Fact(DisplayName = "keeps the graph of a returned state when no graph is passed")]
        public void KeepsGraphOfReturnedState()
        {
            var first = Step.Run(RoutingTowers.FullSiteTower(), Array.Empty<QueuedCommand>(), 1);
            var firstGraph = first.Graph;
            Assert.Same(firstGraph, Step.Run(first.State, Array.Empty<QueuedCommand>(), 5).Graph);
        }

        [Fact(DisplayName = "builds a new graph for a state it did not return")]
        public void NewGraphForOtherState()
        {
            var first = Step.Run(RoutingTowers.FullSiteTower(), Array.Empty<QueuedCommand>(), 1);
            var firstGraph = first.Graph;
            Assert.NotSame(firstGraph, Step.Run(first.State.Clone(), Array.Empty<QueuedCommand>(), 1).Graph);
        }

        [Fact(DisplayName = "builds a new graph for a returned state whose shafts were changed in place")]
        public void NewGraphAfterShaftsChanged()
        {
            var first = BuiltShaftStep();
            var firstGraph = first.Graph;
            foreach (var id in first.State.Shafts.Keys.ToList()) first.State.Shafts.Remove(id);
            var next = Step.Run(first.State, Array.Empty<QueuedCommand>(), 1);
            Assert.NotSame(firstGraph, next.Graph);
            Assert.Null(next.Graph.NodeAtCell(1, 42));
        }

        [Fact(DisplayName = "builds a new graph for a returned state whose rows were changed in place")]
        public void NewGraphAfterRowsChanged()
        {
            var first = BuiltShaftStep();
            var firstGraph = first.Graph;
            first.State.Grid.Levels["1"].Occupants = new List<OccupantSpan>();
            Assert.NotSame(firstGraph, Step.Run(first.State, Array.Empty<QueuedCommand>(), 1).Graph);
        }

        [Fact(DisplayName = "keeps the graph of a returned state whose shaft stops are listed the same way")]
        public void KeepsGraphWhenStopsRelisted()
        {
            var first = BuiltShaftStep();
            var firstGraph = first.Graph;
            foreach (var shaft in first.State.Shafts.Values) shaft.Stops = new List<double>(shaft.Stops);
            Assert.Same(firstGraph, Step.Run(first.State, Array.Empty<QueuedCommand>(), 1).Graph);
        }

        [Fact(DisplayName = "builds a new graph for a returned state whose shaft lost a stop")]
        public void NewGraphWhenStopLost()
        {
            var first = BuiltShaftStep();
            var firstGraph = first.Graph;
            foreach (var shaft in first.State.Shafts.Values) shaft.Stops = shaft.Stops.Skip(1).ToList();
            Assert.NotSame(firstGraph, Step.Run(first.State, Array.Empty<QueuedCommand>(), 1).Graph);
        }

        [Fact(DisplayName = "rebuilds the graph when a shaft is switched off or back on")]
        public void RebuildsOnShaftSwitch()
        {
            var first = BuiltShaftStep();
            Assert.NotNull(first.Graph.NodeAtCell(1, 42));
            var shaftId = first.State.Shafts.Keys.First();
            QueuedCommand SwitchTo(bool enabled) => new QueuedCommand
            {
                Id = "enabled-" + (enabled ? "true" : "false"),
                Command = new SetShaftEnabledCommand { ShaftId = shaftId, Enabled = enabled },
            };
            var firstGraph = first.Graph;
            var off = Step.Run(first.State, new[] { SwitchTo(false) }, 1);
            Assert.NotSame(firstGraph, off.Graph);
            Assert.Null(off.Graph.NodeAtCell(1, 42));
            var offGraph = off.Graph;
            var on = Step.Run(off.State, new[] { SwitchTo(true) }, 1);
            Assert.NotSame(offGraph, on.Graph);
            Assert.NotNull(on.Graph.NodeAtCell(1, 42));
        }

        [Fact(DisplayName = "keeps the graph when the command is rejected")]
        public void KeepsGraphWhenRejected()
        {
            var first = Step.Run(RoutingTowers.FullSiteTower(), Array.Empty<QueuedCommand>(), 1);
            var result = Step.Run(first.State, new[] { BadShaft() }, 1, first.Graph);
            Assert.False(result.Results[0].Ok);
            Assert.Equal("OUT_OF_BOUNDS", result.Results[0].Error);
            Assert.Same(first.Graph, result.Graph);
        }
    }

    /// <summary>
    /// C#-only: the graph the in-place step keeps and rebuilds is the graph TS would have. The handlers
    /// here stand in for the tower's buildShaft, demolish, configureShaft and setPrice handlers, so these
    /// tests pin the invalidation rules without the rules of the real commands.
    /// </summary>
    public class StepGraphInvalidationTests
    {
        private static readonly PlannedShaft StandardShaft = new PlannedShaft { Type = "standard", X = 40, Bottom = 1, Top = 10 };

        private static CommandOutcome Accepted() => CommandOutcome.Accepted(0, 0, new List<EngineEvent>());

        private static readonly Dictionary<string, CommandHandler> Handlers = new Dictionary<string, CommandHandler>
        {
            ["buildShaft"] = (context, command) =>
            {
                var build = (BuildShaftCommand)command;
                var error = Shafts.ShaftRangeError(context.State, build.ShaftType, new ShaftRange(build.X, build.Bottom, build.Top), null);
                if (error != null) return CommandOutcome.Rejected(error);
                TowerBuilder.PlaceShaft(context.State, new PlannedShaft { Type = build.ShaftType, X = build.X, Bottom = build.Bottom, Top = build.Top });
                return Accepted();
            },
            ["demolish"] = (context, command) =>
            {
                var target = ((DemolishCommand)command).Target;
                if (target is DemolishTransport transport && context.State.Transports.TryGetValue(transport.Id, out var flight))
                {
                    context.State.Transports.Remove(transport.Id);
                    var occupant = new TransportOccupant { Id = transport.Id, Part = "footprint" };
                    Grid.RemoveOccupant(context.State.Grid, flight.Level, occupant);
                    return Accepted();
                }
                if (target is DemolishShaft shaftTarget && context.State.Shafts.TryGetValue(shaftTarget.Id, out var shaft))
                {
                    context.State.Shafts.Remove(shaftTarget.Id);
                    foreach (var level in Shafts.ShaftLevels(shaft)) Grid.RemoveOccupant(context.State.Grid, level, new ShaftOccupant { Id = shaft.Id });
                    return Accepted();
                }
                return CommandOutcome.Rejected("UNKNOWN_ENTITY");
            },
            ["configureShaft"] = (context, command) =>
            {
                var configure = (ConfigureShaftCommand)command;
                if (!context.State.Shafts.TryGetValue(configure.ShaftId, out var shaft)) return CommandOutcome.Rejected("UNKNOWN_ENTITY");
                shaft.Stops = new List<double>(configure.Stops);
                return Accepted();
            },
            ["setPrice"] = (context, command) =>
            {
                context.State.Money += 1;
                return Accepted();
            },
        };

        /// <summary>Records the graph each step ran with; one system may turn a cell to ruins and rebuild, as a bomb does.</summary>
        private sealed class Recorder
        {
            public readonly List<TransportGraph?> Graphs = new List<TransportGraph?>();
            public double? RuinsAtStep;

            public void System(StepContext context)
            {
                Graphs.Add(context.Graph);
                if (RuinsAtStep == null || context.State.Step != RuinsAtStep) return;
                Grid.AddOccupant(context.State.Grid, 3, 300, 305, new RuinsOccupant());
                context.Graph?.Rebuild(context.State);
            }
        }

        private static (Engine Engine, Recorder Recorder) TestEngine()
        {
            var recorder = new Recorder();
            var engine = Step.CreateEngine(new EngineRules(Handlers, new SimulationSystem[] { recorder.System }));
            return (engine, recorder);
        }

        private static QueuedCommand Queued(Command command, string id = "c1") => new QueuedCommand { Id = id, Command = command };

        private static ConfigureShaftCommand SetStops(string shaftId, params double[] stops) =>
            new ConfigureShaftCommand { ShaftId = shaftId, Stops = stops.ToList(), CarHomes = new List<double> { stops[0] }, Schedule = Shafts.DefaultSchedule() };

        private static TowerState TowerWithShaft() => RoutingTowers.FullSiteTower(StandardShaft);

        private static void AssertSameAsFresh(TowerState state, TransportGraph graph) =>
            Assert.Equal(GraphDump.Of(new TransportGraph(state)), GraphDump.Of(graph));

        private static string PlanJson(TransportGraph graph, TowerState state, double fromLevel, double fromX, double toLevel, double toX) =>
            JsonConvert.SerializeObject(new TripPlanner(graph).Plan(state, new RouteRequest
            {
                From = new RoutePoint(fromLevel, fromX),
                To = new RoutePoint(toLevel, toX),
                UserClass = "other",
            }));

        [Fact(DisplayName = "a build command gives a new graph equal to one built from the new state")]
        public void BuildGivesFreshGraph()
        {
            var (engine, recorder) = TestEngine();
            var first = engine.Step(RoutingTowers.FullSiteTower(), Array.Empty<QueuedCommand>(), 1);
            var firstGraph = first.Graph;
            Assert.Null(firstGraph.NodeAtCell(1, 42));
            var build = new BuildShaftCommand { ShaftType = "standard", X = 40, Bottom = 1, Top = 10 };
            var built = engine.Step(first.State, new[] { Queued(build) }, 1, firstGraph);
            Assert.True(built.Results[0].Ok);
            Assert.NotSame(firstGraph, built.Graph);
            Assert.NotNull(built.Graph.NodeAtCell(1, 42));
            AssertSameAsFresh(built.State, built.Graph);
            // The systems of the step after the command run with the new graph.
            Assert.Same(built.Graph, recorder.Graphs[recorder.Graphs.Count - 1]);
        }

        [Fact(DisplayName = "a demolish command drops the stair and keeps the escalator beside it")]
        public void DemolishGivesFreshGraph()
        {
            var (engine, _) = TestEngine();
            var state = TowerWithShaft();
            var escalator = RoutingTowers.AddFlight(state, "escalator", 100, 2);
            RoutingTowers.AddFlight(state, "stairs", 100, 3);
            var first = engine.Step(state, Array.Empty<QueuedCommand>(), 0);
            Assert.Equal(new[] { "2:escalator", "4:stairs" }, TransportGraphTests.NeighbourCells(first.Graph, 3, 104, "other"));
            var after = engine.Step(first.State, new[] { Queued(new DemolishCommand { Target = new DemolishTransport { Id = escalator } }) }, 0);
            Assert.NotSame(first.Graph, after.Graph);
            Assert.Equal(new[] { "4:stairs" }, TransportGraphTests.NeighbourCells(after.Graph, 3, 104, "other"));
            Assert.Null(after.Graph.NodeAtCell(2, 104));
            AssertSameAsFresh(after.State, after.Graph);
        }

        [Fact(DisplayName = "a stop change removes a stop and brings it back")]
        public void StopChangesGiveFreshGraph()
        {
            var (engine, _) = TestEngine();
            var state = TowerWithShaft();
            var off = engine.Step(state, new[] { Queued(SetStops("s1", 1, 3, 4, 5, 6, 7, 8, 9, 10)) }, 0);
            Assert.Null(off.Graph.NodeAtCell(2, 42));
            AssertSameAsFresh(off.State, off.Graph);
            var offGraph = off.Graph;
            var on = engine.Step(off.State, new[] { Queued(SetStops("s1", 1, 2, 3, 4, 5, 6, 7, 8, 9, 10)) }, 0);
            Assert.NotSame(offGraph, on.Graph);
            Assert.NotNull(on.Graph.NodeAtCell(2, 42));
            AssertSameAsFresh(on.State, on.Graph);
        }

        [Fact(DisplayName = "steps without a layout change reuse the graph, with or without an accepted command")]
        public void ReusesWithoutLayoutChange()
        {
            var (engine, recorder) = TestEngine();
            var first = engine.Step(TowerWithShaft(), Array.Empty<QueuedCommand>(), 3);
            var graph = first.Graph;
            Assert.Same(graph, engine.Step(first.State, Array.Empty<QueuedCommand>(), 10).Graph);
            Assert.Same(graph, engine.Step(first.State, new[] { Queued(new SetPriceCommand { UnitId = "u1", Price = 1 }) }, 2).Graph);
            Assert.Same(graph, engine.Step(first.State, Array.Empty<QueuedCommand>(), 2, graph).Graph);
            Assert.Same(graph, engine.RunDays(first.State, 1).Graph);
            Assert.All(recorder.Graphs, used => Assert.Same(graph, used));
        }

        [Fact(DisplayName = "a rejected layout command keeps the graph")]
        public void RejectedLayoutCommandKeepsGraph()
        {
            var (engine, _) = TestEngine();
            var first = engine.Step(TowerWithShaft(), Array.Empty<QueuedCommand>(), 1);
            var bad = new BuildShaftCommand { ShaftType = "standard", X = 40, Bottom = 1, Top = 500 };
            var result = engine.Step(first.State, new[] { Queued(bad) }, 1);
            Assert.False(result.Results[0].Ok);
            Assert.Equal("OUT_OF_BOUNDS", result.Results[0].Error);
            Assert.Same(first.Graph, result.Graph);
        }

        [Fact(DisplayName = "routes are the same on a reused graph and on a graph built fresh")]
        public void RoutesMatchFreshGraph()
        {
            var (engine, _) = TestEngine();
            var first = engine.Step(TowerWithShaft(), Array.Empty<QueuedCommand>(), 1);
            var reused = engine.Step(first.State, Array.Empty<QueuedCommand>(), 30).Graph;
            Assert.Same(first.Graph, reused);
            var fresh = new TransportGraph(first.State);
            Assert.Equal(PlanJson(fresh, first.State, 1, 300, 9, 10), PlanJson(reused, first.State, 1, 300, 9, 10));
            Assert.NotEqual("null", PlanJson(reused, first.State, 1, 300, 9, 10));

            var changed = engine.Step(first.State, new[] { Queued(SetStops("s1", 1, 9)) }, 5).Graph;
            var freshAfter = new TransportGraph(first.State);
            Assert.Equal(PlanJson(freshAfter, first.State, 1, 300, 9, 10), PlanJson(changed, first.State, 1, 300, 9, 10));
            Assert.Equal(PlanJson(freshAfter, first.State, 1, 300, 5, 10), PlanJson(changed, first.State, 1, 300, 5, 10));
            Assert.Equal("null", PlanJson(changed, first.State, 1, 300, 5, 10));
        }

        [Fact(DisplayName = "a returned state whose shafts were changed in place gets a new graph")]
        public void ShaftsChangedInPlace()
        {
            var (engine, _) = TestEngine();
            var first = engine.Step(TowerWithShaft(), Array.Empty<QueuedCommand>(), 1);
            var firstGraph = first.Graph;
            foreach (var id in first.State.Shafts.Keys.ToList()) first.State.Shafts.Remove(id);
            var next = engine.Step(first.State, Array.Empty<QueuedCommand>(), 1);
            Assert.NotSame(firstGraph, next.Graph);
            Assert.Null(next.Graph.NodeAtCell(1, 42));
        }

        [Fact(DisplayName = "a returned state whose rows were changed in place gets a new graph")]
        public void RowsChangedInPlace()
        {
            var (engine, _) = TestEngine();
            var first = engine.Step(TowerWithShaft(), Array.Empty<QueuedCommand>(), 1);
            var firstGraph = first.Graph;
            first.State.Grid.Levels["1"].Occupants = new List<OccupantSpan>();
            Assert.NotSame(firstGraph, engine.Step(first.State, Array.Empty<QueuedCommand>(), 1).Graph);
        }

        [Fact(DisplayName = "a returned state whose stops are listed the same way keeps its graph")]
        public void StopsRelisted()
        {
            var (engine, _) = TestEngine();
            var first = engine.Step(TowerWithShaft(), Array.Empty<QueuedCommand>(), 1);
            var firstGraph = first.Graph;
            foreach (var shaft in first.State.Shafts.Values) shaft.Stops = new List<double>(shaft.Stops);
            Assert.Same(firstGraph, engine.Step(first.State, Array.Empty<QueuedCommand>(), 1).Graph);
        }

        [Fact(DisplayName = "a returned state whose shaft lost a stop gets a new graph")]
        public void StopLostInPlace()
        {
            var (engine, _) = TestEngine();
            var first = engine.Step(TowerWithShaft(), Array.Empty<QueuedCommand>(), 1);
            var firstGraph = first.Graph;
            foreach (var shaft in first.State.Shafts.Values) shaft.Stops = shaft.Stops.Skip(1).ToList();
            Assert.NotSame(firstGraph, engine.Step(first.State, Array.Empty<QueuedCommand>(), 1).Graph);
        }

        [Fact(DisplayName = "a graph a system rebuilt for ruins is kept on the next step")]
        public void KeepsGraphRebuiltBySystem()
        {
            // TS takes the inputs again when the grid object changed in the step, so the graph the
            // bomb rebuilt is kept; the C# grid changes in place and must give the same answer.
            var (engine, recorder) = TestEngine();
            var first = engine.Step(TowerWithShaft(), Array.Empty<QueuedCommand>(), 1);
            var graph = first.Graph;
            recorder.RuinsAtStep = first.State.Step + 1;
            var revision = graph.Revision;
            var hit = engine.Step(first.State, Array.Empty<QueuedCommand>(), 2);
            Assert.Same(graph, hit.Graph);
            Assert.Equal(revision + 1, graph.Revision);
            AssertSameAsFresh(hit.State, graph);
            Assert.Same(graph, engine.Step(hit.State, Array.Empty<QueuedCommand>(), 1).Graph);
        }

        [Fact(DisplayName = "engines keep their graphs apart")]
        public void EnginesKeepGraphsApart()
        {
            var (one, _) = TestEngine();
            var (two, _) = TestEngine();
            var state = TowerWithShaft();
            var first = one.Step(state, Array.Empty<QueuedCommand>(), 1);
            Assert.NotSame(first.Graph, two.Step(state, Array.Empty<QueuedCommand>(), 1).Graph);
        }
    }
}
