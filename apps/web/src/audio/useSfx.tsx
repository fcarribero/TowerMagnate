import { createContext, type ComponentChildren } from 'preact';
import { useContext, useEffect, useMemo, useState } from 'preact/hooks';
import { musicBaseUrl, musicManifestUrl, parseMusicManifest } from './musicManifest';
import { MusicPlayer, type MusicState } from './musicPlayer';
import {
  browserMusicStore,
  musicGain,
  parseMusicSettings,
  type MusicSettings,
} from './musicSettings';
import {
  chooseSfxFormat,
  parseSfxManifest,
  sfxBaseUrl,
  sfxManifestUrl,
  type SfxFormat,
} from './sfxManifest';
import { SfxPlayer, unlockOnFirstGesture, type SfxHandle } from './sfxPlayer';
import {
  DEFAULT_SOUND_SETTINGS,
  browserSettingsStore,
  clampVolume,
  loadSoundSettings,
  masterGain,
  saveSoundSettings,
  type SettingsStore,
  type SoundSettings,
} from './soundSettings';
import { SfxCues } from './sfxCues';
import { SfxDirector, type SfxTrigger } from './sfxTriggers';

export interface Sfx {
  playSfx(id: string): SfxHandle;
  playTrigger(trigger: SfxTrigger): void;
  director: SfxDirector;
}

export function createSfx(player: SfxPlayer): Sfx {
  const cues = new SfxCues(player);
  return {
    playSfx: (id) => player.playSfx(id),
    playTrigger: (trigger) => cues.play(trigger),
    director: new SfxDirector({
      play: (trigger) => cues.play(trigger),
      startLoop: (trigger) => cues.startLoop(trigger),
      stopLoop: (trigger) => cues.stopLoop(trigger),
    }),
  };
}

function browserFormat(): SfxFormat {
  const probe = document.createElement('audio');
  return chooseSfxFormat((mime) => probe.canPlayType(mime));
}

async function loadManifest(player: SfxPlayer): Promise<void> {
  const response = await fetch(sfxManifestUrl());
  if (!response.ok) {
    throw new Error(`Sound manifest answered ${response.status}`);
  }
  await player.setManifest(parseSfxManifest(await response.json()));
}

const SILENT_SFX = createSfx(new SfxPlayer({ baseUrl: '', format: 'mp3' }));

const SfxContext = createContext<Sfx>(SILENT_SFX);

export function useSfx(): Sfx {
  return useContext(SfxContext);
}

export interface SoundSettingsControl {
  settings: SoundSettings;
  setMuted(muted: boolean): void;
  setVolume(volume: number): void;
}

const SoundSettingsContext = createContext<SoundSettingsControl>({
  settings: DEFAULT_SOUND_SETTINGS,
  setMuted: () => {},
  setVolume: () => {},
});

export function useSoundSettings(): SoundSettingsControl {
  return useContext(SoundSettingsContext);
}

function useStoredSoundSettings(player: SfxPlayer, store: SettingsStore): SoundSettingsControl {
  const [settings, setSettings] = useState(() => loadSoundSettings(store));

  useEffect(() => {
    player.setMasterGain(masterGain(settings));
  }, [player, settings]);

  return useMemo(() => {
    const update = (next: SoundSettings): void => {
      saveSoundSettings(store, next);
      setSettings(next);
    };
    return {
      settings,
      setMuted: (muted) => update({ ...settings, muted }),
      setVolume: (volume) => update({ ...settings, volume: clampVolume(volume) }),
    };
  }, [settings, store]);
}

export interface MusicControl {
  state: MusicState;
  /** 0 to 100. */
  volume: number;
  setVolume(volume: number): void;
  play(): void;
  stop(): void;
  next(): void;
  previous(): void;
  analyser(): AnalyserNode | null;
}

const SILENT_MUSIC = new MusicPlayer({ baseUrl: '' });

const MusicContext = createContext<MusicControl>({
  state: SILENT_MUSIC.state,
  volume: 0,
  setVolume: () => {},
  play: () => {},
  stop: () => {},
  next: () => {},
  previous: () => {},
  analyser: () => null,
});

