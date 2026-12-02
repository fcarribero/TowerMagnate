using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of lobbies.test.ts.</summary>
    public class LobbiesTests
    {
        private static TowerState Tower()
        {
            var state = TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(3, 0, 40)).State;
            state.Money = 10_000_000;
            return state;
        }

        /// <summary>A grid with lobby runs on level 1 only, as `[x0, x1]` pairs.</summary>
        private static GridState LobbyGrid(params (double X0, double X1)[] runs)
        {
            var grid = new GridState { MainLobbyHeight = 1 };
            grid.Levels.Set("1", new LevelRow
            {
                Structure = runs.Select(run => new StructureSpan { Kind = "lobby", X0 = run.X0, X1 = run.X1 }).ToList(),
                Occupants = new List<OccupantSpan>(),
            });
            return grid;
        }

        private static string Json(object? value) => JsonConvert.SerializeObject(value);

        private static Dictionary<string, double> Levels(JsRecord<double> upgrades) =>
            upgrades.Entries.ToDictionary(pair => pair.Key, pair => pair.Value);

        [Fact(DisplayName = "names each lobby by its base level and first column")]
        public void NamesLobbies()
        {
            var state = Tower();
            var lobbies = Lobbies.LobbiesOf(state.Grid);
            Assert.True(lobbies.Count > 0);
            var main = lobbies[0];
            Assert.Equal("l1x" + JsNumber.ToJsString(main.X0), main.Id);
            Assert.Equal(Json(main), Json(Lobbies.FindLobby(state.Grid, main.Id)));
        }

        [Fact(DisplayName = "keeps the higher level of each upgrade when two lobbies join, and both parts keep it after a split")]
        public void JoinAndSplit()
        {
            var state = new TowerState { Grid = LobbyGrid((0, 9), (20, 29)) };
            var two = Lobbies.LobbiesOf(state.Grid);
            if (two.Count < 2) throw new InvalidOperationException("two lobbies expected");
            var left = two[0];
            var right = two[1];
            Lobbies.SetLobbyUpgrade(state, left, "plants", 2);
            Lobbies.SetLobbyUpgrade(state, right, "plants", 1);
            Lobbies.SetLobbyUpgrade(state, right, "music", 3);
            // the gap is filled: one lobby from 0 to 29
            state.Grid = LobbyGrid((0, 29));
            var joined = Lobbies.LobbiesOf(state.Grid).FirstOrDefault() ?? throw new InvalidOperationException("one lobby expected");
            Assert.Equal(new Dictionary<string, double> { ["plants"] = 2, ["music"] = 3 }, Levels(Lobbies.LobbyUpgradesOf(state, joined)));
            Lobbies.SetLobbyUpgrade(state, joined, "lighting", 1);
            Assert.Equal(new[] { "l1x0" }, (state.Lobbies?.Keys ?? Enumerable.Empty<string>()).ToArray());
            // cut in two again: both parts keep every level
            state.Grid = LobbyGrid((0, 12), (16, 29));
            var parts = Lobbies.LobbiesOf(state.Grid);
            if (parts.Count < 2) throw new InvalidOperationException("two parts expected");
            var first = parts[0];
            var second = parts[1];
            foreach (var part in new[] { first, second })
            {
                Assert.Equal(
                    new Dictionary<string, double> { ["plants"] = 2, ["music"] = 3, ["lighting"] = 1 },
                    Levels(Lobbies.LobbyUpgradesOf(state, part)));
            }
            // writing one part keeps the other part's levels as they were
            Lobbies.SetLobbyUpgrade(state, first, "lighting", 2);
            Assert.Equal(2, Lobbies.LobbyUpgradesOf(state, first)["lighting"]);
            Assert.Equal(1, Lobbies.LobbyUpgradesOf(state, second)["lighting"]);
        }

        [Fact(DisplayName = "sells a level of a lobby upgrade at its cells price and raises it by one", Skip = "needs Task 11: the buyUpgrade command handler")]
        public void SellsUpgradeLevel()
        {
        }

        [Fact(DisplayName = "prices from the lobby cells, never below the base price")]
        public void PricesFromCells()
        {
            Assert.Equal(50_000, Balance.LobbyUpgradePrice(10, 0));
            Assert.Equal(125_000, Balance.LobbyUpgradePrice(100, 0));
            Assert.Equal(375_000, Balance.LobbyUpgradePrice(100, 2));
        }

        [Fact(DisplayName = "makes people in an upgraded lobby feel less noise, dirt and stress")]
        public void UpgradedLobbyComfort()
        {
            var state = new TowerState { Grid = LobbyGrid((0, 29)), Step = 0 };
            var heat = Heat.HeatOf(state);
            Heat.AddToCell(heat.Noise, 1, 5, 10);
            Heat.AddToCell(heat.Dirt, 1, 5, 2);
            var plain = Heat.StressPerMinute(10, 2);
            Vitest.ToBeCloseTo(plain, Lobbies.CellStressPerMinute(state, 1, 5));
            Assert.Null(Lobbies.LobbyComfortAt(state, 1, 5));
            var lobby = Lobbies.LobbiesOf(state.Grid).FirstOrDefault() ?? throw new InvalidOperationException("one lobby expected");
            Lobbies.SetLobbyUpgrade(state, lobby, "music", 1);
            Lobbies.SetLobbyUpgrade(state, lobby, "lighting", 2);
            Lobbies.SetLobbyUpgrade(state, lobby, "plants", 3);
            Vitest.ToBeCloseTo(Heat.StressPerMinute(10 * 0.8, 2 * 0.6) * 0.55, Lobbies.CellStressPerMinute(state, 1, 5));
            // a cell outside the lobby is felt as before
            Heat.AddToCell(heat.Noise, 1, 40, 10);
            Vitest.ToBeCloseTo(Heat.StressPerMinute(10, 0), Lobbies.CellStressPerMinute(state, 1, 40));
        }
    }
}
