import { STEPS_PER_HOUR } from '@tower-magnate/engine/calendar';
import type { ClientEvent } from '@tower-magnate/shared';
import { isAlertKey } from '../notices/noticeModel';
import type { StringKey } from '../strings';
import { autoPauseTriggerOf } from './autoPause';

/** Where "avanzar hasta" can run the game to. */
export const SKIP_TARGETS = ['morning', 'monday', 'event'] as const;
export type SkipTarget = (typeof SKIP_TARGETS)[number];

export const SKIP_LABELS: Record<SkipTarget, StringKey> = {
  morning: 'ui.skip.morning',
  monday: 'ui.skip.monday',
  event: 'ui.skip.event',
};

/** The speed the game runs at while skipping ahead. */
export const SKIP_SPEED = 20;

const STEPS_PER_DAY = 24 * STEPS_PER_HOUR;
const STEPS_PER_WEEK = 7 * STEPS_PER_DAY;
const MORNING_STEP = 7 * STEPS_PER_HOUR;

/**
 * The step a skip to `target` ends at, always after `step`: the next 07:00 or the next Monday
 * 00:00 (step 0 is a Monday). Null for a skip that ends on the next event instead.
 */
export function skipEndStep(target: SkipTarget, step: number): number | null {
  if (target === 'morning') {
    const today = Math.floor(step / STEPS_PER_DAY) * STEPS_PER_DAY + MORNING_STEP;
    return today > step ? today : today + STEPS_PER_DAY;
  }
  if (target === 'monday') {
    return (Math.floor(step / STEPS_PER_WEEK) + 1) * STEPS_PER_WEEK;
  }
  return null;
}

/**
 * Whether an event ends any skip: a decision, a new rating, an alert, or anything that the
 * automatic pause knows about, whether or not the player turned it on.
 */
export function endsSkip(event: ClientEvent): boolean {
  switch (event.type) {
    case 'decisionOpened':
    case 'starsChanged':
    case 'disaster':
    case 'weddingCompleted':
      return true;
    case 'news':
      return isAlertKey(event.key) || autoPauseTriggerOf(event) !== null;
    default:
      return false;
  }
}
