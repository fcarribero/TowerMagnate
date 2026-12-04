using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Finanzas (ui.md 6.6, the web's FinanceWindow.tsx): 280 wide with the green title bar, the
    /// line "Semana del lunes {day} de {month}", the ink balance block, the weeks table of the
    /// tower's ledger and the bank loan section (what is owed of the limit, the Monday interest,
    /// Pedir and Devolver). The buttons send TakeLoanCommand and RepayLoanCommand through
    /// UiCommands and are off where the engine would refuse. The body is written at most once a
    /// real second while the finance block, the money or the loan moves, and at once when the
    /// loan changes after a command or the tower changes; a refresh writes only the texts that changed.
    /// </summary>
    public sealed class FinanceWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 280f;
        const string UxmlPath = "Uxml/FinanceWindow";
        const string NegativeBalanceClass = "tm-finance__balance--negative";
        const string HiddenClass = "tm-finance--hidden";
        /// <summary>The web throttles nothing here, but a game minute can pass many times a real second.</summary>
        const double RefreshSeconds = 1.0;

        static VisualTreeAsset? template;

        readonly StringTable strings;
        readonly UiCommands commands;
        readonly Func<double> realTime;
        readonly List<FinanceRow> rows = new List<FinanceRow>(LedgerCategories.All.Length + 3);

        Label week = null!;
        VisualElement balance = null!;
        Label balanceAmount = null!;
        Label loanOwed = null!;
        Label loanInterest = null!;
        Button take = null!;
        Button repay = null!;
        FinanceWeeksTable table = null!;
        LoanButtons loan;
        int shownEpoch = -1;
        int shownFinance = -1;
        int shownMonday = -1;
        double shownMoney = double.NaN;
        double shownOwed = double.NaN;
        double shownLimit = double.NaN;
        double lastFill = double.NegativeInfinity;

        public FinanceWindowPresenter(WindowEntry entry, StringTable strings, UiCommands commands, Func<double>? realTime = null) : base(entry)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.commands = commands ?? throw new ArgumentNullException(nameof(commands));
            this.realTime = realTime ?? (() => Time.realtimeSinceStartupAsDouble);
        }

        public override float Width => WindowWidth;

        /// <summary>The weeks table (tests).</summary>
        public FinanceWeeksTable Table => table;

        public string WeekText => week.text;

        public string BalanceText => balanceAmount.text;

        public string LoanOwedText => loanOwed.text;

        public Button TakeButton => take;

        public Button RepayButton => repay;

        /// <summary>The TowerEpoch of the tower the body shows, or -1 before the first fill (tests).</summary>
        public int ShownEpoch => shownEpoch;

        protected override void Build(VisualElement body)
        {
            Template().CloneTree(body);
            GreenTitle = true;
            SetTitle(strings.Get(StringKeys.FinanceTitle));
            week = Find<Label>("tm-finance-week");
            balance = Find<VisualElement>("tm-finance-balance");
            Find<Label>("tm-finance-balance-label").text = strings.Upper(StringKeys.FinanceBalance);
            balanceAmount = Find<Label>("tm-finance-balance-amount");
            table = new FinanceWeeksTable(strings) { name = "tm-finance-table" };
            Find<VisualElement>("tm-finance-table-slot").Add(table);
            Find<Label>("tm-finance-loan-title").text = strings.Get(StringKeys.FinanceLoan);
            loanOwed = Find<Label>("tm-finance-loan-owed");
            loanInterest = Find<Label>("tm-finance-loan-interest");
            take = Find<Button>("tm-finance-loan-take");
            repay = Find<Button>("tm-finance-loan-repay");
            take.clicked += Take;
            repay.clicked += Repay;
            foreach (var label in body.Query<Label>().ToList()) label.enableRichText = false;
            take.SetEnabled(false);
            repay.SetEnabled(false);
        }

        public override void Refresh(RenderFrame frame)
        {
            if (frame.Phase != HostPhase.Running) return;
            var finance = frame.Ui.Finance;
            var status = frame.Ui.Status;
            // Finanzas stays open on a new tower, whose block versions start over: the tower counts too.
            var newTower = frame.TowerEpoch != shownEpoch;
            if (newTower)
            {
                shownFinance = -1;
                shownMonday = -1;
                shownMoney = double.NaN;
                shownOwed = double.NaN;
                shownLimit = double.NaN;
                loan = default;
            }
            var loanMoved = !status.LoanOwed.Equals(shownOwed) || !status.LoanLimit.Equals(shownLimit);
            var moved = loanMoved || finance.Version != shownFinance || !frame.Money.Equals(shownMoney);
            if (!moved) return;
            var now = realTime();
            if (!newTower && !loanMoved && now - lastFill < RefreshSeconds) return;
            lastFill = now;
            shownEpoch = frame.TowerEpoch;
            Fill(finance, frame.Money, status.LoanOwed, status.LoanLimit);
        }

        void Fill(FinanceBlock finance, double money, double owed, double limit)
        {
            if (finance.Version != shownFinance)
            {
                shownFinance = finance.Version;
                if (finance.This.MondayDayIndex != shownMonday)
                {
                    shownMonday = finance.This.MondayDayIndex;
                    var (day, month) = CalendarText.DayAndMonth(Math.Max(0, shownMonday));
                    SetText(week, strings.Format(StringKeys.FinanceWeekOf,
                        ("day", day.ToString(CultureInfo.InvariantCulture)),
                        ("month", CalendarText.MonthName(strings, month))));
                }
                FinanceTable.Rows(finance, rows);
                table.Show(rows);
            }
            if (!money.Equals(shownMoney))
            {
                SetText(balanceAmount, UiFormat.Money(money));
                balance.EnableInClassList(NegativeBalanceClass, money < 0);
            }
            if (!owed.Equals(shownOwed) || !limit.Equals(shownLimit))
            {
                SetText(loanOwed, strings.Format(StringKeys.FinanceLoanOwed, ("owed", UiFormat.Money(owed)), ("limit", UiFormat.Money(limit))));
            }
            var next = FinanceTable.Loan(money, owed, limit);
            if (!owed.Equals(shownOwed))
            {
                loanInterest.EnableInClassList(HiddenClass, owed <= 0);
                if (owed > 0)
                {
                    SetText(loanInterest, strings.Format(StringKeys.FinanceLoanInterest,
                        ("amount", UiFormat.Money(next.Interest)),
                        ("percent", Progress.LoanInterestPercent.ToString(CultureInfo.InvariantCulture))));
                }
            }
            if (!next.TakeAmount.Equals(loan.TakeAmount)) take.text = strings.UpperOf(strings.Format(StringKeys.FinanceLoanTake, ("amount", UiFormat.Money(next.TakeAmount))));
            if (!next.RepayLabelAmount.Equals(loan.RepayLabelAmount)) repay.text = strings.UpperOf(strings.Format(StringKeys.FinanceLoanRepay, ("amount", UiFormat.Money(next.RepayLabelAmount))));
            if (take.enabledSelf != next.CanTake) take.SetEnabled(next.CanTake);
            if (repay.enabledSelf != next.CanRepay) repay.SetEnabled(next.CanRepay);
            loan = next;
            shownMoney = money;
            shownOwed = owed;
            shownLimit = limit;
        }

        void Take()
        {
            if (!loan.CanTake) return;
            commands.Submit(new TakeLoanCommand { Amount = loan.TakeAmount });
        }

        void Repay()
        {
            if (!loan.CanRepay) return;
            commands.Submit(new RepayLoanCommand { Amount = loan.RepayAmount });
        }

        static void SetText(Label label, string text)
        {
            if (label.text != text) label.text = text;
        }

        T Find<T>(string name) where T : VisualElement =>
            Body.Q<T>(name) ?? throw new InvalidOperationException(UxmlPath + " has no " + name);

        static VisualTreeAsset Template()
        {
            if (template == null) template = Resources.Load<VisualTreeAsset>(UxmlPath) ?? throw new InvalidOperationException("Resources/" + UxmlPath + ".uxml is missing");
            return template;
        }
    }
}
