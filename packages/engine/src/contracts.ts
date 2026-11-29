import {
  CONTRACT_DAYS,
  CONTRACT_REPUTATION,
  CONTRACT_REWARD_BY_STARS,
  CONTRACT_UNIT_TYPES,
  CONTRACTS_ACTIVE,
  UNIT_CATALOG,
  type Contract,
  type ContractKind,
  type ReputationSegment,
  type TowerState,
  type UnitType,
  reputationSegmentOf,
} from '@tower-magnate/shared';
import { STEPS_PER_HOUR } from './calendar';
import { STEPS_PER_DAY } from './clock';
import { keyedHash } from './couriers';
import { progressOf } from './milestones';
import { creditMoney } from './money';
import { emitNews } from './news';
import { populationOf } from './population';
import { addReputation } from './reputation';
import type { ScheduledHook } from './scheduler';
import type { SimulationSystem, StepContext } from './step';
import { isHotelRoomType } from './units';

const CONTRACT_SALT = 0x636f6e74;

function countUnits(state: TowerState, type: UnitType): number {
  let count = 0;
  for (const unit of Object.values(state.units)) if (unit.type === type) count += 1;
  return count;
}

function goodUnits(state: TowerState): number {
  let count = 0;
  for (const unit of Object.values(state.units)) if (unit.evaluation === 'good') count += 1;
  return count;
}

function gradedUnits(state: TowerState): number {
  let count = 0;
  for (const unit of Object.values(state.units)) if (unit.evaluation !== null) count += 1;
  return count;
}

function hotelRooms(state: TowerState): number {
  let count = 0;
  for (const unit of Object.values(state.units)) if (isHotelRoomType(unit.type)) count += 1;
  return count;
}

/** Hotel rooms with a stay going on now. */
function roomsWithGuests(state: TowerState): number {
  let count = 0;
  for (const unit of Object.values(state.units)) {
    if (unit.hotel !== null && unit.hotel.stayEndStep !== null) count += 1;
  }
  return count;
}

/**
 * Where a contract stands now, in the same unit as its target. Pass the population when it is
 * already known, so it is not counted again.
 */
export function contractProgress(
  state: TowerState,
  contract: Contract,
  population?: number,
): number {
  switch (contract.kind) {
    case 'units':
      return contract.unitType === undefined ? 0 : countUnits(state, contract.unitType);
    case 'goodGrades':
      return goodUnits(state);
    case 'population':
      return population ?? populationOf(state).total;
    case 'guests':
      return roomsWithGuests(state);
  }
}

function roundUp(value: number, step: number): number {
  return Math.ceil(value / step) * step;
}

/** The kinds that make sense for this tower now. */
function possibleKinds(state: TowerState): ContractKind[] {
  const kinds: ContractKind[] = ['units', 'population'];
  if (gradedUnits(state) >= 3) kinds.push('goodGrades');
  if (hotelRooms(state) >= 4) kinds.push('guests');
  return kinds;
}

/**
 * A new contract for the tower as it is today, drawn from a hash of the day and the contract
 * number so it never touches the simulation's random stream. Null when nothing fits.
 */
export function drawContract(state: TowerState, id: number, day: number): Contract | null {
  const taken = new Set((state.progress?.contracts ?? []).map((contract) => contractKey(contract)));
  const kinds = possibleKinds(state);
  const unlocked = CONTRACT_UNIT_TYPES.filter(
    (type) => UNIT_CATALOG[type].unlockStars <= state.stars,
  );
  for (let attempt = 0; attempt < 16; attempt++) {
    const roll = keyedHash(CONTRACT_SALT, day, id, attempt);
    const kind = kinds[roll % kinds.length] as ContractKind;
    const extra = 2 + ((roll >>> 8) % 4);
    let contract: Omit<Contract, 'id' | 'reward' | 'deadlineStep'>;
    if (kind === 'units') {
      const unitType = unlocked[(roll >>> 16) % unlocked.length];
      if (unitType === undefined) continue;
      contract = {
        kind,
        unitType,
        target: countUnits(state, unitType) + extra,
        segment: reputationSegmentOf(unitType),
      };
    } else if (kind === 'population') {
      const population = populationOf(state).total;
      contract = {
        kind,
        target: roundUp(population * 1.2 + 50, 50),
        segment: null,
      };
    } else if (kind === 'goodGrades') {
      contract = { kind, target: goodUnits(state) + extra, segment: segmentForGrades(roll) };
    } else {
      const target = Math.min(hotelRooms(state), roomsWithGuests(state) + extra);
      if (target <= roomsWithGuests(state)) continue;
      contract = { kind, target, segment: 'hotel' };
    }
    if (taken.has(contractKey(contract))) continue;
    return {
      ...contract,
      id,
      reward: CONTRACT_REWARD_BY_STARS[state.stars] ?? 0,
      deadlineStep: (day + CONTRACT_DAYS) * STEPS_PER_DAY,
    };
  }
  return null;
}

function segmentForGrades(roll: number): ReputationSegment {
  const segments: ReputationSegment[] = ['business', 'residential', 'hotel'];
  return segments[(roll >>> 24) % segments.length] as ReputationSegment;
}

/** Two contracts with the same key would ask for the same thing. */
function contractKey(contract: Pick<Contract, 'kind' | 'unitType'>): string {
  return `${contract.kind}:${contract.unitType ?? ''}`;
}

/**
 * Every day at 00:00 contracts past their deadline end unmet, then empty places fill with new
 * contracts up to CONTRACTS_ACTIVE.
 */
export const contractsHook: ScheduledHook = {
  name: 'contracts',
  schedule: { every: 'day', hour: 0, minute: 0 },
  run(context, occurrence) {
    const { state } = context;
    const progress = progressOf(state);
    const active = progress.contracts ?? [];
    const kept = active.filter((contract) => contract.deadlineStep > state.step);
    if (kept.length < active.length) {
      context.events.push(...emitNews(state, 'news.contractFailed'));
    }
    let nextId = progress.nextContractId ?? 1;
    let added = 0;
    progress.contracts = kept;
    while (progress.contracts.length < CONTRACTS_ACTIVE) {
      const contract = drawContract(state, nextId, occurrence.dayNumber);
      if (contract === null) break;
      nextId += 1;
      added += 1;
      progress.contracts = [...progress.contracts, contract];
    }
    progress.nextContractId = nextId;
    if (added > 0)
      context.events.push(...emitNews(state, 'news.contractNew', { params: { n: added } }));
  },
};

/** Pays every met contract and says so in one notice with the total. */
function complete(context: StepContext, met: readonly Contract[]): void {
  const { state } = context;
  let paid = 0;
  for (const contract of met) {
    paid += creditMoney(state, 'events', contract.reward);
    if (contract.segment !== null) addReputation(state, contract.segment, CONTRACT_REPUTATION);
  }
  const progress = progressOf(state);
  progress.contractsDone = (progress.contractsDone ?? 0) + met.length;
  context.events.push(
    ...emitNews(state, 'news.contractDone', { params: { amount: paid, n: met.length } }),
  );
}

/** Once a game hour, a contract whose target is met pays its reward and leaves the list. */
export const contractSystem: SimulationSystem = (context) => {
  const { state } = context;
  if (state.step % STEPS_PER_HOUR !== 0) return;
  const contracts = state.progress?.contracts;
  if (contracts === undefined || contracts.length === 0) return;
  const met = contracts.filter((contract) => contractProgress(state, contract) >= contract.target);
  if (met.length === 0) return;
  progressOf(state).contracts = contracts.filter((contract) => !met.includes(contract));
  complete(context, met);
};
