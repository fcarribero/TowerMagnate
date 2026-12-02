using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>What burned at one step: the cells that became ruins and whether a unit was destroyed.</summary>
    public sealed class FireDamage
    {
        public List<CellRange> Cells { get; } = new List<CellRange>();
        public bool DestroyedUnit { get; set; }
    }

    /// <summary>Port of events/fire-cells.ts.</summary>
    public static class FireCells
    {
        public static FireDamage NoDamage() => new FireDamage();

        /// <summary>The walkable column nearest `x` on the level, the lower column on a tie; null when none.</summary>
        public static double? NearestWalkableColumn(TowerState state, double level, double x)
        {
            double? best = null;
            foreach (var run in WalkableRuns.RunsOn(state, level))
            {
                var column = JsMath.Min(JsMath.Max(x, run.X0), run.X1);
                if (best == null || System.Math.Abs(column - x) < System.Math.Abs(best.Value - x)) best = column;
            }
            return best;
        }

        /// <summary>
        /// Routing 2.2: a person standing on a cell that turned to ruins moves to the nearest walkable
        /// cell of the level. People on a trip keep going; their trek moves them.
        /// </summary>
        private static void MoveOffRuins(TowerState state, List<CellRange> ruined)
        {
            var pool = state.People;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (Trek.IsOnTrek(pool, slot)) continue;
                var level = pool.Level[slot];
                var column = pool.Column[slot];
                var onRuins = ruined.Any(cell => cell.Level == level && column >= cell.X0 && column <= cell.X1);
                if (!onRuins) continue;
                var to = NearestWalkableColumn(state, level, column);
                if (to != null) pool.Column[slot] = to.Value;
            }
        }

        /// <summary>
        /// Events 5.5: a burning cell destroys the unit on it, or turns an empty structure cell to ruins.
        /// Stairs, escalators, shafts, ruins and the cathedral are left as they are.
        /// </summary>
        public static void BurnCell(TowerState state, double level, double x, FireDamage damage)
        {
            var occupant = Grid.OccupantAt(state.Grid, level, x);
            var ruined = new List<CellRange>();
            if (occupant == null)
            {
                if (Grid.StructureAt(state.Grid, level, x) == null) return;
                Grid.AddOccupant(state.Grid, level, x, x, new RuinsOccupant());
                ruined = new List<CellRange> { new CellRange { Level = level, X0 = x, X1 = x } };
            }
            else if (occupant is UnitOccupant unitOccupant)
            {
                if (!state.Units.TryGetValue(unitOccupant.Id, out var unit) || unit.Type == "cathedral") return;
                ruined = Bomb.DestroyUnit(state, unit);
                damage.DestroyedUnit = true;
            }
            if (ruined.Count == 0) return;
            damage.Cells.AddRange(ruined);
            MoveOffRuins(state, ruined);
        }
    }
}
