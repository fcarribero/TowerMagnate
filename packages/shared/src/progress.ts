import type { PERSON_KINDS } from './people';
import type { StarRating, UnitType } from './units';

/**
 * Families of units that reach milestones together: every built unit of the family counts, and
 * the bonus raises the income of every unit in it.
 */
export const MILESTONE_GROUPS = ['office', 'condo', 'hotel', 'food', 'shop'] as const;
export type MilestoneGroup = (typeof MILESTONE_GROUPS)[number];

export const MILESTONE_GROUP_TYPES: Record<MilestoneGroup, readonly UnitType[]> = {
  office: ['office'],
  condo: ['condo'],
  hotel: ['single-room', 'double-room', 'suite'],
  food: ['fast-food', 'restaurant'],
  shop: ['retail-shop'],
};

/** Units of a family needed for each milestone tier, lowest first. */
export const MILESTONE_THRESHOLDS = [10, 25, 50, 100] as const;
/** Extra income of the family's units at each tier, in percent. Tier 0 has none. */
export const MILESTONE_BONUS_PERCENT = [5, 10, 15, 25] as const;

export function milestoneGroupOf(type: UnitType): MilestoneGroup | null {
  for (const group of MILESTONE_GROUPS) {
    if (MILESTONE_GROUP_TYPES[group].includes(type)) return group;
  }
  return null;
}

/** The extra income in percent for a family at `tier` (0 to 4). */
export function milestoneBonusPercent(tier: number): number {
  return tier <= 0
    ? 0
    : (MILESTONE_BONUS_PERCENT[Math.min(tier, MILESTONE_BONUS_PERCENT.length) - 1] ?? 0);
}

/** The tier a family with `count` units has reached: how many thresholds it meets. */
export function milestoneTierFor(count: number): number {
  return MILESTONE_THRESHOLDS.filter((threshold) => count >= threshold).length;
}

/** The three markets the tower has a reputation in. */
export const REPUTATION_SEGMENTS = ['hotel', 'business', 'residential'] as const;
export type ReputationSegment = (typeof REPUTATION_SEGMENTS)[number];

export const REPUTATION_START = 50;
export const REPUTATION_MAX = 100;
/** Share of the gap to where the grades point that a segment closes each day. */
export const REPUTATION_DAILY_SHARE = 0.2;
/** Upper bounds of the reputation words, lowest first; the last word goes up to 100. */
export const REPUTATION_LEVELS = [20, 40, 60, 80] as const;

const SEGMENT_OF_TYPE: Partial<Record<UnitType, ReputationSegment>> = {
  'single-room': 'hotel',
  'double-room': 'hotel',
  suite: 'hotel',
  office: 'business',
  'retail-shop': 'business',
  condo: 'residential',
};

export function reputationSegmentOf(type: UnitType): ReputationSegment | null {
  return SEGMENT_OF_TYPE[type] ?? null;
}

/** 0 (mala) to 4 (excelente): how many level bounds the value reaches. */
export function reputationLevelOf(value: number): number {
  return REPUTATION_LEVELS.filter((bound) => value >= bound).length;
}

/** What a city contract asks for. */
export const CONTRACT_KINDS = ['units', 'goodGrades', 'population', 'guests'] as const;
export type ContractKind = (typeof CONTRACT_KINDS)[number];

/** Contracts open at once. */
export const CONTRACTS_ACTIVE = 3;
/** Game days a contract stays open from the day it is offered. */
export const CONTRACT_DAYS = 7;
/** Reputation points a met contract gives its segment. */
export const CONTRACT_REPUTATION = 4;
/** Money a met contract pays, by the tower's rating (index 1 to 6). */
export const CONTRACT_REWARD_BY_STARS: readonly number[] = [
  0, 60_000, 150_000, 300_000, 600_000, 1_000_000, 1_500_000,
];
/** Unit types a "build more" contract can name. */
export const CONTRACT_UNIT_TYPES: readonly UnitType[] = [
  'office',
  'condo',
  'fast-food',
  'single-room',
  'double-room',
  'suite',
  'restaurant',
  'retail-shop',
];

