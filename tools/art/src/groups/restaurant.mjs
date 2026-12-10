import { PixelCanvas } from '../canvas.mjs';
import { TONES, solid } from '../units/fittings.mjs';
import { restaurantLook } from '../units/food.mjs';
import { closedShopOverlay } from '../units/storefront.mjs';
import { propSprites } from './office.mjs';

// Restaurant props, placed by the client on top of the bare shop (units/restaurant/empty_day).
// Looks: `idle` is the restaurant open with the tables laid, `busy` is the restaurant serving
// (plates and wine on the tables, candles lit). Diners and staff walk in as people, never as
// part of a prop. The overlay `restaurant/overlay/closed` is the unlit sign and the shutter.
// Every kind has three variants that differ in shape or material. The sizes here must match
// InteriorSpecs.Restaurant in apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.
// The small drawing helpers at the top are shared by the fast food, retail and lounge groups.

export { TONES, solid };

export function cv(width, height) {
  return new PixelCanvas(width, height);
}

/**
 * Three variants of a kind. `draw(variant, busy, look)` returns one canvas; it is called once
 * for each look, so the body is the same in every look of a variant.
 */
export function variants(draw, looks = ['idle']) {
  return [0, 1, 2].map((variant) =>
    Object.fromEntries(looks.map((look) => [look, draw(variant, look === 'busy', look)])),
  );
}

const r = Math.round;

// A rounded block with an optional lighter rim on the top row.
export function block(canvas, left, top, width, height, tones, radius = 1) {
  solid(canvas, left, top, width, height, tones, radius);
}

// Two legs of one color, `thick` wide, at the left and right ends of a span.
export function legs(canvas, left, width, top, bottom, color, thick = 1) {
  canvas.fillRect(left, top, thick, bottom - top, color);
  canvas.fillRect(left + width - thick, top, thick, bottom - top, color);
}

const BOOK_COLORS = [
  'cloth-red',
  'cloth-blue',
  'leaf',
  'mustard',
  'cloud',
  'wood-light',
  'navy',
  'cloth-red-dark',
  'leaf-dark',
  'cloth-blue-light',
];

// A row of books standing on `bottom` (the row under them), at most `maxHeight` tall.
export function books(canvas, left, bottom, width, maxHeight, seed = 0) {
  let x = left;
  let i = seed;
  while (x < left + width) {
    const w = Math.min(1 + ((i * 7 + 3) % 2), left + width - x);
    const h = Math.max(3, maxHeight - ((i * 5) % 3));
    const color = BOOK_COLORS[(i * 3 + seed) % BOOK_COLORS.length];
    canvas.fillRect(x, bottom - h, w, h, color);
    if (w > 1) canvas.set(x, bottom - h, 'white');
    x += w;
    i++;
  }
}

export function plate(canvas, x, y) {
  canvas.hline(x, y, 4, 'white');
  canvas.hline(x + 1, y + 1, 2, 'cloud');
}

export function bottle(canvas, x, top, height, color) {
  canvas.fillRect(x, top + 2, 3, height - 2, color);
  canvas.fillRect(x + 1, top, 1, 2, color);
  canvas.set(x, top + 2, 'white');
}

// A glass, 2 wide and 3 tall, with the drink color in the lower two rows.
export function tumbler(canvas, x, top, drink = 'glass') {
  canvas.set(x, top, 'white');
  canvas.set(x + 1, top, 'white');
  canvas.fillRect(x, top + 1, 2, 2, drink);
}

// A flame over a one pixel wick; lit shows the glow.
export function candle(canvas, x, top, lit) {
  canvas.fillRect(x, top + 2, 2, 2, 'cloud');
  canvas.set(x, top + 2, 'white');
  if (lit) {
    canvas.set(x, top, 'lamp-glow');
    canvas.set(x, top + 1, 'lamp');
    canvas.set(x + 1, top + 1, 'lamp');
  }
}

// Hands of a clock of any size, from the middle of the face.
function hands(canvas, cx, cy, length) {
  canvas.vline(cx, cy - length, length + 1, 'ink');
  canvas.hline(cx, cy, length, 'ink');
}

/** A round, square or wooden wall clock, 9 by 9. */
export function clockProp(variant) {
  const canvas = cv(9, 9);
  if (variant === 0) {
    canvas.fillEllipse(0, 0, 9, 9, 'wood-dark');
    canvas.fillEllipse(1, 1, 7, 7, 'white');
    canvas.fillEllipse(0, 0, 9, 9, 'wood-dark');
    canvas.fillEllipse(1, 1, 7, 7, 'white');
    canvas.set(4, 1, 'gray');
    canvas.set(4, 7, 'gray');
    canvas.set(1, 4, 'gray');
    canvas.set(7, 4, 'gray');
    hands(canvas, 4, 4, 2);
  } else if (variant === 1) {
    block(canvas, 0, 0, 9, 9, TONES.dark, 1);
    canvas.fillRect(1, 1, 7, 7, 'cloud');
    canvas.fillRect(1, 1, 7, 1, 'white');
    canvas.set(4, 2, 'gray');
    canvas.set(4, 6, 'gray');
    canvas.set(2, 4, 'gray');
    canvas.set(6, 4, 'gray');
    hands(canvas, 4, 4, 2);
  } else {
    canvas.fillEllipse(0, 0, 9, 9, 'mustard-dark');
    canvas.fillEllipse(1, 1, 7, 7, 'mustard');
    canvas.fillEllipse(2, 2, 5, 5, 'white');
    canvas.set(4, 2, 'gray');
    canvas.set(4, 6, 'gray');
    hands(canvas, 4, 4, 1);
    canvas.set(4, 2, 'ink');
    canvas.set(4, 3, 'ink');
    canvas.set(5, 4, 'ink');
    canvas.set(6, 4, 'ink');
  }
  return canvas;
}

