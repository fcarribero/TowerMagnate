using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Helpers of commands/demolish.test.ts.</summary>
    internal static class DemolishTestKit
    {
        public static TowerState TowerReadyToBuild(params PlannedShaft[] shafts)
        {
            var tower = CommandTestKit.FullSiteTower(shafts);
            tower.Stars = 6;
            return tower;
        }

        public static (TowerState State, string Id) Build(TowerState tower, string unitType, double x, double level)
        {
            var state = CommandTestKit.Accept(tower, new BuildUnitCommand { UnitType = unitType, X = x, Level = level }).State;
            return (state, state.Units.Keys.Last());
        }

        public static Command DemolishUnit(string id) => new DemolishCommand { Target = new DemolishUnit { Id = id } };

        public static (TowerState State, string Id) WithStairs(TowerState tower)
        {
            var state = CommandTestKit.Accept(tower, new BuildTransportCommand { TransportType = "stairs", X = 60, Level = 5 }).State;
            return (state, state.Transports.Keys.Last());
        }

        public static Command DemolishTransport(string id) => new DemolishCommand { Target = new DemolishTransport { Id = id } };

        /// <summary>The lowest buildable basement, emptied so new floor can hang from the full -8 row.</summary>
        public const double NewFloorLevel = -9;

        public static TowerState TowerWithEmptyBasement() =>
            CommandTestKit.Accept(TowerReadyToBuild(), DemolishFloor(0, 374)).State;

        public static TowerState WithNewFloor(TowerState tower, double x0, double x1) =>
            CommandTestKit.Accept(tower, new BuildFloorCommand { Level = NewFloorLevel, X0 = x0, X1 = x1 }).State;

        public static Command DemolishFloor(double x0, double x1) =>
            new DemolishCommand { Target = new DemolishFloor { Level = NewFloorLevel, X0 = x0, X1 = x1 } };

        public static Command DemolishFloorAt(double level, double x0, double x1) =>
            new DemolishCommand { Target = new DemolishFloor { Level = level, X0 = x0, X1 = x1 } };

        public static Command DemolishLobbyAt(double level, double x0, double x1) =>
            new DemolishCommand { Target = new DemolishLobby { Level = level, X0 = x0, X1 = x1 } };

        public static Lease LeaseOf(double rent) =>
            new Lease { AnchorStep = 0, NextDueStep = 100, WeekVisits = 0, Rent = rent };
    }

    /// <summary>Port of the demolish block of commands/demolish.test.ts.</summary>
    public class DemolishTests
    {
        [Fact(DisplayName = "pays nothing back for a unit, however new or unused it is")]
        public void PaysNothingBackForUnit()
        {
            var (state, id) = DemolishTestKit.Build(DemolishTestKit.TowerReadyToBuild(), "office", 10, 5);

            var run = CommandTestKit.Run(state, DemolishTestKit.DemolishUnit(id));

            Assert.True(run.Result.Ok);
            Assert.Equal(0, run.Result.Cost);
            Assert.Equal(0, run.Result.Refund);
            Assert.Equal(state.Money, run.State.Money);
            Assert.Equal(0, run.State.Ledger.CurrentWeek["construction"].Income);
        }

        [Fact(DisplayName = "refuses a condo that has owners")]
        public void RefusesOwnedCondo()
        {
            var (state, id) = DemolishTestKit.Build(DemolishTestKit.TowerReadyToBuild(), "condo", 10, 5);
            var sold = state.Clone();
            var condo = sold.Units[id];
            condo.Used = true;
            condo.Sale = new CondoSale { Price = 80_000, AnchorStep = 0, NextEvaluationStep = 100_000 };

            Assert.Equal("CONDO_OWNED", CommandTestKit.Rejection(sold, DemolishTestKit.DemolishUnit(id)));
        }

        [Fact(DisplayName = "ends the lease and removes people homed or working in the unit")]
        public void EndsLeaseAndRemovesPeople()
        {
            var (state, id) = DemolishTestKit.Build(DemolishTestKit.TowerReadyToBuild(), "office", 10, 5);
            var leased = state.Clone();
            var office = leased.Units[id];
            office.Used = true;
            office.Lease = DemolishTestKit.LeaseOf(10_000);
            People.AddPeopleForUnit(leased, id);
            Assert.NotEmpty(People.ListPeople(leased.People));

            var after = CommandTestKit.Run(leased, DemolishTestKit.DemolishUnit(id)).State;

            Assert.False(after.Units.ContainsKey(id));
            Assert.Empty(People.ListPeople(after.People));
        }

        [Fact(DisplayName = "removes the guards of a demolished security office")]
        public void RemovesGuards()
        {
            var (state, id) = DemolishTestKit.Build(DemolishTestKit.TowerReadyToBuild(), "security", 10, -1);
            var guarded = state.Clone();
            People.AddPeopleForUnit(guarded, id);
            Assert.NotEmpty(People.ListPeople(guarded.People).Where(person => person.Kind == "police"));

            var after = CommandTestKit.Run(guarded, DemolishTestKit.DemolishUnit(id)).State;

            Assert.Empty(People.ListPeople(after.People));
        }

        [Fact(DisplayName = "rejects an empty cell with NOTHING_TO_DEMOLISH")]
        public void RejectsEmptyCell()
        {
            var tower = DemolishTestKit.TowerReadyToBuild();
            Assert.Equal("NOTHING_TO_DEMOLISH", CommandTestKit.Rejection(tower, DemolishTestKit.DemolishUnit("u999")));
            Assert.Equal("NOTHING_TO_DEMOLISH", CommandTestKit.Rejection(tower, DemolishTestKit.DemolishLobbyAt(15, 5, 8)));
            var ruins = new DemolishCommand { Target = new DemolishRuins { Level = 20, X = 5 } };
            Assert.Equal("NOTHING_TO_DEMOLISH", CommandTestKit.Rejection(tower, ruins));
        }

        [Fact(DisplayName = "rejects a main lobby cell inside its run and any floor tool over it")]
        public void RejectsMainLobbyCell()
        {
            var tower = DemolishTestKit.TowerReadyToBuild();
            Assert.Equal("MAIN_LOBBY_INNER", CommandTestKit.Rejection(tower, DemolishTestKit.DemolishLobbyAt(1, 100, 100)));
            Assert.Equal("MAIN_LOBBY_PROTECTED", CommandTestKit.Rejection(tower, DemolishTestKit.DemolishFloorAt(1, 0, 374)));
        }

        [Fact(DisplayName = "turns sky lobby columns into floor")]
        public void SkyLobbyColumnsBecomeFloor()
        {
            var built = CommandTestKit.Accept(DemolishTestKit.TowerReadyToBuild(), new BuildLobbyCommand { Level = 15, X0 = 100, X1 = 105, Height = 2 });
            Assert.Equal("lobby", Grid.StructureAt(built.State.Grid, 16, 102));

            var state = CommandTestKit.Accept(built.State, DemolishTestKit.DemolishLobbyAt(15, 102, 103)).State;

            Assert.Equal("floor", Grid.StructureAt(state.Grid, 15, 102));
            Assert.Equal("floor", Grid.StructureAt(state.Grid, 16, 103));
            Assert.Equal("lobby", Grid.StructureAt(state.Grid, 15, 101));
        }

        [Fact(DisplayName = "demolishes only the units of a floor run that covers them and leaves the floor")]
        public void FloorRunDemolishesUnits()
        {
            var (state, id) = DemolishTestKit.Build(DemolishTestKit.TowerReadyToBuild(), "office", 10, 5);
            var after = CommandTestKit.Run(state, DemolishTestKit.DemolishFloorAt(5, 4, 12)).State;
            Assert.False(after.Units.ContainsKey(id));
            Assert.Null(Grid.OccupantAt(after.Grid, 5, 10));
            foreach (var x in new double[] { 4, 8, 10, 12 }) Assert.Equal("floor", Grid.StructureAt(after.Grid, 5, x));
        }

        [Fact(DisplayName = "demolishes the walls of a span that has no unit")]
        public void DemolishesWallsOfEmptySpan()
        {
            var tower = DemolishTestKit.WithNewFloor(DemolishTestKit.TowerWithEmptyBasement(), 40, 50);
            Assert.Equal("floor", Grid.StructureAt(tower.Grid, DemolishTestKit.NewFloorLevel, 45));
            var after = CommandTestKit.Run(tower, DemolishTestKit.DemolishFloor(44, 46)).State;
            Assert.Null(Grid.StructureAt(after.Grid, DemolishTestKit.NewFloorLevel, 45));
            Assert.Equal("floor", Grid.StructureAt(after.Grid, DemolishTestKit.NewFloorLevel, 43));
        }

        [Fact(DisplayName = "charges one week of rent per rented unit of a floor run and nothing for the others")]
        public void ChargesRentPerRentedUnit()
        {
            var first = DemolishTestKit.Build(DemolishTestKit.TowerReadyToBuild(), "office", 10, 5);
            var second = DemolishTestKit.Build(first.State, "office", 30, 5);
            var leased = second.State.Clone();
            leased.Units[first.Id].Lease = DemolishTestKit.LeaseOf(12_000);
            leased.Money = 100_000;
            var after = CommandTestKit.Run(leased, DemolishTestKit.DemolishFloorAt(5, 0, 60)).State;
            Assert.DoesNotContain(first.Id, after.Units.Keys);
            Assert.DoesNotContain(second.Id, after.Units.Keys);
            Assert.Equal(-12_000, after.Ledger.CurrentWeek["rent"].Expense);
            Assert.Equal("floor", Grid.StructureAt(after.Grid, 5, 10));
            Assert.Equal("floor", Grid.StructureAt(after.Grid, 5, 50));
        }

        [Fact(DisplayName = "still rejects a floor run that also covers a stairway with CELL_OCCUPIED")]
        public void RejectsFloorRunOverStairs()
        {
            var withUnit = DemolishTestKit.Build(DemolishTestKit.TowerReadyToBuild(), "office", 52, 5).State;
            var state = DemolishTestKit.WithStairs(withUnit).State;
            Assert.Equal("CELL_OCCUPIED", CommandTestKit.Rejection(state, DemolishTestKit.DemolishFloorAt(5, 52, 62)));
        }

        [Fact(DisplayName = "rejects floor under another floor, or a basement floor above another, with SUPPORTS_STRUCTURE")]
        public void RejectsSupportingFloor()
        {
            var tower = DemolishTestKit.TowerReadyToBuild();
            Assert.Equal("SUPPORTS_STRUCTURE", CommandTestKit.Rejection(tower, DemolishTestKit.DemolishFloorAt(50, 4, 6)));
            Assert.Equal("SUPPORTS_STRUCTURE", CommandTestKit.Rejection(tower, DemolishTestKit.DemolishFloorAt(-5, 4, 6)));

            Assert.Null(Grid.StructureAt(CommandTestKit.Accept(tower, DemolishTestKit.DemolishFloorAt(101, 4, 6)).State.Grid, 101, 5));
            Assert.Null(Grid.StructureAt(CommandTestKit.Accept(tower, DemolishTestKit.DemolishFloorAt(-9, 4, 6)).State.Grid, -9, 5));
        }

        [Fact(DisplayName = "demolishes any ramp, leaving the ones below it without access")]
        public void DemolishesAnyRamp()
        {
            var first = DemolishTestKit.Build(DemolishTestKit.TowerReadyToBuild(), "parking-ramp", 20, -1);
            var second = DemolishTestKit.Build(first.State, "parking-ramp", 20, -2);

            var state = CommandTestKit.Accept(second.State, DemolishTestKit.DemolishUnit(first.Id)).State;
            Assert.False(state.Units.ContainsKey(first.Id));
            Assert.True(state.Units.ContainsKey(second.Id));
        }

        [Fact(DisplayName = "rejects a shaft or car with riders with SHAFT_IN_USE")]
        public void RejectsShaftWithRiders()
        {
            var tower = DemolishTestKit.TowerReadyToBuild(new PlannedShaft { Type = "standard", X = 40, Bottom = 1, Top = 10 });
            CommandTestKit.Accept(tower, new AddCarCommand { ShaftId = "s1", HomeLevel = 3 });
            var withCars = CommandTestKit.Accept(tower, new AddCarCommand { ShaftId = "s1", HomeLevel = 3 }).State;
            var riding = withCars.Clone();
            riding.Shafts["s1"].Cars[0].Riders.Add("p1");

            Assert.Equal("SHAFT_IN_USE", CommandTestKit.Rejection(riding, new DemolishCommand { Target = new DemolishShaft { Id = "s1" } }));
            Assert.Equal("SHAFT_IN_USE", CommandTestKit.Rejection(riding, new RemoveCarCommand { ShaftId = "s1", CarIndex = 0 }));
        }

        [Fact(DisplayName = "rejects removing the last car with LAST_CAR")]
        public void RejectsLastCar()
        {
            var tower = DemolishTestKit.TowerReadyToBuild(new PlannedShaft { Type = "standard", X = 40, Bottom = 1, Top = 10 });
            Assert.Equal("LAST_CAR", CommandTestKit.Rejection(tower, new RemoveCarCommand { ShaftId = "s1", CarIndex = 0 }));
        }

        [Fact(DisplayName = "leaves no grid cell, unit, shaft or person pointing at a removed id")]
        public void LeavesNoDanglingIds()
        {
            var tower = DemolishTestKit.TowerReadyToBuild(new PlannedShaft { Type = "standard", X = 40, Bottom = 1, Top = 10 });
            var withUnit = DemolishTestKit.Build(tower, "office", 10, 5);
            var withStairs = CommandTestKit.Accept(withUnit.State, new BuildTransportCommand { TransportType = "stairs", X = 60, Level = 5 }).State;
            People.AddPeopleForUnit(withStairs, withUnit.Id);
            var stairsId = withStairs.Transports.Keys.First();

            var state = CommandTestKit.Accept(withStairs, DemolishTestKit.DemolishUnit(withUnit.Id)).State;
            state = CommandTestKit.Accept(state, DemolishTestKit.DemolishTransport(stairsId)).State;
            state = CommandTestKit.Accept(state, new DemolishCommand { Target = new DemolishShaft { Id = "s1" } }).State;

            foreach (var row in state.Grid.Levels.Values)
            {
                foreach (var span in row.Occupants) Assert.Equal("ruins", span.Occupant.Kind);
            }
            Assert.Null(Grid.OccupantAt(state.Grid, 5, 10));
            Assert.Equal("floor", Grid.StructureAt(state.Grid, 5, 10));
            Assert.Empty(state.Units.Keys);
            Assert.Empty(state.Transports.Keys);
            Assert.Empty(state.Shafts.Keys);
            Assert.Empty(People.ListPeople(state.People));
        }
    }

    /// <summary>Port of the buyBackCondo block of commands/demolish.test.ts.</summary>
    public class BuyBackCondoTests
    {
        private static (TowerState Sold, string Id) SoldCondo(double money)
        {
            var (state, id) = DemolishTestKit.Build(DemolishTestKit.TowerReadyToBuild(), "condo", 10, 5);
            var sold = state.Clone();
            var condo = sold.Units[id];
            condo.Used = true;
            condo.Listed = true;
            condo.Appraisal = 120_000;
            condo.Sale = new CondoSale { Price = 80_000, AnchorStep = 0, NextEvaluationStep = 100_000 };
            People.AddPeopleForUnit(sold, id);
            sold.Money = money;
            return (sold, id);
        }

        [Fact(DisplayName = "pays the appraisal, empties the condo at once and takes it off the market")]
        public void PaysAppraisal()
        {
            var (sold, id) = SoldCondo(500_000);
            Assert.NotEmpty(People.ListPeople(sold.People));

            var run = CommandTestKit.Run(sold, new BuyBackCondoCommand { UnitId = id, Price = 120_000 });
            var after = run.State;

            Assert.True(run.Result.Ok);
            Assert.Equal(500_000 - 120_000, after.Money);
            Assert.Equal(-120_000, after.Ledger.CurrentWeek["condoBuybacks"].Expense);
            Assert.Null(after.Units[id].Sale);
            Assert.False(after.Units[id].Listed);
            Assert.Equal(120_000, after.Units[id].Price);
            Assert.Empty(People.ListPeople(after.People));
            Assert.False(CommandTestKit.Accept(after, DemolishTestKit.DemolishUnit(id)).State.Units.ContainsKey(id));
        }

        [Fact(DisplayName = "refuses when the appraisal changed from the price the player agreed to")]
        public void RefusesChangedPrice()
        {
            var (sold, id) = SoldCondo(500_000);
            Assert.Equal("PRICE_CHANGED", CommandTestKit.Rejection(sold, new BuyBackCondoCommand { UnitId = id, Price = 110_000 }));
        }

        [Fact(DisplayName = "refuses when the money does not cover the appraisal")]
        public void RefusesWithoutMoney()
        {
            var (sold, id) = SoldCondo(50_000);
            Assert.Equal("INSUFFICIENT_FUNDS", CommandTestKit.Rejection(sold, new BuyBackCondoCommand { UnitId = id, Price = 120_000 }));
        }
    }

    /// <summary>Port of the "demolish pays nothing back" block of commands/demolish.test.ts.</summary>
    public class DemolishRefundTests
    {
        [Fact(DisplayName = "for stairs, floor tool cells and a sky lobby, right after building them")]
        public void NothingBackAfterBuilding()
        {
            var stairs = DemolishTestKit.WithStairs(DemolishTestKit.TowerReadyToBuild());
            var afterStairs = CommandTestKit.Run(stairs.State, DemolishTestKit.DemolishTransport(stairs.Id));
            Assert.True(afterStairs.Result.Ok);
            Assert.Equal(0, afterStairs.Result.Refund);
            Assert.Equal(stairs.State.Money, afterStairs.State.Money);

            var floor = DemolishTestKit.WithNewFloor(DemolishTestKit.TowerWithEmptyBasement(), 4, 9);
            var afterFloor = CommandTestKit.Run(floor, DemolishTestKit.DemolishFloor(4, 9));
            Assert.True(afterFloor.Result.Ok);
            Assert.Equal(0, afterFloor.Result.Refund);
            Assert.Equal(floor.Money, afterFloor.State.Money);

            var lobby = CommandTestKit.Accept(DemolishTestKit.TowerReadyToBuild(), new BuildLobbyCommand { Level = 15, X0 = 100, X1 = 103, Height = 2 }).State;
            var afterLobby = CommandTestKit.Run(lobby, DemolishTestKit.DemolishLobbyAt(15, 100, 103));
            Assert.True(afterLobby.Result.Ok);
            Assert.Equal(0, afterLobby.Result.Refund);
            Assert.Equal(lobby.Money, afterLobby.State.Money);
            Assert.Equal("floor", Grid.StructureAt(afterLobby.State.Grid, 15, 100));
        }
    }

    /// <summary>Port of the main lobby block of commands/demolish.test.ts.</summary>
    public class DemolishMainLobbyTests
    {
        private static Command MainLobby(double level, double x0, double x1) => DemolishTestKit.DemolishLobbyAt(level, x0, x1);

        private static TowerState LobbyOnly() =>
            TowerBuilder.BuildTower(new TowerPlan { Lobby = (0, 19, null) }).State;

        [Fact(DisplayName = "removes columns from either end and leaves empty ground")]
        public void RemovesFromEitherEnd()
        {
            var left = CommandTestKit.Accept(LobbyOnly(), MainLobby(1, 0, 4)).State;
            Assert.Null(Grid.StructureAt(left.Grid, 1, 0));
            Assert.Null(Grid.StructureAt(left.Grid, 1, 4));
            Assert.Equal("lobby", Grid.StructureAt(left.Grid, 1, 5));
            var both = CommandTestKit.Accept(left, MainLobby(1, 15, 19)).State;
            Assert.Null(Grid.StructureAt(both.Grid, 1, 19));
            Assert.Equal("lobby", Grid.StructureAt(both.Grid, 1, 10));
        }

        [Fact(DisplayName = "lets the whole lobby go when nothing stands above it")]
        public void WholeLobbyGoes()
        {
            var state = CommandTestKit.Run(LobbyOnly(), MainLobby(1, 0, 19)).State;
            Assert.Null(state.Grid.MainLobbyHeight);
            Assert.Null(Grid.StructureAt(state.Grid, 1, 10));
        }

        [Fact(DisplayName = "rejects a part that does not touch an end or would split the lobby")]
        public void RejectsInnerPart()
        {
            Assert.Equal("MAIN_LOBBY_INNER", CommandTestKit.Rejection(LobbyOnly(), MainLobby(1, 8, 9)));
            Assert.Equal("MAIN_LOBBY_INNER", CommandTestKit.Rejection(LobbyOnly(), MainLobby(1, 1, 3)));
        }

        [Fact(DisplayName = "rejects columns with structure on any level above")]
        public void RejectsCoveredColumns()
        {
            var plan = new TowerPlan { Lobby = (0, 19, null) };
            plan.Floors.Add(new PlannedFloors { From = 5, To = 5, X0 = 2, X1 = 3 });
            var state = TowerBuilder.BuildTower(plan).State;
            Assert.Equal("MAIN_LOBBY_COVERED", CommandTestKit.Rejection(state, MainLobby(1, 0, 4)));
            Assert.True(CommandTestKit.Run(state, MainLobby(1, 4, 19)).Result.Ok);
        }
    }

    /// <summary>Port of the indemnity block of commands/demolish.test.ts.</summary>
    public class DemolishIndemnityTests
    {
        [Fact(DisplayName = "charges the locked weekly rent of a rented office")]
        public void ChargesLockedRent()
        {
            var (state, id) = DemolishTestKit.Build(DemolishTestKit.TowerReadyToBuild(), "office", 10, 5);
            var leased = state.Clone();
            leased.Units[id].Lease = DemolishTestKit.LeaseOf(12_000);
            leased.Money = 100_000;
            var after = CommandTestKit.Run(leased, DemolishTestKit.DemolishUnit(id)).State;
            Assert.Equal(12_000, Demolish.DemolitionIndemnity(leased, new[] { id }));
            Assert.Equal(-12_000, after.Ledger.CurrentWeek["rent"].Expense);
        }

        [Fact(DisplayName = "charges nothing for an unrented unit and sums a row of rented ones")]
        public void SumsRentedRow()
        {
            var (state, id) = DemolishTestKit.Build(DemolishTestKit.TowerReadyToBuild(), "office", 10, 5);
            Assert.Equal(0, Demolish.DemolitionIndemnity(state, new[] { id }));
            var other = state.Clone();
            other.Units[id].Lease = DemolishTestKit.LeaseOf(7_000);
            var second = Units.NewUnit("u90", "office", 10, 5);
            second.Lease = DemolishTestKit.LeaseOf(5_000);
            other.Units.Set("u90", second);
            Assert.Equal(12_000, Demolish.DemolitionIndemnity(other, new[] { id, "u90", id, "u999" }));
        }
    }

    /// <summary>Port of the construction site block of commands/demolish.test.ts.</summary>
    public class DemolishSiteTests
    {
        /// <summary>Like `CommandTestKit.Run`, but the site stays a site: no crew finishes it.</summary>
        private static CommandRun RunUnfinished(TowerState tower, Command command) => CommandTestKit.RunWithSites(tower, command);

        private static (double Before, TowerState State, string SiteId) Placed()
        {
            var tower = DemolishTestKit.TowerReadyToBuild();
            var before = tower.Money;
            var state = RunUnfinished(tower, new BuildUnitCommand { UnitType = "office", X = 100, Level = 5 }).State;
            return (before, state, state.Sites.Keys.Last());
        }

        [Fact(DisplayName = "pays the whole cost back while no work has started")]
        public void PaysWholeCostBack()
        {
            var (before, built, siteId) = Placed();
            var paid = built.Sites[siteId].Paid;
            Assert.True(paid > 0);

            var run = RunUnfinished(built, DemolishTestKit.DemolishUnit(siteId));
            Assert.True(run.Result.Ok);
            Assert.Equal(paid, run.Result.Refund);
            Assert.False(run.State.Sites.ContainsKey(siteId));
            Assert.Equal(before, run.State.Money);
        }

        [Fact(DisplayName = "pays nothing back once work has started")]
        public void PaysNothingOnceStarted()
        {
            var (_, built, siteId) = Placed();
            var started = built.Clone();
            started.Sites[siteId].Points = 1;

            var run = RunUnfinished(started, DemolishTestKit.DemolishUnit(siteId));
            Assert.True(run.Result.Ok);
            Assert.Equal(0, run.Result.Refund);
            Assert.Equal(started.Money, run.State.Money);
        }
    }
}
