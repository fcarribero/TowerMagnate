using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of prospects.test.ts.</summary>
    public class ProspectsTests
    {
        private const double FirstRoll = 8 * Calendar.StepsPerHour;
        /// <summary>Offices and shops roll from 07:00, inside the lease window.</summary>
        private const double FirstLeaseRoll = 7 * Calendar.StepsPerHour;
        private const double Saturday = 5 * Clock.StepsPerDay;

        private static readonly ProspectDemand Demand = Prospects.CreateProspectDemand();

        private static readonly Engine ProspectEngine = Step.CreateEngine(new EngineRules(
            Commands.TowerCommandHandlers,
            new[]
            {
                Scheduler.CreateScheduler(Demand.RollHooks),
                Leases.CreateLeaseSystem(),
                Trek.CreateTrekSystem(),
                Demand.System,
            }));

        private static StepResult Run(TowerState state, double steps, params QueuedCommand[] commands) =>
            ProspectEngine.Step(state, commands, (int)steps);

        private static (TowerState State, string Id) TowerWithVacantUnit(string unit, string priceLevel = "normal", bool reachable = true, double seed = 1)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 99);
            plan.Seed = seed;
            plan.Units.Add(new PlannedUnit { Type = unit, X = 60, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            if (reachable) RoutingTowers.AddFlight(built.State, "stairs", 20, 1);
            var id = built.UnitIds[0];
            built.State.Units[id].Price = Shared.Pricing.PriceOfLevel(unit, priceLevel);
            return (built.State, id);
        }

        private static double CountOf(TowerState state, string kind) =>
            People.CountPeopleByKind(state.People).TryGetValue(kind, out var count) ? count : 0;

        private static double ProspectCount(TowerState state) => CountOf(state, "prospect");

        [Trait("Category", "Slow")]
        [Theory(DisplayName = "send a prospect to a %s unit about %s of the time")]
        [InlineData("high", 0.1)]
        [InlineData("normal", 0.2)]
        [InlineData("low", 0.3)]
        [InlineData("minimum", 0.4)]
        public void RollShares(string priceLevel, double expected)
        {
            const int seeds = 500;
            double sent = 0;
            for (var seed = 1; seed <= seeds; seed++)
            {
                var state = TowerWithVacantUnit("office", priceLevel, seed: seed).State;
                sent += ProspectCount(Run(state, FirstLeaseRoll).State);
            }
            Assert.True(sent / seeds > expected - 0.06);
            Assert.True(sent / seeds < expected + 0.06);
        }

        [Fact(DisplayName = "do not happen before 07:00")]
        public void NotBeforeSeven()
        {
            var state = TowerWithVacantUnit("office", "minimum").State;
            Assert.Equal(0, ProspectCount(Run(state, FirstLeaseRoll - 1).State));
        }

        [Fact(DisplayName = "skip offices at the weekend but not shops or condos")]
        public void WeekendOffices()
        {
            double Outcome(string unit)
            {
                double sent = 0;
                for (var seed = 1; seed <= 100; seed++)
                {
                    var weekend = TowerWithVacantUnit(unit, "minimum", seed: seed).State;
                    weekend.Step = Saturday;
                    sent += ProspectCount(Run(weekend, FirstRoll).State);
                }
                return sent;
            }
            Assert.Equal(0, Outcome("office"));
            Assert.True(Outcome("retail-shop") > 0);
            Assert.True(Outcome("condo") > 0);
        }

        [Fact(DisplayName = "never fill a unit with no route from the street")]
        public void NoRoute()
        {
            var (state, id) = TowerWithVacantUnit("office", "minimum", reachable: false);
            var after = Run(state, 3 * Clock.StepsPerDay).State;
            Assert.Null(after.Units[id].Lease);
            Assert.Equal(0, ProspectCount(after));
        }

        [Fact(DisplayName = "signs the lease at the step the prospect arrives and sends the prospect away")]
        public void SignsOnArrival()
        {
            // The prospect walks in from the map edge first, so the lease is signed some time after the roll.
            var (state, id) = TowerWithVacantUnit("office", "minimum", seed: 2);
            var result = Run(state, Clock.StepsPerDay);
            var signed = result.Events.OfType<LeaseSignedEvent>().ToList();
            Assert.Single(signed);
            var lease = result.State.Units[id].Lease;
            // Rent counts from 07:00 whatever minute the prospect arrived in the lease window.
            Assert.Equal(7 * Calendar.StepsPerHour, lease?.AnchorStep);
            Assert.True(signed[0].Step >= 7 * Calendar.StepsPerHour);
            Assert.True(signed[0].Step < 9 * Calendar.StepsPerHour);
            Assert.Equal(0, ProspectCount(result.State));
        }

        [Fact(DisplayName = "creates the office workers when the tenant moves in")]
        public void CreatesWorkers()
        {
            var (state, id) = TowerWithVacantUnit("office", "minimum", seed: 2);
            Assert.Equal(0, CountOf(state, "officeWorker"));
            var after = Run(state, Clock.StepsPerDay).State;
            Assert.NotNull(after.Units[id].Lease);
            var workers = People.ListPeople(after.People).Where(person => person.Kind == "officeWorker").ToList();
            Assert.NotEmpty(workers);
            Assert.True(workers.All(person => person.HomeUnit == id));
        }

        [Fact(DisplayName = "sends a prospect still in the tower away at 03:00")]
        public void NightLeave()
        {
            var state = TowerWithVacantUnit("office", reachable: false).State;
            People.AddPerson(state, new NewPerson { Kind = "prospect", HomeUnit = 1, Level = 1, Column = 5 });
            // TS steps the same untouched state twice; the C# step changes its input in place.
            Assert.Equal(1, ProspectCount(Run(state.Clone(), 3 * Calendar.StepsPerHour - 1).State));
            Assert.Equal(0, ProspectCount(Run(state, 3 * Calendar.StepsPerHour).State));
        }

        [Fact(DisplayName = "sells a condo, keeps the prospect as a resident and moves the rest of the household in")]
        public void SellsCondo()
        {
            var (state, id) = TowerWithVacantUnit("condo", "minimum");
            var result = Run(state, Clock.StepsPerDay);
            var sold = result.Events.OfType<CondoSoldEvent>().ToList();
            Assert.Single(sold);
            Assert.Equal(sold[0].Step, result.State.Units[id].Sale?.AnchorStep);
            var people = People.ListPeople(result.State.People);
            var residents = people.Count(person => person.Kind == "resident");
            var children = people.Count(person => person.Kind == "child");
            Assert.True(residents >= 1);
            Assert.True(residents <= 2);
            Assert.True(residents + children <= 3);
            Assert.True(people.All(person => person.HomeUnit == "u1"));
            Assert.Equal(0, ProspectCount(result.State));
        }

        [Fact(DisplayName = "sends the whole condo household walking in together, with nobody appearing inside")]
        public void CondoHouseholdWalksIn()
        {
            TowerState? walking = null;
            for (var seed = 1; walking == null && seed < 50; seed++)
            {
                var state = TowerWithVacantUnit("condo", "minimum", seed: seed).State;
                var afterRoll = Run(state, FirstRoll).State;
                if (ProspectCount(afterRoll) > 0) walking = afterRoll;
            }
            if (walking == null) throw new InvalidOperationException("No seed sent a prospect");
            Assert.True(ProspectCount(walking) >= 1);
            Assert.True(ProspectCount(walking) + CountOf(walking, "child") <= 3);
            Assert.Equal(0, CountOf(walking, "resident"));
        }

        [Fact(DisplayName = "removes a prospect on the way when the unit is demolished")]
        public void DemolishedUnit()
        {
            TowerState? walking = null;
            var unitId = "";
            for (var seed = 1; walking == null && seed < 50; seed++)
            {
                var (state, id) = TowerWithVacantUnit("office", "minimum", seed: seed);
                var afterRoll = Run(state, FirstRoll).State;
                if (ProspectCount(afterRoll) == 1)
                {
                    walking = afterRoll;
                    unitId = id;
                }
            }
            if (walking == null) throw new InvalidOperationException("No seed sent a prospect");
            var command = new QueuedCommand { Id = "c1", Command = new DemolishCommand { Target = new DemolishUnit { Id = unitId } } };
            var result = Run(walking, 1, command);
            Assert.True(result.Results[0].Ok);
            Assert.Equal(0, ProspectCount(result.State));
        }
    }
}
