using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of morning-report.test.ts.</summary>
    public class MorningReportTests
    {
        private const double Seven = 7 * 360;

        private static StepContext ContextAt(TowerState state, double step)
        {
            state.Step = step;
            return new StepContext(state);
        }

        private static List<string> NewsKeys(IEnumerable<EngineEvent> events) =>
            events.OfType<NewsEvent>().Select(news => news.Key).ToList();

        [Fact(DisplayName = "add up money of every category and roll at 00:00")]
        public void DayTotals()
        {
            var state = State.CreateTower(1);
            Money.CreditMoney(state, "rent", 10_000);
            Money.ChargeMoney(state, "upkeep", 4_000);
            Assert.Equal(10_000, state.Ledger.Today!.Income);
            Assert.Equal(-4_000, state.Ledger.Today.Expense);
            Money.LedgerDayRollHook.Run(ContextAt(state, Clock.StepsPerDay), new HookOccurrence(Clock.StepsPerDay, 1, 1));
            Assert.Equal(10_000, state.Ledger.Yesterday!.Income);
            Assert.Equal(-4_000, state.Ledger.Yesterday.Expense);
            Assert.Equal(0, state.Ledger.Today!.Income);
            Assert.Equal(0, state.Ledger.Today.Expense);
        }

        [Fact(DisplayName = "sums yesterday and counts taken and poor units")]
        public void SumsYesterday()
        {
            var state = State.CreateTower(1);
            state.Ledger.Yesterday = new CategoryTotals { Income = 30_000, Expense = -5_000 };
            var leased = Units.NewUnit("u1", "office", 10, 2);
            leased.Lease = new Lease { AnchorStep = 0, NextDueStep = 1, WeekVisits = 0, Rent = 10_000 };
            leased.Evaluation = "poor";
            state.Units = new JsRecord<Unit>();
            state.Units.Set("u1", leased);
            state.Units.Set("u2", Units.NewUnit("u2", "office", 20, 2));
            var report = MorningReport.MorningReportOf(state);
            Assert.Equal(25_000, report.Net);
            Assert.Equal(50, report.OccupancyPercent);
            Assert.Equal(2, report.RentableUnits);
            Assert.Equal(1, report.PoorUnits);
        }

        [Fact(DisplayName = "goes out at 07:00 with the poor-units tip first")]
        public void PoorUnitsTipFirst()
        {
            var state = State.CreateTower(1);
            state.Ledger.Yesterday = new CategoryTotals { Income = 0, Expense = -100 };
            var poor = Units.NewUnit("u1", "office", 10, 2);
            poor.Evaluation = "poor";
            state.Units = new JsRecord<Unit>();
            state.Units.Set("u1", poor);
            var context = ContextAt(state, Clock.StepsPerDay + Seven);
            MorningReport.MorningReportHook.Run(context, new HookOccurrence(state.Step, 1, 1));
            Assert.Equal(new List<string> { "news.morningReport", "news.reportPoorUnits" }, NewsKeys(context.Events));
        }

        [Fact(DisplayName = "suggests lower prices when most rentable units are empty, and says nothing on day one")]
        public void SuggestsLowerPrices()
        {
            var state = State.CreateTower(1);
            state.Units = new JsRecord<Unit>();
            foreach (var n in new[] { 1, 2, 3, 4 })
                state.Units.Set($"u{n}", Units.NewUnit($"u{n}", "office", n * 10, 2));
            var first = ContextAt(state, Seven);
            MorningReport.MorningReportHook.Run(first, new HookOccurrence(state.Step, 0, 0));
            Assert.Empty(first.Events);

            state.Ledger.Yesterday = new CategoryTotals { Income = 0, Expense = 0 };
            var second = ContextAt(state, Clock.StepsPerDay + Seven);
            MorningReport.MorningReportHook.Run(second, new HookOccurrence(state.Step, 1, 1));
            Assert.Equal(new List<string> { "news.morningReport", "news.reportVacant" }, NewsKeys(second.Events));
        }
    }
}
