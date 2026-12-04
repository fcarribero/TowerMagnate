using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>One line of the finance table: a ledger category, or one of the three lines under them.</summary>
    public struct FinanceRow
    {
        /// <summary>The ledger category ("rent"), or <see cref="FinanceTable.TotalIncomeId"/>, <see cref="FinanceTable.TotalExpensesId"/> or <see cref="FinanceTable.ResultId"/>.</summary>
        public string Id;
        public string LabelKey;
        /// <summary>This week: a category's net (income plus expenses), or the line's total.</summary>
        public double This;
        /// <summary>Last week, 0 in the tower's first week.</summary>
        public double Last;
        /// <summary>One of the three lines under the categories.</summary>
        public bool Total;
        /// <summary>The Resultado line, the last one.</summary>
        public bool Result;
    }

    /// <summary>One week of the table: the net per ledger category and the totals (financeTable.ts WeekColumn).</summary>
    public sealed class FinanceColumn
    {
        /// <summary>Net per category, by LedgerCategories.All index.</summary>
        public readonly double[] Net = new double[LedgerCategories.All.Length];
        public double TotalIncome;
        public double TotalExpenses;
        public double Result => TotalIncome + TotalExpenses;

        public double NetOf(string category)
        {
            var index = Array.IndexOf(LedgerCategories.All, category);
            if (index < 0) throw new ArgumentException("not a ledger category: " + category, nameof(category));
            return Net[index];
        }
    }

    /// <summary>The bank loan section of Finanzas: what the buttons ask for and whether the engine would take it.</summary>
    public struct LoanButtons
    {
        /// <summary>Pedir always asks for one step (LOAN_STEP).</summary>
        public double TakeAmount;
        /// <summary>Devolver pays back one step, or what is owed when that is less; 0 when nothing is owed.</summary>
        public double RepayAmount;
        /// <summary>The amount Devolver names: the step when nothing is owed, as the web.</summary>
        public double RepayLabelAmount;
        public bool CanTake;
        public bool CanRepay;
        /// <summary>What the next Monday charges on what is owed now.</summary>
        public double Interest;
    }

    /// <summary>
    /// The finance table of the Finanzas window and of a unit window (the web's financeTable.ts):
    /// one row per ledger category with this week and last week, then total income, total expenses
    /// and the result. A category with income and expenses shows its net; the totals split them.
    /// Also the rules of the loan buttons, as FinanceWindow.tsx and Loans.cs have them.
    /// </summary>
    public static class FinanceTable
    {
        public const string TotalIncomeId = "totalIncome";
        public const string TotalExpensesId = "totalExpenses";
        public const string ResultId = "result";

        /// <summary>The label key of a category is this prefix and the category ("window.finance.category.rent").</summary>
        public const string CategoryKeyPrefix = "window.finance.category.";

        /// <summary>
        /// snapshot.ts REASON_OF_CATEGORY: where each ledger category shows up in the finance reasons
        /// of a unit's inspection. The inspection builder writes reasons from it and the unit's
        /// finance table reads them back to categories through it.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, (string Income, string Expense)> ReasonOfCategory =
            new Dictionary<string, (string Income, string Expense)>(StringComparer.Ordinal)
            {
                ["rent"] = ("rent", "rent"),
                ["hotel"] = ("hotel", "hotel"),
                ["condoSales"] = ("sale", "sale"),
                ["venues"] = ("dailyPayout", "dailyPayout"),
                ["events"] = ("treasure", "ransom"),
                ["construction"] = ("refund", "construction"),
                ["upkeep"] = ("upkeep", "upkeep"),
                ["condoBuybacks"] = ("condoBuyback", "condoBuyback"),
                ["films"] = ("film", "film"),
                ["parking"] = ("parking", "parking"),
            };

        static readonly Dictionary<string, int> CategoryIndexOfReason = BuildReasonIndex();

        static readonly string[] CategoryKeys = BuildCategoryKeys();

        static Dictionary<string, int> BuildReasonIndex()
        {
            var index = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var category = 0; category < LedgerCategories.All.Length; category++)
            {
                var reasons = ReasonOfCategory[LedgerCategories.All[category]];
                index[reasons.Income] = category;
                index[reasons.Expense] = category;
            }
            return index;
        }

        static string[] BuildCategoryKeys()
        {
            var keys = new string[LedgerCategories.All.Length];
            for (var index = 0; index < keys.Length; index++) keys[index] = CategoryKeyPrefix + LedgerCategories.All[index];
            return keys;
        }

        /// <summary>The label key of a ledger category.</summary>
        public static string CategoryKey(string category) => CategoryKeyPrefix + category;

        /// <summary>The ledger category a finance reason of a unit's inspection belongs to, or null for a reason the table does not know.</summary>
        public static string? CategoryOfReason(string reason) =>
            CategoryIndexOfReason.TryGetValue(reason, out var index) ? LedgerCategories.All[index] : null;

        /// <summary>A week of the tower's ledger (already by category).</summary>
        public static FinanceColumn Column(FinanceWeek week)
        {
            if (week == null) throw new ArgumentNullException(nameof(week));
            var column = new FinanceColumn();
            for (var index = 0; index < LedgerCategories.All.Length; index++)
            {
                var category = LedgerCategories.All[index];
                var income = week.Income[category];
                var expense = week.Expense[category];
                column.Net[index] = income + expense;
                column.TotalIncome += income;
                column.TotalExpenses += expense;
            }
            return column;
        }

        /// <summary>weekColumn: a week of a unit's money by reason; null (no week before the first) is all zeros.</summary>
        public static FinanceColumn Column(FinanceWeekView? week)
        {
            var column = new FinanceColumn();
            if (week == null) return column;
            foreach (var entry in week.Income)
            {
                if (CategoryIndexOfReason.TryGetValue(entry.Key, out var index)) column.Net[index] += entry.Value;
                column.TotalIncome += entry.Value;
            }
            foreach (var entry in week.Expenses)
            {
                if (CategoryIndexOfReason.TryGetValue(entry.Key, out var index)) column.Net[index] += entry.Value;
                column.TotalExpenses += entry.Value;
            }
            return column;
        }

        /// <summary>financeTable: the tower's table, every category in window order, then the three total lines.</summary>
        public static IReadOnlyList<FinanceRow> Rows(FinanceBlock block)
        {
            if (block == null) throw new ArgumentNullException(nameof(block));
            var rows = new List<FinanceRow>(LedgerCategories.All.Length + 3);
            Rows(block, rows);
            return rows;
        }

        /// <summary>Rows into a list the caller keeps, cleared first.</summary>
        public static void Rows(FinanceBlock block, List<FinanceRow> into)
        {
            if (block == null) throw new ArgumentNullException(nameof(block));
            Build(Column(block.This), Column(block.Last), null, into);
        }

        /// <summary>
        /// unitFinanceTable: a unit's table, with the categories its type always shows (<paramref name="always"/>)
        /// and any other it moved money in this week or last week, in window order.
        /// </summary>
        public static IReadOnlyList<FinanceRow> UnitRows(UnitFinances finances, IReadOnlyList<string> always)
        {
            if (finances == null) throw new ArgumentNullException(nameof(finances));
            if (always == null) throw new ArgumentNullException(nameof(always));
            var rows = new List<FinanceRow>(LedgerCategories.All.Length + 3);
            Build(Column(finances.ThisWeek), Column(finances.HasLastWeek ? finances.LastWeek : null), always, rows);
            return rows;
        }

        static void Build(FinanceColumn thisWeek, FinanceColumn lastWeek, IReadOnlyList<string>? always, List<FinanceRow> into)
        {
            into.Clear();
            for (var index = 0; index < LedgerCategories.All.Length; index++)
            {
                var category = LedgerCategories.All[index];
                var shown = always == null || Contains(always, category) || thisWeek.Net[index] != 0 || lastWeek.Net[index] != 0;
                if (!shown) continue;
                into.Add(new FinanceRow { Id = category, LabelKey = CategoryKeys[index], This = thisWeek.Net[index], Last = lastWeek.Net[index] });
            }
            into.Add(new FinanceRow { Id = TotalIncomeId, LabelKey = StringKeys.FinanceTotalIncome, This = thisWeek.TotalIncome, Last = lastWeek.TotalIncome, Total = true });
            into.Add(new FinanceRow { Id = TotalExpensesId, LabelKey = StringKeys.FinanceTotalExpenses, This = thisWeek.TotalExpenses, Last = lastWeek.TotalExpenses, Total = true });
            into.Add(new FinanceRow { Id = ResultId, LabelKey = StringKeys.FinanceResult, This = thisWeek.Result, Last = lastWeek.Result, Total = true, Result = true });
        }

        static bool Contains(IReadOnlyList<string> list, string value)
        {
            for (var index = 0; index < list.Count; index++)
            {
                if (list[index] == value) return true;
            }
            return false;
        }

        /// <summary>
        /// The loan buttons (FinanceWindow.tsx LoanSection), off where the engine (Loans.cs) would
        /// refuse: Pedir past the limit or past the money cap, Devolver with nothing owed or less
        /// money than the payment.
        /// </summary>
        public static LoanButtons Loan(double money, double owed, double limit)
        {
            var step = Progress.LoanStep;
            var repay = Math.Min(step, owed);
            if (repay < 0) repay = 0;
            return new LoanButtons
            {
                TakeAmount = step,
                RepayAmount = repay,
                RepayLabelAmount = repay > 0 ? repay : step,
                CanTake = owed + step <= limit && money + step <= Balance.MoneyCap,
                CanRepay = repay > 0 && money >= repay,
                Interest = Progress.LoanInterestOf(owed),
            };
        }
    }
}
