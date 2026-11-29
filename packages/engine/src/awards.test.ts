import type { EngineEvent, TowerState } from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import { awardsHook, monthAwards } from './awards';
import { STEPS_PER_DAY } from './clock';
import { addReputation, reputationOf } from './reputation';
import { createTower } from './state';

/** Day 31 is 1 February of year 1. */
const FEBRUARY_FIRST = 31;

function runMidnight(state: TowerState, day: number): EngineEvent[] {
  state.step = day * STEPS_PER_DAY;
  const context = { state, events: [] as EngineEvent[] };
  awardsHook.run(context, { step: state.step, dayNumber: day, weekday: 0 });
  return context.events;
}

function newsKeys(events: readonly EngineEvent[]): string[] {
  return events.flatMap((event) => (event.type === 'news' ? [event.key] : []));
}

describe('monthly awards', () => {
  it('start a month on the first 00:00 and hold no ceremony then', () => {
    const state = createTower(1);
    expect(runMidnight(state, 5)).toEqual([]);
    expect(state.progress?.month).toEqual({ startPopulation: 0, net: 0 });
  });

  it('add each day result to the month', () => {
    const state = createTower(1);
    runMidnight(state, 5);
    state.ledger.yesterday = { income: 10_000, expense: -3_000 };
    runMidnight(state, 6);
    expect(state.progress?.month?.net).toBe(7_000);
  });

  it('hand out the awards the month earned on the first and start a new month', () => {
    const state = createTower(1);
    runMidnight(state, 5);
    addReputation(state, 'hotel', 25);
    state.ledger.yesterday = { income: 1_000, expense: 0 };
    const money = state.money;
    const events = runMidnight(state, FEBRUARY_FIRST);
    expect(state.progress?.lastAwards).toEqual({ year: 1, month: 1, won: ['hotel', 'profit'] });
    expect(state.progress?.awardsWon).toBe(2);
    expect(state.money).toBe(money + 2 * 30_000);
    expect(reputationOf(state, 'hotel')).toBe(78);
    expect(newsKeys(events)).toEqual(['news.awardsWon']);
    expect(state.progress?.month).toEqual({ startPopulation: 0, net: 0 });
  });

  it('say so when nothing was won', () => {
    const state = createTower(1);
    runMidnight(state, 5);
    expect(newsKeys(runMidnight(state, FEBRUARY_FIRST))).toEqual(['news.awardsNone']);
  });

  it('give the growth award for 10% and 100 more people', () => {
    const state = createTower(1);
    state.progress = { milestones: {}, month: { startPopulation: 1000, net: 0 } };
    expect(monthAwards(state, 1099)).toEqual([]);
    expect(monthAwards(state, 1100)).toEqual(['growth']);
  });
});
