using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class SecurityUpgradesTests
    {
        private const string NeedsEngine = "needs Task 9 to 15: police, fire guards, cameras and the shaft builder (Task 15)";

        [Fact(DisplayName = "each office brings its own 21 officers, so two offices put twice as many on duty", Skip = NeedsEngine)]
        public void EachOfficeBringsOfficers() { }

        [Fact(DisplayName = "the guards upgrade adds one officer to every shift at once, and one more is on duty", Skip = NeedsEngine)]
        public void GuardsUpgrade() { }

        [Fact(DisplayName = "cameras watch the cells around officers on patrol; without cameras nothing is watched", Skip = NeedsEngine)]
        public void Cameras() { }

        [Fact(DisplayName = "a fire system works on every fire front a minute, on top of the guards", Skip = NeedsEngine)]
        public void FireSystem() { }

        [Fact(DisplayName = "access control takes stress off condos and suites only, never below 0")]
        public void AccessControl()
        {
            var plan = TowerBuilder.PlainTowerPlan(4, 0, 199);
            plan.Units.Add(new PlannedUnit { Type = "security", Level = 2, X = 100 });
            plan.Units.Add(new PlannedUnit { Type = "fast-food", Level = 3, X = 40 });
            plan.Units.Add(new PlannedUnit { Type = "retail-shop", Level = 3, X = 70 });
            plan.Units.Add(new PlannedUnit { Type = "condo", Level = 4, X = 20 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 10, Level = 1 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 20, Level = 2 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 30, Level = 3 });
            var built = TowerBuilder.BuildTower(plan);
            var state = built.State;
            People.AddPeopleForUnit(state, built.UnitIds[0]);
            state.Money = 1_000_000_000;
            var condo = state.Units.Values.First(unit => unit.Type == "condo");
            var fastFood = state.Units.Values.First(unit => unit.Type == "fast-food");

            Assert.Equal(100, UnitEvaluation.GuardedBase(state, condo, 100));
            var upgrades = new JsRecord<double>();
            upgrades.Set("accessControl", 2);
            state.Units[built.UnitIds[0]].Upgrades = upgrades;
            Assert.Equal(100 - 2 * Balance.SecurityAccessControlScore, UnitEvaluation.GuardedBase(state, condo, 100));
            Assert.Equal(0, UnitEvaluation.GuardedBase(state, condo, 10));
            Assert.Equal(100, UnitEvaluation.GuardedBase(state, fastFood, 100));
        }

        // Supplementary: bestSecurityUpgrade reads only the units of the state.
        [Fact(DisplayName = "gives the best level of an upgrade among the security offices, 0 with none")]
        public void BestLevel()
        {
            var state = new TowerState();
            Assert.Equal(0, SecurityUpgrades.BestSecurityUpgrade(state, "cameras"));
            var first = Units.NewUnit("u1", "security", 100, 2);
            first.Upgrades = new JsRecord<double>();
            first.Upgrades.Set("cameras", 1);
            var second = Units.NewUnit("u2", "security", 120, 2);
            second.Upgrades = new JsRecord<double>();
            second.Upgrades.Set("cameras", 3);
            second.Upgrades.Set("guards", 2);
            var office = Units.NewUnit("u3", "office", 10, 2);
            office.Upgrades = new JsRecord<double>();
            office.Upgrades.Set("cameras", 9);
            state.Units.Set("u1", first);
            state.Units.Set("u2", second);
            state.Units.Set("u3", office);
            Assert.Equal(3, SecurityUpgrades.BestSecurityUpgrade(state, "cameras"));
            Assert.Equal(2, SecurityUpgrades.BestSecurityUpgrade(state, "guards"));
            Assert.Equal(0, SecurityUpgrades.BestSecurityUpgrade(state, "fireSystem"));
        }
    }
}
