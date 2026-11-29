import { heatSystem } from './heat';
import type {
  Command,
  CommandResult,
  CommandType,
  EngineEvent,
  ErrorCode,
  QueuedCommand,
  TowerState,
} from '@tower-magnate/shared';
import { STEPS_PER_DAY } from './clock';
import { towerCommandHandlers } from './commands';
import { enableNewlyBackedStops } from './commands/shafts';
import { rollBasementTreasure } from './events/treasure';
import { createElevatorSystem } from './elevators';
import { eventsPhase, vipBookingHook } from './events';
import { createCondoSystem } from './condos';
import { createCustomers } from './customers';
import { createHotelSystem } from './hotel';
import { createHotelGuests } from './hotel-guests';
import { infestationHook } from './infestation';
import { isLayoutCommand } from './layout-changes';
import { constructionEndHook, createConstructionSystem } from './construction';
import { createMaidSystem, maidArrivalHook } from './housekeeping';
import { createPoliceSystem, policeRosterHook } from './police';
import { createLeaseSystem } from './leases';
import { balanceNegativeNews } from './news';
import { recordNotices } from './notices';
import { cloneState } from './state';
import { endStepCopy, stepCopy } from './step-copy';
import { ledgerDayRollHook, ledgerWeekRollHook } from './money';
import { morningReportHook } from './morning-report';
import { milestoneSystem } from './milestones';
import { reputationHook } from './reputation';
import { contractsHook, contractSystem } from './contracts';
import { awardsHook } from './awards';
import { loanInterestHook } from './loans';
import { dataCenterHook } from './data-centers';
import { rooftopHook } from './rooftop';
import { requestsHook, requestSystem } from './requests';
import { storyArrivalHook, storyDailyHook } from './stories';
import { createOfficeRoutine } from './office-routine';
import { createResidentRoutine } from './resident-routine';
import { createVenueStaff, venueSwitchHook } from './venue-staff';
import { createCleaningSystem } from './cleaning';
import { createDoctorSystem } from './doctors';
import { createCouriers } from './couriers';
import { createProspectDemand } from './prospects';
import { createScheduler } from './scheduler';
import {
  cancelTrek,
  createChildSystem,
  createTrekSystem,
  isOnTrek,
  plannedTripSteps,
} from './trek';
import { createNightReset, fadeStressCausesHook } from './trip-ledger';
import { createDailyGradeSystem, storedGrade } from './unit-evaluation';
import {
  graphInputsMatch,
  graphInputsOf,
  shaftStopsOf,
  TransportGraph,
  type GraphInputs,
  type ShaftStops,
} from './routing';
import { starCheckHook, starPromotionSystem } from './stars';
import { weeklyUpkeepHook } from './upkeep';
import { weddingAttemptHook, weddingSystem } from './wedding';
import { filmNewsHook } from './films';
import { venuePayoutHooks } from './venues';

export interface StepResult {
  state: TowerState;
  results: CommandResult[];
  events: EngineEvent[];
  /** Rebuilt after build, resize, demolish and stop commands, never inside the step loop. */
  graph: TransportGraph;
}

/** Working copy of the tower that handlers and systems may mutate, plus the events so far. */
export interface StepContext {
  state: TowerState;
  events: EngineEvent[];
  /** The graph of the tower for this step; systems that need one build it when it is missing. */
  graph?: TransportGraph;
  /** What the weekly upkeep took in the current step; it has its own notice. */
  upkeepCharged?: number;
}

/** What a command handler may change: only the working copy of the tower. */
export interface CommandContext {
  state: TowerState;
}

type WithoutCommandStamp<E> = E extends EngineEvent ? Omit<E, 'step' | 'commandId'> : never;

/** An event a command handler reports; the pipeline adds the step and the command id. */
export type CommandEvent = WithoutCommandStamp<Extract<EngineEvent, { commandId: string }>>;

export type CommandOutcome =
  | { ok: true; cost: number; refund: number; events: CommandEvent[] }
  | { ok: false; error: ErrorCode };

/**
 * Applies one command to the working state, or rejects it. Commands reach the engine from the
 * network, so a handler checks the shape of every field before trusting it.
 */
export type CommandHandler<K extends CommandType> = (
  context: CommandContext,
  command: Extract<Command, { type: K }>,
) => CommandOutcome;

export type CommandHandlers = { [K in CommandType]?: CommandHandler<K> };

/** Runs once per simulation step, after the step counter has advanced. */
export type SimulationSystem = (context: StepContext) => void;

function shaftStops(state: TowerState): ShaftStops {
  return shaftStopsOf(state);
}

