import { PixelCanvas } from '../canvas.mjs';
import { TONES, solid } from '../units/fittings.mjs';
import { propSprites } from './office.mjs';

// Daycare props, placed by the client on top of the bare room units/daycare/empty_day: small
// tables, mats, toys and cubbies in bright primary colors, each with three variants. Every prop
// has one `idle` look. No prop draws a person, a baby or a doll; the children walk in as people.
// The sizes match the Kind entries of the daycare spec in packages/engine-cs/fixtures/client/interior.json.
//
// The helpers below are also used by the medical, security, cleaning and obrador groups: the
// shared pieces (clock, plant, corkboard, sink, lockers and so on) are drawn here once, three
// variants each.

export { TONES as T, solid };

export function canvasOf(width, height) {
  return new PixelCanvas(width, height);
}

function asLooks(drawn) {
  return drawn instanceof PixelCanvas ? { idle: drawn } : drawn;
}

// The three variants of a kind: `draw(variant)` returns a canvas or a looks object.
export function three(draw) {
  return [0, 1, 2].map((variant) => asLooks(draw(variant)));
}

// A prop with an `idle` and a `busy` look: `draw(variant, busy)` returns a canvas.
export function twoLooks(draw) {
  return (variant) => ({ idle: draw(variant, false), busy: draw(variant, true) });
}

// A rounded block with an optional lighter strip along the top edge.
export function block(canvas, left, top, width, height, tones, radius = 1) {
  solid(canvas, left, top, width, height, tones, radius);
}

export function legs(canvas, xs, top, length, color = 'wood-dark') {
  for (const x of xs) canvas.vline(x, top, length, color);
}

// Small colored marks: each entry is [x, y, width, height, color].
export function marks(canvas, list) {
  for (const [x, y, width, height, color] of list) canvas.fillRect(x, y, width, height, color);
}

// A 9 by 9 wall clock.
export function wallClock(variant) {
  const canvas = canvasOf(9, 9);
  if (variant === 0) {
    canvas.fillEllipse(0, 0, 9, 9, 'charcoal');
    canvas.fillEllipse(1, 1, 7, 7, 'white');
    canvas.vline(4, 2, 3, 'charcoal');
    canvas.hline(4, 4, 3, 'charcoal');
    canvas.set(4, 4, 'cloth-red');
    canvas.set(4, 1, 'slate');
    canvas.set(4, 7, 'slate');
  } else if (variant === 1) {
    canvas.fillRoundRect(0, 0, 9, 9, 2, 'wood-dark');
    canvas.fillRoundRect(0, 0, 9, 8, 2, 'wood');
    canvas.fillRoundRect(1, 1, 7, 7, 1, 'cloud');
    canvas.vline(4, 2, 3, 'wood-dark');
    canvas.hline(4, 4, 2, 'wood-dark');
    marks(canvas, [[4, 1, 1, 1, 'wood'], [4, 7, 1, 1, 'wood'], [1, 4, 1, 1, 'wood'], [7, 4, 1, 1, 'wood']]);
  } else {
    canvas.fillEllipse(0, 0, 9, 9, 'mustard-dark');
    canvas.fillEllipse(0, 0, 9, 8, 'mustard');
    canvas.fillEllipse(1, 1, 7, 7, 'white');
    canvas.vline(4, 2, 3, 'slate');
    canvas.hline(2, 4, 3, 'cloth-red');
    canvas.set(4, 4, 'charcoal');
  }
  return canvas;
}

// A medium plant in a pot, 11 by 18.
export function plantMedium(variant) {
  const canvas = canvasOf(11, 18);
  if (variant === 0) {
    canvas.fillEllipse(0, 3, 6, 9, 'leaf-dark');
    canvas.fillEllipse(5, 4, 6, 9, 'leaf-dark');
    canvas.fillEllipse(1, 1, 6, 9, 'leaf');
    canvas.fillEllipse(4, 0, 6, 9, 'leaf');
    canvas.fillEllipse(2, 5, 7, 7, 'leaf');
    canvas.fillEllipse(2, 2, 3, 3, 'leaf-light');
    block(canvas, 2, 12, 7, 6, TONES.paper, 1);
  } else if (variant === 1) {
    [[1, 5], [3, 1], [5, 0], [7, 3]].forEach(([x, top]) => {
      canvas.fillRoundRect(x, top, 3, 13 - top, 1, 'leaf');
      canvas.vline(x + 2, top + 2, 11 - top, 'leaf-dark');
      canvas.set(x, top + 1, 'leaf-light');
    });
    block(canvas, 2, 12, 7, 6, TONES.blue, 1);
  } else {
    canvas.vline(5, 7, 6, 'leaf-dark');
    canvas.fillEllipse(0, 5, 6, 3, 'leaf');
    canvas.fillEllipse(5, 4, 6, 3, 'leaf');
    canvas.fillEllipse(1, 8, 5, 3, 'leaf');
    canvas.fillEllipse(5, 8, 6, 3, 'leaf-dark');
    canvas.fillEllipse(3, 0, 5, 6, 'leaf');
    canvas.fillEllipse(4, 1, 2, 3, 'leaf-light');
    block(canvas, 2, 12, 7, 6, TONES.mustard, 1);
    canvas.hline(2, 12, 7, 'mustard-light');
  }
  return canvas;
}

function notes(canvas, list) {
  for (const [x, y, width, height, color] of list) {
    canvas.fillRect(x, y, width, height, color);
    canvas.set(x + Math.floor(width / 2), y, 'cloth-red');
  }
}

