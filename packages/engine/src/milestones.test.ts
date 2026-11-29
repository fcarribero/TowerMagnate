import type { EngineEvent, TowerState } from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import { milestoneSystem, withMilestoneBonus } from './milestones';
import { createTower } from './state';
import { newUnit } from './units';

function withOffices(state: TowerState, count: number): void {
  for (let n = 1; n <= count; n++) {
    state.units[`u${n}`] = newUnit(`u${n}`, 'office', n * 10, 2);
  }
}

function runMinute(state: TowerState): EngineEvent[] {
  state.step = 6;
  const context = { state, events: [] as EngineEvent[] };
  milestoneSystem(context);
  return context.events;
}

describe('milestones', () => {
  it('reach a tier when built units meet a threshold and say so once', () => {
    const state = createTower(1);
    withOffices(state, 9);
    expect(runMinute(state)).toEqual([]);
    expect(state.progress).toBeUndefined();

    withOffices(state, 10);
    const events = runMinute(state);
    expect(state.progress?.milestones.office).toBe(1);
    expect(events).toMatchObject([
      { type: 'news', key: 'news.milestoneOffice', params: { n: 10, m: 5 } },
    ]);
    expect(runMinute(state)).toEqual([]);
  });

  it('keep the tier after demolition and raise the family income', () => {
    const state = createTower(1);
    withOffices(state, 25);
    runMinute(state);
    expect(state.progress?.milestones.office).toBe(2);
    state.units = {};
    runMinute(state);
    expect(state.progress?.milestones.office).toBe(2);
    expect(withMilestoneBonus(state, 'office', 10_000)).toBe(11_000);
    expect(withMilestoneBonus(state, 'retail-shop', 10_000)).toBe(10_000);
    expect(withMilestoneBonus(state, 'office', -500)).toBe(-500);
  });

  it('only check on whole game minutes', () => {
    const state = createTower(1);
    withOffices(state, 10);
    state.step = 7;
    const context = { state, events: [] as EngineEvent[] };
    milestoneSystem(context);
    expect(state.progress).toBeUndefined();
  });
});
