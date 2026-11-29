import {
  createProgress,
  MILESTONE_GROUPS,
  MILESTONE_THRESHOLDS,
  REPUTATION_MAX,
  REPUTATION_SEGMENTS,
  type ProgressState,
} from '@tower-magnate/shared';
import { isRecord } from './errors';

/**
 * Progress is an optional part: a save without it has earned nothing yet. Parts that do not read
 * as expected are dropped, never fatal, since they only add to the game.
 */
export function readProgress(raw: unknown): { progress?: ProgressState } {
  if (!isRecord(raw)) return {};
  const progress = createProgress();
  if (isRecord(raw.milestones)) {
    for (const group of MILESTONE_GROUPS) {
      const tier = raw.milestones[group];
      if (Number.isInteger(tier) && (tier as number) >= 1) {
        progress.milestones[group] = Math.min(tier as number, MILESTONE_THRESHOLDS.length);
      }
    }
  }
  if (isRecord(raw.reputation)) {
    const reputation: NonNullable<ProgressState['reputation']> = {};
    for (const segment of REPUTATION_SEGMENTS) {
      const value = raw.reputation[segment];
      if (
        Number.isInteger(value) &&
        (value as number) >= 0 &&
        (value as number) <= REPUTATION_MAX
      ) {
        reputation[segment] = value as number;
      }
    }
    progress.reputation = reputation;
  }
  return { progress };
}