/** A potted plant `width` by `height`: leafy bush, spiky blades or a fern, in three pots. */
export function plantProp(width, height, variant) {
  const canvas = cv(width, height);
  const potHeight = Math.max(5, r(height * 0.3));
  const foliage = height - potHeight + 1;
  const dark = 'leaf-dark';
  const wide = (n) => r(width * n);
  const tall = (n) => r(foliage * n);
  if (variant === 0) {
    canvas.fillEllipse(0, tall(0.35), wide(0.55), tall(0.6), dark);
    canvas.fillEllipse(wide(0.45), tall(0.35), wide(0.55), tall(0.6), dark);
    canvas.fillEllipse(wide(0.1), 0, wide(0.5), tall(0.65), 'leaf');
    canvas.fillEllipse(wide(0.4), tall(0.05), wide(0.5), tall(0.6), 'leaf');
    canvas.fillEllipse(wide(0.2), tall(0.3), wide(0.6), tall(0.65), 'leaf');
    canvas.fillEllipse(wide(0.2), tall(0.06), wide(0.25), tall(0.3), 'leaf-light');
  } else if (variant === 1) {
    const blades = [
      [0.05, 0.1, 0.45],
      [0.25, 0.3, 0.15],
      [0.4, 0.5, 0.0],
      [0.6, 0.7, 0.25],
      [0.8, 0.95, 0.5],
    ];
    blades.forEach(([from, tip, topAt], index) => {
      const x0 = r(width * from);
      const color = index % 2 === 0 ? 'leaf' : dark;
      canvas.fillPolygon(
        [
          [x0, foliage],
          [x0 + 3, foliage],
          [r(width * tip), r(foliage * topAt)],
        ],
        color,
      );
      canvas.vline(x0 + 1, r(foliage * (topAt + 0.35)), r(foliage * (0.65 - topAt)), 'leaf-light');
    });
  } else {
    const cx = r(width / 2);
    canvas.vline(cx, tall(0.35), foliage - tall(0.35), dark);
    const fronds = [
      [[cx, tall(0.5)], [0, tall(0.3)], [1, tall(0.62)], 'leaf'],
      [[cx + 1, tall(0.5)], [width, tall(0.3)], [width - 1, tall(0.62)], 'leaf'],
      [[cx, tall(0.8)], [0, tall(0.62)], [1, foliage - 1], dark],
      [[cx + 1, tall(0.8)], [width, tall(0.62)], [width - 1, foliage - 1], dark],
      [[cx - 1, tall(0.5)], [cx + 2, 0], [cx + 3, tall(0.5)], 'leaf'],
    ];
    for (const [a, b, c, color] of fronds) canvas.fillPolygon([a, b, c], color);
    canvas.fillEllipse(cx - 1, tall(0.05), 3, tall(0.4), 'leaf-light');
  }
  const potTones = [TONES.paper, TONES.blue, TONES.wood][variant];
  const potTop = height - potHeight;
  const inset = variant === 1 ? 3 : 2;
  block(canvas, inset, potTop, width - inset * 2, potHeight, potTones, 1);
  canvas.hline(inset - 1, potTop, width - inset * 2 + 2, potTones[0]);
  if (variant === 2) canvas.hline(inset, potTop + 2, width - inset * 2, potTones[2]);
  return canvas;
}

function frame(canvas, left, top, width, height, edge, inner) {
  canvas.fillRect(left, top, width, height, edge);
  canvas.fillRect(left + 1, top + 1, width - 2, height - 2, inner);
}

