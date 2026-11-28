import type { Level, TowerState } from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import { STEPS_PER_MINUTE } from './calendar';
import { STEPS_PER_DAY } from './clock';
import { routineAt } from './office-routine';
import { hasVehicle, spacePlace } from './parking';
import { addPeopleForUnit } from './people';
import { createEngine, towerSystems, type SimulationSystem } from './step';
import { buildTower } from './testing';

/** An office on level 2, a ramp and two spaces on S1 and an elevator from S1 to 2, at 3 stars. */
function drivingTower() {
  const { state, unitIds } = buildTower({
    seed: 11,
    lobby: { x0: 0, x1: 79 },
    floors: [
      { from: 2, to: 2 as Level, x0: 0, x1: 79 },
      { from: -1 as Level, to: -1 as Level, x0: 0, x1: 79 },
    ],
    units: [
      { type: 'office', level: 2 as Level, x: 0 },
      { type: 'parking-ramp', level: -1 as Level, x: 0 },
      { type: 'parking-space', level: -1 as Level, x: 16 },
    ],
    shafts: [{ type: 'standard', x: 40, bottom: -1 as Level, top: 2 as Level }],
  });
  state.stars = 3;
  addPeopleForUnit(state, unitIds[0] as string);
  return { state, space: unitIds[2] as string };
}

/** Gives the first `drivers` workers a vehicle and everyone else none. */
function setDrivers(state: TowerState, drivers: number): number[] {
  const pool = state.people;
  const ids: number[] = [];
  let seed = 0;
  for (let slot = 0; slot < pool.id.length; slot++) {
    const wanted = slot < drivers;
    do {
      seed += 1;
      pool.nameSeed[slot] = seed;
    } while (hasVehicle(pool, slot) !== wanted);
    if (wanted) ids.push(pool.id[slot] as number);
  }
  return ids;
}

interface Sightings {
  /** Where each person was first seen on their way in, by person id. */
  firstIn: Map<number, { level: number; column: number }>;
  /** Where each person was last seen on their way out, by person id. */
  lastOut: Map<number, { level: number; column: number }>;
}

function watcher(seen: Sightings): SimulationSystem {
  return ({ state }) => {
    const pool = state.people;
    for (let slot = 0; slot < pool.id.length; slot++) {
      const phase = routineAt(pool, slot)?.phase;
      const id = pool.id[slot] as number;
      const place = { level: pool.level[slot] as number, column: pool.column[slot] as number };
      if (phase === 'walkingIn' && !seen.firstIn.has(id)) seen.firstIn.set(id, place);
      if (phase === 'leaving') seen.lastOut.set(id, place);
    }
  };
}

function run(state: TowerState, steps: number, seen: Sightings): TowerState {
  const engine = createEngine({ commandHandlers: {}, systems: [...towerSystems, watcher(seen)] });
  return engine.step(state, [], steps).state;
}

const NOON_OF_DAY_ONE = STEPS_PER_DAY + 12 * 60 * STEPS_PER_MINUTE;
const NIGHT_OF_DAY_ONE = 2 * STEPS_PER_DAY - 60 * STEPS_PER_MINUTE;

describe('an office worker who drives in', () => {
  it('gets out next to the car, parks while at work and leaves with it', () => {
    const { state, space } = drivingTower();
    const [driver] = setDrivers(state, 1) as [number];
    const car = spacePlace(state.units[space] as { level: Level; x: number });
    const seen: Sightings = { firstIn: new Map(), lastOut: new Map() };

    const noon = run(state, NOON_OF_DAY_ONE, seen);
    // The watcher runs after the first step of the walk, so the driver may be a column on.
    const cameIn = seen.firstIn.get(driver);
    expect(cameIn?.level).toBe(car.level);
    expect(Math.abs((cameIn?.column ?? 0) - car.column)).toBeLessThanOrEqual(1);
    expect(noon.parking.spaces).toEqual({ [driver]: Number(space.slice(1)) });
    for (const [id, place] of seen.firstIn) {
      if (id !== driver) expect(place.level).toBe(1);
    }

    const night = run(noon, NIGHT_OF_DAY_ONE - noon.step, seen);
    // The same on the way out: the last step of the walk ends the trip.
    const wentOut = seen.lastOut.get(driver);
    expect(wentOut?.level).toBe(car.level);
    expect(Math.abs((wentOut?.column ?? 0) - car.column)).toBeLessThanOrEqual(1);
    expect(night.parking.spaces).toEqual({});
  });

  it('comes in by the street with extra stress when the only space is taken', () => {
    const { state } = drivingTower();
    const [first, second] = setDrivers(state, 2) as [number, number];
    const seen: Sightings = { firstIn: new Map(), lastOut: new Map() };

    const noon = run(state, NOON_OF_DAY_ONE, seen);
    const parked = Object.keys(noon.parking.spaces).map(Number);
    expect(parked).toHaveLength(1);
    const walker = parked[0] === first ? second : first;
    const slot = noon.people.id.indexOf(walker);
    expect(seen.firstIn.get(walker)?.level).toBe(1);
    expect(noon.people.causeParking[slot]).toBeGreaterThan(0);
    expect(noon.lastParkingFailureStep).not.toBeNull();
  });
});
