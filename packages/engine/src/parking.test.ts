import {
  OFFICE_WORKER_VEHICLE_CHANCE,
  WEDDING_GUEST_VEHICLE_CHANCE,
  type Level,
  type PersonKind,
  type TowerState,
} from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import { STEPS_PER_HOUR } from './calendar';
import { STEPS_PER_DAY } from './clock';
import { setPrice } from './commands/set-price';
import { migrateState } from './migrations';
import {
  hasVehicle,
  parkedPlace,
  parkingWillingness,
  parkOnArrival,
  releaseParkingSpace,
  spacePlace,
  unpark,
} from './parking';
import { addPerson, removePerson, slotOfPerson } from './people';
import { createTower } from './state';
import type { StepContext } from './step';
import { buildTower } from './testing';

function context(state: TowerState): StepContext {
  return { state, events: [] } as unknown as StepContext;
}

function basementTower(spaces: number[]) {
  const { state, unitIds } = buildTower({
    seed: 3,
    lobby: { x0: 0, x1: 79 },
    floors: [
      { from: 2, to: 3 as Level, x0: 0, x1: 79 },
      { from: -1 as Level, to: -1 as Level, x0: 0, x1: 79 },
    ],
    units: [
      { type: 'office', level: 2 as Level, x: 0 },
      { type: 'parking-ramp', level: -1 as Level, x: 0 },
      ...spaces.map((x) => ({ type: 'parking-space' as const, level: -1 as Level, x })),
    ],
  });
  state.stars = 3;
  return { state, unitIds };
}

/** The first name seed from `from` that gives a person of `kind` a vehicle, or none. */
function seedWith(vehicle: boolean, from = 0, kind: PersonKind = 'officeWorker'): number {
  const state = createTower(1);
  const id = addPerson(state, { kind, homeUnit: 1, level: 2 as Level, column: 0 });
  const slot = slotOfPerson(state.people, id);
  for (let seed = from; ; seed++) {
    state.people.nameSeed[slot] = seed;
    if (hasVehicle(state.people, slot) === vehicle) return seed;
  }
}

function addDrivers(state: TowerState, count: number, kind: PersonKind = 'officeWorker'): number[] {
  const ids: number[] = [];
  let seed = 0;
  for (let index = 0; index < count; index++) {
    seed = seedWith(true, seed + 1);
    ids.push(addPerson(state, { kind, homeUnit: 1, level: 2 as Level, column: 0, nameSeed: seed }));
  }
  return ids;
}

function slotOf(state: TowerState, id: number): number {
  return slotOfPerson(state.people, id);
}

describe('vehicles', () => {
  it('gives about one office worker in ten a vehicle, for good', () => {
    const state = createTower(1);
    const samples = 4000;
    let drivers = 0;
    for (let index = 0; index < samples; index++) {
      const id = addPerson(state, {
        kind: 'officeWorker',
        homeUnit: 1,
        level: 2 as Level,
        column: 0,
      });
      const slot = slotOf(state, id);
      if (hasVehicle(state.people, slot)) drivers += 1;
      expect(hasVehicle(state.people, slot)).toBe(hasVehicle(state.people, slot));
    }
    expect(drivers / samples).toBeGreaterThan(OFFICE_WORKER_VEHICLE_CHANCE - 0.02);
    expect(drivers / samples).toBeLessThan(OFFICE_WORKER_VEHICLE_CHANCE + 0.02);
  });

  it('gives about half the wedding guests a vehicle', () => {
    const state = createTower(1);
    const samples = 2000;
    let drivers = 0;
    for (let index = 0; index < samples; index++) {
      const id = addPerson(state, { kind: 'weddingGuest', homeUnit: 1, level: 1, column: 0 });
      if (hasVehicle(state.people, slotOf(state, id))) drivers += 1;
    }
    expect(drivers / samples).toBeGreaterThan(WEDDING_GUEST_VEHICLE_CHANCE - 0.04);
    expect(drivers / samples).toBeLessThan(WEDDING_GUEST_VEHICLE_CHANCE + 0.04);
  });

  it('never gives residents, staff or the VIP a vehicle', () => {
    // A seed under the lowest chance gives every kind that can drive a vehicle.
    const seed = seedWith(true, 0, 'hotelGuest');
    const state = createTower(1);
    for (const kind of ['resident', 'staff', 'vip', 'maid'] as const) {
      const id = addPerson(state, {
        kind,
        homeUnit: 1,
        level: 2 as Level,
        column: 0,
        nameSeed: seed,
      });
      expect(hasVehicle(state.people, slotOf(state, id))).toBe(false);
    }
    for (const kind of ['hotelGuest', 'customer', 'audience', 'partyGuest'] as const) {
      const id = addPerson(state, {
        kind,
        homeUnit: 1,
        level: 2 as Level,
        column: 0,
        nameSeed: seed,
      });
      expect(hasVehicle(state.people, slotOf(state, id))).toBe(true);
    }
  });
});

