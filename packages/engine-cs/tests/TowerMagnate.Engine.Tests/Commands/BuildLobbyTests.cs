using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of commands/build-lobby.test.ts.</summary>
    public class BuildLobbyTests
    {
        private static QueuedCommand Lobby(double level, double x0, double x1, double height = 1, string id = "c1") =>
            new QueuedCommand { Id = id, Command = new BuildLobbyCommand { Level = level, X0 = x0, X1 = x1, Height = height } };

        /// <summary>Steps a copy, so the tower passed in stays as it was, as in TS.</summary>
        private static StepResult Run(TowerState tower, params QueuedCommand[] commands) =>
            Step.Run(tower.Clone(), commands, 0);

        private static (TowerState State, CommandResult Result) LastResult(TowerState tower, params QueuedCommand[] commands)
        {
            var run = Run(tower, commands);
            if (run.Results.Count == 0) throw new InvalidOperationException("Expected a command result");
            return (run.State, run.Results[run.Results.Count - 1]);
        }

        private static string? Rejection(TowerState tower, QueuedCommand command)
        {
            var before = Hash.HashState(tower);
            var (state, result) = LastResult(tower, command);
            Assert.Equal(before, Hash.HashState(state));
            return result.Ok ? null : result.Error;
        }

        /// <summary>Main lobby on 10..29 and floors 2..level-1 over it, ready for a sky lobby on `level`.</summary>
        private static TowerState TowerReadyForSkyLobby(double level)
        {
            var tower = State.CreateTower(1);
            Grid.SetStructure(tower.Grid, 1, 10, 29, "lobby");
            tower.Grid.MainLobbyHeight = 1;
            for (double floorLevel = 2; floorLevel < level; floorLevel++) Grid.SetStructure(tower.Grid, floorLevel, 10, 29, "floor");
            return tower;
        }

        [Fact(DisplayName = "places the first main lobby anywhere on level 1 and charges $5,000 per cell")]
        public void PlacesFirstMainLobby()
        {
            var (state, result) = LastResult(State.CreateTower(1), Lobby(1, 100, 119));
            Assert.Equal("c1", result.Id);
            Assert.True(result.Ok);
            Assert.Equal(0, result.Step);
            Assert.Equal(100_000, result.Cost);
            Assert.Equal(0, result.Refund);
            var span = Assert.Single(state.Grid.Levels["1"].Structure);
            Assert.Equal(("lobby", 100d, 119d), (span.Kind, span.X0, span.X1));
            Assert.Equal(1, state.Grid.MainLobbyHeight);
        }

        [Fact(DisplayName = "covers every row of a tall lobby and charges columns times height")]
        public void CoversTallLobby()
        {
            var (state, result) = LastResult(State.CreateTower(1), Lobby(1, 0, 9, 3));
            Assert.True(result.Ok);
            Assert.Equal(10 * 3 * 5_000, result.Cost);
            Assert.Equal("lobby", Grid.StructureAt(state.Grid, 2, 5));
            Assert.Equal("lobby", Grid.StructureAt(state.Grid, 3, 5));
            Assert.Null(Grid.StructureAt(state.Grid, 4, 5));
            Assert.Equal(3, state.Grid.MainLobbyHeight);
        }

        [Fact(DisplayName = "extends the main lobby and skips columns that are already lobby (C-17)")]
        public void ExtendsMainLobby()
        {
            var (state, result) = LastResult(State.CreateTower(1), Lobby(1, 10, 19), Lobby(1, 15, 24));
            Assert.True(result.Ok);
            Assert.Equal(5 * 5_000, result.Cost);
            var span = Assert.Single(state.Grid.Levels["1"].Structure);
            Assert.Equal(("lobby", 10d, 24d), (span.Kind, span.X0, span.X1));
        }

        [Fact(DisplayName = "places a sky lobby on floor 15, converting floor and recording its height")]
        public void PlacesSkyLobby()
        {
            var tower = TowerReadyForSkyLobby(15);
            Grid.SetStructure(tower.Grid, 15, 10, 19, "floor");
            var (state, result) = LastResult(tower, Lobby(15, 10, 29, 2));
            Assert.True(result.Ok);
            Assert.Equal(20 * 2 * 5_000, result.Cost);
            Assert.Equal("lobby", Grid.StructureAt(state.Grid, 15, 12));
            Assert.Equal("lobby", Grid.StructureAt(state.Grid, 16, 25));
            Assert.Equal(2, state.Grid.SkyLobbyHeights["15"]);
        }

        [Fact(DisplayName = "allows separate sky lobby runs on one level")]
        public void SeparateSkyRuns()
        {
            var tower = TowerReadyForSkyLobby(30);
            var (_, result) = LastResult(tower, Lobby(30, 10, 12), Lobby(30, 20, 22));
            Assert.True(result.Ok);
        }

        [Fact(DisplayName = "rejects a lobby on a level that is not 1 or a sky lobby floor (C-15)")]
        public void RejectsWrongLevel()
        {
            Assert.Equal("LOBBY_FLOOR_NOT_ALLOWED", Rejection(TowerReadyForSkyLobby(16), Lobby(16, 10, 12)));
            Assert.Equal("LOBBY_FLOOR_NOT_ALLOWED", Rejection(State.CreateTower(1), Lobby(-1, 10, 12)));
        }

        [Fact(DisplayName = "rejects heights other than 1, 2 and 3 (C-16)")]
        public void RejectsBadHeight()
        {
            Assert.Equal("INVALID_COMMAND", Rejection(State.CreateTower(1), Lobby(1, 0, 5, 4)));
            Assert.Equal("INVALID_COMMAND", Rejection(State.CreateTower(1), Lobby(1, 9, 5)));
        }

        [Fact(DisplayName = "rejects a run where every column is already lobby (C-17)")]
        public void RejectsAllLobby()
        {
            var state = Run(State.CreateTower(1), Lobby(1, 10, 19)).State;
            Assert.Equal("NOTHING_TO_BUILD", Rejection(state, Lobby(1, 12, 15)));
        }

        [Fact(DisplayName = "keeps one height per lobby level (C-18)")]
        public void OneHeightPerLevel()
        {
            var state = Run(State.CreateTower(1), Lobby(1, 10, 19, 2)).State;
            Assert.Equal("LOBBY_HEIGHT_MISMATCH", Rejection(state, Lobby(1, 20, 25, 1)));
            var sky = Run(TowerReadyForSkyLobby(15), Lobby(15, 10, 12, 1)).State;
            Assert.Equal("LOBBY_HEIGHT_MISMATCH", Rejection(sky, Lobby(15, 20, 22, 3)));
        }

        [Fact(DisplayName = "keeps the main lobby contiguous (C-19)")]
        public void MainLobbyContiguous()
        {
            var state = Run(State.CreateTower(1), Lobby(1, 10, 19)).State;
            Assert.Equal("LOBBY_NOT_CONTIGUOUS", Rejection(state, Lobby(1, 21, 25)));
            Assert.True(LastResult(state, Lobby(1, 20, 25)).Result.Ok);
            Assert.True(LastResult(state, Lobby(1, 0, 9)).Result.Ok);
        }

        [Fact(DisplayName = "rejects a lobby over occupied cells on any of its rows (C-20)")]
        public void RejectsOccupied()
        {
            var tower = TowerReadyForSkyLobby(15);
            Grid.SetStructure(tower.Grid, 15, 10, 29, "floor");
            Grid.AddOccupant(tower.Grid, 16, 20, 28, new UnitOccupant { Id = "u1" });
            Assert.True(LastResult(tower, Lobby(15, 10, 20, 1)).Result.Ok);
            Assert.Equal("CELL_OCCUPIED", Rejection(tower, Lobby(15, 10, 20, 2)));
        }

        [Fact(DisplayName = "rejects a sky lobby without structure below it")]
        public void RejectsNoSupport()
        {
            Assert.Equal("NO_SUPPORT", Rejection(TowerReadyForSkyLobby(15), Lobby(15, 25, 35)));
            Assert.Equal("NO_SUPPORT", Rejection(State.CreateTower(1), Lobby(45, 10, 12)));
        }

        [Fact(DisplayName = "rejects cells outside the grid (C-01)")]
        public void RejectsOutsideGrid()
        {
            Assert.Equal("OUT_OF_BOUNDS", Rejection(State.CreateTower(1), Lobby(1, 370, 375)));
        }

        // money

        [Fact(DisplayName = "charges columns times height and books it as construction")]
        public void ChargesAndBooks()
        {
            var tower = State.CreateTower(1);
            var (state, result) = LastResult(tower, Lobby(1, 100, 109, 3));
            Assert.True(result.Ok);
            Assert.Equal(10 * 3 * 5_000, result.Cost);
            Assert.Equal(tower.Money - 150_000, state.Money);
            Assert.Equal(-150_000, state.Ledger.CurrentWeek["construction"].Expense);
        }

        [Fact(DisplayName = "rejects a lobby while the balance is negative, before level rules (C-54)")]
        public void RejectsNegativeBalance()
        {
            var tower = State.CreateTower(1);
            tower.Money = -500;
            Assert.Equal("NEGATIVE_BALANCE", Rejection(tower, Lobby(1, 100, 109)));
            Assert.Equal("NEGATIVE_BALANCE", Rejection(tower, Lobby(16, 10, 20)));
        }

        [Fact(DisplayName = "rejects a lobby that costs more than the balance (C-55)")]
        public void RejectsInsufficientFunds()
        {
            var tower = State.CreateTower(1);
            tower.Money = 10 * 2 * 5_000 - 1;
            Assert.Equal("INSUFFICIENT_FUNDS", Rejection(tower, Lobby(1, 100, 109, 2)));
        }

        [Fact(DisplayName = "reports lobby rules before insufficient funds")]
        public void LobbyRulesBeforeFunds()
        {
            var tower = State.CreateTower(1);
            tower.Money = 0;
            Assert.Equal("LOBBY_FLOOR_NOT_ALLOWED", Rejection(tower, Lobby(16, 10, 20)));
        }

        [Fact(DisplayName = "leaves the balance alone when a later command in the step is rejected")]
        public void LaterRejectionKeepsBalance()
        {
            var tower = State.CreateTower(1);
            tower.Money = 60_000;
            var run = Run(tower, Lobby(1, 100, 109), Lobby(1, 110, 119, 1, "c2"));
            Assert.Equal(new List<bool> { true, false }, run.Results.Select(result => result.Ok).ToList());
            Assert.Equal("INSUFFICIENT_FUNDS", run.Results[1].Error);
            Assert.Equal(10_000, run.State.Money);
        }
    }
}
