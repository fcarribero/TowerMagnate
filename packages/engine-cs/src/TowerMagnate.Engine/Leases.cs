using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of leases.ts. PARTIAL: only `RecordShopVisit`, which venues.ts calls (Task 12); the lease
    /// system, the lease window and moving tenants in come with Task 13.
    /// </summary>
    public static class Leases
    {
        /// <summary>A counted visit to a let shop adds to its week's visits, for the early-leave check (E-15).</summary>
        public static void RecordShopVisit(TowerState state, Unit unit)
        {
            if (unit.Type != "retail-shop" || unit.Lease == null) return;
            StepCopy.WritableUnit(state, unit);
            unit.Lease.WeekVisits += 1;
        }
    }
}
