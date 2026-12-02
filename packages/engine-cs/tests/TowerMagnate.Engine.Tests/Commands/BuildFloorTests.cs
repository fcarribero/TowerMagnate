using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of commands/build-floor.test.ts. The TS row that sends a string level in a buildFloor
    /// command cannot be written here: the typed command class has a numeric level.
    /// </summary>
    public class BuildFloorTests
    {
        private static TowerState TowerWithMainLobby(double x0, double x1)
        {
            var tower = State.CreateTower(1);
            Grid.SetStructure(tower.Grid, 1, x0, x1, "lobby");
            tower.Grid.MainLobbyHeight = 1;
            return tower;
        }

        private static QueuedCommand Floor(double level, double x0, double x1) =>
            new QueuedCommand { Id = "c1", Command = new BuildFloorCommand { Level = level, X0 = x0, X1 = x1 } };

        /// <summary>Steps a copy, so the tower passed in stays as it was, as in TS.</summary>
        private static (TowerState State, CommandResult Result) Run(TowerState tower, QueuedCommand command)
        {
            var stepped = Step.Run(tower.Clone(), new[] { command }, 0);
            Assert.Single(stepped.Results);
            return (stepped.State, stepped.Results[0]);
        }

        private static string? Rejection(TowerState tower, QueuedCommand command)
        {
            var before = Hash.HashState(tower);
            var (state, result) = Run(tower, command);
            Assert.Equal(before, Hash.HashState(state));
            return result.Ok ? null : result.Error;
        }

        private static List<StructureSpan> Spans(TowerState state, double level) => state.Grid.Levels["" + level].Structure;

        [Fact(DisplayName = "lays floor above the main lobby and charges $500 per cell")]
        public void LaysFloor()
        {
            var (state, result) = Run(TowerWithMainLobby(10, 29), Floor(2, 10, 29));
            Assert.Equal("c1", result.Id);
            Assert.True(result.Ok);
            Assert.Equal(0, result.Step);
            Assert.Equal(10_000, result.Cost);
            Assert.Equal(0, result.Refund);
            var span = Assert.Single(Spans(state, 2));
            Assert.Equal(("floor", 10d, 29d), (span.Kind, span.X0, span.X1));
        }

        [Fact(DisplayName = "skips cells that already have structure and charges only new cells")]
        public void SkipsBuiltCells()
        {
            var tower = TowerWithMainLobby(10, 29);
            Grid.SetStructure(tower.Grid, 2, 15, 19, "floor");
            var (state, result) = Run(tower, Floor(2, 10, 29));
            Assert.True(result.Ok);
            Assert.Equal(15 * 500, result.Cost);
            var span = Assert.Single(Spans(state, 2));
            Assert.Equal(("floor", 10d, 29d), (span.Kind, span.X0, span.X1));
        }

        [Fact(DisplayName = "keeps lobby cells as lobby when the run crosses them")]
        public void KeepsLobbyCells()
        {
            var tower = TowerWithMainLobby(10, 29);
            tower.Grid.MainLobbyHeight = 2;
            Grid.SetStructure(tower.Grid, 2, 10, 19, "lobby");
            var (state, result) = Run(tower, Floor(2, 10, 29));
            Assert.True(result.Ok);
            Assert.Equal(10 * 500, result.Cost);
            Assert.Equal("lobby", Grid.StructureAt(state.Grid, 2, 12));
            Assert.Equal("floor", Grid.StructureAt(state.Grid, 2, 25));
        }

        [Fact(DisplayName = "builds basements under the lobby, which hang from the level above")]
        public void BuildsBasements()
        {
            var tower = TowerWithMainLobby(10, 29);
            var first = Run(tower, Floor(-1, 10, 29));
            Assert.True(first.Result.Ok);
            var second = Run(first.State, Floor(-2, 12, 20));
            Assert.True(second.Result.Ok);
            Assert.Equal(9 * 500, second.Result.Cost);
        }

        [Fact(DisplayName = "accepts floor on level 101 above a finished top floor")]
        public void AcceptsLevel101()
        {
            var tower = TowerWithMainLobby(10, 29);
            Grid.SetStructure(tower.Grid, 100, 10, 12, "floor");
            Assert.True(Run(tower, Floor(101, 10, 12)).Result.Ok);
        }

        [Fact(DisplayName = "counts a unit as support for the cells above it")]
        public void UnitIsSupport()
        {
            var tower = TowerWithMainLobby(10, 29);
            Grid.SetStructure(tower.Grid, 2, 10, 18, "floor");
            Grid.AddOccupant(tower.Grid, 3, 10, 18, new UnitOccupant { Id = "u1" });
            Assert.True(Run(tower, Floor(4, 10, 18)).Result.Ok);
        }

        [Fact(DisplayName = "rejects floor without support, so the main lobby bounds the floors above (C-03)")]
        public void RejectsWithoutSupport()
        {
            Assert.Equal("NO_SUPPORT", Rejection(TowerWithMainLobby(10, 29), Floor(2, 10, 30)));
            Assert.Equal("NO_SUPPORT", Rejection(TowerWithMainLobby(10, 29), Floor(3, 10, 12)));
        }

        [Fact(DisplayName = "rejects a basement without structure above it (C-04)")]
        public void RejectsUnsupportedBasement()
        {
            Assert.Equal("NO_SUPPORT", Rejection(TowerWithMainLobby(10, 29), Floor(-1, 5, 12)));
            Assert.Equal("NO_SUPPORT", Rejection(TowerWithMainLobby(10, 29), Floor(-2, 10, 12)));
        }

        [Fact(DisplayName = "rejects the floor tool on level 1 (C-07)")]
        public void RejectsLevelOne()
        {
            Assert.Equal("LOBBY_LEVEL_ONLY", Rejection(State.CreateTower(1), Floor(1, 0, 5)));
        }

        [Fact(DisplayName = "rejects levels 102 to 104 (C-08)")]
        public void RejectsLevels102To104()
        {
            var tower = TowerWithMainLobby(10, 29);
            Grid.SetStructure(tower.Grid, 101, 10, 12, "floor");
            Assert.Equal("CATHEDRAL_LEVEL_ONLY", Rejection(tower, Floor(102, 10, 12)));
        }

        [Fact(DisplayName = "rejects a run with nothing new to build (C-09)")]
        public void RejectsNothingToBuild()
        {
            var tower = TowerWithMainLobby(10, 29);
            Grid.SetStructure(tower.Grid, 2, 10, 29, "floor");
            Assert.Equal("NOTHING_TO_BUILD", Rejection(tower, Floor(2, 12, 20)));
        }

        [Fact(DisplayName = "rejects cells outside the grid and the subway tunnel (C-01, C-02)")]
        public void RejectsOutsideGrid()
        {
            var tower = TowerWithMainLobby(10, 29);
            Assert.Equal("OUT_OF_BOUNDS", Rejection(tower, Floor(2, 370, 375)));
            Assert.Equal("OUT_OF_BOUNDS", Rejection(tower, Floor(105, 0, 1)));
            Assert.Equal("OUT_OF_BOUNDS", Rejection(tower, Floor(0, 0, 1)));
            Assert.Equal("LEVEL_RESERVED", Rejection(tower, Floor(-10, 10, 12)));
        }

        [Fact(DisplayName = "rejects malformed commands before anything else")]
        public void RejectsMalformed()
        {
            var tower = TowerWithMainLobby(10, 29);
            Assert.Equal("INVALID_COMMAND", Rejection(tower, Floor(2, 20, 10)));
            Assert.Equal("INVALID_COMMAND", Rejection(tower, Floor(2.5, 10, 12)));
        }

        // money

        [Fact(DisplayName = "takes the cost from the balance and books it as construction")]
        public void TakesCost()
        {
            var tower = TowerWithMainLobby(10, 29);
            var (state, _) = Run(tower, Floor(2, 10, 29));
            Assert.Equal(tower.Money - 10_000, state.Money);
            Assert.Equal(0, state.Ledger.CurrentWeek["construction"].Income);
            Assert.Equal(-10_000, state.Ledger.CurrentWeek["construction"].Expense);
        }

        [Fact(DisplayName = "rejects any floor while the balance is negative (C-54)")]
        public void RejectsNegativeBalance()
        {
            var tower = TowerWithMainLobby(10, 29);
            tower.Money = -1;
            Assert.Equal("NEGATIVE_BALANCE", Rejection(tower, Floor(2, 10, 10)));
        }

        [Fact(DisplayName = "reports a negative balance before grid errors")]
        public void NegativeBalanceFirst()
        {
            var tower = TowerWithMainLobby(10, 29);
            tower.Money = -1;
            Assert.Equal("NEGATIVE_BALANCE", Rejection(tower, Floor(5, 10, 12)));
            Assert.Equal("NEGATIVE_BALANCE", Rejection(tower, Floor(2, 370, 380)));
        }

        [Fact(DisplayName = "rejects a floor that costs more than the balance (C-55)")]
        public void RejectsInsufficientFunds()
        {
            var tower = TowerWithMainLobby(10, 29);
            tower.Money = 20 * 500 - 1;
            Assert.Equal("INSUFFICIENT_FUNDS", Rejection(tower, Floor(2, 10, 29)));
        }

        [Fact(DisplayName = "builds when the cost equals the balance, leaving zero")]
        public void BuildsAtExactBalance()
        {
            var tower = TowerWithMainLobby(10, 29);
            tower.Money = 20 * 500;
            var (state, result) = Run(tower, Floor(2, 10, 29));
            Assert.True(result.Ok);
            Assert.Equal(0, state.Money);
        }

        [Fact(DisplayName = "reports grid errors before insufficient funds")]
        public void GridErrorsBeforeFunds()
        {
            var tower = TowerWithMainLobby(10, 29);
            tower.Money = 0;
            Assert.Equal("NO_SUPPORT", Rejection(tower, Floor(3, 10, 12)));
        }

        [Fact(DisplayName = "charges only for the new cells of a partly built run")]
        public void ChargesNewCells()
        {
            var tower = TowerWithMainLobby(10, 29);
            Grid.SetStructure(tower.Grid, 2, 10, 27, "floor");
            tower.Money = 1_000;
            var (state, result) = Run(tower, Floor(2, 10, 29));
            Assert.True(result.Ok);
            Assert.Equal(0, state.Money);
        }
    }
}
