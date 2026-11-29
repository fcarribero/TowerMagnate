import {
  LOAN_LIMIT_BY_STARS,
  LOAN_STEP,
  MONEY_CAP,
  loanInterestOf,
  type TowerState,
} from '@tower-magnate/shared';
import { WEEKDAYS } from './calendar';
import { progressOf } from './milestones';
import { chargeMoney } from './money';
import { emitNews } from './news';
import type { ScheduledHook } from './scheduler';
import type { CommandHandler } from './step';

/** What the tower owes the bank now. */
export function loanOwed(state: TowerState): number {
  return state.progress?.loan ?? 0;
}

/** The most the tower may owe at its rating. */
export function loanLimit(state: TowerState): number {
  return LOAN_LIMIT_BY_STARS[state.stars] ?? 0;
}

/** The interest the next Monday will charge on what is owed now. */
export function loanInterest(owed: number): number {
  return loanInterestOf(owed);
}

function isLoanAmount(amount: unknown): amount is number {
  return (
    Number.isSafeInteger(amount) && (amount as number) > 0 && (amount as number) % LOAN_STEP === 0
  );
}

/**
 * Borrows `amount` from the bank: the money comes in at once and the debt grows by the same.
 * Borrowed money is not income, so it stays out of the ledger. Refused above the rating's limit
 * and when the balance could not hold it under MONEY_CAP.
 */
export const takeLoan: CommandHandler<'takeLoan'> = (context, command) => {
  if (!isLoanAmount(command.amount)) return { ok: false, error: 'INVALID_COMMAND' };
  const { state } = context;
  if (loanOwed(state) + command.amount > loanLimit(state)) {
    return { ok: false, error: 'LIMIT_REACHED' };
  }
  if (state.money + command.amount > MONEY_CAP) return { ok: false, error: 'LIMIT_REACHED' };
  state.money += command.amount;
  progressOf(state).loan = loanOwed(state) + command.amount;
  return { ok: true, cost: 0, refund: 0, events: [] };
};

/**
 * Pays back up to `amount` of the debt from the balance, never more than is owed or held. Like the
 * loan itself, the payment stays out of the ledger; only the interest is an expense.
 */
export const repayLoan: CommandHandler<'repayLoan'> = (context, command) => {
  if (!Number.isSafeInteger(command.amount) || command.amount <= 0) {
    return { ok: false, error: 'INVALID_COMMAND' };
  }
  const { state } = context;
  const owed = loanOwed(state);
  const amount = Math.min(command.amount, owed);
  if (amount <= 0) return { ok: false, error: 'INVALID_COMMAND' };
  if (state.money < amount) return { ok: false, error: 'INSUFFICIENT_FUNDS' };
  state.money -= amount;
  progressOf(state).loan = owed - amount;
  return { ok: true, cost: amount, refund: 0, events: [] };
};

/** Every Monday at 00:00 the bank charges the week's interest on what is owed. */
export const loanInterestHook: ScheduledHook = {
  name: 'loan-interest',
  schedule: { every: 'week', weekday: WEEKDAYS.monday, hour: 0, minute: 0 },
  run(context) {
    const { state } = context;
    const interest = loanInterest(loanOwed(state));
    if (interest <= 0) return;
    chargeMoney(state, 'events', interest);
    context.events.push(...emitNews(state, 'news.loanInterest', { params: { amount: interest } }));
  },
};
