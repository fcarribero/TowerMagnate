using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class PersonStressTests
    {
        private const double Step = 100_000;
        private const double Week = 60_480;

        private static List<RecordedTrip> Trips(params double[] stresses) =>
            stresses.Select(stress => new RecordedTrip { EndStep = Step - 10, Stress = stress }).ToList();

        private static double Total(IEnumerable<RecordedTrip> trips) => trips.Aggregate(0.0, (sum, trip) => sum + trip.Stress);

        [Fact(DisplayName = "is 0 with no trips")]
        public void ZeroWithNoTrips()
        {
            Assert.Equal(0, PersonStress.Of(new List<RecordedTrip>(), Step));
        }

        [Fact(DisplayName = "counts the trip in progress while waiting (92, alto)")]
        public void CountsTripInProgress()
        {
            var twelve = Trips(Enumerable.Repeat(95.0, 12).ToArray());
            Assert.Equal(1_140, Total(twelve));
            var stress = PersonStress.Of(twelve, Step, 60);
            Assert.Equal(92, stress);
            Assert.Equal("alto", PersonStress.StressBand(stress));
        }

        [Fact(DisplayName = "drops 4 trips once they leave the window (77, normal)")]
        public void DropsOldTrips()
        {
            var dropped = Enumerable.Range(0, 4).Select(_ => new RecordedTrip { EndStep = Step - Week - 1, Stress = 130 }).ToList();
            var kept = Trips(100, 100, 100, 100, 100, 100, 10, 10);
            var justEnded = new RecordedTrip { EndStep = Step, Stress = 75 };
            Assert.Equal(620, Total(kept));
            var all = dropped.Concat(kept).Concat(new[] { justEnded }).ToList();
            var stress = PersonStress.Of(all, Step);
            Assert.Equal(77, stress);
            Assert.Equal("normal", PersonStress.StressBand(stress));
        }

        [Fact(DisplayName = "keeps a trip ended exactly one week ago and drops one a step older")]
        public void KeepsWeekOldTrip()
        {
            var inside = new List<RecordedTrip> { new RecordedTrip { EndStep = Step - Week, Stress = 100 } };
            var outside = new List<RecordedTrip> { new RecordedTrip { EndStep = Step - Week - 1, Stress = 100 } };
            Assert.Equal(100, PersonStress.Of(inside, Step));
            Assert.Equal(0, PersonStress.Of(outside, Step));
        }

        [Fact(DisplayName = "rounds the average down")]
        public void RoundsDown()
        {
            Assert.Equal(10, PersonStress.Of(Trips(10, 11), Step));
        }

        [Theory(DisplayName = "maps steps to a band by the 0 to 10 score")]
        [InlineData(0, "normal")]
        [InlineData(91, "normal")]
        [InlineData(92, "alto")]
        [InlineData(216, "alto")]
        [InlineData(217, "muy alto")]
        [InlineData(540, "muy alto")]
        public void MapsBands(double stress, string band)
        {
            Assert.Equal(band, PersonStress.StressBand(stress));
        }

        [Fact(DisplayName = "is 1 with no stress and falls by 0.04 per point of score")]
        public void VenueFactor()
        {
            Assert.Equal(1, PersonStress.VenueStressFactor(0));
            // vitest toBeCloseTo(x, 3): the difference is under 0.0005.
            Assert.True(Math.Abs(PersonStress.VenueStressFactor(180) - (1 - 0.04 * 6.321)) < 0.0005);
            Assert.True(Math.Abs(PersonStress.VenueStressFactor(1e9) - 0.6) < 0.0005);
        }
    }
}
