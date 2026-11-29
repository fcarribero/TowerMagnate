import { STEPS_PER_HOUR } from '@tower-magnate/engine/calendar';
import type { ContractView } from '@tower-magnate/shared';
import { formatMoney } from '../money';
import { t, type StringKey } from '../strings';

export const STEPS_PER_DAY = 24 * STEPS_PER_HOUR;

export interface ContractLine {
  /** What the contract asks for, filled in. */
  goal: string;
  /** Where the tower stands now, capped at the target. */
  current: number;
  target: number;
  reward: string;
  /** Whole game days left, at least 1 while the contract is open. */
  daysLeft: number;
}

function goalText(contract: ContractView): string {
  const target = contract.target;
  switch (contract.kind) {
    case 'units':
      return t('window.goals.contract.units', {
        name: t(`unit.${contract.unitType ?? 'office'}` as StringKey),
        target,
      });
    case 'goodGrades':
      return t('window.goals.contract.goodGrades', { target });
    case 'population':
      return t('window.goals.contract.population', { target });
    case 'guests':
      return t('window.goals.contract.guests', { target });
  }
}

export function contractLine(contract: ContractView, step: number): ContractLine {
  return {
    goal: goalText(contract),
    current: Math.min(contract.current, contract.target),
    target: contract.target,
    reward: formatMoney(contract.reward),
    daysLeft: Math.max(1, Math.ceil((contract.deadlineStep - step) / STEPS_PER_DAY)),
  };
}
