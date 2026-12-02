using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of commands/build-unit-limits.test.ts.</summary>
    public class BuildUnitLimitsTests
    {
        private static TowerState WideTower(double stars)
        {
            var plan = TowerBuilder.PlainTowerPlan(100, 0, 374);
            plan.Floors.Add(new PlannedFloors { From = 101, To = 101, X0 = 0, X1 = 374 });
            plan.Floors.Add(new PlannedFloors { From = -9, To = -1, X0 = 0, X1 = 374 });
            var state = TowerBuilder.BuildTower(plan).State;
            state.Money = 99_999_999;
            state.Stars = stars;
            return state;
        }

        private static Command Unit(string unitType, double x, double level) =>
            new BuildUnitCommand { UnitType = unitType, X = x, Level = level };

        /// <summary>Counts `count` units of the type toward a limit without laying them on the grid.</summary>
        private static TowerState WithStanding(TowerState tower, string unitType, int count)
        {
            for (var index = 0; index < count; index++)
            {
                var id = "u" + (900 + tower.Units.Count);
                tower.Units.Set(id, Units.NewUnit(id, unitType, 0, 2));
            }
            return tower;
        }

        // star unlock

        [Fact(DisplayName = "rejects a restaurant at 2 stars as STAR_LOCKED and accepts it at 3")]
        public void RestaurantStarLock()
        {
            Assert.Equal("STAR_LOCKED", CommandTestKit.Rejection(WideTower(2), Unit("restaurant", 0, 2)));
            Assert.True(CommandTestKit.Run(WideTower(3), Unit("restaurant", 0, 2)).Result.Ok);
        }

        public static IEnumerable<object[]> PlaceableTypes() =>
            BuildUnit.PlaceableUnitTypes.Select(type => new object[] { type });

        [Theory(DisplayName = "locks %s one star below its unlock rating")]
        [MemberData(nameof(PlaceableTypes))]
        public void LocksOneStarBelow(string unitType)
        {
            var unlockStars = Balance.UnitCatalog[unitType].UnlockStars;
            if (unlockStars == 1) return;
            var locked = unlockStars - 1;
            Assert.Equal("STAR_LOCKED", CommandTestKit.Rejection(WideTower(locked), Unit(unitType, 0, 2)));
        }

        [Fact(DisplayName = "answers STAR_LOCKED before any placement rule")]
        public void StarLockedFirst()
        {
            Assert.Equal("STAR_LOCKED", CommandTestKit.Rejection(WideTower(2), Unit("restaurant", 400, 2)));
            Assert.Equal("STAR_LOCKED", CommandTestKit.Rejection(WideTower(1), Unit("cathedral", 0, 2)));
        }

        [Fact(DisplayName = "answers NEGATIVE_BALANCE before STAR_LOCKED")]
        public void NegativeBalanceBeforeStarLock()
        {
            var tower = WideTower(1);
            tower.Money = -1;
            Assert.Equal("NEGATIVE_BALANCE", CommandTestKit.Rejection(tower, Unit("restaurant", 0, 2)));
        }

        [Fact(DisplayName = "charges nothing for a locked unit")]
        public void ChargesNothingWhenLocked()
        {
            var tower = WideTower(2);
            var run = CommandTestKit.Run(tower, Unit("restaurant", 0, 2));
            Assert.Equal(tower.Money, run.State.Money);
        }

        // limit groups

        [Theory(DisplayName = "%s: %s allows %i and rejects one more")]
        [InlineData("medical", "medical-center", 10, 2)]
        [InlineData("entertainment", "cinema", 16, 2)]
        [InlineData("entertainment", "party-hall", 16, 2)]
        [InlineData("commercial", "fast-food", 512, 2)]
        [InlineData("commercial", "restaurant", 512, 2)]
        [InlineData("commercial", "retail-shop", 512, 2)]
        [InlineData("parking", "parking-space", 512, -1)]
        [InlineData("subway", "subway-station", 1, -9)]
        [InlineData("cathedral", "cathedral", 1, 101)]
        public void AllowsLimitAndRejectsOneMore(string group, string unitType, int limit, int level)
        {
            Assert.Equal(limit, Balance.TowerLimits[group]);
            var atBoundary = WithStanding(WideTower(6), unitType, limit - 1);
            if (unitType == "parking-space") atBoundary.Units.Set("u899", Units.NewUnit("u899", "parking-ramp", 0, -1));
            var last = CommandTestKit.Run(atBoundary, Unit(unitType, unitType == "parking-space" ? 16 : 0, level));
            Assert.True(last.Result.Ok);
            Assert.Equal("LIMIT_REACHED", CommandTestKit.Rejection(last.State, Unit(unitType, 200, level)));
        }

        [Fact(DisplayName = "counts the units of one group together")]
        public void CountsGroupTogether()
        {
            var tower = WithStanding(WideTower(6), "cinema", 10);
            WithStanding(tower, "party-hall", 6);
            Assert.Equal("LIMIT_REACHED", CommandTestKit.Rejection(tower, Unit("cinema", 0, 2)));
            Assert.Equal("LIMIT_REACHED", CommandTestKit.Rejection(tower, Unit("party-hall", 0, 2)));
        }

        [Fact(DisplayName = "does not count units of other groups")]
        public void OtherGroupsDoNotCount()
        {
            var tower = WithStanding(WideTower(6), "security", 10);
            Assert.True(CommandTestKit.Run(tower, Unit("medical-center", 0, 2)).Result.Ok);
        }

        [Fact(DisplayName = "takes an 11th security office: security has no limit (service-units 2.3)")]
        public void SecurityHasNoLimit()
        {
            var tower = WideTower(6);
            for (var index = 0; index < 11; index++)
            {
                var outcome = CommandTestKit.Run(tower, Unit("security", index * 16, 2));
                Assert.True(outcome.Result.Ok);
                tower = outcome.State;
            }
        }

        [Fact(DisplayName = "answers LIMIT_REACHED before placement rules and after STAR_LOCKED")]
        public void LimitBeforePlacementAfterStarLock()
        {
            var full = WithStanding(WideTower(6), "medical-center", 10);
            Assert.Equal("LIMIT_REACHED", CommandTestKit.Rejection(full, Unit("medical-center", 400, 2)));
            var locked = WithStanding(WideTower(1), "medical-center", 10);
            Assert.Equal("STAR_LOCKED", CommandTestKit.Rejection(locked, Unit("medical-center", 0, 2)));
        }

        [Fact(DisplayName = "puts no limit on unlimited units")]
        public void UnlimitedUnits()
        {
            var tower = WithStanding(WideTower(6), "office", 600);
            Assert.True(CommandTestKit.Run(tower, Unit("office", 0, 2)).Result.Ok);
        }
    }
}