// A notice board, 18 by 12.
export function corkboard(variant) {
  const canvas = canvasOf(18, 12);
  if (variant === 0) {
    canvas.fillRoundRect(0, 0, 18, 12, 1, 'wood-dark');
    canvas.fillRect(1, 1, 16, 10, 'wood-light');
    canvas.hline(0, 0, 18, 'wood');
    notes(canvas, [[2, 2, 5, 4, 'white'], [8, 2, 4, 3, 'lamp'], [13, 3, 3, 5, 'sky-light'], [5, 7, 5, 3, 'cloud']]);
  } else if (variant === 1) {
    canvas.fillRoundRect(0, 0, 18, 12, 2, 'gray');
    canvas.fillRoundRect(0, 0, 18, 11, 2, 'silver');
    canvas.fillRect(1, 1, 16, 9, 'wood-light');
    notes(canvas, [[2, 2, 4, 5, 'cloud'], [7, 3, 5, 4, 'white'], [13, 2, 3, 4, 'lamp'], [8, 8, 5, 1, 'cloth-blue-light']]);
  } else {
    canvas.fillRoundRect(0, 0, 18, 12, 1, 'charcoal');
    canvas.fillRect(1, 1, 16, 10, 'cloth-blue');
    canvas.hline(1, 1, 16, 'cloth-blue-light');
    notes(canvas, [[2, 3, 5, 4, 'white'], [8, 2, 3, 5, 'lamp'], [12, 4, 4, 4, 'cloud'], [3, 8, 6, 2, 'sky-light']]);
  }
  return canvas;
}

// A sink with a tap, 12 by 18.
export function sink(variant) {
  const canvas = canvasOf(12, 18);
  if (variant === 0) {
    canvas.fillRect(1, 0, 10, 3, 'cloud');
    canvas.fillRect(1, 0, 10, 1, 'white');
    canvas.vline(5, 3, 2, 'silver');
    canvas.hline(4, 2, 4, 'silver');
    block(canvas, 0, 5, 12, 5, TONES.paper, 2);
    block(canvas, 4, 10, 4, 6, TONES.paper, 1);
    block(canvas, 2, 16, 8, 2, TONES.paper, 1);
  } else if (variant === 1) {
    canvas.fillRect(2, 0, 8, 2, 'silver');
    canvas.vline(6, 2, 3, 'gray');
    canvas.hline(5, 4, 3, 'gray');
    block(canvas, 0, 5, 12, 3, TONES.steel, 1);
    canvas.fillRect(1, 6, 10, 1, 'slate');
    block(canvas, 0, 8, 12, 10, TONES.steel, 1);
    canvas.strokeRect(2, 10, 8, 6, 'gray-dark');
    canvas.hline(5, 12, 2, 'silver');
  } else {
    canvas.fillRect(0, 0, 12, 4, 'glass');
    canvas.hline(0, 0, 12, 'sky-light');
    canvas.vline(3, 4, 2, 'silver');
    canvas.vline(8, 4, 2, 'silver');
    canvas.hline(3, 4, 6, 'silver');
    block(canvas, 0, 6, 12, 4, TONES.metal, 1);
    canvas.fillRect(2, 7, 8, 2, 'slate');
    legs(canvas, [1, 10], 10, 8, 'gray');
    canvas.hline(1, 14, 10, 'gray');
  }
  return canvas;
}

// Lockers, 23 by 30. `tones` colors the doors. Variant 0 is three tall doors, variant 1 is
// six half-height doors in two tiers on a bench base, variant 2 is two wide doors under a
// sloped cap.
export function lockers(variant, tones = null) {
  const canvas = canvasOf(23, 30);
  const door = tones ?? [TONES.steel, TONES.blue, TONES.mustard][variant];
  const handle = variant === 2 ? 'charcoal' : 'silver';
  const panel = (left, top, width, height, vents) => {
    canvas.fillRect(left, top, width, height, door[1]);
    canvas.vline(left, top, height, door[0]);
    canvas.hline(left, top + height - 1, width, door[2]);
    for (let slot = 0; slot < vents; slot++) canvas.hline(left + 1, top + 2 + slot * 2, width - 2, door[2]);
  };
  if (variant === 0) {
    canvas.fillRoundRect(0, 0, 23, 30, 1, door[2]);
    canvas.hline(0, 0, 23, door[0]);
    for (let i = 0; i < 3; i++) {
      const left = 1 + i * 7;
      panel(left, 2, 6, 26, 3);
      canvas.fillRect(left + 4, 15, 1, 3, handle);
    }
    canvas.fillRect(0, 28, 23, 2, door[2]);
  } else if (variant === 1) {
    canvas.fillRoundRect(0, 0, 23, 24, 1, door[2]);
    canvas.hline(0, 0, 23, door[0]);
    for (let i = 0; i < 3; i++) {
      const left = 1 + i * 7;
      panel(left, 2, 6, 10, 2);
      panel(left, 13, 6, 10, 2);
      canvas.set(left + 4, 8, handle);
      canvas.set(left + 4, 19, handle);
    }
    block(canvas, 0, 24, 23, 3, [door[0], door[1], door[2]], 1);
    legs(canvas, [2, 20], 27, 3, door[2]);
  } else {
    canvas.fillPolygon([[0, 3], [3, 0], [20, 0], [23, 3]], door[1]);
    canvas.hline(3, 0, 17, door[0]);
    canvas.fillRect(0, 3, 23, 26, door[2]);
    for (let i = 0; i < 2; i++) {
      const left = 1 + i * 11;
      panel(left, 4, 10, 23, 5);
      canvas.fillRect(left + 7, 17, 1, 4, handle);
      canvas.fillRect(left + 2, 22, 6, 3, door[2]);
    }
    canvas.fillRect(0, 29, 23, 1, 'charcoal');
  }
  return canvas;
}