/** A goal the city offers: meet `target` before `deadlineStep` to earn the reward. */
export interface Contract {
  id: number;
  kind: ContractKind;
  /** The unit type to build, for a `units` contract only. */
  unitType?: UnitType;
  /** Built units, good grades, population or rooms with guests, by kind. */
  target: number;
  reward: number;
  /** The segment whose reputation rises when the contract is met; null for none. */
  segment: ReputationSegment | null;
  deadlineStep: number;
}

/** The monthly awards, in the order the ceremony reads them. */
export const AWARD_IDS = ['hotel', 'business', 'housing', 'growth', 'profit'] as const;
export type AwardId = (typeof AWARD_IDS)[number];

/** Reputation a segment needs at the end of the month to win its award. */
export const AWARD_REPUTATION_NEEDED = 70;
/** Reputation points a segment award adds. */
export const AWARD_REPUTATION = 3;
/** The growth award needs this much more population than at the start of the month, in percent. */
export const AWARD_GROWTH_PERCENT = 10;
/** ...and at least this many more people. */
export const AWARD_GROWTH_MIN_PEOPLE = 100;
/** Money each award pays, by the tower's rating (index 1 to 6). */
export const AWARD_PRIZE_BY_STARS: readonly number[] = [
  0, 30_000, 75_000, 150_000, 300_000, 500_000, 750_000,
];

/** The awards handed out at the start of a month, for the month before. */
export interface AwardsResult {
  year: number;
  month: number;
  won: AwardId[];
}

/** The month under way, for the awards that compare it with its start. */
export interface MonthRecord {
  startPopulation: number;
  /** Income plus expenses of the days of this month that have ended. */
  net: number;
}

/** Loans go up and down in steps of this many dollars. */
export const LOAN_STEP = 500_000;
/** Interest charged every Monday on what is owed, in percent. */
export const LOAN_INTEREST_PERCENT = 2;
/** The most the tower may owe, by its rating (index 1 to 6). */
export const LOAN_LIMIT_BY_STARS: readonly number[] = [
  0, 1_000_000, 2_000_000, 4_000_000, 8_000_000, 12_000_000, 16_000_000,
];

/** The interest a Monday charges on `owed`, rounded up to whole dollars. */
export function loanInterestOf(owed: number): number {
  return Math.ceil((owed * LOAN_INTEREST_PERCENT) / 100);
}

/** Requests open at once. */
export const REQUESTS_OPEN = 2;
/** Game days a request stays open. */
export const REQUEST_DAYS = 5;
/** Reputation points a met request adds to its segment. */
export const REQUEST_REPUTATION = 5;

/**
 * What people of the tower may ask for: `asker` people want a `wants` unit once the tower has at
 * least `when.atLeast` units of `when.type` and none of what they want.
 */
export interface RequestRule {
  wants: UnitType;
  asker: (typeof PERSON_KINDS)[number];
  segment: ReputationSegment;
  minStars: StarRating;
  when: { type: UnitType; atLeast: number };
}

export const REQUEST_RULES: readonly RequestRule[] = [
  {
    wants: 'garden',
    asker: 'resident',
    segment: 'residential',
    minStars: 1,
    when: { type: 'condo', atLeast: 2 },
  },
  {
    wants: 'fast-food',
    asker: 'officeWorker',
    segment: 'business',
    minStars: 1,
    when: { type: 'office', atLeast: 3 },
  },
  {
    wants: 'gym',
    asker: 'resident',
    segment: 'residential',
    minStars: 2,
    when: { type: 'condo', atLeast: 4 },
  },
  {
    wants: 'coworking',
    asker: 'officeWorker',
    segment: 'business',
    minStars: 2,
    when: { type: 'office', atLeast: 6 },
  },
  {
    wants: 'daycare',
    asker: 'resident',
    segment: 'residential',
    minStars: 3,
    when: { type: 'condo', atLeast: 8 },
  },
  {
    wants: 'restaurant',
    asker: 'officeWorker',
    segment: 'business',
    minStars: 3,
    when: { type: 'office', atLeast: 10 },
  },
  {
    wants: 'spa',
    asker: 'hotelGuest',
    segment: 'hotel',
    minStars: 3,
    when: { type: 'suite', atLeast: 3 },
  },
  {
    wants: 'medical-center',
    asker: 'officeWorker',
    segment: 'business',
    minStars: 3,
    when: { type: 'office', atLeast: 10 },
  },
];

