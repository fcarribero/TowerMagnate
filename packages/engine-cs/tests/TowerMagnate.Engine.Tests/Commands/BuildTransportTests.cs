using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Helpers of commands/build-transport.test.ts.</summary>
    internal static class TransportTestKit
    {
        public static TowerState TowerWith(params (string Type, double Level, double X)[] units)
        {
            var plan = TowerBuilder.PlainTowerPlan(70, 0, 80);
            plan.Floors.Add(new PlannedFloors { From = -3, To = -1, X0 = 0, X1 = 80 });
            plan.Units = units.Select(unit => new PlannedUnit { Type = unit.Type, Level = unit.Level, X = unit.X }).ToList();
            var state = TowerBuilder.BuildTower(plan).State;
            state.Money = 10_000_000;
            state.Stars = 6;
            return state;
        }

        public static Command Transport(string transportType, double x, double level) =>
            new BuildTransportCommand { TransportType = transportType, X = x, Level = level };

        public static Command Unit(string unitType, double x, double level) =>
            new BuildUnitCommand { UnitType = unitType, X = x, Level = level };

        public static CommandRun Run(TowerState tower, Command command) => CommandTestKit.RunWithSites(tower, command);

        public static string? Rejection(TowerState tower, Command command) => CommandTestKit.RejectionWithSites(tower, command);

        public static void AssertTransportPart(OccupantRef? occupant, string id, string part)
        {
            var transport = Assert.IsType<TransportOccupant>(occupant);
            Assert.Equal(id, transport.Id);
            Assert.Equal(part, transport.Part);
        }
    }

    /// <summary>Port of the stairs block of commands/build-transport.test.ts.</summary>
    public class BuildTransportStairsTests
    {
        [Fact(DisplayName = "places stairs on 4 empty floor cells for $5,000")]
        public void PlacesStairs()
        {
            var tower = TransportTestKit.TowerWith();
            var run = TransportTestKit.Run(tower, TransportTestKit.Transport("stairs", 10, 2));
            Assert.Equal("c1", run.Result.Id);
            Assert.True(run.Result.Ok);
            Assert.Equal(0, run.Result.Step);
            Assert.Equal(5_000, run.Result.Cost);
            Assert.Equal(0, run.Result.Refund);
            Assert.Equal(tower.Money - 5_000, run.State.Money);
            TestJson.AssertEqual(
                new Transport { Id = "t1", Type = "stairs", X = 10, Level = 2, Paid = 5_000, PlacedAtStep = 0 },
                run.State.Transports["t1"]);
        }

        [Fact(DisplayName = "puts the footprint on the lower level and reserves the landing above")]
        public void FootprintAndLanding()
        {
            var state = TransportTestKit.Run(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 10, 2)).State;
            TransportTestKit.AssertTransportPart(Grid.OccupantAt(state.Grid, 2, 10), "t1", "footprint");
            TransportTestKit.AssertTransportPart(Grid.OccupantAt(state.Grid, 2, 13), "t1", "footprint");
            Assert.Null(Grid.OccupantAt(state.Grid, 2, 14));
            TransportTestKit.AssertTransportPart(Grid.OccupantAt(state.Grid, 3, 10), "t1", "landing");
            TransportTestKit.AssertTransportPart(Grid.OccupantAt(state.Grid, 3, 13), "t1", "landing");
            Assert.Null(Grid.OccupantAt(state.Grid, 3, 9));
        }

        [Fact(DisplayName = "places stairs on lobby cells linking S1 with floor 1")]
        public void StairsOnLobbyCells()
        {
            Assert.True(TransportTestKit.Run(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 10, -1)).Result.Ok);
        }

        [Fact(DisplayName = "lets stairs stack in the same columns")]
        public void StairsStack()
        {
            var tower = TransportTestKit.TowerWith();
            foreach (var level in new double[] { 2, 3, 4 })
            {
                var outcome = TransportTestKit.Run(tower, TransportTestKit.Transport("stairs", 10, level));
                Assert.True(outcome.Result.Ok);
                tower = outcome.State;
            }
            Assert.Equal(3, tower.Transports.Count);
            Assert.Equal("footprint", Assert.IsType<TransportOccupant>(Grid.OccupantAt(tower.Grid, 3, 12)).Part);
            Assert.Equal("landing", Assert.IsType<TransportOccupant>(Grid.OccupantAt(tower.Grid, 5, 12)).Part);
        }

        [Fact(DisplayName = "lets a staircase stand on the landing of another one placed with an offset")]
        public void StairOnLanding()
        {
            var first = TransportTestKit.Run(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 10, 2)).State;
            var run = TransportTestKit.Run(first, TransportTestKit.Transport("stairs", 12, 3));
            Assert.True(run.Result.Ok);
            TransportTestKit.AssertTransportPart(Grid.OccupantAt(run.State.Grid, 3, 11), "t1", "landing");
            TransportTestKit.AssertTransportPart(Grid.OccupantAt(run.State.Grid, 3, 12), "t2", "footprint");
        }

        [Fact(DisplayName = "accepts stairs below an existing one when their footprints meet the landing")]
        public void StairsBelow()
        {
            var upper = TransportTestKit.Run(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 10, 3)).State;
            var run = TransportTestKit.Run(upper, TransportTestKit.Transport("stairs", 10, 2));
            Assert.True(run.Result.Ok);
            TransportTestKit.AssertTransportPart(Grid.OccupantAt(run.State.Grid, 3, 10), "t1", "footprint");
        }

        [Fact(DisplayName = "rejects a footprint cell without structure as NO_FLOOR")]
        public void RejectsNoFloor()
        {
            Assert.Equal("NO_FLOOR", TransportTestKit.Rejection(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 78, 2)));
        }

        [Fact(DisplayName = "places stairs over a unit: the unit stays in the back layer")]
        public void StairsOverUnit()
        {
            var tower = TransportTestKit.TowerWith(("office", 2, 12));
            var run = TransportTestKit.Run(tower, TransportTestKit.Transport("stairs", 10, 2));
            Assert.True(run.Result.Ok);
            Assert.Equal(1, run.State.Units.Count);
            Assert.Equal("unit", Grid.OccupantAt(run.State.Grid, 2, 12)?.Kind);
            Assert.Contains(run.State.Grid.Levels["2"].Occupants, span => span.Occupant.Kind == "transport");
        }

        [Fact(DisplayName = "rejects stairs over a shaft as CELL_OCCUPIED")]
        public void RejectsOverShaft()
        {
            var tower = TransportTestKit.TowerWith();
            tower.Money = 10_000_000;
            var built = CommandTestKit.RunWithSites(tower, new BuildShaftCommand { ShaftType = "standard", X = 12, Bottom = 1, Top = 4 }, "c0").State;
            Assert.Equal("CELL_OCCUPIED", TransportTestKit.Rejection(built, TransportTestKit.Transport("stairs", 10, 2)));
        }

        [Fact(DisplayName = "rejects a footprint on another footprint as CELL_OCCUPIED")]
        public void RejectsOnFootprint()
        {
            var tower = TransportTestKit.Run(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 10, 2)).State;
            Assert.Equal("CELL_OCCUPIED", TransportTestKit.Rejection(tower, TransportTestKit.Transport("stairs", 12, 2)));
        }

        [Fact(DisplayName = "rejects a missing landing floor as TRANSPORT_LANDING")]
        public void RejectsMissingLanding()
        {
            Assert.Equal("TRANSPORT_LANDING", TransportTestKit.Rejection(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 10, 70)));
        }

        [Fact(DisplayName = "rejects a landing cell without floor as TRANSPORT_LANDING")]
        public void RejectsLandingWithoutFloor()
        {
            var tower = TransportTestKit.TowerWith();
            Grid.ClearStructure(tower.Grid, 3, 13, 80);
            Assert.Equal("TRANSPORT_LANDING", TransportTestKit.Rejection(tower, TransportTestKit.Transport("stairs", 10, 2)));
        }

        [Fact(DisplayName = "lets the landing rest over a unit")]
        public void LandingOverUnit()
        {
            var tower = TransportTestKit.TowerWith(("office", 3, 12));
            var run = TransportTestKit.Run(tower, TransportTestKit.Transport("stairs", 10, 2));
            Assert.True(run.Result.Ok);
            Assert.Equal("unit", Grid.OccupantAt(run.State.Grid, 3, 12)?.Kind);
        }

        [Fact(DisplayName = "rejects the subway tunnel level and the top level")]
        public void RejectsReservedLevels()
        {
            Assert.Equal("LEVEL_RESERVED", TransportTestKit.Rejection(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 10, -10)));
            Assert.Equal("OUT_OF_BOUNDS", TransportTestKit.Rejection(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 10, 104)));
        }

        [Fact(DisplayName = "rejects stairs past the right edge of the site")]
        public void RejectsPastRightEdge()
        {
            Assert.Equal("OUT_OF_BOUNDS", TransportTestKit.Rejection(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 372, 2)));
        }

        [Fact(DisplayName = "rejects an unknown transport type")]
        public void RejectsUnknownType()
        {
            Assert.Equal("INVALID_COMMAND", TransportTestKit.Rejection(TransportTestKit.TowerWith(), TransportTestKit.Transport("ramp", 10, 2)));
        }

        [Fact(DisplayName = "rejects stairs the balance cannot pay for")]
        public void RejectsInsufficientFunds()
        {
            var tower = TransportTestKit.TowerWith();
            tower.Money = 4_999;
            Assert.Equal("INSUFFICIENT_FUNDS", TransportTestKit.Rejection(tower, TransportTestKit.Transport("stairs", 10, 2)));
        }

        [Fact(DisplayName = "rejects any construction while the balance is negative")]
        public void RejectsNegativeBalance()
        {
            var tower = TransportTestKit.TowerWith();
            tower.Money = -1;
            Assert.Equal("NEGATIVE_BALANCE", TransportTestKit.Rejection(tower, TransportTestKit.Transport("stairs", 10, 2)));
        }
    }

    /// <summary>Port of the limit block of commands/build-transport.test.ts.</summary>
    public class BuildTransportLimitTests
    {
        private static TowerState StackedTower(int count)
        {
            var tower = TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(70, 0, 10)).State;
            tower.Money = 10_000_000;
            for (var level = 2; level < 2 + count; level++)
            {
                tower = TransportTestKit.Run(tower, TransportTestKit.Transport("stairs", 0, level)).State;
            }
            return tower;
        }

        [Fact(DisplayName = "accepts the 64th and rejects the 65th as LIMIT_REACHED")]
        public void LimitsTransports()
        {
            var tower = StackedTower(63);
            Assert.Equal(63, tower.Transports.Count);
            var sixtyFourth = TransportTestKit.Run(tower, TransportTestKit.Transport("stairs", 0, 65));
            Assert.True(sixtyFourth.Result.Ok);
            Assert.Equal("LIMIT_REACHED", TransportTestKit.Rejection(sixtyFourth.State, TransportTestKit.Transport("stairs", 0, 66)));
            Assert.Equal("LIMIT_REACHED", TransportTestKit.Rejection(sixtyFourth.State, TransportTestKit.Transport("escalator", 20, 2)));
        }
    }

    /// <summary>Port of the escalator block of commands/build-transport.test.ts.</summary>
    public class BuildTransportEscalatorTests
    {
        [Fact(DisplayName = "places an escalator between two shop floors for $20,000")]
        public void BetweenShopFloors()
        {
            var tower = TransportTestKit.TowerWith(("retail-shop", 2, 40), ("fast-food", 3, 40));
            var run = TransportTestKit.Run(tower, TransportTestKit.Transport("escalator", 10, 2));
            Assert.Equal("c1", run.Result.Id);
            Assert.True(run.Result.Ok);
            Assert.Equal(0, run.Result.Step);
            Assert.Equal(20_000, run.Result.Cost);
            Assert.Equal(0, run.Result.Refund);
            var placed = Assert.Single(run.State.Transports.Values);
            Assert.Equal(("escalator", 10d, 2d), (placed.Type, placed.X, placed.Level));
        }

        [Fact(DisplayName = "places an escalator between empty floors")]
        public void BetweenEmptyFloors()
        {
            Assert.True(TransportTestKit.Run(TransportTestKit.TowerWith(), TransportTestKit.Transport("escalator", 10, 2)).Result.Ok);
        }

        [Fact(DisplayName = "places an escalator between the lobby and a shop floor")]
        public void BetweenLobbyAndShopFloor()
        {
            var tower = TransportTestKit.TowerWith(("single-room", 2, 40));
            Assert.True(TransportTestKit.Run(tower, TransportTestKit.Transport("escalator", 10, 1)).Result.Ok);
        }

        [Fact(DisplayName = "places an escalator between a shop floor and an office floor")]
        public void BetweenShopAndOffice()
        {
            var tower = TransportTestKit.TowerWith(("retail-shop", 2, 40), ("office", 3, 40));
            Assert.True(TransportTestKit.Run(tower, TransportTestKit.Transport("escalator", 10, 2)).Result.Ok);
        }

        [Fact(DisplayName = "places an escalator next to a tall unit")]
        public void NextToTallUnit()
        {
            var tower = TransportTestKit.TowerWith(("medical-center", 3, 40));
            Assert.True(TransportTestKit.Run(tower, TransportTestKit.Transport("escalator", 10, 2)).Result.Ok);
        }

        [Fact(DisplayName = "still lets stairs go between a shop floor and an office floor")]
        public void StairsBetweenShopAndOffice()
        {
            var tower = TransportTestKit.TowerWith(("retail-shop", 2, 40), ("office", 3, 40));
            Assert.True(TransportTestKit.Run(tower, TransportTestKit.Transport("stairs", 10, 2)).Result.Ok);
        }
    }

    /// <summary>Port of the escalator-level block of commands/build-transport.test.ts.</summary>
    public class BuildUnitOnEscalatorLevelsTests
    {
        private static TowerState EscalatorTower() =>
            TransportTestKit.Run(TransportTestKit.TowerWith(), TransportTestKit.Transport("escalator", 10, 2)).State;

        [Fact(DisplayName = "accepts any unit on either level of an escalator")]
        public void AcceptsAnyUnit()
        {
            Assert.True(TransportTestKit.Run(EscalatorTower(), TransportTestKit.Unit("office", 40, 2)).Result.Ok);
            Assert.True(TransportTestKit.Run(EscalatorTower(), TransportTestKit.Unit("office", 40, 3)).Result.Ok);
            Assert.True(TransportTestKit.Run(EscalatorTower(), TransportTestKit.Unit("medical-center", 40, 3)).Result.Ok);
            Assert.True(TransportTestKit.Run(EscalatorTower(), TransportTestKit.Unit("retail-shop", 40, 2)).Result.Ok);
        }

        [Fact(DisplayName = "lets an office go next to stairs")]
        public void OfficeNextToStairs()
        {
            var tower = TransportTestKit.Run(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 10, 2)).State;
            Assert.True(TransportTestKit.Run(tower, TransportTestKit.Unit("office", 40, 2)).Result.Ok);
        }

        [Fact(DisplayName = "rejects stairs closer than 8 columns to other stairs on the same level")]
        public void StairsTooClose()
        {
            var tower = TransportTestKit.Run(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 10, 2)).State;
            Assert.Equal("STAIRS_TOO_CLOSE", TransportTestKit.Rejection(tower, TransportTestKit.Transport("stairs", 20, 2)));
            Assert.True(TransportTestKit.Run(tower, TransportTestKit.Transport("stairs", 22, 2)).Result.Ok);
            Assert.True(TransportTestKit.Run(tower, TransportTestKit.Transport("stairs", 20, 4)).Result.Ok);
        }

        [Fact(DisplayName = "lets a unit go behind stairs, which pass over the back layer")]
        public void UnitBehindStairs()
        {
            var tower = TransportTestKit.Run(TransportTestKit.TowerWith(), TransportTestKit.Transport("stairs", 10, 2)).State;
            Assert.True(TransportTestKit.Run(tower, TransportTestKit.Unit("office", 10, 2)).Result.Ok);
        }

        [Fact(DisplayName = "lets a unit go behind an escalator, which passes over the back layer")]
        public void UnitBehindEscalator()
        {
            Assert.True(TransportTestKit.Run(EscalatorTower(), TransportTestKit.Unit("office", 10, 2)).Result.Ok);
        }
    }
}
