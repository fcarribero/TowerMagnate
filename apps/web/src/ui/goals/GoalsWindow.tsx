import { AWARD_IDS, type ContractView, type ProgressView } from '@tower-magnate/shared';
import { useEffect } from 'preact/hooks';
import type { ClientStore } from '../../model/clientStore';
import type { GameState } from '../../model/gameState';
import { useStoreSelect } from '../../model/useStoreSelect';
import { Window } from '../kit/Window';
import { useWindowManager } from '../kit/WindowLayer';
import { t, type StringKey } from '../strings';
import { contractLine, STEPS_PER_DAY } from './goalsModel';
import './goalsWindow.css';

export const GOALS_WINDOW_ID = 'goals';

interface GoalsValues {
  /** The start of the game day, so the days left change once a day and not every step. */
  dayStart: number;
  contracts: readonly ContractView[];
  contractsDone: number;
  lastAwards: ProgressView['lastAwards'];
  awardsWon: number;
  requests: NonNullable<ProgressView['requests']>;
  requestsDone: number;
  story: ProgressView['story'];
  storiesDone: number;
}

const NO_CONTRACTS: readonly ContractView[] = [];
const NO_REQUESTS: NonNullable<ProgressView['requests']> = [];

const selectGoals = (state: GameState): GoalsValues => ({
  dayStart: Math.floor(state.step / STEPS_PER_DAY) * STEPS_PER_DAY,
  contracts: state.progress.contracts ?? NO_CONTRACTS,
  contractsDone: state.progress.contractsDone ?? 0,
  lastAwards: state.progress.lastAwards,
  awardsWon: state.progress.awardsWon ?? 0,
  requests: state.progress.requests ?? NO_REQUESTS,
  requestsDone: state.progress.requestsDone ?? 0,
  story: state.progress.story,
  storiesDone: state.progress.storiesDone ?? 0,
});

function lastAwardsText(last: NonNullable<ProgressView['lastAwards']>): string {
  const month = t(`calendar.month.${last.month}` as StringKey);
  if (last.won.length === 0) return t('window.goals.lastAwardsNone', { month });
  const list = last.won.map((id) => t(`window.goals.award.short.${id}` as StringKey)).join(', ');
  return t('window.goals.lastAwards', { month, list });
}

export interface GoalsWindowProps {
  store: ClientStore;
  onClose: () => void;
}

/** "Objetivos": the city contracts open now, with progress, reward and days left. */
export function GoalsWindow({ store, onClose }: GoalsWindowProps) {
  const manager = useWindowManager();
  const values = useStoreSelect(store, selectGoals);
  useEffect(() => {
    manager.open({ id: GOALS_WINDOW_ID, corner: 'topLeft' });
    return () => manager.close(GOALS_WINDOW_ID);
  }, []);
  if (values === null) {
    return null;
  }
  return (
    <Window id={GOALS_WINDOW_ID} title={t('window.goals.title')} width={260} onClose={onClose}>
      <div class="goals-window">
        <p class="goals-window__heading">{t('window.goals.contracts')}</p>
        {values.contracts.length === 0 ? (
          <p>{t('window.goals.noContracts')}</p>
        ) : (
          <ul class="goals-window__list">
            {values.contracts.map((contract) => {
              const line = contractLine(contract, values.dayStart);
              return (
                <li key={contract.id} class="goals-window__contract">
                  <span class="goals-window__goal">{line.goal}</span>
                  <span
                    class="goals-window__bar"
                    role="progressbar"
                    aria-valuemin={0}
                    aria-valuemax={line.target}
                    aria-valuenow={line.current}
                  >
                    <span
                      class="goals-window__fill"
                      style={{ width: `${(line.current / Math.max(1, line.target)) * 100}%` }}
                    />
                  </span>
                  <span class="goals-window__meta">
                    {t('window.goals.progress', { current: line.current, target: line.target })}
                    {' · '}
                    {t('window.goals.reward', { amount: line.reward })}
                    {' · '}
                    {line.daysLeft === 1
                      ? t('window.goals.dayLeft')
                      : t('window.goals.daysLeft', { n: line.daysLeft })}
                  </span>
                </li>
              );
            })}
          </ul>
        )}
        <p class="goals-window__done">{t('window.goals.done', { n: values.contractsDone })}</p>
        <p class="goals-window__heading goals-window__section">{t('window.goals.requests')}</p>
        <p>{t('window.goals.requestsHow')}</p>
        {values.requests.length === 0 ? (
          <p>{t('window.goals.noRequests')}</p>
        ) : (
          <ul class="goals-window__awards">
            {values.requests.map((request) => {
              const daysLeft = Math.max(
                1,
                Math.ceil((request.deadlineStep - values.dayStart) / STEPS_PER_DAY),
              );
              return (
                <li key={request.id}>
                  {t('window.goals.request', { name: t(`unit.${request.wants}` as StringKey) })}
                  {' · '}
                  {daysLeft === 1
                    ? t('window.goals.dayLeft')
                    : t('window.goals.daysLeft', { n: daysLeft })}
                </li>
              );
            })}
          </ul>
        )}
        <p>{t('window.goals.requestsDone', { n: values.requestsDone })}</p>
        <p class="goals-window__heading goals-window__section">{t('window.goals.visits')}</p>
        {values.story === undefined ? (
          <p>{t('window.goals.noVisit')}</p>
        ) : (
          <p>
            {t(`window.goals.visit.${values.story.kind}` as StringKey)}{' '}
            {t(values.story.pleased ? 'window.goals.visitPleased' : 'window.goals.visitDispleased')}{' '}
            {(() => {
              const left = Math.max(
                1,
                Math.ceil((values.story.endStep - values.dayStart) / STEPS_PER_DAY),
              );
              return left === 1
                ? t('window.goals.dayLeft')
                : t('window.goals.daysLeft', { n: left });
            })()}
          </p>
        )}
        <p>{t('window.goals.visitsDone', { n: values.storiesDone })}</p>
        <p class="goals-window__heading goals-window__section">{t('window.goals.awards')}</p>
        <p>{t('window.goals.awardsHow')}</p>
        <ul class="goals-window__awards">
          {AWARD_IDS.map((id) => (
            <li key={id}>{t(`window.goals.award.${id}` as StringKey)}</li>
          ))}
        </ul>
        {values.lastAwards !== undefined && <p>{lastAwardsText(values.lastAwards)}</p>}
        <p>{t('window.goals.awardsWon', { n: values.awardsWon })}</p>
      </div>
    </Window>
  );
}
