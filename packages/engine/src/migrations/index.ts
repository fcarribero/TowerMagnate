import {
  basePrice,
  basePriceTable,
  DEFAULT_FAST_FOOD_HOURS,
  isValidVenueHours,
  priceOfLevel,
  CAR_DIRECTIONS,
  CAR_PHASES,
  DWELL_SECONDS_OPTIONS,
  ELEVATOR_BAND_STARTS,
  ELEVATOR_MODES,
  ELEVATOR_QUEUE_CAPACITY,
  HotelRoomStateSchema,
  isLevel,
  PARKING_HOURLY_PRICE,
  PARKING_PRICE_MAX,
  PRICE_LEVELS,
  RESPONSE_DISTANCE_MAX,
  RESPONSE_DISTANCE_MIN,
  SHAFT_TYPES,
  SHOP_EARLY_LEAVE_MIN_VISITS,
  UNIT_TYPES,
  type ElevatorCar,
  type CondoSale,
  type HallCall,
  type HotelRoom,
  type PriceLevel,
  type VenueHours,
  type Lease,
  type QueueEntry,
  type RiderTrip,
  type RngState,
  type ShaftBand,
  type Level,
  type MedicalDay,
  type ParkingState,
  type Shaft,
  type ShaftSchedule,
  type ShaftType,
  type ShaftId,
  type StopQueues,
  type TenantEvaluation,
  type TowerState,
  type Unit,
  type UnitType,
  type UnitId,
  type VenueDay,
} from '@tower-magnate/shared';
import { defaultSchedule, defaultStops } from '../commands/shafts';
import { STEPS_PER_DAY } from '../clock';
import { SCHEMA_VERSION } from '../state';
import { isHotelRoomType, isVenueType, lookSeed, newHotelRoom, newVenueDay } from '../units';
import { isRecord, StateMigrationError } from './errors';
import {
  readActiveEvents,
  readClosedDecisions,
  readNewsSent,
  readNotices,
  readTreasureLevels,
  readVipDryDays,
  readVipVisit,
} from './events';
import { readGrid } from './grid';
import { readLedger, readMoney, readUnitMoney } from './money';
import { readPeople, readTripLedger } from './people';
import { readProgress } from './progress';
import { readSites } from './sites';
import { readLastWeddingDay, readStars, readWedding } from './stars';
import { readTransports } from './transports';

export { StateMigrationError } from './errors';

type Migration = (raw: Record<string, unknown>) => Record<string, unknown>;

/** MIGRATIONS[n] turns a version n+1 state into version n+2. */
const MIGRATIONS: readonly Migration[] = [
  addUnitPurchaseRecord,
  addUnitLeaseRecord,
  addShafts,
  addTransportRecord,
  addEventState,
  addPersonPool,
  addStarRating,
  addHallQueues,
  addStarState,
  addHotelRooms,
  addCondoSaleRecord,
  addCarMotion,
  addTrekState,
  addNoticesAndFireLevel,
  addMedicalDay,
  addParkingState,
  addTripLedger,
  addGuardEventState,
  addVenueDayCounts,
  addBombCell,
  addVenueCustomers,
  addTransportPurchaseRecord,
  addWeddingAttempt,
  addLobbyPurchases,
  addUnitEvaluation,
  addShopWeekVisits,
  addLastWeddingDay,
  addNewsSent,
  addHotelBookings,
  addVipVisit,
  addRoomDirtyChecks,
  dropOrphanLedgerEntries,
  addFilmChangeStep,
  addVipDryDays,
  addPersonNames,
  addConstructionSites,
  addVenueGarbage,
  addFreePrices,
  addOfficeLooks,
  addCondoLooks,
  addHousekeepingLooks,
  addCleaningRoomLooks,
  addFastFoodLooks,
  addShopAndServiceLooks,
  addParkingSpaceLooks,
  addObradorLooks,
  dropPurchaseRecords,
  dropParkingHolders,
  addParkingFees,
  addAmenityLooks,
  addLoungeLooks,
];

/** Version 52 gives every lounge, coworking, terrace and helipad a furniture seed. */
function addLoungeLooks(raw: Record<string, unknown>): Record<string, unknown> {
  const types: UnitType[] = ['lounge', 'coworking', 'terrace', 'helipad'];
  return types.reduce((state, type) => addLooks(state, type, 52), raw);
}

/** Version 51 gives every library, gym, spa, daycare, viewpoint and rooftop pool a furniture seed. */
function addAmenityLooks(raw: Record<string, unknown>): Record<string, unknown> {
  const types: UnitType[] = ['library', 'gym', 'spa', 'daycare', 'viewpoint', 'rooftop-pool'];
  return types.reduce((state, type) => addLooks(state, type, 51), raw);
}

/**
 * Version 50 charges parking by the hour. Vehicles parked in an older save count their stay from
 * the step the tower was saved at, the price starts at the base price and both ledger weeks get an
 * empty parking line.
 */
function addParkingFees(raw: Record<string, unknown>): Record<string, unknown> {
  const parking = isRecord(raw.parking) ? raw.parking : {};
  const step = isNonNegativeInteger(raw.step) ? raw.step : 0;
  const parkedAt: Record<string, number> = {};
  if (isRecord(parking.spaces)) {
    for (const person of Object.keys(parking.spaces)) parkedAt[person] = step;
  }
  const withParkingLine = (week: unknown): unknown =>
    isRecord(week) ? { ...week, parking: week.parking ?? { income: 0, expense: 0 } } : week;
  const ledger = isRecord(raw.ledger)
    ? {
        ...raw.ledger,
        currentWeek: withParkingLine(raw.ledger.currentWeek),
        previousWeek: withParkingLine(raw.ledger.previousWeek),
      }
    : raw.ledger;
  return {
    ...raw,
    ledger,
    parking: { price: PARKING_HOURLY_PRICE, ...parking, parkedAt },
    schemaVersion: 50,
  };
}

/**
 * Version 49 parks cars only while their driver is in the tower. The holders of older saves held a
 * space for good, so they are dropped and those people walk out by the street.
 */
function dropParkingHolders(raw: Record<string, unknown>): Record<string, unknown> {
  const parking = isRecord(raw.parking) ? raw.parking : {};
  return { ...raw, parking: { ...parking, spaces: {} }, schemaVersion: 49 };
}

