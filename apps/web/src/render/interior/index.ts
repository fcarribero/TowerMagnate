import { CLEANING_ROOM_INTERIOR } from './cleaning';
import { CONDO_INTERIOR } from './condo';
import { FAST_FOOD_INTERIOR } from './fastFood';
import { DOUBLE_ROOM_INTERIOR, SINGLE_ROOM_INTERIOR, SUITE_INTERIOR } from './hotel';
import { HOUSEKEEPING_INTERIOR } from './housekeeping';
import { MEDICAL_INTERIOR } from './medical';
import { OBRADOR_INTERIOR } from './obrador';
import { LIBRARY_INTERIOR } from './library';
import { LOUNGE_INTERIOR } from './lounge';
import { COWORKING_INTERIOR } from './coworking';
import { GYM_INTERIOR } from './gym';
import { SPA_INTERIOR } from './spa';
import { DAYCARE_INTERIOR } from './daycare';
import { VIEWPOINT_INTERIOR } from './viewpoint';
import { TERRACE_INTERIOR } from './terrace';
import { HELIPAD_INTERIOR } from './helipad';
import { ROOFTOP_POOL_INTERIOR } from './rooftopPool';
import { OFFICE_INTERIOR } from './office';
import { PARKING_SPACE_INTERIOR } from './parking';
import { RESTAURANT_INTERIOR } from './restaurant';
import { RETAIL_LINES, retailLineOf } from './retail';
import { SECURITY_INTERIOR } from './security';
import type { InteriorSpec } from './types';

export * from './types';
export * from './layout';
export * from './view';
export { OFFICE_INTERIOR } from './office';
export { CONDO_INTERIOR } from './condo';
export { DOUBLE_ROOM_INTERIOR, SINGLE_ROOM_INTERIOR, SUITE_INTERIOR } from './hotel';
export { HOUSEKEEPING_INTERIOR } from './housekeeping';
export { CLEANING_ROOM_INTERIOR } from './cleaning';
export { FAST_FOOD_INTERIOR } from './fastFood';
export { MEDICAL_INTERIOR } from './medical';
export { RESTAURANT_INTERIOR } from './restaurant';
export { RETAIL_LINES, retailLineOf } from './retail';
export { SECURITY_INTERIOR } from './security';
export { PARKING_SPACE_INTERIOR } from './parking';
export { OBRADOR_INTERIOR } from './obrador';
export { LIBRARY_INTERIOR } from './library';
export { LOUNGE_INTERIOR } from './lounge';
export { COWORKING_INTERIOR } from './coworking';
export { GYM_INTERIOR } from './gym';
export { SPA_INTERIOR } from './spa';
export { DAYCARE_INTERIOR } from './daycare';
export { VIEWPOINT_INTERIOR } from './viewpoint';
export { TERRACE_INTERIOR } from './terrace';
export { HELIPAD_INTERIOR } from './helipad';
export { ROOFTOP_POOL_INTERIOR } from './rooftopPool';

/** Every unit type whose furniture is built from a seed, by unit type. */
export const INTERIOR_SPECS: Readonly<Record<string, InteriorSpec>> = {
  office: OFFICE_INTERIOR as InteriorSpec,
  condo: CONDO_INTERIOR as InteriorSpec,
  'single-room': SINGLE_ROOM_INTERIOR as InteriorSpec,
  'double-room': DOUBLE_ROOM_INTERIOR as InteriorSpec,
  suite: SUITE_INTERIOR as InteriorSpec,
  housekeeping: HOUSEKEEPING_INTERIOR as InteriorSpec,
  'cleaning-room': CLEANING_ROOM_INTERIOR as InteriorSpec,
  'fast-food': FAST_FOOD_INTERIOR as InteriorSpec,
  restaurant: RESTAURANT_INTERIOR as InteriorSpec,
  security: SECURITY_INTERIOR as InteriorSpec,
  'medical-center': MEDICAL_INTERIOR as InteriorSpec,
  'parking-space': PARKING_SPACE_INTERIOR as InteriorSpec,
  obrador: OBRADOR_INTERIOR as InteriorSpec,
  library: LIBRARY_INTERIOR as InteriorSpec,
  lounge: LOUNGE_INTERIOR as InteriorSpec,
  coworking: COWORKING_INTERIOR as InteriorSpec,
  gym: GYM_INTERIOR as InteriorSpec,
  spa: SPA_INTERIOR as InteriorSpec,
  daycare: DAYCARE_INTERIOR as InteriorSpec,
  viewpoint: VIEWPOINT_INTERIOR as InteriorSpec,
  terrace: TERRACE_INTERIOR as InteriorSpec,
  helipad: HELIPAD_INTERIOR as InteriorSpec,
  'rooftop-pool': ROOFTOP_POOL_INTERIOR as InteriorSpec,
  // A retail shop sells one of four lines, each with its own bare shop: retail-shop (clothes),
  // retail-shop-books, retail-shop-grocery and retail-shop-electronics.
  ...Object.fromEntries(RETAIL_LINES.map((spec) => [spec.unitType, spec as InteriorSpec])),
};

const buried = new WeakMap<InteriorSpec, InteriorSpec>();

/**
 * The spec of a room built underground: it has no windows, so its bare room is the
 * `<state>-underground` sprite and props may stand where the windows were. A spec with no
 * windows is the same above and below ground.
 */
export function undergroundSpec(spec: InteriorSpec): InteriorSpec {
  if (spec.windows.length === 0) return spec;
  let underground = buried.get(spec);
  if (underground === undefined) {
    underground = {
      ...spec,
      windows: [],
      baseSprite: spec.baseSprite.replace(/_day$/, '-underground_day'),
    };
    buried.set(spec, underground);
  }
  return underground;
}

/**
 * The interior spec of a unit type, or undefined when it is drawn from fixed sprites. A retail
 * shop's seed also picks the line it sells, so with a seed it gives that line's spec.
 */
export function interiorSpecOf(unitType: string, seed?: number): InteriorSpec | undefined {
  if (unitType === 'retail-shop' && seed !== undefined) return retailLineOf(seed) as InteriorSpec;
  return INTERIOR_SPECS[unitType];
}
