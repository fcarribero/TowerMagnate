/**
 * Writes the saved states the C# engine must load and save unchanged. Each state is the text of
 * `serializeState` with `schemaVersion` set to 1, and `state-hashes.json` holds its `hashState`.
 * It also writes `catalog.json`: every data constant of the shared modules the C# port copies.
 * Run with `pnpm exec tsx scripts/engine-cs/state-fixtures.ts`.
 */
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import * as balanceModule from '../../packages/shared/src/balance';
import * as cadenceModule from '../../packages/shared/src/cadence';
import * as flightModule from '../../packages/shared/src/flight';
import * as ledgerModule from '../../packages/shared/src/ledger';
import * as levelsModule from '../../packages/shared/src/levels';
import * as messagesModule from '../../packages/shared/src/messages';
import * as namesModule from '../../packages/shared/src/names';
import * as peopleModule from '../../packages/shared/src/people';
import * as peopleSchedulesModule from '../../packages/shared/src/people-schedules';
import * as progressModule from '../../packages/shared/src/progress';
import * as stairsSpacingModule from '../../packages/shared/src/stairs-spacing';
import * as unitsModule from '../../packages/shared/src/units';
import {
  UNIT_CATALOG,
  UNIT_TYPES,
  upgradesOf,
  type BombThreat,
  type Fire,
  type QueuedCommand,
  type TowerState,
  type UnitType,
} from '../../packages/shared/src';
import { STEPS_PER_HOUR } from '../../packages/engine/src/calendar';
import { STEPS_PER_DAY } from '../../packages/engine/src/clock';
import { openFire } from '../../packages/engine/src/events/decisions';
import { noDamage } from '../../packages/engine/src/events/fire-cells';
import { igniteLevel } from '../../packages/engine/src/events/fire';
import { openRandomBombThreat } from '../../packages/engine/src/events/bomb';
import { hashState } from '../../packages/engine/src/hash';
import { serializeState } from '../../packages/engine/src/serialization';
import { starCheckHook } from '../../packages/engine/src/stars';
import { namedTowerSystems, step } from '../../packages/engine/src/step';
import { stepAcceptingStars } from '../../packages/engine/src/testing/accept-stars';
import { eventShowcaseTower } from '../../packages/engine/src/testing/event-showcase-tower';
import { hundredFloorTower } from '../../packages/engine/src/testing/hundred-floor-tower';
import { runScenario } from '../../packages/engine/src/testing/scenario';
import { tenFloorOfficeTowerPlan } from '../../packages/engine/src/testing/ten-floor-office-tower';
import {
  buildTower,
  plainTowerPlan,
  type PlannedUnit,
} from '../../packages/engine/src/testing/tower-builder';
import {
  createVerticalSliceEngine,
  verticalSliceTower,
} from '../../packages/engine/src/testing/vertical-slice';

const here = dirname(fileURLToPath(import.meta.url));
const outDir = resolve(here, '../../packages/engine-cs/fixtures/states');

function tenFloorOffice(): TowerState {
  return runScenario({ tower: buildTower(tenFloorOfficeTowerPlan()).state, days: 2 }).state;
}

function verticalSlice(): TowerState {
  const engine = createVerticalSliceEngine();
  let state = verticalSliceTower();
  for (let day = 0; day < 3; day++) {
    state = stepAcceptingStars(engine.step, state, [], STEPS_PER_DAY).state;
  }
  return state;
}

function hundredFloor(): TowerState {
  return runScenario({ tower: hundredFloorTower(), days: 1 }).state;
}

/** The showcase tower with a fire lit on level 40 at 15:00 of day 2, then run for two hours. */
function eventShowcase(): TowerState {
  const state = eventShowcaseTower();
  state.step = 2 * STEPS_PER_DAY + 15 * STEPS_PER_HOUR;
  const context = { state, events: [] };
  const fire = openFire(context, 40) as Fire;
  igniteLevel(context, fire, 40, 150, noDamage());
  const after = stepAcceptingStars(step, state, [], 2 * STEPS_PER_HOUR).state;
  if (after.activeEvents.length === 0) throw new Error('The fire ended before the save');
  return after;
}

/**
 * The event showcase tower with a VIP visit, a wedding, a critic's visit and awards written in by
 * hand, since no helper reaches them in a short run. Nothing steps after the edit.
 */