// A filing cabinet, 12 by 21.
export function filingCabinet(variant) {
  const canvas = canvasOf(12, 21);
  if (variant === 0) {
    block(canvas, 0, 0, 12, 21, TONES.steel, 1);
    for (let i = 0; i < 3; i++) {
      canvas.fillRect(1, 1 + i * 7, 10, 6, 'gray');
      canvas.hline(1, 1 + i * 7, 10, 'silver');
      canvas.fillRect(4, 3 + i * 7, 4, 1, 'gray-dark');
      canvas.fillRect(5, 4 + i * 7, 2, 1, 'white');
    }
  } else if (variant === 1) {
    block(canvas, 0, 0, 12, 21, TONES.navy, 1);
    for (let i = 0; i < 4; i++) {
      canvas.fillRect(1, 1 + i * 5, 10, 4, 'navy');
      canvas.hline(1, 1 + i * 5, 10, 'navy-light');
      canvas.hline(4, 3 + i * 5, 4, 'silver');
    }
    canvas.hline(0, 20, 12, 'ink');
  } else {
    block(canvas, 0, 0, 12, 21, TONES.wood, 1);
    for (let i = 0; i < 3; i++) {
      canvas.fillRect(1, 1 + i * 7, 10, 6, 'wood');
      canvas.hline(1, 1 + i * 7, 10, 'wood-light');
      canvas.fillRect(4, 3 + i * 7, 4, 1, 'lamp');
      canvas.fillRect(2, 6 + i * 7, 8, 1, 'wood-dark');
    }
  }
  return canvas;
}

// A water cooler with a jug, 8 by 21.
export function waterCooler(variant) {
  const canvas = canvasOf(8, 21);
  if (variant === 0) {
    canvas.fillRoundRect(1, 0, 6, 8, 2, 'sky');
    canvas.fillRect(2, 1, 1, 5, 'sky-light');
    canvas.fillRect(3, 8, 2, 1, 'silver');
    block(canvas, 0, 9, 8, 12, TONES.paper, 1);
    canvas.fillRect(2, 12, 2, 1, 'cloth-blue');
    canvas.fillRect(4, 12, 2, 1, 'cloth-red');
    canvas.fillRect(2, 15, 4, 2, 'silver');
  } else if (variant === 1) {
    canvas.fillRoundRect(1, 0, 6, 9, 2, 'glass');
    canvas.fillRect(2, 1, 1, 5, 'white');
    block(canvas, 0, 9, 8, 12, TONES.steel, 1);
    canvas.fillRect(1, 11, 6, 1, 'gray-dark');
    canvas.fillRect(2, 13, 1, 1, 'cloth-blue-light');
    canvas.fillRect(5, 13, 1, 1, 'cloth-red-light');
    canvas.fillRect(2, 17, 4, 2, 'gray-dark');
  } else {
    canvas.fillRoundRect(1, 2, 6, 6, 3, 'cloth-blue');
    canvas.fillRect(2, 3, 1, 3, 'cloth-blue-light');
    canvas.fillRect(3, 0, 2, 2, 'silver');
    block(canvas, 1, 8, 6, 3, TONES.red, 1);
    block(canvas, 2, 11, 4, 8, TONES.metal, 1);
    canvas.fillRect(0, 19, 8, 2, 'gray');
    canvas.hline(0, 19, 8, 'silver');
  }
  return canvas;
}

// A coat rack with hooks, 8 by 24.
export function coatRack(variant) {
  const canvas = canvasOf(8, 24);
  if (variant === 0) {
    canvas.vline(3, 2, 20, 'wood');
    canvas.vline(4, 2, 20, 'wood-dark');
    canvas.fillEllipse(2, 0, 4, 3, 'wood-light');
    canvas.hline(0, 5, 3, 'wood-dark');
    canvas.hline(5, 5, 3, 'wood-dark');
    canvas.fillRoundRect(0, 6, 3, 8, 1, 'cloth-blue');
    canvas.vline(0, 7, 6, 'cloth-blue-light');
    canvas.fillEllipse(0, 22, 8, 2, 'wood-dark');
    canvas.hline(2, 22, 4, 'wood');
  } else if (variant === 1) {
    canvas.vline(3, 1, 21, 'gray');
    canvas.vline(4, 1, 21, 'slate');
    canvas.fillRect(0, 1, 8, 1, 'silver');
    marks(canvas, [[0, 2, 1, 2, 'silver'], [7, 2, 1, 2, 'silver'], [1, 7, 2, 1, 'silver'], [5, 7, 2, 1, 'silver']]);
    canvas.fillRoundRect(5, 8, 3, 7, 1, 'cloth-red');
    canvas.vline(5, 9, 5, 'cloth-red-light');
    canvas.fillEllipse(0, 21, 8, 3, 'slate');
    canvas.hline(2, 21, 4, 'gray');
  } else {
    canvas.vline(3, 3, 19, 'mustard');
    canvas.vline(4, 3, 19, 'mustard-dark');
    canvas.fillRect(0, 2, 8, 2, 'mustard');
    canvas.hline(0, 2, 8, 'mustard-light');
    marks(canvas, [[0, 4, 1, 2, 'mustard-dark'], [7, 4, 1, 2, 'mustard-dark']]);
    canvas.fillRoundRect(0, 6, 3, 6, 1, 'leaf');
    canvas.fillRect(0, 21, 8, 1, 'mustard-dark');
    canvas.fillRect(0, 22, 2, 2, 'charcoal');
    canvas.fillRect(6, 22, 2, 2, 'charcoal');
    canvas.fillRect(2, 22, 4, 1, 'charcoal');
  }
  return canvas;
}

