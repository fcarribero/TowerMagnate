import { z } from 'zod';
import { TOWER_LAYOUT, UNIT_CATALOG } from '../balance';
import { MAX_NAME_LENGTH } from '../names';
import { PERSON_KINDS } from '../people';
import { PRICE_LEVELS, SHAFT_TYPES, UNIT_TYPES } from '../units';

function cathedralFloors(): number {
  const height = UNIT_CATALOG.cathedral.height;
  if (height.kind !== 'fixed') {
    throw new Error('The cathedral must have a fixed height');
  }
  return height.floors;
}

export const LOWEST_PROTOCOL_LEVEL = -TOWER_LAYOUT.subwayTunnelBasement;
export const HIGHEST_PROTOCOL_LEVEL = TOWER_LAYOUT.floorsAboveGround + cathedralFloors();

export const LevelSchema = z
  .int()
  .min(LOWEST_PROTOCOL_LEVEL)
  .max(HIGHEST_PROTOCOL_LEVEL)
  .refine((level) => level !== 0, { message: 'There is no level 0' });

export const ColumnSchema = z
  .int()
  .min(0)
  .max(TOWER_LAYOUT.siteWidthCells - 1);

export const StepSchema = z.int().nonnegative();
export const MoneySchema = z.int();
export const StarRatingSchema = z.literal([1, 2, 3, 4, 5, 6]);
export const LobbyHeightSchema = z.literal([1, 2, 3]);
/** A price in whole money; the engine checks it against the unit's bounds. */
export const PriceSchema = z.int().positive();
export const PriceBandSchema = z.enum(['low', 'normal', 'high']);
export const PriceLevelSchema = z.enum(PRICE_LEVELS);
export const UnitTypeSchema = z.enum(UNIT_TYPES);

/** Empty after trimming means "remove the custom name". */
export const NameSchema = z.string().trim().max(MAX_NAME_LENGTH);

function entityId(prefix: string) {
  return z.string().regex(new RegExp(`^${prefix}[1-9][0-9]*$`), `Expected an id like ${prefix}12`);
}

export const UnitEntityIdSchema = entityId('u');
/** A lobby, named by its base level and its first column, such as `l1x40` (service-units 2.4). */
export const LobbyIdSchema = z
  .string()
  .regex(/^l[1-9][0-9]*x(0|[1-9][0-9]*)$/, 'Expected a lobby id like l1x40');
/** What `buyUpgrade` can name: a unit or a lobby. */
export const UpgradableIdSchema = z.union([UnitEntityIdSchema, LobbyIdSchema]);
export const TransportEntityIdSchema = entityId('t');
export const ShaftEntityIdSchema = entityId('s');
export const PersonEntityIdSchema = entityId('p');
export const EventIdSchema = entityId('e');

export const ShaftTypeSchema = z.enum(SHAFT_TYPES);
export const TransportTypeSchema = z.enum(['stairs', 'escalator']);
export const EvaluationSchema = z.enum(['good', 'fair', 'poor']);
export const HotelRoomStateSchema = z.enum(['clean', 'occupied', 'dirty', 'infested']);
export const DecisionKindSchema = z.enum(['bomb', 'fire']);
/** Requirements of the next star step besides population, in the order of stars.md section 5. */
export const StarRequirementSchema = z.enum([
  'security',
  'vip',
  'suites',
  'recycling',
  'medical',
  'parking',
  'subway',
  'cathedral',
  'wedding',
]);

export const PersonKindSchema = z.enum(PERSON_KINDS);

export const MoneyReasonSchema = z.enum([
  'rent',
  'sale',
  'hotel',
  'dailyPayout',
  'upkeep',
  'construction',
  'refund',
  'condoBuyback',
  'ransom',
  'helicopter',
  'film',
  'treasure',
  'parking',
]);

export const CellRangeSchema = z.object({
  level: LevelSchema,
  x0: ColumnSchema,
  x1: ColumnSchema,
});

export type UnitEntityId = z.infer<typeof UnitEntityIdSchema>;
export type TransportEntityId = z.infer<typeof TransportEntityIdSchema>;
export type ShaftEntityId = z.infer<typeof ShaftEntityIdSchema>;
export type PersonEntityId = z.infer<typeof PersonEntityIdSchema>;
export type TransportType = z.infer<typeof TransportTypeSchema>;
export type Evaluation = z.infer<typeof EvaluationSchema>;
export type HotelRoomState = z.infer<typeof HotelRoomStateSchema>;
export type DecisionKind = z.infer<typeof DecisionKindSchema>;
export type StarRequirement = z.infer<typeof StarRequirementSchema>;
export type PersonKind = z.infer<typeof PersonKindSchema>;
export type MoneyReason = z.infer<typeof MoneyReasonSchema>;
export type CellRange = z.infer<typeof CellRangeSchema>;