function vipAndWedding(): TowerState {
  const state = eventShowcaseTower();
  const day = 5;
  state.step = day * STEPS_PER_DAY + 13 * STEPS_PER_HOUR;
  const cathedral = Object.values(state.units).find((unit) => unit.type === 'cathedral');
  const suite = Object.values(state.units).find((unit) => unit.type === 'single-room');
  if (!cathedral || !suite) throw new Error('The showcase tower lost its cathedral or room');
  state.vipVisit = {
    id: 'e9',
    day,
    startedAtStars: 3,
    unitId: suite.id,
    personId: null,
    outcome: 'pending',
  };
  state.wedding = {
    day,
    cathedral: cathedral.id,
    arrivals: [state.step + 30, state.step + 45],
    inside: 4,
    outcome: 'pending',
  };
  state.lastWeddingDay = day;
  state.starsPending = false;
  state.progress = {
    milestones: {},
    story: {
      kind: 'critic',
      startStep: state.step - STEPS_PER_DAY,
      endStep: state.step + STEPS_PER_DAY,
    },
    storiesDone: 2,
    lastAwards: { year: 1, month: 2, won: ['hotel', 'growth'] },
    awardsWon: 3,
    loan: 1_000_000,
  };
  return state;
}

const SHAFT_UNIT_TYPES: ReadonlySet<UnitType> = new Set([
  'floor',
  'lobby',
  'stairs',
  'escalator',
  'standard-elevator',
  'service-elevator',
  'express-elevator',
]);
const BASEMENTS = 3;
const TOP_FLOOR = 40;

/** Two of every fixed-height unit type, basement types from level -3 up, laid in rows. */
function everyUnitPlan(): PlannedUnit[] {
  const units: PlannedUnit[] = [];
  const above = { level: 2, x: 0, rowFloors: 1 };
  const below = { level: -BASEMENTS, x: 0, rowFloors: 1 };
  for (const type of UNIT_TYPES) {
    if (SHAFT_UNIT_TYPES.has(type)) continue;
    const definition = UNIT_CATALOG[type];
    if (definition.height.kind !== 'fixed') continue;
    const floors = definition.height.floors;
    const at = String(definition.placement.zone).includes('basement') ? below : above;
    for (let copy = 0; copy < 2; copy++) {
      if (at.x + definition.width > 355) {
        at.level += at.rowFloors;
        at.x = 0;
        at.rowFloors = 1;
      }
      units.push({ type, level: at.level, x: at.x });
      at.x += definition.width;
      at.rowFloors = Math.max(at.rowFloors, floors);
    }
  }
  if (below.level + below.rowFloors - 1 > -1) throw new Error('The basement units do not fit');
  return units;
}

/**
 * Every unit type at 6 stars, run 4 days, then a lobby upgrade, a unit upgrade, a switched-off
 * shaft, a named and followed person and a loan, run to 12:00, then a construction site with its
 * listing, price and priority set.
 */
function everyUnit(): TowerState {
  const units = everyUnitPlan();
  const tower = buildTower({
    ...plainTowerPlan(TOP_FLOOR, 0, 374),
    floors: [
      { from: -BASEMENTS, to: -1, x0: 0, x1: 374 },
      { from: 2, to: TOP_FLOOR, x0: 0, x1: 374 },
    ],
    units,
    shafts: [
      { type: 'standard', x: 360, bottom: -BASEMENTS, top: TOP_FLOOR, cars: 4 },
      { type: 'service', x: 366, bottom: 1, top: 20 },
    ],
  }).state;
  tower.stars = 6;
  tower.money = 50_000_000;
  let state = runScenario({ tower, days: 4 }).state;
  const security = Object.values(state.units).find((unit) => unit.type === 'security');
  const serviceShaft = Object.values(state.shafts).find((shaft) => shaft.type === 'service');
  if (!security || !serviceShaft)
    throw new Error('The tower has no security office or service shaft');
  const person = `p${state.people.id[0]}`;
  const morning: QueuedCommand[] = [
    { id: 'f1', command: { type: 'buyUpgrade', unitId: 'l1x0', upgradeId: 'plants' } },
    {
      id: 'f2',
      command: {
        type: 'buyUpgrade',
        unitId: security.id,
        upgradeId: upgradesOf('security')[0]?.id ?? '',
      },
    },
    { id: 'f3', command: { type: 'setShaftEnabled', shaftId: serviceShaft.id, enabled: false } },
    { id: 'f4', command: { type: 'renamePerson', personId: person, name: 'Ana' } },
    { id: 'f5', command: { type: 'followPerson', personId: person } },
    { id: 'f6', command: { type: 'takeLoan', amount: 500_000 } },
  ];
  state = runCommands(state, morning, 12 * STEPS_PER_HOUR);
  const siteId = `u${state.nextId}`;
  const site: QueuedCommand[] = [
    {
      id: 'f7',
      command: { type: 'buildUnit', unitType: 'office', x: 300, level: TOP_FLOOR },
    },
    { id: 'f8', command: { type: 'setListed', unitId: siteId, listed: false } },
    { id: 'f9', command: { type: 'setPrice', unitId: siteId, price: 12_000 } },
    { id: 'f10', command: { type: 'setSitePriority', unitId: siteId, priority: true } },
  ];
  state = runCommands(state, site, 1);
  if (!state.sites[siteId]) throw new Error('The site was finished before the save');
  return state;
}

