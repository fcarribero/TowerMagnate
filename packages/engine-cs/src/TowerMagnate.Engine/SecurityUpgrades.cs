using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of security-upgrades.ts.</summary>
    public static class SecurityUpgrades
    {
        /// <summary>The highest level of one upgrade among the tower's security offices, 0 with none.</summary>
        public static double BestSecurityUpgrade(TowerState state, string upgrade)
        {
            double best = 0;
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type != "security") continue;
                double level = 0;
                if (unit.Upgrades != null && unit.Upgrades.TryGetValue(upgrade, out var found)) level = found;
                if (level > best) best = level;
            }
            return best;
        }
    }
}
