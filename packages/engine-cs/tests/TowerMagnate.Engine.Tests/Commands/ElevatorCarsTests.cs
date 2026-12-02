using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of commands/elevator-cars.test.ts.</summary>
    public class ElevatorCarsTests
    {
        private static Command AddCar(string shaftId, double homeLevel) =>
            new AddCarCommand { ShaftId = shaftId, HomeLevel = homeLevel };

        private static Command RemoveCar(string shaftId, double carIndex) =>
            new RemoveCarCommand { ShaftId = shaftId, CarIndex = carIndex };

        private static TowerState TowerWithShafts() => ConfigureTestKit.TowerWithShafts();

        [Fact(DisplayName = "adds idle cars at their home level up to 8, charging the car price")]
        public void AddsCarsUpToEight()
        {
            var tower = TowerWithShafts();
            for (double count = 2; count <= 8; count++)
            {
                var accepted = CommandTestKit.Accept(tower, AddCar("s1", count));
                Assert.Equal(80_000, accepted.Spent);
                tower = accepted.State;
            }
            Assert.Equal(8, tower.Shafts["s1"].Cars.Count);
            TestJson.AssertEqual(
                new ElevatorCar
                {
                    HomeLevel = 8,
                    Level = 8,
                    Riders = new List<string>(),
                    Phase = "idle",
                    Direction = "idle",
                    PhaseStepsLeft = 0,
                    Assigned = new List<HallCall>(),
                    Trips = new List<RiderTrip>(),
                    Paid = 80_000,
                    PlacedAtStep = 0,
                },
                tower.Shafts["s1"].Cars[7]);
            Assert.Equal("CAR_LIMIT", CommandTestKit.Rejection(tower, AddCar("s1", 5)));
        }

        [Fact(DisplayName = "needs a home level inside the shaft")]
        public void NeedsHomeInsideShaft()
        {
            var tower = TowerWithShafts();
            Assert.Equal("OUT_OF_BOUNDS", CommandTestKit.Rejection(tower, AddCar("s1", 11)));
            Assert.Equal("OUT_OF_BOUNDS", CommandTestKit.Rejection(tower, AddCar("s1", -1)));
            Assert.Equal("OUT_OF_BOUNDS", CommandTestKit.Rejection(tower, AddCar("s1", 0)));
        }

        [Fact(DisplayName = "parks express cars only at express stops")]
        public void ParksExpressCarsAtExpressStops()
        {
            var tower = TowerWithShafts();
            Assert.Equal("EXPRESS_STOP_NOT_ALLOWED", CommandTestKit.Rejection(tower, AddCar("s2", 16)));
            Assert.Equal(250_000, CommandTestKit.Accept(tower, AddCar("s2", 15)).Spent);
        }

        [Fact(DisplayName = "rejects unknown shafts, short funds and debt")]
        public void RejectsUnknownShortAndDebt()
        {
            var tower = TowerWithShafts();
            Assert.Equal("UNKNOWN_ENTITY", CommandTestKit.Rejection(tower, AddCar("s9", 1)));
            tower.Money = 79_999;
            Assert.Equal("INSUFFICIENT_FUNDS", CommandTestKit.Rejection(tower, AddCar("s1", 1)));
            tower.Money = -1;
            Assert.Equal("NEGATIVE_BALANCE", CommandTestKit.Rejection(tower, AddCar("s1", 1)));
        }

        [Fact(DisplayName = "removes a car by index")]
        public void RemovesCarByIndex()
        {
            var withTwo = CommandTestKit.Accept(TowerWithShafts(), AddCar("s1", 6)).State;
            var accepted = CommandTestKit.Accept(withTwo, RemoveCar("s1", 0));
            Assert.Equal(0, accepted.Spent);
            Assert.Equal(new List<double> { 6 }, accepted.State.Shafts["s1"].Cars.Select(car => car.HomeLevel).ToList());
        }

        [Fact(DisplayName = "keeps the last car")]
        public void KeepsLastCar()
        {
            Assert.Equal("LAST_CAR", CommandTestKit.Rejection(TowerWithShafts(), RemoveCar("s1", 0)));
        }

        [Fact(DisplayName = "refuses to remove a car with riders, before the last-car check")]
        public void RefusesCarWithRiders()
        {
            var tower = TowerWithShafts();
            tower.Shafts["s1"].Cars[0].Riders = new List<string> { "p50" };
            Assert.Equal("SHAFT_IN_USE", CommandTestKit.Rejection(tower, RemoveCar("s1", 0)));
        }

        [Fact(DisplayName = "finds nothing to remove for a missing shaft or car")]
        public void NothingToRemove()
        {
            var tower = TowerWithShafts();
            Assert.Equal("NOTHING_TO_DEMOLISH", CommandTestKit.Rejection(tower, RemoveCar("s9", 0)));
            Assert.Equal("NOTHING_TO_DEMOLISH", CommandTestKit.Rejection(tower, RemoveCar("s1", 3)));
        }

        [Fact(DisplayName = "works while in debt, like any demolition")]
        public void WorksInDebt()
        {
            var state = CommandTestKit.Accept(TowerWithShafts(), AddCar("s1", 6)).State;
            state.Money = -100;
            state.Step += 360;
            Assert.Equal(0, CommandTestKit.Accept(state, RemoveCar("s1", 1)).Spent);
        }

        [Fact(DisplayName = "pays nothing back for a car, even right after placing it")]
        public void PaysNothingBack()
        {
            var state = CommandTestKit.Accept(TowerWithShafts(), AddCar("s1", 6)).State;
            Assert.Equal(0, CommandTestKit.Accept(state, RemoveCar("s1", 1)).Spent);
        }
    }
}
