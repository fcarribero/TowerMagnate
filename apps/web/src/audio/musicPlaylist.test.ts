import { describe, expect, it } from 'vitest';
import { Playlist, shuffledOrder } from './musicPlaylist';

function sequence(values: number[]): () => number {
  let index = 0;
  return () => values[index++ % values.length] ?? 0;
}

describe('music playlist', () => {
  it('shuffles every index exactly once', () => {
    const order = shuffledOrder(12, sequence([0.3, 0.9, 0.1, 0.5, 0.7]));
    expect([...order].sort((a, b) => a - b)).toEqual([...Array(12).keys()]);
  });

  it('plays each track once per round', () => {
    const playlist = new Playlist(5, sequence([0.42, 0.13, 0.77, 0.6]));
    const round = [playlist.current];
    for (let i = 1; i < 5; i += 1) {
      round.push(playlist.next());
    }
    expect([...round].sort()).toEqual([0, 1, 2, 3, 4]);
  });

  it('never repeats a track across the round boundary', () => {
    // A random source of 0 always gives the same order, so the new round would start with the
    // track that ended the old one.
    const playlist = new Playlist(4, () => 0);
    let last = playlist.current;
    for (let i = 0; i < 20; i += 1) {
      const next = playlist.next();
      expect(next).not.toBe(last);
      last = next;
    }
  });

  it('goes back within the round and stays on the first track', () => {
    const playlist = new Playlist(3, () => 0.5);
    const first = playlist.current;
    const second = playlist.next();
    expect(playlist.previous()).toBe(first);
    expect(playlist.previous()).toBe(first);
    expect(playlist.next()).toBe(second);
  });

  it('has no current track when empty', () => {
    const playlist = new Playlist(0);
    expect(playlist.current).toBeNull();
    expect(playlist.next()).toBeNull();
    expect(playlist.previous()).toBeNull();
  });
});