/** A framed picture: a landscape, an abstract or a sunset, in a wood, black or gold frame. */
export function paintingProp(width, height, variant) {
  const canvas = cv(width, height);
  const edges = ['wood-dark', 'charcoal', 'mustard-dark'];
  frame(canvas, 0, 0, width, height, edges[variant], 'cloud');
  const iw = width - 4;
  const ih = height - 4;
  canvas.fillRect(2, 2, iw, ih, 'cloud');
  const left = 2;
  const top = 2;
  if (variant === 0) {
    canvas.fillRect(left, top, iw, ih, 'sky-light');
    canvas.fillRect(left, top, iw, r(ih * 0.3), 'sky');
    canvas.fillEllipse(left + r(iw * 0.65), top + 1, Math.max(2, r(iw * 0.2)), Math.max(2, r(ih * 0.3)), 'lamp-glow');
    canvas.fillEllipse(left - 2, top + r(ih * 0.5), r(iw * 0.7), ih, 'leaf');
    canvas.fillEllipse(left + r(iw * 0.35), top + r(ih * 0.62), r(iw * 0.8), ih, 'leaf-dark');
  } else if (variant === 1) {
    canvas.fillRect(left, top, iw, ih, 'white');
    canvas.fillEllipse(left + 1, top + 1, r(iw * 0.4), r(iw * 0.4), 'mustard');
    canvas.fillRect(left + r(iw * 0.5), top + 1, r(iw * 0.4), r(ih * 0.45), 'cloth-red');
    canvas.fillRect(left + 1, top + r(ih * 0.6), iw - 2, Math.max(1, r(ih * 0.18)), 'cloth-blue');
    canvas.hline(left + 1, top + ih - 1, r(iw * 0.6), 'charcoal');
  } else {
    canvas.fillRect(left, top, iw, ih, 'dusk');
    canvas.fillRect(left, top, iw, r(ih * 0.35), 'cloth-red-light');
    canvas.fillEllipse(left + r(iw * 0.3), top + r(ih * 0.25), Math.max(3, r(iw * 0.3)), Math.max(3, r(iw * 0.3)), 'lamp');
    canvas.fillEllipse(left - 3, top + r(ih * 0.62), r(iw * 0.8), ih, 'charcoal');
    canvas.fillEllipse(left + r(iw * 0.4), top + r(ih * 0.7), r(iw * 0.8), ih, 'navy');
  }
  canvas.hline(1, 1, width - 2, variant === 2 ? 'mustard-light' : 'wood');
  return canvas;
}

/** A wall mirror: a framed rectangle, an oval or an arch. */
export function mirrorProp(width, height, variant) {
  const canvas = cv(width, height);
  const edge = ['wood', 'mustard', 'charcoal'][variant];
  const rim = ['wood-light', 'mustard-light', 'slate'][variant];
  if (variant === 0) {
    canvas.fillRect(0, 0, width, height, edge);
    canvas.hline(0, 0, width, rim);
    canvas.fillRect(1, 1, width - 2, height - 2, 'glass');
  } else if (variant === 1) {
    canvas.fillEllipse(0, 0, width, height, edge);
    canvas.fillEllipse(1, 1, width - 2, height - 2, 'glass');
  } else {
    const arch = r(width / 2);
    canvas.fillRoundRect(0, 0, width, arch * 2, arch, edge);
    canvas.fillRect(0, arch, width, height - arch, edge);
    canvas.fillRoundRect(1, 1, width - 2, arch * 2 - 2, arch - 1, 'glass');
    canvas.fillRect(1, arch, width - 2, height - arch - 1, 'glass');
  }
  const gx = Math.max(2, r(width * 0.3));
  canvas.vline(gx, 2, Math.max(2, r(height * 0.3)), 'white');
  canvas.vline(gx + 1, 3, Math.max(1, r(height * 0.15)), 'sky-light');
  return canvas;
}

/** A wall light: a shade lamp, a candle sconce or a globe. `lit` shows the glow. */
export function sconceProp(width, height, variant, lit) {
  const canvas = cv(width, height);
  const cx = Math.floor((width - 1) / 2);
  const wide = width % 2 === 1 ? 3 : 4;
  const left = cx - Math.floor((wide - 1) / 2);
  const bracket = 'wood-dark';
  if (variant === 0) {
    const shade = Math.max(3, height - 4);
    canvas.fillPolygon(
      [[left + 1, 0], [left + wide - 1, 0], [left + wide + 1, shade], [left - 1, shade]],
      lit ? 'lamp-glow' : 'cloud',
    );
    canvas.hline(left - 1, shade - 1, wide + 2, lit ? 'lamp' : 'silver');
    canvas.vline(cx, shade, height - shade, bracket);
    canvas.hline(left - 1, height - 1, wide + 2, bracket);
  } else if (variant === 1) {
    const flame = lit ? 2 : 0;
    canvas.fillRect(cx, flame, 2, 3, 'cloud');
    canvas.set(cx, flame, 'white');
    if (lit) {
      canvas.set(cx, 0, 'lamp-glow');
      canvas.set(cx, 1, 'lamp');
      canvas.set(cx + 1, 1, 'lamp');
    }
    canvas.fillRect(left - 1, flame + 3, wide + 2, 1, 'mustard');
    canvas.vline(cx, flame + 4, Math.max(1, height - flame - 5), 'mustard-dark');
    canvas.hline(left - 1, height - 1, wide + 2, 'mustard-dark');
  } else {
    const globe = Math.max(4, height - 3);
    canvas.fillEllipse(left - 1, 0, wide + 2, globe, lit ? 'lamp-glow' : 'cloud');
    if (lit) canvas.fillEllipse(left, 1, wide, Math.max(1, globe - 2), 'lamp');
    if (lit) canvas.fillEllipse(left, 1, 2, 2, 'lamp-glow');
    canvas.hline(left, globe, wide, 'mustard-dark');
    canvas.vline(cx, globe + 1, height - globe - 1, bracket);
    canvas.hline(left, height - 1, wide, bracket);
  }
  return canvas;
}

