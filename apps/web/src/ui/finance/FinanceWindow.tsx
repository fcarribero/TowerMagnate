import { dateOfStep } from '@tower-magnate/engine/calendar';
import { LOAN_INTEREST_PERCENT, LOAN_STEP, loanInterestOf } from '@tower-magnate/shared';
import { useEffect, useState } from 'preact/hooks';
import type { CommandClient } from '../../net/commandClient';
import { Button } from '../kit/Button';
import { Tabs } from '../kit/Tabs';
import type { ClientStore } from '../../model/clientStore';
import type { GameState } from '../../model/gameState';
import { useStoreSelect } from '../../model/useStoreSelect';
import { Window } from '../kit/Window';
import { useWindowManager } from '../kit/WindowLayer';
import { formatMoney } from '../money';
import { t, type StringKey } from '../strings';
import { MAP_WINDOW_ID } from '../windowIds';
import { FinanceWeeksTable } from './FinanceWeeksTable';
import { financeTable } from './financeTable';
import './financeWindow.css';

export const FINANCE_WINDOW_ID = 'finance';

const selectFinance = (state: GameState) => ({
  money: state.money,
  finances: state.finances,
  loan: state.progress.loan,
});

export interface FinanceWindowProps {
  store: ClientStore;
  /** Sends the loan commands; without it the loan buttons are not shown. */
  commands?: CommandClient;
  onClose: () => void;
}

interface LoanSectionProps {
  money: number;
  owed: number;
  limit: number;
  commands: CommandClient;
}

/** What the tower owes the bank, the next interest, and buttons to borrow or pay back one step. */
function LoanSection({ money, owed, limit, commands }: LoanSectionProps) {
  const repay = Math.min(LOAN_STEP, owed);
  return (
    <div class="finance-window__loan">
      <p class="finance-window__loan-title">{t('window.finance.loan')}</p>
      <p>{t('window.finance.loanOwed', { owed: formatMoney(owed), limit: formatMoney(limit) })}</p>
      {owed > 0 && (
        <p>
          {t('window.finance.loanInterest', {
            amount: formatMoney(loanInterestOf(owed)),
            percent: LOAN_INTEREST_PERCENT,
          })}
        </p>
      )}
      <div class="finance-window__loan-buttons">
        <Button
          disabled={owed + LOAN_STEP > limit}
          onClick={() => void commands.takeLoan(LOAN_STEP)}
        >
          {t('window.finance.loanTake', { amount: formatMoney(LOAN_STEP) })}
        </Button>
        <Button
          disabled={repay === 0 || money < repay}
          onClick={() => void commands.repayLoan(repay)}
        >
          {t('window.finance.loanRepay', { amount: formatMoney(repay || LOAN_STEP) })}
        </Button>
      </div>
    </div>
  );
}

export function FinanceWindow({ store, commands, onClose }: FinanceWindowProps) {
  const manager = useWindowManager();
  const selected = useStoreSelect(store, selectFinance);
  const [tab, setTab] = useState('weeks');
  useEffect(() => {
    manager.open({ id: FINANCE_WINDOW_ID, corner: 'topRight', belowId: MAP_WINDOW_ID });
    return () => manager.close(FINANCE_WINDOW_ID);
  }, []);
  if (selected === null) {
    return null;
  }
  const table = financeTable(selected.finances);
  const week = dateOfStep(selected.finances.thisWeek.weekStartStep);
  return (
    <Window
      id={FINANCE_WINDOW_ID}
      title={t('window.finance.title')}
      width={280}
      tone="green"
      onClose={onClose}
    >
      <div class="finance-window">
        <p class="finance-window__week">
          {t('window.finance.weekOf', {
            day: week.day,
            month: t(`calendar.month.${week.month}` as StringKey),
          })}
        </p>
        <p
          class={
            selected.money < 0 ? 'finance-window__balance is-negative' : 'finance-window__balance'
          }
        >
          <span>{t('window.finance.balance')}</span>
          <span class="finance-window__balance-amount">{formatMoney(selected.money)}</span>
        </p>
        {commands === undefined || selected.loan === undefined ? (
          <FinanceWeeksTable table={table} />
        ) : (
          <Tabs
            id="finance-tabs"
            label={t('window.finance.title')}
            selectedId={tab}
            onSelect={setTab}
            tabs={[
              {
                id: 'weeks',
                label: t('window.finance.weeksTab'),
                content: <FinanceWeeksTable table={table} />,
              },
              {
                id: 'loan',
                label: t('window.finance.loanTab'),
                content: (
                  <LoanSection
                    money={selected.money}
                    owed={selected.loan.owed}
                    limit={selected.loan.limit}
                    commands={commands}
                  />
                ),
              },
            ]}
          />
        )}
      </div>
    </Window>
  );
}
