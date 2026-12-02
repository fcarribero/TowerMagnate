using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Ports of testing/hundred-floor-tower.ts (`addFlight`, `hundredFloorTower`) and of `fullSiteTower`
    /// from commands/shaft-test-helpers.ts.
    /// </summary>
    internal static class RoutingTowers
    {
        /// <summary>A flight added to the transports only, without grid cells, as the TS helper does.</summary>
        public static string AddFlight(TowerState state, string type, double x, double level)
        {
            var id = "t" + JsNumber.ToJsString(state.NextId);
            state.NextId += 1;
            state.Transports.Set(id, new Transport { Id = id, Type = type, X = x, Level = level, Paid = 0, PlacedAtStep = state.Step });
            return id;
        }

        public static TowerState HundredFloorTower()
        {
            var shafts = new List<PlannedShaft>();
            for (var index = 0; index < 12; index++)
            {
                var type = index < 8 ? "standard" : index < 10 ? "service" : "express";
                double bottom = type == "express" ? 1 : 2 + index;
                shafts.Add(new PlannedShaft { Type = type, X = 10 + index * 30, Bottom = bottom, Top = type == "express" ? 90 : bottom + 28 });
            }
            var plan = TowerBuilder.PlainTowerPlan(100, 0, 374);
            plan.Shafts = shafts;
            var state = TowerBuilder.BuildTower(plan).State;
            for (double level = 2; level < 100; level += 3) AddFlight(state, "stairs", 4, level);
            return state;
        }

        /// <summary>Lobby across the whole site, floors 2 to 101 and basements S1 to S9 under it.</summary>
        public static TowerState FullSiteTower(params PlannedShaft[] shafts)
        {
            var plan = TowerBuilder.PlainTowerPlan(100, 0, 374);
            plan.Floors.Add(new PlannedFloors { From = 101, To = 101, X0 = 0, X1 = 374 });
            plan.Floors.Add(new PlannedFloors { From = -9, To = -1, X0 = 0, X1 = 374 });
            plan.Shafts = new List<PlannedShaft>(shafts);
            var state = TowerBuilder.BuildTower(plan).State;
            state.Money = 10_000_000;
            return state;
        }
    }
}