// A wall time clock with a card slot, 8 by 8.
export function timeClock(variant) {
  const canvas = canvasOf(8, 8);
  if (variant === 0) {
    block(canvas, 0, 0, 8, 8, TONES.steel, 1);
    canvas.fillRect(1, 1, 6, 3, 'charcoal');
    canvas.fillRect(2, 2, 4, 1, 'lamp');
    canvas.fillRect(2, 5, 4, 1, 'gray-dark');
  } else if (variant === 1) {
    block(canvas, 0, 0, 8, 8, TONES.paper, 2);
    canvas.fillEllipse(1, 1, 4, 4, 'charcoal');
    canvas.fillEllipse(2, 2, 2, 2, 'white');
    canvas.fillRect(5, 1, 2, 2, 'leaf');
    canvas.fillRect(2, 6, 4, 1, 'slate');
  } else {
    block(canvas, 0, 0, 8, 8, TONES.navy, 1);
    canvas.fillRect(1, 1, 6, 2, 'sky-light');
    canvas.fillRect(2, 4, 1, 2, 'cloth-red');
    canvas.fillRect(4, 4, 2, 2, 'silver');
  }
  return canvas;
}

const BRIGHT = ['cloth-red', 'lamp', 'leaf', 'sky', 'cloth-blue', 'dusk'];

function chair(canvas, left, backOnLeft, tones) {
  const backLeft = backOnLeft ? left : left + 3;
  block(canvas, backLeft, 3, 2, 7, tones, 1);
  block(canvas, left, 8, 5, 2, tones, 1);
  legs(canvas, [left, left + 4], 10, 4, 'charcoal');
}

// A low table with crayons and paper and a small seat on each side.
function kidsTable(variant) {
  const canvas = canvasOf(27, 14);
  if (variant === 0) {
    chair(canvas, 0, true, TONES.red);
    chair(canvas, 22, false, TONES.blue);
    block(canvas, 5, 5, 17, 3, TONES.wood, 1);
    legs(canvas, [7, 19], 8, 6);
    marks(canvas, [[9, 4, 5, 1, 'white'], [16, 3, 1, 2, 'cloth-red'], [17, 3, 1, 2, 'lamp'], [18, 3, 1, 2, 'leaf']]);
  } else if (variant === 1) {
    block(canvas, 0, 8, 5, 2, TONES.red, 2);
    legs(canvas, [1, 3], 10, 4, 'charcoal');
    block(canvas, 22, 8, 5, 2, TONES.mustard, 2);
    legs(canvas, [23, 25], 10, 4, 'charcoal');
    canvas.fillEllipse(5, 5, 17, 5, 'wood-dark');
    canvas.fillEllipse(5, 4, 17, 5, 'wood');
    canvas.hline(9, 4, 8, 'wood-light');
    canvas.vline(13, 9, 3, 'wood-dark');
    canvas.vline(14, 9, 3, 'wood');
    canvas.fillEllipse(10, 11, 7, 3, 'wood-dark');
    marks(canvas, [[10, 5, 3, 1, 'white'], [15, 4, 2, 2, 'cloth-blue'], [18, 5, 1, 1, 'lamp']]);
  } else {
    block(canvas, 4, 4, 19, 3, TONES.mustard, 1);
    legs(canvas, [9, 17], 7, 7, 'mustard-dark');
    block(canvas, 0, 8, 7, 2, TONES.blue, 1);
    legs(canvas, [1, 5], 10, 4, 'cloth-blue-dark');
    block(canvas, 20, 8, 7, 2, TONES.blue, 1);
    legs(canvas, [21, 25], 10, 4, 'cloth-blue-dark');
    marks(canvas, [[7, 2, 3, 2, 'cloth-red'], [8, 1, 1, 1, 'leaf'], [14, 3, 4, 1, 'white'], [19, 3, 2, 1, 'sky-light']]);
  }
  return canvas;
}

// Foam mat or rug on the floor, 30 by 6.
function playMat(variant) {
  const canvas = canvasOf(30, 6);
  if (variant === 0) {
    BRIGHT.slice(0, 5).forEach((color, index) => {
      const tones = { 'cloth-red': TONES.red, lamp: TONES.mustard, leaf: TONES.leaf, sky: TONES.blue, 'cloth-blue': TONES.blue }[color];
      block(canvas, index * 6, 0, 6, 6, tones, 1);
      canvas.fillRect(index * 6 + 2, 2, 2, 2, index % 2 ? 'white' : 'cloud');
    });
  } else if (variant === 1) {
    canvas.fillEllipse(0, 0, 30, 6, 'cloth-red-dark');
    canvas.fillEllipse(0, 0, 30, 5, 'cloth-red');
    canvas.fillEllipse(3, 1, 24, 4, 'lamp');
    canvas.fillEllipse(7, 1, 16, 3, 'sky');
    canvas.fillEllipse(11, 2, 8, 2, 'leaf');
    canvas.hline(8, 0, 12, 'cloth-red-light');
  } else {
    block(canvas, 0, 0, 30, 6, TONES.leaf, 2);
    canvas.hline(3, 3, 24, 'cloud');
    for (const x of [5, 13, 21]) canvas.fillRect(x, 1, 3, 3, 'white');
    canvas.fillRect(6, 2, 1, 1, 'cloth-red');
    canvas.fillRect(14, 2, 1, 1, 'cloth-blue');
    canvas.fillRect(22, 2, 1, 1, 'lamp');
  }
  return canvas;
}

