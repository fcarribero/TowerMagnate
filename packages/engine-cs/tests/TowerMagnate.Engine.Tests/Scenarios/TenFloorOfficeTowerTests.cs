using System.Linq;
using Xunit;

namespace TowerMagnate.Engine.Tests.Scenarios
{
    /// <summary>Port of scenarios/ten-floor-office-tower.test.ts.</summary>
    [Trait("Category", "Slow")]
    public class TenFloorOfficeTowerTests
    {
        /// <summary>The tower engine without events, so no bomb threat can destroy part of the tower.</summary>
        private static readonly Engine EngineWithoutEvents = Step.CreateEngine(new EngineRules(
            Commands.TowerCommandHandlers,
            Step.TowerSystems.Where(system => !ReferenceEquals(system, TowerMagnate.Engine.Events.EventsPhase)).ToArray()));

        [Fact(DisplayName = "runs a game week and keeps the tower it started with")]
        public void RunsAWeek()
        {
            var tower = TowerBuilder.BuildTower(TenFloorOfficeTower.TenFloorOfficeTowerPlan()).State;
            var run = Scenario.RunScenario(new ScenarioSetup { Tower = tower, Days = 7, Engine = EngineWithoutEvents });

            var summary = Summary.SummarizeTower(run.State);
            Assert.Equal(7, summary.Day);
            Assert.Equal(new double[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, summary.BuiltLevels);
            Assert.Equal(90, summary.UnitIds.Count);
            Assert.Equal(new[] { "s91" }, summary.ShaftIds);
            Assert.Empty(run.Results);
        }

        [Fact(DisplayName = "gives the same state for the same tower and seed")]
        public void SameState()
        {
            var first = Scenario.RunScenario(new ScenarioSetup { Tower = TowerBuilder.BuildTower(TenFloorOfficeTower.TenFloorOfficeTowerPlan()).State, Days = 2 });
            var second = Scenario.RunScenario(new ScenarioSetup { Tower = TowerBuilder.BuildTower(TenFloorOfficeTower.TenFloorOfficeTowerPlan()).State, Days = 2 });
            Assert.Equal(Hash.HashState(first.State), Hash.HashState(second.State));
        }
    }
}
