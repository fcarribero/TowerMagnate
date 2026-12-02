using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class ElevatorQueuesTests
    {
        // The TS tests build a tower with buildTower (Task 15); one shaft with idle cars is all they use.
        private static (Shaft Shaft, TowerState State) ShaftTower(string type, int carCount = 1)
        {
            var shaft = new Shaft { Id = "s1", Type = type, X = 30, Bottom = 1, Top = 20 };
            for (var index = 0; index < carCount; index++)
            {
                shaft.Cars.Add(new ElevatorCar { HomeLevel = 1, Level = 1, Phase = "idle", Direction = "idle" });
            }
            var state = new TowerState();
            state.Shafts.Set("s1", shaft);
            return (shaft, state);
        }

        private static string Person(double number) => "p" + JsNumber.ToJsString(number);

        private static List<string> Waiting(Shaft shaft, int count, double step = 0)
        {
            var people = Enumerable.Range(0, count).Select(index => Person(index + 1)).ToList();
            foreach (var id in people) ElevatorQueues.JoinQueue(shaft, 1, "up", id, 20, step);
            return people;
        }

        [Fact(DisplayName = "does not queue the 41st person and charges the full-queue surcharge")]
        public void DoesNotQueue41st()
        {
            var (shaft, _) = ShaftTower("standard");
            Waiting(shaft, 40);

            Assert.False(ElevatorQueues.JoinQueue(shaft, 1, "up", Person(41), 20, 0));
            Assert.Equal(40, ElevatorQueues.QueueLength(shaft, 1, "up"));
            Assert.True(ElevatorQueues.IsQueueFull(shaft, 1, "up"));
            Assert.Equal(1_000, ElevatorQueues.FullQueueSurcharge(shaft, 1, "up"));
            Assert.Equal(0, ElevatorQueues.FullQueueSurcharge(shaft, 1, "down"));
        }

        [Fact(DisplayName = "keeps up and down queues apart at each stop")]
        public void KeepsDirectionsApart()
        {
            var (shaft, _) = ShaftTower("standard");
            ElevatorQueues.JoinQueue(shaft, 1, "up", Person(1), 20, 0);
            ElevatorQueues.JoinQueue(shaft, 1, "down", Person(2), 20, 0);
            ElevatorQueues.JoinQueue(shaft, 3, "up", Person(3), 20, 0);

            Assert.Equal(1, ElevatorQueues.QueueLength(shaft, 1, "up"));
            Assert.Equal(1, ElevatorQueues.QueueLength(shaft, 1, "down"));
            Assert.Equal(1, ElevatorQueues.QueueLength(shaft, 3, "up"));
            Assert.Equal(0, ElevatorQueues.QueueLength(shaft, 2, "up"));
        }

        [Fact(DisplayName = "rechecks a full queue every 6 steps")]
        public void RechecksEvery6()
        {
            Assert.Equal(106, ElevatorQueues.NextQueueCheckStep(100));
        }

        [Fact(DisplayName = "ages a hall call from the step the front person joined")]
        public void AgesHallCall()
        {
            var (shaft, _) = ShaftTower("standard");
            Assert.Null(ElevatorQueues.HallCallAge(shaft, 1, "up", 50));
            ElevatorQueues.JoinQueue(shaft, 1, "up", Person(1), 20, 10);
            ElevatorQueues.JoinQueue(shaft, 1, "up", Person(2), 20, 30);
            Assert.Equal(40, ElevatorQueues.HallCallAge(shaft, 1, "up", 50));
        }

        [Fact(DisplayName = "queues 40 of 45 arrivals and boards the first 21 in id order")]
        public void Queues40Of45()
        {
            var (shaft, _) = ShaftTower("standard");
            var arrivals = Enumerable.Range(0, 45).Select(index => Person(index + 1)).ToList();
            var joined = arrivals.Where(id => ElevatorQueues.JoinQueue(shaft, 1, "up", id, 20, 0)).ToList();

            Assert.Equal(arrivals.Take(40), joined);
            Assert.Equal(arrivals.Take(21), ElevatorQueues.BoardFromQueue(shaft, 0, 1, "up", 0));
        }

        [Fact(DisplayName = "never boards more than 21 into a standard car")]
        public void Never21Plus()
        {
            var (shaft, _) = ShaftTower("standard");
            var people = Waiting(shaft, 40);

            var boarded = ElevatorQueues.BoardFromQueue(shaft, 0, 1, "up", 0);

            Assert.Equal(people.Take(21), boarded);
            Assert.Equal(people.Take(21), shaft.Cars[0].Riders);
            Assert.Equal(19, ElevatorQueues.QueueLength(shaft, 1, "up"));
            Assert.Empty(ElevatorQueues.BoardFromQueue(shaft, 0, 1, "up", 0));
        }

        [Fact(DisplayName = "lets an express car take 42")]
        public void ExpressTakes42()
        {
            var (shaft, _) = ShaftTower("express");
            var car = shaft.Cars[0];
            car.Riders = Enumerable.Range(0, 5).Select(index => Person(100 + index)).ToList();
            Waiting(shaft, 40);

            Assert.Equal(37, ElevatorQueues.BoardFromQueue(shaft, 0, 1, "up", 0).Count);
            Assert.Equal(42, car.Riders.Count);
            Assert.Equal(3, ElevatorQueues.QueueLength(shaft, 1, "up"));
        }

        [Fact(DisplayName = "counts riders already in the car")]
        public void CountsRiders()
        {
            var (shaft, _) = ShaftTower("standard");
            var car = shaft.Cars[0];
            car.Riders = Enumerable.Range(0, 18).Select(index => Person(100 + index)).ToList();
            Waiting(shaft, 10);

            Assert.Equal(3, ElevatorQueues.BoardFromQueue(shaft, 0, 1, "up", 0).Count);
            Assert.Equal(21, car.Riders.Count);
        }

        [Fact(DisplayName = "serves the next car from where the first stopped and drops the emptied stop")]
        public void ServesNextCar()
        {
            var (shaft, _) = ShaftTower("standard", 2);
            var people = Waiting(shaft, 25);

            ElevatorQueues.BoardFromQueue(shaft, 0, 1, "up", 0);
            Assert.Equal(people.Skip(21), ElevatorQueues.BoardFromQueue(shaft, 1, 1, "up", 0));
            Assert.Equal(0, shaft.Queues.Count);
        }

        [Fact(DisplayName = "moves everyone behind up one place when someone leaves")]
        public void MovesUpWhenSomeoneLeaves()
        {
            var (shaft, state) = ShaftTower("standard");
            var people = Waiting(shaft, 5);

            ElevatorQueues.LeaveQueues(state, new[] { people[1] });

            Assert.Equal(new[] { people[0] }.Concat(people.Skip(2)), ElevatorQueues.BoardFromQueue(shaft, 0, 1, "up", 0));
        }

        [Fact(DisplayName = "frees a place in a full queue")]
        public void FreesPlace()
        {
            var (shaft, state) = ShaftTower("standard");
            var people = Waiting(shaft, 40);

            ElevatorQueues.LeaveQueues(state, new[] { people[10] });

            Assert.True(ElevatorQueues.JoinQueue(shaft, 1, "up", Person(41), 20, 0));
        }

        private static List<string> PlacePeople(TowerState state, params double[] homeUnits) =>
            homeUnits
                .Select(homeUnit => People.PersonEntityId(People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = homeUnit, Level = 1, Column = 10 })))
                .ToList();

        [Fact(DisplayName = "keeps queue order when the people of a demolished home are removed")]
        public void KeepsOrderOnDemolish()
        {
            var (shaft, state) = ShaftTower("standard");
            var ids = PlacePeople(state, 1, 1, 2, 2);
            foreach (var id in ids) ElevatorQueues.JoinQueue(shaft, 1, "up", id, 20, 0);

            People.RemovePeopleOfUnit(state, "u1");

            Assert.Equal(new[] { ids[2], ids[3] }, ElevatorQueues.BoardFromQueue(shaft, 0, 1, "up", 0));
        }

        [Fact(DisplayName = "removes a single person from the queue")]
        public void RemovesSinglePerson()
        {
            var (shaft, state) = ShaftTower("standard");
            var ids = PlacePeople(state, 0, 0, 0);
            foreach (var id in ids) ElevatorQueues.JoinQueue(shaft, 1, "down", id, 20, 0);

            People.RemovePerson(state, 2);

            Assert.Equal(2, ElevatorQueues.QueueLength(shaft, 1, "down"));
        }

        // Supplementary: the riders and trips of a car follow the people who leave (leaveQueues).
        [Fact(DisplayName = "takes leaving people out of the cars as well, riders and trips together")]
        public void LeavingPeopleLeaveCars()
        {
            var (shaft, state) = ShaftTower("standard");
            var car = shaft.Cars[0];
            car.Riders = new List<string> { "p1", "p2", "p3" };
            car.Trips = new List<RiderTrip>
            {
                new RiderTrip { Destination = 5 },
                new RiderTrip { Destination = 6 },
                new RiderTrip { Destination = 7 },
            };

            ElevatorQueues.LeaveQueues(state, new[] { "p2" });

            Assert.Equal(new[] { "p1", "p3" }, car.Riders);
            Assert.Equal(new double[] { 5, 7 }, car.Trips.Select(trip => trip.Destination));
        }
    }
}
