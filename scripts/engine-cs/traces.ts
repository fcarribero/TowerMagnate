/**
 * Writes the reference traces the C# engine is checked against, one file per case in
 * `packages/engine-cs/fixtures/traces/<case>.json`.
 * Run with `pnpm engine-cs:traces`. With `--dump <case> <day>` it also writes the canonical JSON
 * of that case's state at the end of that day (0-based) to `fixtures/traces/dumps/` (gitignored),
 * for finding the field that differs. With `--only <case>` it writes that case alone.
 *
 * Trace file:
 *   case          the case name
 *   seed          the seed of the starting tower
 *   engine        "full" (the tower engine), "no-events" (the tower systems without `eventsPhase`),
 *                 "vertical-slice" (the full engine with the slice's 09:00 bomb roll: a threat on
 *                 day 13 only, see `createVerticalSliceEngine`), "economy" (`createEconomyEngine`
 *                 with this trace's `actions`: scheduler hooks, leases, hotel and condo systems) or
 *                 "forced-events" (the tower engine plus a last system that runs `forcedEvents`)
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
 *   forcedEvents  only for the "forced-events" engine: { step, event }. A system that runs after all
 *                 the tower systems, on every step, runs each entry whose `step` equals `state.step`
 *                 as that system sees it, in list order:
 *                   { kind: 'fire' }                  -> `openRandomFire(context)` (events/fire.ts)
 *                   { kind: 'bomb', x, level }        -> unless `hasActiveDisaster(state)`:
 *                       `openBombThreat(context, bombRansom(state.stars), { x, level })`, then the
 *                       events of `emitNews(state, 'news.bombThreat', { eventId: threat.id })`
 *                   { kind: 'wedding' }               -> `startWeddingNow(state)` (wedding.ts)
 *                   { kind: 'infestation', unitId }   -> `infestDirtyRoomNow(context, room)`
 *                       (infestation.ts), room = state.units[unitId]
 *                   { kind: 'sellCondo', unitId }     -> `sellCondo(context, unitId)` (condos.ts)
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
import { PERSON_KINDS, bombRansom, priceOfLevel, type PriceLevel } from '../../packages/shared/src';
import { STEPS_PER_HOUR, STEPS_PER_MINUTE } from '../../packages/engine/src/calendar';
import { STEPS_PER_DAY } from '../../packages/engine/src/clock';
import { towerCommandHandlers } from '../../packages/engine/src/commands';
import { idleCar } from '../../packages/engine/src/commands/shafts';
import { sellCondo } from '../../packages/engine/src/condos';
import { eventsPhase, openRandomFire } from '../../packages/engine/src/events';
import { hasActiveDisaster, openBombThreat } from '../../packages/engine/src/events/decisions';
import { openVipVisit } from '../../packages/engine/src/events/vip';
import { infestDirtyRoomNow } from '../../packages/engine/src/infestation';
import { emitNews } from '../../packages/engine/src/news';
import { startWeddingNow } from '../../packages/engine/src/wedding';
import type { RoomUnit } from '../../packages/engine/src/hotel';
import { hashState } from '../../packages/engine/src/hash';
import { addPeopleForUnit } from '../../packages/engine/src/people';
import { addCrew } from '../../packages/engine/src/venue-staff';
import { isOnTrek } from '../../packages/engine/src/trek';
import { serializeState } from '../../packages/engine/src/serialization';
import {
  createEngine,
  step as fullStep,
  towerSystems,
  type SimulationSystem,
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

type EngineVariant = 'full' | 'no-events' | 'vertical-slice' | 'economy' | 'forced-events';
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
type ForcedEvent =
  | { kind: 'fire' }
  | { kind: 'bomb'; x: number; level: Level }
  | { kind: 'wedding' }
  | { kind: 'infestation'; unitId: UnitId }
  | { kind: 'sellCondo'; unitId: UnitId };
interface TimedForcedEvent {
  step: number;
  event: ForcedEvent;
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
  forcedEvents?: TimedForcedEvent[];
  days: TraceDay[];
}

const noEventsEngine = createEngine({
  commandHandlers: towerCommandHandlers,
  systems: towerSystems.filter((system) => system !== eventsPhase),
});

function runForcedEvent(context: Parameters<SimulationSystem>[0], event: ForcedEvent): void {
  const { state } = context;
  switch (event.kind) {
    case 'fire':
      openRandomFire(context);
      return;
    case 'bomb': {
      if (hasActiveDisaster(state)) return;
      const threat = openBombThreat(context, bombRansom(state.stars), {
        x: event.x,
        level: event.level,
      });
      if (threat) {
        context.events.push(...emitNews(state, 'news.bombThreat', { eventId: threat.id }));
      }
      return;
    }
    case 'wedding':
      startWeddingNow(state);
      return;
    case 'infestation':
      infestDirtyRoomNow(context, state.units[event.unitId] as RoomUnit);
      return;
    case 'sellCondo':
      sellCondo(context, event.unitId);
      return;
  }
}

/** The tower engine with a last system that runs the forced events of the step just reached. */
function createForcedEventsEngine(forced: readonly TimedForcedEvent[]) {
  const forcedSystem: SimulationSystem = (context) => {
    for (const entry of forced) {
      if (entry.step === context.state.step) runForcedEvent(context, entry.event);
    }
  };
  return createEngine({
    commandHandlers: towerCommandHandlers,
    systems: [...towerSystems, forcedSystem],
  });
}

