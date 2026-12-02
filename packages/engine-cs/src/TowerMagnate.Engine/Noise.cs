using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of noise.ts.</summary>
    public static class Noise
    {
        private static double FloorsOf(Unit unit)
        {
            var height = Balance.UnitCatalog[unit.Type].Height;
            return height is FixedHeight fixedHeight ? fixedHeight.Floors : 1;
        }

        private static double LastColumn(Unit unit) => unit.X + Balance.UnitCatalog[unit.Type].Width - 1;

        /// <summary>Empty columns between two units on the same level; 0 when they touch.</summary>
        private static double GapBetween(Unit unit, Unit source)
        {
            if (source.X > unit.X)
            {
                return source.X - LastColumn(unit) - 1;
            }
            return unit.X - LastColumn(source) - 1;
        }

        private static bool SharesLevel(Unit unit, Unit source)
        {
            var unitTop = unit.Level + FloorsOf(unit) - 1;
            var sourceTop = source.Level + FloorsOf(source) - 1;
            return source.Level <= unitTop && unit.Level <= sourceTop;
        }

        /// <summary>
        /// True when, on a level both units cover, every column between them has floor or lobby. Noise
        /// only travels over built floor, so one cell with no floor stops it.
        /// </summary>
        private static bool GapIsBuilt(TowerState state, Unit unit, Unit source)
        {
            Unit left;
            Unit right;
            if (source.X > unit.X)
            {
                left = unit;
                right = source;
            }
            else
            {
                left = source;
                right = unit;
            }
            var from = LastColumn(left) + 1;
            var to = right.X - 1;
            var bottom = JsMath.Max(unit.Level, source.Level);
            var top = JsMath.Min(unit.Level + FloorsOf(unit), source.Level + FloorsOf(source)) - 1;
            for (var level = bottom; level <= top; level++)
            {
                var built = true;
                for (var x = from; x <= to && built; x++) built = Grid.StructureAt(state.Grid, level, x) != null;
                if (built) return true;
            }
            return false;
        }

        private static bool IsSourceFor(TowerState state, Unit unit, Unit source)
        {
            if (!Balance.NoiseRules.TryGetValue(unit.Type, out var rule)) return false;
            return
                source.Id != unit.Id &&
                rule.Sources.Contains(source.Type) &&
                SharesLevel(unit, source) &&
                GapBetween(unit, source) <= rule.Radius &&
                GapIsBuilt(state, unit, source);
        }

        /// <summary>
        /// Noise is a flag, not a sum: one source in range, over built floor, is enough. Sources count whether rented or
        /// not. Ruins and housekeeping are never sources, so only the unit lists decide.
        /// </summary>
        public static bool IsNoisy(TowerState state, Unit unit)
        {
            if (!Balance.NoiseRules.ContainsKey(unit.Type)) return false;
            foreach (var source in state.Units.Values)
            {
                if (IsSourceFor(state, unit, source)) return true;
            }
            return false;
        }

        private static Dictionary<double, List<Unit>> UnitsByLevel(TowerState state)
        {
            var byLevel = new Dictionary<double, List<Unit>>();
            foreach (var unit in state.Units.Values)
            {
                for (var level = unit.Level; level < unit.Level + FloorsOf(unit); level++)
                {
                    if (byLevel.TryGetValue(level, out var onLevel)) onLevel.Add(unit);
                    else byLevel[level] = new List<Unit> { unit };
                }
            }
            return byLevel;
        }

        /// <summary>The ids of every noisy unit, the same as `IsNoisy` on each unit but in one pass per level.</summary>
        public static HashSet<string> NoisyUnitIds(TowerState state)
        {
            var byLevel = UnitsByLevel(state);
            var noisy = new HashSet<string>();
            foreach (var unit in state.Units.Values)
            {
                if (!Balance.NoiseRules.ContainsKey(unit.Type)) continue;
                for (var level = unit.Level; level < unit.Level + FloorsOf(unit); level++)
                {
                    if (!byLevel.TryGetValue(level, out var onLevel)) continue;
                    var found = false;
                    foreach (var source in onLevel)
                    {
                        if (IsSourceFor(state, unit, source))
                        {
                            found = true;
                            break;
                        }
                    }
                    if (found)
                    {
                        noisy.Add(unit.Id);
                        break;
                    }
                }
            }
            return noisy;
        }
    }
}