/** A poster or small notice, `width` by `height`, in one of three layouts. */
export function posterProp(width, height, variant, accent = 'cloth-red') {
  const canvas = cv(width, height);
  if (variant === 0) {
    frame(canvas, 0, 0, width, height, 'charcoal', 'white');
    canvas.fillRect(2, 2, width - 4, r(height * 0.5), accent);
    canvas.hline(2, height - 4, width - 4, 'gray');
    canvas.hline(2, height - 3, r(width * 0.5), 'silver');
  } else if (variant === 1) {
    canvas.fillRect(0, 0, width, height, 'mustard-light');
    canvas.fillRect(0, height - 1, width, 1, 'mustard');
    canvas.fillEllipse(2, 2, width - 4, r(height * 0.5), accent);
    canvas.hline(2, height - 3, width - 4, 'charcoal');
    canvas.set(0, 0, 'cloud');
    canvas.set(width - 1, 0, 'cloud');
  } else {
    canvas.fillRect(0, 0, width, height, 'cloud');
    canvas.hline(0, 0, width, 'white');
    canvas.fillRect(2, 2, r(width * 0.45), height - 5, 'cloth-blue');
    canvas.fillRect(r(width * 0.45) + 3, 2, width - r(width * 0.45) - 5, 2, accent);
    canvas.hline(r(width * 0.45) + 3, 6, width - r(width * 0.45) - 5, 'gray');
    canvas.hline(r(width * 0.45) + 3, 8, width - r(width * 0.45) - 6, 'silver');
    canvas.set(width - 1, height - 1, 'silver');
  }
  return canvas;
}

// A chair seen from the side, `faceRight` toward the table. 6 wide and 11 tall.
function sideChair(canvas, left, top, faceRight, variant) {
  const wood = [TONES.wood, TONES.metal, TONES.wood][variant];
  const cushion = [TONES.red, TONES.blue, TONES.mustard][variant];
  const back = faceRight ? left : left + 4;
  const legBack = faceRight ? left : left + 5;
  const legFront = faceRight ? left + 5 : left;
  canvas.fillRect(back, top, 2, 7, wood[1]);
  canvas.set(back, top, wood[0]);
  canvas.fillRect(back + (faceRight ? 1 : 0), top + 1, 1, 6, wood[2]);
  block(canvas, left, top + 6, 6, 2, cushion, 0);
  canvas.fillRect(legBack, top + 8, 1, 3, wood[2]);
  canvas.fillRect(legFront, top + 8, 1, 3, wood[2]);
}

// A table with a chair on each side, `tableWidth` wide, plus settings for `busy`.
function diningTable(width, variant, busy, guests) {
  const canvas = cv(width, 14);
  const tableWidth = width - 12;
  const left = 6;
  const cloth = [TONES.paper, TONES.wood, TONES.stone][variant];
  const lit = busy;
  sideChair(canvas, 0, 3, true, variant);
  sideChair(canvas, width - 6, 3, false, variant);
  if (guests > 2) {
    canvas.fillRect(left + 3, 0, 2, 5, 'wood-dark');
    canvas.fillRect(left + tableWidth - 5, 0, 2, 5, 'wood-dark');
    canvas.hline(left + 3, 0, 2, 'wood');
    canvas.hline(left + tableWidth - 5, 0, 2, 'wood');
  }
  if (variant === 0) {
    // Cloth to the knee, with a red band.
    block(canvas, left, 6, tableWidth, 2, cloth, 1);
    canvas.fillRect(left + 1, 8, tableWidth - 2, 3, cloth[1]);
    canvas.fillRect(left + 1, 8, tableWidth - 2, 1, cloth[2]);
    canvas.hline(left + 1, 10, tableWidth - 2, 'cloth-red');
    canvas.fillRect(left + r(tableWidth / 2) - 1, 11, 2, 3, 'wood-dark');
  } else if (variant === 1) {
    // A wood table with a runner and four legs.
    block(canvas, left, 6, tableWidth, 3, cloth, 1);
    canvas.hline(left + 3, 7, tableWidth - 6, 'cloth-red-dark');
    legs(canvas, left + 1, tableWidth - 2, 9, 14, cloth[2], 2);
  } else {
    // A stone top on one stem.
    canvas.fillEllipse(left, 5, tableWidth, 4, cloth[1]);
    canvas.hline(left + 2, 5, tableWidth - 4, cloth[0]);
    canvas.fillRect(left + r(tableWidth / 2) - 1, 9, 2, 4, 'charcoal');
    canvas.fillEllipse(left + r(tableWidth / 2) - 3, 12, 6, 2, 'charcoal');
  }
  const mid = left + r(tableWidth / 2) - 1;
  const settings = guests > 2 ? [left + 3, left + tableWidth - 7] : [left + 2, left + tableWidth - 6];
  for (const x of settings) plate(canvas, x, 5 - (variant === 2 ? 0 : 0));
  candle(canvas, mid, 1, lit);
  if (busy) {
    tumbler(canvas, mid - 3, 3, 'cloth-red');
    tumbler(canvas, mid + 3, 3, 'cloth-red');
    canvas.set(settings[0] + 1, 4, 'dusk');
    canvas.set(settings[1] + 2, 4, 'leaf');
  }
  return canvas;
}

function tableForTwo() {
  return variants((variant, busy) => diningTable(30, variant, busy, 2), ['idle', 'busy']);
}

function tableForFour() {
  return variants((variant, busy) => diningTable(26, variant, busy, 4), ['idle', 'busy']);
}