/**
 * Version 48 drops the floor and sky lobby purchase records. They only served demolition refunds,
 * and demolition no longer pays anything back.
 */
function dropPurchaseRecords(raw: Record<string, unknown>): Record<string, unknown> {
  const rest = { ...raw };
  delete rest.floorPurchases;
  delete rest.lobbyPurchases;
  return { ...rest, schemaVersion: 48 };
}

/** Version 40 gives every office a furniture seed, from where and when it was built. */
function addOfficeLooks(raw: Record<string, unknown>): Record<string, unknown> {
  return addLooks(raw, 'office', 40);
}

/** Version 41 gives every condo a furniture seed, the same way. */
function addCondoLooks(raw: Record<string, unknown>): Record<string, unknown> {
  return addLooks(raw, 'condo', 41);
}

/** Version 42 gives every housekeeping room a furniture seed, the same way. */
function addHousekeepingLooks(raw: Record<string, unknown>): Record<string, unknown> {
  return addLooks(raw, 'housekeeping', 42);
}

/** Version 43 gives every cleaning room a furniture seed, the same way. */
function addCleaningRoomLooks(raw: Record<string, unknown>): Record<string, unknown> {
  return addLooks(raw, 'cleaning-room', 43);
}

/** Version 44 gives every fast food a furniture seed, the same way. */
function addFastFoodLooks(raw: Record<string, unknown>): Record<string, unknown> {
  return addLooks(raw, 'fast-food', 44);
}

/** Version 45 gives every restaurant, retail shop, security office and medical center a seed. */
function addShopAndServiceLooks(raw: Record<string, unknown>): Record<string, unknown> {
  const types: UnitType[] = ['restaurant', 'retail-shop', 'security', 'medical-center'];
  return types.reduce((state, type) => addLooks(state, type, 45), raw);
}

/** Version 46 gives every parking space a seed, which picks the vehicle parked in it. */
function addParkingSpaceLooks(raw: Record<string, unknown>): Record<string, unknown> {
  return addLooks(raw, 'parking-space', 46);
}

/** Version 47 gives every obrador a furniture seed. */
function addObradorLooks(raw: Record<string, unknown>): Record<string, unknown> {
  return addLooks(raw, 'obrador', 47);
}

function addLooks(
  raw: Record<string, unknown>,
  type: UnitType,
  version: number,
): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: version };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] =
      isRecord(unit) && unit.type === type && unit.look === undefined
        ? {
            ...unit,
            look: lookSeed(
              String(unit.id),
              Number(unit.x),
              Number(unit.level) as Level,
              Number(unit.placedAtStep),
            ),
          }
        : unit;
  }
  return { ...raw, schemaVersion: version, units };
}

/** Version 2 records each unit's price level, what was paid for it and when it was placed. */
function addUnitPurchaseRecord(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: 2 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] = isRecord(unit) ? { priceLevel: 'normal', paid: 0, placedAtStep: 0, ...unit } : unit;
  }
  return { ...raw, schemaVersion: 2, units };
}

/** Version 3 records whether each unit was ever used and its current lease. */
function addUnitLeaseRecord(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: 3 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] = isRecord(unit) ? { used: false, lease: null, ...unit } : unit;
  }
  return { ...raw, schemaVersion: 3, units };
}

/** Version 4 keeps elevator shafts in their own record. */
function addShafts(raw: Record<string, unknown>): Record<string, unknown> {
  return { ...raw, schemaVersion: 4, shafts: raw.shafts ?? {} };
}

/** Version 5 records the stairs and escalators; older towers have none. */
function addTransportRecord(raw: Record<string, unknown>): Record<string, unknown> {
  return { transports: {}, ...raw, schemaVersion: 5 };
}

/** Version 6 stores event state: active events, closed decision ids and treasure levels. */
function addEventState(raw: Record<string, unknown>): Record<string, unknown> {
  return {
    ...raw,
    schemaVersion: 6,
    activeEvents: raw.activeEvents ?? [],
    closedDecisions: raw.closedDecisions ?? [],
    treasureLevels: raw.treasureLevels ?? [],
  };
}

const EMPTY_VERSION_7_PEOPLE = {
  nextId: 1,
  id: [],
  kind: [],
  homeUnit: [],
  level: [],
  column: [],
  trip: [],
  dueStep: [],
  stress: [],
  nameSeed: [],
  followed: [],
};

/** Version 7 saves the person pool; older saves could only load without people. */
function addPersonPool(raw: Record<string, unknown>): Record<string, unknown> {
  return { people: EMPTY_VERSION_7_PEOPLE, ...raw, schemaVersion: 7 };
}

/** Version 8 records the star rating; older towers start at one star. */
function addStarRating(raw: Record<string, unknown>): Record<string, unknown> {
  return { stars: 1, ...raw, schemaVersion: 8 };
}

/** Version 9 gives every shaft its floor queues; nobody was waiting in older saves. */
function addHallQueues(raw: Record<string, unknown>): Record<string, unknown> {
  const shafts: Record<string, unknown> = {};
  if (isRecord(raw.shafts)) {
    for (const [id, shaft] of Object.entries(raw.shafts)) {
      shafts[id] = isRecord(shaft) ? { queues: {}, ...shaft } : shaft;
    }
  }
  return { ...raw, schemaVersion: 9, shafts };
}

/** Version 10 keeps the star check state. Earlier towers have no VIP approval and no failures. */
function addStarState(raw: Record<string, unknown>): Record<string, unknown> {
  return {
    vipApproved: false,
    lastMedicalFailureStep: null,
    lastParkingFailureStep: null,
    ...raw,
    schemaVersion: 10,
  };
}

/**
 * Version 13 gives each car its motion state and each queued person a destination, and each shaft its stops and band schedule. Older cars
 * stand idle and their riders get off at the next stop; queued people head for the end of the shaft.
 */
function addCarMotion(raw: Record<string, unknown>): Record<string, unknown> {
  const step = isNonNegativeInteger(raw.step) ? raw.step : 0;
  const shafts: Record<string, unknown> = {};
  if (isRecord(raw.shafts)) {
    for (const [id, shaft] of Object.entries(raw.shafts)) {
      shafts[id] = isRecord(shaft) ? withCarMotion(shaft, step) : shaft;
    }
  }
  return { ...raw, schemaVersion: 13, shafts };
}

