import { clampVolume, type SettingsStore } from './soundSettings';

export interface MusicSettings {
  /** 0 to 100, separate from the effects volume. */
  volume: number;
  /** False after the player pressed stop, so the next visit starts silent too. */
  playing: boolean;
}

export const MUSIC_SETTINGS_KEY = 'tm.music';

export const DEFAULT_MUSIC_SETTINGS: MusicSettings = { volume: 40, playing: true };

export function parseMusicSettings(raw: string | null): MusicSettings {
  if (raw === null) {
    return { ...DEFAULT_MUSIC_SETTINGS };
  }
  let data: unknown;
  try {
    data = JSON.parse(raw);
  } catch {
    return { ...DEFAULT_MUSIC_SETTINGS };
  }
  if (typeof data !== 'object' || data === null) {
    return { ...DEFAULT_MUSIC_SETTINGS };
  }
  const { volume, playing } = data as Partial<Record<keyof MusicSettings, unknown>>;
  return {
    volume:
      typeof volume === 'number' && Number.isFinite(volume)
        ? clampVolume(volume)
        : DEFAULT_MUSIC_SETTINGS.volume,
    playing: typeof playing === 'boolean' ? playing : DEFAULT_MUSIC_SETTINGS.playing,
  };
}

/** The element volume: the music slider, silenced by the sound off switch. */
export function musicGain(settings: MusicSettings, muted: boolean): number {
  return muted ? 0 : clampVolume(settings.volume) / 100;
}

export function browserMusicStore(
  getStorage: () => Storage = () => window.localStorage,
): SettingsStore {
  return {
    read: () => {
      try {
        return getStorage().getItem(MUSIC_SETTINGS_KEY);
      } catch {
        return null;
      }
    },
    write: (value) => {
      try {
        getStorage().setItem(MUSIC_SETTINGS_KEY, value);
      } catch {
        // Keep the setting for this session only.
      }
    },
  };
}