// The counter with stools and bottles on the back shelf, 36 by 17.
function bar() {
  return variants((variant, busy) => {
    const canvas = cv(36, 17);
    const tones = [TONES.wood, TONES.dark, TONES.metal][variant];
    // Bottles stand on the counter.
    const colors = [
      ['leaf-dark', 'dusk', 'cloth-red', 'mustard'],
      ['cloth-blue', 'cloth-red-dark', 'lamp', 'leaf'],
      ['glass', 'cloth-red', 'white', 'mustard-dark'],
    ][variant];
    for (let i = 0; i < 6; i++) {
      bottle(canvas, 2 + i * 3, 0, 6 + (i % 2), colors[i % colors.length]);
    }
    if (variant === 1) {
      // A tap tower and two taps.
      canvas.fillRect(24, 2, 2, 5, 'silver');
      canvas.fillRect(22, 2, 6, 1, 'silver');
      canvas.fillRect(22, 3, 1, 2, 'gray');
      canvas.fillRect(27, 3, 1, 2, 'gray');
    } else if (variant === 2) {
      canvas.fillEllipse(23, 1, 8, 6, 'cloud');
      canvas.hline(24, 5, 6, 'silver');
    } else {
      canvas.fillRect(23, 2, 8, 5, 'wood-dark');
      canvas.fillRect(24, 3, 6, 3, 'cloud');
    }
    // The counter.
    block(canvas, 0, 7, 36, 3, tones, 1);
    canvas.hline(1, 7, 34, variant === 2 ? 'white' : tones[0]);
    canvas.fillRect(1, 10, 34, 4, tones[1]);
    canvas.fillRect(1, 10, 34, 1, tones[2]);
    canvas.hline(1, 13, 34, tones[2]);
    if (variant === 0) {
      for (let x = 5; x < 34; x += 7) canvas.vline(x, 11, 2, 'wood-dark');
    } else if (variant === 1) {
      canvas.hline(1, 11, 34, 'gray');
    } else {
      for (let x = 4; x < 34; x += 6) canvas.fillRect(x, 11, 3, 2, 'silver');
    }
    // A foot rail and three stools.
    canvas.hline(1, 14, 34, 'mustard');
    for (const x of [4, 15, 26]) {
      canvas.fillRoundRect(x, 10, 7, 3, 1, ['cloth-red', 'cloth-blue', 'mustard'][variant]);
      canvas.hline(x + 1, 10, 5, ['cloth-red-light', 'cloth-blue-light', 'mustard-light'][variant]);
      canvas.vline(x + 3, 13, 4, 'charcoal');
      canvas.hline(x + 1, 16, 5, 'charcoal');
    }
    if (busy) {
      tumbler(canvas, 6, 4, 'cloth-red');
      tumbler(canvas, 16, 4, 'dusk');
      tumbler(canvas, 28, 4, 'lamp');
      canvas.set(9, 6, 'lamp-glow');
    }
    return canvas;
  }, ['idle', 'busy']);
}

// A lectern for the host, 9 by 15.
function hostStand() {
  return variants((variant, busy) => {
    const canvas = cv(9, 15);
    const tones = [TONES.wood, TONES.dark, TONES.paper][variant];
    if (variant === 0) {
      // A slanted wooden lectern.
      canvas.fillPolygon([[0, 4], [9, 4], [9, 7], [0, 7]], tones[0]);
      canvas.hline(0, 4, 9, 'wood-light');
      block(canvas, 1, 7, 7, 7, tones, 1);
      canvas.fillRect(2, 9, 5, 3, 'wood-dark');
      canvas.hline(0, 14, 9, 'wood-dark');
      canvas.fillRect(2, 5, 4, 1, 'white');
    } else if (variant === 1) {
      // A narrow steel pedestal with a menu book.
      canvas.fillRect(2, 5, 5, 1, 'gray');
      canvas.fillPolygon([[1, 3], [8, 3], [8, 5], [1, 5]], 'cloth-red');
      canvas.hline(1, 3, 7, 'cloth-red-light');
      canvas.fillRect(4, 6, 1, 8, 'slate');
      canvas.fillEllipse(1, 13, 7, 2, 'charcoal');
      canvas.fillRect(3, 1, 3, 2, 'cloud');
    } else {
      // A podium in white with a base.
      block(canvas, 0, 5, 9, 9, tones, 1);
      canvas.hline(0, 5, 9, 'white');
      canvas.fillRect(3, 8, 3, 3, 'mustard');
      canvas.hline(3, 8, 3, 'mustard-light');
      canvas.fillRect(0, 14, 9, 1, 'silver');
      canvas.fillRect(2, 2, 5, 3, 'cloth-blue');
      canvas.hline(2, 2, 5, 'cloth-blue-light');
    }
    if (busy) {
      canvas.set(variant === 1 ? 6 : 1, 3, 'lamp-glow');
      canvas.set(variant === 1 ? 7 : 2, 2, 'lamp');
      canvas.set(variant === 1 ? 7 : 2, 3, 'lamp-glow');
    }
    return canvas;
  }, ['idle', 'busy']);
}

function keysRow(canvas, left, top, width) {
  canvas.hline(left, top, width, 'white');
  canvas.hline(left, top + 1, width, 'cloud');
  for (let x = left + 1; x < left + width - 1; x += 3) canvas.fillRect(x, top, 1, 1, 'ink');
}

