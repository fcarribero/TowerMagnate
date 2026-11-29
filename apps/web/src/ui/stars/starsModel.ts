import {
  MILESTONE_THRESHOLDS,
  milestoneBonusPercent,
  STAR_POPULATION_THRESHOLDS,
  type MilestoneView,
  type StarRating,
  type StarRequirementView,
} from '@tower-magnate/shared';
import { t, type StringKey } from '../strings';

export interface NextStep {
  titleLabel: StringKey;
  /** The next rank in stars, or null when the next rank is Torre. */
  rank: number | null;
  requirement: StringKey;
  targetPopulation: number;
}

export interface StarsView {
  currentLabel: StringKey;
  /** Null at the top rank. */
  next: NextStep | null;
}

export function currentRankLabel(stars: StarRating): StringKey {
  if (stars === 6) {
    return 'window.stars.currentTower';
  }
  return stars === 1 ? 'window.stars.currentOne' : 'window.stars.current';
}

export function starsView(stars: StarRating): StarsView {
  if (stars === 6) {
    return { currentLabel: currentRankLabel(stars), next: null };
  }
  const targetPopulation = STAR_POPULATION_THRESHOLDS[stars];
  if (stars === 5) {
    return {
      currentLabel: currentRankLabel(stars),
      next: {
        titleLabel: 'window.stars.nextTower',
        rank: null,
        requirement: 'stars.req.tower',
        targetPopulation,
      },
    };
  }
  const rank = stars + 1;
  return {
    currentLabel: currentRankLabel(stars),
    next: {
      titleLabel: 'window.stars.next',
      rank,
      requirement: `stars.req.${rank}` as StringKey,
      targetPopulation,
    },
  };
}

/** One line of the next-star checklist. */
export interface ChecklistItem {
  label: StringKey;
  /** Filled in the label: the population and the target on the population line. */
  params: Record<string, string | number>;
  met: boolean;
}

/**
 * Everything the next rank needs, population first, each with whether the tower meets it now.
 * Empty at the top rank.
 */
export function nextStarChecklist(
  stars: StarRating,
  population: number,
  requirements: readonly StarRequirementView[],
  formatCount: (n: number) => string,
): ChecklistItem[] {
  if (stars === 6) {
    return [];
  }
  const target = STAR_POPULATION_THRESHOLDS[stars];
  return [
    {
      label: 'stars.check.population',
      params: { n: formatCount(Math.min(population, target)), target: formatCount(target) },
      met: population >= target,
    },
    ...requirements.map((item) => ({
      label: `stars.check.${item.requirement}` as StringKey,
      params: {},
      met: item.met,
    })),
  ];
}

/** One line of the milestones list. */
export interface MilestoneLine {
  label: StringKey;
  params: Record<string, string | number>;
}

/**
 * Each family's built units against its next threshold and the bonus it already earned, or the
 * top bonus once the last threshold is met.
 */
export function milestoneLines(milestones: readonly MilestoneView[]): MilestoneLine[] {
  return milestones.map(({ group, count, tier }): MilestoneLine => {
    const name = t(`window.stars.group.${group}` as StringKey);
    const bonus = milestoneBonusPercent(tier);
    const next: number | undefined = MILESTONE_THRESHOLDS[tier];
    return next === undefined
      ? { label: 'window.stars.milestoneMax', params: { name, count, bonus } }
      : { label: 'window.stars.milestone', params: { name, count, next, bonus } };
  });
}

/** Share of the target reached, from 0 to 1. */
export function populationProgress(population: number, target: number): number {
  return Math.min(1, Math.max(0, population / target));
}
