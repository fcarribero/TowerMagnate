using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of rooftop.ts.</summary>
    public static class Rooftop
    {
        private static List<Unit> UnitsOf(TowerState state, string type)
        {
            var units = state.Units.Values.Where(unit => unit.Type == type).ToList();
            JsArray.StableSort(units, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            return units;
        }

        /// <summary>What a viewpoint earns in a day for a tower of `population`.</summary>
        public static double ViewpointIncome(double population) =>
            JsMath.Min(Balance.ViewpointMaxDaily, population * Balance.ViewpointPerPerson);

        /// <summary>
        /// At 20:00 each viewpoint earns from the day's visitors, more with a larger population. A helipad
        /// brings guests and executives by air: every day it adds hotel and business reputation.
        /// </summary>
        public static readonly ScheduledHook RooftopHook = new ScheduledHook(
            "rooftop",
            HookSchedule.EveryDay(20, 0),
            (context, _) =>
            {
                var state = context.State;
                var viewpoints = UnitsOf(state, "viewpoint");
                if (viewpoints.Count > 0)
                {
                    var income = ViewpointIncome(Population.PopulationOf(state).Total);
                    foreach (var unit in viewpoints)
                    {
                        var paid = income > 0 ? Money.CreditMoney(state, "venues", income) : 0;
                        Money.PushUnitMoney(context, unit.Id, paid, "dailyPayout");
                    }
                }
                if (UnitsOf(state, "helipad").Count > 0)
                {
                    Reputation.AddReputation(state, "hotel", Balance.HelipadDailyReputation);
                    Reputation.AddReputation(state, "business", Balance.HelipadDailyReputation);
                }
            });
    }
}
