import {
  reputationLevelOf,
  type MilestoneView,
  type ReputationView,
  type StarRating,
  type StarRequirementView,
} from '@tower-magnate/shared';
import { useEffect } from 'preact/hooks';
import type { ClientStore } from '../../model/clientStore';
import type { GameState } from '../../model/gameState';
import { useStoreSelect } from '../../model/useStoreSelect';
import { Window } from '../kit/Window';
import { useWindowManager } from '../kit/WindowLayer';
import { formatCount } from '../status/statusFormat';
import { t, type StringKey } from '../strings';
import { milestoneLines, nextStarChecklist, populationProgress, starsView } from './starsModel';
import './starsWindow.css';

export const STARS_WINDOW_ID = 'stars';

interface StarsValues {
  stars: StarRating;
  population: number;
  requirements: readonly StarRequirementView[];
  milestones: readonly MilestoneView[];
  reputation: readonly ReputationView[] | undefined;
}

const selectStars = (state: GameState): StarsValues => ({
  stars: state.stars,
  population: state.population,
  requirements: state.starRequirements,
  milestones: state.progress.milestones,
  reputation: state.progress.reputation,
});

export interface StarsWindowProps {
  store: ClientStore;
  onClose: () => void;
}

export function StarsWindow({ store, onClose }: StarsWindowProps) {
  const manager = useWindowManager();
  const values = useStoreSelect(store, selectStars);
  useEffect(() => {
    manager.open({ id: STARS_WINDOW_ID, corner: 'topLeft' });
    return () => manager.close(STARS_WINDOW_ID);
  }, []);
  if (values === null) {
    return null;
  }
  const view = starsView(values.stars);
  const { next } = view;
  return (
    <Window id={STARS_WINDOW_ID} title={t('window.stars.title')} width={220} onClose={onClose}>
      <div class="stars-window">
        <p>{t(view.currentLabel, { n: values.stars })}</p>
        {next === null ? (
          <p>{t('window.stars.max')}</p>
        ) : (
          <>
            <p>{t(next.titleLabel, { n: next.rank ?? '' })}</p>
            <div
              class="stars-window__bar"
              role="progressbar"
              aria-valuemin={0}
              aria-valuemax={next.targetPopulation}
              aria-valuenow={Math.min(values.population, next.targetPopulation)}
            >
              <div
                class="stars-window__fill"
                style={{
                  width: `${populationProgress(values.population, next.targetPopulation) * 100}%`,
                }}
              />
            </div>
            <p class="stars-window__population">
              {t('window.stars.population', {
                n: formatCount(values.population),
                target: formatCount(next.targetPopulation),
              })}
            </p>
            <ul class="stars-window__checklist">
              {nextStarChecklist(values.stars, values.population, values.requirements, formatCount)
                // The bar above already shows the population.
                .slice(1)
                .map((item) => (
                  <li key={item.label} class={item.met ? 'is-met' : ''}>
                    <span class="stars-window__mark" aria-hidden="true">
                      {item.met ? '✓' : '✗'}
                    </span>
                    {t(item.label, item.params)}
                  </li>
                ))}
            </ul>
          </>
        )}
        {values.reputation !== undefined && values.reputation.length > 0 && (
          <>
            <p class="stars-window__heading">{t('window.stars.reputation')}</p>
            <ul class="stars-window__milestones">
              {values.reputation.map(({ segment, value }) => (
                <li key={segment} class="stars-window__reputation">
                  <span>{t(`window.stars.reputation.segment.${segment}` as StringKey)}</span>
                  <span class="stars-window__bar stars-window__bar--small" aria-hidden="true">
                    <span class="stars-window__fill" style={{ width: `${value}%` }} />
                  </span>
                  <span>
                    {t(`window.stars.reputation.level.${reputationLevelOf(value)}` as StringKey)}
                  </span>
                </li>
              ))}
            </ul>
          </>
        )}
        {values.milestones.length > 0 && (
          <>
            <p class="stars-window__heading">{t('window.stars.milestones')}</p>
            <ul class="stars-window__milestones">
              {milestoneLines(values.milestones).map((line) => (
                <li key={String(line.params.name)}>{t(line.label, line.params)}</li>
              ))}
            </ul>
          </>
        )}
      </div>
    </Window>
  );
}
