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
  UNIT_CATALOG,
  type Level,
  type ShaftType,
  type Snapshot,
  type TowerState,
  type UnitType,
} from '../../packages/shared/src';
import { buildSnapshot } from '../../packages/host/src';
import { peopleViews } from '../../packages/host/src/views/snapshot';
import { step as engineStep } from '../../packages/engine/src/step';
import { listPeople } from '../../packages/engine/src/people';
import { hashState } from '../../packages/engine/src/hash';
import { STEPS_PER_DAY } from '../../packages/engine/src/clock';
import { STEPS_PER_HOUR, STEPS_PER_MINUTE } from '../../packages/engine/src/calendar';
import { flightPose, type FlightSpan } from '../../apps/web/src/render/flightMotion';
import { insideLook } from '../../apps/web/src/render/insideMotion';
import { skyPhaseAt, skyTimeAt, timeOfDayAt } from '../../apps/web/src/render/timeOfDay';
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
import {
  levelsAffectedBy,
  planStructureRow,
  type LobbyHeight,
} from '../../apps/web/src/render/structurePlan';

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

/**
 * The sprite subject and state planUnit picks for every built unit of each state fixture, by day,
 * beside the unit fields the Unity layout carries. The layout has no venue hours, crews or
 * customers yet, so every venue counts as open and staffed: staffed, serving and hours are left
 * out of what planUnit sees, and no hour is given.
 */
function unitPlanSection(): void {
  const fixtures: Record<string, unknown> = {};
  for (const name of ALL_STATES) {
    const snapshot = buildSnapshot(loadState(name), null);
    fixtures[name] = snapshot.units
      .filter((unit) => unit.construction === undefined && isPlacedUnit(unit.type))
      .map((unit) => {
        const { staffed: _staffed, serving: _serving, hours: _hours, ...source } = unit;
        const drawing = planUnit(source, 'day');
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
          subject: drawing.subject,
          state: drawing.variant.state,
          bareRoom: drawing.interior !== undefined,
        };
      });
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

/** Seeds whose layouts the interior section writes, and the first of them whose placements it writes in every state. */
const INTERIOR_SEEDS = Array.from({ length: 20 }, (_, i) => i + 1);
const PLACEMENT_SEEDS = 3;

/**
 * Every interior spec, above ground and (when it has windows) below: the spec itself, the layout
 * of seeds 1 to 20, and for seeds 1 to 3 what buildInterior draws in each state, read back from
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
        if (seed > PLACEMENT_SEEDS) continue;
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
