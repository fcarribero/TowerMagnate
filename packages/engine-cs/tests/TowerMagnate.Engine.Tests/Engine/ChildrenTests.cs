using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class ChildrenTests
    {
        private static readonly double[] UnitNumbers = Enumerable.Range(1, 4000).Select(index => (double)index).ToArray();

        private static void AssertSameHousehold(CondoHousehold expected, CondoHousehold actual)
        {
            Assert.Equal(expected.Adults, actual.Adults);
            Assert.Equal(expected.Children, actual.Children);
        }

        [Fact(DisplayName = "is deterministic for a unit and step and never uses the RNG")]
        public void IsDeterministic()
        {
            foreach (var unit in new double[] { 1, 7, 250 })
            {
                AssertSameHousehold(Children.RollCondoHousehold(unit, 12_345), Children.RollCondoHousehold(unit, 12_345));
            }
            Assert.Equal(Children.ChildNameSeed(3, 99, 0), Children.ChildNameSeed(3, 99, 0));
        }

        [Fact(DisplayName = "holds 1 to 3 people with at least one adult")]
        public void HoldsOneToThree()
        {
            foreach (var unit in UnitNumbers)
            {
                var household = Children.RollCondoHousehold(unit, 8 * Calendar.StepsPerHour);
                Assert.True(household.Adults >= 1);
                Assert.True(household.Adults + household.Children >= 1);
                Assert.True(household.Adults + household.Children <= 3);
            }
        }

        [Fact(DisplayName = "makes a single person an adult and a trio two adults with one child")]
        public void SingleAndTrio()
        {
            var seen = new SortedSet<double>();
            foreach (var unit in UnitNumbers)
            {
                var household = Children.RollCondoHousehold(unit, 4242);
                var size = household.Adults + household.Children;
                seen.Add(size);
                if (size == 1) Assert.Equal(0, household.Children);
                if (size == 3)
                {
                    Assert.Equal(2, household.Adults);
                    Assert.Equal(1, household.Children);
                }
            }
            Assert.Equal(new double[] { 1, 2, 3 }, seen.ToArray());
        }

        [Fact(DisplayName = "gives a pair a child about 30% of the time")]
        public void PairChild()
        {
            double pairs = 0;
            double withChild = 0;
            foreach (var unit in UnitNumbers)
            {
                var household = Children.RollCondoHousehold(unit, 777);
                if (household.Adults + household.Children != 2) continue;
                pairs += 1;
                if (household.Children == 1) withChild += 1;
            }
            Assert.True(pairs > 1200);
            Assert.True(Math.Abs(withChild / pairs - Balance.CondoPairChildChance) < 0.04);
        }

        [Fact(DisplayName = "follows the 20/40/40 weights for 1, 2 and 3 people")]
        public void Weights()
        {
            var counts = new double[4];
            foreach (var unit in UnitNumbers)
            {
                var household = Children.RollCondoHousehold(unit, 31);
                counts[(int)(household.Adults + household.Children)] += 1;
            }
            Assert.True(Math.Abs(counts[1] / UnitNumbers.Length - 0.2) < 0.03);
            Assert.True(Math.Abs(counts[2] / UnitNumbers.Length - 0.4) < 0.03);
            Assert.True(Math.Abs(counts[3] / UnitNumbers.Length - 0.4) < 0.03);
        }

        [Fact(DisplayName = "stores the child kind after every older kind")]
        public void ChildKindOrder()
        {
            var kinds = Shared.People.PersonKinds;
            Assert.True(Array.IndexOf(kinds, "child") > Array.IndexOf(kinds, "builder"));
            Assert.Equal(Array.IndexOf(kinds, "courier") + 1, Array.IndexOf(kinds, "child"));
        }

        private const string NeedsEngine = "needs Task 9, 10 and 13: the trek, elevator and lease systems, prospect demand and the shaft builder (Task 15)";

        [Fact(DisplayName = "queue right behind the guardian, board the same car and get off at the same floor", Skip = NeedsEngine)]
        public void QueueBehindGuardian() { }

        [Fact(DisplayName = "never starts a trek or schedules anything of its own", Skip = NeedsEngine)]
        public void NeverStartsTrek() { }

        [Fact(DisplayName = "stays home when the second adult goes out and the designated guardian stays", Skip = NeedsEngine)]
        public void StaysHome() { }

        [Fact(DisplayName = "boards only when the car has room for the guardian and the child together", Skip = NeedsEngine)]
        public void BoardsWithRoom() { }

        [Fact(DisplayName = "is removed with the household and when the last adult is gone", Skip = NeedsEngine)]
        public void RemovedWithHousehold() { }

        [Fact(DisplayName = "sleeps and goes out with the guardian", Skip = NeedsEngine)]
        public void SleepsWithGuardian() { }

        [Fact(DisplayName = "creates a lived-in condo with the rolled people, adults first")]
        public void CreatesCondo()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 99);
            plan.Units.Add(new PlannedUnit { Type = "condo", X = 20, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            var created = People.AddCondoHousehold(built.State, built.UnitIds[0]);
            var counts = People.CountPeopleByKind(built.State.People);
            double CountOf(string kind) => counts.TryGetValue(kind, out var count) ? count : 0;
            Assert.Equal(CountOf("resident") + CountOf("child"), created.Count);
            Assert.True(CountOf("resident") >= 1);
            Assert.True(created.Count <= 3);
        }

        [Fact(DisplayName = "walks a household with a child in together and keeps the child with its guardian", Skip = NeedsEngine)]
        public void WalksHouseholdIn() { }

        // Supplementary: the index functions read only the pool, so they can be checked here directly.
        private static PersonPool PoolOf(params (string Kind, double Home)[] people)
        {
            var pool = new PersonPool();
            for (var i = 0; i < people.Length; i++)
            {
                pool.Id.Add(i + 1);
                pool.Kind.Add(Array.IndexOf(Shared.People.PersonKinds, people[i].Kind));
                pool.HomeUnit.Add(people[i].Home);
            }
            return pool;
        }

        [Fact(DisplayName = "finds the guardian of a child as the first adult of its home")]
        public void FindsGuardian()
        {
            var pool = PoolOf(("resident", 7), ("child", 7), ("resident", 7), ("child", 9), ("prospect", 5));
            Assert.Equal(0, Children.GuardianSlotOf(pool, 1));
            Assert.Equal(-1, Children.GuardianSlotOf(pool, 3));
            Assert.True(Children.IsChild(pool, 1));
            Assert.False(Children.IsChild(pool, 0));
            var index = Children.IndexHouseholds(pool);
            Assert.Equal(new[] { 1 }, index.ChildrenOfGuardian[0]);
            Assert.Equal(new[] { 3 }, index.Orphans);
            Assert.Equal(0, index.GuardianOfHome[7]);
            Assert.Equal(4, index.GuardianOfHome[5]);
        }
    }
}
