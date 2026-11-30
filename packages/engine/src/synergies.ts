import {
  SYNERGIES,
  UNIT_CATALOG,
  type TowerState,
  type Unit,
  type UnitType,
} from '@tower-magnate/shared';

/** Horizontal gap in cells between two units on any levels; 0 when their columns overlap. */
function columnGap(a: { x: number; type: UnitType }, b: { x: number; type: UnitType }): number {
  const aEnd = a.x + UNIT_CATALOG[a.type].width - 1;
  const bEnd = b.x + UNIT_CATALOG[b.type].width - 1;
  if (aEnd < b.x) return b.x - aEnd - 1;
  if (bEnd < a.x) return a.x - bEnd - 1;
  return 0;
}

/**
 * The unit types near `unit` that lift it (a gym near condos, for example), each named once, in
 * the order of SYNERGIES. A unit still to be built, given only by type, has none.
 */
export function synergySources(state: TowerState, unit: Unit | { type: UnitType }): UnitType[] {
  if (!('id' in unit)) return [];
  const rules = SYNERGIES.filter((rule) => rule.targets.includes(unit.type));
  if (rules.length === 0) return [];
  const found: UnitType[] = [];
  for (const rule of rules) {
    const near = Object.values(state.units).some(
      (other) =>
        other.type === rule.source &&
        Math.abs(other.level - unit.level) <= rule.levels &&
        columnGap(other, unit) <= rule.cells,
    );
    if (near && !found.includes(rule.source)) found.push(rule.source);
  }
  return found;
}

/** The units whose fair price `source` lifts now: every unit of a target type in its reach. */
export function synergyTargets(state: TowerState, source: Unit): Unit[] {
  const rule = SYNERGIES.find((entry) => entry.source === source.type);
  if (rule === undefined) return [];
  return Object.values(state.units).filter(
    (other) =>
      rule.targets.includes(other.type) &&
      Math.abs(other.level - source.level) <= rule.levels &&
      columnGap(source, other) <= rule.cells,
  );
}

/** The fair price percent the nearby units add to `unit`. */
export function synergyPercent(state: TowerState, unit: Unit | { type: UnitType }): number {
  const sources = synergySources(state, unit);
  return SYNERGIES.filter(
    (rule) => sources.includes(rule.source) && rule.targets.includes(unit.type),
  ).reduce((sum, rule) => sum + rule.fairPricePercent, 0);
}
