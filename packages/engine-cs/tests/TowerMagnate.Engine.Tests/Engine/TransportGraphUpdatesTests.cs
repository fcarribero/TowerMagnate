using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of routing/transport-graph-updates.test.ts.</summary>
    public class TransportGraphUpdatesTests
    {
        private const double ShaftX = 100;
        private static readonly double Column = ShaftX + Math.Floor(Balance.UnitCatalog["standard-elevator"].Width / 2);

        private static TowerState TowerWithShaft()
        {
            var plan = TowerBuilder.PlainTowerPlan(6, 0, 374);
            plan.Shafts = new List<PlannedShaft> { new PlannedShaft { Type = "standard", X = ShaftX, Bottom = 1, Top = 5 } };
            return TowerBuilder.BuildTower(plan).State;
        }

        private static (TowerState State, TransportGraph Graph) GraphAfter(TowerState state, Command command)
        {
            var result = Step.Run(state.Clone(), new[] { new QueuedCommand { Id = "c1", Command = command } }, 0);
            Assert.True(result.Results[0].Ok);
            return (result.State, result.Graph);
        }

        private static Command SetStops(TowerState state, params double[] stops)
        {
            var shaft = state.Shafts["s1"];
            return new ConfigureShaftCommand
            {
                ShaftId = shaft.Id,
                Stops = stops.ToList(),
                CarHomes = shaft.Cars.Select(car => stops[0]).ToList(),
                Schedule = Shafts.DefaultSchedule(),
            };
        }

        private static List<string>? KindsAt(TransportGraph graph, double level, double x, string userClass = "other")
        {
            var node = graph.NodeAtCell(level, x);
            if (node == null) return null;
            var kinds = graph.Neighbours(node.Id, userClass)
                .Select(link => JsNumber.ToJsString(graph.Node(link.To).Level) + ":" + link.Kind)
                .ToList();
            JsArray.SortStrings(kinds);
            return kinds;
        }

        [Fact(DisplayName = "drops the neighbours of a demolished stair")]
        public void DemolishedStair()
        {
            var state = TowerWithShaft();
            var id = RoutingTowers.AddFlight(state, "stairs", 40, 2);
            Assert.Equal(new[] { "3:stairs" }, KindsAt(new TransportGraph(state), 2, 44));
            var (_, graph) = GraphAfter(state, new DemolishCommand { Target = new DemolishTransport { Id = id } });
            Assert.Null(graph.NodeAtCell(2, 44));
            Assert.Null(graph.NodeAtCell(3, 44));
        }

        [Fact(DisplayName = "drops the neighbours of a demolished escalator and keeps the stair beside it")]
        public void DemolishedEscalator()
        {
            var state = TowerWithShaft();
            var escalator = RoutingTowers.AddFlight(state, "escalator", 40, 2);
            RoutingTowers.AddFlight(state, "stairs", 40, 3);
            Assert.Equal(new[] { "2:escalator", "4:stairs" }, KindsAt(new TransportGraph(state), 3, 44));
            var (_, graph) = GraphAfter(state, new DemolishCommand { Target = new DemolishTransport { Id = escalator } });
            Assert.Equal(new[] { "4:stairs" }, KindsAt(graph, 3, 44));
            Assert.Null(KindsAt(graph, 2, 44));
        }

        [Fact(DisplayName = "drops every stop of a demolished shaft")]
        public void DemolishedShaft()
        {
            var state = TowerWithShaft();
            Assert.Equal(4, KindsAt(new TransportGraph(state), 1, Column)!.Count);
            var (_, graph) = GraphAfter(state, new DemolishCommand { Target = new DemolishShaft { Id = "s1" } });
            Assert.Null(graph.NodeAtCell(1, Column));
            Assert.Null(graph.NodeAtCell(3, Column));
        }

        [Fact(DisplayName = "removes a stop switched off and brings it back when switched on")]
        public void StopOffAndOn()
        {
            var state = TowerWithShaft();
            var off = GraphAfter(state, SetStops(state, 1, 3, 4, 5));
            Assert.Null(off.Graph.NodeAtCell(2, Column));
            Assert.Equal(new[] { "3:standard", "4:standard", "5:standard" }, KindsAt(off.Graph, 1, Column));

            var on = GraphAfter(off.State, SetStops(off.State, 1, 2, 3, 4, 5));
            Assert.Equal(new[] { "2:standard", "3:standard", "4:standard", "5:standard" }, KindsAt(on.Graph, 1, Column));
        }

        [Fact(DisplayName = "keeps two stops linked and leaves a single stop without links")]
        public void TwoStopsAndOne()
        {
            var state = TowerWithShaft();
            var two = GraphAfter(state, SetStops(state, 2, 5));
            Assert.Equal(new[] { "5:standard" }, KindsAt(two.Graph, 2, Column));
            Assert.Equal(new[] { "2:standard" }, KindsAt(two.Graph, 5, Column));

            var one = GraphAfter(state, SetStops(state, 3));
            Assert.Empty(KindsAt(one.Graph, 3, Column)!);
        }

        [Fact(DisplayName = "uses the shaft stops when a graph is built from state")]
        public void StopsFromState()
        {
            var state = TowerWithShaft();
            var configured = CommandTestKit.Accept(state, SetStops(state, 1, 5)).State;
            var graph = new TransportGraph(configured);
            Assert.Equal(new[] { "5:standard" }, KindsAt(graph, 1, Column));
        }
    }

    /// <summary>Runs alone, after the parallel tests, so other tests do not slow the timing down.</summary>
    [Collection(TimingCollection.Name)]
    public class TransportGraphTimingTests
    {
        [Trait("Category", "Timing")]
        [Trait("Category", "Slow")]
        [Fact(DisplayName = "rebuilds the 100-floor tower in under 50 ms (median of 3)")]
        public void RebuildTime()
        {
            var state = RoutingTowers.HundredFloorTower();
            var graph = new TransportGraph(state);
            Assert.True(FastestRun.MedianRunMillis(() => graph.Rebuild(state)) < 50);
        }
    }
}
