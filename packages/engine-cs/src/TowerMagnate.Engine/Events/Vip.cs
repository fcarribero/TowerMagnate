using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of events/vip.ts. Only `IsVipStay` so far, which population needs; the rest comes with Task 14.</summary>
    public static class Vip
    {
        /// <summary>Stars spec S-01: the VIP's stay counts 1 person instead of the suite's party of 2.</summary>
        public static bool IsVipStay(TowerState state, string unitId)
        {
            var visit = state.VipVisit;
            return visit != null && visit.UnitId == unitId && visit.PersonId != null;
        }
    }
}