function rockingHorse(variant) {
  const canvas = canvasOf(18, 15);
  if (variant === 0) {
    canvas.fillEllipse(0, 10, 18, 5, 'wood-dark');
    canvas.fillEllipse(1, 9, 16, 4, 'clear');
    canvas.vline(5, 8, 5, 'wood-dark');
    canvas.vline(12, 8, 5, 'wood-dark');
    canvas.fillEllipse(3, 3, 12, 6, 'wood');
    canvas.fillEllipse(3, 3, 12, 3, 'wood-light');
    canvas.fillPolygon([[11, 5], [14, 0], [17, 2], [17, 5], [14, 7]], 'wood');
    canvas.fillRect(15, 1, 2, 1, 'wood-light');
    canvas.fillRect(14, 2, 1, 1, 'eye');
    canvas.fillRect(12, 1, 2, 4, 'wood-dark');
    canvas.fillRect(0, 4, 3, 4, 'wood-dark');
    canvas.fillRect(7, 3, 4, 2, 'cloth-red');
    canvas.fillRect(7, 3, 4, 1, 'cloth-red-light');
  } else if (variant === 1) {
    canvas.fillEllipse(0, 11, 18, 4, 'cloth-blue-dark');
    canvas.fillEllipse(1, 10, 16, 3, 'clear');
    canvas.vline(6, 9, 4, 'cloth-blue-dark');
    canvas.vline(11, 9, 4, 'cloth-blue-dark');
    canvas.fillEllipse(2, 3, 14, 8, 'cloth-blue');
    canvas.fillEllipse(3, 4, 10, 6, 'sky');
    canvas.fillEllipse(2, 3, 14, 3, 'cloth-blue-light');
    canvas.fillPolygon([[14, 6], [18, 2], [18, 4], [16, 8]], 'cloth-blue');
    canvas.fillRect(5, 5, 2, 2, 'white');
    canvas.set(6, 5, 'eye');
    canvas.fillRect(8, 8, 5, 1, 'cloud');
  } else {
    canvas.fillRoundRect(2, 13, 14, 2, 1, 'gray');
    canvas.hline(3, 13, 12, 'silver');
    for (let y = 8; y < 13; y += 2) canvas.hline(7, y, 4, 'gray-dark');
    canvas.vline(8, 8, 5, 'slate');
    canvas.fillEllipse(2, 3, 13, 6, 'mustard');
    canvas.fillEllipse(2, 3, 13, 3, 'mustard-light');
    canvas.fillEllipse(11, 0, 6, 6, 'mustard');
    canvas.fillRect(12, 1, 1, 1, 'eye');
    canvas.fillRect(10, 0, 2, 3, 'cloth-red');
    canvas.fillRect(0, 4, 3, 2, 'cloth-red-dark');
    canvas.fillRect(6, 3, 4, 1, 'cloth-blue');
  }
  return canvas;
}

// A toy slide: a ladder on the left, a chute sloping down to the right.
function slide(variant) {
  const canvas = canvasOf(27, 18);
  const chuteTone = [['lamp', 'mustard-light', 'mustard'], ['sky', 'cloth-blue-light', 'cloth-blue'], ['leaf', 'leaf-light', 'leaf-dark']][variant];
  const frame = ['silver', 'gray', 'cloth-red'][variant];
  canvas.fillRoundRect(0, 2, 7, 3, 1, frame === 'cloth-red' ? 'cloth-red' : 'cloth-red');
  canvas.vline(0, 4, 14, frame);
  canvas.vline(6, 4, 14, frame);
  for (let y = 7; y < 18; y += 3) canvas.hline(1, y, 5, 'gray-dark');
  canvas.hline(0, 17, 7, 'slate');
  for (let x = 7; x < 27; x++) {
    const top = 3 + Math.floor(((x - 7) * 11) / 19);
    canvas.fillRect(x, top, 1, 3, chuteTone[1]);
    canvas.set(x, top + 2, chuteTone[2]);
  }
  canvas.vline(10, 6, 11, frame);
  canvas.vline(18, 10, 7, frame);
  canvas.hline(24, 17, 3, 'slate');
  if (variant === 2) canvas.fillRect(7, 3, 2, 1, 'white');
  return canvas;
}

function cot(variant) {
  const canvas = canvasOf(24, 9);
  const covers = [TONES.blue, TONES.red, TONES.leaf][variant];
  block(canvas, 0, 1, 7, 4, TONES.paper, 2);
  canvas.hline(1, 1, 5, 'white');
  if (variant === 1) {
    block(canvas, 6, 3, 18, 3, covers, 1);
    canvas.fillRect(10, 3, 1, 3, 'cloth-red-light');
    canvas.fillRect(15, 3, 1, 3, 'cloth-red-light');
  } else if (variant === 2) {
    block(canvas, 6, 3, 18, 3, covers, 1);
    canvas.hline(8, 4, 14, 'leaf-light');
  } else {
    block(canvas, 6, 3, 18, 3, covers, 1);
    canvas.hline(8, 4, 4, 'cloth-blue-light');
    canvas.hline(14, 4, 4, 'cloth-blue-light');
  }
  block(canvas, 0, 5, 24, 2, TONES.wood, 1);
  legs(canvas, [1, 22], 7, 2, 'wood-dark');
  if (variant === 2) {
    canvas.fillRect(0, 7, 24, 1, 'wood-dark');
    legs(canvas, [1, 22], 8, 1, 'wood-dark');
  }
  return canvas;
}

function toyBox(variant) {
  const canvas = canvasOf(15, 11);
  if (variant === 0) {
    canvas.fillRect(2, 0, 3, 4, 'lamp');
    canvas.fillEllipse(7, 0, 5, 5, 'cloth-blue');
    block(canvas, 0, 4, 15, 7, TONES.red, 1);
    canvas.fillRect(2, 6, 11, 1, 'mustard-light');
    canvas.fillRect(2, 8, 11, 1, 'cloth-red-dark');
  } else if (variant === 1) {
    canvas.fillEllipse(1, 0, 5, 5, 'leaf');
    canvas.fillRect(8, 1, 4, 3, 'cloth-red');
    block(canvas, 0, 4, 15, 7, TONES.wood, 1);
    canvas.fillRect(1, 5, 13, 1, 'wood-dark');
    canvas.fillRect(5, 7, 5, 2, 'lamp');
  } else {
    canvas.fillRoundRect(1, 0, 6, 5, 2, 'dusk');
    canvas.fillRect(10, 0, 3, 5, 'sky');
    block(canvas, 0, 4, 15, 7, TONES.blue, 3);
    canvas.fillRect(3, 6, 9, 1, 'cloth-blue-light');
    canvas.fillRect(6, 7, 3, 2, 'white');
  }
  return canvas;
}

