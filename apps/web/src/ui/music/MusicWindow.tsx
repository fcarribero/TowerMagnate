import { useEffect } from 'preact/hooks';
import { useMusic } from '../../audio/useSfx';
import { Window, useWindowManager } from '../kit';
import { t } from '../strings';
import { MUSIC_WINDOW_ID } from '../windowIds';
import './music.css';

export function formatTime(seconds: number): string {
  const whole = Math.max(0, Math.floor(seconds));
  const minutes = Math.floor(whole / 60);
  return `${String(minutes).padStart(2, '0')}:${String(whole % 60).padStart(2, '0')}`;
}

interface MusicWindowProps {
  onClose: () => void;
}

/** A small tape deck: the current track on a green display, four buttons and the music volume. */
export function MusicWindow({ onClose }: MusicWindowProps) {
  const manager = useWindowManager();
  useEffect(() => {
    manager.open({ id: MUSIC_WINDOW_ID, corner: 'topRight' });
    return () => manager.close(MUSIC_WINDOW_ID);
  }, []);
  return (
    <Window id={MUSIC_WINDOW_ID} title={t('window.music.title')} width={300} onClose={onClose}>
      <MusicDeck />
    </Window>
  );
}

export function MusicDeck() {
  const music = useMusic();
  const { state } = music;
  const hasTracks = state.count > 0;
  const title = state.track?.title ?? t('window.music.noTracks');
  const number = hasTracks ? String(state.number).padStart(2, '0') : '--';
  const total = state.track === null ? 0 : state.track.durationSeconds;

  return (
    <div class="music-deck">
      <div class="music-deck__display" aria-live="polite">
        <div class="music-deck__top">
          <span class="music-deck__number" aria-label={t('window.music.trackNumber')}>
            {number}
          </span>
          <span class="music-deck__time">
            {state.playing ? formatTime(state.position) : '--:--'}
            <span class="music-deck__total"> / {formatTime(total)}</span>
          </span>
        </div>
        <div class="music-deck__title" title={title}>
          <span class={state.playing ? 'music-deck__scroll is-playing' : 'music-deck__scroll'}>
            {title}
          </span>
        </div>
        <div class="music-deck__status">
          {state.playing ? t('window.music.playing') : t('window.music.stopped')}
        </div>
      </div>
      <div class="music-deck__buttons">
        <DeckButton
          label={t('window.music.previous')}
          disabled={!hasTracks}
          onClick={music.previous}
          path="M6 5v14M18 5 8 12l10 7z"
        />
        <DeckButton
          label={t('window.music.play')}
          disabled={!hasTracks}
          pressed={state.playing}
          onClick={music.play}
          path="M7 5l12 7-12 7z"
        />
        <DeckButton
          label={t('window.music.stop')}
          disabled={!hasTracks}
          pressed={!state.playing}
          onClick={music.stop}
          path="M6 6h12v12H6z"
        />
        <DeckButton
          label={t('window.music.next')}
          disabled={!hasTracks}
          onClick={music.next}
          path="M18 5v14M6 5l10 7-10 7z"
        />
      </div>
      <label class="music-deck__volume">
        {t('window.music.volume')}
        <input
          type="range"
          min={0}
          max={100}
          step={1}
          value={music.volume}
          onInput={(event) =>
            music.setVolume(Number((event.currentTarget as HTMLInputElement).value))
          }
        />
        <span>{music.volume}</span>
      </label>
    </div>
  );
}

interface DeckButtonProps {
  label: string;
  path: string;
  onClick: () => void;
  disabled?: boolean;
  pressed?: boolean;
}

function DeckButton({ label, path, onClick, disabled = false, pressed }: DeckButtonProps) {
  return (
    <button
      type="button"
      class={pressed ? 'music-deck__button is-pressed' : 'music-deck__button'}
      aria-label={label}
      title={label}
      aria-pressed={pressed}
      disabled={disabled}
      onClick={onClick}
    >
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d={path} />
      </svg>
    </button>
  );
}
