import {
  createProgress,
  MILESTONE_GROUPS,
  MILESTONE_THRESHOLDS,
  REPUTATION_MAX,
  REPUTATION_SEGMENTS,
  AWARD_IDS,
  CONTRACT_KINDS,
  STORY_KINDS,
  UNIT_TYPES,
  type Contract,
  type PersonRequest,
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
  if (Array.isArray(raw.contracts)) progress.contracts = raw.contracts.flatMap(readContract);
  if (isCount(raw.nextContractId)) progress.nextContractId = raw.nextContractId;
  if (isCount(raw.contractsDone)) progress.contractsDone = raw.contractsDone;
  if (isCount(raw.awardsWon)) progress.awardsWon = raw.awardsWon;
  if (isCount(raw.loan) && raw.loan > 0) progress.loan = raw.loan;
  if (Array.isArray(raw.requests)) progress.requests = raw.requests.flatMap(readRequest);
  if (isCount(raw.nextRequestId)) progress.nextRequestId = raw.nextRequestId;
  if (isCount(raw.requestsDone)) progress.requestsDone = raw.requestsDone;
  if (isCount(raw.storiesDone)) progress.storiesDone = raw.storiesDone;
  const story = raw.story;
  if (
    isRecord(story) &&
    (STORY_KINDS as readonly unknown[]).includes(story.kind) &&
    isCount(story.startStep) &&
    isCount(story.endStep)
  ) {
    progress.story = {
      kind: story.kind as (typeof STORY_KINDS)[number],
      startStep: story.startStep,
      endStep: story.endStep,
    };
  }
  const month = raw.month;
  if (isRecord(month) && isCount(month.startPopulation) && Number.isSafeInteger(month.net)) {
    progress.month = { startPopulation: month.startPopulation, net: month.net as number };
  }
  const last = raw.lastAwards;
  const validDate =
    isRecord(last) &&
    isCount(last.year) &&
    last.year >= 1 &&
    isCount(last.month) &&
    last.month >= 1 &&
    last.month <= 12;
  if (validDate && isRecord(last) && Array.isArray(last.won)) {
    progress.lastAwards = {
      year: last.year as number,
      month: last.month as number,
      won: last.won.filter((id): id is (typeof AWARD_IDS)[number] =>
        (AWARD_IDS as readonly unknown[]).includes(id),
      ),
    };
  }
  return { progress };
}

function isCount(value: unknown): value is number {
  return Number.isInteger(value) && (value as number) >= 0;
}

function readRequest(raw: unknown): PersonRequest[] {
  if (!isRecord(raw)) return [];
  const { id, wants, asker, segment, deadlineStep } = raw;
  const valid =
    isCount(id) &&
    (UNIT_TYPES as readonly unknown[]).includes(wants) &&
    (asker === null || isCount(asker)) &&
    (REPUTATION_SEGMENTS as readonly unknown[]).includes(segment) &&
    isCount(deadlineStep);
  if (!valid) return [];
  return [
    {
      id,
      wants: wants as PersonRequest['wants'],
      asker: asker as number | null,
      segment: segment as PersonRequest['segment'],
      deadlineStep,
    },
  ];
}

function readContract(raw: unknown): Contract[] {
  if (!isRecord(raw)) return [];
  const { id, kind, unitType, target, reward, segment, deadlineStep } = raw;
  const valid =
    isCount(id) &&
    (CONTRACT_KINDS as readonly unknown[]).includes(kind) &&
    (unitType === undefined || (UNIT_TYPES as readonly unknown[]).includes(unitType)) &&
    isCount(target) &&
    isCount(reward) &&
    (segment === null || (REPUTATION_SEGMENTS as readonly unknown[]).includes(segment)) &&
    isCount(deadlineStep);
  if (!valid) return [];
  return [
    {
      id,
      kind: kind as Contract['kind'],
      ...(unitType === undefined ? {} : { unitType: unitType as Contract['unitType'] }),
      target,
      reward,
      segment: segment as Contract['segment'],
      deadlineStep,
    },
  ];
}
