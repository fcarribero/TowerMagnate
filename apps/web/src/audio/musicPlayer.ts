import type { MusicTrack } from './musicManifest';
import { Playlist, type RandomSource } from './musicPlaylist';

/** The part of HTMLAudioElement the player uses, so tests can pass a fake. */
export interface MusicElement {
  src: string;
  volume: number;
  currentTime: number;
  preload: string;
  play(): Promise<void>;
  pause(): void;
  addEventListener(type: 'ended' | 'timeupdate', listener: () => void): void;
}

export interface MusicState {
  track: MusicTrack | null;
  /** 1-based number of the track in the manifest, 0 with no track. */
  number: number;
  count: number;
  playing: boolean;
  /** Seconds into the current track. */
  position: number;
}

export interface MusicPlayerOptions {
  baseUrl: string;
  createElement?: () => MusicElement;
  random?: RandomSource;
  warn?: (message: string) => void;
}

/**
 * Streams one track at a time through an audio element; six-minute tracks are
 * too big to decode into memory the way the effects are. Tracks come in a
 * shuffled order and the next one starts when the current one ends.
 */
export class MusicPlayer {
  private readonly baseUrl: string;
  private readonly createElement: () => MusicElement;
  private readonly random: RandomSource;
  private readonly warn: (message: string) => void;
  private element: MusicElement | null = null;
  private tracks: MusicTrack[] = [];
  private playlist = new Playlist(0);
  private loadedIndex: number | null = null;
  private playing = false;
  /** Counts play attempts so a late refusal of an old attempt cannot stop a newer one. */
  private attempt = 0;
  private gain = 1;
  private readonly listeners = new Set<() => void>();
  private snapshot: MusicState = { track: null, number: 0, count: 0, playing: false, position: 0 };

  constructor(options: MusicPlayerOptions) {
    this.baseUrl = options.baseUrl;
    this.createElement = options.createElement ?? (() => new Audio());
    this.random = options.random ?? Math.random;
    this.warn = options.warn ?? ((message) => console.warn(message));
  }

  get state(): MusicState {
    return this.snapshot;
  }

  subscribe(listener: () => void): () => void {
    this.listeners.add(listener);
    return () => this.listeners.delete(listener);
  }

  setTracks(tracks: readonly MusicTrack[]): void {
    this.tracks = [...tracks];
    this.playlist = new Playlist(this.tracks.length, this.random);
    this.loadedIndex = null;
    if (this.playing) {
      this.load(true);
    }
    this.update();
  }

  /** 0 to 1. */
  setGain(gain: number): void {
    this.gain = Math.min(1, Math.max(0, gain));
    if (this.element !== null) {
      this.element.volume = this.gain;
    }
  }

  /**
   * The browser may refuse to play before the first click or key press. Then the player
   * turns itself off; calling play again from a gesture starts it.
   */
  play(): void {
    this.playing = true;
    this.load(this.loadedIndex !== this.playlist.current);
    this.update();
  }

  /** Stops and rewinds, like a tape deck: play starts the track from the top. */
  stop(): void {
    this.playing = false;
    if (this.element !== null) {
      this.element.pause();
      this.element.currentTime = 0;
    }
    this.update();
  }

  next(): void {
    this.playlist.next();
    this.load(true);
    this.update();
  }

  previous(): void {
    this.playlist.previous();
    this.load(true);
    this.update();
  }

  private ensureElement(): MusicElement {
    if (this.element === null) {
      const element = this.createElement();
      element.preload = 'auto';
      element.volume = this.gain;
      element.addEventListener('ended', () => this.next());
      element.addEventListener('timeupdate', () => this.update());
      this.element = element;
    }
    return this.element;
  }

  /** Points the element at the current track; `restart` loads it even if it is already there. */
  private load(restart: boolean): void {
    const index = this.playlist.current;
    if (index === null) {
      return;
    }
    const track = this.tracks[index];
    if (track === undefined) {
      return;
    }
    const element = this.ensureElement();
    if (restart || this.loadedIndex !== index) {
      element.src = `${this.baseUrl}${track.file}`;
      element.currentTime = 0;
      this.loadedIndex = index;
    }
    if (this.playing) {
      this.attempt += 1;
      const attempt = this.attempt;
      element.play().catch((error: unknown) => {
        if (attempt !== this.attempt) {
          return;
        }
        // Blocked before the first gesture is expected; anything else is worth a warning.
        if (!(error instanceof DOMException && error.name === 'NotAllowedError')) {
          this.warn(`Could not play music "${track.id}": ${String(error)}`);
        }
        this.playing = false;
        this.update();
      });
    } else {
      element.pause();
    }
  }

  private update(): void {
    const index = this.playlist.current;
    const track = index === null ? null : (this.tracks[index] ?? null);
    const position = this.playing && this.element !== null ? this.element.currentTime : 0;
    const next: MusicState = {
      track,
      number: index === null ? 0 : index + 1,
      count: this.tracks.length,
      playing: this.playing,
      position: Math.floor(position),
    };
    const old = this.snapshot;
    if (
      old.track === next.track &&
      old.playing === next.playing &&
      old.position === next.position &&
      old.count === next.count
    ) {
      return;
    }
    this.snapshot = next;
    for (const listener of this.listeners) {
      listener();
    }
  }
}
