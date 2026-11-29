import type { EngineEvent } from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import { dataCenterHook } from './data-centers';
import { createTower } from './state';
import { synergySources } from './synergies';
import { newUnit } from './units';

describe('new service units', () => {
  it('a data center earns its daily income at 00:00', () => {
    const state = createTower(1);
    state.units = {
      u1: newUnit('u1', 'data-center', 10, -2),
      u2: newUnit('u2', 'data-center', 50, -2),
    };
    const money = state.money;
    const context = { state, events: [] as EngineEvent[] };
    dataCenterHook.run(context, { step: 8640, dayNumber: 1, weekday: 1 });
    expect(state.money).toBe(money + 50_000);
    expect(context.events.filter((event) => event.type === 'unitMoney')).toHaveLength(2);
  });

  it('a spa lifts suites, a daycare condos and a coworking offices', () => {
    const state = createTower(1);
    const suite = newUnit('u1', 'suite', 100, 10);
    const condo = newUnit('u2', 'condo', 100, 20);
    const office = newUnit('u3', 'office', 100, 30);
    state.units = {
      u1: suite,
      u2: condo,
      u3: office,
      u4: newUnit('u4', 'spa', 115, 10),
      u5: newUnit('u5', 'daycare', 140, 22),
      u6: newUnit('u6', 'coworking', 115, 31),
    };
    expect(synergySources(state, suite)).toEqual(['spa']);
    expect(synergySources(state, condo)).toEqual(['daycare']);
    expect(synergySources(state, office)).toEqual(['coworking']);
  });
});
