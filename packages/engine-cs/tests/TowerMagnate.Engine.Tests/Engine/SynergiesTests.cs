using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class SynergiesTests
    {
        // The TS test builds the state with createTower(1) (Task 7); only `units` matters here.
        private static TowerState NewState() => new TowerState();

        [Fact(DisplayName = "lift a condo with a gym within 2 floors and 30 columns")]
        public void LiftsCondoWithGym()
        {
            var state = NewState();
            var condo = Units.NewUnit("u1", "condo", 100, 5);
            state.Units.Set("u1", condo);
            Assert.Empty(Synergies.SynergySources(state, condo));
            // The TS test also compares computeAppraisal before and after (Task 8: appraisal).

            // The gym spans columns 131 to 145: a gap of 15 columns after the condo, which ends at 115.
            state.Units.Set("u2", Units.NewUnit("u2", "gym", 131, 7));
            Assert.Equal(new[] { "gym" }, Synergies.SynergySources(state, condo));
            Assert.Equal(10, Synergies.SynergyPercent(state, condo));
        }

        [Fact(DisplayName = "ignore a gym too far up or too far to the side, and other unit types")]
        public void IgnoresFarGyms()
        {
            var state = NewState();
            var condo = Units.NewUnit("u1", "condo", 100, 5);
            var office = Units.NewUnit("u4", "office", 120, 5);
            state.Units.Set("u1", condo);
            state.Units.Set("u2", Units.NewUnit("u2", "gym", 100, 8));
            state.Units.Set("u3", Units.NewUnit("u3", "gym", 147, 5));
            state.Units.Set("u4", office);
            Assert.Empty(Synergies.SynergySources(state, condo));
            Assert.Empty(Synergies.SynergySources(state, office));
        }

        [Fact(DisplayName = "count one gym type once however many are near")]
        public void CountsGymTypeOnce()
        {
            var state = NewState();
            var condo = Units.NewUnit("u1", "condo", 100, 5);
            state.Units.Set("u1", condo);
            state.Units.Set("u2", Units.NewUnit("u2", "gym", 120, 5));
            state.Units.Set("u3", Units.NewUnit("u3", "gym", 120, 6));
            Assert.Equal(10, Synergies.SynergyPercent(state, condo));
        }
    }
}
