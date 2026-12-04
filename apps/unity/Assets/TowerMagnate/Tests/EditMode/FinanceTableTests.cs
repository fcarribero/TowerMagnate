using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// FinanceTable, a port of the web's financeTable.test.ts. weekColumn's cases read a unit's
    /// weeks by finance reason (UnitFinances), as the web's do; the tower's own weeks come by
    /// ledger category in the FinanceBlock, so its cases set categories instead of reasons.
    /// </summary>
    public sealed class FinanceTableTests
    {
        static FinanceWeekView Week(Dictionary<string, double> income, Dictionary<string, double> expenses)
        {
            var week = new FinanceWeekView();
            foreach (var entry in income) week.Income[entry.Key] = entry.Value;
            foreach (var entry in expenses) week.Expenses[entry.Key] = entry.Value;
            return week;
        }

        static FinanceRow Row(IReadOnlyList<FinanceRow> rows, string id) => rows.Single(row => row.Id == id);

        // ---- weekColumn ----

        [Test]
        public void NetsAMixedCategoryInItsRowAndSplitsItInTheTotals()
        {
            var column = FinanceTable.Column(Week(
                new Dictionary<string, double> { ["refund"] = 10_000, ["rent"] = 5_000 },
                new Dictionary<string, double> { ["construction"] = -4_000, ["upkeep"] = -1_000 }));
            Assert.AreEqual(6_000, column.NetOf("construction"));
            Assert.AreEqual(15_000, column.TotalIncome);
            Assert.AreEqual(-5_000, column.TotalExpenses);
            Assert.AreEqual(10_000, column.Result);
        }

        [Test]
        public void GroupsTheEventReasonsInOneRow()
        {
            var column = FinanceTable.Column(Week(
                new Dictionary<string, double> { ["treasure"] = 3_000 },
                new Dictionary<string, double> { ["ransom"] = -1_500 }));
            Assert.AreEqual(1_500, column.NetOf("events"));
        }

        [Test]
        public void TheTowerWeekGroupsEventIncomeAndExpensesInOneRow()
        {
            var block = new FinanceBlock();
            block.This.Income["events"] = 3_000;
            block.This.Expense["events"] = -1_500;
            Assert.AreEqual(1_500, Row(FinanceTable.Rows(block), "events").This);
        }

        [Test]
        public void IsAllZerosWithoutAPreviousWeek()
        {
            var column = FinanceTable.Column((FinanceWeekView?)null);
            Assert.AreEqual(0, column.Result);
            Assert.IsTrue(column.Net.All(amount => amount == 0));
        }

        [Test]
        public void EveryReasonTheInspectionWritesReadsBackToItsCategory()
        {
            foreach (var category in LedgerCategories.All)
            {
                var reasons = FinanceTable.ReasonOfCategory[category];
                Assert.AreEqual(category, FinanceTable.CategoryOfReason(reasons.Income), category + " income");
                Assert.AreEqual(category, FinanceTable.CategoryOfReason(reasons.Expense), category + " expense");
            }
        }

        // ---- financeTable ----

        [Test]
        public void ListsTheCategoriesInWindowOrder()
        {
            var rows = FinanceTable.Rows(new FinanceBlock());
            Assert.AreEqual("rent", rows[0].Id);
            Assert.AreEqual("films", rows[8].Id);
            Assert.AreEqual("parking", rows[9].Id);
            CollectionAssert.AreEqual(
                new[] { FinanceTable.TotalIncomeId, FinanceTable.TotalExpensesId, FinanceTable.ResultId },
                rows.Skip(LedgerCategories.All.Length).Select(row => row.Id));
            Assert.AreEqual("window.finance.category.rent", rows[0].LabelKey);
            Assert.IsTrue(rows.Last().Result);
            Assert.IsTrue(rows.Skip(LedgerCategories.All.Length).All(row => row.Total));
            Assert.IsFalse(rows.Take(LedgerCategories.All.Length).Any(row => row.Total));
        }

        [Test]
        public void TheTowerTableNetsEachCategoryAndSplitsTheTotals()
        {
            var block = new FinanceBlock { HasLast = true };
            block.This.Income["construction"] = 10_000;
            block.This.Expense["construction"] = -4_000;
            block.This.Income["rent"] = 5_000;
            block.This.Expense["upkeep"] = -1_000;
            block.Last.Expense["films"] = -300_000;
            var rows = FinanceTable.Rows(block);
            Assert.AreEqual(6_000, Row(rows, "construction").This);
            Assert.AreEqual(15_000, Row(rows, FinanceTable.TotalIncomeId).This);
            Assert.AreEqual(-5_000, Row(rows, FinanceTable.TotalExpensesId).This);
            Assert.AreEqual(10_000, Row(rows, FinanceTable.ResultId).This);
            Assert.AreEqual(-300_000, Row(rows, "films").Last);
            Assert.AreEqual(-300_000, Row(rows, FinanceTable.ResultId).Last);
        }

        [Test]
        public void EveryLabelKeyIsInTheStringTable()
        {
            foreach (var row in FinanceTable.Rows(new FinanceBlock()))
            {
                Assert.IsTrue(StringTableTests.Table.Has(row.LabelKey), row.LabelKey);
            }
        }

        // ---- unitFinanceTable ----

        [Test]
        public void ShowsItsUsualCategoriesAndAnyOtherItMovedMoneyInInWindowOrder()
        {
            var finances = new UnitFinances { HasLastWeek = true };
            finances.ThisWeek.Income["dailyPayout"] = 5_000;
            finances.ThisWeek.Expenses["upkeep"] = -750;
            finances.LastWeek.Expenses["film"] = -300_000;
            var rows = FinanceTable.UnitRows(finances, new[] { "venues" });
            CollectionAssert.AreEqual(new[] { "venues", "upkeep", "films" }, rows.Take(rows.Count - 3).Select(row => row.Id));
            Assert.AreEqual(4_250, Row(rows, FinanceTable.ResultId).This);
            Assert.AreEqual(-300_000, Row(rows, FinanceTable.TotalExpensesId).Last);
        }

        [Test]
        public void ShowsItsUsualCategoriesBeforeTheUnitHasMovedAnyMoney()
        {
            var rows = FinanceTable.UnitRows(new UnitFinances(), new[] { "rent" });
            CollectionAssert.AreEqual(new[] { "rent" }, rows.Take(rows.Count - 3).Select(row => row.Id));
        }

        [Test]
        public void AVenueOfEveryUnitShowsItsOwnWeek()
        {
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-every-unit.json")));
            var view = new UnitInspection();
            Assert.IsTrue(InspectionBuilders.FillUnit(state, "u21", view), "u21 is in every-unit");
            Assert.AreEqual("cinema", view.Type);
            Assert.IsTrue(view.HasFinances);
            var rows = FinanceTable.UnitRows(view.Finances, UnitWindowModel.FinanceCategoriesOf(view.Type));
            var ids = rows.Select(row => row.Id).ToList();
            CollectionAssert.IsSubsetOf(new[] { "venues", "upkeep", "films" }, ids);
            var expected = view.Finances.ThisWeek.Income.Values.Sum() + view.Finances.ThisWeek.Expenses.Values.Sum();
            Assert.AreEqual(expected, Row(rows, FinanceTable.ResultId).This);
        }

        // ---- the loan buttons ----

        [Test]
        public void TheLoanButtonsFollowTheEngine()
        {
            var none = FinanceTable.Loan(1_000_000, 0, 1_000_000);
            Assert.AreEqual(Progress.LoanStep, none.TakeAmount);
            Assert.IsTrue(none.CanTake);
            Assert.IsFalse(none.CanRepay, "nothing owed");
            Assert.AreEqual(Progress.LoanStep, none.RepayLabelAmount);

            var atLimit = FinanceTable.Loan(1_000_000, 1_000_000, 1_000_000);
            Assert.IsFalse(atLimit.CanTake, "limit reached");
            Assert.IsTrue(atLimit.CanRepay);
            Assert.AreEqual(Progress.LoanStep, atLimit.RepayAmount);
            Assert.AreEqual(Progress.LoanInterestOf(1_000_000), atLimit.Interest);

            var part = FinanceTable.Loan(100_000, 200_000, 1_000_000);
            Assert.AreEqual(200_000, part.RepayAmount);
            Assert.IsFalse(part.CanRepay, "money short of the payment");

            var nearCap = FinanceTable.Loan(Balance.MoneyCap - 1, 0, 1_000_000);
            Assert.IsFalse(nearCap.CanTake, "money cap");
        }
    }
}
