import type { ClientEvent } from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import { endsSkip, skipEndStep } from './skipAhead';

const HOUR = 360;
const DAY = 24 * HOUR;

describe('skipEndStep', () => {
  it('ends at 07:00 today before 07:00 and at 07:00 tomorrow after it', () => {
    expect(skipEndStep('morning', 2 * HOUR)).toBe(7 * HOUR);
    expect(skipEndStep('morning', 7 * HOUR)).toBe(DAY + 7 * HOUR);
    expect(skipEndStep('morning', DAY + 20 * HOUR)).toBe(2 * DAY + 7 * HOUR);
  });

  it('ends at the next Monday 00:00, a week later on a Monday', () => {
    expect(skipEndStep('monday', 0)).toBe(7 * DAY);
    expect(skipEndStep('monday', 3 * DAY + 5)).toBe(7 * DAY);
    expect(skipEndStep('monday', 7 * DAY)).toBe(14 * DAY);
  });

  it('has no end step for the next event', () => {
    expect(skipEndStep('event', 100)).toBeNull();
  });
});

describe('endsSkip', () => {
  it('ends on a decision, a new rating and the VIP, not on money', () => {
    const decision: ClientEvent = {
      type: 'decisionOpened',
      step: 1,
      eventId: 'e1',
      kind: 'fire',
      deadlineStep: 2,
      options: ['helicopter', 'burn'],
    };
    expect(endsSkip(decision)).toBe(true);
    expect(endsSkip({ type: 'starsChanged', step: 1, stars: 2 })).toBe(true);
    expect(
      endsSkip({ type: 'news', step: 1, key: 'news.vipArrives', unitId: null, params: {} }),
    ).toBe(true);
    expect(
      endsSkip({ type: 'moneyChanged', step: 1, amount: 5, reason: 'rent', unitId: null }),
    ).toBe(false);
  });
});
