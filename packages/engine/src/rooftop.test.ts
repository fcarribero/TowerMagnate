import type { EngineEvent } from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import { buildUnit } from './commands/build-unit';
import { isOpenAbove, setStructure } from './grid';
import { reputationOf } from './reputation';
import { rooftopHook, viewpointIncome } from './rooftop';
import { createTower } from './state';
import { newUnit } from './units';

describe('rooftop units', () => {
  it('need nothing built on the level above', () => {
    const state = createTower(1);
    setStructure(state.grid, 5, 0, 60, 'floor');
    expect(isOpenAbove(state.grid, 5, 10, 25)).toBe(true);
    setStructure(state.grid, 6, 20, 30, 'floor');
    expect(isOpenAbove(state.grid, 5, 10, 25)).toBe(false);
    expect(isOpenAbove(state.grid, 5, 31, 50)).toBe(true);
  });

  it('are refused under a floor', () => {
    const state = createTower(1);
    state.stars = 4;
    setStructure(state.grid, 4, 0, 60, 'floor');
    setStructure(state.grid, 5, 0, 60, 'floor');
    setStructure(state.grid, 6, 0, 60, 'floor');
    const command = { type: 'buildUnit', unitType: 'terrace', x: 10, level: 5 } as const;
    expect(buildUnit({ state }, command)).toEqual({ ok: false, error: 'ROOFTOP_ONLY' });
  });

  it('a viewpoint earns by population and a helipad adds reputation at 20:00', () => {
    expect(viewpointIncome(1_000)).toBe(2_000);
    expect(viewpointIncome(50_000)).toBe(20_000);
    const state = createTower(1);
    state.units = { u1: newUnit('u1', 'helipad', 10, 30), u2: newUnit('u2', 'viewpoint', 40, 30) };
    const context = { state, events: [] as EngineEvent[] };
    rooftopHook.run(context, { step: 0, dayNumber: 0, weekday: 0 });
    expect(reputationOf(state, 'hotel')).toBe(51);
    expect(reputationOf(state, 'business')).toBe(51);
  });
});
