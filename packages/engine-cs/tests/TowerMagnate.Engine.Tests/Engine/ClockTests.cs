using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class ClockTests
    {
        [Fact(DisplayName = "uses 10 game seconds per step")]
        public void TenSecondsPerStep()
        {
            Assert.Equal(10, Clock.SecondsPerStep);
        }

        [Fact(DisplayName = "fits 8640 steps in one game day")]
        public void StepsPerDay()
        {
            Assert.Equal(8640, Clock.StepsPerDay);
        }
    }
}