function withCarMotion(shaft: Record<string, unknown>, step: number): Record<string, unknown> {
  const stops = Array.isArray(shaft.stops) ? shaft.stops : oldShaftStops(shaft);
  const schedule = isRecord(shaft.schedule) ? shaft.schedule : defaultSchedule();
  const cars = Array.isArray(shaft.cars) ? shaft.cars.map((car) => carWithMotion(car, step)) : [];
  const queues: Record<string, unknown> = {};
  if (isRecord(shaft.queues)) {
    for (const [level, stop] of Object.entries(shaft.queues)) {
      queues[level] = isRecord(stop) ? stopWithDestinations(stop, shaft) : stop;
    }
  }
  return { ...shaft, cars, queues, stops, schedule };
}

function oldShaftStops(shaft: Record<string, unknown>): Level[] {
  const range = { x: Number(shaft.x), bottom: shaft.bottom as Level, top: shaft.top as Level };
  const isShaftType = (SHAFT_TYPES as readonly unknown[]).includes(shaft.type);
  if (!isShaftType || !isLevel(range.bottom) || !isLevel(range.top) || range.bottom > range.top) {
    return [];
  }
  return defaultStops(shaft.type as ShaftType, range);
}

function carWithMotion(car: unknown, step: number): unknown {
  if (!isRecord(car)) {
    return car;
  }
  const riders = Array.isArray(car.riders) ? car.riders : [];
  const trips = riders.map(() => ({ destination: car.level, boardedStep: step, waitSteps: 0 }));
  return { trips, phase: 'idle', direction: 'idle', phaseStepsLeft: 0, assigned: [], ...car };
}

function stopWithDestinations(
  stop: Record<string, unknown>,
  shaft: Record<string, unknown>,
): Record<string, unknown> {
  const withDestination = (entries: unknown, destination: unknown): unknown =>
    Array.isArray(entries)
      ? entries.map((entry) => (isRecord(entry) ? { destination, ...entry } : entry))
      : entries;
  return {
    ...stop,
    up: withDestination(stop.up, shaft.top),
    down: withDestination(stop.down, shaft.bottom),
  };
}

/** Version 14 gives each person the state of the trip they are on; nobody is travelling in an older save. */
function addTrekState(raw: Record<string, unknown>): Record<string, unknown> {
  const people = raw.people;
  if (!isRecord(people) || !Array.isArray(people.id)) {
    return { ...raw, schemaVersion: 14 };
  }
  const ids: unknown[] = people.id;
  const idle = (): number[] => ids.map(() => 0);
  const trekFields = {
    trek: idle(),
    trekLevel: idle(),
    trekColumn: idle(),
    trekBudget: idle(),
    legVia: idle(),
    legLevel: idle(),
    legColumn: idle(),
    legStep: idle(),
  };
  return { ...raw, schemaVersion: 14, people: { ...trekFields, ...people } };
}

/** Version 15 keeps the last notices and records the floor of each fire; older fires burn on level 1. */
function addNoticesAndFireLevel(raw: Record<string, unknown>): Record<string, unknown> {
  const activeEvents = Array.isArray(raw.activeEvents)
    ? raw.activeEvents.map((event) =>
        isRecord(event) && event.kind === 'fire' ? { level: 1, ...event } : event,
      )
    : raw.activeEvents;
  return { notices: [], ...raw, activeEvents, schemaVersion: 15 };
}

/** Version 16 counts medical center visits per day; an older save starts with none today. */
function addMedicalDay(raw: Record<string, unknown>): Record<string, unknown> {
  const day = isNonNegativeInteger(raw.step) ? Math.floor(raw.step / STEPS_PER_DAY) : 0;
  return { medicalDay: { day, visits: {}, noticed: [] }, ...raw, schemaVersion: 16 };
}

/** Version 17 stores parking holders; people in an older save have not rolled for a car. */
function addParkingState(raw: Record<string, unknown>): Record<string, unknown> {
  return { parking: { spaces: {}, noticeDay: 0, noticed: [] }, ...raw, schemaVersion: 17 };
}

/** Version 18 keeps the trips each person ended and the stress of the trip in progress; older saves have none. */
function addTripLedger(raw: Record<string, unknown>): Record<string, unknown> {
  const people = raw.people;
  if (!isRecord(people) || !Array.isArray(people.id)) {
    return { tripLedger: {}, ...raw, schemaVersion: 18 };
  }
  const zeros = (): number[] => (people.id as unknown[]).map(() => 0);
  const tripFields = {
    tripSum: zeros(),
    tripSlowFloors: zeros(),
    tripPartStep: zeros(),
    tripPartCut: zeros(),
  };
  return {
    tripLedger: {},
    ...raw,
    people: { ...tripFields, ...people },
    schemaVersion: 18,
  };
}

/** Version 19 gives a bomb threat its search and a fire its burning levels and guards. */
function addGuardEventState(raw: Record<string, unknown>): Record<string, unknown> {
  const activeEvents = Array.isArray(raw.activeEvents)
    ? raw.activeEvents.map((event) => {
        if (!isRecord(event)) return event;
        if (event.kind === 'bomb') return { search: null, ...event };
        if (event.kind === 'fire') return { levels: {}, guards: {}, ...event };
        return event;
      })
    : raw.activeEvents;
  return { ...raw, activeEvents, schemaVersion: 19 };
}

/** Version 20 gives each food and entertainment venue its day counts; older venues start at zero. */
function addVenueDayCounts(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: 20 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] = isRecord(unit) ? { venue: venueDayFor(unit.type), ...unit } : unit;
  }
  return { ...raw, schemaVersion: 20, units };
}

function venueDayFor(type: unknown): Record<string, unknown> | null {
  const isVenue = (UNIT_TYPES as readonly unknown[]).includes(type) && isVenueType(type as never);
  return isVenue ? { visits: 0, eveningShowVisits: 0, yesterday: null } : null;
}

/**
 * Version 22 keeps each venue's day count until 00:00, the trip stress of its visits and its
 * outside customers still to come. Retail shops get counts as well.
 */
