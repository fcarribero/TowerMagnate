using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of rooftop.test.ts.</summary>
    public class RooftopTests
    {
        [Fact(DisplayName = "need nothing built on the level above")]
        public void NeedOpenSky()
        {
            var state = State.CreateTower(1);
            Grid.SetStructure(state.Grid, 5, 0, 60, "floor");
            Assert.True(Grid.IsOpenAbove(state.Grid, 5, 10, 25));
            Grid.SetStructure(state.Grid, 6, 20, 30, "floor");
            Assert.False(Grid.IsOpenAbove(state.Grid, 5, 10, 25));
            Assert.True(Grid.IsOpenAbove(state.Grid, 5, 31, 50));
        }

        [Fact(DisplayName = "are refused under a floor")]
        public void RefusedUnderAFloor()
        {
            var state = State.CreateTower(1);
            state.Stars = 4;
            Grid.SetStructure(state.Grid, 4, 0, 60, "floor");
            Grid.SetStructure(state.Grid, 5, 0, 60, "floor");
            Grid.SetStructure(state.Grid, 6, 0, 60, "floor");
            var command = new BuildUnitCommand { UnitType = "terrace", X = 10, Level = 5 };
            var outcome = BuildUnit.Handle(new CommandContext(state), command);
            Assert.False(outcome.Ok);
            Assert.Equal("ROOFTOP_ONLY", outcome.Error);
        }

        [Fact(DisplayName = "a viewpoint earns by population and a helipad adds reputation at 20:00")]
        public void ViewpointAndHelipad()
        {
            Assert.Equal(2_000, Rooftop.ViewpointIncome(1_000));
            Assert.Equal(20_000, Rooftop.ViewpointIncome(50_000));
            var state = State.CreateTower(1);
            state.Units = new JsRecord<Unit>();
            state.Units.Set("u1", Units.NewUnit("u1", "helipad", 10, 30));
            state.Units.Set("u2", Units.NewUnit("u2", "viewpoint", 40, 30));
            var context = new StepContext(state);
            Rooftop.RooftopHook.Run(context, new HookOccurrence(0, 0, 0));
            Assert.Equal(51, Reputation.ReputationOf(state, "hotel"));
            Assert.Equal(51, Reputation.ReputationOf(state, "business"));
        }
    }
}
