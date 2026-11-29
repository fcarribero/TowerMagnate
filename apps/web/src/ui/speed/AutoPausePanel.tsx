import { t } from '../strings';
import { AUTO_PAUSE_LABELS, AUTO_PAUSE_TRIGGERS, type AutoPauseSettings } from './autoPause';

export interface AutoPausePanelProps {
  settings: AutoPauseSettings;
  onChange: (next: AutoPauseSettings) => void;
}

/** The entries under "Pausa automática" in the game menu: one checkbox per event. */
export function AutoPausePanel({ settings, onChange }: AutoPausePanelProps) {
  return (
    <>
      <p class="game-menu-note">{t('ui.autoPause.note')}</p>
      {AUTO_PAUSE_TRIGGERS.map((trigger) => (
        <label key={trigger} class="game-menu-volume game-menu-check">
          <input
            type="checkbox"
            checked={settings[trigger]}
            onChange={(event) =>
              onChange({
                ...settings,
                [trigger]: (event.currentTarget as HTMLInputElement).checked,
              })
            }
          />
          {t(AUTO_PAUSE_LABELS[trigger])}
        </label>
      ))}
    </>
  );
}