function addVenueCustomers(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: 22 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] = isRecord(unit) ? withCustomerCounts(unit) : unit;
  }
  return { ...raw, schemaVersion: 22, units };
}

function withCustomerCounts(unit: Record<string, unknown>): Record<string, unknown> {
  if (isRecord(unit.venue)) {
    return { ...unit, venue: { ...newVenueDay(), ...unit.venue } };
  }
  if (unit.type === 'retail-shop') {
    return { ...unit, venue: newVenueDay() };
  }
  return unit;
}

/**
 * Version 21 keeps where a bomb is hidden. A threat saved before that has no cell; it gets the
 * level its search was given, or level 1, which a blast never ruins.
 */
function addBombCell(raw: Record<string, unknown>): Record<string, unknown> {
  const activeEvents = Array.isArray(raw.activeEvents)
    ? raw.activeEvents.map((event) => {
        if (!isRecord(event) || event.kind !== 'bomb') return event;
        const search = isRecord(event.search) ? event.search : null;
        const level = search && isLevel(search.bombLevel) ? search.bombLevel : 1;
        return { bomb: { x: 0, level }, ...event };
      })
    : raw.activeEvents;
  return { ...raw, activeEvents, schemaVersion: 21 };
}

/**
 * Version 23 records what each staircase and escalator cost and when it was placed, and keeps
 * floor tool purchases. Older transports and floor are past the refund window, so they get zero.
 */
function addTransportPurchaseRecord(raw: Record<string, unknown>): Record<string, unknown> {
  const transports = isRecord(raw.transports)
    ? Object.fromEntries(
        Object.entries(raw.transports).map(([id, transport]) => [
          id,
          isRecord(transport) ? { paid: 0, placedAtStep: 0, ...transport } : transport,
        ]),
      )
    : raw.transports;
  return { ...raw, transports, floorPurchases: [], schemaVersion: 23 };
}

/** Version 24 keeps the day's wedding attempt; an older tower has none under way. */
function addWeddingAttempt(raw: Record<string, unknown>): Record<string, unknown> {
  return { wedding: null, ...raw, schemaVersion: 24 };
}

/** Version 25 keeps sky lobby purchases; an older tower's lobbies are past the refund window. */
function addLobbyPurchases(raw: Record<string, unknown>): Record<string, unknown> {
  return { ...raw, lobbyPurchases: [], schemaVersion: 25 };
}

/**
 * Version 26 stores each unit's grade, each evaluated unit's trip ledger and what a hotel stay
 * paid at check-in. Older saves have no grades and no filed trips.
 */
function addUnitEvaluation(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { unitLedger: {}, ...raw, schemaVersion: 26 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] = isRecord(unit) ? withUnitEvaluation(unit) : unit;
  }
  return { unitLedger: {}, ...raw, schemaVersion: 26, units };
}

function withUnitEvaluation(unit: Record<string, unknown>): Record<string, unknown> {
  const hotel = isRecord(unit.hotel)
    ? { checkInStep: null, paidRatio: null, ...unit.hotel }
    : unit.hotel;
  return { evaluation: null, ...unit, hotel };
}

/**
 * Version 27 counts each lease's customer visits for the shop early-leave check. A lease saved
 * before that starts at the minimum, so no shop leaves for a week it was never counted in.
 */
function addShopWeekVisits(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: 27 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] = isRecord(unit) ? withWeekVisits(unit) : unit;
  }
  return { ...raw, schemaVersion: 27, units };
}

/** Version 28 remembers the day of the last wedding attempt, taken from one under way. */
function addLastWeddingDay(raw: Record<string, unknown>): Record<string, unknown> {
  const lastWeddingDay = isRecord(raw.wedding) ? raw.wedding.day : null;
  return { lastWeddingDay, ...raw, schemaVersion: 28 };
}

/** Version 29 keeps when each news key last went out; older saves have sent nothing yet. */
function addNewsSent(raw: Record<string, unknown>): Record<string, unknown> {
  return { newsSent: {}, ...raw, schemaVersion: 29 };
}

function withWeekVisits(unit: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(unit.lease)) return unit;
  return { ...unit, lease: { weekVisits: SHOP_EARLY_LEAVE_MIN_VISITS, ...unit.lease } };
}

/**
 * Version 30 keeps each hotel room's booking and whether it rolls for one at once. A room in an
 * older tower has no booking.
 */
function addHotelBookings(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: 30 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] = isRecord(unit) && isRecord(unit.hotel) ? withHotelBooking(unit) : unit;
  }
  return { ...raw, schemaVersion: 30, units };
}

/** Version 31 keeps the VIP visit under way; an older tower has none. */
function addVipVisit(raw: Record<string, unknown>): Record<string, unknown> {
  return { vipVisit: null, ...raw, schemaVersion: 31 };
}

/** Version 32 counts the daily dirty checks of each room; an older room has had none. */
function addRoomDirtyChecks(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: 32 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] =
      isRecord(unit) && isRecord(unit.hotel)
        ? { ...unit, hotel: { dirtyChecks: 0, ...unit.hotel } }
        : unit;
  }
  return { ...raw, schemaVersion: 32, units };
}

/** Version 33 drops the filed trips of units a bomb or a fire destroyed. */
function dropOrphanLedgerEntries(raw: Record<string, unknown>): Record<string, unknown> {
  const { units, unitLedger } = raw;
  if (!isRecord(units) || !isRecord(unitLedger)) {
    return { ...raw, schemaVersion: 33 };
  }
  const kept = Object.entries(unitLedger).filter(([unitId]) => Object.hasOwn(units, unitId));
  return { ...raw, schemaVersion: 33, unitLedger: Object.fromEntries(kept) };
}

/**
 * Version 39 turns the four price levels into money. A unit keeps the price its level had, its
 * appraisal starts at the base price, every existing unit is listed and every fast food is on.
 * A lease locks the rent its level charged and a hotel stay keeps the ratio it paid.
 */
function addFreePrices(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: 39 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] = isRecord(unit) ? withFreePrice(unit) : unit;
  }
  return { ...raw, schemaVersion: 39, units };
}