// A piano, 27 by 18: a black grand with the lid up, a wood upright and a white baby grand.
function piano() {
  return variants((variant) => {
    const canvas = cv(27, 18);
    if (variant === 0) {
      canvas.fillPolygon([[2, 4], [24, 0], [26, 1], [26, 8], [3, 8]], 'slate');
      canvas.fillPolygon([[3, 5], [24, 1], [25, 2], [25, 6], [3, 7]], 'ink');
      canvas.fillRect(25, 0, 1, 1, 'ink');
      canvas.fillRoundRect(0, 7, 27, 4, 1, 'charcoal');
      canvas.hline(1, 7, 25, 'slate');
      canvas.fillRect(4, 8, 14, 3, 'charcoal');
      keysRow(canvas, 4, 9, 14);
      canvas.fillRect(2, 11, 3, 7, 'charcoal');
      canvas.fillRect(22, 11, 3, 7, 'charcoal');
      canvas.fillRect(11, 11, 3, 7, 'charcoal');
      canvas.hline(1, 17, 5, 'ink');
      canvas.hline(21, 17, 5, 'ink');
      canvas.set(2, 11, 'slate');
      canvas.set(22, 11, 'slate');
    } else if (variant === 1) {
      block(canvas, 0, 1, 27, 11, TONES.wood, 1);
      canvas.fillRect(2, 2, 23, 5, 'wood-dark');
      canvas.fillRect(3, 3, 21, 3, 'wood');
      canvas.fillRect(8, 3, 11, 3, 'cloud');
      canvas.hline(8, 3, 11, 'white');
      for (let x = 9; x < 19; x += 3) canvas.vline(x, 4, 2, 'wood-dark');
      canvas.fillRect(1, 8, 25, 3, 'wood-dark');
      keysRow(canvas, 4, 9, 19);
      canvas.fillRect(1, 12, 3, 6, 'wood-dark');
      canvas.fillRect(23, 12, 3, 6, 'wood-dark');
      canvas.hline(5, 12, 17, 'wood-dark');
      canvas.fillRect(11, 13, 5, 1, 'mustard');
    } else {
      canvas.fillPolygon([[2, 4], [24, 0], [26, 1], [26, 8], [3, 8]], 'silver');
      canvas.fillPolygon([[3, 5], [24, 1], [25, 2], [25, 6], [3, 7]], 'cloud');
      canvas.fillRoundRect(0, 7, 27, 4, 1, 'white');
      canvas.hline(0, 10, 27, 'silver');
      canvas.fillRect(4, 8, 14, 3, 'cloud');
      keysRow(canvas, 4, 9, 14);
      canvas.fillRect(2, 11, 2, 7, 'cloud');
      canvas.fillRect(23, 11, 2, 7, 'cloud');
      canvas.fillRect(12, 11, 2, 7, 'silver');
      canvas.set(2, 17, 'silver');
      canvas.set(23, 17, 'silver');
      canvas.hline(5, 14, 6, 'cloud');
      canvas.fillRect(6, 14, 4, 4, 'cloth-blue');
      canvas.hline(6, 14, 4, 'cloth-blue-light');
    }
    return canvas;
  });
}

// A rack of bottles, 21 by 21.
function wineRack() {
  return variants((variant) => {
    const canvas = cv(21, 21);
    const frameTones = [TONES.wood, TONES.dark, TONES.wood][variant];
    const ends = [
      ['cloth-red-dark', 'leaf-dark', 'mustard-dark'],
      ['leaf-dark', 'cloth-red-dark', 'white'],
      ['cloth-red', 'leaf', 'cloth-red-dark'],
    ][variant];
    block(canvas, 0, 0, 21, 19, frameTones, 1);
    canvas.fillRect(1, 1, 19, 17, frameTones[2]);
    if (variant === 0) {
      // Bottle ends in a square lattice.
      for (let row = 0; row < 4; row++) {
        for (let col = 0; col < 5; col++) {
          const x = 2 + col * 4;
          const y = 2 + row * 4;
          canvas.fillEllipse(x, y, 3, 3, ends[(row + col) % 3]);
          canvas.set(x, y, 'white');
        }
      }
    } else if (variant === 1) {
      // Glass door over bottles lying down.
      for (let row = 0; row < 4; row++) {
        const y = 2 + row * 4;
        canvas.fillRect(2, y, 17, 3, ends[row % 3]);
        canvas.hline(2, y, 17, 'white');
        canvas.fillRect(4, y, 1, 3, 'cloud');
        canvas.hline(2, y + 3, 17, frameTones[1]);
      }
      canvas.vline(10, 1, 17, 'gray');
      canvas.vline(11, 1, 17, 'slate');
    } else {
      // Diamond lattice with bottles staggered.
      for (let row = 0; row < 4; row++) {
        const offset = row % 2 === 0 ? 0 : 2;
        for (let col = 0; col < 4 + (row % 2 === 0 ? 1 : 0); col++) {
          const x = 2 + offset + col * 4;
          if (x + 3 > 19) continue;
          canvas.fillEllipse(x, 2 + row * 4, 3, 3, ends[(row + col) % 3]);
          canvas.set(x, 2 + row * 4, 'white');
        }
      }
      canvas.hline(1, 9, 19, frameTones[0]);
    }
    legs(canvas, 0, 21, 19, 21, frameTones[2], 2);
    return canvas;
  });
}

