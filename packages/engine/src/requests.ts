import {
  PERSON_KINDS,
  REQUEST_DAYS,
  REQUEST_RULES,
  REQUEST_REPUTATION,
  REQUESTS_OPEN,
  type PersonRequest,
  type RequestRule,
  type TowerState,
  type UnitType,
} from '@tower-magnate/shared';
import { STEPS_PER_HOUR } from './calendar';
import { STEPS_PER_DAY } from './clock';
import { keyedHash } from './couriers';
import { progressOf } from './milestones';
import { emitNews } from './news';
import { addReputation } from './reputation';
import type { ScheduledHook } from './scheduler';
import type { SimulationSystem } from './step';

const REQUEST_SALT = 0x72657175;

function countUnits(state: TowerState, type: UnitType): number {
  let count = 0;
  for (const unit of Object.values(state.units)) if (unit.type === type) count += 1;
  return count;
}

/** Whether the tower is in the shape a rule asks about and lacks what it wants. */
function ruleApplies(state: TowerState, rule: RequestRule): boolean {
  return (
    state.stars >= rule.minStars &&
    countUnits(state, rule.wants) === 0 &&
    countUnits(state, rule.when.type) >= rule.when.atLeast
  );
}

/** Someone of the asking kind who is in the tower now, picked by a hash; null when nobody is. */
function askerOf(state: TowerState, rule: RequestRule, salt: number): number | null {
  const kind = PERSON_KINDS.indexOf(rule.asker);
  const pool = state.people;
  const candidates: number[] = [];
  for (let slot = 0; slot < pool.id.length; slot++) {
    if (pool.kind[slot] === kind) candidates.push(pool.id[slot] as number);
  }
  if (candidates.length === 0) return null;
  return candidates[salt % candidates.length] ?? null;
}

/**
 * Every day at 08:00 requests past their deadline are dropped, then, while fewer than
 * REQUESTS_OPEN are open, one person asks for a unit the tower lacks. The pick uses a hash of the
 * day, never the simulation's random stream.
 */
export const requestsHook: ScheduledHook = {
  name: 'requests',
  schedule: { every: 'day', hour: 8, minute: 0 },
  run(context, occurrence) {
    const { state } = context;
    const progress = progressOf(state);
    const open = (progress.requests ?? []).filter((request) => request.deadlineStep > state.step);
    progress.requests = open;
    if (open.length >= REQUESTS_OPEN) return;
    const wanted = new Set(open.map((request) => request.wants));
    const rules = REQUEST_RULES.filter(
      (rule) => !wanted.has(rule.wants) && ruleApplies(state, rule),
    );
    if (rules.length === 0) return;
    const roll = keyedHash(REQUEST_SALT, occurrence.dayNumber);
    const rule = rules[roll % rules.length] as RequestRule;
    const id = progress.nextRequestId ?? 1;
    const request: PersonRequest = {
      id,
      wants: rule.wants,
      asker: askerOf(state, rule, keyedHash(REQUEST_SALT, occurrence.dayNumber, 1)),
      segment: rule.segment,
      deadlineStep: state.step + REQUEST_DAYS * STEPS_PER_DAY,
    };
    progress.nextRequestId = id + 1;
    progress.requests = [...open, request];
    context.events.push(...emitNews(state, 'news.requestNew'));
  },
};

function isInTower(state: TowerState, person: number): boolean {
  return state.people.id.includes(person);
}

/**
 * A request whose asker is not in the tower now gets someone else of the same kind who is, so a
 * balloon stays on screen while people come and go.
 */
function refreshAskers(state: TowerState, requests: readonly PersonRequest[]): void {
  const hour = Math.floor(state.step / STEPS_PER_HOUR);
  let changed = false;
  const next = requests.map((request) => {
    if (request.asker !== null && isInTower(state, request.asker)) return request;
    const rule = REQUEST_RULES.find((candidate) => candidate.wants === request.wants);
    if (rule === undefined) return request;
    const asker = askerOf(state, rule, keyedHash(REQUEST_SALT, request.id, hour));
    if (asker === request.asker) return request;
    changed = true;
    return { ...request, asker };
  });
  if (changed) progressOf(state).requests = next;
}

/**
 * Once a game hour, a request whose unit now stands in the tower is met and adds reputation; the
 * others find an asker in the tower if theirs left.
 */
export const requestSystem: SimulationSystem = (context) => {
  const { state } = context;
  if (state.step % STEPS_PER_HOUR !== 0) return;
  const requests = state.progress?.requests;
  if (requests === undefined || requests.length === 0) return;
  refreshAskers(state, requests);
  const current = state.progress?.requests ?? requests;
  const met = current.filter((request) => countUnits(state, request.wants) > 0);
  if (met.length === 0) return;
  const progress = progressOf(state);
  progress.requests = current.filter((request) => !met.includes(request));
  progress.requestsDone = (progress.requestsDone ?? 0) + met.length;
  for (const request of met) addReputation(state, request.segment, REQUEST_REPUTATION);
  context.events.push(...emitNews(state, 'news.requestDone', { params: { n: met.length } }));
};
