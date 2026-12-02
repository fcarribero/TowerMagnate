using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of office-routine.ts. Only `EntrancePlace` and `UnitPlace` so far, which unit-connections
    /// needs; the routine itself comes with Task 12.
    /// </summary>
    public static class OfficeRoutine
    {
        /// <summary>The cell at one end of the main lobby, or null while the tower has no main lobby.</summary>
        public static (double Level, double Column)? EntrancePlace(TowerState state, bool onRight)
        {
            var ends = Street.MainLobbyEnds(state);
            if (ends == null) return null;
            return (1, onRight ? ends.Value.Right : ends.Value.Left);
        }

        /// <summary>The door of a unit: its bottom level, at the middle column.</summary>
        public static (double Level, double Column) UnitPlace(double level, double x, string type) =>
            (level, x + Math.Floor(Balance.UnitCatalog[type].Width / 2));

        public static (double Level, double Column) UnitPlace(Unit unit) => UnitPlace(unit.Level, unit.X, unit.Type);
    }
}