// A low cabinet with things on top, 21 by 12.
function sideboard() {
  return variants((variant) => {
    const canvas = cv(21, 12);
    if (variant === 0) {
      block(canvas, 0, 4, 21, 6, TONES.wood, 1);
      canvas.fillRect(2, 5, 8, 4, 'wood-dark');
      canvas.fillRect(11, 5, 8, 4, 'wood-dark');
      canvas.fillRect(3, 6, 6, 2, 'wood');
      canvas.fillRect(12, 6, 6, 2, 'wood');
      canvas.set(9, 7, 'mustard');
      canvas.set(11, 7, 'mustard');
      canvas.fillRect(2, 10, 2, 2, 'wood-dark');
      canvas.fillRect(17, 10, 2, 2, 'wood-dark');
      canvas.fillEllipse(3, 1, 5, 3, 'white');
      canvas.fillEllipse(4, 2, 3, 1, 'cloth-red');
      canvas.fillRect(13, 0, 4, 4, 'cloud');
      canvas.fillRect(14, 1, 2, 3, 'leaf');
      canvas.set(15, 0, 'leaf-light');
    } else if (variant === 1) {
      block(canvas, 0, 5, 21, 5, TONES.paper, 1);
      canvas.fillRect(2, 6, 17, 3, 'cloud');
      canvas.vline(10, 6, 3, 'silver');
      canvas.set(9, 7, 'mustard');
      canvas.set(11, 7, 'mustard');
      canvas.fillRect(1, 10, 2, 2, 'silver');
      canvas.fillRect(18, 10, 2, 2, 'silver');
      canvas.fillRect(8, 0, 4, 5, 'cloth-blue');
      canvas.hline(8, 0, 4, 'cloth-blue-light');
      canvas.fillRect(9, 0, 2, 1, 'leaf');
      canvas.set(10, 0, 'leaf-light');
    } else {
      block(canvas, 0, 3, 21, 8, TONES.dark, 1);
      canvas.fillRect(2, 5, 5, 4, 'ink');
      canvas.fillRect(8, 5, 5, 4, 'ink');
      canvas.fillRect(14, 5, 5, 4, 'ink');
      canvas.fillRect(3, 6, 3, 2, 'charcoal');
      canvas.fillRect(9, 6, 3, 2, 'charcoal');
      canvas.fillRect(15, 6, 3, 2, 'charcoal');
      canvas.fillRect(1, 11, 3, 1, 'ink');
      canvas.fillRect(17, 11, 3, 1, 'ink');
      canvas.fillRoundRect(2, 1, 8, 2, 1, 'silver');
      bottle(canvas, 13, 0, 3, 'leaf-dark');
      bottle(canvas, 16, 0, 3, 'cloth-red');
    }
    return canvas;
  });
}

// A coat stand, 8 by 21.
function coatStand() {
  return variants((variant) => {
    const canvas = cv(8, 21);
    if (variant === 0) {
      canvas.vline(4, 1, 17, 'wood-dark');
      canvas.hline(1, 2, 6, 'wood-dark');
      canvas.set(0, 1, 'wood-dark');
      canvas.set(7, 1, 'wood-dark');
      canvas.fillPolygon([[0, 3], [3, 3], [3, 15], [0, 14]], 'cloth-red');
      canvas.vline(0, 3, 11, 'cloth-red-light');
      canvas.vline(2, 4, 10, 'cloth-red-dark');
      canvas.fillPolygon([[5, 3], [8, 3], [8, 13], [5, 12]], 'navy');
      canvas.vline(5, 4, 8, 'navy-light');
      canvas.fillRect(2, 18, 4, 1, 'wood-dark');
      canvas.fillRect(0, 19, 8, 1, 'wood-dark');
      canvas.fillRect(1, 20, 2, 1, 'wood-dark');
      canvas.fillRect(5, 20, 2, 1, 'wood-dark');
    } else if (variant === 1) {
      canvas.vline(4, 3, 16, 'wood');
      canvas.vline(3, 3, 16, 'wood-light');
      canvas.hline(0, 4, 8, 'wood-dark');
      canvas.fillEllipse(0, 1, 4, 3, 'mustard');
      canvas.hline(0, 3, 4, 'mustard-dark');
      canvas.fillEllipse(5, 0, 3, 3, 'charcoal');
      canvas.hline(4, 2, 4, 'slate');
      canvas.fillRect(0, 18, 8, 1, 'wood-dark');
      canvas.fillRect(1, 19, 2, 2, 'wood-dark');
      canvas.fillRect(5, 19, 2, 2, 'wood-dark');
    } else {
      canvas.vline(4, 2, 17, 'gray');
      canvas.set(3, 1, 'silver');
      canvas.set(5, 1, 'silver');
      canvas.fillRect(0, 3, 3, 13, 'cloth-blue');
      canvas.vline(0, 3, 13, 'cloth-blue-light');
      canvas.fillRect(0, 16, 3, 1, 'ink');
      canvas.fillRect(5, 3, 3, 13, 'leaf-dark');
      canvas.vline(5, 3, 13, 'leaf');
      canvas.fillRect(5, 16, 3, 1, 'ink');
      canvas.fillEllipse(1, 18, 6, 3, 'slate');
      canvas.hline(2, 18, 4, 'gray');
    }
    return canvas;
  });
}

