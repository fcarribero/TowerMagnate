namespace TowerMagnate.Engine.Shared
{
    /// <summary>Port of stress-score.ts.</summary>
    public static class StressScore
    {
        /// <summary>
        /// Stress as a score from 0 to 10 (stress-evaluation 3.2): `10 x (1 - e^(-steps / 180))`.
        /// It rises fast over the usual trip lengths and never reaches 10. TS name: `stressScore`.
        /// </summary>
        public static double Score(double steps)
        {
            if (steps <= 0) return 0;
            return Balance.StressScoreMax * (1 - DetMath.Exp(-steps / Balance.StressScoreScaleSteps));
        }
    }
}
