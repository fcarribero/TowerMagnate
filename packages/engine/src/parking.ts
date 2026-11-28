import {
  PERSON_KINDS,
  OFFICE_WORKER_VEHICLE_CHANCE,
  PARKING_HOURLY_PRICE,
  STRESS_SCORE_RED_FROM,
  stressScore,
  UNIT_CATALOG,
  VEHICLE_CHANCE,
  WEDDING_GUEST_VEHICLE_CHANCE,
  type Level,
  type NewsId,
  type ParkingState,
  type PersonPool,
  type TowerState,
  type Unit,
} from '@tower-magnate/shared';
import { STEPS_PER_HOUR } from './calendar';
import { STEPS_PER_DAY } from './clock';
import { creditMoney, recordUnitMoney } from './money';
import { emitNews } from './news';
import type { StepContext } from './step';
import { writableUnit } from './step-copy';
import { addParkingFailure } from './trip-ledger';
import { reseedLook, unitNumber } from './units';

/** A spot a person stands on: a level and a column. */
export interface ParkingPlace {
  level: Level;
  column: number;
}

const OFFICE_WORKER_KIND = PERSON_KINDS.indexOf('officeWorker');
const HOTEL_GUEST_KIND = PERSON_KINDS.indexOf('hotelGuest');

/** The chance of owning a vehicle by person kind (people spec 17.1). Residents, staff and the VIP never do. */
const VEHICLE_CHANCE_BY_KIND: ReadonlyMap<number, number> = new Map([
  [OFFICE_WORKER_KIND, OFFICE_WORKER_VEHICLE_CHANCE],
  [HOTEL_GUEST_KIND, VEHICLE_CHANCE],
  [PERSON_KINDS.indexOf('customer'), VEHICLE_CHANCE],
  [PERSON_KINDS.indexOf('audience'), VEHICLE_CHANCE],
  [PERSON_KINDS.indexOf('partyGuest'), VEHICLE_CHANCE],
  [PERSON_KINDS.indexOf('weddingGuest'), WEDDING_GUEST_VEHICLE_CHANCE],
]);

export function touches(a: Unit, b: Unit): boolean {
  return (
    a.level === b.level &&
    (a.x + UNIT_CATALOG[a.type].width === b.x || b.x + UNIT_CATALOG[b.type].width === a.x)
  );
}

/**
 * Ramps cars can drive down to: the ramps on S1, which meet the street, and every ramp in the same
 * column directly below a ramp that is reached (C-47).
 */
export function connectedRamps(state: TowerState): Unit[] {
  const ramps = Object.values(state.units).filter((unit) => unit.type === 'parking-ramp');
  const reached = new Set<Unit>();
  let frontier = ramps.filter((ramp) => ramp.level === -1);
  while (frontier.length > 0) {
    for (const ramp of frontier) reached.add(ramp);
    const from = frontier;
    frontier = ramps.filter(
      (ramp) =>
        !reached.has(ramp) &&
        from.some((above) => above.x === ramp.x && above.level - 1 === ramp.level),
    );
  }
  return [...reached].sort((a, b) => unitNumber(a.id) - unitNumber(b.id));
}

/**
 * Spaces that touch a connected ramp on their level, directly or through a chain of spaces
 * (C-48). Only these can be parked in.
 */
export function connectedSpaces(state: TowerState): Unit[] {
  const units = Object.values(state.units);
  const spaces = units.filter((unit) => unit.type === 'parking-space');
  const reached = new Set<Unit>();
  let frontier = connectedRamps(state);
  while (frontier.length > 0) {
    const next = spaces.filter(
      (space) => !reached.has(space) && frontier.some((from) => touches(from, space)),
    );
    for (const space of next) reached.add(space);
    frontier = next;
  }
  return [...reached].sort((a, b) => unitNumber(a.id) - unitNumber(b.id));
}

/**
 * Whether the person owns a vehicle. It is drawn once, from the person's name seed, so it stays
 * the same for as long as the person exists (people spec 17.1).
 */
export function hasVehicle(pool: PersonPool, slot: number): boolean {
  const vehicleChance = VEHICLE_CHANCE_BY_KIND.get(pool.kind[slot] as number);
  if (vehicleChance === undefined) return false;
  // Mixed so the draw does not follow the name the same seed picks.
  let mixed = Math.imul((pool.nameSeed[slot] ?? 0) ^ 0x9e3779b9, 0x85ebca6b);
  mixed ^= mixed >>> 13;
  mixed = Math.imul(mixed, 0xc2b2ae35);
  mixed ^= mixed >>> 16;
  return (mixed >>> 0) / 2 ** 32 < vehicleChance;
}

/** Where a car stops in a space and its driver gets in or out (routing 1). */
export function spacePlace(space: Pick<Unit, 'level' | 'x'>): ParkingPlace {
  return { level: space.level, column: space.x + 2 };
}

/** The spot next to the person's parked vehicle, or null when they have none in the tower. */
export function parkedPlace(state: TowerState, slot: number): ParkingPlace | null {
  const space = state.parking.spaces[state.people.id[slot] as number];
  if (space === undefined) return null;
  const unitId = `u${space}`;
  const unit = Object.hasOwn(state.units, unitId) ? state.units[unitId] : undefined;
  return unit?.type === 'parking-space' ? spacePlace(unit) : null;
}

