using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of evaluation.ts.</summary>
    public static class Evaluation
    {
        /// <summary>The grade of a unit's value, fair price over price (stress-evaluation 6): "good", "fair" or "poor".</summary>
        public static string GradeOfValue(double value, double stars)
        {
            if (value >= Balance.GradeGoodFrom) return "good";
            var fairFrom = stars >= 4 ? Balance.GradeFairFromFourStars : Balance.GradeFairFrom;
            return value >= fairFrom ? "fair" : "poor";
        }
    }
}
