/**
 * Writes the reference traces the C# engine is checked against, one file per case in
 * `packages/engine-cs/fixtures/traces/<case>.json`.
 * Run with `pnpm engine-cs:traces`. With `--dump <case> <day>` it also writes the canonical JSON
 * of that case's state at the end of that day (0-based) to `fixtures/traces/dumps/` (gitignored),
 * for finding the field that differs.
 *
 * Trace file:
 *   case          the case name
 *   seed          the seed of the starting tower
 *   engine        "full" (the tower engine), "no-events" (the tower systems without `eventsPhase`),
 *                 "vertical-slice" (the full engine with the slice's 09:00 bomb roll: a threat on
 *                 day 13 only, see `createVerticalSliceEngine`) or "economy" (`createEconomyEngine`
 *                 with this trace's `actions`: scheduler hooks, leases, hotel and condo systems)
 *   dayCount      the number of days played
 *   initialState  the serialized state at day 0 (`serializeState`, `schemaVersion` set to 1)
 *   commands      every command queued, in order: { step, id, command }. `step` is `state.step`
 *                 when the step call that took the command began. Includes the `acceptStars`
 *                 commands that `stepAcceptingStars` queues when the clock holds at a promotion
 *   preActions    changes made to the state between step calls, outside the engine: { step, action }.
 *                 Applied when `state.step` equals `step`, before that step's commands, once each.
 *                 Only action kind: { kind: 'openVipVisit', day }, which calls `openVipVisit(state,
 *                 day)` (packages/engine/src/events/vip.ts): if `state.vipVisit` is null it sets a
 *                 pending VIP visit for `day` with the current stars and a fresh id, else nothing.
 *   actions       only for the "economy" engine: its scripted actions, { step, action }
 *   days          one entry per day: { day, step, commandCount, hash, events }
 *                 `hash` is `hashState` after the day; `step` is the step reached;
 *                 `commandCount` is how many entries of `commands` were queued up to the end of that
 *                 day (day i queues commands[days[i-1].commandCount .. days[i].commandCount));
 *                 `events` are the engine events of the day, in order.
 *
 * Economy engine (source to mirror: packages/engine/src/testing/economy-scenario.ts,
 * `createEconomyEngine`). The systems run in this order on every step, after the step counter has
 * been incremented: the scheduler with the hooks [ledgerWeekRollHook, weeklyUpkeepHook,
 * ...venuePayoutHooks, scriptedHousekeeping]; the lease system; the hotel system; the condo
 * system; then the scripted-actions system. `scriptedHousekeeping` is a hook only this variant has:
 * at 11:00 every day it sets every unit with `hotel.state === 'dirty'` to 'clean'. The scripted
 * actions system runs each action whose `step` equals `state.step` as that system sees it (the
 * step just reached): moveIn -> `moveInTenant(context, unitId)`, sellCondo ->
 * `sellCondo(context, unitId)`, checkIn -> `checkIn(context, unitId)`, visits ->
 * `recordVenueVisit(state, unitId)` called `count` times. Actions at one step run in list order.
 * The command handlers are the tower's. Days are played with plain step calls (no rating accepts).
 *
 * Replaying: for each day, take its commands. While commands remain or the step is below the end
 * of the day, queue the commands that have `step` equal to the current step (apply the
 * preActions of that step first) and run to the next command step or the end of the day.
 * This script does exactly that after each case and checks the hashes before writing.
 *
 * A file over 5 MB would keep every hash but replace `events` by `eventCount` and `eventsHash`
 * (hash of the canonical JSON of the day's events). No case needed it when this was written.
 *
 * Dropped cases: none. The hotel and economy cases use engine functions the tests call directly
 * (`openVipVisit`, the economy scripted actions), which are recorded as `preActions` and `actions`.
 */
import { mkdirSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import type {
  Command,
  EngineEvent,
  Level,
  QueuedCommand,
  TowerState,
  UnitId,
  UnitType,
} from '../../packages/shared/src';
import { priceOfLevel, type PriceLevel } from '../../packages/shared/src';
import { STEPS_PER_HOUR, STEPS_PER_MINUTE } from '../../packages/engine/src/calendar';
import { STEPS_PER_DAY } from '../../packages/engine/src/clock';
import { towerCommandHandlers } from '../../packages/engine/src/commands';
import { idleCar } from '../../packages/engine/src/commands/shafts';
import { eventsPhase } from '../../packages/engine/src/events';
import { openVipVisit } from '../../packages/engine/src/events/vip';
import { hashState } from '../../packages/engine/src/hash';
import { addPeopleForUnit } from '../../packages/engine/src/people';
import { isOnTrek } from '../../packages/engine/src/trek';
import { serializeState } from '../../packages/engine/src/serialization';
import {
  createEngine,
  step as fullStep,
  towerSystems,
  type StepResult,
} from '../../packages/engine/src/step';
import { stepAcceptingStars } from '../../packages/engine/src/testing/accept-stars';
import {
  createEconomyEngine,
  type DayCommand,
  type TimedEconomyAction,
} from '../../packages/engine/src/testing/economy-scenario';
import { eventShowcaseTower } from '../../packages/engine/src/testing/event-showcase-tower';
import {
  addFlight,
  hundredFloorTower,
} from '../../packages/engine/src/testing/hundred-floor-tower';
import { listingCommands } from '../../packages/engine/src/testing/listing';
import {
  LONG_RUN_DAYS,
  LONG_RUN_SEED,
  longRunScript,
  longRunTower,
} from '../../packages/engine/src/testing/long-run';
import { ProgressionBot } from '../../packages/engine/src/testing/progression-bot';
import { tenFloorOfficeTowerPlan } from '../../packages/engine/src/testing/ten-floor-office-tower';
import {
  buildTower,
  plainTowerPlan,
  type PlannedUnit,
  type TowerPlan,
} from '../../packages/engine/src/testing/tower-builder';
import {
  createVerticalSliceEngine,
  VERTICAL_SLICE_DAYS,
  VERTICAL_SLICE_SEED,
  verticalSliceTower,
} from '../../packages/engine/src/testing/vertical-slice';

const here = dirname(fileURLToPath(import.meta.url));
const outDir = resolve(here, '../../packages/engine-cs/fixtures/traces');
const dumpDir = resolve(outDir, 'dumps');

type EngineVariant = 'full' | 'no-events' | 'vertical-slice' | 'economy';
type StepFunction = (
  state: TowerState,
  commands: readonly QueuedCommand[],
  steps: number,
) => StepResult;

interface TraceCommand {
  step: number;
  id: string;
  command: Command;
}
type PreAction = { kind: 'openVipVisit'; day: number };
interface TimedPreAction {
  step: number;
  action: PreAction;
}
interface TraceDay {
  day: number;
  step: number;
  commandCount: number;
  hash: string;
  events: EngineEvent[];
}
interface Trace {
  case: string;
  seed: number;
  engine: EngineVariant;
  dayCount: number;
  initialState: unknown;
  commands: TraceCommand[];
  preActions: TimedPreAction[];
  actions?: TimedEconomyAction[];
  days: TraceDay[];
}

const noEventsEngine = createEngine({
  commandHandlers: towerCommandHandlers,
  systems: towerSystems.filter((system) => system !== eventsPhase),
});

function stepFunctionOf(
  variant: EngineVariant,
  actions: readonly TimedEconomyAction[],
): StepFunction {
  switch (variant) {
    case 'full':
      return fullStep;
    case 'no-events':
      return noEventsEngine.step;
    case 'vertical-slice':
      return createVerticalSliceEngine().step;
    case 'economy':
      return createEconomyEngine(actions).step;
  }
}

function applyPreAction(state: TowerState, action: PreAction): void {
  openVipVisit(state, action.day);
}

/** A running case: the state, and everything queued into it, recorded. */
class Session {
  state: TowerState;
  readonly commands: TraceCommand[] = [];
  readonly preActions: TimedPreAction[] = [];
  events: EngineEvent[] = [];
  /** Every event of the run so far, for the drift guards. */
  allEvents: EngineEvent[] = [];
  private readonly engineStep: StepFunction;

  constructor(state: TowerState, engineStep: StepFunction) {
    this.state = state;
    this.engineStep = engineStep;
  }

  private readonly recordingStep: StepFunction = (state, commands, steps) => {
    for (const queued of commands) {
      this.commands.push({ step: state.step, id: queued.id, command: queued.command });
    }
    return this.engineStep(state, commands, steps);
  };

  /** Runs `steps` steps, accepting every new rating message at once. */
  advance(commands: readonly QueuedCommand[], steps: number): void {
    const outcome = stepAcceptingStars(this.recordingStep, this.state, commands, steps);
    this.state = outcome.state;
    this.events.push(...outcome.events);
  }

  /** Runs `steps` steps with plain `step` calls, as a caller that never accepts a rating. */
  advancePlain(commands: readonly QueuedCommand[], steps: number): StepResult {
    const outcome = this.recordingStep(this.state, commands, steps);
    this.state = outcome.state;
    this.events.push(...outcome.events);
    return outcome;
  }

  preAct(action: PreAction): void {
    this.preActions.push({ step: this.state.step, action });
    applyPreAction(this.state, action);
  }
}

interface CaseDefinition {
  name: string;
  seed: number;
  engine: EngineVariant;
  days: number;
  actions?: readonly TimedEconomyAction[];
  build(): TowerState;
  /** Plays day `day`: queue its commands and run its 8,640 steps. */
  playDay(session: Session, day: number, state0: unknown): void;
  /** Guards a copied setup against drift: throws when a value the scenario test pins changed. */
  verifyDay?(state: TowerState, day: number): void;
  verifyRun?(session: Session): void;
}

function expectEqual(what: string, actual: unknown, expected: unknown): void {
  if (JSON.stringify(actual) !== JSON.stringify(expected)) {
    throw new Error(
      `Drift from the scenario test: ${what} is ${JSON.stringify(actual)}, the test has ${JSON.stringify(expected)}`,
    );
  }
}

const plainDay: CaseDefinition['playDay'] = (session) => session.advance([], STEPS_PER_DAY);

// ten-floor-office: the scenario test's tower and engine without events.
const tenFloorOffice: CaseDefinition = {
  name: 'ten-floor-office',
  seed: 1,
  engine: 'no-events',
  days: 7,
  build: () => buildTower(tenFloorOfficeTowerPlan()).state,
  playDay: plainDay,
};

const verticalSlice: CaseDefinition = {
  name: 'vertical-slice',
  seed: VERTICAL_SLICE_SEED,
  engine: 'vertical-slice',
  days: VERTICAL_SLICE_DAYS,
  build: verticalSliceTower,
  playDay: plainDay,
};

// economy-two-weeks: copied from scenarios/economy-two-weeks.test.ts.
const ECONOMY_X = 100;

function at(day: number, hour: number, minute = 0): number {
  return day * STEPS_PER_DAY + hour * STEPS_PER_HOUR + minute * STEPS_PER_MINUTE;
}

const ECONOMY_UNIT_NAMES = [
  'officeA',
  'officeB',
  'shop',
  'fastFood',
  'restaurant',
  'condoA',
  'condoB',
  'single',
  'double',
  'suite',
  'partyHall',
  'cinema',
] as const;
type EconomyUnits = Record<(typeof ECONOMY_UNIT_NAMES)[number], UnitId>;

function economyTower(): { tower: TowerState; units: EconomyUnits } {
  const X = ECONOMY_X;
  const { state, unitIds, shaftIds } = buildTower({
    seed: 1,
    lobby: { x0: X, x1: X + 79 },
    floors: [{ from: 2, to: 5, x0: X, x1: X + 79 }],
    units: [
      { type: 'office', level: 2, x: X + 10 },
      { type: 'office', level: 2, x: X + 19 },
      { type: 'retail-shop', level: 2, x: X + 28 },
      { type: 'fast-food', level: 2, x: X + 40 },
      { type: 'restaurant', level: 2, x: X + 56 },
      { type: 'condo', level: 3, x: X + 10 },
      { type: 'condo', level: 3, x: X + 26 },
      { type: 'single-room', level: 3, x: X + 42 },
      { type: 'double-room', level: 3, x: X + 46 },
      { type: 'suite', level: 3, x: X + 52 },
      { type: 'party-hall', level: 4, x: X + 10 },
      { type: 'cinema', level: 4, x: X + 34 },
    ],
    shafts: [{ type: 'standard', x: X, bottom: 1, top: 5 }],
  });
  const shaft = state.shafts[shaftIds[0] ?? ''];
  if (!shaft) throw new Error('The plan has no shaft');
  shaft.cars.push(idleCar(1, 0, 0), idleCar(1, 0, 0));
  state.stars = 3;
  const units = {} as EconomyUnits;
  for (const [index, name] of ECONOMY_UNIT_NAMES.entries()) {
    const id = unitIds[index];
    if (id === undefined) throw new Error(`No unit placed for ${name}`);
    units[name] = id;
  }
  return { tower: state, units };
}

interface VenueVisits {
  fastFood: number;
  restaurant: number;
  partyHall: number;
  matinee: number;
  evening: number;
}

const VENUE_VISITS: readonly VenueVisits[] = [
  { fastFood: 20, restaurant: 50, partyHall: 40, matinee: 120, evening: 120 },
  { fastFood: 25, restaurant: 10, partyHall: 24, matinee: 100, evening: 99 },
  { fastFood: 34, restaurant: 35, partyHall: 25, matinee: 80, evening: 81 },
  { fastFood: 35, restaurant: 25, partyHall: 39, matinee: 79, evening: 80 },
  { fastFood: 49, restaurant: 0, partyHall: 50, matinee: 40, evening: 41 },
  { fastFood: 50, restaurant: 60, partyHall: 0, matinee: 39, evening: 40 },
  { fastFood: 60, restaurant: 34, partyHall: 45, matinee: 0, evening: 0 },
  { fastFood: 0, restaurant: 49, partyHall: 30, matinee: 120, evening: 80 },
  { fastFood: 24, restaurant: 24, partyHall: 40, matinee: 60, evening: 60 },
  { fastFood: 30, restaurant: 50, partyHall: 10, matinee: 100, evening: 101 },
  { fastFood: 40, restaurant: 35, partyHall: 25, matinee: 10, evening: 120 },
  { fastFood: 55, restaurant: 25, partyHall: 40, matinee: 90, evening: 90 },
  { fastFood: 10, restaurant: 12, partyHall: 39, matinee: 119, evening: 80 },
  { fastFood: 50, restaurant: 70, partyHall: 50, matinee: 120, evening: 120 },
];
const SHOP_VISITS_A_DAY = 15;

function economyActions(units: EconomyUnits): TimedEconomyAction[] {
  const act = (step: number, action: TimedEconomyAction['action']) => ({ step, action });
  const moveIn = (step: number, unitId: UnitId) => act(step, { kind: 'moveIn', unitId });
  const sell = (step: number, unitId: UnitId) => act(step, { kind: 'sellCondo', unitId });
  const checkIn = (step: number, unitId: UnitId) => act(step, { kind: 'checkIn', unitId });
  const visits = (step: number, unitId: UnitId, count: number) =>
    act(step, { kind: 'visits', unitId, count });
  const actions: TimedEconomyAction[] = [
    moveIn(at(0, 9), units.officeA),
    moveIn(at(2, 14, 30), units.officeB),
    moveIn(at(6, 23, 59), units.shop),
    sell(at(1, 10), units.condoA),
    sell(at(10, 18), units.condoB),

    checkIn(at(0, 12), units.single),
    checkIn(at(0, 15), units.double),
    checkIn(at(0, 23), units.suite),
    checkIn(at(1, 14), units.single),
    checkIn(at(2, 12), units.single),
    checkIn(at(3, 11, 59), units.double),
    checkIn(at(3, 13), units.double),
    checkIn(at(4, 20), units.suite),
    checkIn(at(5, 18), units.double),
    checkIn(at(6, 12), units.single),
    checkIn(at(6, 23, 1), units.suite),
    checkIn(at(7, 12, 30), units.suite),
    checkIn(at(8, 16), units.double),
    checkIn(at(9, 12), units.single),
    checkIn(at(11, 22), units.suite),

    visits(at(3, 7), units.fastFood, 5),
    visits(at(3, 20, 30), units.fastFood, 5),
    visits(at(1, 16), units.restaurant, 30),
    visits(at(0, 17), units.cinema, 10),
  ];
  for (let day = 7; day <= 12; day++) {
    actions.push(visits(at(day, 12), units.shop, SHOP_VISITS_A_DAY));
  }
  for (const [day, counts] of VENUE_VISITS.entries()) {
    actions.push(visits(at(day, 12), units.fastFood, counts.fastFood));
    actions.push(visits(at(day, 19), units.restaurant, counts.restaurant));
    actions.push(visits(at(day, 14), units.partyHall, counts.partyHall));
    actions.push(visits(at(day, 14, 30), units.cinema, counts.matinee));
    actions.push(visits(at(day, 19, 30), units.cinema, counts.evening));
  }
  return actions;
}

function economyCommands(units: EconomyUnits): DayCommand[] {
  const setPrice = (
    day: number,
    unitId: UnitId,
    type: UnitType,
    level: PriceLevel,
  ): DayCommand => ({
    day,
    command: { type: 'setPrice', unitId, price: priceOfLevel(type, level) },
  });
  return [
    setPrice(0, units.officeB, 'office', 'high'),
    setPrice(3, units.condoB, 'condo', 'high'),
    setPrice(4, units.condoA, 'condo', 'high'),
    setPrice(5, units.single, 'single-room', 'high'),
    setPrice(8, units.officeB, 'office', 'low'),
    setPrice(10, units.suite, 'suite', 'low'),
  ];
}

const economyUnits = economyTower().units;
/** End-of-day balances of EXPECTED_DAYS in scenarios/economy-two-weeks.test.ts. */
const ECONOMY_BALANCES = [
  2_046_000, 2_242_000, 2_282_900, 2_298_900, 2_312_767, 2_333_767, 2_276_667, 2_316_400, 2_339_800,
  2_375_300, 2_624_967, 2_653_967, 2_670_767, 2_629_867,
];
const economyTwoWeeks: CaseDefinition = {
  name: 'economy-two-weeks',
  verifyDay: (state, day) =>
    expectEqual(`economy balance on day ${day}`, state.money, ECONOMY_BALANCES[day]),
  seed: 1,
  engine: 'economy',
  days: 14,
  actions: economyActions(economyUnits),
  build: () => economyTower().tower,
  playDay(session, day) {
    const commands = economyCommands(economyUnits)
      .filter((entry) => entry.day === day)
      .map((entry, index) => ({ id: `day${day}-${index + 1}`, command: entry.command }));
    session.advancePlain(commands, STEPS_PER_DAY);
  },
};

// hotel-housekeeping-two-weeks: copied from scenarios/hotel-housekeeping-two-weeks.test.ts.
const HOTEL_VIP_DAYS: ReadonlySet<number> = new Set([3, 7, 11]);
const HOTEL_ROOMS: readonly { type: UnitType; level: Level; x: number }[] = [
  { type: 'single-room', level: 2, x: 40 },
  { type: 'single-room', level: 2, x: 44 },
  { type: 'double-room', level: 2, x: 50 },
  { type: 'double-room', level: 2, x: 56 },
  { type: 'suite', level: 2, x: 70 },
  { type: 'single-room', level: 3, x: 20 },
  { type: 'single-room', level: 3, x: 24 },
  { type: 'double-room', level: 3, x: 30 },
  { type: 'double-room', level: 3, x: 36 },
  { type: 'suite', level: 3, x: 50 },
];

function threeStarHotel(): TowerState {
  const { state } = buildTower({
    seed: 8,
    ...plainTowerPlan(3, 0, 119),
    units: [{ type: 'housekeeping', level: 2, x: 20 }, ...HOTEL_ROOMS],
    flights: [
      { type: 'stairs', x: 0, level: 1 },
      { type: 'stairs', x: 10, level: 2 },
    ],
  });
  state.stars = 3;
  state.money = 50_000_000;
  return state;
}

/** The player pays every ransom and calls every helicopter, so no event destroys the hotel. */
function answersToOpenDecisions(state: TowerState): QueuedCommand[] {
  return state.activeEvents
    .filter((event) => 'decision' in event && event.decision.choice === null)
    .map((event, index) => ({
      id: `answer-${state.step}-${index}`,
      command: {
        type: 'answerEvent',
        eventId: event.id,
        choice: (event as { decision: { options: string[] } }).decision.options[0] as string,
      },
    }));
}

/** Plays to `dayEnd`, stopping on every hour and just before 12:00, answering open decisions. */
function playWithAnswers(session: Session, dayEnd: number, vipDays: ReadonlySet<number>): void {
  while (session.state.step < dayEnd) {
    const current = session.state.step;
    const day = Math.floor(current / STEPS_PER_DAY);
    if (vipDays.has(day) && current === at(day, 0)) session.preAct({ kind: 'openVipVisit', day });
    const nextHour = (Math.floor(current / STEPS_PER_HOUR) + 1) * STEPS_PER_HOUR;
    const beforeNoon = at(day, 12) - 1;
    const candidates = [nextHour];
    if (beforeNoon > current) candidates.push(beforeNoon);
    const stop = Math.min(...candidates, dayEnd);
    session.advance(answersToOpenDecisions(session.state), stop - current);
  }
}

const hotelHousekeeping: CaseDefinition = {
  name: 'hotel-housekeeping-two-weeks',
  // The test pins more than 20 check-outs, a VIP arrival, and hotel population above 0 at 23:00.
  verifyRun(session) {
    const events = session.allEvents;
    expectEqual(
      'hotel check-outs over 20',
      events.filter((e) => e.type === 'hotelCheckOut').length > 20,
      true,
    );
    expectEqual(
      'a VIP arrives',
      events.some((e) => e.type === 'news' && e.key === 'news.vipArrives'),
      true,
    );
  },
  seed: 8,
  engine: 'full',
  days: 14,
  build: threeStarHotel,
  playDay(session, day) {
    playWithAnswers(session, (day + 1) * STEPS_PER_DAY, HOTEL_VIP_DAYS);
  },
};

// trip-replan: copied from scenarios/trip-replan.test.ts. Stairs go in at 08:30 of day 1.
const MORNING_RUSH_STEPS = 8.5 * 360;
const tripReplan: CaseDefinition = {
  name: 'trip-replan',
  // The test pins that the demolish succeeds, trips finish, and nobody is still on a trek at the end.
  verifyRun(session) {
    const events = session.allEvents;
    expectEqual(
      'trips finished',
      events.some((e) => e.type === 'tripFinished'),
      true,
    );
    const pool = session.state.people;
    let moving = 0;
    for (let slot = 0; slot < pool.id.length; slot++) if (isOnTrek(pool, slot)) moving += 1;
    expectEqual('people still on a trek at the end', moving, 0);
  },
  seed: 1,
  engine: 'full',
  days: 2,
  build() {
    const units: PlannedUnit[] = [];
    for (let level = 2; level <= 4; level++) {
      for (let slot = 0; slot < 6; slot++) units.push({ type: 'office', level, x: 110 + slot * 9 });
    }
    const plan: TowerPlan = {
      ...plainTowerPlan(4, 100, 179),
      units,
      shafts: [{ type: 'standard', x: 100, bottom: 1, top: 4 }],
    };
    const { state, unitIds } = buildTower(plan);
    for (const id of unitIds) addPeopleForUnit(state, id);
    for (const level of [1, 2, 3]) addFlight(state, 'stairs', 104, level);
    return state;
  },
  playDay(session, day) {
    if (day === 0) {
      session.advance([], STEPS_PER_DAY);
      return;
    }
    session.advance([], MORNING_RUSH_STEPS);
    const stairIds = Object.values(session.state.transports)
      .filter((transport) => transport.type === 'stairs')
      .map((transport) => transport.id);
    const demolish: QueuedCommand[] = stairIds.map((id, index) => ({
      id: `d${index}`,
      command: { type: 'demolish', target: { kind: 'transport', id } },
    }));
    session.advance(demolish, STEPS_PER_DAY - MORNING_RUSH_STEPS);
  },
};

const longRun: CaseDefinition = {
  name: 'long-run',
  seed: LONG_RUN_SEED,
  engine: 'full',
  days: LONG_RUN_DAYS,
  build: () => longRunTower(),
  playDay(session, day) {
    const script = longRunScript().filter((entry) => entry.day === day);
    const commands = [...listingCommands(session.state), ...script.map((entry) => entry.command)];
    session.advance(
      commands.map((command, index) => ({ id: `d${day}.${index}`, command })),
      STEPS_PER_DAY,
    );
  },
};

const hundredFloor: CaseDefinition = {
  name: 'hundred-floor',
  seed: 1,
  engine: 'full',
  days: 2,
  build: hundredFloorTower,
  playDay: plainDay,
};

/** The showcase tower for a week, with every open decision answered with its first option. */
const eventShowcase: CaseDefinition = {
  name: 'event-showcase',
  seed: 1,
  engine: 'full',
  days: 7,
  build: eventShowcaseTower,
  playDay(session, day) {
    playWithAnswers(session, (day + 1) * STEPS_PER_DAY, new Set());
  },
};

// progression-bot: the bot's own decide step, recorded. It never accepts a rating.
const BOT_SEED = 1;
const BOT_TICK_STEPS = 10 * STEPS_PER_MINUTE;
interface BotInternals {
  decide(): Command[];
  countFailures(results: StepResult['results'], queued: readonly QueuedCommand[]): void;
  commandCount: number;
  state: TowerState;
}
// Drives private members of ProgressionBot (decide, countFailures, commandCount, state): a
// refactor of the bot breaks this case, and the check against runProgression will show it.
let progressionBot: ProgressionBot | null = null;
const progressionBotCase: CaseDefinition = {
  name: 'progression-bot',
  seed: BOT_SEED,
  engine: 'full',
  days: 60,
  build() {
    progressionBot = new ProgressionBot(BOT_SEED);
    return progressionBot.tower;
  },
  playDay(session) {
    const bot = progressionBot as unknown as BotInternals;
    for (let tick = 0; tick < STEPS_PER_DAY / BOT_TICK_STEPS; tick++) {
      const commands = bot.decide();
      const queued: QueuedCommand[] = commands.map((command) => ({
        id: `b${++bot.commandCount}`,
        command,
      }));
      const outcome = session.advancePlain(queued, BOT_TICK_STEPS);
      bot.state = session.state;
      bot.countFailures(outcome.results, queued);
    }
  },
};

const CASES: readonly CaseDefinition[] = [
  tenFloorOffice,
  verticalSlice,
  economyTwoWeeks,
  hotelHousekeeping,
  tripReplan,
  longRun,
  hundredFloor,
  eventShowcase,
  progressionBotCase,
];

function canonicalJson(value: unknown): string {
  if (Array.isArray(value)) return `[${value.map(canonicalJson).join(',')}]`;
  if (value !== null && typeof value === 'object') {
    const entries = Object.keys(value)
      .sort()
      .map(
        (key) => `${JSON.stringify(key)}:${canonicalJson((value as Record<string, unknown>)[key])}`,
      );
    return `{${entries.join(',')}}`;
  }
  return JSON.stringify(value);
}

interface DumpRequest {
  name: string;
  day: number;
}

function record(definition: CaseDefinition, dump: DumpRequest | null): Trace {
  const initial = definition.build();
  initial.schemaVersion = 1;
  const initialText = serializeState(initial);
  const actions = [...(definition.actions ?? [])];
  const session = new Session(
    JSON.parse(initialText) as TowerState,
    stepFunctionOf(definition.engine, actions),
  );
  if (hashState(session.state) !== hashState(initial)) {
    throw new Error(`${definition.name}: the saved initial state hashes differently`);
  }
  const days: TraceDay[] = [];
  for (let day = 0; day < definition.days; day++) {
    session.allEvents.push(...session.events);
    session.events = [];
    definition.playDay(session, day, initial);
    definition.verifyDay?.(session.state, day);
    if (session.state.step !== (day + 1) * STEPS_PER_DAY) {
      throw new Error(`${definition.name}: day ${day} ended at step ${session.state.step}`);
    }
    days.push({
      day,
      step: session.state.step,
      commandCount: session.commands.length,
      hash: hashState(session.state),
      events: session.events,
    });
    if (dump && dump.name === definition.name && dump.day === day) {
      mkdirSync(dumpDir, { recursive: true });
      writeFileSync(
        resolve(dumpDir, `${definition.name}-day${day}.json`),
        canonicalJson(session.state),
      );
    }
  }
  session.allEvents.push(...session.events);
  definition.verifyRun?.(session);
  return {
    case: definition.name,
    seed: definition.seed,
    engine: definition.engine,
    dayCount: definition.days,
    initialState: JSON.parse(initialText),
    commands: session.commands,
    preActions: session.preActions,
    ...(definition.engine === 'economy' ? { actions } : {}),
    days,
  };
}

/** Replays a trace from its own file contents, the way the C# side does, and returns bad days. */
function replay(trace: Trace): string[] {
  const engineStep = stepFunctionOf(trace.engine, trace.actions ?? []);
  let state = trace.initialState as TowerState;
  const bad: string[] = [];
  let preIndex = 0;
  let consumed = 0;
  for (const day of trace.days) {
    const pending = trace.commands.slice(consumed, day.commandCount);
    consumed = day.commandCount;
    const target = (day.day + 1) * STEPS_PER_DAY;
    let guard = 0;
    while (pending.length > 0 || state.step < target) {
      while (trace.preActions[preIndex]?.step === state.step) {
        applyPreAction(state, (trace.preActions[preIndex] as TimedPreAction).action);
        preIndex++;
      }
      const due: QueuedCommand[] = [];
      while (pending[0] && pending[0].step === state.step) {
        const entry = pending.shift() as TraceCommand;
        due.push({ id: entry.id, command: entry.command });
      }
      const next = pending[0] ? Math.min(pending[0].step, target) : target;
      const before = state.step;
      state = engineStep(state, due, next - state.step).state;
      if (state.step === before && due.length === 0) {
        if (++guard > 3) {
          bad.push(`day ${day.day}: replay stalled at step ${state.step}`);
          return bad;
        }
      }
    }
    if (hashState(state) !== day.hash) bad.push(`day ${day.day}: hash differs on replay`);
  }
  return bad;
}

const args = process.argv.slice(2);
const dumpIndex = args.indexOf('--dump');
const dump: DumpRequest | null =
  dumpIndex >= 0 ? { name: args[dumpIndex + 1] as string, day: Number(args[dumpIndex + 2]) } : null;
if (dump && (!CASES.some((c) => c.name === dump.name) || !Number.isInteger(dump.day))) {
  throw new Error('Use --dump <case> <day>, with a case from the list');
}

mkdirSync(outDir, { recursive: true });
if (dump) rmSync(dumpDir, { recursive: true, force: true });
for (const definition of CASES) {
  const started = Date.now();
  const trace = record(definition, dump);
  // Replay from the text that is written, so a field lost in the JSON round trip shows up.
  const text = `${JSON.stringify(trace)}\n`;
  const problems = replay(JSON.parse(text) as Trace);
  if (problems.length > 0) {
    throw new Error(`${definition.name}: ${problems.join('; ')}`);
  }
  writeFileSync(resolve(outDir, `${definition.name}.json`), text);
  const eventCount = trace.days.reduce((sum, day) => sum + day.events.length, 0);
  console.log(
    `${definition.name}: ${(text.length / 1024).toFixed(0)} KiB, ${trace.days.length} days, ` +
      `${trace.commands.length} commands, ${eventCount} events, ` +
      `${((Date.now() - started) / 1000).toFixed(1)}s`,
  );
  if (text.length > 5 * 1024 * 1024) {
    console.warn(`${definition.name}: over 5 MB, consider trimming events`);
  }
}
