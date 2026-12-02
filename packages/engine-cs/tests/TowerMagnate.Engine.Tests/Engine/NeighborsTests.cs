using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class NeighborsTests
    {
        private static (TowerState State, List<string> Ids) Tower(PlannedUnit[] units, params int[] vacant)
        {
            var plan = TowerBuilder.PlainTowerPlan(6, 0, 200);
            plan.Units.AddRange(units);
            var built = TowerBuilder.BuildTower(plan);
            var state = built.State;
            state.Step = 100_000;
            for (var index = 0; index < built.UnitIds.Count; index++)
            {
                var unit = state.Units[built.UnitIds[index]];
                if (vacant.Contains(index)) continue;
                if (unit.Type == "condo") unit.Sale = new CondoSale();
                else if (unit.Type == "office" || unit.Type == "retail-shop") unit.Lease = LeaseOf();
                else if (unit.Hotel != null) unit.Hotel.StayEndStep = state.Step + 1_000;
            }
            return (state, built.UnitIds);
        }

        private static PlannedUnit Placed(string type, double level, double x) => new PlannedUnit { Type = type, Level = level, X = x };

        private static Lease LeaseOf() => new Lease { Rent = 10_000, AnchorStep = 0, NextDueStep = 1e9 };

        /// <summary>Sets a unit's price so that its own value (fair price over price) is `value`.</summary>
        private static void PriceFor(TowerState state, string id, double value)
        {
            var unit = state.Units[id];
            unit.Price = JsMath.Round(unit.Appraisal / value);
        }

        private static List<string> Sorted(IEnumerable<string> ids) => ids.OrderBy(id => id, StringComparer.Ordinal).ToList();

        [Fact(DisplayName = "finds units side by side on the same level and units above or below sharing a column")]
        public void FindsTouchingUnits()
        {
            var (state, ids) = Tower(new[]
            {
                Placed("office", 3, 40),
                Placed("office", 3, 49),
                Placed("office", 3, 59),
                Placed("office", 4, 48),
                Placed("office", 2, 31),
            });
            var near = Neighbors.TouchingUnits(state, state.Units[ids[0]]).Select(unit => unit.Id);
            Assert.Equal(Sorted(new[] { ids[1], ids[3] }), Sorted(near));
        }

        [Fact(DisplayName = "finds the same units through the level index as by scanning every unit")]
        public void LevelIndexMatchesScan()
        {
            var (state, ids) = Tower(new[]
            {
                Placed("office", 3, 40),
                Placed("office", 3, 49),
                Placed("condo", 4, 30),
                Placed("single-room", 2, 44),
                Placed("office", 5, 40),
            });
            var index = Neighbors.EvaluatedByLevel(state);
            foreach (var id in ids)
            {
                var unit = state.Units[id];
                var byScan = Sorted(Neighbors.TouchingUnits(state, unit).Select(other => other.Id));
                Assert.Equal(byScan, Sorted(Neighbors.TouchingUnits(state, unit, index).Select(other => other.Id)));
            }
        }

        private static (TowerState State, string A, string B) Pair(double ownA, double ownB, bool vacantB = false)
        {
            var (state, ids) = Tower(
                new[] { Placed("office", 3, 40), Placed("office", 3, 49) },
                vacantB ? new[] { 1 } : new int[0]);
            var a = ids[0];
            var b = ids[1];
            PriceFor(state, a, ownA);
            PriceFor(state, b, ownB);
            return (state, a, b);
        }

        [Fact(DisplayName = "takes 15% of the gap to a worse neighbor")]
        public void TakesFifteenPercentOfGap()
        {
            var (state, a, b) = Pair(1.0, 0.6);
            var result = UnitValue.Of(state, state.Units[a]);
            Vitest.ToBeCloseTo(1.0, result.Own, 3);
            Vitest.ToBeCloseTo(0.94, result.Value, 3);
            Assert.Equal(b, result.PulledBy);
        }

        [Fact(DisplayName = "never lifts a unit next to a better neighbor")]
        public void NeverLiftsUnit()
        {
            var (state, a, _) = Pair(1.0, 1.3);
            var result = UnitValue.Of(state, state.Units[a]);
            Vitest.ToBeCloseTo(1.0, result.Value, 3);
            Assert.Null(result.PulledBy);
        }

        [Fact(DisplayName = "ignores a vacant neighbor")]
        public void IgnoresVacantNeighbor()
        {
            var (state, a, _) = Pair(1.0, 0.3, true);
            Assert.Null(UnitValue.Of(state, state.Units[a]).PulledBy);
        }

        [Fact(DisplayName = "pulls from the neighbor own value, so two poor units do not drift day after day")]
        public void PullsFromOwnValue()
        {
            var (state, a, b) = Pair(0.75, 0.6);
            Vitest.ToBeCloseTo(0.75 - 0.15 * 0.15, UnitValue.Of(state, state.Units[a]).Value, 3);
            Assert.Null(UnitValue.Of(state, state.Units[b]).PulledBy);
            UnitEvaluation.StoreDailyGrades(state);
            var first = new[] { state.Units[a].Evaluation, state.Units[b].Evaluation };
            UnitEvaluation.StoreDailyGrades(state);
            Assert.Equal(first, new[] { state.Units[a].Evaluation, state.Units[b].Evaluation });
        }

        [Fact(DisplayName = "counts only the single worst neighbor")]
        public void CountsOnlyWorstNeighbor()
        {
            var (state, ids) = Tower(new[]
            {
                Placed("office", 3, 40),
                Placed("office", 3, 49),
                Placed("office", 3, 31),
            });
            var (a, b, c) = (ids[0], ids[1], ids[2]);
            PriceFor(state, a, 1.0);
            PriceFor(state, b, 0.9);
            PriceFor(state, c, 0.5);
            var result = UnitValue.Of(state, state.Units[a]);
            Assert.Equal(c, result.PulledBy);
            Vitest.ToBeCloseTo(0.925, result.Value, 3);
        }

        [Fact(DisplayName = "is infinite at a price of 0")]
        public void InfiniteAtPriceZero()
        {
            var (state, ids) = Tower(new[] { Placed("office", 3, 40) });
            state.Units[ids[0]].Price = 0;
            Assert.Equal(double.PositiveInfinity, UnitValue.OwnValue(state, state.Units[ids[0]]));
        }

        [Fact(DisplayName = "uses what the hotel stay paid, not a price changed after check-in")]
        public void UsesStayRate()
        {
            var (state, ids) = Tower(new[] { Placed("single-room", 3, 40) });
            var room = state.Units[ids[0]];
            room.Hotel!.StayRate = room.Appraisal;
            room.Price = room.Appraisal * 3;
            Vitest.ToBeCloseTo(1, UnitValue.OwnValue(state, room), 3);
        }
    }
}
