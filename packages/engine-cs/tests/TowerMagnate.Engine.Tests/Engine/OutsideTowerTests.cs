using System;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of outside-tower.test.ts.</summary>
    public class OutsideTowerTests
    {
        private static TowerState TowerWith(string kind, double trip)
        {
            var state = State.CreateTower(1);
            People.AddPerson(state, new NewPerson { Kind = kind, HomeUnit = 1, Level = 1, Column = 0 });
            state.People.Trip[0] = trip;
            return state;
        }

        private static double OfficeTrip(string phase) => OfficeRoutine.EncodeRoutine(new OfficeRoutineData
        {
            Phase = phase,
            LunchHandled = false,
            EntranceOnRight = false,
            Venue = 0,
            Medical = false,
            LunchMinute = 720,
            LeaveMinute = 1020,
        });

        [Fact(DisplayName = "is true for an office worker waiting to come in or who gave up coming in")]
        public void OfficeWorkerOutside()
        {
            Assert.True(OutsideTower.IsOutsideTower(TowerWith("officeWorker", OfficeTrip("waitingToArrive")).People, 0));
            Assert.True(OutsideTower.IsOutsideTower(TowerWith("officeWorker", OfficeTrip("givingUpArrival")).People, 0));
            Assert.False(OutsideTower.IsOutsideTower(TowerWith("officeWorker", OfficeTrip("atOffice")).People, 0));
        }

        [Fact(DisplayName = "is true for an office worker with no plan: weekend, gone home or just moved in")]
        public void OfficeWorkerWithNoPlan()
        {
            Assert.True(OutsideTower.IsOutsideTower(TowerWith("officeWorker", 0).People, 0));
        }

        [Fact(DisplayName = "is false for anyone on a trek, whatever the routine says")]
        public void FalseOnTrek()
        {
            var state = TowerWith("officeWorker", OfficeTrip("waitingToArrive"));
            state.People.Trek[0] = Array.IndexOf(Trek.TrekPhases, "walkingToDestination");

            Assert.False(OutsideTower.IsOutsideTower(state.People, 0));
        }

        [Fact(DisplayName = "is true for a resident or hotel guest who has gone out")]
        public void ResidentOrGuestOut()
        {
            TowerState Resident(string phase) => TowerWith(
                "resident",
                ResidentRoutine.EncodeResidentRoutine(new ResidentRoutineData { Plan = "works", Phase = phase, Venue = 0, Slots = new double[] { 0, 0, 0 } }));
            TowerState Guest(string phase) => TowerWith(
                "hotelGuest",
                HotelGuestTrip.EncodeGuestRoutine(new GuestRoutine { Phase = phase, Venue = 0, Slots = new double[] { 0, 0, 0 } }));

            Assert.True(OutsideTower.IsOutsideTower(Resident("outside").People, 0));
            Assert.False(OutsideTower.IsOutsideTower(Resident("home").People, 0));
            Assert.True(OutsideTower.IsOutsideTower(Guest("outside").People, 0));
            Assert.False(OutsideTower.IsOutsideTower(Guest("room").People, 0));
        }

        [Fact(DisplayName = "is false for someone with no plan today")]
        public void FalseWithNoPlan()
        {
            Assert.False(OutsideTower.IsOutsideTower(TowerWith("resident", 0).People, 0));
        }
    }
}
