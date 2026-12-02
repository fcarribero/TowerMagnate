using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of loans.ts.</summary>
    public static class Loans
    {
        /// <summary>What the tower owes the bank now.</summary>
        public static double LoanOwed(TowerState state) => state.Progress?.Loan ?? 0;

        /// <summary>The most the tower may owe at its rating.</summary>
        public static double LoanLimit(TowerState state)
        {
            var index = state.Stars;
            return JsMath.IsInteger(index) && index >= 0 && index < Progress.LoanLimitByStars.Length ? Progress.LoanLimitByStars[(int)index] : 0;
        }

        /// <summary>The interest the next Monday will charge on what is owed now.</summary>
        public static double LoanInterest(double owed) => Progress.LoanInterestOf(owed);

        private static bool IsLoanAmount(double amount) =>
            JsMath.IsSafeInteger(amount) && amount > 0 && amount % Progress.LoanStep == 0;

        /// <summary>
        /// Borrows `amount` from the bank: the money comes in at once and the debt grows by the same.
        /// Borrowed money is not income, so it stays out of the ledger. Refused above the rating's limit
        /// and when the balance could not hold it under MONEY_CAP.
        /// </summary>
        public static CommandOutcome TakeLoan(CommandContext context, Command command)
        {
            var amount = ((TakeLoanCommand)command).Amount;
            if (!IsLoanAmount(amount)) return CommandOutcome.Rejected(ErrorCodes.InvalidCommand);
            var state = context.State;
            if (LoanOwed(state) + amount > LoanLimit(state)) return CommandOutcome.Rejected(ErrorCodes.LimitReached);
            if (state.Money + amount > Balance.MoneyCap) return CommandOutcome.Rejected(ErrorCodes.LimitReached);
            state.Money += amount;
            Milestones.ProgressOf(state).Loan = LoanOwed(state) + amount;
            return Structure.Accept();
        }

        /// <summary>
        /// Pays back up to `amount` of the debt from the balance, never more than is owed or held. Like the
        /// loan itself, the payment stays out of the ledger; only the interest is an expense.
        /// </summary>
        public static CommandOutcome RepayLoan(CommandContext context, Command command)
        {
            var requested = ((RepayLoanCommand)command).Amount;
            if (!JsMath.IsSafeInteger(requested) || requested <= 0) return CommandOutcome.Rejected(ErrorCodes.InvalidCommand);
            var state = context.State;
            var owed = LoanOwed(state);
            var amount = JsMath.Min(requested, owed);
            if (amount <= 0) return CommandOutcome.Rejected(ErrorCodes.InvalidCommand);
            if (state.Money < amount) return CommandOutcome.Rejected(ErrorCodes.InsufficientFunds);
            state.Money -= amount;
            Milestones.ProgressOf(state).Loan = owed - amount;
            return Structure.Accept(amount);
        }

        /// <summary>Every Monday at 00:00 the bank charges the week's interest on what is owed.</summary>
        public static readonly ScheduledHook LoanInterestHook = new ScheduledHook(
            "loan-interest",
            HookSchedule.EveryWeek(Calendar.Weekdays.Monday, 0, 0),
            (context, _) =>
            {
                var state = context.State;
                var interest = LoanInterest(LoanOwed(state));
                if (interest <= 0) return;
                Money.ChargeMoney(state, "events", interest);
                context.Events.AddRange(News.EmitNews(state, "news.loanInterest", new NewsTarget
                {
                    Params = new NoticeParams { Amount = interest },
                }));
            });
    }
}
