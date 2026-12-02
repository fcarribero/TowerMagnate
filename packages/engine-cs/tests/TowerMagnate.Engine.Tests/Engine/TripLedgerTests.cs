using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class TripLedgerTests
    {
        private const string NeedsTrek = "needs Task 9 and 10: TransportGraph, trek and elevators (the TS test rides a shaft built by buildTower, Task 15)";

        // The TS buildRideTower also places a standard shaft at column 60. The tests that run here never
        // touch it, so the tower has none: shafts come with the full testing helpers (Task 15).
        private const double ShaftColumn = 62;

        private static TowerState BuildRideTower() => TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(6, 0, 99)).State;

        [Fact(DisplayName = "records an elevator trip with its wait and ride when the person arrives", Skip = NeedsTrek)]
        public void RecordsElevatorTrip() { }

        [Fact(DisplayName = "keeps the trip stress in the person while the trip is under way", Skip = NeedsTrek)]
        public void KeepsStressWhileUnderWay() { }

        [Fact(DisplayName = "adds the walk after the ride for a resident, who minds walking", Skip = NeedsTrek)]
        public void AddsWalkForResident() { }

        [Fact(DisplayName = "keeps the stress of a waiting and riding person exact within one long step call", Skip = NeedsTrek)]
        public void ExactWithinOneStepCall() { }

        [Fact(DisplayName = "drops a trip that leaves the week window while the person waits", Skip = NeedsTrek)]
        public void DropsTripLeavingWindow() { }

        [Fact(DisplayName = "counts one full-queue event and the time beside the full queue as wait", Skip = NeedsTrek)]
        public void CountsFullQueueEvent() { }

        [Fact(DisplayName = "keeps the wait beside a full queue when the trip ends there", Skip = NeedsTrek)]
        public void KeepsWaitBesideFullQueue() { }

        [Fact(DisplayName = "starts the next trip from zero", Skip = NeedsTrek)]
        public void StartsNextTripFromZero() { }

        [Fact(DisplayName = "records nothing for maids and guards", Skip = NeedsTrek)]
        public void RecordsNothingForMaids() { }

        [Fact(DisplayName = "counts only trips of the last week", Skip = NeedsTrek)]
        public void CountsOnlyLastWeek() { }

        [Fact(DisplayName = "records a trip cut short with what it has, plus one failed attempt at the night reset", Skip = NeedsTrek)]
        public void RecordsTripCutShort() { }

        [Fact(DisplayName = "caps a trip at 540 steps", Skip = NeedsTrek)]
        public void CapsTrip() { }

        [Fact(DisplayName = "gives a pending trip a failed attempt at 03:00 and leaves idle people alone")]
        public void PendingTripAtNightReset()
        {
            var state = BuildRideTower();
            var stranded = People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 0, Level = 1, Column = 5 });
            var calm = People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 0, Level = 1, Column = 6 });
            TripLedger.AddFailedSearch(state.People, People.SlotOfPerson(state.People, stranded));
            // The TS test passes cancelTrek, which is never called because nobody is on a trek.
            var hook = TripLedger.CreateNightReset(
                (context, slot) => throw new InvalidOperationException("nobody is on a trek"),
                (pool, slot) => false);
            hook.Run(new StepContext(state), new HookOccurrence(state.Step, 0, 0));

            Assert.Equal(new double[] { 540 }, TripLedger.TripsOf(state, stranded).ConvertAll(trip => trip.Stress));
            Assert.Empty(TripLedger.TripsOf(state, calm));
            Assert.False(TripLedger.HasPendingTrip(state.People, People.SlotOfPerson(state.People, stranded)));
        }

        [Fact(DisplayName = "forgets the trips of a removed person", Skip = NeedsTrek)]
        public void ForgetsTripsOfRemovedPerson() { }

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
