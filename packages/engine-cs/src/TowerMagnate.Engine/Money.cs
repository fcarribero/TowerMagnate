using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>The "Total ingresos", "Total gastos" and "Resultado" rows of the finance window.</summary>
    public sealed class WeekSummary
    {
        public double Income { get; set; }
        public double Expense { get; set; }
        public double Result { get; set; }
    }

    /// <summary>Port of money.ts. Ledger categories and money reasons are their TS strings.</summary>
    public static class Money
    {
        private const double MaxSafeInteger = 9007199254740991;

        public static JsRecord<CategoryTotals> EmptyWeekTotals()
        {
            var totals = new JsRecord<CategoryTotals>();
            foreach (var category in LedgerCategories.All)
            {
                totals.Set(category, new CategoryTotals { Income = 0, Expense = 0 });
            }
            return totals;
        }

        public static Ledger CreateLedger() =>
            new Ledger { CurrentWeek = EmptyWeekTotals(), PreviousWeek = EmptyWeekTotals() };

        private static void AssertWholeDollars(double amount)
        {
            if (Math.Floor(amount) != amount || Math.Abs(amount) > MaxSafeInteger || amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "Money amount must be a non-negative whole number, got " + JsNumber.ToJsString(amount));
            }
        }

        /// <summary>
        /// Adds income to the balance, up to MONEY_CAP. The excess is lost and not recorded.
        /// Returns the amount actually credited.
        /// </summary>
        public static double CreditMoney(TowerState state, string category, double amount)
        {
            AssertWholeDollars(amount);
            var room = JsMath.Max(0, Balance.MoneyCap - state.Money);
            var credited = JsMath.Min(amount, room);
            state.Money += credited;
            state.Ledger.CurrentWeek[category].Income += credited;
            state.Ledger.Today = new CategoryTotals
            {
                Income = (state.Ledger.Today?.Income ?? 0) + credited,
                Expense = state.Ledger.Today?.Expense ?? 0,
            };
            return credited;
        }

        /// <summary>Takes an expense from the balance in full, even when that leaves it below zero.</summary>
        public static void ChargeMoney(TowerState state, string category, double amount)
        {
            AssertWholeDollars(amount);
            state.Money -= amount;
            state.Ledger.CurrentWeek[category].Expense -= amount;
            state.Ledger.Today = new CategoryTotals
            {
                Income = state.Ledger.Today?.Income ?? 0,
                Expense = (state.Ledger.Today?.Expense ?? 0) - amount,
            };
        }

        private static readonly IReadOnlyDictionary<string, string> CategoryOfUnitReason = new Dictionary<string, string>
        {
            ["rent"] = "rent",
            ["hotel"] = "hotel",
            ["sale"] = "condoSales",
            ["dailyPayout"] = "venues",
            ["condoBuyback"] = "condoBuybacks",
        };

        /// <summary>
        /// Adds money a unit moved to its own week totals, the way the tower ledger counts it: positive
        /// amounts are income, negative ones expense.
        /// </summary>
        public static void RecordUnitMoney(TowerState state, string unitId, string category, double amount)
        {
            if (amount == 0) return;
            if (!state.Units.TryGetValue(unitId, out var unit) || unit == null) return;
            StepCopy.WritableUnit(state, unit);
            var ledger = unit.Money ?? new UnitLedger();
            var totals = ledger.CurrentWeek.TryGetValue(category, out var found) && found != null
                ? found
                : new CategoryTotals { Income = 0, Expense = 0 };
            var next = amount > 0
                ? new CategoryTotals { Income = totals.Income + amount, Expense = totals.Expense }
                : new CategoryTotals { Income = totals.Income, Expense = totals.Expense + amount };
            ledger.CurrentWeek.Set(category, next);
            unit.Money = ledger;
        }

        /// <summary>
        /// Reports money tied to a unit, so the screen can float the amount over it, and adds it to the
        /// unit's week totals. Zero is not reported.
        /// </summary>
        public static void PushUnitMoney(StepContext context, string unitId, double amount, string reason)
        {
            if (amount == 0) return;
            context.Events.Add(new UnitMoneyEvent { Step = context.State.Step, UnitId = unitId, Amount = amount, Reason = reason });
            if (CategoryOfUnitReason.TryGetValue(reason, out var category)) RecordUnitMoney(context.State, unitId, category, amount);
        }

        /// <summary>Last week becomes this week's totals; a unit that moved no money in either week drops it.</summary>
        private static UnitLedger? RolledUnitLedger(UnitLedger ledger)
        {
            if (ledger.CurrentWeek.Count == 0) return null;
            return new UnitLedger { CurrentWeek = new JsRecord<CategoryTotals>(), PreviousWeek = ledger.CurrentWeek };
        }

        /// <summary>Moves this week's totals to the previous week and starts the new week at zero.</summary>
        public static void RollLedgerWeek(TowerState state)
        {
            state.Ledger.PreviousWeek = state.Ledger.CurrentWeek;
            state.Ledger.CurrentWeek = EmptyWeekTotals();
            foreach (var unit in state.Units.Values)
            {
                if (unit.Money == null) continue;
                StepCopy.WritableUnit(state, unit);
                unit.Money = RolledUnitLedger(unit.Money);
            }
        }

        /// <summary>Why a construction of this cost cannot be paid now, or null when it can.</summary>
        public static string? ConstructionFundsError(TowerState state, double cost)
        {
            if (state.Money < 0) return ErrorCodes.NegativeBalance;
            if (cost > state.Money) return ErrorCodes.InsufficientFunds;
            return null;
        }

        /// <summary>The "Total ingresos", "Total gastos" and "Resultado" rows of the finance window.</summary>
        public static WeekSummary SummarizeWeek(JsRecord<CategoryTotals> totals)
        {
            double income = 0;
            double expense = 0;
            foreach (var category in LedgerCategories.All)
            {
                income += totals[category].Income;
                expense += totals[category].Expense;
            }
            return new WeekSummary { Income = income, Expense = expense, Result = income + expense };
        }

        /// <summary>At 00:00 the day's totals become yesterday's and today starts at zero.</summary>
        public static readonly ScheduledHook LedgerDayRollHook = new ScheduledHook(
            "ledger-day-roll",
            HookSchedule.EveryDay(0, 0),
            (context, _) =>
            {
                var ledger = context.State.Ledger;
                ledger.Yesterday = ledger.Today ?? new CategoryTotals { Income = 0, Expense = 0 };
                ledger.Today = new CategoryTotals { Income = 0, Expense = 0 };
            });

        /// <summary>Must be listed before the upkeep hook, so upkeep lands in the week it pays for.</summary>
        public static readonly ScheduledHook LedgerWeekRollHook = new ScheduledHook(
            "ledger-week-roll",
            HookSchedule.EveryWeek(Calendar.Weekdays.Monday, 0, 0),
            (context, _) => RollLedgerWeek(context.State));
    }
}
