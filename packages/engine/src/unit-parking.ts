import { PERSON_KINDS, type TowerState } from '@tower-magnate/shared';
import { slotOfPerson } from './people';

/** Whether the drivers of a unit find a parking space. */
export type UnitParking = 'has' | 'missing';

/** Units whose people's parking counts for the unit: their office or hotel room. */
const UNIT_DRIVER_KINDS: readonly number[] = [
  PERSON_KINDS.indexOf('officeWorker'),
  PERSON_KINDS.indexOf('hotelGuest'),
];

/**
 * The parking of each unit, by unit number (people spec 17.3): from 3 stars, a unit misses parking
 * while any of its office workers or guests still feels a recent failure to park, for a full lot
 * or a price they would not pay, and has it while
 * one of them is parked. Units with neither, and every unit under 3 stars, are left out.
 */
export function parkingByUnit(state: TowerState): Map<number, UnitParking> {
  const byUnit = new Map<number, UnitParking>();
  if (state.stars < 3) return byUnit;
  const pool = state.people;
  for (let slot = 0; slot < pool.id.length; slot++) {
    if (!UNIT_DRIVER_KINDS.includes(pool.kind[slot] as number)) continue;
    const unit = pool.homeUnit[slot] as number;
    if (unit <= 0) continue;
    const failed = (pool.causeParking[slot] ?? 0) + (pool.causeParkingPrice[slot] ?? 0);
    if (failed > 0) byUnit.set(unit, 'missing');
  }
  for (const person of Object.keys(state.parking.spaces)) {
    const slot = slotOfPerson(pool, Number(person));
    if (slot < 0 || !UNIT_DRIVER_KINDS.includes(pool.kind[slot] as number)) continue;
    const unit = pool.homeUnit[slot] as number;
    if (unit > 0 && !byUnit.has(unit)) byUnit.set(unit, 'has');
  }
  return byUnit;
}
