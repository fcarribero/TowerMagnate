import { z } from 'zod';
import { TOWER_LAYOUT } from '../balance';
import { CAR_DIRECTIONS } from '../engine';
import { MAX_FLIGHT_STEPS } from '../flight';
import { MAX_NAME_LENGTH } from '../names';
import { STRESS_CAUSES } from '../people';
import {
  AWARD_IDS,
  CONTRACT_KINDS,
  STORY_KINDS,
  MILESTONE_GROUPS,
  MILESTONE_THRESHOLDS,
  REPUTATION_SEGMENTS,
} from '../progress';
import { UNIT_TYPES } from '../units';
import { WEDDING_GUESTS } from '../people-schedules';
import { ElevatorScheduleSchema, MAX_CARS_PER_SHAFT } from './commands';
import {
  CAR_DOORS,
  FACINGS,
  PackedCarSchema,
  PackedPersonSchema,
  PERSON_MODES,
  STRESS_LEVELS,
} from './packed';
import {
  CellRangeSchema,
  ColumnSchema,
  DecisionKindSchema,
  EvaluationSchema,
  EventIdSchema,
  HotelRoomStateSchema,
  StarRequirementSchema,
  LevelSchema,
  LobbyHeightSchema,
  LobbyIdSchema,
  MoneyReasonSchema,
  MoneySchema,
  PersonEntityIdSchema,
  PersonKindSchema,
  PriceBandSchema,
  ShaftEntityIdSchema,
  ShaftTypeSchema,
  StarRatingSchema,
  StepSchema,
  TransportEntityIdSchema,
  TransportTypeSchema,
  UnitEntityIdSchema,
  UnitTypeSchema,
} from './primitives';

export const MAX_FOLLOWED_PEOPLE = 20;
const MAX_CAR_LOAD = 42;

/** One character per column: '.' none, 'f' floor, 'l' lobby, 'r' ruins. */
export const StructureRowSchema = z
  .string()
  .length(TOWER_LAYOUT.siteWidthCells)
  .regex(/^[.flr]*$/);

const ColumnPositionSchema = z.number().min(0).max(TOWER_LAYOUT.siteWidthCells);
const DenseLevelPositionSchema = z.number().nonnegative();
const DisplayNameSchema = z.string().max(MAX_NAME_LENGTH);
const CarIndexSchema = z
  .int()
  .min(0)
  .max(MAX_CARS_PER_SHAFT - 1);
const CarLoadSchema = z.int().min(0).max(MAX_CAR_LOAD);

export const UnitViewSchema = z.object({
  id: UnitEntityIdSchema,
  type: UnitTypeSchema,
  x: ColumnSchema,
  level: LevelSchema,
  name: DisplayNameSchema.nullable(),
  /** What the player charges: sale price, weekly rent or nightly rate; 0 for units with no price and for sites with no chosen price. */
  price: z.int().nonnegative(),
  /** Today's appraisal of a priced unit; left out for units with no price. A priced site shows the appraisal it would start at. */
  appraisal: z.int().positive().optional(),
  /** For a condo, office or shop: whether it is listed for sale or rent; left out for other units. */
  listed: z.boolean().optional(),
  /** Fast food only: the player's on/off switch, which applies from the next 00:00. */
  enabled: z.boolean().optional(),
  /** True while a fast food is switched off for the whole day; left out otherwise. */
  closedToday: z.literal(true).optional(),
  /** Fast food only: the opening hours the player set; left out while it uses the default hours. */
  hours: z.object({ open: z.int().min(0).max(23), close: z.int().min(1).max(24) }).optional(),
  /** Weekly rent locked in the lease of a rented office or shop; left out when not rented. */
  rent: z.int().positive().optional(),
  occupied: z.boolean(),
  variant: z.enum(['empty', 'occupied', 'sleeping', 'dirty', 'infested', 'disconnected']),
  /** True while at least one person stands inside the unit; left out when nobody is. */
  inside: z.boolean().optional(),
  /** True while a shop has a tenant; left out when it has none. Shops without it are drawn bare. */
  leased: z.boolean().optional(),
  /** Percent built, 0 to 100, while the unit is a construction site; left out once it is built. */
  construction: z.int().min(0).max(100).optional(),
  /** False while a venue's crew is not all inside, so it stays closed; left out otherwise. */
  staffed: z.literal(false).optional(),
  /** True while a customer is inside a venue, even after its closing hour: it keeps its shutters up. Left out otherwise. */
  serving: z.literal(true).optional(),
  /** Black garbage bags piled in the venue after closing; left out when there are none. */
  garbage: z.int().min(1).optional(),
  /** Seed the client builds the unit's furniture from; left out for units drawn from fixed sprites. */
  look: z.int().min(0).max(0xffffffff).optional(),
});

