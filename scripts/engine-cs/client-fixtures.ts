/**
 * Writes the fixtures the Unity client tests compare against, from the TypeScript client and
 * host code. One section per family of fixtures; later tasks add sections.
 * Run with `pnpm exec tsx scripts/engine-cs/client-fixtures.ts [--only <section>[,<section>...]]`.
 * The files go to packages/engine-cs/fixtures/client/, are committed and are never edited by hand.
 * Sections use exported functions only.
 */
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  NEWS_IDS,
  UNIT_CATALOG,
  type EngineEvent,
  type Level,
  type ShaftType,
  type Snapshot,
  type TowerState,
  type UnitType,
  type UnitView,
  VENUE_STAFF,
} from '../../packages/shared/src';
import { buildHeatData, buildSnapshot } from '../../packages/host/src';
import { constructionPointsFor } from '../../packages/engine/src/construction';
import { buildStageFor, siteRects } from '../../apps/web/src/render/constructionStages';
import { isVenue, openVenuesAt } from '../../apps/web/src/render/venueHours';
import { peopleViews } from '../../packages/host/src/views/snapshot';
import { progressView } from '../../packages/host/src/views/progress-view';
import {
  inspectLobby,
  inspectPerson,
  inspectShaft,
  inspectUnit,
} from '../../packages/host/src/views/inspect';
import { lobbiesOf } from '../../packages/engine/src/lobbies';
import { trekPhaseAt } from '../../packages/engine/src/trek';
import { populationOf } from '../../packages/engine/src/population';
import { step as engineStep } from '../../packages/engine/src/step';
import { listPeople } from '../../packages/engine/src/people';
import { hashState } from '../../packages/engine/src/hash';
import { STEPS_PER_DAY } from '../../packages/engine/src/clock';
import { STEPS_PER_HOUR, STEPS_PER_MINUTE } from '../../packages/engine/src/calendar';
import { flightPose, type FlightSpan } from '../../apps/web/src/render/flightMotion';
import { insideLook } from '../../apps/web/src/render/insideMotion';
import { skyPhaseAt, skyTimeAt, timeOfDayAt } from '../../apps/web/src/render/timeOfDay';
import {
  CLOUD_TINT,
  SKY_BACKGROUND,
  SKY_HEIGHT,
  SKY_TOP,
  STAR_FLOOR,
  altitudeAtWorldY,
  makeClouds,
  makeStars,
  phaseWeight,
  skyColorAt,
} from '../../apps/web/src/render/skyRows';
import {
  INTERIOR_SPECS,
  buildInterior,
  interiorLayoutFor,
  interiorSpecOf,
  undergroundSpec,
  type InteriorSpec,
} from '../../apps/web/src/render/interior';
// @ts-expect-error -- pixi.js is a dependency of apps/web only: imported by path, the file view.ts loads, it has no types from here.
import { Sprite, Texture, TextureSource } from '../../apps/web/node_modules/pixi.js/lib/index.mjs';
import {
  LOBBY_KINDS,
  planLobbyPictures,
  planLobbyProps,
} from '../../apps/web/src/render/lobbyPlan';
import { planRooftopProps } from '../../apps/web/src/render/rooftopPlan';
import {
  TransientEffects,
  fireSpansOf,
  frameAt,
  planBlast,
  planCathedral,
  planFire,
  planHelicopter,
  planRoaches,
  planSanta,
  waterDropStartMs,
  waterTargetOf,
  weddingOf,
} from '../../apps/web/src/render/eventPlan';
import { buildEventViews } from '../../packages/engine/src/events/view';
import { coveredRows } from '../../apps/web/src/render/unitCover';
import {
  HIGHEST_LEVEL,
  LOWEST_LEVEL,
  indexToLevel,
  levelToIndex,
} from '../../apps/web/src/render/levels';
import {
  backdropKey,
  carInRange,
  carOrigin,
  carSize,
  doorLeafWidth,
  doorOpeningOf,
  isBackedLevel,
  planShaft,
  riderPlace,
  riderSlotCount,
  shaftWidthPixels,
  stepOpenness,
} from '../../apps/web/src/render/elevatorPlan';
import { computeLook, hashId, multiplyColors } from '../../apps/web/src/render/personLook';
import { PERSON_KINDS } from '../../packages/shared/src';
import { isPlacedUnit, planUnit } from '../../apps/web/src/render/unitPlan';
import { FLOOR_HEIGHT, TILE_WIDTH } from '../../apps/web/src/render/metrics';
import {
  levelsAffectedBy,
  planStructureRow,
  type LobbyHeight,
} from '../../apps/web/src/render/structurePlan';

import { toClientEvents } from '../../packages/host/src/views/client-events';
import { noticeFromView } from '../../apps/web/src/ui/notices/noticeModel';
import { noticeBody, noticeStamp } from '../../apps/web/src/ui/notices/noticeText';
import { SPANISH_STRINGS } from '../../apps/web/src/ui/spanishStrings';

const here = dirname(fileURLToPath(import.meta.url));
const statesDir = resolve(here, '../../packages/engine-cs/fixtures/states');
const outDir = resolve(here, '../../packages/engine-cs/fixtures/client');

const ALL_STATES = [
  'hundred-floor',
  'vertical-slice',
  'ten-floor-office',
  'every-unit',
  'event-showcase',
  'vip-wedding',
  'bomb-search',
];

/**
 * The state fixture as the Unity host loads it: the JSON as written, without the TypeScript
 * migrations, which are not ported and would add fields (such as unit looks) the C# state lacks.
 */
function loadState(name: string): TowerState {
  return JSON.parse(readFileSync(resolve(statesDir, `state-${name}.json`), 'utf8')) as TowerState;
}

function write(name: string, value: unknown, compact = false): void {
  mkdirSync(outDir, { recursive: true });
  const text = compact ? JSON.stringify(value) : JSON.stringify(value, null, 1);
  writeFileSync(resolve(outDir, name), `${text}\n`);
  console.log(`wrote ${name}`);
}

function allLevels(): Level[] {
  const levels: Level[] = [];
  for (let level = LOWEST_LEVEL; level <= HIGHEST_LEVEL; level += 1) {
    if (level !== 0) levels.push(level);
  }
  return levels;
}

/** Footprint of a unit type: width in cells and height in floors, as the web client reads the catalog. */
function footprintOf(type: UnitType): { width: number; height: number; category: string } {
  const definition = UNIT_CATALOG[type];
  return {
    width: definition.width,
    height: definition.height.kind === 'fixed' ? definition.height.floors : 1,
    category: definition.category,
  };
}

