using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    public sealed class RecordedTrip
    {
        /// <summary>Step at which the trip ended, was given up or was reset.</summary>
        public double EndStep { get; set; }
        /// <summary>Trip stress T in steps, already capped at 540.</summary>
        public double Stress { get; set; }
    }

    /// <summary>
    /// Port of person-stress.ts. A stress band is "normal", "alto" or "muy alto". The TS function
    /// `personStress` is `Of`, since a member cannot share its class's name.
    /// </summary>
    public static class PersonStress
    {
        /// <summary>A trip ended at step `e` is in the window of step `s` when `e >= s - 60,480`.</summary>
        private static bool IsInWindow(RecordedTrip trip, double step) =>
            trip.EndStep >= step - Balance.StressWindowSteps && trip.EndStep <= step;

        /// <summary>
        /// Person stress P: the average of the trips ended in the last week, plus the trip in progress
        /// when `stressSoFar` is given. A person with no trips and no trip in progress has 0.
        /// </summary>
        public static double Of(IEnumerable<RecordedTrip> trips, double step, double? stressSoFar = null)
        {
            double sum = 0;
            double count = 0;
            foreach (var trip in trips)
            {
                if (IsInWindow(trip, step))
                {
                    sum += trip.Stress;
                    count += 1;
                }
            }
            return AverageStress(sum, count, stressSoFar);
        }

        /// <summary>Person stress from the sum and count of the ended trips in the window.</summary>
        public static double AverageStress(double sum, double count, double? stressSoFar)
        {
            if (stressSoFar != null)
            {
                sum += stressSoFar.Value;
                count += 1;
            }
            return count == 0 ? 0 : Math.Floor(sum / count);
        }

        /// <summary>The tint people are drawn with, picked from the 0 to 10 score; display only.</summary>
        public static string StressBand(double stress)
        {
            var score = StressScore.Score(stress);
            if (score >= Balance.StressScoreRedFrom) return "muy alto";
            if (score >= Balance.StressScorePinkFrom) return "alto";
            return "normal";
        }

        /// <summary>Venue factor from the average trip stress at its door the day before: 1 - 0.04 per point.</summary>
        public static double VenueStressFactor(double averageStress) =>
            1 - Balance.VenueFactorPerPoint * StressScore.Score(averageStress);
    }
}
