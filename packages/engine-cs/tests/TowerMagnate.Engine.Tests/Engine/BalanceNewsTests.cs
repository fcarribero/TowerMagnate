using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of balance-news.test.ts. The C# step changes its input in place, so a test that steps the
    /// same state twice steps a clone the second time, where TS spreads the state into a new object.
    /// </summary>
    public class BalanceNewsTests
    {
        private const double Ransom = 150;
        private const int GapSteps = 360;

        private static readonly Engine RansomEngine = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>
            {
                ["answerEvent"] = (context, command) =>
                {
                    Money.ChargeMoney(context.State, "events", Ransom);
                    return CommandOutcome.Accepted(Ransom, 0, new List<EngineEvent>());
                },
            },
            new SimulationSystem[0]));

        private static QueuedCommand RansomCommand(string id) =>
            new QueuedCommand { Id = id, Command = new AnswerEventCommand { EventId = "e1", Choice = "pay" } };

        private static List<NewsEvent> BalanceNews(IEnumerable<EngineEvent> events) =>
            events.OfType<NewsEvent>().Where(news => news.Key == "news.balanceNegative").ToList();

        private static TowerState WithMoney(TowerState state, double money)
        {
            var copy = state.Clone();
            copy.Money = money;
            return copy;
        }

        [Fact(DisplayName = "reports the first entry that takes the balance below zero and no later one")]
        public void ReportsFirstEntry()
        {
            var tower = WithMoney(State.CreateTower(5), 100);
            var first = RansomEngine.Step(tower, new[] { RansomCommand("c1") }, 1);
            Assert.Equal(-50, first.State.Money);
            Assert.Single(BalanceNews(first.Events));
            var second = RansomEngine.Step(first.State, new[] { RansomCommand("c2") }, 10);
            Assert.Equal(-200, second.State.Money);
            Assert.Empty(BalanceNews(second.Events));
        }

        [Fact(DisplayName = "reports again when the balance recovers and goes negative after 360 steps")]
        public void ReportsAgainAfterGap()
        {
            var first = RansomEngine.Step(WithMoney(State.CreateTower(5), 100), new[] { RansomCommand("c1") }, 1);
            var recovered = WithMoney(first.State, 100);
            var early = RansomEngine.Step(recovered.Clone(), new[] { RansomCommand("c2") }, 1);
            Assert.Empty(BalanceNews(early.Events));
            var idle = RansomEngine.Step(recovered, new QueuedCommand[0], GapSteps);
            var again = RansomEngine.Step(WithMoney(idle.State, 100), new[] { RansomCommand("c3") }, 1);
            Assert.Single(BalanceNews(again.Events));
        }

        [Fact(DisplayName = "gives the same log after a save and restore between two events")]
        public void SameLogAfterRestore()
        {
            var first = RansomEngine.Step(WithMoney(State.CreateTower(5), 100), new[] { RansomCommand("c1") }, 1);
            var restored = Serialization.DeserializeState(Serialization.SerializeState(first.State));
            StepResult Next(TowerState state) =>
                RansomEngine.Step(WithMoney(state, 100), new[] { RansomCommand("c2") }, GapSteps + 1);
            var live = Next(first.State);
            var reloaded = Next(restored);
            Assert.Equal(
                JsonConvert.SerializeObject(live.Events, Serialization.Settings),
                JsonConvert.SerializeObject(reloaded.Events, Serialization.Settings));
            Assert.Equal(Hash.HashState(live.State), Hash.HashState(reloaded.State));
        }
    }
}