function withFreePrice(unit: Record<string, unknown>): Record<string, unknown> {
  const { priceLevel, ...rest } = unit;
  const type = unit.type as UnitType;
  // A level that is not one of the four is a damaged save; leave it for the unit check to refuse.
  if (priceLevel !== undefined && !(PRICE_LEVELS as readonly unknown[]).includes(priceLevel)) {
    return unit;
  }
  const level = (PRICE_LEVELS as readonly unknown[]).includes(priceLevel)
    ? (priceLevel as PriceLevel)
    : 'normal';
  const price = priceOfLevel(type, level);
  const table = basePriceTable(type);
  const lease = isRecord(unit.lease) ? { rent: price, ...unit.lease } : unit.lease;
  let hotel = unit.hotel;
  if (isRecord(unit.hotel)) {
    const { paidLevel, ...room } = unit.hotel;
    const paid = (PRICE_LEVELS as readonly unknown[]).includes(paidLevel)
      ? (paidLevel as PriceLevel)
      : null;
    hotel = { paidRatio: paid === null || !table ? null : table[paid] / table.normal, ...room };
  }
  return {
    price,
    appraisal: basePrice(type),
    listed: true,
    enabled: true,
    activeToday: true,
    hours: type === 'fast-food' ? { ...DEFAULT_FAST_FOOD_HOURS } : null,
    ...rest,
    lease,
    hotel,
  };
}

/** Version 38 gives every venue an empty garbage pile; crews come with the next 00:00 plan. */
function addVenueGarbage(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: 38 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] = isRecord(unit) && isRecord(unit.venue) ? withGarbage(unit) : unit;
  }
  return { ...raw, schemaVersion: 38, units };
}

function withGarbage(unit: Record<string, unknown>): Record<string, unknown> {
  return { ...unit, venue: { garbage: 0, garbageDay: -1, ...(unit.venue as object) } };
}

/** Version 37 adds the construction sites; every saved unit is already built. */
function addConstructionSites(raw: Record<string, unknown>): Record<string, unknown> {
  return { sites: {}, ...raw, schemaVersion: 37 };
}

/** Version 36 stores person names. Names are needed to follow, so earlier follows are dropped. */
function addPersonNames(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.people)) {
    return { ...raw, schemaVersion: 36 };
  }
  return { ...raw, schemaVersion: 36, people: { ...raw.people, names: {}, followed: [] } };
}

/** Version 35 counts the VIP rolls since the last VIP day; an older tower starts at 0. */
function addVipDryDays(raw: Record<string, unknown>): Record<string, unknown> {
  return { vipDryDays: 0, ...raw, schemaVersion: 35 };
}

/** Version 34 keeps when a cinema's film last changed; a saved cinema still shows its first film. */
function addFilmChangeStep(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: 34 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] = isRecord(unit) && isRecord(unit.venue) ? withFilmChangeStep(unit) : unit;
  }
  return { ...raw, schemaVersion: 34, units };
}

function withFilmChangeStep(unit: Record<string, unknown>): Record<string, unknown> {
  return { ...unit, venue: { filmChangedAtStep: null, ...(unit.venue as object) } };
}

function withHotelBooking(unit: Record<string, unknown>): Record<string, unknown> {
  return { ...unit, hotel: { arrivalStep: null, rollDue: false, ...(unit.hotel as object) } };
}

/** Version 11 gives each hotel room a state; every room in an older tower is clean and empty. */
function addHotelRooms(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: 11 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] = isRecord(unit) ? { hotel: hotelRoomFor(unit.type), ...unit } : unit;
  }
  return { ...raw, schemaVersion: 11, units };
}

function hotelRoomFor(type: unknown): HotelRoom | null {
  const isRoom =
    (UNIT_TYPES as readonly unknown[]).includes(type) && isHotelRoomType(type as never);
  return isRoom ? newHotelRoom() : null;
}

/** Version 12 records each condo's sale; every condo in an older save is still for sale. */
function addCondoSaleRecord(raw: Record<string, unknown>): Record<string, unknown> {
  if (!isRecord(raw.units)) {
    return { ...raw, schemaVersion: 12 };
  }
  const units: Record<string, unknown> = {};
  for (const [id, unit] of Object.entries(raw.units)) {
    units[id] = isRecord(unit) ? { sale: null, ...unit } : unit;
  }
  return { ...raw, schemaVersion: 12, units };
}

function isUint32(value: unknown): value is number {
  return Number.isInteger(value) && (value as number) >= 0 && (value as number) <= 0xffff_ffff;
}

function isNonNegativeInteger(value: unknown): value is number {
  return Number.isInteger(value) && (value as number) >= 0;
}

function isRngState(value: unknown): value is RngState {
  return (
    isRecord(value) &&
    isUint32(value.a) &&
    isUint32(value.b) &&
    isUint32(value.c) &&
    isUint32(value.d)
  );
}

function isUnit(value: unknown): value is Unit {
  return (
    isRecord(value) &&
    typeof value.id === 'string' &&
    (UNIT_TYPES as readonly unknown[]).includes(value.type) &&
    isNonNegativeInteger(value.x) &&
    isLevel(value.level) &&
    (value.name === null || typeof value.name === 'string') &&
    isNonNegativeInteger(value.price) &&
    isNonNegativeInteger(value.appraisal) &&
    typeof value.listed === 'boolean' &&
    typeof value.enabled === 'boolean' &&
    typeof value.activeToday === 'boolean' &&
    (value.hours === null || isVenueHours(value.hours)) &&
    isNonNegativeInteger(value.paid) &&
    isNonNegativeInteger(value.placedAtStep) &&
    typeof value.used === 'boolean' &&
    (value.lease === null || isLease(value.lease)) &&
    (value.hotel === null || isHotelRoom(value.hotel)) &&
    (value.sale === null || isCondoSale(value.sale)) &&
    (value.evaluation === null || isTenantEvaluation(value.evaluation)) &&
    (value.venue === null || isVenueDay(value.venue)) &&
    (value.look === undefined ||
      (isNonNegativeInteger(value.look) && (value.look as number) <= 0xffffffff))
  );
}

