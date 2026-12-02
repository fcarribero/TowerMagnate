using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of routing/transport-graph.test.ts.</summary>
    public class TransportGraphTests
    {
        private static BuiltTower Tower(double floors, params PlannedShaft[] shafts)
        {
            var plan = TowerBuilder.PlainTowerPlan(floors, 0, 374);
            plan.Shafts = shafts.ToList();
            return TowerBuilder.BuildTower(plan);
        }

        private static double Half(string type) => Math.Floor(Balance.UnitCatalog[type].Width / 2);

        /// <summary>Each neighbour as "level:kind", sorted.</summary>
        internal static List<string> NeighbourCells(TransportGraph graph, double level, double x, string userClass)
        {
            var node = graph.NodeAtCell(level, x) ?? throw new InvalidOperationException("No node at " + level + ":" + x);
            var cells = graph.Neighbours(node.Id, userClass)
                .Select(link => JsNumber.ToJsString(graph.Node(link.To).Level) + ":" + link.Kind)
                .ToList();
            JsArray.SortStrings(cells);
            return cells;
        }

        private static void AssertSpans(IEnumerable<(double X0, double X1)> expected, List<ColumnSpan> actual) =>
            Assert.Equal(expected.ToList(), actual.Select(span => (span.X0, span.X1)).ToList());

        [Fact(DisplayName = "joins floor and lobby cells into one run per level")]
        public void JoinsFloorAndLobby()
        {
            var state = Tower(3).State;
            AssertSpans(new[] { (0.0, 374.0) }, WalkableRuns.RunsOn(state, 1));
        }

        [Fact(DisplayName = "splits a run at ruins")]
        public void SplitsAtRuins()
        {
            var state = Tower(3).State;
            state.Grid.Levels["2"].Occupants.Add(new OccupantSpan { X0 = 10, X1 = 12, Occupant = new RuinsOccupant() });
            AssertSpans(new[] { (0.0, 9.0), (13.0, 374.0) }, WalkableRuns.RunsOn(state, 2));
        }

        [Fact(DisplayName = "walks past the bottom row of a tall unit and is blocked by its upper row")]
        public void TallUnitRows()
        {
            var plan = TowerBuilder.PlainTowerPlan(4, 0, 374);
            plan.Units.Add(new PlannedUnit { Type = "cinema", Level = 2, X = 20 });
            var state = TowerBuilder.BuildTower(plan).State;
            var width = Balance.UnitCatalog["cinema"].Width;
            AssertSpans(new[] { (0.0, 374.0) }, WalkableRuns.RunsOn(state, 2));
            AssertSpans(new[] { (0.0, 19.0), (20 + width, 374.0) }, WalkableRuns.RunsOn(state, 3));
        }

        [Fact(DisplayName = "links the two ends of stairs at x + 4 for everyone")]
        public void LinksStairs()
        {
            var state = Tower(5).State;
            RoutingTowers.AddFlight(state, "stairs", 40, 2);
            var graph = new TransportGraph(state);
            Assert.Equal(new[] { "3:stairs" }, NeighbourCells(graph, 2, 44, "other"));
            Assert.Equal(new[] { "2:stairs" }, NeighbourCells(graph, 3, 44, "maid"));
        }

        [Fact(DisplayName = "keeps maids off escalators")]
        public void MaidsOffEscalators()
        {
            var state = Tower(5).State;
            RoutingTowers.AddFlight(state, "escalator", 40, 2);
            var graph = new TransportGraph(state);
            Assert.Equal(new[] { "3:escalator" }, NeighbourCells(graph, 2, 44, "other"));
            Assert.Empty(NeighbourCells(graph, 2, 44, "maid"));
        }

        [Fact(DisplayName = "chains flights on consecutive levels through one shared node")]
        public void ChainsFlights()
        {
            var state = Tower(5).State;
            RoutingTowers.AddFlight(state, "stairs", 40, 2);
            RoutingTowers.AddFlight(state, "stairs", 40, 3);
            var graph = new TransportGraph(state);
            Assert.Equal(new[] { "2:stairs", "4:stairs" }, NeighbourCells(graph, 3, 44, "other"));
        }

        [Fact(DisplayName = "links every pair of stops of a standard shaft and counts the floors between them")]
        public void LinksEveryPairOfStops()
        {
            var built = Tower(6, new PlannedShaft { Type = "standard", X = 100, Bottom = 1, Top = 4 });
            var graph = new TransportGraph(built.State);
            var column = 100 + Half("standard-elevator");
            Assert.Equal(new[] { "2:standard", "3:standard", "4:standard" }, NeighbourCells(graph, 1, column, "other"));
            var top = graph.NodeAtCell(4, column);
            var links = graph.Neighbours(graph.NodeAtCell(1, column)?.Id ?? -1, "other");
            var link = links.FirstOrDefault(candidate => candidate.To == top?.Id);
            Assert.NotNull(link);
            Assert.Equal(built.ShaftIds[0], link!.Via);
            Assert.Equal(3, link.Floors);
            Assert.False(link.WorkersOnly);
        }

        [Fact(DisplayName = "counts floors across the ground level without a level 0")]
        public void CountsFloorsAcrossGround()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 374);
            plan.Floors.Add(new PlannedFloors { From = -2, To = -1, X0 = 0, X1 = 374 });
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 100, Bottom = -2, Top = 2 });
            var state = TowerBuilder.BuildTower(plan).State;
            var graph = new TransportGraph(state);
            var column = 100 + Half("standard-elevator");
            var node = graph.NodeAtCell(-2, column);
            var toTwo = graph.Neighbours(node?.Id ?? -1, "other").FirstOrDefault(link => graph.Node(link.To).Level == 2);
            Assert.Equal(3, toTwo?.Floors);
        }

        [Fact(DisplayName = "tags service shaft links as workers only")]
        public void ServiceWorkersOnly()
        {
            var state = Tower(4, new PlannedShaft { Type = "service", X = 150, Bottom = 1, Top = 3 }).State;
            var graph = new TransportGraph(state);
            var column = 150 + Half("service-elevator");
            Assert.Equal(new[] { "2:service", "3:service" }, NeighbourCells(graph, 1, column, "maid"));
            Assert.Equal(new[] { "2:service", "3:service" }, NeighbourCells(graph, 1, column, "worker"));
            Assert.Empty(NeighbourCells(graph, 1, column, "other"));
            var link = graph.Neighbours(graph.NodeAtCell(1, column)?.Id ?? -1, "maid")[0];
            Assert.True(link.WorkersOnly);
        }

        [Fact(DisplayName = "stops an express shaft only on basements, level 1 and sky lobbies")]
        public void ExpressStops()
        {
            var state = Tower(31, new PlannedShaft { Type = "express", X = 200, Bottom = 1, Top = 30 }).State;
            var graph = new TransportGraph(state);
            var column = 200 + Half("express-elevator");
            Assert.Equal(new[] { "15:express", "30:express" }, NeighbourCells(graph, 1, column, "other"));
            Assert.Null(graph.NodeAtCell(7, column));
        }

        [Fact(DisplayName = "drops a disabled stop and brings it back when it is enabled again")]
        public void DisabledStop()
        {
            var built = Tower(5, new PlannedShaft { Type = "standard", X = 100, Bottom = 1, Top = 4 });
            var state = built.State;
            var column = 100 + Half("standard-elevator");
            var graph = new TransportGraph(state);
            var shaftId = built.ShaftIds[0];

            var withoutTwo = new Dictionary<string, List<double>> { [shaftId] = new List<double> { 1, 3, 4 } };
            graph.Rebuild(state, withoutTwo);
            Assert.Equal(new[] { "3:standard", "4:standard" }, NeighbourCells(graph, 1, column, "other"));
            Assert.Null(graph.NodeAtCell(2, column));

            graph.Rebuild(state);
            Assert.Equal(3, NeighbourCells(graph, 1, column, "other").Count);
        }

        [Fact(DisplayName = "ignores stops outside the shaft and a shaft with one stop has no links")]
        public void IgnoresOutsideStops()
        {
            var built = Tower(5, new PlannedShaft { Type = "standard", X = 100, Bottom = 2, Top = 4 });
            var column = 100 + Half("standard-elevator");
            var stops = new Dictionary<string, List<double>> { [built.ShaftIds[0]] = new List<double> { 1, 3, 9 } };
            var graph = new TransportGraph(built.State, stops);
            Assert.Empty(NeighbourCells(graph, 3, column, "other"));
        }

        [Fact(DisplayName = "forgets a transport after it is demolished")]
        public void ForgetsDemolished()
        {
            var state = Tower(5).State;
            RoutingTowers.AddFlight(state, "stairs", 40, 2);
            var graph = new TransportGraph(state);
            Assert.NotNull(graph.NodeAtCell(2, 44));
            state.Transports = new JsRecord<Transport>();
            graph.Rebuild(state);
            Assert.Null(graph.NodeAtCell(2, 44));
        }

        [Fact(DisplayName = "puts the street entrances at both ends of the main lobby")]
        public void StreetEntrances()
        {
            var state = Tower(2).State;
            var graph = new TransportGraph(state);
            Assert.Equal(new[] { "street-entrance" }, graph.NodeAtCell(1, 0)?.Roles);
            Assert.Equal(new[] { "street-entrance" }, graph.NodeAtCell(1, 374)?.Roles);
        }

        [Fact(DisplayName = "puts the subway entrance on the top row of the station")]
        public void SubwayEntrance()
        {
            var plan = TowerBuilder.PlainTowerPlan(2, 0, 374);
            plan.Floors.Add(new PlannedFloors { From = -9, To = -7, X0 = 0, X1 = 374 });
            plan.Units.Add(new PlannedUnit { Type = "subway-station", Level = -9, X = 60 });
            var state = TowerBuilder.BuildTower(plan).State;
            var graph = new TransportGraph(state);
            var column = 60 + Half("subway-station");
            Assert.Equal(new[] { "subway-entrance" }, graph.NodeAtCell(-7, column)?.Roles);
        }

        [Fact(DisplayName = "puts nodes of the same run in the same run and nodes of split runs apart")]
        public void SplitRuns()
        {
            var state = Tower(4, new PlannedShaft { Type = "standard", X = 100, Bottom = 1, Top = 3 }).State;
            RoutingTowers.AddFlight(state, "stairs", 300, 2);
            state.Grid.Levels["2"].Occupants.Add(new OccupantSpan { X0 = 200, X1 = 205, Occupant = new RuinsOccupant() });
            var graph = new TransportGraph(state);
            var shaftNode = graph.NodeAtCell(2, 102);
            var flightNode = graph.NodeAtCell(2, 304);
            Assert.NotEqual(shaftNode?.Run, flightNode?.Run);
            Assert.Contains(shaftNode!.Id, graph.Run(shaftNode.Run).Nodes);
        }

        [Fact(DisplayName = "rebuilds a 100-floor tower with 12 shafts")]
        public void RebuildsHundredFloorTower()
        {
            var state = RoutingTowers.HundredFloorTower();
            var graph = new TransportGraph(state);
            var before = graph.NodeAtCell(2, 8)?.Id;
            graph.Rebuild(state);
            Assert.Equal(before, graph.NodeAtCell(2, 8)?.Id);
            Assert.NotNull(graph.NodeAtCell(2, 8));
            Assert.True(graph.Neighbours(before ?? -1, "other").Count > 0);
        }

        [Fact(DisplayName = "answers a neighbour lookup with the same array every time")]
        public void SameNeighbourList()
        {
            var graph = new TransportGraph(RoutingTowers.HundredFloorTower());
            var node = graph.NodeAtCell(2, 8);
            var id = node?.Id ?? -1;
            Assert.Same(graph.Neighbours(id, "other"), graph.Neighbours(id, "other"));
        }
    }
}
