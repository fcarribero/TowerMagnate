using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of loans.test.ts.</summary>
    public class LoansTests
    {
        private static CommandOutcome Take(TowerState state, double amount) =>
            Loans.TakeLoan(new CommandContext(state), new TakeLoanCommand { Amount = amount });

        private static CommandOutcome Repay(TowerState state, double amount) =>
            Loans.RepayLoan(new CommandContext(state), new RepayLoanCommand { Amount = amount });

        [Fact(DisplayName = "lend in steps up to the limit of the rating")]
        public void LendInSteps()
        {
            var state = State.CreateTower(1);
            var money = state.Money;
            Assert.Equal(1_000_000, Loans.LoanLimit(state));
            Assert.True(Take(state, Progress.LoanStep).Ok);
            Assert.True(Take(state, Progress.LoanStep).Ok);
            Assert.Equal(money + 2 * Progress.LoanStep, state.Money);
            Assert.Equal(1_000_000, Loans.LoanOwed(state));
            var refused = Take(state, Progress.LoanStep);
            Assert.False(refused.Ok);
            Assert.Equal("LIMIT_REACHED", refused.Error);
            var odd = Take(state, 1234);
            Assert.False(odd.Ok);
            Assert.Equal("INVALID_COMMAND", odd.Error);
        }

        [Fact(DisplayName = "take back no more than is owed and only what the balance holds")]
        public void RepayNoMoreThanOwed()
        {
            var state = State.CreateTower(1);
            Take(state, Progress.LoanStep);
            var money = state.Money;
            var repaid = Repay(state, 2 * Progress.LoanStep);
            Assert.True(repaid.Ok);
            Assert.Equal(Progress.LoanStep, repaid.Cost);
            Assert.Equal(money - Progress.LoanStep, state.Money);
            Assert.Equal(0, Loans.LoanOwed(state));
            var nothingOwed = Repay(state, 100);
            Assert.False(nothingOwed.Ok);
            Assert.Equal("INVALID_COMMAND", nothingOwed.Error);

            Take(state, Progress.LoanStep);
            state.Money = 10;
            var poor = Repay(state, Progress.LoanStep);
            Assert.False(poor.Ok);
            Assert.Equal("INSUFFICIENT_FUNDS", poor.Error);
        }

        [Fact(DisplayName = "charge 2% interest every Monday while something is owed")]
        public void ChargeInterest()
        {
            var state = State.CreateTower(1);
            var quiet = new StepContext(state);
            Loans.LoanInterestHook.Run(quiet, new HookOccurrence(0, 0, 0));
            Assert.Empty(quiet.Events);

            Take(state, Progress.LoanStep);
            var money = state.Money;
            var context = new StepContext(state);
            Loans.LoanInterestHook.Run(context, new HookOccurrence(0, 7, 0));
            Assert.Equal(10_000, Loans.LoanInterest(Progress.LoanStep));
            Assert.Equal(money - 10_000, state.Money);
            var news = Assert.IsType<NewsEvent>(Assert.Single(context.Events));
            Assert.Equal("news.loanInterest", news.Key);
            Assert.Equal(10_000, news.Params.Amount);
        }
    }
}