export function useMusic(): MusicControl {
  return useContext(MusicContext);
}

async function loadMusic(player: MusicPlayer): Promise<void> {
  const response = await fetch(musicManifestUrl());
  if (!response.ok) {
    throw new Error(`Music manifest answered ${response.status}`);
  }
  player.setTracks(parseMusicManifest(await response.json()));
}

function useMusicControl(
  player: MusicPlayer,
  store: SettingsStore,
  muted: boolean,
): { control: MusicControl; settings: MusicSettings } {
  const [settings, setSettings] = useState(() => parseMusicSettings(store.read()));
  const [state, setState] = useState(() => player.state);
  useEffect(() => {
    setState(player.state);
    return player.subscribe(() => setState(player.state));
  }, [player]);

  useEffect(() => {
    player.setGain(musicGain(settings, muted));
  }, [player, settings, muted]);

  const control = useMemo(() => {
    const update = (next: MusicSettings): void => {
      store.write(JSON.stringify(next));
      setSettings(next);
    };
    return {
      state,
      volume: settings.volume,
      setVolume: (volume: number) => update({ ...settings, volume: clampVolume(volume) }),
      play: () => {
        player.play();
        update({ ...settings, playing: true });
      },
      stop: () => {
        player.stop();
        update({ ...settings, playing: false });
      },
      next: () => player.next(),
      previous: () => player.previous(),
      analyser: () => player.analyser(),
    };
  }, [player, settings, state, store]);
  return { control, settings };
}

interface SfxProviderProps {
  children: ComponentChildren;
  player?: SfxPlayer;
  settingsStore?: SettingsStore;
  musicPlayer?: MusicPlayer;
  musicStore?: SettingsStore;
}

/** Owns the page's sound player: loads the manifest and unlocks on the first gesture. */
export function SfxProvider({
  children,
  player: givenPlayer,
  settingsStore: givenStore,
  musicPlayer: givenMusicPlayer,
  musicStore: givenMusicStore,
}: SfxProviderProps) {
  const player = useMemo(
    () => givenPlayer ?? new SfxPlayer({ baseUrl: sfxBaseUrl(), format: browserFormat() }),
    [givenPlayer],
  );
  const sfx = useMemo(() => createSfx(player), [player]);
  const store = useMemo(() => givenStore ?? browserSettingsStore(), [givenStore]);
  const soundSettings = useStoredSoundSettings(player, store);
  const music = useMemo(
    () => givenMusicPlayer ?? new MusicPlayer({ baseUrl: musicBaseUrl() }),
    [givenMusicPlayer],
  );
  const musicStore = useMemo(() => givenMusicStore ?? browserMusicStore(), [givenMusicStore]);
  const { control: musicControl, settings: musicSettings } = useMusicControl(
    music,
    musicStore,
    soundSettings.settings.muted,
  );
  // Read once: the first gesture starts the music only if the player left it on last time.
  const [musicWasOn] = useState(musicSettings.playing);

  useEffect(() => {
    if (!player.ready) {
      loadManifest(player).catch((error: unknown) => {
        console.warn('Sound effects are off: could not load the manifest', error);
      });
    }
    if (music.state.count === 0) {
      loadMusic(music)
        .then(() => {
          // Browsers that allow autoplay start right away; the others wait for the gesture below.
          if (musicWasOn) {
            music.play();
          }
        })
        .catch((error: unknown) => {
          console.warn('Music is off: could not load the manifest', error);
        });
    }
    return unlockOnFirstGesture(window, () => {
      player.unlock().catch((error: unknown) => {
        console.warn('Could not start audio', error);
      });
      if (musicWasOn) {
        music.play();
      }
    });
  }, [player, music, musicWasOn]);

  return (
    <SfxContext.Provider value={sfx}>
      <SoundSettingsContext.Provider value={soundSettings}>
        <MusicContext.Provider value={musicControl}>{children}</MusicContext.Provider>
      </SoundSettingsContext.Provider>
    </SfxContext.Provider>
  );
}