function stepFunctionOf(
  variant: EngineVariant,
  actions: readonly TimedEconomyAction[],
  forced: readonly TimedForcedEvent[] = [],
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
    case 'forced-events':
      return createForcedEventsEngine(forced).step;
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
  advance(commands: readonly QueuedCommand[], steps: number): StepResult {
    const outcome = stepAcceptingStars(this.recordingStep, this.state, commands, steps);
    this.state = outcome.state;
    this.events.push(...outcome.events);
    return outcome;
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
  forcedEvents?: readonly TimedForcedEvent[];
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

// command-tour: a mid-size tower that gets every command the other cases never queue, and a fire,
// a bomb, a wedding, an infestation and a condo sale forced at set steps.
const TOUR_DAYS = 8;
const TOUR_UNIT_NAMES = [
  'restaurant',
  'fastFood',
  'office',
  'office2',
  'officeEast',
  'officeEast2',
  'cinema',
  'condo',
  'condoEast',
  'dirtyRoom',
  'single2',
  'single3',
  'double',
  'garden',
  'lounge',
  'housekeeping',
  'library',
  'quietOffice',
  'quietOffice2',
  'office5',
  'office5b',
  'office5East',
  'office6',
  'office6b',
  'office6East',
  'office6East2',
  'cathedral',
] as const;
type TourUnits = Record<(typeof TOUR_UNIT_NAMES)[number], UnitId>;

/**
 * Two venues with crews and no cleaning room, offices, a cinema with an old film, condos, hotel
 * rooms (one dirty), comfort units near offices on level 9, and a cathedral. Two shafts and stairs.
 */
function commandTourTower(): { tower: TowerState; units: TourUnits; shafts: [string, string] } {
  const unit = (type: UnitType, level: Level, x: number): PlannedUnit => ({ type, level, x });
  const { state, unitIds, shaftIds } = buildTower({
    seed: 21,
    ...plainTowerPlan(10, 0, 199),
    units: [
      unit('restaurant', 1, 0),
      unit('fast-food', 1, 120),
      unit('office', 2, 0),
      unit('office', 2, 9),
      unit('office', 2, 120),
      unit('office', 2, 129),
      unit('cinema', 2, 150),
      unit('condo', 3, 0),
      unit('condo', 3, 120),
      unit('single-room', 4, 0),
      unit('single-room', 4, 4),
      unit('single-room', 4, 8),
      unit('double-room', 4, 12),
      unit('garden', 9, 40),
      unit('lounge', 4, 70),
      unit('housekeeping', 4, 120),
      unit('library', 9, 55),
      unit('office', 9, 70),
      unit('office', 9, 79),
      unit('office', 5, 0),
      unit('office', 5, 9),
      unit('office', 5, 120),
      unit('office', 6, 0),
      unit('office', 6, 9),
      unit('office', 6, 120),
      unit('office', 6, 129),
      unit('cathedral', 7, 150),
    ],
    shafts: [
      { type: 'standard', x: 100, bottom: 1, top: 10, cars: 2 },
      { type: 'standard', x: 140, bottom: 1, top: 6 },
    ],
    flights: Array.from({ length: 9 }, (_, index) => ({
      type: 'stairs' as const,
      x: index % 2 === 0 ? 186 : 192,
      level: index + 1,
    })),
  });
  const units = {} as TourUnits;
  for (const [index, name] of TOUR_UNIT_NAMES.entries()) {
    const id = unitIds[index];
    if (id === undefined) throw new Error(`No unit placed for ${name}`);
    units[name] = id;
  }
  for (const id of unitIds) {
    const placed = state.units[id];
    if (placed?.type === 'office') addPeopleForUnit(state, id);
    if (placed?.type === 'restaurant' || placed?.type === 'fast-food') {
      addCrew(state, id, { planToday: true });
    }
  }
  const cinema = state.units[units.cinema];
  // A film 56 days old: the daily film news asks for a new one at once.
  if (cinema) cinema.placedAtStep = -56 * STEPS_PER_DAY;
  const room = state.units[units.dirtyRoom];
  if (room?.hotel) room.hotel.state = 'dirty';
  // Off the market, so it is still unsold when the forced sale comes.
  const condo = state.units[units.condo];
  if (condo) condo.listed = false;
  state.stars = 5;
  state.money = 80_000_000;
  const [shaftA, shaftB] = shaftIds;
  if (!shaftA || !shaftB) throw new Error('The tour has two shafts');
  return { tower: state, units, shafts: [shaftA, shaftB] };
}

const tour = commandTourTower();
const TOUR_BOMB = { x: 45, level: 9 } as const;

const TOUR_FORCED: readonly TimedForcedEvent[] = [
  { step: at(1, 9), event: { kind: 'bomb', x: TOUR_BOMB.x, level: TOUR_BOMB.level } },
  { step: at(1, 10), event: { kind: 'sellCondo', unitId: tour.units.condo } },
  { step: at(2, 0, 30), event: { kind: 'wedding' } },
  { step: at(2, 10), event: { kind: 'fire' } },
  { step: at(3, 3), event: { kind: 'infestation', unitId: tour.units.dirtyRoom } },
];

interface TourStop {
  step: number;
  commands(state: TowerState): Command[];
}

const OFFICE_WORKER = PERSON_KINDS.indexOf('officeWorker');

function firstOfficeWorker(state: TowerState): string {
  const slot = state.people.kind.indexOf(OFFICE_WORKER);
  if (slot < 0) throw new Error('command-tour: no office worker');
  return `p${state.people.id[slot]}`;
}

function openEventId(state: TowerState, kind: 'bomb' | 'fire'): string {
  const event = state.activeEvents.find((candidate) => candidate.kind === kind);
  if (!event) throw new Error(`command-tour: no open ${kind} event`);
  return event.id;
}

function siteAt(state: TowerState, level: Level, x: number): UnitId {
  const site = Object.values(state.sites).find((entry) => entry.level === level && entry.x === x);
  if (!site) throw new Error(`command-tour: no site at level ${level}, column ${x}`);
  return site.id;
}

function securityOffice(state: TowerState): UnitId {
  const office = Object.values(state.units).find((entry) => entry.type === 'security');
  if (!office) throw new Error('command-tour: the security office is not built');
  return office.id;
}

const [TOUR_SHAFT_A, TOUR_SHAFT_B] = tour.shafts;
const tourUnits = tour.units;

function shaftOf(state: TowerState, id: string): TowerState['shafts'][string] {
  const shaft = state.shafts[id];
  if (!shaft) throw new Error(`command-tour: no shaft ${id}`);
  return shaft;
}

const TOUR_STOPS: readonly TourStop[] = [
  {
    step: at(0, 7),
    commands: () => [
      { type: 'takeLoan', amount: 500_000 },
      { type: 'renameUnit', unitId: tourUnits.office, name: 'North office' },
      { type: 'setVenueHours', unitId: tourUnits.fastFood, open: 9, close: 20 },
    ],
  },
  {
    step: at(0, 8, 30),
    commands: (state) => [
      { type: 'renamePerson', personId: firstOfficeWorker(state), name: 'Ana' },
      { type: 'followPerson', personId: firstOfficeWorker(state) },
    ],
  },
  { step: at(0, 10), commands: () => [{ type: 'addCar', shaftId: TOUR_SHAFT_B, homeLevel: 1 }] },
  {
    step: at(0, 10, 30),
    commands: (state) => [
      {
        type: 'configureShaft',
        shaftId: TOUR_SHAFT_B,
        stops: [1, 2, 4, 5, 6],
        carHomes: [1, 1],
        schedule: structuredClone(shaftOf(state, TOUR_SHAFT_B).schedule),
      },
    ],
  },
  {
    step: at(0, 12),
    commands: () => [{ type: 'resizeShaft', shaftId: TOUR_SHAFT_B, bottom: 1, top: 8 }],
  },
  {
    step: at(0, 14),
    commands: () => [{ type: 'buildUnit', unitType: 'garden', x: 0, level: 8 }],
  },
  {
    step: at(0, 14, 10),
    commands: (state) => [{ type: 'setSitePriority', unitId: siteAt(state, 8, 0), priority: true }],
  },
  {
    step: at(0, 16),
    commands: () => [{ type: 'setShaftEnabled', shaftId: TOUR_SHAFT_A, enabled: false }],
  },
  {
    step: at(1, 8),
    commands: () => [
      { type: 'setShaftEnabled', shaftId: TOUR_SHAFT_A, enabled: true },
      { type: 'changeFilm', unitId: tourUnits.cinema },
    ],
  },
  {
    step: at(1, 9, 10),
    commands: (state) => [
      { type: 'answerEvent', eventId: openEventId(state, 'bomb'), choice: 'refuse' },
    ],
  },
  {
    step: at(1, 11),
    commands: (state) => {
      const condo = state.units[tourUnits.condo];
      if (!condo) throw new Error('command-tour: the condo is gone');
      return [{ type: 'buyBackCondo', unitId: tourUnits.condo, price: condo.appraisal }];
    },
  },
  {
    // After the bomb went off at 13:00: with guards in the tower the search would find it first.
    step: at(1, 14),
    commands: () => [{ type: 'buildUnit', unitType: 'security', x: 120, level: 8 }],
  },
  {
    step: at(1, 15),
    commands: () => [
      { type: 'demolish', target: { kind: 'ruins', level: TOUR_BOMB.level, x: TOUR_BOMB.x } },
    ],
  },
  {
    step: at(2, 10, 10),
    commands: (state) => [
      { type: 'answerEvent', eventId: openEventId(state, 'fire'), choice: 'helicopter' },
    ],
  },
  {
    step: at(3, 9),
    commands: (state) => [
      { type: 'buyUpgrade', unitId: securityOffice(state), upgradeId: 'guards' },
      { type: 'buyUpgrade', unitId: securityOffice(state), upgradeId: 'cameras' },
    ],
  },
  {
    step: at(3, 10),
    commands: () => [
      { type: 'repayLoan', amount: 100_000 },
      { type: 'setVenueEnabled', unitId: tourUnits.fastFood, enabled: false },
    ],
  },
  { step: at(4, 3), commands: () => [{ type: 'removeCar', shaftId: TOUR_SHAFT_B, carIndex: 1 }] },
  {
    step: at(4, 9),
    commands: (state) => [
      { type: 'setVenueEnabled', unitId: tourUnits.fastFood, enabled: true },
      { type: 'unfollowPerson', personId: firstOfficeWorker(state) },
    ],
  },
];

/** Plays one day of the tour, stopping at each stop to queue its commands; a rejected one throws. */
function playTourDay(session: Session, day: number): void {
  const end = (day + 1) * STEPS_PER_DAY;
  while (session.state.step < end) {
    const now = session.state.step;
    const queued: QueuedCommand[] = TOUR_STOPS.filter((stop) => stop.step === now)
      .flatMap((stop) => stop.commands(session.state))
      .map((command, index) => ({ id: `tour-${now}-${index}`, command }));
    const next = TOUR_STOPS.map((stop) => stop.step)
      .filter((step) => step > now && step < end)
      .reduce((first, step) => Math.min(first, step), end);
    const outcome = session.advance(queued, next - now);
    outcome.results.forEach((result, index) => {
      if (!result.ok) {
        const type = (queued[index] as QueuedCommand).command.type;
        throw new Error(`command-tour: ${type} at step ${now} was rejected: ${result.error}`);
      }
    });
  }
}

const TOUR_EXPECTED_NEWS = [
  'news.garbageNoCleaning',
  'news.cinemaChangeFilm',
  'news.bombThreat',
  'news.bombExploded',
  'news.fire',
  'news.cockroaches',
  'news.loanInterest',
] as const;

const commandTour: CaseDefinition = {
  name: 'command-tour',
  seed: 21,
  engine: 'forced-events',
  days: TOUR_DAYS,
  forcedEvents: TOUR_FORCED,
  build: () => commandTourTower().tower,
  playDay: (session, day) => playTourDay(session, day),
  // Guards against a tour that stopped covering what it is for.
  verifyRun(session) {
    const events = session.allEvents;
    const news = new Set(events.flatMap((e) => (e.type === 'news' ? [e.key] : [])));
    for (const key of TOUR_EXPECTED_NEWS) expectEqual(`news ${key} posted`, news.has(key), true);
    expectEqual(
      'a disaster',
      events.some((e) => e.type === 'disaster'),
      true,
    );
    expectEqual(
      'a wedding completed or failed',
      events.some(
        (e) =>
          e.type === 'weddingCompleted' || (e.type === 'news' && e.key === 'news.weddingFailed'),
      ),
      true,
    );
    const police = PERSON_KINDS.indexOf('police');
    expectEqual('police in the tower', session.state.people.kind.includes(police), true);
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
  commandTour,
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
  const forcedEvents = [...(definition.forcedEvents ?? [])];
  const session = new Session(
    JSON.parse(initialText) as TowerState,
    stepFunctionOf(definition.engine, actions, forcedEvents),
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
    ...(definition.engine === 'forced-events' ? { forcedEvents } : {}),
    days,
  };
}

/** Replays a trace from its own file contents, the way the C# side does, and returns bad days. */
function replay(trace: Trace): string[] {
  const engineStep = stepFunctionOf(trace.engine, trace.actions ?? [], trace.forcedEvents ?? []);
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
const onlyIndex = args.indexOf('--only');
const only = onlyIndex >= 0 ? (args[onlyIndex + 1] as string) : null;
if (only !== null && !CASES.some((c) => c.name === only)) {
  throw new Error('Use --only <case>, with a case from the list');
}
const dumpIndex = args.indexOf('--dump');
const dump: DumpRequest | null =
  dumpIndex >= 0 ? { name: args[dumpIndex + 1] as string, day: Number(args[dumpIndex + 2]) } : null;
if (dump && (!CASES.some((c) => c.name === dump.name) || !Number.isInteger(dump.day))) {
  throw new Error('Use --dump <case> <day>, with a case from the list');
}

mkdirSync(outDir, { recursive: true });
if (dump) rmSync(dumpDir, { recursive: true, force: true });
for (const definition of CASES) {
  if (only !== null && definition.name !== only) continue;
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
