import {
  REPUTATION_DAILY_SHARE,
  REPUTATION_MAX,
  REPUTATION_SEGMENTS,
  REPUTATION_START,
  reputationSegmentOf,
  type ReputationSegment,
  type TowerState,
  type UnitType,
} from '@tower-magnate/shared';
import { progressOf } from './milestones';
import type { ScheduledHook } from './scheduler';

/** The reputation of a segment, 0 to 100; 50 until anything moved it. */
export function reputationOf(state: TowerState, segment: ReputationSegment): number {
  return state.progress?.reputation?.[segment] ?? REPUTATION_START;
}

function clampReputation(value: number): number {
  return Math.min(REPUTATION_MAX, Math.max(0, Math.round(value)));
}

/** Moves a segment's reputation by `amount` points, staying within 0 and 100. */
export function addReputation(state: TowerState, segment: ReputationSegment, amount: number): void {
  const progress = progressOf(state);
  progress.reputation ??= {};
  progress.reputation[segment] = clampReputation(reputationOf(state, segment) + amount);
}

/**
 * How much more often interested people come to a unit of `type`: 0.5 at reputation 0, 1 at 50
 * and 1.5 at 100. Units outside the segments are not affected.
 */
export function reputationDemandFactor(state: TowerState, type: UnitType): number {
  const segment = reputationSegmentOf(type);
  if (segment === null) return 1;
  return 0.5 + reputationOf(state, segment) / REPUTATION_MAX;
}

/**
 * Where the grades of a segment point: 50 with no graded unit, 100 with all graded good and 0
 * with all graded poor.
 */
export function reputationTarget(state: TowerState, segment: ReputationSegment): number {
  let graded = 0;
  let score = 0;
  for (const unit of Object.values(state.units)) {
    if (unit.evaluation === null || reputationSegmentOf(unit.type) !== segment) continue;
    graded += 1;
    if (unit.evaluation === 'good') score += 1;
    if (unit.evaluation === 'poor') score -= 1;
  }
  return graded === 0 ? REPUTATION_START : REPUTATION_START + (REPUTATION_START * score) / graded;
}

/**
 * Every day at 00:00 each segment moves a share of the way toward where its grades point, at
 * least one point while it is not there, so a week of steady grades brings it most of the way.
 */
export const reputationHook: ScheduledHook = {
  name: 'reputation',
  schedule: { every: 'day', hour: 0, minute: 0 },
  run(context) {
    const { state } = context;
    for (const segment of REPUTATION_SEGMENTS) {
      const current = reputationOf(state, segment);
      const gap = reputationTarget(state, segment) - current;
      if (Math.abs(gap) < 1) continue;
      const move = gap * REPUTATION_DAILY_SHARE;
      addReputation(state, segment, Math.abs(move) < 1 ? Math.sign(gap) : move);
    }
  },
};
