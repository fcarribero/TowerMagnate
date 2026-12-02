using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of commands/buy-upgrade.test.ts.</summary>
    public class BuyUpgradeTests
    {
        private static (TowerState Tower, string UnitId) TowerWith(string type)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 40);
            plan.Units = new List<PlannedUnit> { new PlannedUnit { Type = type, X = 0, Level = 2 } };
            var built = TowerBuilder.BuildTower(plan);
            built.State.Money = 10_000_000;
            return (built.State, built.UnitIds[0]);
        }

        private static QueuedCommand Buy(string unitId, string upgradeId, string id = "c1") =>
            new QueuedCommand { Id = id, Command = new BuyUpgradeCommand { UnitId = unitId, UpgradeId = upgradeId } };

        /// <summary>Steps a copy, so the tower passed in stays as it was, as in TS.</summary>
        private static StepResult StepOf(TowerState tower, params QueuedCommand[] commands) =>
            Step.Run(tower.Clone(), commands, 0);

        private static Dictionary<string, double>? Levels(TowerState state, string unitId)
        {
            var upgrades = state.Units[unitId].Upgrades;
            return upgrades?.Entries.ToDictionary(entry => entry.Key, entry => entry.Value);
        }

        [Fact(DisplayName = "prices a level at a quarter of the unit price times the level")]
        public void PricesLevel()
        {
            Assert.Equal(25_000, Balance.UpgradePrice("security", 0));
            Assert.Equal(50_000, Balance.UpgradePrice("security", 1));
            Assert.Equal(75_000, Balance.UpgradePrice("security", 2));
        }

        [Fact(DisplayName = "charges the price and raises the level by one")]
        public void ChargesAndRaises()
        {
            var (tower, unitId) = TowerWith("security");
            var first = StepOf(tower, Buy(unitId, "cameras"));
            var only = Assert.Single(first.Results);
            Assert.Equal("c1", only.Id);
            Assert.True(only.Ok);
            Assert.Equal(0, only.Step);
            Assert.Equal(25_000, only.Cost);
            Assert.Equal(0, only.Refund);
            Assert.Equal(new Dictionary<string, double> { ["cameras"] = 1 }, Levels(first.State, unitId));
            Assert.Equal(tower.Money - 25_000, first.State.Money);
            var firstMoney = first.State.Money;
            var second = StepOf(first.State, Buy(unitId, "cameras"), Buy(unitId, "guards", "c2"));
            Assert.Equal(new List<bool> { true, true }, second.Results.Select(result => result.Ok).ToList());
            Assert.Equal(new Dictionary<string, double> { ["cameras"] = 2, ["guards"] = 1 }, Levels(second.State, unitId));
            Assert.Equal(firstMoney - 50_000 - 25_000, second.State.Money);
        }

        [Fact(DisplayName = "leaves the tower as it was when it is refused")]
        public void LeavesTowerWhenRefused()
        {
            var (tower, unitId) = TowerWith("security");
            var refused = StepOf(tower, Buy(unitId, "accessControl"), Buy(unitId, "accessControl", "c2"));
            Assert.Equal(new List<bool> { true, true }, refused.Results.Select(result => result.Ok).ToList());
            var refusedMoney = refused.State.Money;
            var third = StepOf(refused.State, Buy(unitId, "accessControl", "c3"));
            Assert.False(third.Results[0].Ok);
            Assert.Equal("INVALID_COMMAND", third.Results[0].Error);
            Assert.Equal(new Dictionary<string, double> { ["accessControl"] = 2 }, Levels(third.State, unitId));
            Assert.Equal(refusedMoney, third.State.Money);
        }

        [Fact(DisplayName = "refuses an upgrade the unit type does not have, and an unknown unit")]
        public void RefusesMissingUpgradeAndUnknownUnit()
        {
            var (tower, unitId) = TowerWith("office");
            var missing = StepOf(tower, Buy(unitId, "cameras")).Results[0];
            Assert.False(missing.Ok);
            Assert.Equal("INVALID_COMMAND", missing.Error);
            var unknown = StepOf(tower, Buy("u999", "cameras")).Results[0];
            Assert.False(unknown.Ok);
            Assert.Equal("UNKNOWN_ENTITY", unknown.Error);
        }

        [Fact(DisplayName = "refuses when the money does not cover the price")]
        public void RefusesWithoutMoney()
        {
            var (tower, unitId) = TowerWith("security");
            tower.Money = 1_000;
            var run = StepOf(tower, Buy(unitId, "cameras"));
            Assert.False(run.Results[0].Ok);
            Assert.Null(run.State.Units[unitId].Upgrades);
        }
    }
}
