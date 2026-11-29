import { afterEach, describe, expect, it } from 'vitest';
import { loadSpeed, saveSpeed, speedForKeyCode } from './gameSpeed';

describe('speedForKeyCode', () => {
  it('maps the digit keys 1 to 5 to the game speeds', () => {
    expect(['Digit1', 'Digit2', 'Digit3', 'Digit4', 'Digit5'].map(speedForKeyCode)).toEqual([
      1, 2, 5, 10, 20,
    ]);
    expect(speedForKeyCode('Numpad5')).toBe(20);
  });

  it('ignores every other key', () => {
    expect(['Digit0', 'Digit6', 'KeyA', ''].map(speedForKeyCode)).toEqual([null, null, null, null]);
  });
});

describe('loadSpeed', () => {
  afterEach(() => window.localStorage.clear());

  it('starts at 1 and remembers the speed picked last', () => {
    expect(loadSpeed()).toBe(1);
    saveSpeed(10);
    expect(loadSpeed()).toBe(10);
  });

  it('reads the speed a developer kept before the setting moved', () => {
    window.localStorage.setItem('tm.developer', JSON.stringify({ infiniteMoney: true, speed: 5 }));
    expect(loadSpeed()).toBe(5);
  });

  it('falls back to 1 for a speed that is not offered', () => {
    window.localStorage.setItem('tm.speed', '7');
    expect(loadSpeed()).toBe(1);
  });
});
