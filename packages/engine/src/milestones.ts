import {
  MILESTONE_GROUPS,
  MILESTONE_THRESHOLDS,
  createProgress,
  milestoneBonusPercent,
  milestoneGroupOf,
  milestoneTierFor,
  type MilestoneGroup,
  type NewsId,
  type ProgressState,
  type TowerState,
  type UnitType,
} from '@tower-magnate/shared';
import { STEPS_PER_MINUTE } from './calendar';
import { emitNews } from './news';
import type { SimulationSystem } from './step';

const MILESTONE_NEWS: Record<MilestoneGroup, NewsId> = {
  office: 'news.milestoneOffice',
  condo: 'news.milestoneCondo',
  hotel: 'news.milestoneHotel',
  food: 'news.milestoneFood',
  shop: 'news.milestoneShop',
};

/** The tower's progress, created on first use. */
export function progressOf(state: TowerState): ProgressState {
  state.progress ??= createProgress();
  return state.progress;
}

/** Built units of each milestone family. Sites under construction do not count. */
export function milestoneCounts(state: TowerState): Record<MilestoneGroup, number> {
  const counts = { office: 0, condo: 0, hotel: 0, food: 0, shop: 0 };
  for (const unit of Object.values(state.units)) {
    const group = milestoneGroupOf(unit.type);
    if (group !== null) counts[group] += 1;
  }
  return counts;
}

/** `amount` with the milestone bonus of the unit type's family, rounded down. */
export function withMilestoneBonus(state: TowerState, type: UnitType, amount: number): number {
  const group = milestoneGroupOf(type);
  if (group === null || amount <= 0) return amount;
  const percent = milestoneBonusPercent(state.progress?.milestones[group] ?? 0);
  return percent === 0 ? amount : Math.floor((amount * (100 + percent)) / 100);
}

/**
 * Once a game minute, a family whose built units meet a higher threshold than before reaches that
 * tier for good, and a notice names the count and the new bonus.
 */
export const milestoneSystem: SimulationSystem = (context) => {
  const { state } = context;
  if (state.step % STEPS_PER_MINUTE !== 0) return;
  const counts = milestoneCounts(state);
  for (const group of MILESTONE_GROUPS) {
    const reached = state.progress?.milestones[group] ?? 0;
    const tier = milestoneTierFor(counts[group]);
    if (tier <= reached) continue;
    const news = emitNews(state, MILESTONE_NEWS[group], {
      params: { n: MILESTONE_THRESHOLDS[tier - 1] ?? 0, m: milestoneBonusPercent(tier) },
    });
    // A notice held back by the rate limit leaves the tier for a later minute, so none goes unsaid.
    if (news.length === 0) continue;
    progressOf(state).milestones[group] = tier;
    context.events.push(...news);
  }
};
