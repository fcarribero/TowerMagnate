import { useEffect, useRef } from 'preact/hooks';
import { useMusic } from '../../audio/useSfx';
import { Window, useWindowManager } from '../kit';
import { t } from '../strings';
import { MUSIC_WINDOW_ID } from '../windowIds';
import './music.css';

interface MusicWindowProps {
  onClose: () => void;
}

/** A small tape deck: a spectrum and the track name on a green display, four buttons and a volume bar. */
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

  return (
    <div class="music-deck">
      <div class="music-deck__display" aria-live="polite">
        <Spectrum playing={state.playing} />
        <div class="music-deck__title" title={title}>
          <span class={state.playing ? 'music-deck__scroll is-playing' : 'music-deck__scroll'}>
            {title}
          </span>
        </div>
        <div class="music-deck__status">
          {state.playing ? t('window.music.playing') : t('window.music.stopped')}
        </div>
      </div>
      <div class="music-deck__controls">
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
        <input
          type="range"
          class="music-deck__volume"
          min={0}
          max={100}
          step={1}
          value={music.volume}
          aria-label={t('window.music.volume')}
          style={{ '--music-level': `${music.volume}%` }}
          onInput={(event) =>
            music.setVolume(Number((event.currentTarget as HTMLInputElement).value))
          }
        />
      </div>
    </div>
  );
}

const BAR_COUNT = 24;
const BAR_WIDTH = 4;
const BAR_GAP = 1;
const SPECTRUM_WIDTH = BAR_COUNT * (BAR_WIDTH + BAR_GAP) - BAR_GAP;
const SPECTRUM_HEIGHT = 32;
const CELL = 2;
const PEAK_FALL = 0.6;
const BAR_FALL = 2.5;

/** Bar heights from the analyser bins, grouped on a rough log scale so the bass gets fewer bins. */
export function spectrumBars(bins: Uint8Array, count: number, height: number): number[] {
  const usable = Math.max(2, Math.floor(bins.length * 0.45));
  const bars: number[] = [];
  for (let bar = 0; bar < count; bar += 1) {
    const from = Math.floor(usable ** (bar / count));
    const to = Math.max(from + 1, Math.floor(usable ** ((bar + 1) / count)));
    let peak = 0;
    for (let bin = from; bin < to && bin < bins.length; bin += 1) {
      peak = Math.max(peak, bins[bin] ?? 0);
    }
    // Treble is much quieter than bass in this music; tilt the bars up toward the right.
    const tilt = 0.75 + (0.9 * bar) / count;
    bars.push(Math.min(height, (peak / 255) * height * tilt));
  }
  return bars;
}

/** Green-to-red bars with falling peak caps, drawn in 2-pixel cells like an LCD. */
function Spectrum({ playing }: { playing: boolean }) {
  const { analyser } = useMusic();
  const canvasRef = useRef<HTMLCanvasElement>(null);
  // The control object changes every second with the play position; the effect only needs the latest.
  const analyserRef = useRef(analyser);
  analyserRef.current = analyser;

  useEffect(() => {
    const canvas = canvasRef.current;
    const context = canvas?.getContext('2d');
    if (!canvas || !context) {
      return undefined;
    }
    const gradient = context.createLinearGradient(0, SPECTRUM_HEIGHT, 0, 0);
    gradient.addColorStop(0, '#2fbf4a');
    gradient.addColorStop(0.6, '#d8e83a');
    gradient.addColorStop(1, '#ff4b2b');
    const shown = new Array<number>(BAR_COUNT).fill(0);
    const peaks = new Array<number>(BAR_COUNT).fill(0);
    const node = playing ? analyserRef.current() : null;
    const bins = new Uint8Array(node?.frequencyBinCount ?? 0);
    let frame = 0;

    const draw = (): void => {
      let target = new Array<number>(BAR_COUNT).fill(0);
      if (node !== null) {
        node.getByteFrequencyData(bins);
        target = spectrumBars(bins, BAR_COUNT, SPECTRUM_HEIGHT);
      }
      context.clearRect(0, 0, SPECTRUM_WIDTH, SPECTRUM_HEIGHT);
      let moving = false;
      for (let bar = 0; bar < BAR_COUNT; bar += 1) {
        const value = Math.max(target[bar] ?? 0, (shown[bar] ?? 0) - BAR_FALL);
        const peak = Math.max(value, (peaks[bar] ?? 0) - PEAK_FALL);
        shown[bar] = value;
        peaks[bar] = peak;
        moving ||= value > 0 || peak > 0;
        const x = bar * (BAR_WIDTH + BAR_GAP);
        context.fillStyle = gradient;
        for (let cell = 0; cell < Math.round(value / CELL); cell += 1) {
          context.fillRect(x, SPECTRUM_HEIGHT - (cell + 1) * CELL, BAR_WIDTH, CELL - 1);
        }
        context.fillStyle = '#c8ffd2';
        const peakY = SPECTRUM_HEIGHT - Math.max(1, Math.round(peak / CELL)) * CELL;
        context.fillRect(x, peakY, BAR_WIDTH, 1);
      }
      if (node !== null || moving) {
        frame = requestAnimationFrame(draw);
      }
    };
    draw();
    return () => cancelAnimationFrame(frame);
  }, [playing]);

  return (
    <canvas
      ref={canvasRef}
      class="music-deck__spectrum"
      width={SPECTRUM_WIDTH}
      height={SPECTRUM_HEIGHT}
      aria-hidden="true"
    />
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
