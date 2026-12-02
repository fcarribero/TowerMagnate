using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/unit-limits.ts.</summary>
    public static class UnitLimits
    {
        /// <summary>C-51: the tower needs the star rating the catalog asks for.</summary>
        public static string? StarLockError(TowerState state, UnitDefinition definition) =>
            state.Stars < definition.UnlockStars ? ErrorCodes.StarLocked : null;

        /// <summary>C-57: no security office while a bomb threat is active.</summary>
        public static string? BombLockError(TowerState state, UnitDefinition definition)
        {
            var threatActive = false;
            foreach (var active in state.ActiveEvents)
            {
                if (active.Kind == "bomb") threatActive = true;
            }
            return definition.Type == "security" && threatActive ? ErrorCodes.BombEventActive : null;
        }

        /// <summary>C-52 and C-53: units of a limit group, counted from the units standing now.</summary>
        public static string? LimitError(TowerState state, UnitDefinition definition)
        {
            var group = definition.LimitGroup;
            if (group == null) return null;
            double standing = 0;
            foreach (var unit in state.Units.Values)
            {
                if (Balance.UnitCatalog[unit.Type].LimitGroup == group) standing += 1;
            }
            return standing >= Balance.TowerLimits[group] ? ErrorCodes.LimitReached : null;
        }
    }
}
