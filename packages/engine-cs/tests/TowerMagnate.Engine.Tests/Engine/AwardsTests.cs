using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of awards.test.ts.</summary>
    public class AwardsTests
    {
        /// <summary>Day 31 is 1 February of year 1.</summary>
        private const double FebruaryFirst = 31;

        private static List<EngineEvent> RunMidnight(TowerState state, double day)
        {
            state.Step = day * Clock.StepsPerDay;
            var context = new StepContext(state);
            Awards.AwardsHook.Run(context, new HookOccurrence(state.Step, day, 0));
            return context.Events;
        }

        private static List<string> NewsKeys(IEnumerable<EngineEvent> events) =>
            events.OfType<NewsEvent>().Select(news => news.Key).ToList();

        [Fact(DisplayName = "start a month on the first 00:00 and hold no ceremony then")]
        public void StartAMonth()
        {
            var state = State.CreateTower(1);
            Assert.Empty(RunMidnight(state, 5));
            Assert.Equal(0, state.Progress!.Month!.StartPopulation);
            Assert.Equal(0, state.Progress.Month.Net);
        }

        [Fact(DisplayName = "add each day result to the month")]
        public void AddEachDay()
        {
            var state = State.CreateTower(1);
            RunMidnight(state, 5);
            state.Ledger.Yesterday = new CategoryTotals { Income = 10_000, Expense = -3_000 };
            RunMidnight(state, 6);
            Assert.Equal(7_000, state.Progress!.Month!.Net);
        }

        [Fact(DisplayName = "hand out the awards the month earned on the first and start a new month")]
        public void HandOutAwards()
        {
            var state = State.CreateTower(1);
            RunMidnight(state, 5);
            Reputation.AddReputation(state, "hotel", 25);
            state.Ledger.Yesterday = new CategoryTotals { Income = 1_000, Expense = 0 };
            var money = state.Money;
            var events = RunMidnight(state, FebruaryFirst);
            var last = state.Progress!.LastAwards!;
            Assert.Equal(1, last.Year);
            Assert.Equal(1, last.Month);
            Assert.Equal(new List<string> { "hotel", "profit" }, last.Won);
            Assert.Equal(2, state.Progress.AwardsWon);
            Assert.Equal(money + 2 * 30_000, state.Money);
            Assert.Equal(78, Reputation.ReputationOf(state, "hotel"));
            Assert.Equal(new List<string> { "news.awardsWon" }, NewsKeys(events));
            Assert.Equal(0, state.Progress.Month!.StartPopulation);
            Assert.Equal(0, state.Progress.Month.Net);
        }

        [Fact(DisplayName = "say so when nothing was won")]
        public void NothingWon()
        {
            var state = State.CreateTower(1);
            RunMidnight(state, 5);
            Assert.Equal(new List<string> { "news.awardsNone" }, NewsKeys(RunMidnight(state, FebruaryFirst)));
        }

        [Fact(DisplayName = "give the growth award for 10% and 100 more people")]
        public void GrowthAward()
        {
            var state = State.CreateTower(1);
            state.Progress = new ProgressState { Month = new MonthRecord { StartPopulation = 1000, Net = 0 } };
            Assert.Empty(Awards.MonthAwards(state, 1099));
            Assert.Equal(new List<string> { "growth" }, Awards.MonthAwards(state, 1100));
        }
    }
}
