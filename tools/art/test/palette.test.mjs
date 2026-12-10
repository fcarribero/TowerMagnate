import { describe, expect, it } from 'vitest';
import { PixelCanvas } from '../src/canvas.mjs';
import { toBurnt } from '../src/burnt.mjs';
import { oneStepDarker } from '../src/night.mjs';
import { colorIndex, colorRgba, colors } from '../src/palette.mjs';

describe('palette', () => {
  it('has the 32 tower slots and 8 obra slots, with transparent at index 0', () => {
    expect(colors.length).toBeGreaterThanOrEqual(40);
    expect(colors[31].id).toBe('stress-red');
    expect(colors[39].id).toBe('obra-muted');
    expect(colors[40].id).toBe('eye');
    expect(colors[32].id).toBe('obra-ink');
    expect(colors[0].id).toBe('clear');
    expect(colors[0].rgba).toEqual([0, 0, 0, 0]);
  });

  it('gives every opaque color a unique #rrggbb hex and every slot a unique id', () => {
    const opaque = colors.slice(1);
    for (const color of opaque) {
      expect(color.hex).toMatch(/^#[0-9a-f]{6}$/);
      expect(color.rgba[3]).toBe(255);
    }
    expect(new Set(opaque.map((color) => color.hex)).size).toBe(opaque.length);
    expect(new Set(colors.map((color) => color.id)).size).toBe(colors.length);
  });

  it('looks colors up by id or index', () => {
    expect(colorIndex('ink')).toBe(1);
    expect(colorRgba('ink')).toEqual([0x14, 0x12, 0x18, 255]);
    expect(colorRgba(1)).toEqual(colorRgba('ink'));
    expect(() => colorIndex('magenta')).toThrow(/Unknown palette color/);
    expect(() => colorRgba(99)).toThrow(/out of range/);
  });

  // These keep their color at night on purpose: nothing, sky and sun colors, light sources,
  // skin and stress tones, the darkest ink and the UI icon colors.
  const NO_NIGHT_STEP = new Set([
    'clear', 'ink', 'sky-deep', 'sky', 'sky-light', 'night-deep', 'night', 'dusk',
    'lamp', 'lamp-glow', 'skin-dark', 'skin-mid', 'skin-light', 'stress-pink', 'stress-red',
  ]);

  it('gives every color a night step unless it is exempt', () => {
    for (const color of colors) {
      if (NO_NIGHT_STEP.has(color.id) || color.id.startsWith('obra-')) {
        continue;
      }
      expect(oneStepDarker[color.id], `night ${color.id}`).toBeDefined();
      colorIndex(oneStepDarker[color.id]);
    }
    expect(oneStepDarker.eye).not.toBe('ink');
  });

  it('burns every color into charcoal, ink or a slab or ember color', () => {
    const allowed = new Set(
      ['ink', 'charcoal', 'slate', 'dusk', 'lamp', 'concrete-dark'].map(colorIndex),
    );
    const sprite = new PixelCanvas(colors.length + 2, 48);
    colors.slice(1).forEach((color) => sprite.fillRect(color.index, 1, 1, 47, color.index));
    const burnt = toBurnt(sprite);
    for (const pixel of burnt.pixels) {
      expect(pixel === 0 || allowed.has(pixel)).toBe(true);
    }
  });

  it('steps a burnt slab down its own ramp', () => {
    const sprite = new PixelCanvas(4, 48);
    sprite.fillRect(1, 43, 1, 5, 'concrete');
    sprite.fillRect(2, 43, 1, 5, 'concrete-dark');
    const burnt = toBurnt(sprite);
    expect(burnt.get(1, 45)).toBe(colorIndex('concrete-dark'));
    expect(burnt.get(2, 45)).toBe(colorIndex('charcoal'));
  });
});
