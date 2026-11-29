/** Finance categories, economy spec table 9.1, in the order the finance window lists them. */
export const LEDGER_CATEGORIES = [
  'rent',
  'hotel',
  'condoSales',
  'venues',
  'events',
  'construction',
  'upkeep',
  'condoBuybacks',
  'films',
  'parking',
] as const;

export type LedgerCategory = (typeof LEDGER_CATEGORIES)[number];

/** Whole dollars. `income` sums the positive entries, `expense` the negative ones (zero or less). */
export interface CategoryTotals {
  income: number;
  expense: number;
}

export type WeekTotals = Record<LedgerCategory, CategoryTotals>;

export interface Ledger {
  currentWeek: WeekTotals;
  previousWeek: WeekTotals;
  /** Every category together since the last 00:00; missing in saves made before it existed. */
  today?: CategoryTotals;
  /** `today` as it stood at the last 00:00; missing until the first day ends. */
  yesterday?: CategoryTotals;
}

/** One unit's share of the ledger: only the categories it has moved money in. */
export interface UnitLedger {
  currentWeek: Partial<WeekTotals>;
  previousWeek: Partial<WeekTotals>;
}

export function isLedgerCategory(value: unknown): value is LedgerCategory {
  return (LEDGER_CATEGORIES as readonly unknown[]).includes(value);
}
