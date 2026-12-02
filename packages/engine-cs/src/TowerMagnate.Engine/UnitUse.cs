using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of unit-use.ts, as far as heat needs it. The two checks that read the routines of other
    /// people (`isOutsideTower`, `isAsleep`) and the opening hours of a venue (`isVenueOpenNow`) belong
    /// to modules of Tasks 10, 12 and 13; where one of them is needed this throws, so the gap shows up
    /// as a failure and not as a wrong number. Task 10 completes this file.
    /// </summary>
    public static class UnitUse
    {
        /// <summary>Sold condos and occupied hotel rooms by unit number: the homes that can be in use.</summary>
        private static Dictionary<double, Unit> LivedInHomes(TowerState state)
        {
            var homes = new Dictionary<double, Unit>();
            foreach (var unit in state.Units.Values)
            {
                var lived = unit.Type == "condo" ? unit.Sale != null : unit.Hotel?.State == "occupied";
                if (lived) homes[Units.UnitNumber(unit.Id)] = unit;
            }
            return homes;
        }

        private static bool IsInside(Unit unit, double level, double column) =>
            level == unit.Level && column >= unit.X && column < unit.X + Balance.UnitCatalog[unit.Type].Width;

        // The TS `isOnTrek` (trek.ts, Task 10): the trek phase is not idle (idle is 0).
        private static bool IsOnTrek(PersonPool pool, int slot) => pool.Trek[slot] != 0;

        /// <summary>
        /// Unit numbers of the homes with at least one of their own people awake inside them, standing
        /// still in the tower. A condo or hotel room is only in use then: asleep or away, a home is quiet.
        /// </summary>
        public static HashSet<double> HomesInUse(TowerState state)
        {
            var inUse = new HashSet<double>();
            var lived = LivedInHomes(state);
            if (lived.Count == 0) return inUse;
            var pool = state.People;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var home = pool.HomeUnit[slot];
                if (!lived.TryGetValue(home, out var unit) || inUse.Contains(home)) continue;
                if (!IsInside(unit, pool.Level[slot], pool.Column[slot])) continue;
                if (IsOnTrek(pool, slot)) continue;
                throw new NotImplementedException("unit-use needs outside-tower isOutsideTower and isAsleep (Task 10)");
            }
            return inUse;
        }

        /// <summary>
        /// Whether the unit is in use this minute: open to customers, worked in, or a home with someone of
        /// it awake inside (`homes`, from HomesInUse; worked out when left out).
        /// </summary>
        public static bool IsUnitInUse(TowerState state, Unit unit, HashSet<double>? homes = null)
        {
            switch (unit.Type)
            {
                case "fast-food":
                case "restaurant":
                case "retail-shop":
                case "cinema":
                case "party-hall":
                    throw new NotImplementedException("unit-use needs customers isVenueOpenNow (Task 12)");
                case "office":
                    {
                        if (unit.Lease == null) return false;
                        var hour = Math.Floor((state.Step % Clock.StepsPerDay) / Calendar.StepsPerHour);
                        return hour >= 8 && hour < 18;
                    }
                case "condo":
                    return unit.Sale != null && (homes ?? HomesInUse(state)).Contains(Units.UnitNumber(unit.Id));
                case "single-room":
                case "double-room":
                case "suite":
                    return unit.Hotel?.State == "occupied" && (homes ?? HomesInUse(state)).Contains(Units.UnitNumber(unit.Id));
                default:
                    return false;
            }
        }
    }
}