/** The snapshot of each state fixture, cut down to what the layout snapshot carries. */
function layoutSection(): void {
  for (const name of ALL_STATES) {
    const snapshot = buildSnapshot(loadState(name), null);
    const levels: Record<string, string> = {};
    for (const [level, row] of Object.entries(snapshot.grid.levels)) {
      levels[level] = row.structure;
    }
    write(`layout-${name}.json`, {
      name,
      mainLobbyHeight: snapshot.grid.mainLobbyHeight,
      skyLobbyHeights: snapshot.grid.skyLobbyHeights ?? {},
      levels,
      units: snapshot.units
        .filter((unit) => unit.construction === undefined)
        .map((unit) => ({
          id: unit.id,
          type: unit.type,
          x: unit.x,
          level: unit.level,
          occupied: unit.occupied,
          variant: unit.variant,
          inside: unit.inside === true,
          look: unit.look ?? interiorSpecOf(unit.type)?.fixedSeed ?? null,
          ...footprintOf(unit.type),
        })),
      sites: snapshot.units
        .filter((unit) => unit.construction !== undefined)
        .map((unit) => ({
          id: unit.id,
          type: unit.type,
          x: unit.x,
          level: unit.level,
          variant: unit.variant,
          percent: unit.construction,
          ...footprintOf(unit.type),
        })),
      transports: snapshot.transports.map((transport) => ({ ...transport })),
      shafts: snapshot.shafts.map((shaft) => ({ ...shaft })),
    });
  }
}

/** Every level's plan for three fixtures, with the rows and covered rows it was planned from. */
function structurePlanSection(): void {
  const plans: Record<string, unknown> = {};
  for (const name of ['hundred-floor', 'every-unit', 'vertical-slice']) {
    const snapshot: Snapshot = buildSnapshot(loadState(name), null);
    const rows = new Map<Level, string>();
    for (const [level, row] of Object.entries(snapshot.grid.levels)) {
      rows.set(Number(level), row.structure);
    }
    const covered = coveredRows(snapshot.units);
    const mainLobbyHeight = (snapshot.grid.mainLobbyHeight ?? null) as LobbyHeight | null;
    const source = {
      row: (level: Level) => rows.get(level),
      mainLobbyHeight,
      covered: (level: Level) => covered.get(level),
    };
    const pieces: Record<string, unknown> = {};
    for (const level of allLevels()) {
      pieces[level] = planStructureRow(level, source);
    }
    plans[name] = {
      mainLobbyHeight,
      rows: Object.fromEntries(rows),
      covered: Object.fromEntries(covered),
      pieces,
    };
  }
  const affected: Record<string, Level[]> = {};
  for (const level of allLevels()) {
    affected[level] = levelsAffectedBy(level);
  }
  write('structure-plan.json', { plans, affected });
}

const STEPS_PER_GAME_HOUR = 360;

/** hourOf of apps/web/src/render/unitSource.ts: the hour of the day planUnit is given. */
function hourOfStep(step: number): number {
  return Math.floor(step / STEPS_PER_GAME_HOUR) % 24;
}

/** Hours of the fixture's day at which each venue is planned again, so open and closed venues both show. */
const VENUE_PLAN_HOURS = [3, 9, 12, 15, 18, 22];

/** Venue types: those with opening hours (VENUE_HOURS) and those with a crew (VENUE_STAFF). */
function isCrewOrHoursVenue(type: UnitType): boolean {
  return isVenue(type) || type in VENUE_STAFF;
}

/** One planned unit: the unit fields the Unity layout carries, the step, and what planUnit drew. */
function unitPlanEntry(unit: UnitView, step: number): Record<string, unknown> {
  const drawing = planUnit(unit, 'day', null, openVenuesAt(step), hourOfStep(step));
  if (drawing === null) throw new Error(`planUnit drew nothing for ${unit.id}`);
  return {
    id: unit.id,
    type: unit.type,
    x: unit.x,
    level: unit.level,
    occupied: unit.occupied,
    variant: unit.variant,
    inside: unit.inside === true,
    look: unit.look ?? interiorSpecOf(unit.type)?.fixedSeed ?? null,
    leased: unit.leased === true,
    listed: unit.listed ?? null,
    staffed: unit.staffed !== false,
    serving: unit.serving === true,
    hours: unit.hours ?? null,
    garbage: unit.garbage ?? 0,
    step,
    subject: drawing.subject,
    state: drawing.variant.state,
    bareRoom: drawing.interior !== undefined,
    availability: drawing.availability ?? null,
    noAccess: drawing.noAccess === true,
    drawnGarbage: drawing.garbage ?? null,
  };
}

/**
 * The sprite subject and state planUnit picks for every built unit of each state fixture, by day,
 * at the state's step with the venues open at that step, beside the unit fields the Unity layout
 * carries. Each venue is planned again at several hours of the day, without its crew, serving
 * customers and, for a fast food, with other hours, and once with a pile of garbage; each listable
 * unit is planned again unlisted.
 */
function unitPlanSection(): void {
  const fixtures: Record<string, unknown> = {};
  for (const name of ALL_STATES) {
    const state = loadState(name);
    const snapshot = buildSnapshot(state, null);
    const dayStart = Math.floor(state.step / STEPS_PER_DAY) * STEPS_PER_DAY;
    const entries: Record<string, unknown>[] = [];
    for (const unit of snapshot.units) {
      if (unit.construction !== undefined || !isPlacedUnit(unit.type)) continue;
      entries.push(unitPlanEntry(unit, state.step));
      if (unit.listed === true) entries.push(unitPlanEntry({ ...unit, listed: false }, state.step));
      if (!isCrewOrHoursVenue(unit.type)) continue;
      entries.push(unitPlanEntry({ ...unit, garbage: 4 }, state.step));
      const base: UnitView = { ...unit };
      delete base.staffed;
      delete base.serving;
      for (const hour of VENUE_PLAN_HOURS) {
        const step = dayStart + hour * STEPS_PER_GAME_HOUR + 30;
        entries.push(unitPlanEntry(base, step));
        entries.push(unitPlanEntry({ ...base, staffed: false }, step));
        entries.push(unitPlanEntry({ ...base, serving: true }, step));
        if (unit.type === 'fast-food') {
          entries.push(unitPlanEntry({ ...base, hours: { open: 10, close: 14 } }, step));
        }
      }
    }
    fixtures[name] = entries;
  }
  write('unit-plan.json', fixtures);
}

/**
 * The person look of ids p1 to p2000, hashes included. Each id takes one kind and one carrying and
 * outfit pair from its number, so the 17 kinds meet all four pairs across the 2000 ids. Also 50
 * color pairs for multiplyColors, from a fixed linear congruential sequence.
 */
