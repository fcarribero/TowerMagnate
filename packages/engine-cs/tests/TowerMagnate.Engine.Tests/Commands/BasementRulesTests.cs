using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of commands/basement-rules.test.ts.</summary>
    public class BasementRulesTests
    {
        private static TowerState SiteTower()
        {
            var tower = CommandTestKit.FullSiteTower();
            tower.Money = 99_999_999;
            tower.Stars = 6;
            return tower;
        }

        private static Command Build(string unitType, double x, double level) =>
            new BuildUnitCommand { UnitType = unitType, X = x, Level = level };

        private static TowerState Placed(TowerState tower, string unitType, double x, double level) =>
            CommandTestKit.Accept(tower, Build(unitType, x, level)).State;

        private static string? ErrorFor(TowerState tower, string unitType, double x, double level) =>
            CommandTestKit.Rejection(tower, Build(unitType, x, level));

        private static TowerState DemolishUnitAt(TowerState tower, double x, double level)
        {
            var unit = tower.Units.Values.FirstOrDefault(other => other.X == x && other.Level == level)
                ?? throw new InvalidOperationException("No unit at " + x + ", " + level);
            return CommandTestKit.Accept(tower, new DemolishCommand { Target = new DemolishUnit { Id = unit.Id } }).State;
        }

        private static List<(double X, double Level)> Cells(IEnumerable<Unit> units) =>
            units.Select(unit => (unit.X, unit.Level)).ToList();

        // basement-only units (C-08)

        [Fact(DisplayName = "rejects them above ground")]
        public void RejectsAboveGround()
        {
            Assert.Equal("BASEMENT_ONLY", ErrorFor(SiteTower(), "parking-ramp", 0, 5));
            Assert.Equal("BASEMENT_ONLY", ErrorFor(SiteTower(), "parking-space", 0, 5));
            Assert.Equal("BASEMENT_ONLY", ErrorFor(SiteTower(), "recycling-center", 0, 5));
        }

        [Fact(DisplayName = "accepts them in a basement")]
        public void AcceptsInBasement()
        {
            Assert.NotNull(CommandTestKit.Accept(SiteTower(), Build("recycling-center", 0, -4)).State);
        }

        [Fact(DisplayName = "lets fast food go on S1")]
        public void FastFoodOnS1()
        {
            Assert.NotNull(CommandTestKit.Accept(SiteTower(), Build("fast-food", 0, -1)).State);
        }

        // parking ramps (C-47)

        [Fact(DisplayName = "builds a ramp on any basement level, connected or not")]
        public void RampOnAnyBasementLevel()
        {
            Assert.NotNull(CommandTestKit.Accept(SiteTower(), Build("parking-ramp", 0, -2)).State);
            var tower = Placed(SiteTower(), "parking-ramp", 10, -1);
            Assert.NotNull(CommandTestKit.Accept(tower, Build("parking-ramp", 40, -2)).State);
            Assert.NotNull(CommandTestKit.Accept(tower, Build("parking-ramp", 10, -3)).State);
            Assert.NotNull(ErrorFor(tower, "parking-ramp", 10, -1));
        }

        [Fact(DisplayName = "connects ramps on S1 and each ramp right below a connected one in its column")]
        public void ConnectsRamps()
        {
            var tower = Placed(SiteTower(), "parking-ramp", 10, -1);
            tower = Placed(tower, "parking-ramp", 10, -2);
            tower = Placed(tower, "parking-ramp", 10, -4);
            tower = Placed(tower, "parking-ramp", 40, -2);
            Assert.Equal(new List<(double, double)> { (10, -1), (10, -2) }, Cells(Parking.ConnectedRamps(tower)));
            Assert.Equal(2, UnitConnections.DisconnectedUnits(tower).Count);
        }

        [Fact(DisplayName = "allows at most 9 ramps")]
        public void AtMostNineRamps()
        {
            var tower = SiteTower();
            for (double level = -1; level >= -9; level -= 1) tower = Placed(tower, "parking-ramp", 0, level);
            Assert.Equal(9, tower.Units.Count);
            Assert.NotNull(ErrorFor(tower, "parking-ramp", 0, -10));
        }

        // parking spaces (C-48)

        [Fact(DisplayName = "can be built anywhere in the basement, and only those reaching a connected ramp count")]
        public void SpacesAnywhereOnlyConnectedCount()
        {
            var tower = Placed(SiteTower(), "parking-ramp", 0, -1);
            tower = Placed(tower, "parking-space", 40, -1);
            tower = Placed(tower, "parking-space", 16, -2);
            tower = Placed(tower, "parking-space", 16, -1);
            Assert.Equal(new List<(double, double)> { (16, -1) }, Cells(Parking.ConnectedSpaces(tower)));
            Assert.Equal(2, UnitConnections.DisconnectedUnits(tower).Count);
        }

        [Fact(DisplayName = "do not connect through a ramp that has no way up to S1")]
        public void NoConnectionThroughLooseRamp()
        {
            var tower = Placed(SiteTower(), "parking-ramp", 0, -3);
            tower = Placed(tower, "parking-space", 16, -3);
            Assert.Empty(Parking.ConnectedSpaces(tower));
            Assert.Equal(2, UnitConnections.DisconnectedUnits(tower).Count);
        }

        [Fact(DisplayName = "chain from the ramp to either side")]
        public void ChainToEitherSide()
        {
            var tower = Placed(SiteTower(), "parking-ramp", 20, -1);
            tower = Placed(tower, "parking-space", 16, -1);
            tower = Placed(tower, "parking-space", 12, -1);
            tower = Placed(tower, "parking-space", 36, -1);
            Assert.Equal(3, Parking.ConnectedSpaces(tower).Count);
        }

        [Fact(DisplayName = "stay in place but disconnected when a demolition cuts the chain, and reconnect when bridged")]
        public void CutAndBridge()
        {
            var tower = Placed(SiteTower(), "parking-ramp", 0, -1);
            foreach (var x in new double[] { 16, 20, 24 }) tower = Placed(tower, "parking-space", x, -1);
            tower = DemolishUnitAt(tower, 20, -1);
            Assert.Equal(new List<double> { 16 }, Parking.ConnectedSpaces(tower).Select(space => space.X).ToList());
            Assert.Equal(2, tower.Units.Values.Count(unit => unit.Type == "parking-space"));
            tower = Placed(tower, "parking-space", 20, -1);
            Assert.Equal(3, Parking.ConnectedSpaces(tower).Count);
        }

        // recycling centers (C-49)

        [Fact(DisplayName = "lets the first one go on any basement level")]
        public void FirstRecyclingAnywhere()
        {
            Assert.NotNull(CommandTestKit.Accept(SiteTower(), Build("recycling-center", 100, -6)).State);
        }

        [Fact(DisplayName = "wants later ones next to an existing one")]
        public void LaterRecyclingAdjacent()
        {
            var tower = Placed(SiteTower(), "recycling-center", 30, -3);
            Assert.Equal("RECYCLING_NOT_ADJACENT", ErrorFor(tower, "recycling-center", 150, -3));
            Assert.Equal("RECYCLING_NOT_ADJACENT", ErrorFor(tower, "recycling-center", 56, -3));
            Assert.Equal("RECYCLING_NOT_ADJACENT", ErrorFor(tower, "recycling-center", 30, -6));
            Assert.Equal("RECYCLING_NOT_ADJACENT", ErrorFor(tower, "recycling-center", 60, -5));
        }

        [Fact(DisplayName = "accepts a neighbor on the right, on the left, directly below and below at an offset")]
        public void AcceptsNeighbors()
        {
            var tower = Placed(SiteTower(), "recycling-center", 30, -3);
            Assert.NotNull(CommandTestKit.Accept(tower, Build("recycling-center", 55, -3)).State);
            Assert.NotNull(CommandTestKit.Accept(tower, Build("recycling-center", 5, -3)).State);
            Assert.NotNull(CommandTestKit.Accept(tower, Build("recycling-center", 30, -5)).State);
            Assert.NotNull(CommandTestKit.Accept(tower, Build("recycling-center", 50, -5)).State);
        }

        [Fact(DisplayName = "treats the next one as the first when all are demolished")]
        public void NextIsFirstWhenAllDemolished()
        {
            var tower = Placed(SiteTower(), "recycling-center", 0, -3);
            tower = DemolishUnitAt(tower, 0, -3);
            Assert.NotNull(CommandTestKit.Accept(tower, Build("recycling-center", 100, -6)).State);
        }

        // subway station (C-50)

        [Fact(DisplayName = "needs its bottom row on S9")]
        public void SubwayOnS9()
        {
            Assert.Equal("SUBWAY_POSITION", ErrorFor(SiteTower(), "subway-station", 0, -8));
            Assert.NotNull(CommandTestKit.Accept(SiteTower(), Build("subway-station", 0, -9)).State);
        }

        [Fact(DisplayName = "never builds on S10")]
        public void NeverOnS10()
        {
            Assert.Equal("LEVEL_RESERVED", ErrorFor(SiteTower(), "fast-food", 0, -10));
        }

        // cathedral (C-26, C-51)

        [Fact(DisplayName = "needs its bottom row on 101")]
        public void CathedralOn101()
        {
            Assert.Equal("CATHEDRAL_POSITION", ErrorFor(SiteTower(), "cathedral", 0, 100));
            Assert.NotNull(CommandTestKit.Accept(SiteTower(), Build("cathedral", 0, 101)).State);
        }

        [Fact(DisplayName = "needs structure on all 28 cells of level 100")]
        public void CathedralNeedsStructure()
        {
            var tower = SiteTower();
            Grid.ClearStructure(tower.Grid, 100, 10, 10);
            Assert.Equal("NO_SUPPORT", ErrorFor(tower, "cathedral", 0, 101));
        }

        [Fact(DisplayName = "leaves levels 102 to 104 to the cathedral")]
        public void LevelsAboveCathedral()
        {
            Assert.Equal("CATHEDRAL_LEVEL_ONLY", ErrorFor(SiteTower(), "restaurant", 0, 102));
            Assert.Equal("CATHEDRAL_LEVEL_ONLY", ErrorFor(SiteTower(), "restaurant", 0, 104));
        }

        [Fact(DisplayName = "keeps level 101 for the cathedral, floor, stairs, escalators and shaft tops")]
        public void Level101Kept()
        {
            Assert.Equal("CATHEDRAL_LEVEL_ONLY", ErrorFor(SiteTower(), "restaurant", 0, 101));
        }
    }
}