// A lobster tank, 24 by 18, on a cabinet.
function aquarium() {
  return variants((variant) => {
    const canvas = cv(24, 18);
    const water = ['sky', 'glass', 'sky-light'][variant];
    const cabinet = [TONES.dark, TONES.wood, TONES.metal][variant];
    canvas.fillRoundRect(0, 0, 24, 12, 1, ['charcoal', 'wood-dark', 'slate'][variant]);
    canvas.fillRect(1, 1, 22, 10, water);
    canvas.fillRect(1, 1, 22, 2, variant === 2 ? 'white' : 'sky-light');
    canvas.fillRect(1, 9, 22, 2, 'concrete-light');
    canvas.fillRect(1, 10, 22, 1, 'concrete');
    canvas.vline(3, 2, 2, 'white');
    canvas.set(20, 4, 'white');
    // Plants and a lobster.
    canvas.fillPolygon([[4, 9], [6, 9], [5, 4]], 'leaf');
    canvas.fillPolygon([[18, 9], [21, 9], [20, 5]], 'leaf-dark');
    if (variant === 0) {
      canvas.fillEllipse(9, 6, 7, 3, 'cloth-red');
      canvas.hline(10, 6, 4, 'cloth-red-light');
      canvas.fillRect(7, 5, 2, 2, 'cloth-red-dark');
      canvas.fillRect(16, 5, 2, 1, 'cloth-red-dark');
      canvas.set(8, 4, 'cloth-red');
      canvas.set(17, 4, 'cloth-red');
    } else if (variant === 1) {
      canvas.fillEllipse(8, 4, 6, 3, 'dusk');
      canvas.set(14, 5, 'dusk');
      canvas.set(15, 4, 'dusk');
      canvas.set(9, 5, 'ink');
      canvas.fillEllipse(14, 7, 4, 2, 'mustard');
    } else {
      canvas.fillEllipse(8, 7, 8, 3, 'cloth-red');
      canvas.fillRect(6, 7, 2, 2, 'cloth-red-dark');
      canvas.fillRect(15, 6, 3, 1, 'cloth-red-dark');
      canvas.fillEllipse(11, 3, 3, 2, 'white');
    }
    canvas.fillRect(1, 11, 22, 1, 'gray');
    block(canvas, 1, 12, 22, 5, cabinet, 1);
    canvas.fillRect(3, 13, 8, 3, cabinet[2]);
    canvas.fillRect(13, 13, 8, 3, cabinet[2]);
    canvas.fillRect(1, 17, 3, 1, cabinet[2]);
    canvas.fillRect(20, 17, 3, 1, cabinet[2]);
    return canvas;
  });
}

// A blackboard or chalkboard with the day's specials, 15 by 12.
function specialsBoard() {
  return variants((variant) => {
    const canvas = cv(15, 12);
    const edge = ['wood', 'slate', 'mustard-dark'][variant];
    const face = ['charcoal', 'white', 'navy'][variant];
    const chalk = ['white', 'cloth-red', 'lamp-glow'][variant];
    canvas.fillRoundRect(0, 0, 15, 12, 1, edge);
    canvas.fillRect(1, 1, 13, 10, face);
    canvas.hline(1, 1, 13, variant === 1 ? 'cloud' : 'slate');
    if (variant === 2) canvas.hline(1, 1, 13, 'navy-light');
    canvas.hline(3, 3, 9, chalk);
    canvas.hline(2, 5, 4, chalk);
    canvas.hline(8, 5, 5, chalk);
    canvas.hline(2, 7, 6, chalk);
    canvas.hline(9, 7, 3, chalk);
    canvas.hline(2, 9, 5, chalk);
    canvas.set(12, 9, chalk);
    if (variant === 1) canvas.hline(3, 3, 9, 'cloth-blue');
    if (variant === 0) canvas.fillRect(13, 9, 1, 2, 'cloud');
    return canvas;
  });
}

export function restaurantProps() {
  return {
    'table-two': tableForTwo(),
    'table-four': tableForFour(),
    bar: bar(),
    'host-stand': hostStand(),
    piano: piano(),
    'wine-rack': wineRack(),
    sideboard: sideboard(),
    'coat-stand': coatStand(),
    aquarium: aquarium(),
    'plant-medium': variants((variant) => plantProp(11, 18, variant)),
    painting: variants((variant) => paintingProp(12, 8, variant)),
    'painting-large': variants((variant) => paintingProp(21, 14, variant)),
    'specials-board': specialsBoard(),
    sconce: variants((variant, busy) => sconceProp(5, 8, variant, busy), ['idle', 'busy']),
    mirror: variants((variant) => mirrorProp(9, 15, variant)),
    clock: variants((variant) => clockProp(variant)),
  };
}

export const restaurantGroup = {
  name: 'restaurant',
  draw() {
    return propSprites(
      'restaurant',
      restaurantProps(),
      [],
      [{ id: 'restaurant/overlay/closed', canvas: closedShopOverlay(24, restaurantLook) }],
    );
  },
};
