using System.Collections.Generic;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class TripStressTests
    {
        private static RideStress Ride(string shaftKind = "standard", double waitSteps = 0, double rideSteps = 0,
            double rideFloors = 0, string direction = "up", double? boardingLobbyHeight = 1) =>
            new RideStress
            {
                ShaftKind = shaftKind,
                WaitSteps = waitSteps,
                RideSteps = rideSteps,
                RideFloors = rideFloors,
                Direction = direction,
                BoardingLobbyHeight = boardingLobbyHeight,
            };

        private static TripStressParts Trip(IEnumerable<RideStress>? rides = null, double stairFloors = 0,
            double escalatorFloors = 0, double fullQueueEvents = 0, double failedSearches = 0, bool nightReset = false)
        {
            var parts = TripStress.EmptyTripParts();
            if (rides != null) parts.Rides = new List<RideStress>(rides);
            parts.StairFloors = stairFloors;
            parts.EscalatorFloors = escalatorFloors;
            parts.FullQueueEvents = fullQueueEvents;
            parts.FailedSearches = failedSearches;
            parts.NightReset = nightReset;
            return parts;
        }

        private static readonly RideStress Morning = Ride(waitSteps: 14, rideSteps: 23, rideFloors: 8);

        [Fact(DisplayName = "T1: wait 14 and ride 23 is 37")]
        public void T1()
        {
            Assert.Equal(37, TripStress.Of(Trip(new[] { Morning })));
        }

        [Fact(DisplayName = "T2: a lobby of height 3 cuts the wait to 0, so 23")]
        public void T2()
        {
            var tall = Ride(waitSteps: 14, rideSteps: 23, rideFloors: 8, boardingLobbyHeight: 3);
            Assert.Equal(23, TripStress.Of(Trip(new[] { tall })));
        }

        [Fact(DisplayName = "T3: 21 slow floors add 30, so 111")]
        public void T3()
        {
            var longRide = Ride(waitSteps: 40, rideSteps: 41, rideFloors: 21);
            Assert.Equal(111, TripStress.Of(Trip(new[] { longRide })));
        }

        [Fact(DisplayName = "T3 back: no cut going down, so 101")]
        public void T3Back()
        {
            var home = Ride(waitSteps: 30, rideSteps: 41, rideFloors: 21, direction: "down", boardingLobbyHeight: 3);
            Assert.Equal(101, TripStress.Of(Trip(new[] { home })));
        }

        [Fact(DisplayName = "T4: express and a sky lobby ride add no long-trip extra, so 36")]
        public void T4()
        {
            var express = Ride(shaftKind: "express", waitSteps: 20, rideSteps: 10, rideFloors: 14, boardingLobbyHeight: 2);
            var standard = Ride(waitSteps: 12, rideSteps: 12, rideFloors: 7);
            Assert.Equal(36, TripStress.Of(Trip(new[] { express, standard })));
        }

        [Fact(DisplayName = "T5: 2 stair floors and 3 escalator floors is 78")]
        public void T5()
        {
            Assert.Equal(78, TripStress.Of(Trip(stairFloors: 2, escalatorFloors: 3)));
        }

        [Fact(DisplayName = "T6: two failed searches and a ride are capped at 540")]
        public void T6()
        {
            var found = Ride(waitSteps: 10, rideSteps: 13, rideFloors: 5);
            Assert.Equal(540, TripStress.Of(Trip(new[] { found }, failedSearches: 2)));
        }

        [Fact(DisplayName = "T7: a full-queue event adds 12, so 67")]
        public void T7()
        {
            var queued = Ride(waitSteps: 42, rideSteps: 13, rideFloors: 8);
            Assert.Equal(67, TripStress.Of(Trip(new[] { queued }, fullQueueEvents: 1)));
        }

        [Fact(DisplayName = "T8: cut 36 from a wait of 50 and 29 slow floors add 60, so 118")]
        public void T8()
        {
            var tall = Ride(waitSteps: 50, rideSteps: 44, rideFloors: 29, boardingLobbyHeight: 3);
            Assert.Equal(118, TripStress.Of(Trip(new[] { tall })));
        }

        [Fact(DisplayName = "T9: three failed searches and the night reset are capped at 540")]
        public void T9()
        {
            Assert.Equal(540, TripStress.Of(Trip(failedSearches: 3, nightReset: true)));
        }

        [Theory(DisplayName = "adds the long-trip extra for the slow floors")]
        [InlineData(14, 0)]
        [InlineData(15, 30)]
        [InlineData(24, 30)]
        [InlineData(25, 60)]
        public void SlowFloorsAddExtra(double floors, double extra)
        {
            Assert.Equal(extra, TripStress.Of(Trip(new[] { Ride(rideFloors: floors) })));
        }

        [Fact(DisplayName = "counts stair floors as slow floors")]
        public void StairFloorsAreSlow()
        {
            var stress = TripStress.Of(Trip(new[] { Ride(rideFloors: 12) }, stairFloors: 3));
            Assert.Equal(3 * 30 + 30, stress);
        }

        [Fact(DisplayName = "does not cut the wait of a ride that boards outside a lobby")]
        public void NoCutOutsideLobby()
        {
            var outside = Ride(waitSteps: 40, boardingLobbyHeight: null);
            Assert.Equal(40, TripStress.Of(Trip(new[] { outside })));
        }

        [Fact(DisplayName = "leaves the long-trip extra out of the stress so far")]
        public void SoFarLeavesExtraOut()
        {
            var longTrip = Trip(new[] { Ride(rideFloors: 30) });
            Assert.Equal(0, TripStress.TripStressSoFar(longTrip));
            Assert.Equal(60, TripStress.Of(longTrip));
        }

        [Fact(DisplayName = "caps the stress so far at 540")]
        public void SoFarCapped()
        {
            Assert.Equal(540, TripStress.TripStressSoFar(Trip(failedSearches: 2)));
        }
    }
}