describe('parking on arrival', () => {
  it('parks each driver in the free connected space with the lowest unit id', () => {
    const { state, unitIds } = basementTower([16, 20]);
    const [first, second] = addDrivers(state, 2);
    const at = parkOnArrival(context(state), slotOf(state, first as number));
    expect(at).toEqual(spacePlace({ level: -1 as Level, x: 16 }));
    parkOnArrival(context(state), slotOf(state, second as number));
    expect(state.parking.spaces).toEqual({
      [first as number]: Number((unitIds[2] as string).slice(1)),
      [second as number]: Number((unitIds[3] as string).slice(1)),
    });
    expect(parkedPlace(state, slotOf(state, second as number))).toEqual({ level: -1, column: 22 });
    expect(state.lastParkingFailureStep).toBeNull();
  });

  it('lets a person without a vehicle come in as usual', () => {
    const { state } = basementTower([16]);
    const id = addPerson(state, {
      kind: 'officeWorker',
      homeUnit: 1,
      level: 2 as Level,
      column: 0,
      nameSeed: seedWith(false),
    });
    expect(parkOnArrival(context(state), slotOf(state, id))).toBeNull();
    expect(state.parking.spaces).toEqual({});
    expect(state.lastParkingFailureStep).toBeNull();
  });

  it('counts a failure, adds stress and tells once a day when every space is taken', () => {
    const { state } = basementTower([16]);
    const [parked, second, third] = addDrivers(state, 3);
    const first = context(state);
    parkOnArrival(first, slotOf(state, parked as number));
    expect(parkOnArrival(first, slotOf(state, second as number))).toBeNull();
    parkOnArrival(first, slotOf(state, third as number));
    const slot = slotOf(state, second as number);
    expect(state.people.causeParking[slot]).toBeGreaterThan(0);
    expect(state.people.tripSum[slot]).toBeGreaterThan(0);
    expect(state.lastParkingFailureStep).toBe(state.step);
    expect(first.events.filter((event) => event.type === 'news')).toHaveLength(1);
    state.step += STEPS_PER_DAY;
    const next = context(state);
    parkOnArrival(next, slotOf(state, third as number));
    expect(next.events).toHaveLength(1);
  });

  it('does not park in a space that reaches no ramp', () => {
    const { state } = basementTower([30]);
    const [id] = addDrivers(state, 1);
    expect(parkOnArrival(context(state), slotOf(state, id as number))).toBeNull();
    expect(state.lastParkingFailureStep).toBe(state.step);
  });

  it('gives a space a new vehicle every time someone parks', () => {
    const { state, unitIds } = basementTower([16]);
    const [first, second] = addDrivers(state, 2);
    const built = state.units[unitIds[2] as string]?.look;
    state.step += 10;
    parkOnArrival(context(state), slotOf(state, first as number));
    const taken = state.units[unitIds[2] as string]?.look;
    expect(taken).not.toBe(built);
    unpark(state, first as number);
    state.step += 10;
    parkOnArrival(context(state), slotOf(state, second as number));
    expect(state.units[unitIds[2] as string]?.look).not.toBe(taken);
  });

  it('lets nobody drive in below 3 stars', () => {
    const { state } = basementTower([16]);
    const [id] = addDrivers(state, 1);
    state.stars = 2;
    expect(parkOnArrival(context(state), slotOf(state, id as number))).toBeNull();
    expect(state.parking.spaces).toEqual({});
    expect(state.lastParkingFailureStep).toBeNull();
  });
});

/** Person stress in steps that reads as a score of `score` out of 10. */
function stressOfScore(score: number): number {
  return Math.ceil(-180 * Math.log(1 - score / 10));
}

