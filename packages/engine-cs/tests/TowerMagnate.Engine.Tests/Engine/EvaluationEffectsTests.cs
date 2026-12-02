using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of evaluation-effects.test.ts. Every test needs the lease, condo or hotel systems and
    /// their decisions, which come with Task 13, so each one is skipped until then.
    /// </summary>
    public class EvaluationEffectsTests
    {
        private const string NeedsTask13 = "needs Task 13: leases, condos and hotel (createLeaseSystem, createCondoSystem, rollBooking)";

        [Fact(DisplayName = "renews for another week with a fast food next door, since office workers do not mind noise", Skip = NeedsTask13)]
        public void OfficeRenewsNextToFastFood() { }

        [Fact(DisplayName = "is poor at 3 stars and fair at 4 with the rent between 25% and 43% over the fair price", Skip = NeedsTask13)]
        public void OfficeGradeByStars() { }

        [Fact(DisplayName = "renews an office moved to minimo before its weekly end and charges the minimo week", Skip = NeedsTask13)]
        public void OfficeMovedToMinimo() { }

        [Fact(DisplayName = "lets the same office go at normal price", Skip = NeedsTask13)]
        public void OfficeLeavesAtNormalPrice() { }

        [Fact(DisplayName = "lets a poor shop go with its own notice and renews a fair one", Skip = NeedsTask13)]
        public void ShopWeeklyEnd() { }

        [Fact(DisplayName = "buys back a poor condo, refunds the sale price and puts it up for sale", Skip = NeedsTask13)]
        public void CondoBuyback() { }

        [Fact(DisplayName = "keeps fair owners until the next evaluation 4 weeks later", Skip = NeedsTask13)]
        public void CondoKeepsFairOwners() { }

        [Fact(DisplayName = "ends a poor office lease in the full simulation", Skip = NeedsTask13)]
        public void FullSimulationEndsPoorLease() { }

        [Fact(DisplayName = "reads the chance from the stored grade", Skip = NeedsTask13)]
        public void BookingChanceFromGrade() { }

        [Theory(DisplayName = "books within 3 points of each chance over 1,000 rolls with seed %i", Skip = NeedsTask13)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        public void BooksWithinThreePoints(int seed) { }
    }
}