function personLookSection(): void {
  const looks = [];
  for (let number = 1; number <= 2000; number += 1) {
    const id = `p${number}`;
    const kind = PERSON_KINDS[number % PERSON_KINDS.length]!;
    const carrying = number % 4 >= 2;
    const uniform = number % 2 === 1;
    const look = computeLook(id, kind, carrying, uniform ? 'uniform' : undefined);
    looks.push({ id, hash: hashId(id), kind, carrying, uniform, ...look });
  }
  let seed = 12345;
  const next = (): number => {
    seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
    return seed & 0xffffff;
  };
  const pairs = [];
  for (let index = 0; index < 50; index += 1) {
    const first = next();
    const second = next();
    pairs.push({ first, second, result: multiplyColors(first, second) });
  }
  write('person-look.json', { looks, pairs });
}

/** 08:30 as a step of the day. */
const MORNING_STEP = 8 * STEPS_PER_HOUR + 30 * STEPS_PER_MINUTE;

/** The first step at 08:30 after `step`: the next morning of the tower's own day count. */
function nextMorning(step: number): number {
  const day = Math.floor(step / STEPS_PER_DAY);
  const today = day * STEPS_PER_DAY + MORNING_STEP;
  return today > step ? today : today + STEPS_PER_DAY;
}

/**
 * The people the client draws, for vertical-slice, event-showcase and every-unit stepped by the
 * full tower engine from the state fixture to the next 08:30 (the fixtures start after day 1, so
 * day 1 08:30 is behind them). every-unit is the case with people carrying bags and in uniform. Each person view is cut down to the fields the client reads. The C# test
 * steps the same fixture with the C# engine and checks the step and the hash first.
 */
function peopleViewsSection(): void {
  const everything = {
    levelFrom: LOWEST_LEVEL as Level,
    levelTo: HIGHEST_LEVEL as Level,
    xFrom: 0,
    xTo: 374,
  };
  for (const name of ['vertical-slice', 'event-showcase', 'every-unit']) {
    const start = loadState(name);
    const target = nextMorning(start.step);
    const state = engineStep(start, [], target - start.step).state;
    const people = peopleViews(state, listPeople(state.people), everything).map((view) => ({
      id: view.id,
      x: view.x,
      level: view.level,
      mode: view.mode,
      facing: view.facing,
      stress: view.stress,
      carrying: view.carrying === true,
      outfit: view.outfit ?? null,
      flight: view.flight ?? null,
    }));
    write(`people-views-${name}.json`, {
      name,
      fromStep: start.step,
      step: state.step,
      hash: hashState(state),
      people,
    });
  }
}

/** flightPose for stairs and escalators, up and down, at progress 0 to 1 in steps of 1/16. */
function flightMotionSection(): void {
  const spans: FlightSpan[] = [
    { x: 40, width: 4, lowerIndex: 12, kind: 'stairs' },
    { x: 100, width: 8, lowerIndex: 30, kind: 'escalator' },
    { x: 7, width: 8, lowerIndex: 0, kind: 'escalator' },
  ];
  const poses = [];
  for (const span of spans) {
    for (const up of [true, false]) {
      for (let sixteenth = 0; sixteenth <= 16; sixteenth += 1) {
        const progress = sixteenth / 16;
        const pose = flightPose(span, up, progress);
        poses.push({ span, up, progress, x: pose.x, position: pose.position, facing: pose.facing });
      }
    }
  }
  write('flight-motion.json', { poses });
}

/** Animation milliseconds within which a flag change counts as near: the shader may fall on either side. */
const NEAR_CHANGE_MS = 0.01;

/**
 * insideLook for 500 person ids, 5 unit spans, 40 times from 0 to 600,000 ms and person widths of
 * 0.625 and 1.25 columns. Each sample is x rounded to 1e-6 and a flags number: bit 0 facing left,
 * bit 1 walking, bit 2 set when the facing or walking flag changes within NEAR_CHANGE_MS of the
 * time. Written without indentation, since it holds 200,000 samples.
 */
function insideMotionSection(): void {
  const ids: number[] = [];
  for (let index = 0; index < 500; index += 1) {
    ids.push(index < 100 ? index : index * 2711);
  }
  const spans = [
    { from: 5, width: 1 },
    { from: 12, width: 4 },
    { from: 30, width: 8 },
    { from: 100, width: 16 },
    { from: 200, width: 24 },
  ];
  const widths = [0.625, 1.25];
  const times: number[] = [];
  for (let index = 0; index < 40; index += 1) {
    times.push(Math.round((index * 600_000) / 39));
  }
  const flagsOf = (look: ReturnType<typeof insideLook>): number =>
    (look.facing === 'left' ? 1 : 0) | (look.walking ? 2 : 0);
  const looks = [];
  for (const id of ids) {
    for (const span of spans) {
      for (const personWidth of widths) {
        const x: number[] = [];
        const flags: number[] = [];
        for (const time of times) {
          const look = insideLook(`p${id}`, span, time, personWidth);
          const here = flagsOf(look);
          const before = flagsOf(insideLook(`p${id}`, span, time - NEAR_CHANGE_MS, personWidth));
          const after = flagsOf(insideLook(`p${id}`, span, time + NEAR_CHANGE_MS, personWidth));
          x.push(Math.round(look.x * 1e6) / 1e6);
          flags.push(here | (before !== here || after !== here ? 4 : 0));
        }
        looks.push({ id, from: span.from, width: span.width, personWidth, x, flags });
      }
    }
  }
  write('inside-motion.json', { times, looks }, true);
}

/** timeOfDayAt, skyTimeAt and skyPhaseAt every 30 steps of a day. */
function timeOfDaySection(): void {
  const samples = [];
  for (let step = 0; step < STEPS_PER_DAY; step += 30) {
    samples.push({
      step,
      timeOfDay: timeOfDayAt(step),
      skyTime: skyTimeAt(step),
      phase: skyPhaseAt(step),
    });
  }
  write('time-of-day.json', { samples });
}

const SKY_TIMES = ['day', 'dusk', 'night'] as const;
const SKY_ALTITUDE_STEPS = 64;

/**
 * skyRows.ts: skyColorAt for each look at altitudes 0 to 1 in 1/64 steps, the stars and clouds,
 * phaseWeight of every phase skyPhaseAt gives across a day, and altitudeAtWorldY across the sky.
 */