export interface EngineRules {
  commandHandlers: CommandHandlers;
  systems: readonly SimulationSystem[];
}

export interface Engine {
  step(
    state: TowerState,
    commands: readonly QueuedCommand[],
    steps: number,
    graph?: TransportGraph,
  ): StepResult;
  runDays(state: TowerState, days: number): StepResult;
}

type AnyCommandHandler = (context: CommandContext, command: Command) => CommandOutcome;

function isRecord(value: unknown): value is Record<string, unknown> {
  return value !== null && typeof value === 'object' && !Array.isArray(value);
}

function assertNonNegativeInteger(value: number, what: string): void {
  if (!Number.isInteger(value) || value < 0) {
    throw new RangeError(`${what} must be a non-negative integer, got ${value}`);
  }
}

function commandTypeOf(queued: QueuedCommand | undefined): string {
  return isRecord(queued?.command) ? String(queued.command.type) : '';
}

export function createEngine(rules: EngineRules): Engine {
  /**
   * The graph of each state this engine returned, so stepping on from it keeps the planner's
   * caches. The inputs catch a state changed in place after it was returned.
   */
  const graphsByState = new WeakMap<TowerState, { graph: TransportGraph; inputs: GraphInputs }>();

  /** The graph kept for `state` if its inputs did not change, and those inputs. */
  function graphKeptFor(state: TowerState): { graph?: TransportGraph; inputs: GraphInputs | null } {
    const kept = graphsByState.get(state);
    if (!kept || !graphInputsMatch(state, kept.inputs)) return { inputs: null };
    return { graph: kept.graph, inputs: kept.inputs };
  }

  /**
   * Systems never change what the graph is built from, only commands and ruins do, so a step
   * call without either keeps the inputs it started with.
   */
  function graphInputsAfter(
    before: TowerState,
    after: TowerState,
    inputsBefore: GraphInputs | null,
    results: readonly CommandResult[],
  ): GraphInputs {
    const unchanged = after.grid === before.grid && results.every((result) => !result.ok);
    return unchanged && inputsBefore !== null ? inputsBefore : graphInputsOf(after);
  }

  function handlerFor(command: unknown): AnyCommandHandler | undefined {
    if (!isRecord(command) || typeof command.type !== 'string') {
      return undefined;
    }
    if (!Object.hasOwn(rules.commandHandlers, command.type)) {
      return undefined;
    }
    return rules.commandHandlers[command.type as CommandType] as AnyCommandHandler | undefined;
  }

  function applyCommand(context: StepContext, queued: QueuedCommand): CommandResult {
    const { id, command } = queued;
    const currentStep = context.state.step;
    const handler = handlerFor(command);
    if (!handler) {
      return { id, ok: false, step: currentStep, error: 'INVALID_COMMAND' };
    }

    const draft: CommandContext = { state: cloneState(context.state) };
    const outcome = handler(draft, command);
    if (!outcome.ok) {
      return { id, ok: false, step: currentStep, error: outcome.error };
    }
    enableNewlyBackedStops(context.state, draft.state);
    outcome.events.push(...rollBasementTreasure(draft.state, context.state.grid));
    outcome.events.push(...balanceNegativeNews(draft.state, context.state.money));
    context.state = draft.state;
    for (const event of outcome.events) {
      context.events.push({ ...event, step: currentStep, commandId: id } as EngineEvent);
    }
    return { id, ok: true, step: currentStep, cost: outcome.cost, refund: outcome.refund };
  }

  function advanceOneStep(context: StepContext): void {
    const balanceBefore = context.state.money;
    context.state.step += 1;
    context.upkeepCharged = 0;
    for (const system of rules.systems) {
      system(context);
    }
    context.events.push(
      ...balanceNegativeNews(context.state, balanceBefore, context.upkeepCharged),
    );
  }

  function step(
    state: TowerState,
    commands: readonly QueuedCommand[],
    steps: number,
    graph?: TransportGraph,
  ): StepResult {
    assertNonNegativeInteger(steps, 'Step count');
    const context: StepContext = { state: stepCopy(state), events: [] };
    const results = commands.map((queued) => applyCommand(context, queued));
    const changesGraph = results.some(
      (result, index) => result.ok && isLayoutCommand(commandTypeOf(commands[index])),
    );
    const kept = graph ? { graph, inputs: null } : graphKeptFor(state);
    const known = kept.graph;
    const currentGraph =
      known && !changesGraph ? known : new TransportGraph(context.state, shaftStops(context.state));
    context.graph = currentGraph;
    for (let count = 0; count < steps; count++) {
      // A new rating holds the clock until the player accepts it.
      if (context.state.starsPending === true) break;
      advanceOneStep(context);
    }
    graphsByState.set(context.state, {
      graph: currentGraph,
      inputs: graphInputsAfter(state, context.state, kept.inputs, results),
    });
    recordNotices(context.state, context.events);
    endStepCopy(context.state);
    return { state: context.state, results, events: context.events, graph: currentGraph };
  }

  function runDays(state: TowerState, days: number): StepResult {
    assertNonNegativeInteger(days, 'Day count');
    return step(state, [], days * STEPS_PER_DAY);
  }

  return { step, runDays };
}

