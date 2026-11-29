import type { TowerState, Unit } from '@tower-magnate/shared';
import { STEPS_PER_DAY } from './clock';
import { emitNews } from './news';
import type { ScheduledHook } from './scheduler';
import { isHotelRoomType } from './units';

/** Below this share of rentable units taken, the report suggests lower prices. */
export const REPORT_VACANCY_PERCENT = 50;
/** The vacancy tip needs at least this many rentable units to mean anything. */
export const REPORT_VACANCY_MIN_UNITS = 4;

export interface MorningReport {
  /** Yesterday's income plus expenses (expenses are negative). */
  net: number;
  /** Rentable units taken, from 0 to 100; null when the tower has none. */
  occupancyPercent: number | null;
  rentableUnits: number;
  poorUnits: number;
}

function isRentable(unit: Unit): boolean {
  return (
    unit.type === 'office' ||
    unit.type === 'condo' ||
    unit.type === 'retail-shop' ||
    isHotelRoomType(unit.type)
  );
}

/** A hotel room counts as taken when a party checked in during the last day. */
function isTaken(unit: Unit, step: number): boolean {
  if (unit.hotel !== null) {
    return unit.hotel.checkInStep !== null && unit.hotel.checkInStep > step - STEPS_PER_DAY;
  }
  return unit.lease !== null || unit.sale !== null;
}

export function morningReport(state: TowerState): MorningReport {
  const yesterday = state.ledger.yesterday ?? { income: 0, expense: 0 };
  let rentableUnits = 0;
  let taken = 0;
  let poorUnits = 0;
  for (const unit of Object.values(state.units)) {
    if (!isRentable(unit)) continue;
    rentableUnits += 1;
    if (isTaken(unit, state.step)) taken += 1;
    if (unit.evaluation === 'poor') poorUnits += 1;
  }
  return {
    net: yesterday.income + yesterday.expense,
    occupancyPercent: rentableUnits === 0 ? null : Math.round((taken / rentableUnits) * 100),
    rentableUnits,
    poorUnits,
  };
}

/**
 * Every day at 07:00 a notice sums up yesterday, followed by at most one tip: units graded poor
 * first, then many empty units, then a day that lost money.
 */
export const morningReportHook: ScheduledHook = {
  name: 'morning-report',
  schedule: { every: 'day', hour: 7, minute: 0 },
  run(context) {
    const { state } = context;
    if (state.ledger.yesterday === undefined) return;
    const report = morningReport(state);
    context.events.push(
      ...emitNews(state, 'news.morningReport', {
        params: { amount: report.net, n: report.occupancyPercent ?? 0 },
      }),
    );
    if (report.poorUnits > 0) {
      context.events.push(
        ...emitNews(state, 'news.reportPoorUnits', { params: { n: report.poorUnits } }),
      );
    } else if (
      report.occupancyPercent !== null &&
      report.rentableUnits >= REPORT_VACANCY_MIN_UNITS &&
      report.occupancyPercent < REPORT_VACANCY_PERCENT
    ) {
      context.events.push(...emitNews(state, 'news.reportVacant'));
    } else if (report.net < 0) {
      context.events.push(...emitNews(state, 'news.reportLoss'));
    }
  },
};