function skySection(): void {
  const colors: Record<string, number[][]> = {};
  for (const time of SKY_TIMES) {
    const rows: number[][] = [];
    for (let i = 0; i <= SKY_ALTITUDE_STEPS; i += 1) {
      rows.push([...skyColorAt(i / SKY_ALTITUDE_STEPS, time)]);
    }
    colors[time] = rows;
  }
  const phases = [];
  for (let step = 0; step < STEPS_PER_DAY; step += 30) {
    const phase = skyPhaseAt(step);
    phases.push({
      step,
      phase,
      weights: SKY_TIMES.map((time) => phaseWeight(phase, time)),
    });
  }
  const altitudes = [];
  for (let y = SKY_TOP - 64; y <= SKY_TOP + SKY_HEIGHT + 64; y += 37) {
    altitudes.push({ y, altitude: altitudeAtWorldY(y) });
  }
  write('sky.json', {
    skyTop: SKY_TOP,
    skyHeight: SKY_HEIGHT,
    background: SKY_BACKGROUND,
    starFloor: STAR_FLOOR,
    cloudTint: CLOUD_TINT,
    altitudeSteps: SKY_ALTITUDE_STEPS,
    colors,
    stars: makeStars(),
    clouds: makeClouds(),
    phases,
    altitudes,
  }, true);
}

/** The states the elevator sections read, each stepped by the full tower engine to its next 08:30. */
const ELEVATOR_STATES = ['hundred-floor', 'vertical-slice'];
const morningStates = new Map<string, { fromStep: number; state: TowerState }>();

function morningState(name: string): { fromStep: number; state: TowerState } {
  const known = morningStates.get(name);
  if (known !== undefined) return known;
  const start = loadState(name);
  const state = engineStep(start, [], nextMorning(start.step) - start.step).state;
  const entry = { fromStep: start.step, state };
  morningStates.set(name, entry);
  return entry;
}

const SHAFT_TYPES: ShaftType[] = ['standard', 'service', 'express'];

/**
 * Every exported function of elevatorPlan.ts that takes no person: by shaft type, over a set of
 * door openness values, and over every shaft of hundred-floor and vertical-slice at their next
 * 08:30 (isBackedLevel on each level of the shaft, backdropKey, planShaft, and carOrigin at the
 * shaft's ends and at fractional positions between them).
 */
function elevatorPlanSection(): void {
  const openness: number[] = [];
  for (let eighth = 0; eighth <= 8; eighth += 1) openness.push(eighth / 8);
  openness.push(0.3, 0.55, 0.9);
  const types = SHAFT_TYPES.map((type) => {
    const size = carSize(type);
    const places = [];
    for (let n = 0; n < 12; n += 1) places.push(riderPlace(type, n));
    return {
      type,
      shaftWidthPixels: shaftWidthPixels(type),
      carSize: size,
      doorOpening: doorOpeningOf(size),
      riderSlotCount: riderSlotCount(type),
      doorLeafWidth: openness.map((value) => doorLeafWidth(type, value)),
      riderPlace: places,
    };
  });
  const steps = [];
  for (const start of [0, 0.25, 0.5, 0.9, 1]) {
    for (const open of [true, false]) {
      for (const amount of [0, 0.1, 0.5, 1.5]) {
        steps.push({ openness: start, open, amount, result: stepOpenness(start, open, amount) });
      }
    }
  }
  const ranges = [];
  for (const range of [
    { lowest: 10, highest: 20 },
    { lowest: 0, highest: 0 },
  ]) {
    for (const position of [-1, -0.5, 0, 8.5, 9, 9.5, 10, 15, 20, 20.5, 21, 21.5]) {
      ranges.push({ ...range, position, result: carInRange(position, range) });
    }
  }
  const states: Record<string, unknown> = {};
  for (const name of ELEVATOR_STATES) {
    const { fromStep, state } = morningState(name);
    const snapshot = buildSnapshot(state, null);
    const structure = new Map<Level, string>();
    const levels: Record<string, string> = {};
    for (const [level, row] of Object.entries(snapshot.grid.levels)) {
      structure.set(Number(level), row.structure);
      levels[level] = row.structure;
    }
    const shafts = snapshot.shafts.map((shaft) => {
      const backed: boolean[] = [];
      for (let index = levelToIndex(shaft.bottom); index <= levelToIndex(shaft.top); index += 1) {
        backed.push(isBackedLevel(shaft, indexToLevel(index), structure));
      }
      const bottom = levelToIndex(shaft.bottom);
      const top = levelToIndex(shaft.top);
      const origins = [
        bottom,
        top,
        bottom + 0.5,
        (bottom + top) / 2,
        top - 0.25,
        bottom + 0.125,
      ].map((position) => ({ position, ...carOrigin(shaft, position) }));
      return {
        shaft: { ...shaft },
        backed,
        backdropKey: backdropKey(shaft, structure),
        pieces: planShaft(shaft, structure),
        origins,
      };
    });
    // The fixtures have structure behind every shaft level; a copy of the rows with every third
    // level gone and a gap cut into every other one covers the brick and the missing rows.
    const sparse = new Map<Level, string>();
    const sparseLevels: Record<string, string> = {};
    for (const [level, row] of structure) {
      const index = levelToIndex(level);
      if (index % 3 === 0) continue;
      const cut = index % 2 === 0 ? row : row.slice(0, 101) + '.' + row.slice(102);
      sparse.set(level, cut);
      sparseLevels[String(level)] = cut;
    }
    const sparseShafts = snapshot.shafts.map((shaft) => ({
      id: shaft.id,
      backdropKey: backdropKey(shaft, sparse),
      pieces: planShaft(shaft, sparse),
    }));
    states[name] = {
      fromStep,
      step: state.step,
      hash: hashState(state),
      levels,
      shafts,
      sparse: { levels: sparseLevels, shafts: sparseShafts },
    };
  }
  write('elevator-plan.json', { openness, types, stepOpenness: steps, carInRange: ranges, states });
}

/**
 * The shafts and cars buildSnapshot reports for hundred-floor and vertical-slice at their next
 * 08:30 (shaftView and carViews are private to snapshot.ts).
 */
function carViewsSection(): void {
  const states: Record<string, unknown> = {};
  for (const name of ELEVATOR_STATES) {
    const { fromStep, state } = morningState(name);
    const snapshot = buildSnapshot(state, null);
    states[name] = {
      fromStep,
      step: state.step,
      hash: hashState(state),
      shafts: snapshot.shafts,
      cars: snapshot.cars,
    };
  }
  write('car-views.json', { states });
}

/** Seeds whose layouts, and placements in every state, the interior section writes. */
const INTERIOR_SEEDS = Array.from({ length: 20 }, (_, i) => i + 1);

