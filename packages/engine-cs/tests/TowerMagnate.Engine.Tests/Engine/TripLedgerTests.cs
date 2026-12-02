using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;
using static TowerMagnate.Engine.Tests.TrekTestKit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of trip-ledger.test.ts.</summary>
    public class TripLedgerTests
    {
        private static readonly Engine RideEngine = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new SimulationSystem[] { Trek.CreateTrekSystem(), Elevators.CreateElevatorSystem() }));

        private static readonly Engine WalkingOnly = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new SimulationSystem[] { Trek.CreateTrekSystem() }));

        private static double StressOf(TowerState state, double id) => People.FindPerson(state.People, id)?.Stress ?? -1;

        /// <summary>The stress after each step of one engine call on a copy of `start`.</summary>
        private static List<double> StressTraceInOneCall(TowerState start, double id, int steps)
        {
            var trace = new List<double>();
            var tracing = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new SimulationSystem[]
                {
                    Trek.CreateTrekSystem(),
                    Elevators.CreateElevatorSystem(),
                    context => trace.Add(StressOf(context.State, id)),
                }));
            tracing.Step(start.Clone(), Array.Empty<QueuedCommand>(), steps);
            return trace;
        }

        private static List<double> StressTraceStepByStep(TowerState start, double id, int steps)
        {
            var trace = new List<double>();
            var state = start;
            for (var count = 0; count < steps; count++)
            {
                state = StepCopy(RideEngine, state, 1);
                trace.Add(StressOf(state, id));
            }
            return trace;
        }

        private const double ShaftColumn = 62;

        private static StopQueues UpQueueAtLobby(TowerState state)
        {
            var shaft = state.Shafts.Values.First();
            if (!shaft.Queues.TryGetValue("1", out var stop))
            {
                stop = new StopQueues();
                shaft.Queues.Set("1", stop);
            }
            return stop;
        }

        private static void FillUpQueueAtLobby(TowerState state)
        {
            UpQueueAtLobby(state).Up = Enumerable.Range(0, (int)Balance.ElevatorQueueCapacity)
                .Select(index => new QueueEntry { Person = "p" + (9000 + index), Destination = 4, JoinedStep = 0 })
                .ToList();
        }

        private static TowerState BuildRideTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(6, 0, 99);
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = 6 });
            return TowerBuilder.BuildTower(plan).State;
        }

        private static double SendRider(TowerState state, string kind, double toLevel)
        {
            var id = People.AddPerson(state, new NewPerson { Kind = kind, HomeUnit = 0, Level = 1, Column = ShaftColumn });
            Trek.StartTrek(ContextOf(state), People.SlotOfPerson(state.People, id), new TrekPlace(toLevel, 30));
            return id;
        }

        private sealed class Ride
        {
            public Ride(TowerState state, double waitSteps, double rideSteps)
            {
                State = state;
                WaitSteps = waitSteps;
                RideSteps = rideSteps;
            }

            public TowerState State { get; }
            public double WaitSteps { get; }
            public double RideSteps { get; }
        }

        private static Ride RideToArrival(TowerState start, double id)
        {
            var state = start;
            double waitSteps = 0;
            double rideSteps = 0;
            for (var count = 0; count < 900; count++)
            {
                var result = StepCopyResult(RideEngine, state, 1);
                state = result.State;
                foreach (var engineEvent in result.Events)
                {
                    if (engineEvent is RideFinishedEvent ride)
                    {
                        waitSteps += ride.WaitSteps;
                        rideSteps += ride.RideSteps;
                    }
                }
                if (Trek.TrekPhaseAt(state.People, People.SlotOfPerson(state.People, id)) == "idle") break;
            }
            return new Ride(state, waitSteps, rideSteps);
        }

        /// <summary>Office workers do not mind the 30 columns they walk after getting off; a minute of calm may give back a little.</summary>
        private const double WalkCells = 0;
        /// <summary>A resident minds them: 1 per 3 columns.</summary>
        private static readonly double ResidentWalkCells = 30 / Balance.AmbientWalkColumnsPerStress;
        private const double CalmSlack = 6;

        private static void ExpectNearWalk(double? actual, double baseStress)
        {
            Assert.NotNull(actual);
            Assert.True(actual >= baseStress + WalkCells - CalmSlack, "expected " + actual + " >= " + (baseStress + WalkCells - CalmSlack));
            Assert.True(actual <= baseStress + WalkCells + CalmSlack, "expected " + actual + " <= " + (baseStress + WalkCells + CalmSlack));
        }

        [Fact(DisplayName = "records an elevator trip with its wait and ride when the person arrives")]
        public void RecordsElevatorTrip()
        {
            var state = BuildRideTower();
            var id = SendRider(state, "officeWorker", 4);
            var ride = RideToArrival(state, id);

            var trips = TripLedger.TripsOf(ride.State, id);
            Assert.Single(trips);
            ExpectNearWalk(trips[0].Stress, ride.WaitSteps + ride.RideSteps);
            Assert.Equal(ride.State.Step, trips[0].EndStep);
            ExpectNearWalk(People.FindPerson(ride.State.People, id)?.Stress, ride.WaitSteps + ride.RideSteps);
        }

        [Fact(DisplayName = "keeps the trip stress in the person while the trip is under way")]
        public void KeepsStressWhileUnderWay()
        {
            var state = BuildRideTower();
            var id = SendRider(state, "officeWorker", 4);
            var waiting = StepCopy(RideEngine, state, 3);
            // 2 steps of wait, then a step in the car, which counts nothing until the ride ends.
            Assert.Equal(2, People.FindPerson(waiting.People, id)?.Stress);
        }

        [Fact(DisplayName = "adds the walk after the ride for a resident, who minds walking")]
        public void AddsWalkForResident()
        {
            var state = BuildRideTower();
            var id = SendRider(state, "resident", 4);
            var ride = RideToArrival(state, id);
            var trips = TripLedger.TripsOf(ride.State, id);
            var stress = trips.Count > 0 ? trips[0].Stress : 0;
            Assert.True(stress >= ride.WaitSteps + ride.RideSteps + ResidentWalkCells - CalmSlack);
            Assert.True(stress <= ride.WaitSteps + ride.RideSteps + ResidentWalkCells + CalmSlack);
        }

        [Fact(DisplayName = "keeps the stress of a waiting and riding person exact within one long step call")]
        public void ExactWithinOneStepCall()
        {
            var state = BuildRideTower();
            var id = SendRider(state, "resident", 4);
            state.TripLedger.Set(JsNumber.ToJsString(id), new List<double> { state.Step, 7 });
            var inOneCall = StressTraceInOneCall(state, id, 40);
            Assert.Equal(StressTraceStepByStep(state, id, 40), inOneCall);
            Assert.True(new HashSet<double>(inOneCall).Count > 3);
        }

        [Fact(DisplayName = "drops a trip that leaves the week window while the person waits")]
        public void DropsTripLeavingWindow()
        {
            var state = BuildRideTower();
            state.Step = Balance.StressWindowSteps + 100;
            var id = SendRider(state, "officeWorker", 4);
            state.TripLedger.Set(JsNumber.ToJsString(id), new List<double> { state.Step - Balance.StressWindowSteps + 2, 300 });
            var inOneCall = StressTraceInOneCall(state, id, 6);
            Assert.Equal(StressTraceStepByStep(state, id, 6), inOneCall);
            Assert.True(inOneCall[inOneCall.Count - 1] < 10);
        }

        [Fact(DisplayName = "counts one full-queue event and the time beside the full queue as wait")]
        public void CountsFullQueueEvent()
        {
            var state = BuildRideTower();
            FillUpQueueAtLobby(state);
            var id = SendRider(state, "officeWorker", 4);
            var arrivedAtShaft = state.Step;
            const int rechecks = 3;
            var beside = StepCopy(WalkingOnly, state, rechecks * (int)Balance.FullQueueRecheckSteps);
            var slot = People.SlotOfPerson(beside.People, id);
            Assert.Equal("waitingBesideQueue", Trek.TrekPhaseAt(beside.People, slot));
            var besideSteps = rechecks * Balance.FullQueueRecheckSteps;
            var besideStress = People.FindPerson(beside.People, id)?.Stress ?? 0;
            Assert.True(Math.Abs(besideStress - (Balance.StressQueueFull + besideSteps)) <= CalmSlack);

            UpQueueAtLobby(beside).Up = new List<QueueEntry>();
            var joined = beside;
            while (Trek.TrekPhaseAt(joined.People, slot) != "queued") joined = StepCopy(WalkingOnly, joined, 1);
            var waitBeforeQueue = joined.Step - arrivedAtShaft;
            Assert.Equal((rechecks + 1) * Balance.FullQueueRecheckSteps, waitBeforeQueue);

            var ride = RideToArrival(joined, id);
            var baseStress = Balance.StressQueueFull + waitBeforeQueue + ride.WaitSteps + ride.RideSteps;
            var stresses = TripLedger.TripsOf(ride.State, id).Select(trip => trip.Stress).ToList();
            Assert.Single(stresses);
            ExpectNearWalk(stresses[0], baseStress);
        }

        [Fact(DisplayName = "keeps the wait beside a full queue when the trip ends there")]
        public void KeepsWaitBesideFullQueue()
        {
            var state = BuildRideTower();
            FillUpQueueAtLobby(state);
            var id = SendRider(state, "officeWorker", 4);
            var beside = StepCopy(WalkingOnly, state, 4);
            Trek.CancelTrek(new StepContext(beside), People.SlotOfPerson(beside.People, id));
            Assert.Equal(new[] { Balance.StressQueueFull + 4 }, TripLedger.TripsOf(beside, id).Select(trip => trip.Stress));
        }

        [Fact(DisplayName = "starts the next trip from zero")]
        public void StartsNextTripFromZero()
        {
            var state = BuildRideTower();
            var id = SendRider(state, "officeWorker", 4);
            var arrived = RideToArrival(state, id).State;
            var slot = People.SlotOfPerson(arrived.People, id);
            Assert.Equal(0, arrived.People.TripSum[slot]);
            Assert.Equal(0, arrived.People.TripSlowFloors[slot]);
        }

        [Fact(DisplayName = "records nothing for maids and guards")]
        public void RecordsNothingForMaids()
        {
            var state = BuildRideTower();
            var id = SendRider(state, "maid", 4);
            var arrived = RideToArrival(state, id).State;
            Assert.Empty(TripLedger.TripsOf(arrived, id));
            Assert.Equal(0, People.FindPerson(arrived.People, id)?.Stress);
        }

        [Fact(DisplayName = "counts only trips of the last week")]
        public void CountsOnlyLastWeek()
        {
            var state = BuildRideTower();
            var id = SendRider(state, "officeWorker", 4);
            var arrived = RideToArrival(state, id).State;
            arrived.Step += Balance.StressWindowSteps + 1;
            var slot = People.SlotOfPerson(arrived.People, id);
            TripLedger.AddFailedSearch(arrived.People, slot);
            TripLedger.RecordTrip(arrived, slot);
            Assert.Equal(new[] { Balance.StressNoRoute }, TripLedger.TripsOf(arrived, id).Select(trip => trip.Stress));
        }

        [Fact(DisplayName = "records a trip cut short with what it has, plus one failed attempt at the night reset")]
        public void RecordsTripCutShort()
        {
            var state = BuildRideTower();
            var id = SendRider(state, "officeWorker", 4);
            var waiting = StepCopy(RideEngine, state, 3);
            var slot = People.SlotOfPerson(waiting.People, id);
            Trek.CancelTrek(new StepContext(waiting), slot, nightReset: true);
            // The 2 steps of wait count; the step already in the car counts nothing.
            var trip = Assert.Single(TripLedger.TripsOf(waiting, id));
            Assert.Equal(waiting.Step, trip.EndStep);
            Assert.Equal(2 + Balance.StressNoRoute, trip.Stress);
            Assert.Equal("idle", Trek.TrekPhaseAt(waiting.People, slot));
        }

        [Fact(DisplayName = "caps a trip at 540 steps")]
        public void CapsTrip()
        {
            var state = BuildRideTower();
            var id = SendRider(state, "officeWorker", 4);
            var slot = People.SlotOfPerson(state.People, id);
            Trek.CancelTrek(new StepContext(state), slot);
            TripLedger.AddFailedSearch(state.People, slot);
            TripLedger.AddFailedSearch(state.People, slot);
            TripLedger.RecordTrip(state, slot);
            var trips = TripLedger.TripsOf(state, id);
            Assert.Equal(540, trips[trips.Count - 1].Stress);
        }

        [Fact(DisplayName = "gives a pending trip a failed attempt at 03:00 and leaves idle people alone")]
        public void PendingTripAtNightReset()
        {
            var state = BuildRideTower();
            var stranded = People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 0, Level = 1, Column = 5 });
            var calm = People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 0, Level = 1, Column = 6 });
            TripLedger.AddFailedSearch(state.People, People.SlotOfPerson(state.People, stranded));
            var hook = TripLedger.CreateNightReset((context, slot) => Trek.CancelTrek(context, slot), (pool, slot) => false);
            hook.Run(new StepContext(state), new HookOccurrence(state.Step, 0, 0));

            Assert.Equal(new double[] { 540 }, TripLedger.TripsOf(state, stranded).ConvertAll(trip => trip.Stress));
            Assert.Empty(TripLedger.TripsOf(state, calm));
            Assert.False(TripLedger.HasPendingTrip(state.People, People.SlotOfPerson(state.People, stranded)));
        }

        [Fact(DisplayName = "forgets the trips of a removed person")]
        public void ForgetsTripsOfRemovedPerson()
        {
            var state = BuildRideTower();
            var id = SendRider(state, "officeWorker", 4);
            var arrived = RideToArrival(state, id).State;
            People.RemovePerson(arrived, id);
            Assert.Empty(arrived.TripLedger.Keys);
        }

        [Fact(DisplayName = "is null outside a lobby and the lobby height on its cells")]
        public void LobbyHeightAtCell()
        {
            var state = BuildRideTower();
            Assert.Equal(state.Grid.MainLobbyHeight, TripLedger.LobbyHeightAt(state.Grid, 1, ShaftColumn));
            Assert.Null(TripLedger.LobbyHeightAt(state.Grid, 3, ShaftColumn));
        }

        private static (TowerState State, int Slot, Shaft Shaft) Rider(double[] stops, string type = "standard")
        {
            var state = TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(40, 0, 60)).State;
            var id = People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 0, Level = 1, Column = 5 });
            var slot = People.SlotOfPerson(state.People, id);
            state.Step = 1_000;
            state.People.TripPartStep[slot] = 800;
            var shaft = new Shaft { Type = type, Stops = new List<double>(stops) };
            return (state, slot, shaft);
        }

        [Fact(DisplayName = "is nothing on a car that goes straight to the floor, however long the ride takes")]
        public void NothingOnDirectCar()
        {
            var (state, slot, shaft) = Rider(new double[] { 1, 30 });
            TripLedger.FinishRide(state, slot, shaft, 30);
            Assert.Equal(0, state.People.TripSum[slot]);
            Assert.Equal(0, state.People.TripSlowFloors[slot]);
            Assert.Equal(0, TripLedger.StressCausesOf(state.People, slot)["ride"]);
        }

        [Fact(DisplayName = "is 5 for each enabled stop the car passes, which also count toward the long-trip extra")]
        public void FiveForEachStopPassed()
        {
            var (state, slot, shaft) = Rider(new double[] { 1, 3, 5, 9, 12, 30, 35 });
            TripLedger.FinishRide(state, slot, shaft, 30);
            Assert.Equal(4 * 5, state.People.TripSum[slot]);
            Assert.Equal(4, state.People.TripSlowFloors[slot]);
            Assert.Equal(20, TripLedger.StressCausesOf(state.People, slot)["ride"]);
        }

        [Fact(DisplayName = "counts the stops passed going down too, and none toward the extra on an express")]
        public void CountsStopsGoingDown()
        {
            var (state, slot, shaft) = Rider(new double[] { 1, 15, 30 }, "express");
            state.People.Level[slot] = 30;
            TripLedger.FinishRide(state, slot, shaft, 1);
            Assert.Equal(5, state.People.TripSum[slot]);
            Assert.Equal(0, state.People.TripSlowFloors[slot]);
        }
    }
}