/**
 * The person's vehicle leaves the tower and their space is free again. The stay is paid on the
 * way out: every hour begun costs the parking price (people spec 17.4).
 */
export function unpark(state: TowerState, personId: number): void {
  const { parking } = state;
  if (!Object.hasOwn(parking.spaces, personId)) return;
  const space = parking.spaces[personId] as number;
  const since = parking.parkedAt[personId] ?? state.step;
  Reflect.deleteProperty(parking.spaces, personId);
  Reflect.deleteProperty(parking.parkedAt, personId);
  const fee = Math.ceil(Math.max(0, state.step - since) / STEPS_PER_HOUR) * parking.price;
  if (fee <= 0) return;
  const paid = creditMoney(state, 'parking', fee);
  recordUnitMoney(state, `u${space}`, 'parking', paid);
}

/**
 * The chance that a driver is willing to pay for a space today (people spec 17.4). Free parking is
 * always taken. A calm person pays up to the starting price without a second thought, and at twice
 * that price takes it half the time. A very stressed person already balks at any price: half the
 * starting price is a coin toss and the starting price is too much. Stress in between moves both
 * points in a straight line.
 */
export function parkingWillingness(price: number, stressSteps: number): number {
  if (price <= 0) return 1;
  const stressed = Math.min(1, stressScore(stressSteps) / STRESS_SCORE_RED_FROM);
  const dearness = price / PARKING_HOURLY_PRICE;
  const accepted = 1 - stressed;
  const slope = 0.5 + 0.5 * stressed;
  return Math.min(1, Math.max(0, 1 - slope * Math.max(0, dearness - accepted)));
}

/** A draw from 0 to 1 that is the same all day for one person and new the next day. */
function dailyDraw(personId: number, day: number): number {
  let mixed = Math.imul(personId ^ 0x5bd1e995, 0x85ebca6b) ^ Math.imul(day + 1, 0x27d4eb2d);
  mixed ^= mixed >>> 15;
  mixed = Math.imul(mixed, 0xc2b2ae35);
  mixed ^= mixed >>> 13;
  mixed = Math.imul(mixed, 0x85ebca6b);
  mixed ^= mixed >>> 16;
  return (mixed >>> 0) / 2 ** 32;
}

/** Whether the driver takes a space today at the current price. */
function wantsToPark(state: TowerState, slot: number): boolean {
  const pool = state.people;
  const willing = parkingWillingness(state.parking.price, pool.stress[slot] ?? 0);
  if (willing >= 1) return true;
  const day = Math.floor(state.step / STEPS_PER_DAY);
  return dailyDraw(pool.id[slot] as number, day) < willing;
}

function noticesToday(state: TowerState): ParkingState {
  const day = Math.floor(state.step / STEPS_PER_DAY);
  if (state.parking.noticeDay !== day)
    state.parking = { ...state.parking, noticeDay: day, noticed: [] };
  return state.parking;
}

function failureNews(pool: PersonPool, slot: number, tooDear: boolean): NewsId {
  if (tooDear) return 'news.parkingExpensive';
  const kind = pool.kind[slot];
  if (kind === OFFICE_WORKER_KIND) return 'news.parkingOffice';
  if (kind === HOTEL_GUEST_KIND) return 'news.parkingSuite';
  return 'news.parkingVisitors';
}

/**
 * Every space taken, or a price the driver will not pay: the trip in weighs more, the star check
 * sees a failure and the news says so once a day.
 */
function failToPark(context: StepContext, slot: number, tooDear = false): void {
  const { state } = context;
  addParkingFailure(state.people, slot, tooDear ? 'parkingPrice' : 'parking');
  state.lastParkingFailureStep = state.step;
  const key = failureNews(state.people, slot, tooDear);
  const today = noticesToday(state);
  if (today.noticed.includes(key)) return;
  today.noticed.push(key);
  context.events.push(...emitNews(state, key));
}

/**
 * People spec 17.2: a person with a vehicle who comes in from outside parks in the free connected
 * space with the lowest unit id and gets out next to it, at the returned spot. A driver who finds
 * the price too high today (17.4), or every space taken, is a parking failure and null is
 * returned: they come in like anyone else. Below 3 stars nobody drives in.
 */
export function parkOnArrival(context: StepContext, slot: number): ParkingPlace | null {
  const { state } = context;
  const pool = state.people;
  if (state.stars < 3 || !hasVehicle(pool, slot)) return null;
  const already = parkedPlace(state, slot);
  if (already) return already;
  if (!wantsToPark(state, slot)) {
    failToPark(context, slot, true);
    return null;
  }
  const taken = new Set(Object.values(state.parking.spaces));
  const space = connectedSpaces(state).find((unit) => !taken.has(unitNumber(unit.id)));
  if (!space) {
    failToPark(context, slot);
    return null;
  }
  state.parking.spaces[pool.id[slot] as number] = unitNumber(space.id);
  state.parking.parkedAt[pool.id[slot] as number] = state.step;
  // Each car that parks is another vehicle.
  reseedLook(writableUnit(state, space), state.step);
  return spacePlace(space);
}

/** A space that no longer exists sends its vehicle away; the driver walks out by the street. */
export function releaseParkingSpace(state: TowerState, space: number): void {
  for (const [holder, held] of Object.entries(state.parking.spaces)) {
    if (held === space) unpark(state, Number(holder));
  }
}