/** A unit some person of the tower asked for. */
export interface PersonRequest {
  id: number;
  wants: UnitType;
  /** Person number of who asked, for the balloon over them; null when nobody of the kind was in. */
  asker: number | null;
  segment: ReputationSegment;
  deadlineStep: number;
}

/** Visitors who stay a few days and judge part of the tower. */
export const STORY_KINDS = ['critic', 'inspector', 'influencer'] as const;
export type StoryKind = (typeof STORY_KINDS)[number];

/** Game days a visit lasts. */
export const STORY_DAYS = 3;
/** Chance in percent that a visitor comes on a Monday when none is visiting. */
export const STORY_WEEKLY_CHANCE_PERCENT = 50;
/** Reputation a pleased critic or influencer adds, and what a displeased one takes away. */
export const STORY_REPUTATION_GAIN = 10;
export const STORY_REPUTATION_LOSS = 6;
/** The inspector is pleased while at most this share of graded units is graded poor, in percent. */
export const STORY_INSPECTOR_MAX_POOR_PERCENT = 20;
/** Grant of a pleased inspector and fine of a displeased one, by rating (index 1 to 6). */
export const STORY_INSPECTOR_GRANT_BY_STARS: readonly number[] = [
  0, 50_000, 100_000, 200_000, 400_000, 600_000, 800_000,
];
export const STORY_INSPECTOR_FINE_BY_STARS: readonly number[] = [
  0, 25_000, 50_000, 100_000, 200_000, 300_000, 400_000,
];
/** The influencer is pleased when food venues and shops averaged this many customers yesterday. */
export const STORY_INFLUENCER_VISITS = 35;

/** A visit under way. */
export interface Story {
  kind: StoryKind;
  startStep: number;
  /** The 09:00 the visitor gives the verdict. */
  endStep: number;
}

/**
 * Meta progress of the tower: what the player has earned beyond stars. Every part is optional so
 * saves made before a part existed load with it empty.
 */
export interface ProgressState {
  /** Milestone tier reached by each family, 1 to 4; a missing family has none. Tiers never drop. */
  milestones: Partial<Record<MilestoneGroup, number>>;
  /** Reputation of each segment, 0 to 100; a missing segment is at REPUTATION_START. */
  reputation?: Partial<Record<ReputationSegment, number>>;
  /** Open city contracts, oldest first. */
  contracts?: Contract[];
  /** Id of the next contract offered. */
  nextContractId?: number;
  /** Contracts met so far. */
  contractsDone?: number;
  /** The month under way; missing until the first 00:00 with progress. */
  month?: MonthRecord;
  /** The last ceremony; missing until the first one. */
  lastAwards?: AwardsResult;
  /** Awards won so far. */
  awardsWon?: number;
  /** What the tower owes the bank; missing or 0 with no loan. */
  loan?: number;
  /** Open requests of the tower's people, oldest first. */
  requests?: PersonRequest[];
  nextRequestId?: number;
  /** Requests met so far. */
  requestsDone?: number;
  /** The visit under way; missing when nobody is visiting. */
  story?: Story;
  /** Visits that ended so far. */
  storiesDone?: number;
}

export function createProgress(): ProgressState {
  return { milestones: {} };
}
