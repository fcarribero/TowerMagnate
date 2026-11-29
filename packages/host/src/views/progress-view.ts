import { milestoneCounts, reputationOf } from '@tower-magnate/engine';
import {
  MILESTONE_GROUPS,
  REPUTATION_SEGMENTS,
  type ProgressView,
  type TowerState,
} from '@tower-magnate/shared';

/** The tower's meta progress for the client. */
export function progressView(state: TowerState): ProgressView {
  const counts = milestoneCounts(state);
  return {
    milestones: MILESTONE_GROUPS.map((group) => ({
      group,
      count: counts[group],
      tier: state.progress?.milestones[group] ?? 0,
    })),
    reputation: REPUTATION_SEGMENTS.map((segment) => ({
      segment,
      value: reputationOf(state, segment),
    })),
  };
}