export const TransportViewSchema = z.object({
  id: TransportEntityIdSchema,
  type: TransportTypeSchema,
  x: ColumnSchema,
  level: LevelSchema,
});

export const ShaftViewSchema = z.object({
  id: ShaftEntityIdSchema,
  type: ShaftTypeSchema,
  x: ColumnSchema,
  bottom: LevelSchema,
  top: LevelSchema,
  stops: z.array(LevelSchema),
});

export const CarRefSchema = z.object({ shaftId: ShaftEntityIdSchema, index: CarIndexSchema });

export const CarViewSchema = z.object({
  shaftId: ShaftEntityIdSchema,
  index: CarIndexSchema,
  position: DenseLevelPositionSchema,
  direction: z.enum(CAR_DIRECTIONS),
  doors: z.enum(CAR_DOORS),
  load: CarLoadSchema,
});

export const StressLevelSchema = z.enum(STRESS_LEVELS);

const FlightProgressSchema = z.object({
  done: z.int().min(0).max(MAX_FLIGHT_STEPS),
  steps: z.int().min(1).max(MAX_FLIGHT_STEPS),
  up: z.boolean(),
});

export const PersonViewSchema = z.object({
  id: PersonEntityIdSchema,
  kind: PersonKindSchema,
  x: ColumnPositionSchema,
  level: LevelSchema,
  facing: z.enum(FACINGS),
  mode: z.enum(PERSON_MODES),
  carRef: CarRefSchema.nullable(),
  stress: StressLevelSchema,
  /** True while the person carries a black garbage bag; left out otherwise. */
  carrying: z.boolean().optional(),
  /** `uniform` for police and maids while they wear their work clothes; left out for civilian clothes. */
  outfit: z.literal('uniform').optional(),
  /** Progress along the stair or escalator flight the person is on; left out otherwise. */
  flight: FlightProgressSchema.optional(),
});

export const FollowedViewSchema = z.object({
  id: PersonEntityIdSchema,
  name: DisplayNameSchema,
  kind: PersonKindSchema,
  level: LevelSchema,
  x: ColumnPositionSchema,
  stress: StressLevelSchema,
});

export const FireSpanSchema = z.object({
  level: LevelSchema,
  x0: ColumnSchema,
  x1: ColumnSchema,
  /** True once both fronts of the level are out. */
  out: z.boolean(),
});

const OptionsSchema = z.array(z.string().min(1)).min(1);

export const EventViewSchema = z.discriminatedUnion('kind', [
  z.object({
    kind: z.literal('decision'),
    id: EventIdSchema,
    decision: DecisionKindSchema,
    deadlineStep: StepSchema,
    options: OptionsSchema,
    /** Only for a bomb threat. */
    ransom: MoneySchema.optional(),
    /** Only for a fire: the floor it burns on. */
    level: LevelSchema.optional(),
    /** Only for a fire: the burned span of every level that has burned. */
    spans: z.array(FireSpanSchema).optional(),
  }),
  z.object({
    kind: z.literal('disaster'),
    id: EventIdSchema,
    disaster: DecisionKindSchema,
    cells: z.array(CellRangeSchema),
    /** Only for a fire: the burned span of every level that has burned. */
    spans: z.array(FireSpanSchema).optional(),
  }),
  z.object({
    kind: z.literal('wedding'),
    cathedral: UnitEntityIdSchema,
    /** The wedding guests in the tower so far; all of them once the last has arrived. */
    guests: z.array(PersonEntityIdSchema).max(WEDDING_GUESTS),
  }),
]);

/** Values a news text fills in, such as `level` ("12", "S3") or `amount` ("$50.000"). */
export const NoticeParamTextsSchema = z.record(z.string(), z.union([z.string(), z.number()]));