describe('the parking price', () => {
  it('is always paid when free, whatever the stress', () => {
    expect(parkingWillingness(0, 0)).toBe(1);
    expect(parkingWillingness(0, stressOfScore(9))).toBe(1);
  });

  it('is paid by a calm person up to the base price, and half the time at twice that', () => {
    expect(parkingWillingness(90, 0)).toBe(1);
    expect(parkingWillingness(180, 0)).toBeCloseTo(0.5);
  });

  it('is a coin toss at half the base price for a very stressed person', () => {
    expect(parkingWillingness(45, stressOfScore(7))).toBeCloseTo(0.5, 2);
    expect(parkingWillingness(90, stressOfScore(7))).toBeCloseTo(0, 2);
  });

  it('weighs more on a person the more stressed they are', () => {
    const calm = parkingWillingness(90, stressOfScore(1));
    const tense = parkingWillingness(90, stressOfScore(4));
    expect(calm).toBeGreaterThan(tense);
    expect(tense).toBeGreaterThan(0);
  });

  it('turns a driver away with its own cause when they will not pay it', () => {
    const { state } = basementTower([16]);
    const [id] = addDrivers(state, 1);
    const slot = slotOf(state, id as number);
    state.people.stress[slot] = stressOfScore(9);
    const first = context(state);
    expect(parkOnArrival(first, slot)).toBeNull();
    expect(state.parking.spaces).toEqual({});
    expect(state.people.causeParkingPrice[slot]).toBeGreaterThan(0);
    expect(state.people.causeParking[slot]).toBe(0);
    expect(state.lastParkingFailureStep).toBe(state.step);
    expect(first.events).toContainEqual(
      expect.objectContaining({ type: 'news', key: 'news.parkingExpensive' }),
    );
  });

  it('charges every hour begun when the vehicle leaves', () => {
    const { state, unitIds } = basementTower([16]);
    const [id] = addDrivers(state, 1);
    parkOnArrival(context(state), slotOf(state, id as number));
    const before = state.money;
    state.step += 2 * STEPS_PER_HOUR + 1;
    unpark(state, id as number);
    expect(state.money - before).toBe(3 * 90);
    expect(state.ledger.currentWeek.parking.income).toBe(270);
    expect(state.units[unitIds[2] as string]?.money?.currentWeek.parking?.income).toBe(270);
  });

  it('charges a driver who is removed with the vehicle parked', () => {
    const { state } = basementTower([16]);
    const [id] = addDrivers(state, 1);
    parkOnArrival(context(state), slotOf(state, id as number));
    const before = state.money;
    state.step += STEPS_PER_HOUR;
    removePerson(state, id as number);
    expect(state.money - before).toBe(90);
  });

  it('is set for every space at once from any space, free included', () => {
    const { state, unitIds } = basementTower([16, 20]);
    const run = (unitId: string, price: number) =>
      setPrice(context(state), { type: 'setPrice', unitId, price });
    expect(run(unitIds[3] as string, 0)).toMatchObject({ ok: true });
    expect(state.parking.price).toBe(0);
    expect(run(unitIds[2] as string, 271)).toMatchObject({ ok: false });
    expect(run(unitIds[2] as string, 120)).toMatchObject({ ok: true });
    expect(state.parking.price).toBe(120);
  });
});

describe('leaving a space', () => {
  it('frees the space when the driver leaves or is removed', () => {
    const { state } = basementTower([16, 20]);
    const [first, second] = addDrivers(state, 2);
    parkOnArrival(context(state), slotOf(state, first as number));
    parkOnArrival(context(state), slotOf(state, second as number));
    unpark(state, first as number);
    removePerson(state, second as number);
    expect(state.parking.spaces).toEqual({});
  });

  it('sends the vehicle away when its space is destroyed', () => {
    const { state, unitIds } = basementTower([16]);
    const [id] = addDrivers(state, 1);
    parkOnArrival(context(state), slotOf(state, id as number));
    releaseParkingSpace(state, Number((unitIds[2] as string).slice(1)));
    expect(state.parking.spaces).toEqual({});
  });
});

describe('parking state migration', () => {
  it('adds empty parking to a version 16 save', () => {
    const { parking, ...rest } = createTower(1);
    void parking;
    const migrated = migrateState({ ...rest, schemaVersion: 16 });
    expect(migrated.parking).toEqual({
      spaces: {},
      parkedAt: {},
      price: 90,
      noticeDay: 0,
      noticed: [],
    });
  });

  it('drops the space holders of a version 48 save', () => {
    const state = createTower(1);
    const migrated = migrateState({
      ...state,
      parking: { spaces: { 4: 12, 5: 0 }, noticeDay: 3, noticed: ['news.parkingOffice'] },
      schemaVersion: 48,
    });
    expect(migrated.parking).toEqual({
      spaces: {},
      parkedAt: {},
      price: 90,
      noticeDay: 3,
      noticed: ['news.parkingOffice'],
    });
  });

  it('starts the stays of a version 49 save at its step and the price at 90', () => {
    const state = createTower(1);
    const { parking, ledger } = state;
    const migrated = migrateState({
      ...state,
      step: 500,
      parking: { spaces: { 4: 12 }, noticeDay: parking.noticeDay, noticed: [] },
      ledger: {
        currentWeek: { ...ledger.currentWeek, parking: undefined },
        previousWeek: { ...ledger.previousWeek, parking: undefined },
      },
      schemaVersion: 49,
    });
    expect(migrated.parking.parkedAt).toEqual({ 4: 500 });
    expect(migrated.parking.price).toBe(90);
    expect(migrated.ledger.currentWeek.parking).toEqual({ income: 0, expense: 0 });
  });
});
