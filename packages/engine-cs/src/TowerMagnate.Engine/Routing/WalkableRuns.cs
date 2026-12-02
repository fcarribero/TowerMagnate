using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of routing/walkable-runs.ts. The TS `walkableRuns` is `RunsOn`, since a member cannot
    /// share the name of its class.
    /// </summary>
    public static class WalkableRuns
    {
        /// <summary>The one row of a unit that people can stand on: the bottom row, or the top row of the subway station.</summary>
        public static double WalkableLevelOfUnit(Unit unit)
        {
            if (unit.Type != "subway-station") return unit.Level;
            var height = Balance.UnitCatalog[unit.Type].Height;
            var floors = height is FixedHeight fixedHeight ? fixedHeight.Floors : 1;
            var level = unit.Level;
            for (var climbed = 1; climbed < floors; climbed++)
            {
                level = Levels.LevelAbove(level) ?? level;
            }
            return level;
        }

        private static bool BlocksWalking(TowerState state, double level, OccupantSpan span)
        {
            var occupant = span.Occupant;
            if (occupant is RuinsOccupant) return true;
            if (!(occupant is UnitOccupant unitOccupant)) return false;
            return state.Units.TryGetValue(unitOccupant.Id, out var unit) && WalkableLevelOfUnit(unit) != level;
        }

        private static void Subtract(ColumnSpan span, List<OccupantSpan> blocked, List<ColumnSpan> pieces)
        {
            var x0 = span.X0;
            foreach (var cut in blocked)
            {
                if (cut.X1 < x0 || cut.X0 > span.X1) continue;
                if (cut.X0 > x0) pieces.Add(new ColumnSpan { X0 = x0, X1 = cut.X0 - 1 });
                x0 = JsMath.Max(x0, cut.X1 + 1);
            }
            if (x0 <= span.X1) pieces.Add(new ColumnSpan { X0 = x0, X1 = span.X1 });
        }

        /// <summary>
        /// Routing section 2: the maximal horizontal runs of walkable cells on a level, sorted by column.
        /// Cells with structure are walkable unless they hold ruins or a unit row people cannot stand on.
        /// </summary>
        public static List<ColumnSpan> RunsOn(TowerState state, double level)
        {
            var runs = new List<ColumnSpan>();
            if (!state.Grid.Levels.TryGetValue(JsNumber.ToJsString(level), out var row) || row == null) return runs;
            var blocked = new List<OccupantSpan>();
            foreach (var span in row.Occupants)
            {
                if (BlocksWalking(state, level, span)) blocked.Add(span);
            }
            var pieces = new List<ColumnSpan>();
            foreach (var structure in row.Structure)
            {
                pieces.Clear();
                Subtract(structure, blocked, pieces);
                foreach (var piece in pieces)
                {
                    var last = runs.Count > 0 ? runs[runs.Count - 1] : null;
                    if (last != null && last.X1 + 1 == piece.X0) last.X1 = piece.X1;
                    else runs.Add(piece);
                }
            }
            return runs;
        }
    }
}