export const NoticeViewSchema = z.object({
  id: z.string().min(1),
  step: StepSchema,
  key: z.string().min(1),
  unitId: UnitEntityIdSchema.nullable(),
  params: NoticeParamTextsSchema,
});

export const OverlayDataSchema = z.object({
  evaluation: z.record(UnitEntityIdSchema, EvaluationSchema.nullable()),
  /** Band of each priced unit's price against its appraisal. */
  price: z.record(UnitEntityIdSchema, PriceBandSchema),
  hotel: z.record(UnitEntityIdSchema, HotelRoomStateSchema),
});

const AmountsByReasonSchema = z.partialRecord(MoneyReasonSchema, MoneySchema);

export const FinanceWeekSchema = z.object({
  weekStartStep: StepSchema,
  income: AmountsByReasonSchema,
  expenses: AmountsByReasonSchema,
});

export const FinanceSummarySchema = z.object({
  thisWeek: FinanceWeekSchema,
  lastWeek: FinanceWeekSchema.nullable(),
});

const LevelKeySchema = z
  .string()
  .refine((key) => LevelSchema.safeParse(Number(key)).success, { message: 'Not a level' });

/** A requirement of the next star step besides population, as the next check would see it now. */
export const StarRequirementViewSchema = z.object({
  requirement: StarRequirementSchema,
  met: z.boolean(),
});

/** One milestone family: its built units and the tier it has reached for good. */
export const MilestoneViewSchema = z.object({
  group: z.enum(MILESTONE_GROUPS),
  count: z.int().nonnegative(),
  tier: z.int().min(0).max(MILESTONE_THRESHOLDS.length),
});

/** One segment's reputation, 0 to 100. */
export const ReputationViewSchema = z.object({
  segment: z.enum(REPUTATION_SEGMENTS),
  value: z.int().min(0).max(100),
});

/** An open city contract with where the tower stands on it now. */
export const ContractViewSchema = z.object({
  id: z.int().nonnegative(),
  kind: z.enum(CONTRACT_KINDS),
  unitType: z.enum(UNIT_TYPES).optional(),
  target: z.int().nonnegative(),
  current: z.int().nonnegative(),
  reward: MoneySchema,
  segment: z.enum(REPUTATION_SEGMENTS).nullable(),
  deadlineStep: StepSchema,
});

/** The tower's meta progress as the player sees it. */
export const ProgressViewSchema = z.object({
  milestones: z.array(MilestoneViewSchema),
  /** Missing from hosts made before reputation. */
  reputation: z.array(ReputationViewSchema).optional(),
  contracts: z.array(ContractViewSchema).optional(),
  contractsDone: z.int().nonnegative().optional(),
  /** The last monthly ceremony; missing before the first. */
  lastAwards: z
    .object({
      year: z.int().positive(),
      month: z.int().min(1).max(12),
      won: z.array(z.enum(AWARD_IDS)),
    })
    .optional(),
  awardsWon: z.int().nonnegative().optional(),
  /** What the tower owes the bank and the most it may owe at its rating. */
  loan: z.object({ owed: z.int().nonnegative(), limit: z.int().nonnegative() }).optional(),
  /** Open requests of the tower's people; `asker` names who asked, for the balloon. */
  requests: z
    .array(
      z.object({
        id: z.int().nonnegative(),
        wants: z.enum(UNIT_TYPES),
        asker: PersonEntityIdSchema.nullable(),
        deadlineStep: StepSchema,
      }),
    )
    .optional(),
  requestsDone: z.int().nonnegative().optional(),
  /** The visitor in the tower now and whether they would leave pleased today. */
  story: z
    .object({ kind: z.enum(STORY_KINDS), endStep: StepSchema, pleased: z.boolean() })
    .optional(),
  storiesDone: z.int().nonnegative().optional(),
});

