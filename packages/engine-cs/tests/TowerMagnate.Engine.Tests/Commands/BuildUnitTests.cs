using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of commands/build-unit.test.ts.</summary>
    public class BuildUnitTests
    {
        private static TowerState TowerWithMainLobby(double x0, double x1)
        {
            var tower = State.CreateTower(1);
            Grid.SetStructure(tower.Grid, 1, x0, x1, "lobby");
            tower.Grid.MainLobbyHeight = 1;
            tower.Stars = 6;
            return tower;
        }

        /// <summary>Lobby across the whole site, floors 2 to 101 and basements S1 to S9 under it.</summary>
        private static TowerState FullSiteTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(100, 0, 374);
            plan.Floors.Add(new PlannedFloors { From = 101, To = 101, X0 = 0, X1 = 374 });
            plan.Floors.Add(new PlannedFloors { From = -9, To = -1, X0 = 0, X1 = 374 });
            var state = TowerBuilder.BuildTower(plan).State;
            state.Money = 99_999_999;
            state.Stars = 6;
            return state;
        }

        private static Command Unit(string unitType, double x, double level) =>
            new BuildUnitCommand { UnitType = unitType, X = x, Level = level };

        private static CommandRun Run(TowerState tower, Command command) => CommandTestKit.Run(tower, command);

        private static string? Rejection(TowerState tower, Command command) => CommandTestKit.Rejection(tower, command);

        private static double Price(string unitType)
        {
            var cost = Balance.UnitCatalog[unitType].Cost;
            if (!(cost is PerUnitCost perUnit)) throw new InvalidOperationException(unitType + " has no unit price");
            return perUnit.Amount;
        }

        private static readonly (string Type, double X, double Level)[] OneOfEach =
        {
            ("office", 0, 2),
            ("condo", 10, 2),
            ("fast-food", 30, 2),
            ("single-room", 50, 2),
            ("double-room", 60, 2),
            ("suite", 70, 2),
            ("housekeeping", 90, 2),
            ("security", 110, 2),
            ("restaurant", 130, 2),
            ("retail-shop", 160, 2),
            ("medical-center", 180, 2),
            ("cinema", 210, 2),
            ("party-hall", 250, 2),
            ("parking-ramp", 0, -1),
            ("parking-space", 16, -1),
            ("recycling-center", 0, -3),
            ("subway-station", 0, -9),
            ("cathedral", 0, 101),
        };

        [Theory(DisplayName = "places a %s at column %i on level %i")]
        [InlineData("office", 0, 2)]
        [InlineData("condo", 10, 2)]
        [InlineData("fast-food", 30, 2)]
        [InlineData("single-room", 50, 2)]
        [InlineData("double-room", 60, 2)]
        [InlineData("suite", 70, 2)]
        [InlineData("housekeeping", 90, 2)]
        [InlineData("security", 110, 2)]
        [InlineData("restaurant", 130, 2)]
        [InlineData("retail-shop", 160, 2)]
        [InlineData("medical-center", 180, 2)]
        [InlineData("cinema", 210, 2)]
        [InlineData("party-hall", 250, 2)]
        [InlineData("parking-ramp", 0, -1)]
        [InlineData("parking-space", 16, -1)]
        [InlineData("recycling-center", 0, -3)]
        [InlineData("subway-station", 0, -9)]
        [InlineData("cathedral", 0, 101)]
        public void PlacesEachType(string unitType, int x, int level)
        {
            var start = FullSiteTower();
            if (unitType == "parking-space") start.Units.Set("u899", Units.NewUnit("u899", "parking-ramp", 0, -1));
            var run = Run(start, Unit(unitType, x, level));
            Assert.Equal("c1", run.Result.Id);
            Assert.True(run.Result.Ok);
            Assert.Equal(0, run.Result.Step);
            Assert.Equal(Price(unitType), run.Result.Cost);
            Assert.Equal(0, run.Result.Refund);
            var placed = run.State.Units.Values.First(other => other.Type == unitType);
            Assert.Equal((unitType, (double)x, (double)level), (placed.Type, placed.X, placed.Level));
        }

        [Fact(DisplayName = "places one of each catalog unit in the same tower")]
        public void PlacesOneOfEach()
        {
            var state = FullSiteTower();
            double spent = 0;
            foreach (var (unitType, x, level) in OneOfEach)
            {
                var outcome = Run(state, Unit(unitType, x, level));
                Assert.True(outcome.Result.Ok);
                state = outcome.State;
                spent += Price(unitType);
            }
            Assert.Equal(18, state.Units.Count);
            Assert.Equal(99_999_999 - spent, state.Money);
        }

        [Fact(DisplayName = "adds floor under an office and charges $44,500")]
        public void AddsFloorUnderOffice()
        {
            var tower = TowerWithMainLobby(0, 20);
            var run = Run(tower, Unit("office", 0, 2));
            Assert.True(run.Result.Ok);
            Assert.Equal(44_500, run.Result.Cost);
            Assert.Equal(tower.Money - 44_500, run.State.Money);
            var span = Assert.Single(run.State.Grid.Levels["2"].Structure);
            Assert.Equal(("floor", 0d, 8d), (span.Kind, span.X0, span.X1));
            var occupant = Assert.IsType<UnitOccupant>(Grid.OccupantAt(run.State.Grid, 2, 8));
            Assert.Equal("u1", occupant.Id);
        }

        [Fact(DisplayName = "charges floor only for bottom-row cells that lack it")]
        public void ChargesFloorForMissingCells()
        {
            var tower = TowerWithMainLobby(0, 40);
            Grid.SetStructure(tower.Grid, 2, 0, 19, "floor");
            var run = Run(tower, Unit("cinema", 0, 2));
            Assert.True(run.Result.Ok);
            Assert.Equal(500_000 + 11 * 500, run.Result.Cost);
            Assert.Null(Grid.StructureAt(run.State.Grid, 3, 5));
            var occupant = Assert.IsType<UnitOccupant>(Grid.OccupantAt(run.State.Grid, 3, 30));
            Assert.Equal("u1", occupant.Id);
        }

        [Fact(DisplayName = "hangs a basement unit from the lobby and floors its bottom row")]
        public void HangsBasementUnit()
        {
            var run = Run(TowerWithMainLobby(0, 20), Unit("fast-food", 0, -1));
            Assert.True(run.Result.Ok);
            Assert.Equal(100_000 + 16 * 500, run.Result.Cost);
            Assert.Equal("floor", Grid.StructureAt(run.State.Grid, -1, 15));
        }

        [Fact(DisplayName = "lets a unit rest on the top row of another unit")]
        public void RestsOnTopRow()
        {
            var tower = TowerWithMainLobby(0, 40);
            var cinema = Run(tower, Unit("cinema", 0, 2)).State;
            var run = Run(cinema, Unit("office", 0, 4));
            Assert.True(run.Result.Ok);
            Assert.Equal(44_500, run.Result.Cost);
        }

        [Fact(DisplayName = "records the unit listed at its appraisal as price with what was paid and when")]
        public void RecordsUnit()
        {
            var tower = TowerWithMainLobby(0, 20);
            tower.Step = 500;
            var state = Run(tower, Unit("office", 3, 2)).State;
            var placed = state.Units["u1"];
            var expected = Units.NewUnit("u1", "office", 3, 2);
            expected.Name = null;
            expected.Appraisal = Appraisal.ComputeAppraisal(tower, "office");
            expected.Price = placed.Appraisal;
            expected.Listed = true;
            expected.Enabled = true;
            expected.ActiveToday = true;
            expected.Hours = null;
            expected.Paid = 44_500;
            expected.PlacedAtStep = 500;
            expected.Used = false;
            expected.Look = Units.LookSeed("u1", 3, 2, 500);
            TestJson.AssertEqual(expected, placed);
            Assert.Equal(placed.Appraisal, placed.Price);
            Assert.Equal(2, state.NextId);
        }

        [Fact(DisplayName = "accepts a balance that exactly covers the cost")]
        public void AcceptsExactBalance()
        {
            var tower = FullSiteTower();
            tower.Money = 40_000;
            var run = Run(tower, Unit("office", 0, 2));
            Assert.True(run.Result.Ok);
            Assert.Equal(0, run.State.Money);
        }

        // rejections leave the tower unchanged

        [Theory(DisplayName = "INVALID_COMMAND for %s")]
        [InlineData("a structure type", "lobby", 0.0, 2.0)]
        [InlineData("a transport type", "stairs", 0.0, 2.0)]
        [InlineData("an unknown type", "castle", 0.0, 2.0)]
        [InlineData("a fractional column", "office", 1.5, 2.0)]
        [InlineData("a missing level", "office", 0.0, double.NaN)]
        public void InvalidCommand(string label, string unitType, double x, double level)
        {
            Assert.NotNull(label);
            Assert.Equal("INVALID_COMMAND", Rejection(FullSiteTower(), Unit(unitType, x, level)));
        }

        [Fact(DisplayName = "CELL_OCCUPIED when overlapping another unit")]
        public void CellOccupiedByUnit()
        {
            var tower = Run(FullSiteTower(), Unit("office", 0, 2)).State;
            Assert.Equal("CELL_OCCUPIED", Rejection(tower, Unit("office", 8, 2)));
        }

        [Fact(DisplayName = "CELL_OCCUPIED over lobby")]
        public void CellOccupiedByLobby()
        {
            var tower = FullSiteTower();
            tower.Grid.MainLobbyHeight = 2;
            Grid.SetStructure(tower.Grid, 2, 0, 4, "lobby");
            Assert.Equal("CELL_OCCUPIED", Rejection(tower, Unit("office", 0, 2)));
        }

        [Fact(DisplayName = "CELL_OCCUPIED when an upper row is taken")]
        public void CellOccupiedUpperRow()
        {
            var tower = Run(FullSiteTower(), Unit("office", 20, 3)).State;
            Assert.Equal("CELL_OCCUPIED", Rejection(tower, Unit("cinema", 0, 2)));
        }

        [Fact(DisplayName = "NO_SUPPORT above ground and in a basement")]
        public void NoSupport()
        {
            var tower = TowerWithMainLobby(0, 20);
            Assert.Equal("NO_SUPPORT", Rejection(tower, Unit("office", 0, 3)));
            Assert.Equal("NO_SUPPORT", Rejection(tower, Unit("office", 15, 2)));
            Assert.Equal("NO_SUPPORT", Rejection(tower, Unit("fast-food", 0, -2)));
        }

        [Theory(DisplayName = "%s")]
        [InlineData("SPANS_GROUND", "cinema", 0, -1)]
        [InlineData("LOBBY_LEVEL_ONLY", "office", 0, 1)]
        [InlineData("LOBBY_LEVEL_ONLY", "fast-food", 0, 1)]
        [InlineData("ABOVE_GROUND_ONLY", "office", 0, -1)]
        [InlineData("ABOVE_GROUND_ONLY", "condo", 0, 101)]
        [InlineData("BASEMENT_ONLY", "parking-ramp", 0, 2)]
        [InlineData("SUBWAY_POSITION", "subway-station", 0, 5)]
        [InlineData("SUBWAY_POSITION", "subway-station", 0, -1)]
        [InlineData("SUBWAY_POSITION", "subway-station", 0, -5)]
        [InlineData("SUBWAY_POSITION", "subway-station", 0, -8)]
        [InlineData("CATHEDRAL_LEVEL_ONLY", "restaurant", 0, 101)]
        [InlineData("CATHEDRAL_LEVEL_ONLY", "cinema", 0, 100)]
        [InlineData("CATHEDRAL_POSITION", "cathedral", 0, 50)]
        [InlineData("LEVEL_RESERVED", "parking-space", 0, -10)]
        [InlineData("OUT_OF_BOUNDS", "office", 370, 2)]
        [InlineData("OUT_OF_BOUNDS", "office", 0, 105)]
        [InlineData("OUT_OF_BOUNDS", "cathedral", 0, 102)]
        public void RejectsWithCode(string code, string unitType, int x, int level)
        {
            Assert.Equal(code, Rejection(FullSiteTower(), Unit(unitType, x, level)));
        }

        [Fact(DisplayName = "NEGATIVE_BALANCE when the balance is below zero")]
        public void NegativeBalance()
        {
            var tower = FullSiteTower();
            tower.Money = -1;
            Assert.Equal("NEGATIVE_BALANCE", Rejection(tower, Unit("office", 0, 2)));
        }

        [Fact(DisplayName = "INSUFFICIENT_FUNDS when the balance is below the cost")]
        public void InsufficientFunds()
        {
            var tower = FullSiteTower();
            tower.Money = 39_999;
            Assert.Equal("INSUFFICIENT_FUNDS", Rejection(tower, Unit("office", 0, 2)));
        }

        [Fact(DisplayName = "INSUFFICIENT_FUNDS when the automatic floor tips the cost over")]
        public void InsufficientFundsWithFloor()
        {
            var tower = TowerWithMainLobby(0, 20);
            tower.Money = 44_499;
            Assert.Equal("INSUFFICIENT_FUNDS", Rejection(tower, Unit("office", 0, 2)));
        }

        // check order

        [Fact(DisplayName = "reports a negative balance before anything about the spot")]
        public void NegativeBalanceFirst()
        {
            var tower = TowerWithMainLobby(0, 20);
            tower.Money = -1;
            Assert.Equal("NEGATIVE_BALANCE", Rejection(tower, Unit("office", 0, 1)));
        }

        [Fact(DisplayName = "reports the zone before an occupied cell")]
        public void ZoneBeforeOccupied()
        {
            var tower = TowerWithMainLobby(0, 20);
            Assert.Equal("LOBBY_LEVEL_ONLY", Rejection(tower, Unit("office", 0, 1)));
        }

        [Fact(DisplayName = "reports an occupied cell before missing support")]
        public void OccupiedBeforeSupport()
        {
            var tower = Run(FullSiteTower(), Unit("office", 0, 50)).State;
            Grid.ClearStructure(tower.Grid, 49, 0, 374);
            Assert.Equal("CELL_OCCUPIED", Rejection(tower, Unit("office", 4, 50)));
        }

        [Fact(DisplayName = "reports missing support before missing money")]
        public void SupportBeforeMoney()
        {
            var tower = TowerWithMainLobby(0, 20);
            tower.Money = 0;
            Assert.Equal("NO_SUPPORT", Rejection(tower, Unit("office", 0, 3)));
        }

        [Fact(DisplayName = "reports the zone before missing money")]
        public void ZoneBeforeMoney()
        {
            var tower = FullSiteTower();
            tower.Money = 10;
            Assert.Equal("ABOVE_GROUND_ONLY", Rejection(tower, Unit("office", 0, -1)));
        }
    }
}