const officeRoutine = createOfficeRoutine(
  (_state, from, to, context) => plannedTripSteps(context, from, to),
  { treks: true },
);

const residentRoutine = createResidentRoutine(
  (_state, from, to, context) => plannedTripSteps(context, from, to),
  { treks: true },
);

const venueStaff = createVenueStaff();

const prospects = createProspectDemand();

const couriers = createCouriers();

const customers = createCustomers();

const hotelGuests = createHotelGuests();

const nightReset = createNightReset(
  (context, slot) => cancelTrek(context, slot, { nightReset: true }),
  (pool, slot) => isOnTrek(pool, slot),
);

/** The engine's systems in run order, each with the name the step benches print. */
export const namedTowerSystems: readonly { name: string; system: SimulationSystem }[] = [
  {
    name: 'scheduler (plans, rolls, payouts)',
    system: createScheduler([
      venueSwitchHook,
      infestationHook,
      ledgerWeekRollHook,
      ledgerDayRollHook,
      nightReset,
      weeklyUpkeepHook,
      loanInterestHook,
      ...venuePayoutHooks,
      filmNewsHook,
      officeRoutine.planHook,
      venueStaff.planHook,
      residentRoutine.planHook,
      hotelGuests.planHook,
      hotelGuests.nightHook,
      ...prospects.rollHooks,
      ...couriers.hooks,
      vipBookingHook,
      hotelGuests.bookingHook,
      hotelGuests.giveUpHook,
      customers.planHook,
      customers.nightHook,
      weddingAttemptHook,
      maidArrivalHook,
      policeRosterHook,
      fadeStressCausesHook,
      constructionEndHook,
      morningReportHook,
      reputationHook,
      contractsHook,
      awardsHook,
      dataCenterHook,
      rooftopHook,
      requestsHook,
      storyDailyHook,
      storyArrivalHook,
    ]),
  },
  { name: 'leases', system: createLeaseSystem(storedGrade) },
  { name: 'hotels', system: createHotelSystem() },
  { name: 'condos', system: createCondoSystem(storedGrade) },
  { name: 'daily grades', system: createDailyGradeSystem() },
  { name: 'trek', system: createTrekSystem() },
  { name: 'prospects', system: prospects.system },
  { name: 'couriers', system: couriers.system },
  { name: 'office routine', system: officeRoutine.system },
  { name: 'venue staff', system: venueStaff.system },
  { name: 'resident routine', system: residentRoutine.system },
  { name: 'hotel guests', system: hotelGuests.system },
  { name: 'housekeeping', system: createMaidSystem() },
  { name: 'police', system: createPoliceSystem() },
  { name: 'construction', system: createConstructionSystem() },
  { name: 'cleaning', system: createCleaningSystem() },
  { name: 'doctors', system: createDoctorSystem() },
  { name: 'customers', system: customers.system },
  { name: 'weddings', system: weddingSystem },
  { name: 'elevators', system: createElevatorSystem() },
  { name: 'heat', system: heatSystem },
  { name: 'children', system: createChildSystem() },
  { name: 'scheduler (star check)', system: createScheduler([starCheckHook]) },
  { name: 'star promotion', system: starPromotionSystem },
  { name: 'milestones', system: milestoneSystem },
  { name: 'contracts', system: contractSystem },
  { name: 'requests', system: requestSystem },
  { name: 'events', system: eventsPhase },
];

export const towerSystems: readonly SimulationSystem[] = namedTowerSystems.map(
  ({ system }) => system,
);

const towerEngine = createEngine({ commandHandlers: towerCommandHandlers, systems: towerSystems });

/**
 * Applies the queued commands in order, then runs `steps` simulation steps.
 * The input state is never mutated. The result shares the parts no step changed with it, so a
 * caller that changes either one in place changes both.
 */
export const step = towerEngine.step;

export const runDays = towerEngine.runDays;