export const SnapshotSchema = z.object({
  step: StepSchema,
  money: MoneySchema,
  stars: StarRatingSchema,
  /** True while the rating just went up and the clock holds for the player to accept; left out otherwise. */
  starsPending: z.literal(true).optional(),
  population: z.int().nonnegative(),
  starRequirements: z.array(StarRequirementViewSchema),
  grid: z.object({
    levels: z.record(LevelKeySchema, z.object({ structure: StructureRowSchema })),
    mainLobbyHeight: LobbyHeightSchema.nullable(),
    /** The height fixed on each sky lobby level that was ever built; left out when none was. */
    skyLobbyHeights: z.record(LevelKeySchema, LobbyHeightSchema).optional(),
  }),
  units: z.array(UnitViewSchema),
  transports: z.array(TransportViewSchema),
  shafts: z.array(ShaftViewSchema),
  cars: z.array(CarViewSchema),
  people: z.array(PersonViewSchema),
  followed: z.array(FollowedViewSchema).max(MAX_FOLLOWED_PEOPLE),
  activeEvents: z.array(EventViewSchema),
  notices: z.array(NoticeViewSchema),
  overlays: OverlayDataSchema,
  finances: FinanceSummarySchema,
  /** Missing from hosts that did not send progress yet; the client shows none. */
  progress: ProgressViewSchema.optional(),
});

export const DeltaSchema = z.object({
  step: StepSchema,
  money: MoneySchema.optional(),
  stars: StarRatingSchema.optional(),
  population: z.int().nonnegative().optional(),
  starRequirements: z.array(StarRequirementViewSchema).optional(),
  mainLobbyHeight: LobbyHeightSchema.optional(),
  /** Complete map of the sky lobby heights, sent when it changes. */
  skyLobbyHeights: z.record(LevelKeySchema, LobbyHeightSchema).optional(),
  structure: z.array(z.object({ level: LevelSchema, structure: StructureRowSchema })).optional(),
  unitsUpserted: z.array(UnitViewSchema).optional(),
  unitsRemoved: z.array(UnitEntityIdSchema).optional(),
  transportsUpserted: z.array(TransportViewSchema).optional(),
  transportsRemoved: z.array(TransportEntityIdSchema).optional(),
  shaftsUpserted: z.array(ShaftViewSchema).optional(),
  shaftsRemoved: z.array(ShaftEntityIdSchema).optional(),
  /** Complete for the viewport, as packed tuples (see packed.ts). */
  cars: z.array(PackedCarSchema),
  people: z.array(PackedPersonSchema),
  peopleGone: z.array(PersonEntityIdSchema).optional(),
  followed: z.array(FollowedViewSchema).max(MAX_FOLLOWED_PEOPLE).optional(),
  activeEvents: z.array(EventViewSchema).optional(),
  /** The complete list of the last notices, sent when it changes. */
  notices: z.array(NoticeViewSchema).optional(),
  overlays: OverlayDataSchema.partial().optional(),
  finances: FinanceSummarySchema.optional(),
  progress: ProgressViewSchema.optional(),
});

export const ClientEventSchema = z.discriminatedUnion('type', [
  z.object({
    type: z.literal('moneyChanged'),
    step: StepSchema,
    amount: MoneySchema,
    reason: MoneyReasonSchema,
    unitId: UnitEntityIdSchema.nullable(),
  }),
  z.object({
    type: z.literal('decisionOpened'),
    step: StepSchema,
    eventId: EventIdSchema,
    kind: DecisionKindSchema,
    deadlineStep: StepSchema,
    options: OptionsSchema,
  }),
  z.object({
    type: z.literal('decisionClosed'),
    step: StepSchema,
    eventId: EventIdSchema,
    choice: z.string().min(1),
    /** True when the deadline passed and the default choice was taken. */
    timedOut: z.boolean(),
  }),
  z.object({ type: z.literal('starsChanged'), step: StepSchema, stars: StarRatingSchema }),
  z.object({ type: z.literal('starBlocked'), step: StepSchema, reason: z.string().min(1) }),
  z.object({
    type: z.literal('disaster'),
    step: StepSchema,
    kind: DecisionKindSchema,
    cells: z.array(CellRangeSchema),
  }),
  z.object({ type: z.literal('treasureFound'), step: StepSchema, amount: MoneySchema }),
  z.object({
    type: z.literal('news'),
    step: StepSchema,
    key: z.string().min(1),
    unitId: UnitEntityIdSchema.nullable(),
    params: NoticeParamTextsSchema,
  }),
  z.object({ type: z.literal('weddingCompleted'), step: StepSchema }),
  z.object({
    type: z.literal('sound'),
    step: StepSchema,
    sound: z.string().min(1),
    level: LevelSchema,
    x: ColumnSchema,
  }),
]);