function isVenueDay(value: unknown): value is VenueDay {
  return (
    isRecord(value) &&
    isNonNegativeInteger(value.visits) &&
    isNonNegativeInteger(value.eveningShowVisits) &&
    (value.yesterday === null ||
      (isRecord(value.yesterday) &&
        isNonNegativeInteger(value.yesterday.visits) &&
        (value.yesterday.result === null || Number.isSafeInteger(value.yesterday.result)))) &&
    isNonNegativeInteger(value.countToday) &&
    isNonNegativeInteger(value.previousDayCount) &&
    isNonNegativeInteger(value.stressSum) &&
    isNonNegativeInteger(value.stressTrips) &&
    Array.isArray(value.customers) &&
    value.customers.every(isNonNegativeInteger) &&
    (value.filmChangedAtStep === null || isNonNegativeInteger(value.filmChangedAtStep)) &&
    isNonNegativeInteger(value.garbage) &&
    Number.isSafeInteger(value.garbageDay) &&
    (value.garbageDay as number) >= -1
  );
}

function isVenueHours(value: unknown): value is VenueHours {
  return isRecord(value) && isValidVenueHours(value as unknown as VenueHours);
}

function isTenantEvaluation(value: unknown): value is TenantEvaluation {
  return value === 'good' || value === 'fair' || value === 'poor';
}

function isHotelRoom(value: unknown): value is HotelRoom {
  return (
    isRecord(value) &&
    (HotelRoomStateSchema.options as readonly unknown[]).includes(value.state) &&
    (value.stayEndStep === null || isNonNegativeInteger(value.stayEndStep)) &&
    (value.state === 'occupied') === (value.stayEndStep !== null) &&
    (value.checkInStep === null || isNonNegativeInteger(value.checkInStep)) &&
    (value.paidRatio === null ||
      (typeof value.paidRatio === 'number' && Number.isFinite(value.paidRatio))) &&
    (value.arrivalStep === null || isNonNegativeInteger(value.arrivalStep)) &&
    typeof value.rollDue === 'boolean' &&
    isNonNegativeInteger(value.dirtyChecks) &&
    (value.state === 'dirty' || value.dirtyChecks === 0)
  );
}

function isCondoSale(value: unknown): value is CondoSale {
  return (
    isRecord(value) &&
    isNonNegativeInteger(value.price) &&
    isNonNegativeInteger(value.anchorStep) &&
    isNonNegativeInteger(value.nextEvaluationStep) &&
    value.nextEvaluationStep > value.anchorStep
  );
}

function isLease(value: unknown): value is Lease {
  return (
    isRecord(value) &&
    isNonNegativeInteger(value.anchorStep) &&
    isNonNegativeInteger(value.nextDueStep) &&
    value.nextDueStep > value.anchorStep &&
    isNonNegativeInteger(value.weekVisits) &&
    isNonNegativeInteger(value.rent)
  );
}

function readUnitLedger(raw: unknown, units: Record<UnitId, Unit>): Record<UnitId, number[]> {
  if (!isRecord(raw)) {
    throw new StateMigrationError('State unit ledger must be a record');
  }
  const ledger: Record<UnitId, number[]> = {};
  for (const [unitId, trips] of Object.entries(raw)) {
    const valid =
      unitId in units &&
      Array.isArray(trips) &&
      trips.length % 2 === 0 &&
      trips.every((value) => Number.isInteger(value));
    if (!valid) {
      throw new StateMigrationError(`State unit ledger entry ${unitId} is malformed`);
    }
    ledger[unitId] = (trips as number[]).slice();
  }
  return ledger;
}

/** Towers saved before units existed have no `units` record; they start with none. */
function readUnits(raw: unknown): Record<UnitId, Unit> {
  if (raw === undefined) {
    return {};
  }
  if (!isRecord(raw)) {
    throw new StateMigrationError('State units must be a record');
  }
  const units: Record<UnitId, Unit> = {};
  for (const [id, unit] of Object.entries(raw)) {
    if (!isUnit(unit) || unit.id !== id) {
      throw new StateMigrationError(`State unit ${id} is malformed`);
    }
    units[id] = {
      id: unit.id,
      type: unit.type,
      x: unit.x,
      level: unit.level,
      name: unit.name,
      price: unit.price,
      appraisal: unit.appraisal,
      listed: unit.listed,
      enabled: unit.enabled,
      activeToday: unit.activeToday,
      hours: unit.hours === null ? null : { ...unit.hours },
      paid: unit.paid,
      placedAtStep: unit.placedAtStep,
      used: unit.used,
      lease: unit.lease === null ? null : { ...unit.lease },
      sale: unit.sale === null ? null : { ...unit.sale },
      hotel: unit.hotel === null ? null : { ...unit.hotel },
      evaluation: unit.evaluation,
      venue: readVenueDay(unit.venue),
      ...(unit.look !== undefined ? { look: unit.look } : {}),
    };
    const money = readUnitMoney(unit.money, `State unit ${id}`);
    if (money !== undefined) units[id].money = money;
    const upgrades = readUnitUpgrades(unit.upgrades);
    if (upgrades !== undefined) units[id].upgrades = upgrades;
  }
  return units;
}

/** Bought upgrade levels of a unit. Only whole levels above 0 are kept; none at all reads as missing. */
function readUnitUpgrades(raw: unknown): Record<string, number> | undefined {
  if (!isRecord(raw)) return undefined;
  const upgrades: Record<string, number> = {};
  for (const [upgrade, value] of Object.entries(raw)) {
    if (Number.isInteger(value) && (value as number) > 0) upgrades[upgrade] = value as number;
  }
  return Object.keys(upgrades).length > 0 ? upgrades : undefined;
}

function readVenueDay(venue: VenueDay | null): VenueDay | null {
  if (venue === null) {
    return null;
  }
  return {
    ...venue,
    yesterday: venue.yesterday === null ? null : { ...venue.yesterday },
    customers: [...venue.customers],
  };
}

function isElevatorCar(value: unknown): value is ElevatorCar {
  return (
    isRecord(value) &&
    isLevel(value.homeLevel) &&
    isLevel(value.level) &&
    Array.isArray(value.riders) &&
    value.riders.every((rider) => typeof rider === 'string') &&
    Array.isArray(value.trips) &&
    value.trips.length === value.riders.length &&
    value.trips.every(isRiderTrip) &&
    (CAR_PHASES as readonly unknown[]).includes(value.phase) &&
    (CAR_DIRECTIONS as readonly unknown[]).includes(value.direction) &&
    isNonNegativeInteger(value.phaseStepsLeft) &&
    Array.isArray(value.assigned) &&
    value.assigned.every(isHallCall) &&
    isNonNegativeInteger(value.paid) &&
    isNonNegativeInteger(value.placedAtStep)
  );
}