function runCommands(state: TowerState, commands: QueuedCommand[], steps: number): TowerState {
  const result = step(state, commands, steps);
  const failed = result.results.filter((entry) => !entry.ok);
  if (failed.length > 0) throw new Error(`Commands failed: ${JSON.stringify(failed)}`);
  return result.state;
}

/** Offices and security on 20 floors at 2 stars, a bomb threat refused at 09:00, saved once a guard is searching. */
function bombSearch(): TowerState {
  const units: PlannedUnit[] = [
    { type: 'security', level: 1, x: 105 },
    { type: 'security', level: 1, x: 140 },
  ];
  for (let level = 2; level <= 20; level += 3) units.push({ type: 'office', level, x: 120 });
  const tower = buildTower({
    ...plainTowerPlan(20, 100, 199),
    units,
    shafts: [{ type: 'standard', x: 100, bottom: 1, top: 20, cars: 2 }],
  }).state;
  tower.stars = 2;
  let state = runScenario({ tower, days: 1 }).state;
  state = step(state, [], 9 * STEPS_PER_HOUR - 1).state;
  const threat = openRandomBombThreat({ state, events: [] }) as BombThreat;
  const refuse: QueuedCommand = {
    id: 'b1',
    command: { type: 'answerEvent', eventId: threat.id, choice: 'refuse' },
  };
  state = step(state, [refuse], 1).state;
  // Stop once a guard has arrived and has an end step, while the search is still under way.
  for (let at = 0; at < STEPS_PER_HOUR; at++) {
    const bomb = state.activeEvents.find((event): event is BombThreat => event.kind === 'bomb');
    if (!bomb?.search) throw new Error('The bomb search did not start or ended early');
    const guards = Object.values(bomb.search.guards);
    if (guards.some((guard) => guard.endStep !== null)) return state;
    state = step(state, [], 1).state;
  }
  throw new Error('No guard reached the bomb search');
}

const fixtures: Record<string, () => TowerState> = {
  'state-ten-floor-office': tenFloorOffice,
  'state-vertical-slice': verticalSlice,
  'state-hundred-floor': hundredFloor,
  'state-event-showcase': eventShowcase,
  'state-every-unit': everyUnit,
  'state-bomb-search': bombSearch,
  'state-vip-wedding': vipAndWedding,
};

mkdirSync(outDir, { recursive: true });
const hashes: Record<string, string> = {};
for (const [name, build] of Object.entries(fixtures)) {
  const state = build();
  state.schemaVersion = 1;
  const text = serializeState(state);
  const hash = hashState(state);
  if (hashState(JSON.parse(text)) !== hash) {
    throw new Error(`${name}: the live state and its saved text hash differently`);
  }
  writeFileSync(resolve(outDir, `${name}.json`), text);
  hashes[name] = hash;
  console.log(`${name}: ${text.length} chars, hash ${hash}`);
}
writeFileSync(resolve(outDir, 'state-hashes.json'), `${JSON.stringify(hashes, null, 2)}\n`);

/** `STARTING_MONEY` becomes `StartingMoney`, the name of the C# member. */
function pascalCase(name: string): string {
  return name
    .split('_')
    .map((part) => part.charAt(0) + part.slice(1).toLowerCase())
    .join('');
}

