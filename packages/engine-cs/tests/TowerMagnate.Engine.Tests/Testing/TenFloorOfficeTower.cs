using System.Collections.Generic;

namespace TowerMagnate.Engine.Tests.Testing
{
    /// <summary>Port of testing/ten-floor-office-tower.ts.</summary>
    internal static class TenFloorOfficeTower
    {
        private const double OfficeWidth = 9;
        private const int OfficesPerFloor = 10;

        public const double OfficeWeekBudgetMs = 2000;

        /// <summary>Ten floors, 90 offices on levels 2..10 and one standard shaft.</summary>
        public static TowerPlan TenFloorOfficeTowerPlan()
        {
            var plan = TowerBuilder.PlainTowerPlan(10, 100, 199);
            for (double level = 2; level <= 10; level++)
            {
                for (var slot = 0; slot < OfficesPerFloor; slot++)
                {
                    plan.Units.Add(new PlannedUnit { Type = "office", Level = level, X = 104 + slot * OfficeWidth });
                }
            }
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 100, Bottom = 1, Top = 10 });
            return plan;
        }
    }
}
