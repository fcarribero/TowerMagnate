using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class EvaluationTests
    {
        [Theory(DisplayName = "value %d at %i stars is %s")]
        [InlineData(double.PositiveInfinity, 1, "good")]
        [InlineData(1.3, 3, "good")]
        [InlineData(1.0, 3, "good")]
        [InlineData(0.999, 3, "fair")]
        [InlineData(0.8, 3, "fair")]
        [InlineData(0.799, 3, "poor")]
        [InlineData(0.75, 3, "poor")]
        [InlineData(0.75, 4, "fair")]
        [InlineData(0.7, 4, "fair")]
        [InlineData(0.699, 4, "poor")]
        [InlineData(0.75, 6, "fair")]
        [InlineData(0, 6, "poor")]
        public void GradeOfValue(double value, double stars, string expected) =>
            Assert.Equal(expected, Evaluation.GradeOfValue(value, stars));
    }
}
