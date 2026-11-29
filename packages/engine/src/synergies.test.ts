import { describe, expect, it } from 'vitest';
import { computeAppraisal } from './appraisal';
import { createTower } from './state';
import { synergyPercent, synergySources } from './synergies';
import { newUnit } from './units';

describe('synergies', () => {
  it('lift a condo with a gym within 2 floors and 30 columns', () => {
    const state = createTower(1);
    const condo = newUnit('u1', 'condo', 100, 5);
    state.units = { u1: condo };
    expect(synergySources(state, condo)).toEqual([]);
    const before = computeAppraisal(state, condo);

    // The gym spans columns 131 to 145: a gap of 15 columns after the condo, which ends at 115.
    state.units.u2 = newUnit('u2', 'gym', 131, 7);
    expect(synergySources(state, condo)).toEqual(['gym']);
    expect(synergyPercent(state, condo)).toBe(10);
    expect(computeAppraisal(state, condo)).toBeGreaterThan(before);
  });

  it('ignore a gym too far up or too far to the side, and other unit types', () => {
    const state = createTower(1);
    const condo = newUnit('u1', 'condo', 100, 5);
    const office = newUnit('u4', 'office', 120, 5);
    state.units = {
      u1: condo,
      u2: newUnit('u2', 'gym', 100, 8),
      u3: newUnit('u3', 'gym', 147, 5),
      u4: office,
    };
    expect(synergySources(state, condo)).toEqual([]);
    expect(synergySources(state, office)).toEqual([]);
  });

  it('count one gym type once however many are near', () => {
    const state = createTower(1);
    const condo = newUnit('u1', 'condo', 100, 5);
    state.units = {
      u1: condo,
      u2: newUnit('u2', 'gym', 120, 5),
      u3: newUnit('u3', 'gym', 120, 6),
    };
    expect(synergyPercent(state, condo)).toBe(10);
  });
});
