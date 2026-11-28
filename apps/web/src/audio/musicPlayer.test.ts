import { describe, expect, it, vi } from 'vitest';
import type { MusicTrack } from './musicManifest';
import { MusicPlayer, type MusicElement } from './musicPlayer';

const TRACKS: MusicTrack[] = [
  { id: 'track-01', title: 'Uno', file: 'track-01.mp3', durationSeconds: 360 },
  { id: 'track-02', title: 'Dos', file: 'track-02.mp3', durationSeconds: 300 },
  { id: 'track-03', title: 'Tres', file: 'track-03.mp3', durationSeconds: 330 },
];

class FakeElement implements MusicElement {
  src = '';
  volume = 1;
  currentTime = 0;
  preload = '';
  paused = true;
  playResult: Promise<void> = Promise.resolve();
  private readonly listeners = new Map<string, () => void>();

  play(): Promise<void> {
    this.paused = false;
    return this.playResult;
  }

  pause(): void {
    this.paused = true;
  }

  addEventListener(type: string, listener: () => void): void {
    this.listeners.set(type, listener);
  }

  fire(type: 'ended' | 'timeupdate'): void {
    this.listeners.get(type)?.();
  }
}

function setup() {
  const element = new FakeElement();
  const player = new MusicPlayer({
    baseUrl: '/music/',
    createElement: () => element,
    random: () => 0.5,
    warn: vi.fn(),
  });
  player.setTracks(TRACKS);
  return { element, player };
}

describe('music player', () => {
  it('stays silent until play is pressed', () => {
    const { element, player } = setup();
    expect(player.state.playing).toBe(false);
    expect(player.state.count).toBe(3);
    expect(element.src).toBe('');
  });

  it('plays the current track from the music folder', () => {
    const { element, player } = setup();
    player.play();
    const track = player.state.track;
    expect(track).not.toBeNull();
    expect(element.src).toBe(`/music/${track?.file}`);
    expect(element.paused).toBe(false);
    expect(player.state.number).toBe(TRACKS.indexOf(track as MusicTrack) + 1);
  });

  it('moves to another track when one ends', () => {
    const { element, player } = setup();
    player.play();
    const first = player.state.track;
    element.fire('ended');
    expect(player.state.track).not.toBe(first);
    expect(player.state.playing).toBe(true);
    expect(element.src).toBe(`/music/${player.state.track?.file}`);
  });

  it('stops and rewinds, then plays the same track from the top', () => {
    const { element, player } = setup();
    player.play();
    const track = player.state.track;
    element.currentTime = 95;
    element.fire('timeupdate');
    expect(player.state.position).toBe(95);
    player.stop();
    expect(element.paused).toBe(true);
    expect(element.currentTime).toBe(0);
    expect(player.state.playing).toBe(false);
    player.play();
    expect(player.state.track).toBe(track);
    expect(element.paused).toBe(false);
  });

  it('skips forward and back while stopped without starting playback', () => {
    const { element, player } = setup();
    const first = player.state.track;
    player.next();
    expect(player.state.track).not.toBe(first);
    expect(element.paused).toBe(true);
    player.previous();
    expect(player.state.track).toBe(first);
    expect(player.state.playing).toBe(false);
  });

  it('applies the gain to the element', () => {
    const { element, player } = setup();
    player.setGain(0.4);
    player.play();
    expect(element.volume).toBeCloseTo(0.4);
    player.setGain(2);
    expect(element.volume).toBe(1);
  });

  it('turns itself off when the browser refuses to play', async () => {
    const { element, player } = setup();
    element.playResult = Promise.reject(new DOMException('blocked', 'NotAllowedError'));
    player.play();
    await Promise.resolve();
    await Promise.resolve();
    expect(player.state.playing).toBe(false);
  });

  it('starts on a second play after the browser refused the first', async () => {
    const { element, player } = setup();
    element.playResult = Promise.reject(new DOMException('blocked', 'NotAllowedError'));
    player.play();
    await Promise.resolve();
    await Promise.resolve();
    element.playResult = Promise.resolve();
    player.play();
    await Promise.resolve();
    expect(player.state.playing).toBe(true);
    expect(element.paused).toBe(false);
  });

  it('ignores a late refusal of an older play attempt', async () => {
    const { element, player } = setup();
    let refuse: (error: unknown) => void = () => {};
    element.playResult = new Promise((_, reject) => {
      refuse = reject;
    });
    player.play();
    element.playResult = Promise.resolve();
    const src = element.src;
    player.play();
    expect(element.src).toBe(src);
    refuse(new DOMException('blocked', 'NotAllowedError'));
    await Promise.resolve();
    await Promise.resolve();
    expect(player.state.playing).toBe(true);
  });

  it('tells listeners when the state changes', () => {
    const { player } = setup();
    const listener = vi.fn();
    player.subscribe(listener);
    player.play();
    expect(listener).toHaveBeenCalled();
  });
});