/**
 * Every interior spec, above ground and (when it has windows) below: the spec itself, the layout
 * of seeds 1 to 20, and for the same seeds what buildInterior draws in each state, read back from
 * the Pixi sprites it makes. The sprite x of a flipped prop is its right edge, as Pixi places it.
 */
function interiorSection(): void {
  const registry = {
    texture: (id: string) =>
      new Texture({ source: new TextureSource({ width: 1, height: 1 }), label: id }),
  } as unknown as Parameters<typeof buildInterior>[0];
  const specs: Record<string, unknown> = {};
  for (const found of Object.values(INTERIOR_SPECS)) {
    const variants: [string, InteriorSpec][] = [[found.unitType, found]];
    if (found.windows.length > 0)
      variants.push([`${found.unitType}/underground`, undergroundSpec(found)]);
    for (const [key, spec] of variants) {
      const layouts: Record<string, unknown> = {};
      const placements: Record<string, unknown> = {};
      for (const seed of INTERIOR_SEEDS) {
        const layout = interiorLayoutFor(spec, seed);
        layouts[seed] = layout;
        const byState: Record<string, unknown> = {};
        for (const state of spec.states) {
          const room = buildInterior(registry, spec, layout, { state, time: 'day' });
          byState[state] = room.children
            .filter((child) => child instanceof Sprite)
            .map((child) => ({
              id: (child as unknown as { texture: { label: string } }).texture.label,
              x: child.x,
              y: child.y,
              flip: child.scale.x < 0,
            }));
        }
        placements[seed] = byState;
      }
      specs[key] = { spec, layouts, placements };
    }
  }
  write(
    'interior.json',
    {
      retailLines: [0, 1, 2, 3].map(
        (line) => interiorSpecOf('retail-shop', (line << 30) >>> 0)?.unitType,
      ),
      specs,
    },
    true,
  );
}

/** The lobby runs of a snapshot: main lobby on level 1, sky lobbies, and any other lobby row. */
function lobbyRuns(rows: Map<Level, string>): { level: Level; from: number; to: number }[] {
  const runs: { level: Level; from: number; to: number }[] = [];
  for (const [level, row] of rows) {
    let column = 0;
    while (column < row.length) {
      if (row[column] !== 'l') {
        column += 1;
        continue;
      }
      let end = column;
      while (end + 1 < row.length && row[end + 1] === 'l') end += 1;
      runs.push({ level, from: column, to: end });
      column = end + 1;
    }
  }
  return runs;
}

function snapshotRows(name: string): Map<Level, string> {
  const snapshot = buildSnapshot(loadState(name), null);
  const rows = new Map<Level, string>();
  for (const [level, row] of Object.entries(snapshot.grid.levels))
    rows.set(Number(level), row.structure);
  return rows;
}

const SKY_LOBBY_LEVELS = [15, 30, 45, 60, 75, 90];
const MAIN_LOBBY_END_MARGIN = 3;

/**
 * Spans the fixture towers lack (they have no sky lobby and one roof each): a few widths on the
 * sky lobby levels and on other levels, so every branch of the plans is compared.
 */
function extraSpans(
  tower: string,
  levels: readonly Level[],
): { tower: string; level: Level; from: number; to: number }[] {
  const spans: { tower: string; level: Level; from: number; to: number }[] = [];
  for (const level of levels) {
    for (const [from, to] of [
      [0, 2],
      [4, 9],
      [10, 40],
      [120, 374],
    ] as const)
      spans.push({ tower, level, from, to });
  }
  return spans;
}

/** planLobbyProps and planLobbyPictures over every lobby run of hundred-floor and every-unit, with the options structurePlan uses. */
function lobbyPlanSection(): void {
  const cases: unknown[] = [];
  const runs = ['hundred-floor', 'every-unit'].flatMap((name) =>
    lobbyRuns(snapshotRows(name)).map((run) => ({ tower: name, ...run })),
  );
  runs.push(...extraSpans('extra', [1, ...SKY_LOBBY_LEVELS, 5, 47]));
  {
    for (const { tower: name, ...run } of runs) {
      const main = run.level === 1;
      const sky = SKY_LOBBY_LEVELS.includes(run.level);
      const endMargin = main ? MAIN_LOBBY_END_MARGIN : undefined;
      const kinds = sky ? LOBBY_KINDS.filter((kind) => kind.sky === true) : undefined;
      cases.push({
        tower: name,
        ...run,
        endMargin: endMargin ?? null,
        sky,
        props: planLobbyProps(run.level, run, { endMargin, kinds }),
        pictures: planLobbyPictures(run.level, run, { endMargin }),
      });
    }
  }
  write('lobby-plan.json', { cases });
}

/** planRooftopProps over every roof span of hundred-floor and every-unit: built cells, not ruins, under an empty cell. */
function rooftopPlanSection(): void {
  const cases: unknown[] = [];
  for (const name of ['hundred-floor', 'every-unit']) {
    const rows = snapshotRows(name);
    for (const [level, row] of rows) {
      const above = rows.get(level === -1 ? 1 : level + 1) ?? '';
      let column = 0;
      while (column < row.length) {
        const free = (at: number) =>
          at < row.length && row[at] !== '.' && row[at] !== 'r' && (above[at] ?? '.') === '.';
        if (!free(column)) {
          column += 1;
          continue;
        }
        let end = column;
        while (free(end + 1)) end += 1;
        cases.push({
          tower: name,
          level,
          from: column,
          to: end,
          props: planRooftopProps(level, { from: column, to: end }),
        });
        column = end + 1;
      }
    }
  }
  for (const { level, from, to } of extraSpans('extra', [-3, 1, 2, 15, 33, 99, 100])) {
    cases.push({ tower: 'extra', level, from, to, props: planRooftopProps(level, { from, to }) });
  }
  write('rooftop-plan.json', { cases });
}

/** Unit types tried in a row on the empty level 9 of every-unit; the ones the engine accepts become sites. */
const SITE_ROW_TYPES: UnitType[] = [
  'office',
  'condo',
  'fast-food',
  'restaurant',
  'retail-shop',
  'single-room',
  'double-room',
  'suite',
  'cinema',
  'party-hall',
  'security',
  'medical-center',
  'housekeeping',
  'library',
  'gym',
  'lounge',
];
const SITE_ROW_LEVEL = 9;

let siteRowCache: TowerState | undefined;

/**
 * every-unit with a row of construction sites built on its empty level 9, through the engine. Each
 * site then gets another share of its points, so the sites stand at many percents.
 */