function isRiderTrip(value: unknown): value is RiderTrip {
  return (
    isRecord(value) &&
    isLevel(value.destination) &&
    isNonNegativeInteger(value.boardedStep) &&
    isNonNegativeInteger(value.waitSteps)
  );
}

function isHallCall(value: unknown): value is HallCall {
  return (
    isRecord(value) &&
    isLevel(value.level) &&
    (value.direction === 'up' || value.direction === 'down')
  );
}

function isQueueEntry(value: unknown): value is QueueEntry {
  return (
    isRecord(value) &&
    typeof value.person === 'string' &&
    isLevel(value.destination) &&
    isNonNegativeInteger(value.joinedStep)
  );
}

function isStopQueues(value: unknown): value is StopQueues {
  return (
    isRecord(value) &&
    Array.isArray(value.up) &&
    Array.isArray(value.down) &&
    value.up.length <= ELEVATOR_QUEUE_CAPACITY &&
    value.down.length <= ELEVATOR_QUEUE_CAPACITY &&
    value.up.every(isQueueEntry) &&
    value.down.every(isQueueEntry)
  );
}

function isShaftBand(value: unknown): value is ShaftBand {
  return (
    isRecord(value) &&
    (ELEVATOR_MODES as readonly unknown[]).includes(value.mode) &&
    (DWELL_SECONDS_OPTIONS as readonly unknown[]).includes(value.dwellSeconds) &&
    Number.isInteger(value.responseDistance) &&
    (value.responseDistance as number) >= RESPONSE_DISTANCE_MIN &&
    (value.responseDistance as number) <= RESPONSE_DISTANCE_MAX
  );
}

function isSchedule(value: unknown): value is ShaftSchedule {
  const isDay = (bands: unknown) =>
    Array.isArray(bands) &&
    bands.length === ELEVATOR_BAND_STARTS.length &&
    bands.every(isShaftBand);
  return isRecord(value) && isDay(value.weekday) && isDay(value.weekend);
}

function copyBand(band: ShaftBand): ShaftBand {
  return { ...band };
}

function isShaft(value: unknown): value is Shaft {
  return (
    isRecord(value) &&
    typeof value.id === 'string' &&
    (SHAFT_TYPES as readonly unknown[]).includes(value.type) &&
    isNonNegativeInteger(value.x) &&
    isLevel(value.bottom) &&
    isLevel(value.top) &&
    value.bottom <= value.top &&
    Array.isArray(value.cars) &&
    value.cars.length > 0 &&
    value.cars.every(isElevatorCar) &&
    Array.isArray(value.stops) &&
    value.stops.every(isLevel) &&
    isSchedule(value.schedule) &&
    isRecord(value.queues) &&
    Object.values(value.queues).every(isStopQueues) &&
    isNonNegativeInteger(value.paid) &&
    isNonNegativeInteger(value.placedAtStep)
  );
}

function copyEntry(entry: QueueEntry): QueueEntry {
  return { person: entry.person, destination: entry.destination, joinedStep: entry.joinedStep };
}

function readShafts(raw: unknown): Record<ShaftId, Shaft> {
  if (!isRecord(raw)) {
    throw new StateMigrationError('State shafts must be a record');
  }
  const shafts: Record<ShaftId, Shaft> = {};
  for (const [id, shaft] of Object.entries(raw)) {
    if (!isShaft(shaft) || shaft.id !== id) {
      throw new StateMigrationError(`State shaft ${id} is malformed`);
    }
    shafts[id] = {
      id: shaft.id,
      type: shaft.type,
      x: shaft.x,
      bottom: shaft.bottom,
      top: shaft.top,
      cars: shaft.cars.map((car) => ({
        homeLevel: car.homeLevel,
        level: car.level,
        riders: [...car.riders],
        trips: car.trips.map((trip) => ({ ...trip })),
        phase: car.phase,
        direction: car.direction,
        phaseStepsLeft: car.phaseStepsLeft,
        assigned: car.assigned.map((call) => ({ ...call })),
        paid: car.paid,
        placedAtStep: car.placedAtStep,
      })),
      stops: [...shaft.stops],
      schedule: {
        weekday: shaft.schedule.weekday.map(copyBand),
        weekend: shaft.schedule.weekend.map(copyBand),
      },
      queues: Object.fromEntries(
        Object.entries(shaft.queues).map(([level, stop]) => [
          level,
          { up: stop.up.map(copyEntry), down: stop.down.map(copyEntry) },
        ]),
      ),
      paid: shaft.paid,
      placedAtStep: shaft.placedAtStep,
      ...(shaft.disabled === true ? { disabled: true } : {}),
    };
  }
  return shafts;
}

function assertCurrentShape(raw: Record<string, unknown>): TowerState {
  if (!isNonNegativeInteger(raw.step)) {
    throw new StateMigrationError('State step must be a non-negative integer');
  }
  if (!isRngState(raw.rng)) {
    throw new StateMigrationError('State rng must hold four unsigned 32-bit words');
  }
  if (!isNonNegativeInteger(raw.nextId)) {
    throw new StateMigrationError('State nextId must be a non-negative integer');
  }
  const people = readPeople(raw.people);
  const units = readUnits(raw.units);
  return {
    schemaVersion: SCHEMA_VERSION,
    step: raw.step,
    rng: { a: raw.rng.a, b: raw.rng.b, c: raw.rng.c, d: raw.rng.d },
    nextId: raw.nextId,
    money: readMoney(raw.money),
    stars: readStars(raw.stars),
    units,
    sites: readSites(raw.sites),
    transports: readTransports(raw.transports),
    shafts: readShafts(raw.shafts),
    grid: readGrid(raw.grid),
    people: people,
    tripLedger: readTripLedger(raw.tripLedger, people.id),
    unitLedger: readUnitLedger(raw.unitLedger, units),
    ledger: readLedger(raw.ledger),
    activeEvents: readActiveEvents(raw.activeEvents),
    closedDecisions: readClosedDecisions(raw.closedDecisions),
    notices: readNotices(raw.notices),
    newsSent: readNewsSent(raw.newsSent),
    treasureLevels: readTreasureLevels(raw.treasureLevels),
    ...readStarState(raw),
    ...readHeat(raw.heat),
    ...readLobbies(raw.lobbies),
    vipVisit: readVipVisit(raw.vipVisit),
    vipDryDays: readVipDryDays(raw.vipDryDays),
    medicalDay: readMedicalDay(raw.medicalDay),
    parking: readParking(raw.parking),
    wedding: readWedding(raw.wedding),
    lastWeddingDay: readLastWeddingDay(raw.lastWeddingDay),
    ...readProgress(raw.progress),
  };
}

