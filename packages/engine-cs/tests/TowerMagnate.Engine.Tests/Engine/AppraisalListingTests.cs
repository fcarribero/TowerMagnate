using Xunit;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    public class AppraisalListingTests
    {
        private const string NeedsLeases = "needs Task 13: leases (isInLeaseWindow, moveInTenant, createLeaseSystem)";
        private const string NeedsListing = "needs Task 13 and later: prospects, trek, the setListed command and lease system";
        private const string NeedsVenueCommands = "needs Task 12: the setVenueHours and setVenueEnabled commands, customers and venue-people";

        private static (TowerState State, string Id) TowerWith(string type)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 99);
            plan.Units.Add(new PlannedUnit { Type = type, X = 60, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            return (built.State, built.UnitIds[0]);
        }

        [Fact(DisplayName = "appraisal rises with the stars and the amenities, within the range")]
        public void RisesWithStars()
        {
            var (state, _) = TowerWith("office");
            state.Stars = 4;
            Assert.Equal(11_200, Appraisal.ComputeAppraisal(state, "office"));
            state.Stars = 6;
            var great = Appraisal.ComputeAppraisal(state, "office");
            Assert.True(great <= 10_000 * (Balance.AppraisalRangePercent.Max / 100));
            state.Stars = 1;
            Assert.True(Appraisal.ComputeAppraisal(state, "office") >= 10_000 * (Balance.AppraisalRangePercent.Min / 100));
        }

        [Fact(DisplayName = "appraisal counts amenity units but caps their effect")]
        public void CountsAmenities()
        {
            var (state, _) = TowerWith("office");
            var baseValue = Appraisal.ComputeAppraisal(state, "office");
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 370);
            for (var index = 0; index < 30; index++)
            {
                plan.Units.Add(new PlannedUnit { Type = "retail-shop", X = index * 12, Level = 2 });
            }
            var shops = TowerBuilder.BuildTower(plan).State;
            Assert.Equal(30, Appraisal.AppraisalFactorsOf(shops).Amenities);
            Assert.Equal(baseValue + 1_200, Appraisal.ComputeAppraisal(shops, "office"));
        }

        [Fact(DisplayName = "appraisal is stored every day at 00:00 and leaves the price alone")]
        public void StoredDaily()
        {
            var (state, id) = TowerWith("office");
            var unit = state.Units[id];
            state.Stars = 6;
            Appraisal.StoreDailyAppraisals(state);
            Assert.Equal(12_000, unit.Appraisal);
            Assert.Equal(10_000, unit.Price);
            Assert.Equal("low", Shared.Pricing.PriceBand(unit.Price, unit.Appraisal));
            Assert.Equal("normal", Shared.Pricing.PriceBand(12_000, 12_000));
            Assert.Equal("high", Shared.Pricing.PriceBand(12_700, 12_000));
        }

        [Fact(DisplayName = "lease window is open from 07:00 up to 09:00", Skip = NeedsLeases)]
        public void LeaseWindowOpen() { }

        [Fact(DisplayName = "lease window counts rent from 07:00 whatever the hour the contract started", Skip = NeedsLeases)]
        public void LeaseWindowRentFromSeven() { }

        [Fact(DisplayName = "listing keeps unlisted units off the market until the player lists them", Skip = NeedsListing)]
        public void ListingKeepsUnlistedOff() { }

        [Fact(DisplayName = "listing refuses a sold condo and a unit that is not for rent or sale", Skip = NeedsListing)]
        public void ListingRefuses() { }

        [Fact(DisplayName = "listing lists a construction site so the finished unit starts listed", Skip = NeedsListing)]
        public void ListingConstructionSite() { }

        [Fact(DisplayName = "listing ends the lease of an unlisted office at the end of the week, with no news", Skip = NeedsListing)]
        public void ListingEndsUnlistedLease() { }

        [Fact(DisplayName = "fast food sets whole hours with close after open and refuses the rest", Skip = NeedsVenueCommands)]
        public void FastFoodHours() { }

        [Fact(DisplayName = "fast food switches off from the next 00:00 and removes the crew", Skip = NeedsVenueCommands)]
        public void FastFoodSwitch() { }

        [Fact(DisplayName = "fast food lists the crew and nobody inside before it opens", Skip = NeedsVenueCommands)]
        public void FastFoodCrew() { }
    }
}