function siteRowState(): TowerState {
  if (siteRowCache !== undefined) return siteRowCache;
  let state = loadState('every-unit');
  let x = 0;
  for (const [index, type] of SITE_ROW_TYPES.entries()) {
    const command = { type: 'buildUnit' as const, unitType: type, x, level: SITE_ROW_LEVEL };
    const result = engineStep(state, [{ id: `site-${index}`, command }], 0);
    if (result.results[0]?.ok !== true) continue;
    state = result.state;
    x += UNIT_CATALOG[type].width;
  }
  const sites = Object.values(state.sites).sort((a, b) => a.level - b.level || a.x - b.x);
  sites.forEach((site, index) => {
    site.points = (constructionPointsFor(site.type) * ((index * 13 + 5) % 100)) / 100;
  });
  siteRowCache = state;
  return state;
}

/** One percent in each build stage, so every stage of a site is drawn once. */
function stagePercents(): number[] {
  const percents: number[] = [];
  let last: number | undefined;
  for (let percent = 0; percent < 100; percent += 1) {
    const stage = buildStageFor(percent);
    if (stage !== null && stage.index !== last) {
      percents.push(percent);
      last = stage.index;
    }
  }
  return percents;
}

/**
 * buildStageFor for percent 0 to 100, and siteRects of each site of the site row tower at one
 * percent of every stage, over the box the unit layer gives it (in pixels of its bottom level).
 */
function constructionSection(): void {
  const stages = [];
  for (let percent = 0; percent <= 100; percent += 1) {
    stages.push({ percent, stage: buildStageFor(percent) });
  }
  const state = siteRowState();
  const percents = stagePercents();
  const sites = Object.values(state.sites)
    .sort((a, b) => a.level - b.level || a.x - b.x)
    .map((site) => {
      const { width, height } = footprintOf(site.type);
      const box = {
        x: site.x * TILE_WIDTH,
        y: -(height - 1) * FLOOR_HEIGHT,
        width: width * TILE_WIDTH,
        height: height * FLOOR_HEIGHT,
      };
      return {
        id: site.id,
        type: site.type,
        box,
        rects: percents.map((percent) => {
          const stage = buildStageFor(percent);
          if (stage === null) throw new Error(`no stage at ${percent}`);
          return { percent, rects: siteRects(stage, box) };
        }),
      };
    });
  write('construction.json', { stages, sites });
}

/**
 * The site entries of buildSnapshot for the site row tower, which is written beside them, and the
 * subject and state planUnit draws each site with at the tower's step.
 */
function siteViewsSection(): void {
  const state = siteRowState();
  write('site-state.json', state, true);
  const sites = buildSnapshot(state, null)
    .units.filter((unit) => unit.construction !== undefined)
    .map((unit) => {
      const drawing = planUnit(unit, 'day', null, openVenuesAt(state.step), hourOfStep(state.step));
      if (drawing === null) throw new Error(`planUnit drew nothing for ${unit.id}`);
      return {
        id: unit.id,
        type: unit.type,
        x: unit.x,
        level: unit.level,
        variant: unit.variant,
        construction: unit.construction,
        subject: drawing.subject,
        state: drawing.variant.state,
        noAccess: drawing.noAccess === true,
      };
    });
  write('site-views.json', { step: state.step, sites });
}

/** Hours past the fixture's step at which venue-views reads the venues again: the afternoon to past midnight. */
const VENUE_VIEW_HOURS = 12;

/**
 * The venue and lease fields of buildSnapshot's units for every-unit and vertical-slice, read once an
 * hour for VENUE_VIEW_HOURS hours of running the engine from the fixture's step, so crews come and
 * go, customers are served and the closing piles of garbage appear. Unity runs its engine the same
 * steps and checks the fields LayoutBuilder reads from the state against these.
 */
function venueViewsSection(): void {
  const views: Record<string, unknown> = {};
  for (const name of ['every-unit', 'vertical-slice']) {
    let state = loadState(name);
    const hours: unknown[] = [];
    for (let hour = 1; hour <= VENUE_VIEW_HOURS; hour += 1) {
      state = engineStep(state, [], STEPS_PER_GAME_HOUR).state;
      const units = buildSnapshot(state, null)
        .units.filter((unit) => unit.construction === undefined)
        .filter(
          (unit) =>
            isCrewOrHoursVenue(unit.type) || unit.listed !== undefined || unit.leased === true,
        )
        .map((unit) => ({
          id: unit.id,
          type: unit.type,
          leased: unit.leased === true,
          listed: unit.listed ?? null,
          staffed: unit.staffed !== false,
          serving: unit.serving === true,
          hours: unit.hours ?? null,
          garbage: unit.garbage ?? 0,
        }));
      hours.push({ step: state.step, units });
    }
    views[name] = hours;
  }
  write('venue-views.json', views);
}

/**
 * The values the web's overlays read for every unit and site of every-unit and vertical-slice:
 * buildSnapshot's overlays block, by unit id. grade is the evaluation grade (null when the unit is
 * not evaluated or has no grade yet), price the band of the price against the appraisal (null for a
 * type with no price), room the hotel room state (null for anything but a hotel room). occupied is
 * the unit view's flag the hotel overlay falls back on. Sites come with site: true.
 */
function overlaySection(): void {
  for (const name of ['every-unit', 'vertical-slice']) {
    const snapshot = buildSnapshot(loadState(name), null);
    const { evaluation, price, hotel } = snapshot.overlays;
    const units = snapshot.units.map((unit) => ({
      id: unit.id,
      type: unit.type,
      site: unit.construction !== undefined,
      occupied: unit.occupied,
      grade: evaluation[unit.id] ?? null,
      price: price[unit.id] ?? null,
      room: hotel[unit.id] ?? null,
    }));
    write(`overlay-${name}.json`, { step: snapshot.step, units });
  }
}

/** buildHeatData of the host for every state fixture with heat, noise and dirt. */
function heatViewSection(): void {
  const views: Record<string, unknown> = {};
  for (const name of ['every-unit', 'ten-floor-office', 'bomb-search']) {
    const state = loadState(name);
    views[name] = { noise: buildHeatData(state, 'noise'), dirt: buildHeatData(state, 'dirt') };
  }
  write('heat-view.json', views, true);
}

/** The elapsed times, in ms, at which the event-plan section reads every timed function. */
const EVENT_PLAN_TIMES = [0, 100, 500, 1000];

/** The ruined cells the event-plan section blasts in every state: two ranges, one cut short of a sprite. */
const EVENT_PLAN_BLAST_CELLS = [
  { level: 1, x0: 0, x1: 7 },
  { level: 5, x0: 100, x1: 109 },
];

