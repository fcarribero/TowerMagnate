import type { ClientEvent } from '@tower-magnate/shared';
import type { StringKey } from '../strings';

/** Events that can pause a tower running faster than x1. */
export const AUTO_PAUSE_TRIGGERS = ['bomb', 'fire', 'vip'] as const;
export type AutoPauseTrigger = (typeof AUTO_PAUSE_TRIGGERS)[number];

export type AutoPauseSettings = Record<AutoPauseTrigger, boolean>;

export const AUTO_PAUSE_LABELS: Record<AutoPauseTrigger, StringKey> = {
  bomb: 'ui.autoPause.bomb',
  fire: 'ui.autoPause.fire',
  vip: 'ui.autoPause.vip',
};

const DEFAULTS: AutoPauseSettings = { bomb: true, fire: true, vip: true };
const STORAGE_KEY = 'tm.autoPause';

/** News keys that pause, by trigger. */
const NEWS_TRIGGERS: Record<string, AutoPauseTrigger> = {
  'news.vipArrives': 'vip',
};

/** The trigger an event stands for, or null when it never pauses the tower. */
export function autoPauseTriggerOf(event: ClientEvent): AutoPauseTrigger | null {
  if (event.type === 'decisionOpened') {
    return event.kind === 'bomb' || event.kind === 'fire' ? event.kind : null;
  }
  if (event.type === 'news') {
    return NEWS_TRIGGERS[event.key] ?? null;
  }
  return null;
}

/** Whether the event should pause a tower that runs at `speed` and is not paused yet. */
export function shouldAutoPause(
  event: ClientEvent,
  settings: AutoPauseSettings,
  speed: number,
  paused: boolean,
): boolean {
  if (paused || speed <= 1) {
    return false;
  }
  const trigger = autoPauseTriggerOf(event);
  return trigger !== null && settings[trigger];
}

export function loadAutoPause(): AutoPauseSettings {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (raw === null) {
      return { ...DEFAULTS };
    }
    const parsed = JSON.parse(raw) as Partial<Record<string, unknown>>;
    const settings = { ...DEFAULTS };
    for (const trigger of AUTO_PAUSE_TRIGGERS) {
      if (typeof parsed[trigger] === 'boolean') {
        settings[trigger] = parsed[trigger];
      }
    }
    return settings;
  } catch {
    return { ...DEFAULTS };
  }
}

export function saveAutoPause(settings: AutoPauseSettings): void {
  try {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(settings));
  } catch {
    // The settings just are not remembered.
  }
}
