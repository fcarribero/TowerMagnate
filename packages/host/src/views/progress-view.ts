import {
  contractProgress,
  loanLimit,
  loanOwed,
  milestoneCounts,
  reputationOf,
  storyOutlook,
} from '@tower-magnate/engine';
import {
  MILESTONE_GROUPS,
  REPUTATION_SEGMENTS,
  type ProgressView,
  type TowerState,
} from '@tower-magnate/shared';

/** The tower's meta progress for the client. */
export function progressView(state: TowerState, population: number): ProgressView {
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
    contracts: (state.progress?.contracts ?? []).map((contract) => ({
      ...contract,
      current: contractProgress(state, contract, population),
    })),
    contractsDone: state.progress?.contractsDone ?? 0,
    ...(state.progress?.lastAwards === undefined ? {} : { lastAwards: state.progress.lastAwards }),
    awardsWon: state.progress?.awardsWon ?? 0,
    loan: { owed: loanOwed(state), limit: loanLimit(state) },
    requests: (state.progress?.requests ?? []).map((request) => ({
      id: request.id,
      wants: request.wants,
      asker: request.asker === null ? null : `p${request.asker}`,
      deadlineStep: request.deadlineStep,
    })),
    requestsDone: state.progress?.requestsDone ?? 0,
    ...(state.progress?.story === undefined
      ? {}
      : {
          story: {
            kind: state.progress.story.kind,
            endStep: state.progress.story.endStep,
            pleased: storyOutlook(state, state.progress.story.kind),
          },
        }),
    storiesDone: state.progress?.storiesDone ?? 0,
  };
}
