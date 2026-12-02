using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of data-centers.ts.</summary>
    public static class DataCenters
    {
        /// <summary>
        /// Every day at 00:00 each data center earns its daily income for the day that ended. A data
        /// center needs nobody to come in, so it pays even in a tower with poor transport; its weekly
        /// upkeep is high to match.
        /// </summary>
        public static readonly ScheduledHook DataCenterHook = new ScheduledHook(
            "data-centers",
            HookSchedule.EveryDay(0, 0),
            (context, _) =>
            {
                var state = context.State;
                var centers = state.Units.Values.Where(unit => unit.Type == "data-center").ToList();
                JsArray.StableSort(centers, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
                foreach (var unit in centers)
                {
                    var paid = Money.CreditMoney(state, "venues", Balance.DataCenterDailyIncome);
                    Money.PushUnitMoney(context, unit.Id, paid, "dailyPayout");
                }
            });
    }
}
