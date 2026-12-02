using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;
using static TowerMagnate.Engine.Tests.TrekTestKit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of trek-ride.test.ts.</summary>
    public class TrekRideTests
    {
        private static readonly Engine RideEngine = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new SimulationSystem[] { Trek.CreateTrekSystem(), Elevators.CreateElevatorSystem() }));

        private const double ShaftColumn = 62;

        internal static TowerState BuildRideTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(6, 0, 99);
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = 6 });
            return TowerBuilder.BuildTower(plan).State;
        }

        internal static double SendRider(TowerState state, double level, double toLevel, double toColumn, string kind = "officeWorker")
        {
            var id = People.AddPerson(state, new NewPerson { Kind = kind, HomeUnit = 0, Level = level, Column = ShaftColumn });
            Trek.StartTrek(ContextOf(state), People.SlotOfPerson(state.People, id), new TrekPlace(toLevel, toColumn));
            return id;
        }

        private sealed class View
        {
            public double Level;
            public double Column;
            public string Phase = "";
            public double DueStep;
        }

        private static View PersonView(TowerState state, double id)
        {
            var slot = People.SlotOfPerson(state.People, id);
            return new View
            {
                Level = state.People.Level[slot],
                Column = state.People.Column[slot],
                Phase = Trek.TrekPhaseAt(state.People, slot),
                DueStep = state.People.DueStep[slot],
            };
        }

        private static TowerState RunUntilArrived(TowerState state, double id, int limit)
        {
            var current = state;
            for (var count = 0; count < limit; count++)
            {
                if (PersonView(current, id).Phase == "idle") return current;
                current = StepCopy(RideEngine, current, 1);
            }
            return current;
        }

        private static Shaft FirstShaft(TowerState state) => state.Shafts.Values.First();

        // elevator rides

        [Fact(DisplayName = "boards the car, rides up and gets off at the destination level")]
        public void RidesUp()
        {
            var state = BuildRideTower();
            var id = SendRider(state, 1, 4, 30);
            Assert.Equal("queued", PersonView(state, id).Phase);

            var riding = StepCopy(RideEngine, state, 6);
            Assert.Equal("riding", PersonView(riding, id).Phase);
            Assert.Single(FirstShaft(riding).Cars[0].Riders);

            var arrived = RunUntilArrived(state, id, 600);
            var view = PersonView(arrived, id);
            Assert.Equal(4, view.Level);
            Assert.Equal(30, view.Column);
            Assert.Equal("idle", view.Phase);
            Assert.NotEqual(People.NothingDue, view.DueStep);
            Assert.Empty(FirstShaft(arrived).Cars[0].Riders);
        }

        [Fact(DisplayName = "rides down as well as up")]
        public void RidesDown()
        {
            var state = BuildRideTower();
            var id = SendRider(state, 5, 2, 70);
            var view = PersonView(RunUntilArrived(state, id, 600), id);
            Assert.Equal(2, view.Level);
            Assert.Equal(70, view.Column);
            Assert.Equal("idle", view.Phase);
        }

        [Trait("Category", "Slow")]
        [Fact(DisplayName = "delivers several riders to different floors")]
        public void DeliversSeveralRiders()
        {
            var state = BuildRideTower();
            var ids = new[] { 3, 4, 5, 6 }.Select(level => SendRider(state, 1, level, 20)).ToList();
            var current = state;
            for (var count = 0; count < 900; count++) current = StepCopy(RideEngine, current, 1);
            for (var index = 0; index < ids.Count; index++)
            {
                var view = PersonView(current, ids[index]);
                Assert.Equal(index + 3, view.Level);
                Assert.Equal(20, view.Column);
                Assert.Equal("idle", view.Phase);
            }
        }

        [Fact(DisplayName = "takes a cancelled rider out of the car")]
        public void CancelledRiderLeavesCar()
        {
            var state = BuildRideTower();
            var id = SendRider(state, 1, 6, 30);
            var riding = StepCopy(RideEngine, state, 6);
            var slot = People.SlotOfPerson(riding.People, id);
            Trek.CancelTrek(new StepContext(riding), slot);
            Assert.Empty(FirstShaft(riding).Cars[0].Riders);
            Assert.Equal("idle", Trek.TrekPhaseAt(riding.People, slot));
        }

        [Fact(DisplayName = "gives the same state for the same tower")]
        public void Deterministic()
        {
            string Run()
            {
                var state = BuildRideTower();
                foreach (var level in new[] { 2, 3, 4, 5, 6 }) SendRider(state, 1, level, 10);
                return Hash.HashState(StepCopy(RideEngine, state, 400));
            }
            Assert.Equal(Run(), Run());
        }

        // morning rush

        private const int Workers = 100;
        private static readonly int StepsPerHour = (int)(3600 / Clock.SecondsPerStep);

        internal static (TowerState State, List<double> Ids) RushTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(10, 0, 99);
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = 10 });
            var state = TowerBuilder.BuildTower(plan).State;
            var built = FirstShaft(state);
            built.Cars.Add(CopyCar(built.Cars[0]));
            var ids = Enumerable.Range(0, Workers)
                .Select(index => SendRider(state, 1, 2 + (index % 9), 10 + (index % 40)))
                .ToList();
            return (state, ids);
        }

        [Fact(DisplayName = "gets 100 workers to their floors within an hour on 1 shaft and 2 cars")]
        public void MorningRush()
        {
            var (state, ids) = RushTower();
            var end = StepCopy(RideEngine, state, StepsPerHour);
            for (var index = 0; index < ids.Count; index++)
            {
                var view = PersonView(end, ids[index]);
                Assert.Equal(2 + (index % 9), view.Level);
                Assert.Equal("idle", view.Phase);
            }
        }

        // a person with no route left

        [Fact(DisplayName = "plans again when the only shaft was left and the trip budget is spent")]
        public void PlansAgainWhenStuck()
        {
            var state = BuildRideTower();
            var id = SendRider(state, 1, 5, 30);
            var slot = People.SlotOfPerson(state.People, id);
            var pool = state.People;
            Trek.CancelTrek(ContextOf(state), slot);
            // The stuck state of a saved game: no route is possible without the one shaft they left,
            // and the stair and escalator budget (4 and 7 floors) is used up.
            Trek.StartTrek(ContextOf(state), slot, new TrekPlace(5, 30));
            pool.Trek[slot] = Array.IndexOf(Trek.TrekPhases, "noRoute");
            pool.LeftShafts[slot] = Units.UnitNumber(state.Shafts.Keys.First());
            pool.TrekBudget[slot] = 39;
            pool.LegStep[slot] = state.Step + 1;
            var later = StepCopy(RideEngine, state, 20);
            Assert.NotEqual("noRoute", PersonView(later, id).Phase);
            var done = PersonView(RunUntilArrived(later, id, 400), id);
            Assert.Equal(5, done.Level);
            Assert.Equal("idle", done.Phase);
        }
    }

    /// <summary>Runs alone, after the parallel tests, so other tests do not slow the timing down.</summary>
    [Collection(TimingCollection.Name)]
    public class TrekRideTimingTests
    {
        [Trait("Category", "Timing")]
        [Trait("Category", "Slow")]
        [Fact(DisplayName = "steps 100 boarding workers within 1 ms on average and 5 ms at p99")]
        public void BoardingTiming()
        {
            (double Average, double P99) TimeRun()
            {
                var (state, _) = TrekRideTests.RushTower();
                var context = new StepContext(state) { Graph = new TransportGraph(state) };
                var systems = new[] { Trek.CreateTrekSystem(), Elevators.CreateElevatorSystem() };
                var durations = new List<double>();
                for (var count = 0; count < 300; count++)
                {
                    context.State.Step += 1;
                    var started = System.Diagnostics.Stopwatch.GetTimestamp();
                    foreach (var system in systems) system(context);
                    durations.Add(FastestRun.MillisSince(started));
                }
                durations.Sort();
                return (durations.Average(), durations[(int)Math.Floor(durations.Count * 0.99)]);
            }
            var runs = new[] { TimeRun(), TimeRun(), TimeRun() };
            Assert.True(FastestRun.MedianOf(runs.Select(run => run.Average).ToList()) < 1);
            Assert.True(FastestRun.MedianOf(runs.Select(run => run.P99).ToList()) < 5);
        }
    }
}
