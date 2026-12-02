using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of the tower of testing/evaluation-scenario.ts. The timing (`timeDailyGrades`) belongs to
    /// the benchmarks (Task 17).
    /// </summary>
    internal static class EvaluationScenario
    {
        public const double MaxDailyGradesMs = 5;
        public const int EvaluatedUnits = 300;

        private static readonly (string Type, double Width)[] Pattern =
        {
            ("office", 9),
            ("condo", 16),
            ("retail-shop", 12),
        };
        private const int PatternsPerFloor = 10;
        private const double TowerX1 = 374;
        private const double FirstLevel = 2;
        private const int TripsPerUnit = 120;
        private static readonly double Midnight = 10 * Clock.StepsPerDay;

        private static List<PlannedUnit> UnitPlacements()
        {
            var units = new List<PlannedUnit>();
            for (var level = FirstLevel; units.Count < EvaluatedUnits; level++)
            {
                double x = 0;
                for (var index = 0; index < PatternsPerFloor * Pattern.Length; index++)
                {
                    var (type, width) = Pattern[index % Pattern.Length];
                    units.Add(new PlannedUnit { Type = type, Level = level, X = x });
                    x += width;
                }
            }
            return units.Take(EvaluatedUnits).ToList();
        }

        /// <summary>
        /// Offices, condos and shops in equal parts, all let or sold, each with a full week of trips,
        /// at the 00:00 of day 10.
        /// </summary>
        public static TowerState EvaluationTower()
        {
            var placements = UnitPlacements();
            var floors = placements.Max(unit => unit.Level);
            var plan = TowerBuilder.PlainTowerPlan(floors, 0, TowerX1);
            plan.Units = placements;
            var built = TowerBuilder.BuildTower(plan);
            var state = built.State;
            state.Step = Midnight;
            foreach (var id in built.UnitIds)
            {
                if (!state.Units.TryGetValue(id, out var unit)) continue;
                if (unit.Type == "condo") unit.Sale = new CondoSale { Price = 1, AnchorStep = 0, NextEvaluationStep = Midnight * 2 };
                else unit.Lease = new Lease { AnchorStep = 0, NextDueStep = Midnight * 2, WeekVisits = 0, Rent = 10_000 };
                var trips = new List<double>();
                for (var trip = 0; trip < TripsPerUnit; trip++)
                {
                    var endStep = Midnight - 1 - Math.Floor(trip * Balance.StressWindowSteps / TripsPerUnit);
                    trips.InsertRange(0, new[] { endStep, 20 + (trip * 37) % 200 });
                }
                state.UnitLedger.Set(id, trips);
            }
            return state;
        }
    }
}
