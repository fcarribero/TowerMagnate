import { describe, expect, it } from 'vitest';
import { spectrumBars } from './MusicWindow';

describe('spectrumBars', () => {
  it('gives one bar per slot, flat at zero for silence', () => {
    expect(spectrumBars(new Uint8Array(128), 24, 32)).toEqual(new Array(24).fill(0));
  });

  it('never draws a bar taller than the display', () => {
    const bars = spectrumBars(new Uint8Array(128).fill(255), 24, 32);
    expect(bars).toHaveLength(24);
    for (const bar of bars) {
      expect(bar).toBeGreaterThan(0);
      expect(bar).toBeLessThanOrEqual(32);
    }
  });

  it('puts the bass on the left', () => {
    const bins = new Uint8Array(128);
    bins[1] = 200;
    const bars = spectrumBars(bins, 24, 32);
    expect(bars[0]).toBeGreaterThan(0);
    expect(bars.at(-1)).toBe(0);
  });
});