const PersonDestinationSchema = z.discriminatedUnion('kind', [
  z.object({ kind: z.literal('unit'), unitId: UnitEntityIdSchema, level: LevelSchema }),
  z.object({ kind: z.literal('exit') }),
]);

const InspectedCarSchema = z.object({
  index: CarIndexSchema,
  homeLevel: LevelSchema,
  load: CarLoadSchema,
});

const PersonIdsSchema = z.array(PersonEntityIdSchema);

/** What a priced unit's window shows about its price: the number, its appraisal and the limits. */
/** What a unit's grade is made of now, for the reasons in its window (stress-evaluation 5.6). */
const EvaluationPartsSchema = z.object({
  /** Stress score of the unit's occupants, 0 to 10, noise included. */
  occupantScore: z.number().min(0).max(10),
  /** The fair price the score sets now. */
  fairPrice: z.int().nonnegative(),
  noisy: z.boolean(),
  /** The cause of stress that weighs most on the unit's own people lately; null for a shop. */
  mainCause: z.enum(STRESS_CAUSES).nullable(),
  /** A worse neighbor pulls the grade down. */
  neighborPull: z.boolean(),
  /** Whether the people who ask for parking have it; null when none asks. */
  parking: z.enum(['has', 'missing']).nullable(),
  /** Unit types near it that lift its fair price; missing from older hosts. */
  synergies: z.array(UnitTypeSchema).optional(),
});

const pricingFields = {
  price: z.int().nonnegative(),
  appraisal: z.int().nonnegative(),
  priceBand: PriceBandSchema,
  priceMin: z.int().positive(),
  priceMax: z.int().positive(),
  /** Whole money steps only. */
  priceStep: z.literal(1),
  /** Stress score of the occupants, 0 to 10, that sets the fair price (`appraisal`). */
  occupantScore: z.number().min(0).max(10),
};