/**
 * Every exported function of eventPlan.ts for event-showcase (a fire), vip-wedding (a wedding) and
 * bomb-search (a bomb search), each stepped by the full tower engine until its event is active: the
 * fire and the bomb are active in the fixtures, and vip-wedding runs until its first guest is in the
 * tower. The looping drawings carry their frame at
 * each EVENT_PLAN_TIMES; the transient plans are read at the same times. TransientEffects receives a
 * fixed list of client events. The C# test loads the same state and compares.
 */
function eventPlanSection(): void {
  const active: Record<string, (state: TowerState) => boolean> = {
    'event-showcase': (state) => state.activeEvents.some((event) => event.kind === 'fire'),
    // Pending with a guest in the tower, so the guest tint has someone to mark.
    'vip-wedding': (state) =>
      state.wedding !== null &&
      state.wedding.outcome === 'pending' &&
      (weddingOf(buildEventViews(state))?.guests.size ?? 0) > 0,
    'bomb-search': (state) => state.activeEvents.some((event) => event.kind === 'bomb'),
  };
  const plans: Record<string, unknown> = {};
  for (const [name, isActive] of Object.entries(active)) {
    let state = loadState(name);
    const fromStep = state.step;
    while (!isActive(state)) {
      if (state.step - fromStep > STEPS_PER_DAY)
        throw new Error(`${name}: no active event within a day`);
      state = engineStep(state, [], 1).state;
    }
    const views = buildEventViews(state);
    const snapshot = buildSnapshot(state, null);
    const units = snapshot.units.filter((unit) => unit.construction === undefined);
    const fire = fireSpansOf(views);
    const wedding = weddingOf(views);
    let towerTop = 1;
    for (const level of Object.keys(snapshot.grid.levels))
      towerTop = Math.max(towerTop, Number(level));
    const loops = [
      ...planFire(fire),
      ...planRoaches(units),
      ...(wedding === null
        ? []
        : planCathedral(wedding.cathedral, new Map(units.map((unit) => [unit.id, unit])))),
    ];
    const water = waterTargetOf(fire);
    const effects = new TransientEffects();
    const bomb = {
      type: 'disaster',
      step: state.step,
      kind: 'bomb',
      cells: EVENT_PLAN_BLAST_CELLS,
    } as const;
    const news = (key: string, step: number) =>
      ({ type: 'news', step, key, unitId: null, params: {} }) as const;
    const received = [
      effects.receive([bomb, { ...bomb, cells: [] }, { ...bomb, kind: 'fire' }]),
      effects.receive([news('news.fireHelicopter', state.step), news('news.fireOut', state.step)]),
      effects.receive([news('news.santa', state.step), news('news.santa', state.step)]),
      effects.receive([news('news.santa', state.step + 1)]),
    ].map((list) => list.map((effect) => effect.kind));
    plans[name] = {
      fromStep,
      step: state.step,
      hash: hashState(state),
      fire,
      wedding:
        wedding === null
          ? null
          : { cathedral: wedding.cathedral, guests: [...wedding.guests].sort() },
      towerTop,
      loops: loops.map((drawing) => ({
        ...drawing,
        at: EVENT_PLAN_TIMES.map((time) => frameAt(drawing, time)),
      })),
      water,
      waterDropStartMs: water === null ? null : waterDropStartMs(water),
      received,
      times: EVENT_PLAN_TIMES,
      blastCells: EVENT_PLAN_BLAST_CELLS,
      blast: EVENT_PLAN_TIMES.map((time) => planBlast(EVENT_PLAN_BLAST_CELLS, time)),
      helicopter: EVENT_PLAN_TIMES.map((time) => planHelicopter(time, water, towerTop)),
      helicopterWithoutFire: EVENT_PLAN_TIMES.map((time) => planHelicopter(time, null, towerTop)),
      santa: EVENT_PLAN_TIMES.map((time) => planSanta(time, towerTop)),
    };
  }
  write('event-plan.json', plans, true);
}

/**
 * What the inspection and goals windows show. First part: progressView of the host for every-unit and
 * vertical-slice at the step their fixture is saved at, with the population buildSnapshot passes it.
 */
function inspectSection(): void {
  for (const name of ['every-unit', 'vertical-slice']) {
    const state = loadState(name);
    write(`progress-${name}.json`, progressView(state, populationOf(state).total));
  }
  inspectViewsSection();
}

/** The people the inspect fixtures sample: the first ones by person number. */
const INSPECTED_PEOPLE = 50;
/** Added to the sample: the first people by number who are on a trip (trek phase not idle). */
const INSPECTED_TRAVELERS = 20;
/** Added to the sample: the first drivers by number whose vehicle is parked in the tower. */
const INSPECTED_DRIVERS = 5;

type InspectEntry = { target: { kind: string; id: string }; data: unknown };

/**
 * The people of the sample: the first 50 by number, then the first 20 on a trip and the first 5
 * with a parked vehicle who are not in it yet, by number.
 */
function inspectedPeople(state: TowerState): number[] {
  const pool = state.people;
  const numbers = [...pool.id].sort((a, b) => a - b);
  const slotOf = new Map<number, number>();
  pool.id.forEach((number, slot) => slotOf.set(number, slot));
  const sample = numbers.slice(0, INSPECTED_PEOPLE);
  const rest = numbers.filter((number) => !sample.includes(number));
  const travelers = rest
    .filter((number) => trekPhaseAt(pool, slotOf.get(number) as number) !== 'idle')
    .slice(0, INSPECTED_TRAVELERS);
  const drivers = rest
    .filter((number) => !travelers.includes(number) && state.parking.spaces[number] !== undefined)
    .slice(0, INSPECTED_DRIVERS);
  return [...sample, ...travelers, ...drivers];
}

/** What inspect.ts answers for every unit and site, the sampled people, every shaft and every lobby. */
function inspectEntries(state: TowerState): InspectEntry[] {
  const entries: InspectEntry[] = [];
  for (const id of [...Object.keys(state.units), ...Object.keys(state.sites)]) {
    entries.push({ target: { kind: 'unit', id }, data: inspectUnit(state, id) });
  }
  for (const number of inspectedPeople(state)) {
    const id = `p${number}`;
    entries.push({ target: { kind: 'person', id }, data: inspectPerson(state, id) });
  }
  for (const id of Object.keys(state.shafts)) {
    entries.push({ target: { kind: 'shaft', id }, data: inspectShaft(state, id) });
  }
  for (const lobby of lobbiesOf(state.grid)) {
    entries.push({ target: { kind: 'lobby', id: lobby.id }, data: inspectLobby(state, lobby.id) });
  }
  return entries;
}

