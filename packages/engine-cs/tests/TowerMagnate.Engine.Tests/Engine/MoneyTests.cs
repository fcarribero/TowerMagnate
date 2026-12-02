using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class MoneyTests
    {
        private const int StepsPerWeek = 7 * (int)Clock.StepsPerDay;
        private static readonly QueuedCommand[] None = Array.Empty<QueuedCommand>();

        private static TowerState TowerWithMoney(double money)
        {
            var tower = State.CreateTower(1);
            tower.Money = money;
            return tower;
        }

        private static CategoryTotals Totals(double income, double expense) =>
            new CategoryTotals { Income = income, Expense = expense };

        [Fact(DisplayName = "starts at $2,000,000 with every category at zero in both weeks")]
        public void StartingBalance()
        {
            var tower = State.CreateTower(1);
            Assert.Equal(Balance.StartingMoney, tower.Money);
            Assert.Equal(2_000_000, tower.Money);
            TestJson.AssertEqual(Money.EmptyWeekTotals(), tower.Ledger.CurrentWeek);
            TestJson.AssertEqual(Money.EmptyWeekTotals(), tower.Ledger.PreviousWeek);
        }

        [Fact(DisplayName = "has a ledger line for every economy spec category")]
        public void LineForEveryCategory()
        {
            Assert.Equal(
                new[] { "rent", "hotel", "condoSales", "venues", "events", "construction", "upkeep", "condoBuybacks", "films", "parking" },
                Money.EmptyWeekTotals().Keys);
        }

        [Fact(DisplayName = "adds income and records it under its category")]
        public void CreditAddsIncome()
        {
            var tower = State.CreateTower(1);
            Assert.Equal(10_000, Money.CreditMoney(tower, "rent", 10_000));
            Assert.Equal(2_010_000, tower.Money);
            TestJson.AssertEqual(Totals(10_000, 0), tower.Ledger.CurrentWeek["rent"]);
        }

        [Fact(DisplayName = "clamps income at the cap and records only what was credited")]
        public void CreditClampsAtCap()
        {
            var tower = TowerWithMoney(Balance.MoneyCap - 3_000);
            Assert.Equal(3_000, Money.CreditMoney(tower, "condoSales", 150_000));
            Assert.Equal(99_999_999, tower.Money);
            Assert.Equal(3_000, tower.Ledger.CurrentWeek["condoSales"].Income);
        }

        [Fact(DisplayName = "credits and records nothing once the balance sits at the cap")]
        public void CreditNothingAtCap()
        {
            var tower = TowerWithMoney(Balance.MoneyCap);
            Assert.Equal(0, Money.CreditMoney(tower, "hotel", 500));
            Assert.Equal(Balance.MoneyCap, tower.Money);
            Assert.Equal(0, tower.Ledger.CurrentWeek["hotel"].Income);
        }

        [Fact(DisplayName = "credits a refund in full while the balance is negative")]
        public void CreditRefundWhileNegative()
        {
            var tower = TowerWithMoney(-50_000);
            Money.CreditMoney(tower, "construction", 20_000);
            Assert.Equal(-30_000, tower.Money);
        }

        [Fact(DisplayName = "rejects negative and fractional amounts without touching the balance")]
        public void CreditRejectsBadAmounts()
        {
            var tower = State.CreateTower(1);
            Assert.Throws<ArgumentOutOfRangeException>(() => Money.CreditMoney(tower, "rent", -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Money.CreditMoney(tower, "rent", 1.5));
            Assert.Equal(Balance.StartingMoney, tower.Money);
        }

        [Fact(DisplayName = "records expenses as negative totals")]
        public void ChargeRecordsNegative()
        {
            var tower = State.CreateTower(1);
            Money.ChargeMoney(tower, "construction", 500_000);
            Assert.Equal(1_500_000, tower.Money);
            TestJson.AssertEqual(Totals(0, -500_000), tower.Ledger.CurrentWeek["construction"]);
        }

        [Fact(DisplayName = "lets upkeep take the balance below zero in full")]
        public void ChargeBelowZero()
        {
            var tower = TowerWithMoney(30_000);
            Money.ChargeMoney(tower, "upkeep", 200_000);
            Assert.Equal(-170_000, tower.Money);
            Money.ChargeMoney(tower, "upkeep", 40_000);
            Assert.Equal(-210_000, tower.Money);
            Assert.Equal(-240_000, tower.Ledger.CurrentWeek["upkeep"].Expense);
        }

        [Fact(DisplayName = "keeps income and expense apart inside a mixed-sign category")]
        public void MixedSignCategory()
        {
            var tower = State.CreateTower(1);
            Money.CreditMoney(tower, "venues", 15_000);
            Money.ChargeMoney(tower, "venues", 4_000);
            TestJson.AssertEqual(Totals(15_000, -4_000), tower.Ledger.CurrentWeek["venues"]);
        }

        [Fact(DisplayName = "blocks any construction while the balance is negative")]
        public void FundsNegative() => Assert.Equal("NEGATIVE_BALANCE", Money.ConstructionFundsError(TowerWithMoney(-1), 0));

        [Fact(DisplayName = "rejects a cost above the balance")]
        public void FundsInsufficient() =>
            Assert.Equal("INSUFFICIENT_FUNDS", Money.ConstructionFundsError(TowerWithMoney(99_999), 100_000));

        [Fact(DisplayName = "allows a cost equal to the balance, and anything at a zero balance that costs nothing")]
        public void FundsAllowed()
        {
            Assert.Null(Money.ConstructionFundsError(TowerWithMoney(100_000), 100_000));
            Assert.Null(Money.ConstructionFundsError(TowerWithMoney(0), 0));
        }

        [Fact(DisplayName = "sums income and expense rows without netting inside a category")]
        public void SummarizeSums()
        {
            var tower = State.CreateTower(1);
            Money.CreditMoney(tower, "rent", 30_000);
            Money.CreditMoney(tower, "venues", 10_000);
            Money.ChargeMoney(tower, "venues", 2_000);
            Money.ChargeMoney(tower, "upkeep", 20_000);
            TestJson.AssertEqual(
                new WeekSummary { Income = 40_000, Expense = -22_000, Result = 18_000 },
                Money.SummarizeWeek(tower.Ledger.CurrentWeek));
        }

        [Fact(DisplayName = "matches the balance change over the week")]
        public void SummarizeMatchesBalance()
        {
            var tower = State.CreateTower(1);
            Money.CreditMoney(tower, "hotel", 9_000);
            Money.ChargeMoney(tower, "films", 300_000);
            Money.CreditMoney(tower, "events", 1_000_000);
            Assert.Equal(Money.SummarizeWeek(tower.Ledger.CurrentWeek).Result, tower.Money - Balance.StartingMoney);
        }

        [Fact(DisplayName = "moves this week to the previous week, drops the old one and starts at zero")]
        public void RollMovesWeek()
        {
            var tower = State.CreateTower(1);
            Money.CreditMoney(tower, "rent", 1_000);
            Money.RollLedgerWeek(tower);
            Money.CreditMoney(tower, "rent", 2_000);
            Money.RollLedgerWeek(tower);
            Assert.Equal(2_000, tower.Ledger.PreviousWeek["rent"].Income);
            TestJson.AssertEqual(Money.EmptyWeekTotals(), tower.Ledger.CurrentWeek);
        }

        [Fact(DisplayName = "does not change the balance")]
        public void RollKeepsBalance()
        {
            var tower = State.CreateTower(1);
            Money.ChargeMoney(tower, "construction", 70_000);
            Money.RollLedgerWeek(tower);
            Assert.Equal(1_930_000, tower.Money);
        }

        /// <summary>Pays $5,000 of rent every day at 09:00, so each full week earns $35,000.</summary>
        private static readonly ScheduledHook DailyRent = new ScheduledHook(
            "test-daily-rent", HookSchedule.EveryDay(9, 0), (context, _) => Money.CreditMoney(context.State, "rent", 5_000));

        /// <summary>Charges $20,000 of upkeep every Monday at 00:00, after the roll.</summary>
        private static readonly ScheduledHook WeeklyUpkeep = new ScheduledHook(
            "test-weekly-upkeep",
            HookSchedule.EveryWeek(Calendar.Weekdays.Monday, 0, 0),
            (context, _) => Money.ChargeMoney(context.State, "upkeep", 20_000));

        private static readonly Engine MoneyEngine = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new[] { Scheduler.CreateScheduler(new[] { Money.LedgerWeekRollHook, DailyRent, WeeklyUpkeep }) }));

        [Fact(DisplayName = "after 8 days the previous week holds days 0 to 6 and this week holds Monday")]
        public void EightDays()
        {
            var state = MoneyEngine.RunDays(State.CreateTower(1), 8).State;
            Assert.Equal(35_000, state.Ledger.PreviousWeek["rent"].Income);
            Assert.Equal(0, state.Ledger.PreviousWeek["upkeep"].Expense);
            Assert.Equal(5_000, state.Ledger.CurrentWeek["rent"].Income);
            Assert.Equal(-20_000, state.Ledger.CurrentWeek["upkeep"].Expense);
            Assert.Equal(Balance.StartingMoney + 8 * 5_000 - 20_000, state.Money);
        }

        [Fact(DisplayName = "rolls exactly at Monday 00:00 and not one step before")]
        public void RollsAtMonday()
        {
            var beforeMonday = MoneyEngine.Step(State.CreateTower(1), None, StepsPerWeek - 1).State;
            Assert.Equal(35_000, beforeMonday.Ledger.CurrentWeek["rent"].Income);
            Assert.Equal(0, beforeMonday.Ledger.PreviousWeek["rent"].Income);
            var monday = MoneyEngine.Step(beforeMonday, None, 1).State;
            Assert.Equal(0, monday.Ledger.CurrentWeek["rent"].Income);
            Assert.Equal(35_000, monday.Ledger.PreviousWeek["rent"].Income);
        }

        [Fact(DisplayName = "keeps upkeep in the week it pays for")]
        public void UpkeepInItsWeek()
        {
            var state = MoneyEngine.RunDays(State.CreateTower(1), 15).State;
            Assert.Equal(-20_000, state.Ledger.PreviousWeek["upkeep"].Expense);
            Assert.Equal(35_000, state.Ledger.PreviousWeek["rent"].Income);
            Assert.Equal(-20_000, state.Ledger.CurrentWeek["upkeep"].Expense);
        }

        [Fact(DisplayName = "lets weekly upkeep drive the balance negative and keeps charging")]
        public void UpkeepDrivesNegative()
        {
            var upkeepOnly = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[] { Scheduler.CreateScheduler(new[] { Money.LedgerWeekRollHook, WeeklyUpkeep }) }));
            var firstMonday = upkeepOnly.RunDays(TowerWithMoney(10_000), 7).State;
            Assert.Equal(-10_000, firstMonday.Money);
            var secondMonday = upkeepOnly.RunDays(firstMonday, 7).State;
            Assert.Equal(-30_000, secondMonday.Money);
            Assert.Equal(-20_000, secondMonday.Ledger.PreviousWeek["upkeep"].Expense);
            Assert.Equal("NEGATIVE_BALANCE", Money.ConstructionFundsError(secondMonday, 0));
        }

        [Fact(DisplayName = "rolls every week across a 53-week span, leap year included")]
        public void YearRollover()
        {
            var state = MoneyEngine.RunDays(State.CreateTower(1), 7 * 53).State;
            Assert.Equal(35_000, state.Ledger.PreviousWeek["rent"].Income);
            Assert.Equal(0, state.Ledger.CurrentWeek["rent"].Income);
            Assert.Equal(Balance.StartingMoney + 53 * 35_000 - 53 * 20_000, state.Money);
        }

        [Fact(DisplayName = "rolls the ledger at Monday 00:00")]
        public void DefaultEngineRolls()
        {
            var tower = State.CreateTower(1);
            Money.CreditMoney(tower, "hotel", 12_000);
            var state = Step.RunDays(tower, 7).State;
            Assert.Equal(12_000, state.Ledger.PreviousWeek["hotel"].Income);
            Assert.Equal(0, state.Ledger.CurrentWeek["hotel"].Income);
        }

        [Fact(DisplayName = "does not roll during the first week")]
        public void DefaultEngineFirstWeek()
        {
            var tower = State.CreateTower(1);
            Money.CreditMoney(tower, "hotel", 12_000);
            var state = Step.RunDays(tower, 6).State;
            Assert.Equal(12_000, state.Ledger.CurrentWeek["hotel"].Income);
            Assert.Equal(6 * Clock.StepsPerDay, state.Step);
        }

        [Fact(DisplayName = "lists every category in both weeks after a roll")]
        public void DefaultEngineListsCategories()
        {
            var state = Step.RunDays(State.CreateTower(1), 7).State;
            Assert.Equal(LedgerCategories.All, state.Ledger.PreviousWeek.Keys);
        }

        private static TowerState TowerWithUnit(string type)
        {
            var tower = State.CreateTower(1);
            tower.Units.Set("u1", Units.NewUnit("u1", type, 0, 2));
            return tower;
        }

        [Fact(DisplayName = "adds money tied to a unit to its own week, income and expense apart")]
        public void UnitWeekTotals()
        {
            var tower = TowerWithUnit("fast-food");
            var context = new StepContext(tower);
            Money.PushUnitMoney(context, "u1", 5_000, "dailyPayout");
            Money.PushUnitMoney(context, "u1", -3_000, "dailyPayout");
            Money.RecordUnitMoney(tower, "u1", "films", 0);
            Assert.Equal(
                "{\"currentWeek\":{\"venues\":{\"expense\":-3000,\"income\":5000}},\"previousWeek\":{}}",
                TestJson.Canonical(tower.Units["u1"].Money));
            Assert.Equal(2, context.Events.Count);
        }

        [Fact(DisplayName = "charges each unit its own part of the weekly upkeep")]
        public void UnitUpkeep()
        {
            var tower = TowerWithUnit("fast-food");
            tower.Units["u1"].Hours = new VenueHours { Open = 11, Close = 14 };
            Upkeep.ChargeWeeklyUpkeep(tower);
            // 3 open hours a day at $250 a week each.
            var upkeep = tower.Units["u1"].Money!.CurrentWeek["upkeep"];
            Assert.Equal(0, upkeep.Income);
            Assert.Equal(-750, upkeep.Expense);
        }

        [Fact(DisplayName = "moves this week to last week on Monday and drops a unit with nothing in either")]
        public void UnitRoll()
        {
            var tower = TowerWithUnit("office");
            Money.RecordUnitMoney(tower, "u1", "rent", 10_000);
            Money.RollLedgerWeek(tower);
            Assert.Equal(
                "{\"currentWeek\":{},\"previousWeek\":{\"rent\":{\"expense\":0,\"income\":10000}}}",
                TestJson.Canonical(tower.Units["u1"].Money));
            Money.RollLedgerWeek(tower);
            Assert.Null(tower.Units["u1"].Money);
        }
    }
}
