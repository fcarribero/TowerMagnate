import type { EngineEvent, TowerState } from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import {
  addReputation,
  reputationDemandFactor,
  reputationHook,
  reputationOf,
  reputationTarget,
} from './reputation';
import { createTower } from './state';
import { newUnit } from './units';

function runDay(state: TowerState): void {
  const context = { state, events: [] as EngineEvent[] };
  reputationHook.run(context, { step: 8640, dayNumber: 1, weekday: 1 });
}

describe('reputation', () => {
  it('starts at 50 and stays in 0 to 100', () => {
    const state = createTower(1);
    expect(reputationOf(state, 'hotel')).toBe(50);
    addReputation(state, 'hotel', 80);
    expect(reputationOf(state, 'hotel')).toBe(100);
    addReputation(state, 'hotel', -300);
    expect(reputationOf(state, 'hotel')).toBe(0);
  });

  it('points where the grades of a segment point', () => {
    const state = createTower(1);
    const good = newUnit('u1', 'office', 10, 2);
    good.evaluation = 'good';
    const poor = newUnit('u2', 'retail-shop', 30, 2);
    poor.evaluation = 'poor';
    const goodToo = newUnit('u3', 'office', 50, 2);
    goodToo.evaluation = 'good';
    state.units = { u1: good, u2: poor, u3: goodToo };
    expect(reputationTarget(state, 'business')).toBeCloseTo(50 + 50 / 3);
    expect(reputationTarget(state, 'hotel')).toBe(50);
  });

  it('moves a share of the way each day', () => {
    const state = createTower(1);
    const good = newUnit('u1', 'condo', 10, 2);
    good.evaluation = 'good';
    state.units = { u1: good };
    runDay(state);
    expect(reputationOf(state, 'residential')).toBe(60);
    for (let day = 0; day < 30; day++) runDay(state);
    expect(reputationOf(state, 'residential')).toBe(100);
  });

  it('scales how often interested people come', () => {
    const state = createTower(1);
    expect(reputationDemandFactor(state, 'office')).toBe(1);
    addReputation(state, 'business', 50);
    expect(reputationDemandFactor(state, 'retail-shop')).toBe(1.5);
    expect(reputationDemandFactor(state, 'fast-food')).toBe(1);
  });
});
