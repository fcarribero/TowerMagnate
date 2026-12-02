using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    internal sealed class VenueTowerOptions
    {
        public bool Station { get; set; }
        public bool SecondElevator { get; set; }
    }

    /// <summary>
    /// Port of the tower and systems of testing/customer-day.ts. The timings (`customerStepMillis`,
    /// `subwayStepMillis`) belong to the benchmarks (Task 17).
    /// </summary>
    internal static class CustomerDay
    {
        /// <summary>Budget for what outside customers add to one simulation step, in milliseconds.</summary>
        public const double MaxCustomerStepMs = 0.1;
        /// <summary>Budget for what the subway entrance adds to one step of the customer day, in milliseconds.</summary>
        public const double MaxSubwayStepMs = 0.05;

        private static readonly (string Type, double X)[] FloorLayout =
        {
            ("fast-food", 104),
            ("restaurant", 120),
            ("retail-shop", 144),
            ("retail-shop", 156),
            ("retail-shop", 168),
            ("retail-shop", 180),
        };

        private const double StationX = 110;

        private static void LetAllShops(TowerState state)
        {
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type == "retail-shop")
                {
                    unit.Lease = new Lease { AnchorStep = 0, NextDueStep = 30 * Clock.StepsPerDay, WeekVisits = 0, Rent = 10_000 };
                }
            }
        }

        /// <summary>
        /// Ten floors with a fast food, a restaurant and four let shops on each of levels 2..10. With a
        /// station, the basements down to -9 have floors and a shuttle elevator runs from -7 to the lobby.
        /// </summary>
        public static TowerState VenueTower(VenueTowerOptions? options = null)
        {
            options ??= new VenueTowerOptions();
            var plan = TowerBuilder.PlainTowerPlan(10, 100, 199);
            for (double level = 2; level <= 10; level++)
            {
                foreach (var venue in FloorLayout) plan.Units.Add(new PlannedUnit { Type = venue.Type, X = venue.X, Level = level });
            }
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 100, Bottom = 1, Top = 10 });
            if (options.SecondElevator) plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 194, Bottom = 1, Top = 10 });
            if (options.Station)
            {
                plan.Floors.Add(new PlannedFloors { From = -9, To = -1, X0 = 100, X1 = 199 });
                plan.Units.Add(new PlannedUnit { Type = "subway-station", X = StationX, Level = -9 });
                plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 150, Bottom = -7, Top = 1 });
            }
            var state = TowerBuilder.BuildTower(plan).State;
            LetAllShops(state);
            return state;
        }

        /// <summary>The customer systems in the order the tower engine runs them: treks end before customers act.</summary>
        public static List<SimulationSystem> CustomerSystems()
        {
            var customers = Customers.CreateCustomers();
            return new List<SimulationSystem>
            {
                Scheduler.CreateScheduler(new[] { customers.PlanHook, customers.NightHook }),
                Trek.CreateTrekSystem(),
                customers.System,
                Elevators.CreateElevatorSystem(),
            };
        }
    }
}
