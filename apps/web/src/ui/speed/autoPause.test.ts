import type { ClientEvent } from '@tower-magnate/shared';
import { afterEach, describe, expect, it } from 'vitest';
import { autoPauseTriggerOf, loadAutoPause, saveAutoPause, shouldAutoPause } from './autoPause';

const bomb: ClientEvent = {
  type: 'decisionOpened',
  step: 10,
  eventId: 'e1',
  kind: 'bomb',
  deadlineStep: 400,
  options: ['pay', 'refuse'],
};
const vip: ClientEvent = {
  type: 'news',
  step: 10,
  key: 'news.vipArrives',
  unitId: null,
  params: {},
};
const money: ClientEvent = {
  type: 'moneyChanged',
  step: 10,
  amount: 100,
  reason: 'rent',
  unitId: null,
};
const all = { bomb: true, fire: true, vip: true };

describe('autoPauseTriggerOf', () => {
  it('names the trigger of a bomb, a fire and the VIP arrival', () => {
    expect(autoPauseTriggerOf(bomb)).toBe('bomb');
    expect(autoPauseTriggerOf({ ...bomb, kind: 'fire' })).toBe('fire');
    expect(autoPauseTriggerOf(vip)).toBe('vip');
    expect(autoPauseTriggerOf(money)).toBeNull();
  });
});

describe('shouldAutoPause', () => {
  it('pauses only above x1, when not paused and when the trigger is on', () => {
    expect(shouldAutoPause(bomb, all, 5, false)).toBe(true);
    expect(shouldAutoPause(bomb, all, 1, false)).toBe(false);
    expect(shouldAutoPause(bomb, all, 20, true)).toBe(false);
    expect(shouldAutoPause(bomb, { ...all, bomb: false }, 20, false)).toBe(false);
    expect(shouldAutoPause(money, all, 20, false)).toBe(false);
  });
});

describe('loadAutoPause', () => {
  afterEach(() => window.localStorage.clear());

  it('starts with every trigger on and remembers changes', () => {
    expect(loadAutoPause()).toEqual(all);
    saveAutoPause({ ...all, vip: false });
    expect(loadAutoPause()).toEqual({ ...all, vip: false });
  });
});
