import { DATA_CENTER_DAILY_INCOME } from '@tower-magnate/shared';
import { creditMoney, pushUnitMoney } from './money';
import type { ScheduledHook } from './scheduler';
import { unitNumber } from './units';

/**
 * Every day at 00:00 each data center earns its daily income for the day that ended. A data
 * center needs nobody to come in, so it pays even in a tower with poor transport; its weekly
 * upkeep is high to match.
 */
export const dataCenterHook: ScheduledHook = {
  name: 'data-centers',
  schedule: { every: 'day', hour: 0, minute: 0 },
  run(context) {
    const { state } = context;
    const centers = Object.values(state.units)
      .filter((unit) => unit.type === 'data-center')
      .sort((a, b) => unitNumber(a.id) - unitNumber(b.id));
    for (const unit of centers) {
      const paid = creditMoney(state, 'venues', DATA_CENTER_DAILY_INCOME);
      pushUnitMoney(context, unit.id, paid, 'dailyPayout');
    }
  },
};
