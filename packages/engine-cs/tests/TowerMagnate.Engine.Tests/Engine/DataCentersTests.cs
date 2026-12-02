using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of data-centers.test.ts.</summary>
    public class DataCentersTests
    {
        [Fact(DisplayName = "a data center earns its daily income at 00:00")]
        public void EarnsDailyIncome()
        {
            var state = State.CreateTower(1);
            state.Units = new JsRecord<Unit>();
            state.Units.Set("u1", Units.NewUnit("u1", "data-center", 10, -2));
            state.Units.Set("u2", Units.NewUnit("u2", "data-center", 50, -2));
            var money = state.Money;
            var context = new StepContext(state);
            DataCenters.DataCenterHook.Run(context, new HookOccurrence(8640, 1, 1));
            Assert.Equal(money + 50_000, state.Money);
            Assert.Equal(2, context.Events.Count(engineEvent => engineEvent.Type == "unitMoney"));
        }

        [Fact(DisplayName = "a spa lifts suites, a daycare condos and a coworking offices")]
        public void ServiceSynergies()
        {
            var state = State.CreateTower(1);
            var suite = Units.NewUnit("u1", "suite", 100, 10);
            var condo = Units.NewUnit("u2", "condo", 100, 20);
            var office = Units.NewUnit("u3", "office", 100, 30);
            state.Units = new JsRecord<Unit>();
            state.Units.Set("u1", suite);
            state.Units.Set("u2", condo);
            state.Units.Set("u3", office);
            state.Units.Set("u4", Units.NewUnit("u4", "spa", 115, 10));
            state.Units.Set("u5", Units.NewUnit("u5", "daycare", 140, 22));
            state.Units.Set("u6", Units.NewUnit("u6", "coworking", 115, 31));
            Assert.Equal(new List<string> { "spa" }, Synergies.SynergySources(state, suite));
            Assert.Equal(new List<string> { "daycare" }, Synergies.SynergySources(state, condo));
            Assert.Equal(new List<string> { "coworking" }, Synergies.SynergySources(state, office));
        }
    }
}