/** Lobby upgrades are an optional part: a save without them has none bought. */
function readLobbies(raw: unknown): { lobbies?: TowerState['lobbies'] } {
  if (!isRecord(raw)) return {};
  const lobbies: NonNullable<TowerState['lobbies']> = {};
  for (const [id, entry] of Object.entries(raw)) {
    if (!isRecord(entry) || !isRecord(entry.upgrades)) continue;
    const { level, x0, x1 } = entry;
    if (!Number.isInteger(level) || !Number.isInteger(x0) || !Number.isInteger(x1)) continue;
    const upgrades: Record<string, number> = {};
    for (const [upgrade, value] of Object.entries(entry.upgrades)) {
      if (Number.isInteger(value) && (value as number) > 0) upgrades[upgrade] = value as number;
    }
    lobbies[id] = { level: level as Level, x0: x0 as number, x1: x1 as number, upgrades };
  }
  return { lobbies };
}

/** The heat maps are an optional part: a save without them starts with empty maps. */
function readHeat(raw: unknown): { heat?: TowerState['heat'] } {
  if (!isRecord(raw)) return {};
  const rows = (value: unknown): Record<string, number[]> => {
    if (!isRecord(value)) return {};
    const out: Record<string, number[]> = {};
    for (const [key, row] of Object.entries(value)) {
      if (Array.isArray(row) && row.every((v) => typeof v === 'number' && Number.isFinite(v))) {
        out[key] = row.slice() as number[];
      }
    }
    return out;
  };
  return { heat: { noise: rows(raw.noise), dirt: rows(raw.dirt), cars: rows(raw.cars) } };
}

type StarState = Pick<
  TowerState,
  'vipApproved' | 'lastMedicalFailureStep' | 'lastParkingFailureStep'
>;

function readStarState(raw: Record<string, unknown>): StarState {
  const { vipApproved, lastMedicalFailureStep, lastParkingFailureStep } = raw;
  if (typeof vipApproved !== 'boolean') {
    throw new StateMigrationError('State vipApproved must be true or false');
  }
  for (const failure of [lastMedicalFailureStep, lastParkingFailureStep]) {
    if (failure !== null && !isNonNegativeInteger(failure)) {
      throw new StateMigrationError('State failure steps must be null or non-negative integers');
    }
  }
  return {
    vipApproved,
    lastMedicalFailureStep: lastMedicalFailureStep as number | null,
    lastParkingFailureStep: lastParkingFailureStep as number | null,
  };
}

function readParking(raw: unknown): ParkingState {
  const fail = (): never => {
    throw new StateMigrationError('State parking must hold holder spaces and notice keys');
  };
  if (!isRecord(raw) || !isRecord(raw.spaces) || !isNonNegativeInteger(raw.noticeDay))
    return fail();
  if (!Array.isArray(raw.noticed) || !raw.noticed.every((key) => typeof key === 'string')) {
    return fail();
  }
  if (!isRecord(raw.parkedAt) || !isNonNegativeInteger(raw.price)) return fail();
  if (raw.price > PARKING_PRICE_MAX) return fail();
  const spaces: Record<number, number> = {};
  const parkedAt: Record<number, number> = {};
  for (const [person, space] of Object.entries(raw.spaces)) {
    if (!isNonNegativeInteger(Number(person)) || !isNonNegativeInteger(space)) return fail();
    const since = raw.parkedAt[person];
    if (!isNonNegativeInteger(since)) return fail();
    spaces[Number(person)] = space;
    parkedAt[Number(person)] = since;
  }
  return {
    spaces,
    parkedAt,
    price: raw.price,
    noticeDay: raw.noticeDay,
    noticed: [...(raw.noticed as string[])],
  };
}

function readMedicalDay(raw: unknown): MedicalDay {
  const fail = (): never => {
    throw new StateMigrationError('State medicalDay must hold a day, visit counts and notice keys');
  };
  if (!isRecord(raw) || !isNonNegativeInteger(raw.day) || !isRecord(raw.visits)) return fail();
  if (!Array.isArray(raw.noticed) || !raw.noticed.every((key) => typeof key === 'string')) {
    return fail();
  }
  const visits: Record<number, number> = {};
  for (const [center, count] of Object.entries(raw.visits)) {
    if (!isNonNegativeInteger(Number(center)) || !isNonNegativeInteger(count)) return fail();
    visits[Number(center)] = count;
  }
  return { day: raw.day, visits, noticed: [...(raw.noticed as string[])] };
}

export function migrateState(raw: unknown): TowerState {
  if (!isRecord(raw)) {
    throw new StateMigrationError('State must be an object');
  }
  const version = raw.schemaVersion;
  if (version === undefined) {
    throw new StateMigrationError('State has no schema version');
  }
  if (!Number.isInteger(version) || (version as number) < 1) {
    throw new StateMigrationError(`Unknown schema version ${String(version)}`);
  }
  if ((version as number) > SCHEMA_VERSION) {
    throw new StateMigrationError(
      `State schema version ${String(version)} is newer than this engine (${SCHEMA_VERSION})`,
    );
  }
  let migrated = raw;
  for (let from = version as number; from < SCHEMA_VERSION; from++) {
    const migration = MIGRATIONS[from - 1];
    if (!migration) {
      throw new StateMigrationError(`No migration from schema version ${from}`);
    }
    migrated = migration(migrated);
  }
  return assertCurrentShape(migrated);
}