/** The upper-case data exports of a module under their C# names; functions are not data. */
function constantsOf(
  module: Record<string, unknown>,
  names: Record<string, string> = {},
): Record<string, unknown> {
  const out: Record<string, unknown> = {};
  for (const [name, value] of Object.entries(module)) {
    if (!/^[A-Z][A-Z0-9_]*$/.test(name) || typeof value === 'function') continue;
    out[names[name] ?? pascalCase(name)] = value;
  }
  return out;
}

function bitsOf(value: number): string {
  const view = new DataView(new ArrayBuffer(8));
  view.setFloat64(0, value);
  return view.getBigUint64(0).toString(16).padStart(16, '0');
}

/** The news rules live in messages.ts with the dialog texts, which the C# port leaves out. */
const newsModule = {
  NEWS_IDS: messagesModule.NEWS_IDS,
  NEWS_MIN_GAP_MINUTES: messagesModule.NEWS_MIN_GAP_MINUTES,
  NEWS_RULES: messagesModule.NEWS_RULES,
};

/**
 * The hook names of the first scheduler of step.ts, in the order it lists them. The list lives
 * inside step.ts, so this loads a second copy of step.ts and records each hook `createScheduler`
 * files under its time of day, which it does in list order. The star check scheduler comes next
 * in step.ts; its only hook ends the recording.
 */
async function towerHookNames(): Promise<string[]> {
  const names: string[] = [];
  const push = Array.prototype.push;
  let done = false;
  Array.prototype.push = function (this: unknown[], ...items: unknown[]): number {
    const item = items[0] as { name?: unknown; schedule?: unknown; run?: unknown } | undefined;
    const isHook =
      items.length === 1 &&
      typeof item === 'object' &&
      item !== null &&
      typeof item.name === 'string' &&
      typeof item.run === 'function' &&
      typeof item.schedule === 'object';
    if (!done && isHook) {
      if (item === (starCheckHook as unknown)) done = true;
      else if ((new Error().stack ?? '').includes('createScheduler'))
        names.push(item.name as string);
    }
    return push.apply(this, items);
  } as typeof Array.prototype.push;
  try {
    // A query makes Node load step.ts again; a variable keeps tsc from resolving the path.
    const secondCopy = '../../packages/engine/src/step.ts?tower-hook-names';
    await import(secondCopy);
  } finally {
    Array.prototype.push = push;
  }
  if (!done || names.length === 0) throw new Error('Could not read the hook list of step.ts');
  return names;
}

const catalog = {
  modules: {
    Balance: constantsOf(balanceModule),
    People: constantsOf(peopleModule),
    PeopleSchedules: constantsOf(peopleSchedulesModule),
    Levels: constantsOf(levelsModule),
    Names: constantsOf(namesModule),
    Cadence: constantsOf(cadenceModule),
    StairsSpacing: constantsOf(stairsSpacingModule),
    Flight: constantsOf(flightModule),
    Units: constantsOf(unitsModule),
    NewsRules: constantsOf(newsModule, {
      NEWS_IDS: 'NewsIds',
      NEWS_MIN_GAP_MINUTES: 'NewsMinGapMinutes',
      NEWS_RULES: 'Rules',
    }),
    // MILESTONE_BONUS_PERCENT is MilestoneBonusPercents in C#, where MilestoneBonusPercent is the function.
    Progress: constantsOf(progressModule, { MILESTONE_BONUS_PERCENT: 'MilestoneBonusPercents' }),
    // The C# class is LedgerCategories, since the state already has a Ledger class.
    Ledger: constantsOf(ledgerModule, { LEDGER_CATEGORIES: 'All' }),
  },
  // The names of the engine's systems in run order, from step.ts.
  towerSystemNames: namedTowerSystems.map((named) => named.name),
  // The hook names of the first scheduler of step.ts, in list order.
  towerHookNames: await towerHookNames(),
  // The C# port writes these two as literals instead of calling Math.pow.
  doubleBits: {
    HeatNoiseDecayMinute: bitsOf(balanceModule.HEAT_NOISE_DECAY_MINUTE),
    CarDirtDecayMinute: bitsOf(balanceModule.CAR_DIRT_DECAY_MINUTE),
  },
};
writeFileSync(resolve(outDir, '../catalog.json'), `${JSON.stringify(catalog, null, 2)}\n`);
console.log('catalog.json written');
