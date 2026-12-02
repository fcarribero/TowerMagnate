using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of walk-stress.test.ts.</summary>
    public class WalkStressTests
    {
        [Fact(DisplayName = "adds 1 for every 3 columns walked, whatever column the walk starts at")]
        public void OnePerThreeColumns()
        {
            Assert.Equal(3, Balance.AmbientWalkColumnsPerStress);
            foreach (var start in new double[] { 0, 1, 2, 17 })
            {
                double stress = 0;
                for (var column = start + 1; column <= start + 30; column++) stress += Trek.WalkCellStress(column);
                Assert.Equal(10, stress);
            }
        }
    }
}
