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
import { UNIT_CATALOG, type Level, type Snapshot, type TowerState, type UnitType } from '../../packages/shared/src';
import { buildSnapshot } from '../../packages/host/src';
import { peopleViews } from '../../packages/host/src/views/snapshot';
import { step as engineStep } from '../../packages/engine/src/step';
import { listPeople } from '../../packages/engine/src/people';
import { hashState } from '../../packages/engine/src/hash';
import { STEPS_PER_DAY } from '../../packages/engine/src/clock';
import { STEPS_PER_HOUR, STEPS_PER_MINUTE } from '../../packages/engine/src/calendar';
import { flightPose, type FlightSpan } from '../../apps/web/src/render/flightMotion';
import { interiorSpecOf } from '../../apps/web/src/render/interior';
import { coveredRows } from '../../apps/web/src/render/unitCover';
import { HIGHEST_LEVEL, LOWEST_LEVEL } from '../../apps/web/src/render/levels';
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

function write(name: string, value: unknown): void {
  mkdirSync(outDir, { recursive: true });
  writeFileSync(resolve(outDir, name), `${JSON.stringify(value, null, 1)}\n`);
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

const SECTIONS: Record<string, () => void> = {
  layout: layoutSection,
  'structure-plan': structurePlanSection,
  'unit-plan': unitPlanSection,
  'person-look': personLookSection,
  'people-views': peopleViewsSection,
  'flight-motion': flightMotionSection,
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