function blockStack(variant) {
  const canvas = canvasOf(9, 9);
  if (variant === 0) {
    block(canvas, 3, 0, 3, 3, TONES.mustard, 1);
    block(canvas, 1, 3, 3, 3, TONES.red, 1);
    block(canvas, 5, 3, 3, 3, TONES.blue, 1);
    block(canvas, 0, 6, 4, 3, TONES.blue, 1);
    block(canvas, 4, 6, 5, 3, TONES.leaf, 1);
  } else if (variant === 1) {
    block(canvas, 2, 0, 5, 3, TONES.red, 1);
    block(canvas, 1, 3, 7, 3, TONES.mustard, 1);
    block(canvas, 0, 6, 9, 3, TONES.blue, 1);
    canvas.fillRect(4, 1, 1, 1, 'white');
    canvas.fillRect(3, 4, 3, 1, 'white');
  } else {
    canvas.fillPolygon([[4, 0], [8, 4], [0, 4]], 'cloth-red');
    canvas.fillRect(4, 1, 1, 2, 'cloth-red-light');
    block(canvas, 0, 4, 4, 5, TONES.mustard, 1);
    block(canvas, 4, 4, 5, 5, TONES.leaf, 1);
    canvas.fillRect(1, 6, 2, 1, 'white');
    canvas.fillRect(6, 6, 2, 1, 'white');
  }
  return canvas;
}

// A stuffed toy sitting up: a bear, a rabbit or an elephant. Not a person.
function teddy(variant) {
  const canvas = canvasOf(9, 11);
  if (variant === 0) {
    canvas.fillEllipse(0, 0, 4, 4, 'wood');
    canvas.fillEllipse(5, 0, 4, 4, 'wood');
    canvas.fillEllipse(1, 1, 7, 6, 'wood-light');
    canvas.fillEllipse(3, 4, 3, 2, 'cloud');
    canvas.set(3, 3, 'eye');
    canvas.set(5, 3, 'eye');
    canvas.set(4, 4, 'ink');
    canvas.fillEllipse(1, 6, 7, 5, 'wood-light');
    canvas.fillEllipse(3, 7, 3, 3, 'cloud');
    canvas.fillRect(0, 7, 2, 2, 'wood');
    canvas.fillRect(7, 7, 2, 2, 'wood');
  } else if (variant === 1) {
    canvas.fillRoundRect(1, 0, 2, 5, 1, 'cloud');
    canvas.fillRoundRect(5, 0, 2, 5, 1, 'cloud');
    canvas.fillRect(2, 1, 1, 3, 'cheek');
    canvas.fillRect(6, 1, 1, 3, 'cheek');
    canvas.fillEllipse(1, 3, 7, 5, 'white');
    canvas.set(3, 5, 'eye');
    canvas.set(5, 5, 'eye');
    canvas.set(4, 6, 'cheek');
    canvas.fillEllipse(1, 7, 7, 4, 'white');
    canvas.fillRect(1, 10, 2, 1, 'cloud');
    canvas.fillRect(6, 10, 2, 1, 'cloud');
  } else {
    canvas.fillEllipse(0, 1, 4, 5, 'cloth-blue');
    canvas.fillEllipse(5, 1, 4, 5, 'cloth-blue');
    canvas.fillEllipse(1, 1, 7, 6, 'sky');
    canvas.fillRect(4, 5, 1, 4, 'sky');
    canvas.set(3, 3, 'eye');
    canvas.set(5, 3, 'eye');
    canvas.fillEllipse(1, 6, 7, 5, 'sky');
    canvas.fillRect(2, 9, 2, 2, 'cloth-blue');
    canvas.fillRect(5, 9, 2, 2, 'cloth-blue');
  }
  return canvas;
}

function cubbyShelf(variant) {
  const canvas = canvasOf(24, 24);
  const tones = [TONES.wood, TONES.paper, TONES.blue][variant];
  canvas.fillRoundRect(0, 0, 24, 24, 1, tones[2]);
  canvas.hline(0, 0, 24, tones[0]);
  const cols = variant === 1 ? 2 : 3;
  const rows = 3;
  const cellWidth = Math.floor(22 / cols);
  const cellHeight = 7;
  let color = 0;
  for (let row = 0; row < rows; row++) {
    for (let col = 0; col < cols; col++) {
      const x = 1 + col * cellWidth;
      const y = 1 + row * 8;
      const width = cellWidth - 1;
      canvas.fillRect(x, y + 1, width, cellHeight - 1, 'charcoal');
      canvas.fillRect(x, y + 1, width, 1, 'slate');
      const tint = BRIGHT[color++ % BRIGHT.length];
      if (variant === 2) {
        canvas.fillRect(x + 1, y + 3, width - 2, 4, tint);
        canvas.hline(x + 1, y + 3, width - 2, 'white');
      } else {
        canvas.fillRoundRect(x + 1, y + 3, width - 2, 4, 1, tint);
        canvas.set(x + 1, y + 3, 'white');
      }
    }
  }
  return canvas;
}

