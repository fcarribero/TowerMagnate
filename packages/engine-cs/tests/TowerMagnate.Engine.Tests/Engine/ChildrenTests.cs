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

        private static readonly Engine FamilyEngine = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new SimulationSystem[] { Trek.CreateTrekSystem(), Elevators.CreateElevatorSystem(), Trek.CreateChildSystem() }));

        private const double ShaftColumn = 62;
        private const double Home = 7;

        private static TowerState BuildFamilyTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(6, 0, 99);
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = 6 });
            return TowerBuilder.BuildTower(plan).State;
        }

        private static double AddHome(TowerState state, string kind, double level = 1) =>
            People.AddPerson(state, new NewPerson { Kind = kind, HomeUnit = Home, Level = level, Column = ShaftColumn, NameSeed = 1 });

        private static (int Slot, double Level, double Column, string Phase, double DueStep) ViewOf(TowerState state, double id)
        {
            var slot = People.SlotOfPerson(state.People, id);
            return (slot, state.People.Level[slot], state.People.Column[slot], Trek.TrekPhaseAt(state.People, slot), state.People.DueStep[slot]);
        }

        private static void Send(TowerState state, double id, TrekPlace to) =>
            Trek.StartTrek(TrekTestKit.ContextOf(state), People.SlotOfPerson(state.People, id), to);

        private static ElevatorCar? CarOf(TowerState state) => state.Shafts.Values.First().Cars.FirstOrDefault();

        private static TowerState StepOnce(TowerState state) => TrekTestKit.StepCopy(FamilyEngine, state, 1);

        [Fact(DisplayName = "queue right behind the guardian, board the same car and get off at the same floor")]
        public void QueueBehindGuardian()
        {
            var state = BuildFamilyTower();
            var child = AddHome(state, "child");
            var adult = AddHome(state, "resident");
            Send(state, adult, new TrekPlace(4, 30));
            Assert.Equal("queued", ViewOf(state, adult).Phase);
            Assert.Equal("queued", ViewOf(state, child).Phase);
            var queue = state.Shafts.Values.First().Queues.Values.FirstOrDefault()?.Up ?? new List<QueueEntry>();
            Assert.Equal(new[] { "p" + adult, "p" + child }, queue.Select(entry => entry.Person));
            Assert.Equal(ViewOf(state, adult).Column + 1, ViewOf(state, child).Column);

            var apartSteps = 0;
            var longestApart = 0;
            var together = 0;
            for (var count = 0; count < 600; count++)
            {
                state = StepOnce(state);
                var riders = CarOf(state)?.Riders ?? new List<string>();
                var adultIn = riders.Contains("p" + adult);
                var childIn = riders.Contains("p" + child);
                if (adultIn && childIn) together += 1;
                apartSteps = adultIn != childIn ? apartSteps + 1 : 0;
                longestApart = Math.Max(longestApart, apartSteps);
                if (ViewOf(state, adult).Phase == "idle" && ViewOf(state, child).Phase == "idle") break;
            }
            Assert.True(together > 0);
            Assert.True(longestApart <= 1);
            foreach (var id in new[] { adult, child })
            {
                var view = ViewOf(state, id);
                Assert.Equal(4, view.Level);
                Assert.Equal(30, view.Column);
                Assert.Equal("idle", view.Phase);
            }
            Assert.Empty(CarOf(state)!.Riders);
        }

        [Fact(DisplayName = "never starts a trek or schedules anything of its own")]
        public void NeverStartsTrek()
        {
            var state = BuildFamilyTower();
            var child = AddHome(state, "child", 3);
            var adult = AddHome(state, "resident", 3);
            for (var count = 0; count < 50; count++) state = StepOnce(state);
            var view = ViewOf(state, child);
            Assert.Equal("idle", view.Phase);
            Assert.Equal(People.NothingDue, view.DueStep);
            Assert.Equal(3, view.Level);
            Send(state, adult, new TrekPlace(5, 70));
            for (var count = 0; count < 30; count++)
            {
                state = StepOnce(state);
                Assert.Equal(People.NothingDue, ViewOf(state, child).DueStep);
            }
        }

        [Fact(DisplayName = "stays home when the second adult goes out and the designated guardian stays")]
        public void StaysHome()
        {
            var state = BuildFamilyTower();
            var guardian = AddHome(state, "resident", 2);
            var other = AddHome(state, "resident", 2);
            var child = AddHome(state, "child", 2);
            Assert.Equal(People.SlotOfPerson(state.People, guardian), Children.GuardianSlotOf(state.People, People.SlotOfPerson(state.People, child)));
            Send(state, other, new TrekPlace(5, 70));
            Assert.NotEqual("idle", ViewOf(state, other).Phase);
            for (var count = 0; count < 12; count++)
            {
                state = StepOnce(state);
                var view = ViewOf(state, child);
                Assert.Equal(2, view.Level);
                Assert.Equal(ShaftColumn, view.Column);
                Assert.Equal("idle", view.Phase);
            }
        }

        [Fact(DisplayName = "boards only when the car has room for the guardian and the child together")]
        public void BoardsWithRoom()
        {
            var state = BuildFamilyTower();
            var child = AddHome(state, "child");
            var adult = AddHome(state, "resident");
            var theCar = CarOf(state) ?? throw new InvalidOperationException("no car");
            for (var index = 0; index < 20; index++)
            {
                theCar.Riders.Add("p" + (9000 + index));
                theCar.Trips.Add(new RiderTrip { Destination = 6, BoardedStep = 0, WaitSteps = 0 });
            }
            Send(state, adult, new TrekPlace(4, 30));
            var apartSteps = 0;
            var longestApart = 0;
            for (var count = 0; count < 400; count++)
            {
                state = StepOnce(state);
                var riders = CarOf(state)?.Riders ?? new List<string>();
                var adultIn = riders.Contains("p" + adult);
                var childIn = riders.Contains("p" + child);
                apartSteps = adultIn != childIn ? apartSteps + 1 : 0;
                longestApart = Math.Max(longestApart, apartSteps);
            }
            Assert.True(longestApart <= 1);
            foreach (var id in new[] { adult, child })
            {
                var view = ViewOf(state, id);
                Assert.Equal(4, view.Level);
                Assert.Equal("idle", view.Phase);
            }
        }

        [Fact(DisplayName = "is removed with the household and when the last adult is gone")]
        public void RemovedWithHousehold()
        {
            var state = BuildFamilyTower();
            var child = AddHome(state, "child");
            var adult = AddHome(state, "resident");
            var gone = People.RemovePeopleOfUnit(state, "u" + Home);
            Assert.Contains("p" + child, gone);
            Assert.Empty(People.ListPeople(state.People));

            var other = BuildFamilyTower();
            var orphan = AddHome(other, "child");
            var parent = AddHome(other, "resident");
            People.RemovePerson(other, parent);
            var after = StepOnce(other);
            Assert.Equal(-1, People.SlotOfPerson(after.People, orphan));
            Assert.True(adult > 0);
        }

        [Fact(DisplayName = "sleeps and goes out with the guardian")]
        public void SleepsWithGuardian()
        {
            var state = BuildFamilyTower();
            var adult = AddHome(state, "resident");
            var child = AddHome(state, "child");
            var adultSlot = People.SlotOfPerson(state.People, adult);
            var childSlot = People.SlotOfPerson(state.People, child);
            state.People.Trip[adultSlot] = 0;
            Assert.Equal(OutsideTower.IsAsleep(state.People, adultSlot), OutsideTower.IsAsleep(state.People, childSlot));
            Assert.Equal(OutsideTower.IsOutsideTower(state.People, adultSlot), OutsideTower.IsOutsideTower(state.People, childSlot));
        }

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

        [Fact(DisplayName = "walks a household with a child in together and keeps the child with its guardian")]
        public void WalksHouseholdIn()
        {
            var demand = Prospects.CreateProspectDemand();
            var walkEngine = Step.CreateEngine(new EngineRules(
                Commands.TowerCommandHandlers,
                new[]
                {
                    Scheduler.CreateScheduler(demand.RollHooks),
                    Leases.CreateLeaseSystem(),
                    Trek.CreateTrekSystem(),
                    demand.System,
                    Elevators.CreateElevatorSystem(),
                    Trek.CreateChildSystem(),
                }));
            double CountOf(TowerState state, string kind) =>
                People.CountPeopleByKind(state.People).TryGetValue(kind, out var count) ? count : 0;
            TowerState? found = null;
            for (var seed = 1; found == null && seed < 400; seed++)
            {
                var plan = TowerBuilder.PlainTowerPlan(3, 0, 99);
                plan.Seed = seed;
                plan.Units.Add(new PlannedUnit { Type = "condo", X = 60, Level = 2 });
                var built = TowerBuilder.BuildTower(plan);
                RoutingTowers.AddFlight(built.State, "stairs", 20, 1);
                // TS also sets a `priceLevel` field the unit no longer has; it changes nothing, so it is left out.
                built.State.Step = seed * Clock.StepsPerDay;
                var afterRoll = walkEngine.Step(built.State, Array.Empty<QueuedCommand>(), (int)(8 * Calendar.StepsPerHour)).State;
                if (CountOf(afterRoll, "child") > 0) found = afterRoll;
            }
            if (found == null) throw new InvalidOperationException("No seed made a household with a child");
            Assert.True(CountOf(found, "prospect") >= 1);
            var settled = walkEngine.Step(found, Array.Empty<QueuedCommand>(), (int)Clock.StepsPerDay).State;
            var people = People.ListPeople(settled.People);
            var child = people.FirstOrDefault(person => person.Kind == "child");
            var guardian = people.FirstOrDefault(person => person.Kind == "resident");
            Assert.NotNull(child);
            Assert.NotNull(guardian);
            Assert.Equal(guardian!.HomeUnit, child!.HomeUnit);
            Assert.True(people.Count <= 3);
        }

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
