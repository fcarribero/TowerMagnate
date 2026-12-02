using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// The evaluated units of the tower by each level they cover, for many neighbor lookups at once.
    /// Only looked up by level, never enumerated; the ids of a level are in unit order.
    /// </summary>
    public sealed class LevelIndex
    {
        private readonly Dictionary<double, List<string>> _byLevel = new Dictionary<double, List<string>>();

        internal void Add(double level, string id)
        {
            if (_byLevel.TryGetValue(level, out var ids)) ids.Add(id);
            else _byLevel[level] = new List<string> { id };
        }

        public IReadOnlyList<string> Get(double level) =>
            _byLevel.TryGetValue(level, out var ids) ? ids : (IReadOnlyList<string>)System.Array.Empty<string>();
    }

    /// <summary>Port of neighbors.ts.</summary>
    public static class Neighbors
    {
        private static double TopLevel(Unit unit)
        {
            var height = Balance.UnitCatalog[unit.Type].Height;
            return unit.Level + (height is FixedHeight fixedHeight ? fixedHeight.Floors : 1) - 1;
        }

        private static double LastColumn(Unit unit) => unit.X + Balance.UnitCatalog[unit.Type].Width - 1;

        private static bool SharesLevel(Unit a, Unit b) => a.Level <= TopLevel(b) && b.Level <= TopLevel(a);

        private static bool SharesColumn(Unit a, Unit b) => a.X <= LastColumn(b) && b.X <= LastColumn(a);

        /// <summary>Wall to wall on the same level: no empty column between them.</summary>
        private static bool SideBySide(Unit a, Unit b) =>
            SharesLevel(a, b) && (LastColumn(a) + 1 == b.X || LastColumn(b) + 1 == a.X);

        /// <summary>One right on top of the other, with at least one column in common.</summary>
        private static bool Stacked(Unit a, Unit b) =>
            SharesColumn(a, b) && (TopLevel(a) + 1 == b.Level || TopLevel(b) + 1 == a.Level);

        public static LevelIndex EvaluatedByLevel(TowerState state)
        {
            var index = new LevelIndex();
            foreach (var unit in state.Units.Values)
            {
                if (!UnitEvaluation.IsEvaluatedUnit(unit)) continue;
                for (var level = unit.Level; level <= TopLevel(unit); level++) index.Add(level, unit.Id);
            }
            return index;
        }

        /// <summary>The units that could touch a unit: those on its levels and the levels right above and below.</summary>
        private static List<Unit> Candidates(TowerState state, Unit unit, LevelIndex? index)
        {
            var found = new List<Unit>();
            if (index == null)
            {
                found.AddRange(state.Units.Values);
                return found;
            }
            var seen = new HashSet<string>(System.StringComparer.Ordinal);
            for (var level = unit.Level - 1; level <= TopLevel(unit) + 1; level++)
            {
                foreach (var id in index.Get(level))
                {
                    if (!seen.Add(id)) continue;
                    if (state.Units.TryGetValue(id, out var other)) found.Add(other);
                }
            }
            return found;
        }

        /// <summary>
        /// The evaluated units that touch a unit: side by side on its level, or on the level right above or
        /// below with a column in common. `index` from `EvaluatedByLevel` saves the scan of every unit.
        /// </summary>
        public static List<Unit> TouchingUnits(TowerState state, Unit unit, LevelIndex? index = null)
        {
            var touching = new List<Unit>();
            foreach (var other in Candidates(state, unit, index))
            {
                if (other.Id != unit.Id && UnitEvaluation.IsEvaluatedUnit(other) && (SideBySide(unit, other) || Stacked(unit, other)))
                {
                    touching.Add(other);
                }
            }
            return touching;
        }
    }
}
