import {
  HELIPAD_DAILY_REPUTATION,
  VIEWPOINT_MAX_DAILY,
  VIEWPOINT_PER_PERSON,
  type TowerState,
} from '@tower-magnate/shared';
import { creditMoney, pushUnitMoney } from './money';
import { populationOf } from './population';
import { addReputation } from './reputation';
import type { ScheduledHook } from './scheduler';
import { unitNumber } from './units';

function unitsOf(state: TowerState, type: 'viewpoint' | 'helipad') {
  return Object.values(state.units)
    .filter((unit) => unit.type === type)
    .sort((a, b) => unitNumber(a.id) - unitNumber(b.id));
}

/** What a viewpoint earns in a day for a tower of `population`. */
export function viewpointIncome(population: number): number {
  return Math.min(VIEWPOINT_MAX_DAILY, population * VIEWPOINT_PER_PERSON);
}

/**
 * At 20:00 each viewpoint earns from the day's visitors, more with a larger population. A helipad
 * brings guests and executives by air: every day it adds hotel and business reputation.
 */
export const rooftopHook: ScheduledHook = {
  name: 'rooftop',
  schedule: { every: 'day', hour: 20, minute: 0 },
  run(context) {
    const { state } = context;
    const viewpoints = unitsOf(state, 'viewpoint');
    if (viewpoints.length > 0) {
      const income = viewpointIncome(populationOf(state).total);
      for (const unit of viewpoints) {
        const paid = income > 0 ? creditMoney(state, 'venues', income) : 0;
        pushUnitMoney(context, unit.id, paid, 'dailyPayout');
      }
    }
    if (unitsOf(state, 'helipad').length > 0) {
      addReputation(state, 'hotel', HELIPAD_DAILY_REPUTATION);
      addReputation(state, 'business', HELIPAD_DAILY_REPUTATION);
    }
  },
};
