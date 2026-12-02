using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/basement-rules.ts.</summary>
    public static class BasementRules
    {
        private const double MaxRamps = 9;

        private sealed class Footprint
        {
            public double X0 { get; set; }
            public double X1 { get; set; }
            public double Bottom { get; set; }
            public double Top { get; set; }
            public List<double> Levels { get; set; } = new List<double>();
        }

        private static List<Unit> UnitsOfType(TowerState state, string type)
        {
            var found = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type == type) found.Add(unit);
            }
            return found;
        }

        /// <summary>
        /// C-47: a tower has at most 9 ramps. They go on any basement level and need not connect; a ramp
        /// with no ramp chain up to S1 is built but shows the no-access sign.
        /// </summary>
        private static string? RampError(TowerState state) =>
            UnitsOfType(state, "parking-ramp").Count < MaxRamps ? null : ErrorCodes.LimitReached;

        private static Footprint FootprintOf(double x, double level)
        {
            var unit = Units.NewUnit("footprint", "recycling-center", x, level);
            var levels = Demolish.UnitLevels(unit);
            return new Footprint
            {
                X0 = x,
                X1 = x + Balance.UnitCatalog["recycling-center"].Width - 1,
                Bottom = levels[0],
                Top = levels[levels.Count - 1],
                Levels = levels,
            };
        }

        private static bool IsBelow(Footprint lower, Footprint upper) => Shared.Levels.LevelAbove(lower.Top) == upper.Bottom;

        /// <summary>C-49: footprints that do not overlap and meet side by side or one above the other.</summary>
        private static bool AreAdjacent(double x1, double level1, double x2, double level2)
        {
            var first = FootprintOf(x1, level1);
            var second = FootprintOf(x2, level2);
            var sharesLevel = first.Levels.Exists(level => second.Levels.Contains(level));
            var sharesColumn = first.X0 <= second.X1 && second.X0 <= first.X1;
            var sideBySide = sharesLevel && (first.X1 + 1 == second.X0 || second.X1 + 1 == first.X0);
            var stacked = sharesColumn && (IsBelow(first, second) || IsBelow(second, first));
            return sideBySide || stacked;
        }

        private static string? RecyclingError(TowerState state, double x, double level)
        {
            var existing = UnitsOfType(state, "recycling-center");
            if (existing.Count == 0) return null;
            var adjacent = existing.Exists(center => AreAdjacent(center.X, center.Level, x, level));
            return adjacent ? null : ErrorCodes.RecyclingNotAdjacent;
        }

        /// <summary>Type rules of construction.md 6.2 to 6.4, checked after the shared placement checks.</summary>
        public static string? BasementRuleError(TowerState state, string type, double x, double level)
        {
            if (type == "parking-ramp") return RampError(state);
            if (type == "recycling-center") return RecyclingError(state, x, level);
            return null;
        }
    }
}