const InspectedUnitDetailsSchema = z.discriminatedUnion('group', [
  z.object({
    group: z.literal('lease'),
    state: z.enum(['occupied', 'forRent']),
    persons: z.int().nonnegative(),
    capacity: z.int().positive(),
    evaluation: EvaluationSchema.nullable(),
    ...pricingFields,
    /** On the market ("en renta"); false means the lease ends at the end of its week. */
    listed: z.boolean(),
    /** Rent of the current week; null while for rent. */
    weeklyRent: z.int().positive().nullable(),
    nextPaymentStep: StepSchema.nullable(),
    /** Office workers or shop staff who belong to the unit. */
    workers: PersonIdsSchema,
    /** People inside a shop as customers right now; empty for offices. */
    customers: PersonIdsSchema,
    evaluationParts: EvaluationPartsSchema.optional(),
  }),
  z.object({
    group: z.literal('condo'),
    state: z.enum(['sold', 'forSale']),
    /** People living in the condo. */
    residents: PersonIdsSchema,
    residentCount: z.int().nonnegative(),
    capacity: z.int().positive(),
    evaluation: EvaluationSchema.nullable(),
    ...pricingFields,
    /** On the market ("en venta"); a new condo is not. */
    listed: z.boolean(),
    nextEvaluationStep: StepSchema.nullable(),
    evaluationParts: EvaluationPartsSchema.optional(),
  }),
  z.object({
    group: z.literal('hotel'),
    state: HotelRoomStateSchema,
    guests: z.int().nonnegative(),
    /** People staying in the room. */
    tenants: PersonIdsSchema,
    capacity: z.int().positive(),
    evaluation: EvaluationSchema.nullable(),
    ...pricingFields,
    checkoutStep: StepSchema.nullable(),
    evaluationParts: EvaluationPartsSchema.optional(),
  }),
  z.object({
    group: z.literal('cinema'),
    filmWeek: z.int().positive().nullable(),
    filmAgeDays: z.int().nonnegative().nullable(),
    /** The crew who belong to the cinema. */
    workers: PersonIdsSchema.optional(),
    /** The audience inside right now. */
    customers: PersonIdsSchema.optional(),
  }),
  z.object({
    group: z.literal('cleaning'),
    /** Every cleaner of the room in the tower, wherever they work. */
    workers: PersonIdsSchema,
  }),
  z.object({
    group: z.literal('security'),
    /** The officers of the office who are on duty right now. */
    officers: PersonIdsSchema,
  }),
  z.object({
    group: z.literal('parking'),
    /** Free, held by someone, or cut off from every ramp that reaches the street. */
    state: z.enum(['free', 'assigned', 'disconnected']),
    /** The person who holds the space; null while free or cut off. */
    holder: PersonEntityIdSchema.nullable(),
    /** Kind of the holder, to draw them when the tower view does not know them. */
    holderKind: PersonKindSchema.nullable(),
    /** The unit the holder belongs to: their office, condo or hotel room. */
    holderUnitId: UnitEntityIdSchema.nullable(),
    /** Price of an hour, the same for every space; 0 is free. */
    price: z.int().nonnegative(),
    priceMin: z.literal(0),
    priceMax: z.int().positive(),
    priceStep: pricingFields.priceStep,
  }),
  z.object({
    group: z.literal('visit'),
    /** The crew who belong to the unit. */
    workers: PersonIdsSchema,
    /** Visitors inside right now. */
    customers: PersonIdsSchema,
  }),
  z.object({
    group: z.literal('venue'),
    /** Customers served today. */
    served: z.int().nonnegative(),
    /** Customers inside right now; the crew is not counted. */
    inside: z.int().nonnegative(),
    /** Crew members who belong to the venue. */
    workers: PersonIdsSchema,
    /** Crew members working inside right now. */
    workersInside: z.int().nonnegative(),
    /** Everyone inside as a customer right now. */
    customers: PersonIdsSchema,
    /** Opening and closing hour of the day. */
    opens: z.int().min(0).max(23),
    closes: z.int().min(1).max(24),
    /** The hours a player can set (fast food only); the same as opens and closes. */
    hours: z.object({ open: z.int().min(0).max(23), close: z.int().min(1).max(24) }),
    /** The player's switch for a fast food; applies from the next 00:00. */
    enabled: z.boolean(),
    /** False while the venue stays shut all day because it was switched off at 00:00. */
    activeToday: z.boolean(),
    /** What today pays if it ended now; negative is a loss. */
    resultToday: z.int(),
    /** Customers per hour from the opening hour to the current one. */
    today: z.array(z.int().nonnegative()),
    /** Average customers per hour of the last 7 days, over all the open hours; empty before day 1. */
    average: z.array(z.number().nonnegative()),
  }),
  /** A unit the crew has not finished; the points it needs are never sent. Priced types add the price fields and the listing switch. */
  z.object({
    group: z.literal('construction'),
    price: pricingFields.price.optional(),
    appraisal: pricingFields.appraisal.optional(),
    priceBand: pricingFields.priceBand.optional(),
    priceMin: pricingFields.priceMin.optional(),
    priceMax: pricingFields.priceMax.optional(),
    priceStep: pricingFields.priceStep.optional(),
    /** For a condo, office or shop site: whether it will go on the market when finished. */
    listed: z.boolean().optional(),
    /** Whether the builders take this site before the others. */
    priority: z.boolean().optional(),
  }),
  /**
   * A service or amenity unit nobody rents: its weekly upkeep and what it does for the tower. Each
   * effect is sent only by the types that have it.
   */
  z.object({
    group: z.literal('service'),
    /** Weekly upkeep of this unit at the tower's stars. */
    upkeep: z.int().nonnegative(),
    /** An obrador's builders. */
    workers: PersonIdsSchema.optional(),
    /** Builders in an obrador's crew. */
    crew: z.int().nonnegative().optional(),
    /** Stress felt in the unit's cells is multiplied by `factor`, fading back to 1 over `cells` columns. */
    calm: z.object({ factor: z.number().min(0).max(1), cells: z.int().positive() }).optional(),
    /** A library keeps this share of the noise each minute, over the same columns. */
    noiseKeep: z.number().min(0).max(1).optional(),
    /** Units of `targets` within `levels` floors and `cells` columns get `percent` more fair price; `lifted` are in reach now. */
    synergy: z
      .object({
        targets: z.array(UnitTypeSchema),
        levels: z.int().positive(),
        cells: z.int().positive(),
        percent: z.int().positive(),
        lifted: z.int().nonnegative(),
      })
      .optional(),
    /** What the unit earns a day right now. */
    dailyIncome: z.int().nonnegative().optional(),
    /** Hotel and business reputation added each day. */
    dailyReputation: z.int().positive().optional(),
    /** A parking ramp: whether cars reach it from the street, and the spaces they can park in. */
    ramp: z.object({ connected: z.boolean(), spaces: z.int().nonnegative() }).optional(),
    /** People in the tower one recycling center serves. */
    servesPeople: z.int().positive().optional(),
    /** Visitors the subway brings, as a factor on the people who come from outside. */
    visitorFactor: z.number().positive().optional(),
  }),
  z.object({
    group: z.literal('housekeeping'),
    maidsWorking: z.int().nonnegative(),
    maids: z.int().nonnegative(),
    /** The maids who belong to the unit. */
    workers: PersonIdsSchema.optional(),
    /** Sucia rooms in the whole tower. */
    dirtyRooms: z.int().nonnegative(),
  }),
]);

