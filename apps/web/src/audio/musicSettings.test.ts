import { describe, expect, it } from 'vitest';
import { parseMusicManifest } from './musicManifest';
import { DEFAULT_MUSIC_SETTINGS, musicGain, parseMusicSettings } from './musicSettings';

describe('music settings', () => {
  it('defaults to music on at volume 40', () => {
    expect(parseMusicSettings(null)).toEqual({ volume: 40, playing: true });
    expect(parseMusicSettings('nonsense')).toEqual(DEFAULT_MUSIC_SETTINGS);
  });

  it('keeps what it can read', () => {
    expect(parseMusicSettings('{"volume":250,"playing":false}')).toEqual({
      volume: 100,
      playing: false,
    });
    expect(parseMusicSettings('{"volume":"loud"}')).toEqual(DEFAULT_MUSIC_SETTINGS);
  });

  it('is silenced by the sound switch but not by the effects volume', () => {
    expect(musicGain({ volume: 50, playing: true }, false)).toBeCloseTo(0.5);
    expect(musicGain({ volume: 50, playing: true }, true)).toBe(0);
  });
});

describe('music manifest', () => {
  it('reads the tracks and skips broken entries', () => {
    const tracks = parseMusicManifest({
      version: 1,
      tracks: [
        { id: 'track-01', title: 'Planta baja', file: 'track-01.mp3', durationSeconds: 360 },
        { id: 'track-02', title: 'Sin archivo' },
        'nope',
      ],
    });
    expect(tracks).toEqual([
      { id: 'track-01', title: 'Planta baja', file: 'track-01.mp3', durationSeconds: 360 },
    ]);
  });

  it('rejects a manifest with no track list', () => {
    expect(() => parseMusicManifest({ version: 1 })).toThrow();
  });
});
