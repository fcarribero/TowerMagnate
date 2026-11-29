import type { EngineEvent, TowerState } from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import { STEPS_PER_DAY } from './clock';
import { chargeMoney, creditMoney, ledgerDayRollHook } from './money';
import { morningReport, morningReportHook } from './morning-report';
import { createTower } from './state';
import type { StepContext } from './step';
import { newUnit } from './units';

const SEVEN = 7 * 360;

function contextAt(state: TowerState, step: number): StepContext {
  state.step = step;
  return { state, events: [] };
}

function newsKeys(events: readonly EngineEvent[]): string[] {
  return events.flatMap((event) => (event.type === 'news' ? [event.key] : []));
}

describe('day totals', () => {
  it('add up money of every category and roll at 00:00', () => {
    const state = createTower(1);
    creditMoney(state, 'rent', 10_000);
    chargeMoney(state, 'upkeep', 4_000);
    expect(state.ledger.today).toEqual({ income: 10_000, expense: -4_000 });
    ledgerDayRollHook.run(contextAt(state, STEPS_PER_DAY), {
      step: STEPS_PER_DAY,
      dayNumber: 1,
      weekday: 1,
    });
    expect(state.ledger.yesterday).toEqual({ income: 10_000, expense: -4_000 });
    expect(state.ledger.today).toEqual({ income: 0, expense: 0 });
  });
});

describe('morning report', () => {
  it('sums yesterday and counts taken and poor units', () => {
    const state = createTower(1);
    state.ledger.yesterday = { income: 30_000, expense: -5_000 };
    const leased = newUnit('u1', 'office', 10, 2);
    leased.lease = { anchorStep: 0, nextDueStep: 1, weekVisits: 0, rent: 10_000 };
    leased.evaluation = 'poor';
    state.units = { u1: leased, u2: newUnit('u2', 'office', 20, 2) };
    expect(morningReport(state)).toEqual({
      net: 25_000,
      occupancyPercent: 50,
      rentableUnits: 2,
      poorUnits: 1,
    });
  });

  it('goes out at 07:00 with the poor-units tip first', () => {
    const state = createTower(1);
    state.ledger.yesterday = { income: 0, expense: -100 };
    const poor = newUnit('u1', 'office', 10, 2);
    poor.evaluation = 'poor';
    state.units = { u1: poor };
    const context = contextAt(state, STEPS_PER_DAY + SEVEN);
    morningReportHook.run(context, { step: state.step, dayNumber: 1, weekday: 1 });
    expect(newsKeys(context.events)).toEqual(['news.morningReport', 'news.reportPoorUnits']);
  });

  it('suggests lower prices when most rentable units are empty, and says nothing on day one', () => {
    const state = createTower(1);
    state.units = Object.fromEntries(
      [1, 2, 3, 4].map((n) => [`u${n}`, newUnit(`u${n}`, 'office', n * 10, 2)]),
    );
    const first = contextAt(state, SEVEN);
    morningReportHook.run(first, { step: state.step, dayNumber: 0, weekday: 0 });
    expect(first.events).toEqual([]);

    state.ledger.yesterday = { income: 0, expense: 0 };
    const second = contextAt(state, STEPS_PER_DAY + SEVEN);
    morningReportHook.run(second, { step: state.step, dayNumber: 1, weekday: 1 });
    expect(newsKeys(second.events)).toEqual(['news.morningReport', 'news.reportVacant']);
  });
});
