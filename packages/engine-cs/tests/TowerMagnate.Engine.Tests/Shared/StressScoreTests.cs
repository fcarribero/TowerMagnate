using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class StressScoreTests
    {
        // vitest toBeCloseTo(x, 2): the difference is under 0.005.
        private static void CloseTo(double expected, double actual) =>
            Assert.True(System.Math.Abs(expected - actual) < 0.005, "expected " + expected + " got " + actual);

        [Fact(DisplayName = "is 0 with no stress")]
        public void ZeroWithNoStress()
        {
            Assert.Equal(0, StressScore.Score(0));
            Assert.Equal(0, StressScore.Score(-5));
        }

        [Fact(DisplayName = "spreads the usual trip lengths over the scale")]
        public void SpreadsTripLengths()
        {
            CloseTo(1.535, StressScore.Score(30));
            CloseTo(3.935, StressScore.Score(90));
            CloseTo(6.321, StressScore.Score(180));
            CloseTo(9.502, StressScore.Score(540));
        }

        [Fact(DisplayName = "never goes over 10")]
        public void NeverOverTen()
        {
            Assert.True(StressScore.Score(1e9) <= 10);
        }
    }
}
