using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of commands/build-shaft.test.ts.</summary>
    public class BuildShaftTests
    {
        private static Command ShaftCommand(string shaftType, double x, double bottom, double top) =>
            new BuildShaftCommand { ShaftType = shaftType, X = x, Bottom = bottom, Top = top };

        private static Command Resize(string shaftId, double bottom, double top) =>
            new ResizeShaftCommand { ShaftId = shaftId, Bottom = bottom, Top = top };

        private static PlannedShaft Planned(string type, double x, double bottom, double top) =>
            new PlannedShaft { Type = type, X = x, Bottom = bottom, Top = top };

        private static void AssertOccupant(OccupantRef? occupant, string id)
        {
            var shaft = Assert.IsType<ShaftOccupant>(occupant);
            Assert.Equal(id, shaft.Id);
        }

        [Fact(DisplayName = "places a standard shaft with one idle car and charges shaft plus car")]
        public void PlacesStandardShaft()
        {
            var accepted = CommandTestKit.Accept(CommandTestKit.FullSiteTower(), ShaftCommand("standard", 40, -9, 21));
            var state = accepted.State;
            Assert.Equal(280_000, accepted.Spent);
            var placed = Assert.Single(state.Shafts.Values);
            Assert.Equal("standard", placed.Type);
            Assert.Equal(40, placed.X);
            Assert.Equal(-9, placed.Bottom);
            Assert.Equal(21, placed.Top);
            Assert.Equal(200_000, placed.Paid);
            var car = Assert.Single(placed.Cars);
            TestJson.AssertEqual(
                new ElevatorCar
                {
                    HomeLevel = -9,
                    Level = -9,
                    Riders = new List<string>(),
                    Phase = "idle",
                    Direction = "idle",
                    PhaseStepsLeft = 0,
                    Assigned = new List<HallCall>(),
                    Trips = new List<RiderTrip>(),
                    Paid = 80_000,
                    PlacedAtStep = 0,
                },
                car);
            AssertOccupant(Grid.OccupantAt(state.Grid, -9, 40), placed.Id);
            AssertOccupant(Grid.OccupantAt(state.Grid, 21, 43), placed.Id);
            Assert.Null(Grid.OccupantAt(state.Grid, 21, 44));
            Assert.Null(Grid.OccupantAt(state.Grid, 22, 40));
        }

        [Fact(DisplayName = "charges each type its own price")]
        public void ChargesEachType()
        {
            Assert.Equal(150_000, CommandTestKit.Accept(CommandTestKit.FullSiteTower(), ShaftCommand("service", 40, 1, 10)).Spent);
            Assert.Equal(850_000, CommandTestKit.Accept(CommandTestKit.FullSiteTower(), ShaftCommand("express", 40, 1, 90)).Spent);
        }

        [Fact(DisplayName = "limits standard and service shafts to 30 levels, counted without level 0")]
        public void LimitsHeight()
        {
            Assert.Equal("SHAFT_TOO_TALL", CommandTestKit.Rejection(CommandTestKit.FullSiteTower(), ShaftCommand("standard", 40, -9, 22)));
            Assert.Equal("SHAFT_TOO_TALL", CommandTestKit.Rejection(CommandTestKit.FullSiteTower(), ShaftCommand("service", 40, 2, 32)));
            CommandTestKit.Accept(CommandTestKit.FullSiteTower(), ShaftCommand("service", 40, 72, 101));
        }

        [Fact(DisplayName = "lets express shafts end only at express stops")]
        public void ExpressStops()
        {
            CommandTestKit.Accept(CommandTestKit.FullSiteTower(), ShaftCommand("express", 40, 1, 30));
            CommandTestKit.Accept(CommandTestKit.FullSiteTower(), ShaftCommand("express", 40, -9, 90));
            Assert.Equal("EXPRESS_STOP_NOT_ALLOWED", CommandTestKit.Rejection(CommandTestKit.FullSiteTower(), ShaftCommand("express", 40, 1, 31)));
            Assert.Equal("EXPRESS_STOP_NOT_ALLOWED", CommandTestKit.Rejection(CommandTestKit.FullSiteTower(), ShaftCommand("express", 40, 1, 16)));
            Assert.Equal("EXPRESS_STOP_NOT_ALLOWED", CommandTestKit.Rejection(CommandTestKit.FullSiteTower(), ShaftCommand("express", 40, 2, 15)));
            Assert.Equal("EXPRESS_STOP_NOT_ALLOWED", CommandTestKit.Rejection(CommandTestKit.FullSiteTower(), ShaftCommand("express", 40, 90, 101)));
        }

        [Fact(DisplayName = "keeps 8 free columns to any shaft that shares a level")]
        public void KeepsFreeColumns()
        {
            var tower = CommandTestKit.FullSiteTower(Planned("standard", 40, 1, 10), Planned("express", 100, 1, 15));
            Assert.Equal("SHAFT_TOO_CLOSE", CommandTestKit.Rejection(tower, ShaftCommand("standard", 51, 10, 20)));
            CommandTestKit.Accept(tower, ShaftCommand("standard", 52, 10, 20));
            Assert.Equal("SHAFT_TOO_CLOSE", CommandTestKit.Rejection(tower, ShaftCommand("standard", 89, 5, 6)));
            CommandTestKit.Accept(tower, ShaftCommand("standard", 88, 5, 6));
            Assert.Equal("SHAFT_TOO_CLOSE", CommandTestKit.Rejection(tower, ShaftCommand("express", 113, 1, 1)));
            CommandTestKit.Accept(tower, ShaftCommand("express", 114, 1, 1));
        }

        [Fact(DisplayName = "allows close shafts whose ranges share no level")]
        public void AllowsCloseShaftsOnOtherLevels()
        {
            var tower = CommandTestKit.FullSiteTower(Planned("standard", 40, 1, 10));
            CommandTestKit.Accept(tower, ShaftCommand("standard", 44, 11, 20));
        }

        [Fact(DisplayName = "allows at most 24 shafts per tower")]
        public void AllowsAtMost24()
        {
            var shafts = Enumerable.Range(0, 24).Select(index => Planned("standard", index * 12, 1, 2)).ToArray();
            var tower = CommandTestKit.FullSiteTower(shafts.Take(23).ToArray());
            var state = CommandTestKit.Accept(tower, ShaftCommand("standard", 23 * 12, 1, 2)).State;
            Assert.Equal("LIMIT_REACHED", CommandTestKit.Rejection(state, ShaftCommand("standard", 24 * 12, 1, 2)));
        }

        [Fact(DisplayName = "needs empty floor or lobby on every cell of the range")]
        public void NeedsFloorOnEveryCell()
        {
            var shortTower = TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(5, 0, 100)).State;
            shortTower.Money = 1_000_000;
            Assert.Equal("NO_FLOOR", CommandTestKit.Rejection(shortTower, ShaftCommand("standard", 10, 1, 6)));
            CommandTestKit.Accept(shortTower, ShaftCommand("standard", 10, 1, 5));

            var holed = CommandTestKit.FullSiteTower();
            Grid.ClearStructure(holed.Grid, 7, 43, 43);
            Assert.Equal("NO_FLOOR", CommandTestKit.Rejection(holed, ShaftCommand("standard", 40, 1, 10)));

            var busy = CommandTestKit.FullSiteTower(Planned("standard", 60, 1, 3));
            CommandTestKit.Accept(busy, ShaftCommand("standard", 58, 4, 10));
            Assert.Equal("CELL_OCCUPIED", CommandTestKit.Rejection(busy, ShaftCommand("standard", 58, 3, 10)));
        }

        [Fact(DisplayName = "passes over units in the back layer but not over a stair or another shaft")]
        public void PassesOverBackLayerUnits()
        {
            var plan = TowerBuilder.PlainTowerPlan(20, 0, 374);
            plan.Units = new List<PlannedUnit> { new PlannedUnit { Type = "office", Level = 3, X = 40 } };
            var withOffice = TowerBuilder.BuildTower(plan).State;
            withOffice.Money = 10_000_000;
            var state = CommandTestKit.Accept(withOffice, ShaftCommand("standard", 42, 1, 10)).State;
            Assert.Equal(1, state.Units.Count);
            Assert.Equal("unit", Grid.OccupantAt(state.Grid, 3, 42)?.Kind);
            var stairs = CommandTestKit.Run(withOffice, new BuildTransportCommand { TransportType = "stairs", X = 60, Level = 2 }).State;
            Assert.Equal("CELL_OCCUPIED", CommandTestKit.Rejection(stairs, ShaftCommand("standard", 62, 1, 10)));
        }

        [Fact(DisplayName = "rejects ranges off the grid")]
        public void RejectsOffGrid()
        {
            var tower = CommandTestKit.FullSiteTower();
            Assert.Equal("LEVEL_RESERVED", CommandTestKit.Rejection(tower, ShaftCommand("standard", 40, -10, 5)));
            Assert.Equal("OUT_OF_BOUNDS", CommandTestKit.Rejection(tower, ShaftCommand("standard", 40, 90, 102)));
            Assert.Equal("OUT_OF_BOUNDS", CommandTestKit.Rejection(tower, ShaftCommand("standard", 40, 0, 5)));
            Assert.Equal("OUT_OF_BOUNDS", CommandTestKit.Rejection(tower, ShaftCommand("standard", 372, 1, 5)));
            Assert.Equal("INVALID_COMMAND", CommandTestKit.Rejection(tower, ShaftCommand("standard", 40, 5, 1)));
            Assert.Equal("INVALID_COMMAND", CommandTestKit.Rejection(tower, ShaftCommand("glass", 40, 1, 5)));
        }

        [Fact(DisplayName = "checks money last and refuses any construction while in debt")]
        public void ChecksMoneyLast()
        {
            var poor = CommandTestKit.FullSiteTower();
            poor.Money = 279_999;
            Assert.Equal("INSUFFICIENT_FUNDS", CommandTestKit.Rejection(poor, ShaftCommand("standard", 40, 1, 5)));
            Assert.Equal("SHAFT_TOO_TALL", CommandTestKit.Rejection(poor, ShaftCommand("standard", 40, 1, 50)));
            poor.Money = -1;
            Assert.Equal("NEGATIVE_BALANCE", CommandTestKit.Rejection(poor, ShaftCommand("standard", 40, 1, 5)));
        }
    }

    /// <summary>Port of the resizeShaft block of commands/build-shaft.test.ts.</summary>
    public class ResizeShaftTests
    {
        private static Command Resize(string shaftId, double bottom, double top) =>
            new ResizeShaftCommand { ShaftId = shaftId, Bottom = bottom, Top = top };

        private static PlannedShaft Planned(string type, double x, double bottom, double top) =>
            new PlannedShaft { Type = type, X = x, Bottom = bottom, Top = top };

        private static void AssertOccupant(OccupantRef? occupant, string id)
        {
            var shaft = Assert.IsType<ShaftOccupant>(occupant);
            Assert.Equal(id, shaft.Id);
        }

        [Fact(DisplayName = "extends a shaft for free")]
        public void ExtendsForFree()
        {
            var tower = CommandTestKit.FullSiteTower(Planned("standard", 40, 1, 10));
            var accepted = CommandTestKit.Accept(tower, Resize("s1", -3, 20));
            Assert.Equal(0, accepted.Spent);
            Assert.Equal(-3, accepted.State.Shafts["s1"].Bottom);
            Assert.Equal(20, accepted.State.Shafts["s1"].Top);
            AssertOccupant(Grid.OccupantAt(accepted.State.Grid, -3, 40), "s1");
            AssertOccupant(Grid.OccupantAt(accepted.State.Grid, 20, 43), "s1");
        }

        [Fact(DisplayName = "trims a shaft and brings idle cars back inside it")]
        public void TrimsShaft()
        {
            var tower = CommandTestKit.FullSiteTower(Planned("standard", 40, 1, 10));
            var car = tower.Shafts["s1"].Cars[0];
            car.Level = 9;
            var state = CommandTestKit.Accept(tower, Resize("s1", 3, 6)).State;
            Assert.Equal(3, state.Shafts["s1"].Cars[0].HomeLevel);
            Assert.Equal(6, state.Shafts["s1"].Cars[0].Level);
            Assert.Null(Grid.OccupantAt(state.Grid, 2, 40));
            Assert.Null(Grid.OccupantAt(state.Grid, 7, 40));
            AssertOccupant(Grid.OccupantAt(state.Grid, 5, 40), "s1");
        }

        [Fact(DisplayName = "refuses to trim past a car with riders")]
        public void RefusesTrimPastRiders()
        {
            var tower = CommandTestKit.FullSiteTower(Planned("standard", 40, 1, 10));
            var car = tower.Shafts["s1"].Cars[0];
            car.Level = 9;
            car.Riders = new List<string> { "p50" };
            Assert.Equal("SHAFT_IN_USE", CommandTestKit.Rejection(tower, Resize("s1", 1, 8)));
            CommandTestKit.Accept(tower, Resize("s1", 1, 9));
        }

        [Fact(DisplayName = "re-runs the placement checks on the new range")]
        public void RerunsPlacementChecks()
        {
            var tower = CommandTestKit.FullSiteTower(
                Planned("standard", 40, 1, 10),
                Planned("standard", 50, 20, 25),
                Planned("express", 100, 1, 15));
            Assert.Equal("SHAFT_TOO_TALL", CommandTestKit.Rejection(tower, Resize("s1", 1, 31)));
            Assert.Equal("SHAFT_TOO_CLOSE", CommandTestKit.Rejection(tower, Resize("s1", 1, 20)));
            Assert.Equal("EXPRESS_STOP_NOT_ALLOWED", CommandTestKit.Rejection(tower, Resize("s3", 1, 16)));
            CommandTestKit.Accept(tower, Resize("s3", 1, 30));
            Grid.ClearStructure(tower.Grid, 12, 40, 43);
            CommandTestKit.Accept(tower, Resize("s1", 1, 12));
            Assert.Equal("UNKNOWN_ENTITY", CommandTestKit.Rejection(tower, Resize("s9", 1, 5)));
        }

        [Fact(DisplayName = "is construction, so debt blocks it")]
        public void DebtBlocks()
        {
            var tower = CommandTestKit.FullSiteTower(Planned("standard", 40, 1, 10));
            tower.Money = -5;
            Assert.Equal("NEGATIVE_BALANCE", CommandTestKit.Rejection(tower, Resize("s1", 1, 12)));
        }
    }
}
