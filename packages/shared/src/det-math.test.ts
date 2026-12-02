import { describe, expect, it } from 'vitest';
import { detCos, detExp, detLog } from './det-math';

function sample(count: number, from: number, to: number): number[] {
  const values: number[] = [];
  for (let i = 0; i < count; i++) values.push(from + ((to - from) * i) / (count - 1));
  return values;
}

describe('deterministic math', () => {
  it('detCos(0) is exactly 1', () => {
    expect(detCos(0)).toBe(1);
  });

  it('detCos stays within 1e-12 of Math.cos on [-50, 50]', () => {
    for (const x of sample(1000, -50, 50)) expect(Math.abs(detCos(x) - Math.cos(x))).toBeLessThan(1e-12);
  });

  it('detLog(1) is exactly 0', () => {
    expect(detLog(1)).toBe(0);
  });

  it('detLog stays within 1e-12 of Math.log on (1e-9, 1e9)', () => {
    for (let i = 0; i < 1000; i++) {
      const x = 10 ** (-9 + (18 * (i + 0.5)) / 1000);
      expect(Math.abs(detLog(x) - Math.log(x))).toBeLessThan(1e-12);
    }
  });

  it('detExp(0) is exactly 1', () => {
    expect(detExp(0)).toBe(1);
  });

  it('detExp stays within 1e-12 (relative) of Math.exp on [-50, 50]', () => {
    for (const x of sample(1000, -50, 50)) {
      const expected = Math.exp(x);
      expect(Math.abs(detExp(x) - expected)).toBeLessThan(1e-12 * Math.max(1, expected));
    }
  });
});