/** One upgrade a unit can buy: its level now, the most it can have and the price of the next level. */
export const UnitUpgradeViewSchema = z.object({
  id: z.string().min(1).max(40),
  level: z.int().min(0).max(10),
  maxLevel: z.int().min(1).max(10),
  /** Null once the upgrade is at its top level. */
  nextPrice: z.int().min(0).nullable(),
});
export type UnitUpgradeView = z.infer<typeof UnitUpgradeViewSchema>;

/** A unit that is gone or never existed: sent once, then the server drops the target. */
const InspectedUnitGoneSchema = z.object({
  kind: z.literal('unit'),
  id: UnitEntityIdSchema,
  status: z.literal('gone'),
});

/** A person who left the tower or never existed: sent once, then the server drops the target. */
const InspectedPersonGoneSchema = z.object({
  kind: z.literal('person'),
  id: PersonEntityIdSchema,
  status: z.literal('gone'),
});

const InspectedUnitFoundSchema = z.object({
  kind: z.literal('unit'),
  id: UnitEntityIdSchema,
  status: z.literal('ok'),
  name: DisplayNameSchema.nullable(),
  type: UnitTypeSchema,
  level: LevelSchema,
  from: ColumnSchema,
  to: ColumnSchema,
  /** Fields of the unit's type; null for types that show only the common ones. */
  details: InspectedUnitDetailsSchema.nullable(),
  /** The upgrades the unit's type has, with their levels; empty for types with none. */
  upgrades: z.array(UnitUpgradeViewSchema),
  /** The people standing inside the unit now; the window draws the others as silhouettes. */
  inside: z.array(PersonEntityIdSchema).optional(),
  /** This week and last week of the money the unit moved; only for venues the tower runs itself. */
  finances: FinanceSummarySchema.optional(),
});

/** A shaft that was removed or never existed: sent once, then the server drops the target. */
const InspectedShaftGoneSchema = z.object({
  kind: z.literal('shaft'),
  id: ShaftEntityIdSchema,
  status: z.literal('gone'),
});

