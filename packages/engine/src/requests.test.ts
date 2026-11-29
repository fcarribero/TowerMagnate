import type { EngineEvent, TowerState } from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import { STEPS_PER_HOUR } from './calendar';
import { STEPS_PER_DAY } from './clock';
import { reputationOf } from './reputation';
import { requestsHook, requestSystem } from './requests';
import { createTower } from './state';
import { newUnit } from './units';

const EIGHT = 8 * STEPS_PER_HOUR;

function runMorning(state: TowerState, day: number): EngineEvent[] {
  state.step = day * STEPS_PER_DAY + EIGHT;
  const context = { state, events: [] as EngineEvent[] };
  requestsHook.run(context, { step: state.step, dayNumber: day, weekday: 0 });
  return context.events;
}

function runHour(state: TowerState): EngineEvent[] {
  state.step = Math.ceil((state.step + 1) / STEPS_PER_HOUR) * STEPS_PER_HOUR;
  const context = { state, events: [] as EngineEvent[] };
  requestSystem(context);
  return context.events;
}

function newsKeys(events: readonly EngineEvent[]): string[] {
  return events.flatMap((event) => (event.type === 'news' ? [event.key] : []));
}

describe('people requests', () => {
  it('ask for what the tower lacks, at most two at a time', () => {
    const state = createTower(1);
    state.units = {
      u1: newUnit('u1', 'condo', 10, 2),
      u2: newUnit('u2', 'condo', 30, 2),
      u3: newUnit('u3', 'office', 50, 2),
      u4: newUnit('u4', 'office', 60, 2),
      u5: newUnit('u5', 'office', 70, 2),
    };
    expect(newsKeys(runMorning(state, 1))).toEqual(['news.requestNew']);
    runMorning(state, 2);
    runMorning(state, 3);
    const wants = (state.progress?.requests ?? []).map((request) => request.wants).sort();
    expect(wants).toEqual(['fast-food', 'garden']);
  });

  it('ask for nothing in an empty tower', () => {
    const state = createTower(1);
    expect(runMorning(state, 1)).toEqual([]);
    expect(state.progress?.requests ?? []).toEqual([]);
  });

  it('are met once the unit stands and add reputation', () => {
    const state = createTower(1);
    state.units = { u1: newUnit('u1', 'condo', 10, 2), u2: newUnit('u2', 'condo', 30, 2) };
    runMorning(state, 1);
    expect(state.progress?.requests?.[0]?.wants).toBe('garden');
    state.units.u3 = newUnit('u3', 'garden', 60, 2);
    expect(newsKeys(runHour(state))).toEqual(['news.requestDone']);
    expect(state.progress?.requests).toEqual([]);
    expect(state.progress?.requestsDone).toBe(1);
    expect(reputationOf(state, 'residential')).toBe(55);
  });

  it('end after five days unmet', () => {
    const state = createTower(1);
    state.units = { u1: newUnit('u1', 'condo', 10, 2), u2: newUnit('u2', 'condo', 30, 2) };
    runMorning(state, 1);
    const id = state.progress?.requests?.[0]?.id;
    runMorning(state, 6);
    expect(state.progress?.requests?.[0]?.id).not.toBe(id);
  });
});
