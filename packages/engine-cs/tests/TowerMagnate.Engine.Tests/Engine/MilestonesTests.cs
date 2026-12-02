using System.Collections.Generic;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class MilestonesTests
    {
        private static void WithOffices(TowerState state, int count)
        {
            for (var n = 1; n <= count; n++)
            {
                state.Units.Set("u" + n, Units.NewUnit("u" + n, "office", n * 10, 2));
            }
        }

        private static List<EngineEvent> RunMinute(TowerState state)
        {
            state.Step = 6;
            var context = new StepContext(state);
            Milestones.MilestoneSystem(context);
            return context.Events;
        }

        [Fact(DisplayName = "reach a tier when built units meet a threshold and say so once")]
        public void ReachATier()
        {
            var state = State.CreateTower(1);
            WithOffices(state, 9);
            Assert.Empty(RunMinute(state));
            Assert.Null(state.Progress);

            WithOffices(state, 10);
            var events = RunMinute(state);
            Assert.Equal(1, state.Progress!.Milestones["office"]);
            var news = Assert.IsType<NewsEvent>(Assert.Single(events));
            Assert.Equal("news", news.Type);
            Assert.Equal("news.milestoneOffice", news.Key);
            Assert.Equal(10, news.Params.N);
            Assert.Equal(5, news.Params.M);
            Assert.Empty(RunMinute(state));
        }

        [Fact(DisplayName = "keep the tier after demolition and raise the family income")]
        public void KeepTheTier()
        {
            var state = State.CreateTower(1);
            WithOffices(state, 25);
            RunMinute(state);
            Assert.Equal(2, state.Progress!.Milestones["office"]);
            state.Units = new JsRecord<Unit>();
            RunMinute(state);
            Assert.Equal(2, state.Progress!.Milestones["office"]);
            Assert.Equal(11_000, Milestones.WithMilestoneBonus(state, "office", 10_000));
            Assert.Equal(10_000, Milestones.WithMilestoneBonus(state, "retail-shop", 10_000));
            Assert.Equal(-500, Milestones.WithMilestoneBonus(state, "office", -500));
        }

        [Fact(DisplayName = "only check on whole game minutes")]
        public void OnlyWholeMinutes()
        {
            var state = State.CreateTower(1);
            WithOffices(state, 10);
            state.Step = 7;
            Milestones.MilestoneSystem(new StepContext(state));
            Assert.Null(state.Progress);
        }
    }
}
