import { useEffect, useRef, useState } from 'preact/hooks';
import type { GameConnection } from '../../net/gameConnection';
import type { MenuItem } from '../menu/GameMenu';
import { t } from '../strings';
import { loadAutoPause, saveAutoPause, shouldAutoPause, type AutoPauseSettings } from './autoPause';
import { AutoPausePanel } from './AutoPausePanel';
import type { GameSpeed } from './useGameSpeed';

/**
 * Pauses the tower when a chosen event happens while it runs faster than x1, so a player who
 * skips ahead does not miss a decision. Returns the game menu entry with the choices.
 */
export function useAutoPause(connection: GameConnection, speed: GameSpeed): MenuItem {
  const [settings, setSettings] = useState<AutoPauseSettings>(loadAutoPause);
  const current = useRef({ settings, speed: speed.speed, paused: speed.paused });
  current.current = { settings, speed: speed.speed, paused: speed.paused };
  const setPaused = useRef(speed.setPaused);
  setPaused.current = speed.setPaused;

  useEffect(
    () =>
      connection.onMessage((message) => {
        if (message.t !== 'events') {
          return;
        }
        const now = current.current;
        if (
          message.p.events.some((event) =>
            shouldAutoPause(event, now.settings, now.speed, now.paused),
          )
        ) {
          setPaused.current(true);
        }
      }),
    [connection],
  );

  const change = (next: AutoPauseSettings): void => {
    saveAutoPause(next);
    setSettings(next);
  };
  return {
    id: 'autoPause',
    label: t('ui.autoPause.title'),
    onSelect: () => undefined,
    children: <AutoPausePanel settings={settings} onChange={change} />,
  };
}
