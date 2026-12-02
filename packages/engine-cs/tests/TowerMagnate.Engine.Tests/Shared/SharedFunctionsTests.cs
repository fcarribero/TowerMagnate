using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Functions of the shared modules that have no TS test of their own. The expected values were
    /// printed by the TS functions (packages/shared/src) for the same inputs.
    /// </summary>
    public class SharedFunctionsTests
    {
        [Fact(DisplayName = "closingMinute gives the TS minute for a fast food and the listed time for other venues")]
        public void ClosingMinuteMatchesTs()
        {
            var days = new double[] { 0, 1, 2, 3, 10, 100, 365 };
            var expected = new double[] { 1196, 1205, 1202, 1205, 1204, 1203, 1195 };
            var actual = days.Select(day => PeopleSchedules.ClosingMinute("fast-food", 1200, "u" + (day * 7 + 3), day)).ToArray();
            Assert.Equal(expected, actual);
            Assert.Equal(1260, PeopleSchedules.ClosingMinute("cinema", 1260, "u1", 4));
        }

        [Fact(DisplayName = "venueHoursOf uses the player's hours for a fast food only")]
        public void VenueHoursOfMatchesTs()
        {
            var custom = PeopleSchedules.VenueHoursOf("fast-food", new VenueHours { Open = 9, Close = 21 });
            Assert.Equal((540.0, 1260.0), (custom.Open, custom.Close));
            var cinema = PeopleSchedules.VenueHoursOf("cinema", null);
            Assert.Equal((840.0, 1260.0), (cinema.Open, cinema.Close));
            var listed = PeopleSchedules.VenueHoursOf("fast-food", null);
            Assert.Equal((480.0, 1200.0), (listed.Open, listed.Close));
        }

        [Fact(DisplayName = "price bounds, appraisal bounds and price bands match TS")]
        public void PricingMatchesTs()
        {
            Assert.Equal((4000.0, 25000.0), Shared.Pricing.PriceBounds("office"));
            Assert.Equal((70000.0, 437500.0), Shared.Pricing.PriceBounds("condo"));
            Assert.Equal((3600.0, 9600.0), Shared.Pricing.AppraisalBounds("suite"));
            Assert.Equal((1.0, 0.0), Shared.Pricing.PriceBounds("floor"));
            Assert.Equal(new[] { "low", "normal", "normal", "high" }, new[]
            {
                Shared.Pricing.PriceBand(94, 100),
                Shared.Pricing.PriceBand(95, 100),
                Shared.Pricing.PriceBand(105, 100),
                Shared.Pricing.PriceBand(106, 100),
            });
        }

        [Fact(DisplayName = "packs and unpacks flights as TS does")]
        public void FlightMatchesTs()
        {
            Assert.Equal(1412, Flight.PackFlight(new FlightProgress { Done = 3, Steps = 12, Up = true }));
            Assert.Equal(1024, Flight.PackFlight(new FlightProgress { Done = 40, Steps = 50, Up = false }));
            Assert.Equal(33, Flight.PackFlight(new FlightProgress { Done = -2, Steps = 0.4, Up = false }));
            var flight = Flight.UnpackFlight(1412)!;
            Assert.Equal((3.0, 12.0, true), (flight.Done, flight.Steps, flight.Up));
            Assert.Null(Flight.UnpackFlight(0));
            Assert.Null(Flight.UnpackFlight(null));
        }

        [Fact(DisplayName = "deltaIntervalMs matches TS")]
        public void CadenceMatchesTs()
        {
            Assert.Equal(new double[] { 200, 200, 100, 67, 50, 50 }, new double[] { 0.5, 1, 2, 3, 4, 10 }.Select(Cadence.DeltaIntervalMs).ToArray());
        }

        [Fact(DisplayName = "upgrade prices, bomb ransom and car capacity match TS")]
        public void BalanceFunctionsMatchTs()
        {
            Assert.Equal(25000, Balance.UpgradePrice("security", 0));
            Assert.Equal(75000, Balance.UpgradePrice("security", 2));
            Assert.Equal(100000, Balance.UpgradePrice("lobby", 1));
            Assert.Equal(50000, Balance.LobbyUpgradePrice(10, 0));
            Assert.Equal(375000, Balance.LobbyUpgradePrice(100, 2));
            Assert.Equal(200000, Balance.BombRansom(1));
            Assert.Equal(300000, Balance.BombRansom(3));
            Assert.Equal(1000000, Balance.BombRansom(5));
            Assert.Equal(42, Balance.CarCapacity("express"));
        }

        [Fact(DisplayName = "stairsTooClose matches TS")]
        public void StairsTooCloseMatchesTs()
        {
            var others = new[] { new StairsSpan(10, 2) };
            Assert.True(StairsSpacing.StairsTooClose(others, 19, 4, 2));
            Assert.False(StairsSpacing.StairsTooClose(others, 22, 4, 2));
            Assert.False(StairsSpacing.StairsTooClose(others, 0, 2, 2));
            Assert.False(StairsSpacing.StairsTooClose(others, 12, 4, 3));
        }
    }
}