function pictureBooks(variant) {
  const canvas = canvasOf(18, 24);
  const frame = [TONES.wood, TONES.mustard, TONES.leaf][variant];
  canvas.fillRoundRect(0, 0, 18, 24, 1, frame[2]);
  canvas.hline(0, 0, 18, frame[0]);
  const heights = [5, 4, 5, 4, 5, 3, 5, 4];
  for (let shelf = 0; shelf < 3; shelf++) {
    const base = 7 + shelf * 8;
    canvas.fillRect(1, base - 6, 16, 7, 'charcoal');
    canvas.fillRect(0, base + 1, 18, 1, frame[1]);
    for (let i = 0; i < 8; i++) {
      const h = heights[(i + shelf * 3) % heights.length] + (variant === 1 && i % 3 === 0 ? 1 : 0);
      const tint = BRIGHT[(i + shelf * 2) % BRIGHT.length];
      if (variant === 2 && i % 2) {
        canvas.fillRect(2 + i * 2, base - 2, 2, 2, tint);
      } else {
        canvas.fillRect(2 + i * 2, base - h, 2, h, tint);
        canvas.set(2 + i * 2, base - h, 'white');
      }
    }
  }
  return canvas;
}

function toyKitchen(variant) {
  const canvas = canvasOf(21, 21);
  const tones = [TONES.blue, TONES.red, TONES.mustard][variant];
  const trim = ['white', 'white', 'cloud'][variant];
  canvas.fillRoundRect(2, 0, 8, 7, 3, 'charcoal');
  canvas.fillRoundRect(3, 1, 6, 5, 2, 'cloud');
  canvas.set(6, 3, 'charcoal');
  canvas.fillRect(5, 2, 2, 1, 'charcoal');
  canvas.vline(16, 0, 9, 'silver');
  canvas.fillRect(14, 2, 5, 1, 'silver');
  canvas.fillRect(15, 3, 1, 3, 'cloth-red');
  canvas.fillRect(17, 3, 1, 3, 'lamp');
  block(canvas, 0, 8, 21, 13, tones, 2);
  canvas.fillRect(1, 7, 19, 2, trim);
  canvas.fillRect(2, 11, 8, 8, 'charcoal');
  canvas.fillRect(3, 12, 6, 6, 'glass');
  canvas.fillRect(3, 12, 2, 6, 'sky-light');
  canvas.fillRect(12, 11, 7, 3, tones[0]);
  canvas.fillRect(13, 12, 1, 1, 'white');
  canvas.fillRect(16, 12, 1, 1, 'white');
  canvas.fillRect(12, 15, 7, 4, tones[2]);
  canvas.fillRect(14, 16, 3, 1, 'silver');
  return canvas;
}

function easel(variant) {
  const canvas = canvasOf(15, 23);
  const wood = [TONES.wood, TONES.mustard, TONES.blue][variant];
  canvas.fillRoundRect(0, 0, 15, 15, 1, wood[1]);
  canvas.hline(0, 0, 15, wood[0]);
  canvas.fillRect(1, 1, 13, 12, 'white');
  const picture = [
    () => {
      canvas.fillEllipse(3, 2, 4, 4, 'lamp');
      canvas.fillRect(2, 8, 11, 3, 'leaf');
      canvas.fillRect(9, 4, 4, 4, 'cloth-red');
      canvas.fillPolygon([[9, 4], [11, 2], [13, 4]], 'cloth-blue');
    },
    () => {
      canvas.fillRect(2, 8, 11, 3, 'sky');
      canvas.fillEllipse(4, 3, 7, 6, 'leaf');
      canvas.fillRect(7, 6, 1, 4, 'wood');
      canvas.fillEllipse(10, 2, 3, 3, 'lamp');
    },
    () => {
      canvas.fillEllipse(2, 2, 6, 6, 'cloth-red');
      canvas.fillEllipse(7, 5, 6, 6, 'cloth-blue');
      canvas.fillEllipse(5, 3, 4, 4, 'lamp');
    },
  ][variant];
  picture();
  canvas.fillRect(0, 15, 15, 2, wood[0]);
  canvas.fillRect(2, 15, 1, 1, 'cloth-red');
  canvas.fillRect(5, 15, 1, 1, 'lamp');
  canvas.fillRect(8, 15, 1, 1, 'cloth-blue');
  canvas.vline(2, 17, 6, wood[2]);
  canvas.vline(12, 17, 6, wood[2]);
  canvas.vline(7, 17, 6, wood[2]);
  canvas.hline(2, 21, 11, wood[1]);
  return canvas;
}

// Hooks with small coats over a bench with boots.
function coatBench(variant) {
  const canvas = canvasOf(24, 24);
  const wood = [TONES.wood, TONES.paper, TONES.mustard][variant];
  canvas.fillRoundRect(0, 0, 24, 3, 1, wood[1]);
  canvas.hline(0, 0, 24, wood[0]);
  const coats = [
    [2, TONES.red],
    [9, TONES.blue],
    [16, TONES.mustard],
  ];
  coats.forEach(([left, tones], index) => {
    canvas.fillRect(left + 2, 3, 2, 1, 'silver');
    const length = variant === 1 && index === 1 ? 7 : 9;
    block(canvas, left, 4, 6, length, tones, 2);
    canvas.fillRect(left + 2, 4, 2, 2, 'cloud');
    canvas.vline(left + 3, 6, length - 2, tones[0]);
    canvas.fillRect(left + 1, 10, 1, 2, tones[2]);
  });
  block(canvas, 0, 15, 24, 3, wood, 1);
  legs(canvas, [1, 2, 21, 22], 18, 6, wood[2]);
  block(canvas, 4, 21, 5, 3, TONES.navy, 1);
  block(canvas, 12, 21, 5, 3, TONES.red, 1);
  canvas.set(5, 21, 'white');
  canvas.set(13, 21, 'white');
  return canvas;
}

function paper(canvas, left, top, width, height, tint, accent) {
  canvas.fillRect(left, top, width, height, 'white');
  canvas.hline(left, top + height - 1, width, 'cloud');
  canvas.fillRect(left + 1, top + 2, width - 2, 2, tint);
  canvas.fillRect(left + 1, top + 5, Math.max(1, width - 4), 1, accent);
  canvas.set(left + Math.floor(width / 2), top, 'cloth-red');
}