/** How many sampled people are on a trip, have a path, a destination and a parked vehicle. */
function personCoverage(entries: InspectEntry[]): Record<string, number> {
  const people = entries
    .filter((entry) => entry.target.kind === 'person')
    .map((entry) => entry.data as Record<string, unknown>);
  return {
    people: people.length,
    trips: people.filter((data) => data.destination !== null && data.destination !== undefined).length,
    paths: people.filter((data) => data.path !== undefined).length,
    unitDestinations: people.filter((data) => (data.destination as { kind?: string } | null)?.kind === 'unit').length,
    parked: people.filter((data) => data.parkedIn !== undefined).length,
  };
}

/**
 * A parked car for the morning part of every-unit. No fixture tower parks a car on its own: every-unit's
 * spaces are cut off from the street, and with ramps built to connect them no driver came in over 6
 * days of play. So the script parks the first sampled person in u29 the way the engine's own tests
 * do (state.parking.spaces[person] = space), and the C# test does the same before it inspects.
 */
const PARKED_SPACE: Record<string, number> = { 'every-unit': 29 };

/**
 * Second part: inspect.ts for every-unit and vertical-slice, twice. `saved` is at the step the
 * state fixture is saved at; `morning` is at its next 08:30 (the step of the people-views
 * fixtures), stepped by the full tower engine, when people are on their way, with the parked car of
 * PARKED_SPACE added. The run fails when a tower's sample has no person on a trip, with a path or
 * going to a unit, or when no tower has a parked car, so coverage cannot drop back to zero.
 */
function inspectViewsSection(): void {
  let parked = 0;
  for (const name of ['every-unit', 'vertical-slice']) {
    const saved = loadState(name);
    // A copy: the elevator sections share the stepped state.
    const morning = structuredClone(morningState(name).state);
    const parkedCars: { person: number; space: number }[] = [];
    const space = PARKED_SPACE[name];
    if (space !== undefined) {
      const person = inspectedPeople(morning)[0] as number;
      morning.parking.spaces[person] = space;
      parkedCars.push({ person, space });
    }
    const savedEntries = inspectEntries(saved);
    const morningEntries = inspectEntries(morning);
    const coverage = { saved: personCoverage(savedEntries), morning: personCoverage(morningEntries) };
    for (const field of ['trips', 'paths', 'unitDestinations']) {
      if ((coverage.saved[field] ?? 0) + (coverage.morning[field] ?? 0) === 0) {
        throw new Error(`inspect-${name}.json: no sampled person with ${field}`);
      }
    }
    parked += (coverage.saved.parked ?? 0) + (coverage.morning.parked ?? 0);
    console.log(`inspect-${name}: ${JSON.stringify(coverage)}`);
    write(
      `inspect-${name}.json`,
      {
        saved: { step: saved.step, entries: savedEntries },
        morning: { step: morning.step, parked: parkedCars, entries: morningEntries },
      },
      true,
    );
  }
  if (parked === 0) throw new Error('inspect: no sampled person with a parked car');
}

/**
 * Every news key through client-events.ts, notice-params.ts and noticeText.ts: the engine event as
 * the engine writes it, and the key, text, stamp, alert flag and unit the web shows for it. Each key
 * is read with three samples of its parameters and steps (an above-ground level, a basement level
 * with a big amount, and a weekend step), and one key without a text shows its own name.
 */
function noticesSection(): void {
  const samples = [
    { step: 1234, level: 7, amount: 50_000, n: 3, m: 15, option: 'pay', unitId: null },
    { step: 6 * 60 * 24 * 5 + 6 * 17 + 3, level: -3, amount: 1_234_567, n: 12, m: 7, option: 'refuse', unitId: 'u12' },
    { step: 6 * 60 * 24 * 9 + 6 * 60 * 23 + 59, level: 120, amount: 5, n: 1, m: 100, option: 'search', unitId: null },
  ];
  // news.decisionDefault is worded by the client from the decision's kind (useNotices.ts), so it has no fixed text.
  const keys: string[] = [...NEWS_IDS.filter((id) => id !== 'news.decisionDefault'), 'news.notInTheTable'];
  const cases: unknown[] = [];
  for (const key of keys) {
    const text = (SPANISH_STRINGS as Record<string, string>)[key] ?? '';
    for (const sample of samples) {
      const params: Record<string, string | number> = {};
      for (const name of ['level', 'amount', 'n', 'm', 'option'] as const) {
        if (text.includes(`{${name}}`)) params[name] = sample[name];
      }
      const event = {
        type: 'news',
        step: sample.step,
        key,
        unitId: sample.unitId,
        params,
      } as unknown as EngineEvent;
      const client = toClientEvents([event])[0];
      if (client === undefined || client.type !== 'news') throw new Error(`${key}: no client event`);
      const notice = noticeFromView({
        id: 'n1.0',
        step: client.step,
        key: client.key,
        unitId: client.unitId,
        params: client.params,
      });
      cases.push({
        event,
        step: sample.step,
        expected: {
          key: notice.key,
          text: noticeBody(notice),
          stamp: noticeStamp(notice.step),
          alert: notice.alert,
          unitId: notice.unitId,
        },
      });
    }
  }
  write('notices.json', cases);
}

const SECTIONS: Record<string, () => void> = {
  layout: layoutSection,
  'structure-plan': structurePlanSection,
  'unit-plan': unitPlanSection,
  'person-look': personLookSection,
  'people-views': peopleViewsSection,
  'flight-motion': flightMotionSection,
  'inside-motion': insideMotionSection,
  'time-of-day': timeOfDaySection,
  'elevator-plan': elevatorPlanSection,
  'car-views': carViewsSection,
  interior: interiorSection,
  'lobby-plan': lobbyPlanSection,
  'rooftop-plan': rooftopPlanSection,
  construction: constructionSection,
  'site-views': siteViewsSection,
  'heat-view': heatViewSection,
  overlay: overlaySection,
  'venue-views': venueViewsSection,
  'event-plan': eventPlanSection,
  sky: skySection,
  inspect: inspectSection,
  notices: noticesSection,
};

function main(): void {
  const args = process.argv.slice(2);
  const index = args.indexOf('--only');
  const only = index >= 0 ? (args[index + 1] ?? '').split(',').filter((s) => s.length > 0) : null;
  for (const name of only ?? Object.keys(SECTIONS)) {
    const section = SECTIONS[name];
    if (section === undefined) {
      throw new Error(`Unknown section "${name}"; known: ${Object.keys(SECTIONS).join(', ')}`);
    }
    section();
  }
}

main();
