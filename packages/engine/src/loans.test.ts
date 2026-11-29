import { LOAN_STEP, type EngineEvent } from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import { loanInterest, loanInterestHook, loanLimit, loanOwed, repayLoan, takeLoan } from './loans';
import { createTower } from './state';

describe('bank loans', () => {
  it('lend in steps up to the limit of the rating', () => {
    const state = createTower(1);
    const money = state.money;
    expect(loanLimit(state)).toBe(1_000_000);
    expect(takeLoan({ state }, { type: 'takeLoan', amount: LOAN_STEP })).toMatchObject({
      ok: true,
    });
    expect(takeLoan({ state }, { type: 'takeLoan', amount: LOAN_STEP })).toMatchObject({
      ok: true,
    });
    expect(state.money).toBe(money + 2 * LOAN_STEP);
    expect(loanOwed(state)).toBe(1_000_000);
    expect(takeLoan({ state }, { type: 'takeLoan', amount: LOAN_STEP })).toEqual({
      ok: false,
      error: 'LIMIT_REACHED',
    });
    expect(takeLoan({ state }, { type: 'takeLoan', amount: 1234 })).toEqual({
      ok: false,
      error: 'INVALID_COMMAND',
    });
  });

  it('take back no more than is owed and only what the balance holds', () => {
    const state = createTower(1);
    takeLoan({ state }, { type: 'takeLoan', amount: LOAN_STEP });
    const money = state.money;
    expect(repayLoan({ state }, { type: 'repayLoan', amount: 2 * LOAN_STEP })).toMatchObject({
      ok: true,
      cost: LOAN_STEP,
    });
    expect(state.money).toBe(money - LOAN_STEP);
    expect(loanOwed(state)).toBe(0);
    expect(repayLoan({ state }, { type: 'repayLoan', amount: 100 })).toEqual({
      ok: false,
      error: 'INVALID_COMMAND',
    });

    takeLoan({ state }, { type: 'takeLoan', amount: LOAN_STEP });
    state.money = 10;
    expect(repayLoan({ state }, { type: 'repayLoan', amount: LOAN_STEP })).toEqual({
      ok: false,
      error: 'INSUFFICIENT_FUNDS',
    });
  });

  it('charge 2% interest every Monday while something is owed', () => {
    const state = createTower(1);
    const quiet = { state, events: [] as EngineEvent[] };
    loanInterestHook.run(quiet, { step: 0, dayNumber: 0, weekday: 0 });
    expect(quiet.events).toEqual([]);

    takeLoan({ state }, { type: 'takeLoan', amount: LOAN_STEP });
    const money = state.money;
    const context = { state, events: [] as EngineEvent[] };
    loanInterestHook.run(context, { step: 0, dayNumber: 7, weekday: 0 });
    expect(loanInterest(LOAN_STEP)).toBe(10_000);
    expect(state.money).toBe(money - 10_000);
    expect(context.events).toMatchObject([
      { type: 'news', key: 'news.loanInterest', params: { amount: 10_000 } },
    ]);
  });
});