export const InspectDataSchema = z.union([
  InspectedUnitFoundSchema,
  InspectedUnitGoneSchema,
  InspectedPersonGoneSchema,
  z.object({
    kind: z.literal('person'),
    id: PersonEntityIdSchema,
    status: z.literal('ok'),
    name: DisplayNameSchema.nullable(),
    personKind: PersonKindSchema,
    state: z.enum(['walk', 'wait', 'ride', 'stairs', 'inside', 'noRoute', 'outside']),
    destination: PersonDestinationSchema.nullable(),
    /** Stress as a score from 0 to 10 (stress-evaluation 3.2). */
    stressScore: z.number().min(0).max(10),
    stress: StressLevelSchema,
    /** Minutes of stress felt lately for each cause, fading day by day (stress-evaluation 2.8). */
    stressCauses: z.record(z.enum(STRESS_CAUSES), z.number().nonnegative()),
    homeUnitId: UnitEntityIdSchema.nullable(),
    /** The space the person's vehicle is parked in now; left out when it is not in the tower. */
    parkedIn: UnitEntityIdSchema.optional(),
    /**
     * The cells the person's trip goes through as planned now, from where they stand to where it
     * ends: each flight or shaft they take and where it lets them off. Left out while idle.
     */
    path: z
      .array(z.object({ level: LevelSchema, x: ColumnSchema }))
      .max(128)
      .optional(),
    /** When the person's stay started: the condo sale or the hotel check-in; null otherwise. */
    sinceStep: StepSchema.nullable().optional(),
    /** Trips the person finished since today's 00:00. */
    tripsToday: z.int().nonnegative().optional(),
  }),
  InspectedShaftGoneSchema,
  z.object({
    kind: z.literal('shaft'),
    id: ShaftEntityIdSchema,
    status: z.literal('ok'),
    type: ShaftTypeSchema,
    bottom: LevelSchema,
    top: LevelSchema,
    stops: z.array(LevelSchema),
    cars: z.array(InspectedCarSchema).max(MAX_CARS_PER_SHAFT),
    schedule: ElevatorScheduleSchema,
    /** False while the player has the elevator switched off. */
    enabled: z.boolean(),
  }),
  z.object({ kind: z.literal('lobby'), id: LobbyIdSchema, status: z.literal('gone') }),
  z.object({
    kind: z.literal('lobby'),
    id: LobbyIdSchema,
    status: z.literal('ok'),
    /** The base level of the lobby and how many levels tall it is. */
    level: LevelSchema,
    height: LobbyHeightSchema,
    from: ColumnSchema,
    to: ColumnSchema,
    upgrades: z.array(UnitUpgradeViewSchema),
  }),
  z.object({ kind: z.literal('finances'), money: MoneySchema, finances: FinanceSummarySchema }),
]);

export type UnitView = z.infer<typeof UnitViewSchema>;
export type MilestoneView = z.infer<typeof MilestoneViewSchema>;
export type ProgressView = z.infer<typeof ProgressViewSchema>;
export type ReputationView = z.infer<typeof ReputationViewSchema>;
export type ContractView = z.infer<typeof ContractViewSchema>;
export type TransportView = z.infer<typeof TransportViewSchema>;
export type ShaftView = z.infer<typeof ShaftViewSchema>;
export type CarView = z.infer<typeof CarViewSchema>;
export type PersonView = z.infer<typeof PersonViewSchema>;
export type FollowedView = z.infer<typeof FollowedViewSchema>;
export type FireSpan = z.infer<typeof FireSpanSchema>;
export type EventView = z.infer<typeof EventViewSchema>;
export type NoticeView = z.infer<typeof NoticeViewSchema>;
export type OverlayData = z.infer<typeof OverlayDataSchema>;
export type FinanceWeek = z.infer<typeof FinanceWeekSchema>;
export type FinanceSummary = z.infer<typeof FinanceSummarySchema>;
export type StarRequirementView = z.infer<typeof StarRequirementViewSchema>;
export type Snapshot = z.infer<typeof SnapshotSchema>;
export type Delta = z.infer<typeof DeltaSchema>;
export type ClientEvent = z.infer<typeof ClientEventSchema>;
export type InspectData = z.infer<typeof InspectDataSchema>;
export type InspectedUnitDetails = z.infer<typeof InspectedUnitDetailsSchema>;

/** Which heat map a client asks to see. */
export const HEAT_KINDS = ['noise', 'dirt'] as const;
export const HeatKindSchema = z.enum(HEAT_KINDS);
export type HeatKind = z.infer<typeof HeatKindSchema>;

/**
 * A heat map for drawing: one row per level with floor, each cell a byte. 0 is a cell with no
 * floor; on floor, 1 is no heat and 255 is `max` or more. Sent to a client that asked for it,
 * once a game minute.
 */
export const HeatDataSchema = z.object({
  kind: HeatKindSchema,
  step: z.int().nonnegative(),
  max: z.number().positive(),
  levels: z.record(z.string(), z.array(z.int().min(0).max(255))),
});
export type HeatData = z.infer<typeof HeatDataSchema>;
