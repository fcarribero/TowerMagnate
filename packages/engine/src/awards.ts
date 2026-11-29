import {
  AWARD_GROWTH_MIN_PEOPLE,
  AWARD_GROWTH_PERCENT,
  AWARD_IDS,
  AWARD_PRIZE_BY_STARS,
  AWARD_REPUTATION,
  AWARD_REPUTATION_NEEDED,
  type AwardId,
  type ReputationSegment,
  type TowerState,
} from '@tower-magnate/shared';
import { dateOfStep } from './calendar';
import { progressOf } from './milestones';
import { creditMoney } from './money';
import { emitNews } from './news';
import { populationOf } from './population';
import { addReputation, reputationOf } from './reputation';
import type { ScheduledHook } from './scheduler';
import type { StepContext } from './step';

const SEGMENT_OF_AWARD: Partial<Record<AwardId, ReputationSegment>> = {
  hotel: 'hotel',
  business: 'business',
  housing: 'residential',
};

/** The awards the tower earned over the month that just ended, in AWARD_IDS order. */
export function monthAwards(state: TowerState, population: number): AwardId[] {
  const month = state.progress?.month;
  return AWARD_IDS.filter((award) => {
    const segment = SEGMENT_OF_AWARD[award];
    if (segment !== undefined) return reputationOf(state, segment) >= AWARD_REPUTATION_NEEDED;
    if (award === 'growth') {
      if (month === undefined) return false;
      const gained = population - month.startPopulation;
      return (
        gained >= AWARD_GROWTH_MIN_PEOPLE &&
        gained * 100 >= month.startPopulation * AWARD_GROWTH_PERCENT
      );
    }
    return month !== undefined && month.net > 0;
  });
}

function holdCeremony(context: StepContext, population: number): void {
  const { state } = context;
  const won = monthAwards(state, population);
  const prize = AWARD_PRIZE_BY_STARS[state.stars] ?? 0;
  let paid = 0;
  for (const award of won) {
    paid += creditMoney(state, 'events', prize);
    const segment = SEGMENT_OF_AWARD[award];
    if (segment !== undefined) addReputation(state, segment, AWARD_REPUTATION);
  }
  const date = dateOfStep(state.step - 1);
  const progress = progressOf(state);
  progress.lastAwards = { year: date.year, month: date.month, won };
  progress.awardsWon = (progress.awardsWon ?? 0) + won.length;
  context.events.push(
    ...(won.length > 0
      ? emitNews(state, 'news.awardsWon', { params: { n: won.length, amount: paid } })
      : emitNews(state, 'news.awardsNone')),
  );
}

/**
 * Every day at 00:00 yesterday's result adds to the month. On the first of a month the awards of
 * the month that ended are handed out and a new month starts from today's population.
 */
export const awardsHook: ScheduledHook = {
  name: 'awards',
  schedule: { every: 'day', hour: 0, minute: 0 },
  run(context) {
    const { state } = context;
    const progress = progressOf(state);
    const yesterday = state.ledger.yesterday;
    if (progress.month !== undefined && yesterday !== undefined) {
      progress.month = {
        ...progress.month,
        net: progress.month.net + yesterday.income + yesterday.expense,
      };
    }
    if (dateOfStep(state.step).day !== 1 && progress.month !== undefined) return;
    const population = populationOf(state).total;
    if (progress.month !== undefined) holdCeremony(context, population);
    progress.month = { startPopulation: population, net: 0 };
  },
};