function kidsDrawings(variant) {
  const canvas = canvasOf(21, 12);
  if (variant === 0) {
    paper(canvas, 0, 3, 6, 8, 'sky', 'leaf');
    paper(canvas, 7, 0, 7, 10, 'lamp', 'cloth-red');
    paper(canvas, 15, 4, 6, 8, 'leaf', 'cloth-blue');
  } else if (variant === 1) {
    canvas.fillRoundRect(0, 1, 21, 10, 1, 'wood-dark');
    canvas.fillRect(1, 2, 19, 8, 'white');
    canvas.fillEllipse(3, 3, 5, 5, 'lamp');
    canvas.fillRect(8, 7, 11, 2, 'leaf');
    canvas.fillEllipse(11, 3, 6, 5, 'cloth-blue');
    canvas.fillRect(2, 9, 17, 1, 'cloud');
  } else {
    paper(canvas, 1, 1, 8, 7, 'cheek', 'cloth-blue');
    paper(canvas, 11, 3, 8, 8, 'sky-light', 'cloth-red');
    canvas.vline(10, 0, 2, 'silver');
    canvas.set(9, 2, 'silver');
  }
  return canvas;
}

function alphabetBanner(variant) {
  const canvas = canvasOf(29, 8);
  canvas.hline(0, 0, 29, 'silver');
  const letters = [
    ['.w.', 'w.w', 'www', 'w.w'],
    ['ww.', 'w.w', 'ww.', 'www'],
    ['.ww', 'w..', 'w..', '.ww'],
    ['ww.', 'w.w', 'w.w', 'ww.'],
    ['www', 'ww.', 'ww.', 'www'],
  ];
  const count = variant === 1 ? 4 : 5;
  const step = variant === 1 ? 7 : 6;
  for (let index = 0; index < count; index++) {
    const left = 1 + index * step;
    const tint = BRIGHT[(index + variant) % BRIGHT.length];
    if (variant === 2) {
      canvas.fillEllipse(left, 1, 5, 6, tint);
    } else {
      block(canvas, left, 1, variant === 1 ? 6 : 5, 6, TONES[{ 'cloth-red': 'red', lamp: 'mustard', leaf: 'leaf', sky: 'blue', 'cloth-blue': 'blue', dusk: 'mustard' }[tint]], 1);
    }
    const glyph = letters[index % letters.length];
    for (let y = 0; y < 4; y++) {
      for (let x = 0; x < 3; x++) {
        if (glyph[y][x] === 'w') canvas.set(left + 1 + x + (variant === 1 ? 1 : 0), 2 + y, 'white');
      }
    }
  }
  return canvas;
}

function bunting(variant) {
  const canvas = canvasOf(26, 6);
  canvas.hline(0, 0, 26, 'slate');
  if (variant === 0) {
    [1, 7, 13, 19].forEach((left, index) => {
      const color = BRIGHT[index % BRIGHT.length];
      canvas.fillPolygon([[left, 1], [left + 6, 1], [left + 3, 6]], color);
      canvas.hline(left, 1, 6, 'white');
    });
  } else if (variant === 1) {
    [0, 5, 10, 15, 20].forEach((left, index) => {
      canvas.fillRect(left + 1, 1, 4, 4, BRIGHT[(index + 2) % BRIGHT.length]);
      canvas.set(left + 1, 1, 'white');
      canvas.set(left + 4, 4, 'cloth-red-dark');
    });
  } else {
    [1, 7, 13, 19].forEach((left, index) => {
      canvas.fillEllipse(left, 1, 5, 5, BRIGHT[(index * 2) % BRIGHT.length]);
      canvas.set(left + 1, 2, 'white');
      canvas.vline(left + 2, 0, 1, 'silver');
    });
  }
  return canvas;
}

function rainbow(variant) {
  const canvas = canvasOf(21, 11);
  const bands = ['cloth-red', 'dusk', 'lamp', 'leaf', 'sky'];
  const count = variant === 1 ? 4 : 5;
  const radius = 10.5;
  for (let y = 0; y < 11; y++) {
    for (let x = 0; x < 21; x++) {
      const dist = Math.hypot(x + 0.5 - 10.5, y + 0.5 - 10.5);
      const band = Math.floor(radius - dist);
      if (dist > radius || band >= count) continue;
      const colors = variant === 2 ? ['cloth-red', 'lamp', 'sky', 'white', 'cloud'] : bands;
      canvas.set(x, y, colors[band]);
    }
  }
  const cloud = variant === 1 ? 'cloud' : 'white';
  canvas.fillEllipse(0, 7, 7, 4, cloud);
  canvas.fillEllipse(3, 8, 5, 3, cloud);
  canvas.fillEllipse(14, 7, 7, 4, cloud);
  canvas.fillEllipse(12, 8, 5, 3, cloud);
  canvas.hline(2, 10, 14, cloud);
  canvas.hline(2, 10, 4, cloud);
  canvas.hline(15, 10, 4, cloud);
  return canvas;
}

export function daycareProps() {
  return {
    'kids-table': three(kidsTable),
    'play-mat': three(playMat),
    'rocking-horse': three(rockingHorse),
    slide: three(slide),
    cot: three(cot),
    'toy-box': three(toyBox),
    'block-stack': three(blockStack),
    teddy: three(teddy),
    'cubby-shelf': three(cubbyShelf),
    'picture-books': three(pictureBooks),
    'toy-kitchen': three(toyKitchen),
    easel: three(easel),
    'coat-bench': three(coatBench),
    'kids-drawings': three(kidsDrawings),
    'alphabet-banner': three(alphabetBanner),
    bunting: three(bunting),
    rainbow: three(rainbow),
    clock: three(wallClock),
  };
}

export const daycareGroup = {
  name: 'daycare',
  draw() {
    return propSprites('daycare', daycareProps(), [[18, 11]]);
  },
};
