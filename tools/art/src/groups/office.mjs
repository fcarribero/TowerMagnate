import { PixelCanvas } from '../canvas.mjs';
import { TONES, screen, solid } from '../units/fittings.mjs';

// Office props that the client places on top of the bare office room (units/office/empty_day).
// Each prop is drawn once by day; night is a shade the client lays over the room, so there
// is no night version. A prop that changes when the office is occupied (screens on) also has a
// `busy` sprite. Every sprite rests on its bottom row, except wall props, which hang. Each kind
// has three variants of one size. The sizes match packages/engine-cs/fixtures/client/interior.json.
// Style: flat tones, two or three per material, light from the upper left.

export const legend = {
  k: 'ink',
  c: 'charcoal',
  s: 'slate',
  g: 'gray',
  v: 'silver',
  C: 'cloud',
  w: 'white',
  d: 'wood-dark',
  o: 'wood',
  l: 'wood-light',
  L: 'leaf',
  D: 'leaf-dark',
  r: 'cloth-red',
  b: 'cloth-blue',
  S: 'sky-light',
  B: 'sky',
  y: 'lamp',
  Y: 'lamp-glow',
  G: 'glass',
  u: 'dusk',
};

export function map(rows) {
  const canvas = new PixelCanvas(rows[0].length, rows.length);
  canvas.drawMap(0, 0, rows, legend);
  return canvas;
}

export function blank(width, height) {
  return new PixelCanvas(width, height);
}

// A sheet of `width` x `height` drawn by `draw(canvas, width, height)`.
export function sheet(width, height, draw) {
  const canvas = blank(width, height);
  draw(canvas, width, height);
  return canvas;
}

// Three variants of one prop kind, each a `looks` object. `drawers[i](canvas, width, height, look)`
// draws variant i once per look name. Every variant has the same size.
export function three(width, height, drawers, looks = ['idle']) {
  return drawers.map((draw) =>
    Object.fromEntries(looks.map((look) => [look, sheet(width, height, (c, w, h) => draw(c, w, h, look))])),
  );
}

const { wood: WOOD, metal: METAL, steel: STEEL, paper: PAPER, blue: BLUE, red: RED, leaf: LEAF, mustard: MUSTARD, navy: NAVY, dark: DARK, stone: STONE } = TONES;

// A small round handle or a 1 pixel pull.
function pull(c, x, y, w = 2, color = 'silver') {
  c.hline(x, y, w, color);
}

// Feet of a piece: two 2 pixel stubs under the left and right edge.
function feet(c, left, width, base, rows = 2, color = 'wood-dark') {
  c.fillRect(left + 1, base - rows + 1, 2, rows, color);
  c.fillRect(left + width - 3, base - rows + 1, 2, rows, color);
}

// An office chair seen from behind with its backrest top at `top`, ending on `base`.
function officeChair(c, cx, top, base, tones, style = 0) {
  if (style === 1) {
    // A mesh chair: a taller, narrower backrest with a lighter middle.
    solid(c, cx - 3, top - 1, 7, 7, tones, 2);
    c.fillRect(cx - 1, top + 1, 3, 4, tones[0]);
  } else {
    solid(c, cx - 4, top, 8, 6, tones, 2);
  }
  solid(c, cx - 5, top + 6, 10, 2, tones, 1);
  c.fillRect(cx - 1, top + 8, 2, base - top - 9, 'charcoal');
  c.hline(cx - 4, base - 1, 8, 'charcoal');
  c.fillRect(cx - 4, base, 2, 1, 'ink');
  c.fillRect(cx + 2, base, 2, 1, 'ink');
}

function mug(c, x, y) {
  c.fillRect(x, y, 2, 2, 'white');
  c.set(x + 2, y, 'cloth-red');
}

function deskTop(c, style, tones, base) {
  const w = c.width;
  const t = 10;
  const [, mid, lo] = tones;
  solid(c, 0, t, w, 3, tones, 1);
  if (style === 'legs') {
    c.fillRect(1, t + 3, 2, base - t - 2, lo);
    c.fillRect(w - 3, t + 3, 2, base - t - 2, lo);
    c.hline(3, t + 4, w - 6, lo);
  } else if (style === 'panels') {
    c.fillRect(1, t + 3, 3, base - t - 2, mid);
    c.fillRect(w - 4, t + 3, 3, base - t - 2, mid);
    c.fillRect(4, t + 3, w - 8, base - t - 3, lo);
    c.vline(1, t + 3, base - t - 2, tones[0]);
  } else {
    c.fillRect(1, t + 3, 2, base - t - 2, lo);
    const left = w - 9;
    solid(c, left, t + 3, 8, base - t - 2, tones, 1);
    for (let y = t + 6; y < base - 2; y += 4) {
      c.hline(left + 1, y, 6, lo);
      pull(c, left + 3, y - 2, 2);
    }
  }
}

// One workstation: a desk with a screen setup and a chair in front of it.
// `screens` is 'single', 'dual' or 'laptop'; `style` is the desk body; `tones` its material.
function workstation({ screens, style, tones, chair, chairX = 12, chairStyle = 0, extra }) {
  return (c, w, h, look) => {
    const lit = look === 'busy';
    const base = h - 1;
    deskTop(c, style, tones, base);
    if (screens === 'single') {
      screen(c, 7, 1, 10, 7, lit);
      c.fillRect(11, 8, 2, 2, 'charcoal');
      c.hline(9, 9, 6, 'slate');
    } else if (screens === 'dual') {
      screen(c, 2, 2, 9, 6, lit);
      screen(c, 13, 2, 9, 6, lit);
      c.fillRect(6, 8, 2, 2, 'charcoal');
      c.fillRect(17, 8, 2, 2, 'charcoal');
      c.hline(4, 9, 6, 'slate');
      c.hline(15, 9, 6, 'slate');
    } else {
      screen(c, 7, 3, 10, 6, lit);
      c.hline(5, 9, 14, 'gray');
      c.hline(6, 9, 12, 'silver');
    }
    if (lit) extra?.(c);
    officeChair(c, chairX, 9, base, chair, chairStyle);
  };
}

const deskMug = (c) => mug(c, 19, 8);
const deskPapers = (c) => {
  c.fillRect(1, 8, 4, 2, 'white');
  c.hline(2, 8, 2, 'cloud');
};

function workstations() {
  const kinds = {
    workstation: [
      workstation({ screens: 'single', style: 'legs', tones: WOOD, chair: DARK, extra: deskMug }),
      workstation({ screens: 'single', style: 'panels', tones: WOOD, chair: NAVY, chairX: 13, chairStyle: 1, extra: deskPapers }),
      workstation({ screens: 'single', style: 'pedestal', tones: WOOD, chair: RED, chairX: 10, extra: deskMug }),
    ],
    'workstation-metal': [
      workstation({ screens: 'single', style: 'panels', tones: METAL, chair: DARK, extra: deskPapers }),
      workstation({ screens: 'single', style: 'legs', tones: STEEL, chair: NAVY, chairX: 13, chairStyle: 1, extra: deskMug }),
      workstation({ screens: 'single', style: 'pedestal', tones: METAL, chair: DARK, chairX: 10, extra: deskPapers }),
    ],
    'workstation-dual': [
      workstation({ screens: 'dual', style: 'legs', tones: PAPER, chair: DARK, chairStyle: 1, extra: deskMug }),
      workstation({ screens: 'dual', style: 'pedestal', tones: PAPER, chair: BLUE, chairX: 10, extra: deskPapers }),
      workstation({ screens: 'dual', style: 'panels', tones: STEEL, chair: DARK, chairX: 14, extra: deskMug }),
    ],
    'workstation-laptop': [
      workstation({ screens: 'laptop', style: 'legs', tones: WOOD, chair: MUSTARD, extra: deskMug }),
      workstation({ screens: 'laptop', style: 'panels', tones: PAPER, chair: DARK, chairX: 13, chairStyle: 1, extra: deskPapers }),
      workstation({ screens: 'laptop', style: 'pedestal', tones: WOOD, chair: NAVY, chairX: 10, extra: deskMug }),
    ],
  };
  return Object.fromEntries(
    Object.entries(kinds).map(([kind, drawers]) => [kind, three(24, 20, drawers, ['idle', 'busy'])]),
  );
}

// A chair seen from the side at the end of a table; `dir` is 1 on the left end, -1 on the right.
function endChair(c, x, base, dir, tones) {
  const back = dir === 1 ? x : x + 4;
  solid(c, back, base - 9, 2, 8, tones, 1);
  solid(c, dir === 1 ? x + 1 : x, base - 4, 5, 2, tones, 1);
  c.vline(x + 2, base - 2, 2, 'charcoal');
  c.hline(x, base, 5, 'charcoal');
}

function meetingTable(style) {
  return (c, w, h, look) => {
    const base = h - 1;
    const busy = look === 'busy';
    if (style === 0) {
      c.fillEllipse(5, 5, 32, 5, 'wood-dark');
      c.fillEllipse(5, 4, 32, 5, 'wood');
      c.hline(12, 4, 18, 'wood-light');
      c.fillRect(19, 9, 4, 3, 'charcoal');
      c.hline(14, base - 1, 14, 'charcoal');
    } else if (style === 1) {
      solid(c, 5, 5, 32, 3, WOOD, 1);
      c.fillRect(7, 8, 2, 6, 'wood-dark');
      c.fillRect(33, 8, 2, 6, 'wood-dark');
      c.hline(9, 10, 24, 'wood-dark');
    } else {
      solid(c, 5, 4, 32, 4, PAPER, 2);
      c.fillPolygon([[9, 8], [13, 8], [11, base + 1], [8, base + 1]], 'gray');
      c.fillPolygon([[29, 8], [33, 8], [34, base + 1], [31, base + 1]], 'gray');
      c.hline(8, base, 5, 'slate');
      c.hline(30, base, 5, 'slate');
    }
    const chair = [DARK, NAVY, BLUE][style];
    endChair(c, 0, base, 1, chair);
    endChair(c, 37, base, -1, chair);
    const top = style === 0 ? 3 : style === 1 ? 4 : 3;
    if (busy) {
      c.fillRect(10, top - 3, 6, 3, 'charcoal');
      c.fillRect(11, top - 2, 4, 1, 'sky-light');
      c.hline(9, top, 8, 'gray');
      c.fillRect(24, top - 1, 5, 1, 'white');
      mug(c, 19, top - 1);
      c.fillRect(30, top - 1, 3, 1, 'cloud');
    } else {
      c.fillRect(20, top - 1, 4, 1, 'cloud');
      c.set(27, top, 'cloth-blue');
    }
  };
}

function copier(style) {
  return (c, w, h, look) => {
    const busy = look === 'busy';
    const base = h - 1;
    if (style === 0) {
      solid(c, 0, 3, 18, 4, PAPER, 2);
      solid(c, 0, 7, 18, 9, PAPER, 1);
      c.fillRect(2, 4, 10, 2, 'slate');
      c.fillRect(12, 8, 5, 3, 'charcoal');
      c.set(13, 9, busy ? 'leaf' : 'gray');
      c.set(15, 9, 'gray');
      solid(c, 2, 12, 14, 4, METAL, 1);
      pull(c, 7, 13, 4, 'slate');
      c.fillRect(1, 17, 3, 3, 'charcoal');
      c.fillRect(14, 17, 3, 3, 'charcoal');
      if (busy) c.fillRect(3, 1, 6, 3, 'white');
    } else if (style === 1) {
      solid(c, 0, 2, 18, 18, STEEL, 2);
      c.fillRect(2, 3, 14, 4, 'slate');
      c.hline(3, 4, 6, 'gray');
      c.fillRect(11, 8, 5, 2, 'charcoal');
      c.set(12, 8, busy ? 'leaf' : 'gray');
      for (const y of [11, 14, 17]) {
        solid(c, 2, y, 14, 2, METAL, 0);
        pull(c, 8, y, 2, 'slate');
      }
      if (busy) c.fillRect(2, 0, 5, 2, 'white');
    } else {
      solid(c, 0, 0, 18, 9, PAPER, 2);
      c.fillRect(2, 1, 8, 3, 'slate');
      c.set(13, 2, busy ? 'leaf' : 'gray');
      c.fillRect(11, 4, 5, 1, 'silver');
      c.fillRect(3, 5, 12, 2, 'charcoal');
      solid(c, 1, 9, 16, 10, WOOD, 1);
      c.vline(9, 10, 8, 'wood-dark');
      pull(c, 7, 12, 1);
      pull(c, 10, 12, 1);
      feet(c, 1, 16, base, 1);
      if (busy) c.fillRect(4, 6, 8, 1, 'white');
    }
  };
}

function partition(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      solid(c, 0, 0, 5, 18, BLUE, 1);
      c.vline(0, 1, 16, 'cloth-blue-light');
      c.hline(0, 12, 5, 'cloth-blue-dark');
    } else if (style === 1) {
      solid(c, 0, 0, 5, 18, WOOD, 1);
      for (const y of [3, 7, 11, 15]) c.hline(1, y, 3, 'wood-dark');
    } else {
      c.fillRect(0, 0, 5, 18, 'gray');
      c.fillRect(1, 1, 3, 16, 'sky-light');
      c.vline(1, 2, 5, 'white');
      c.hline(1, 9, 3, 'cloud');
    }
    c.fillRect(1, 18, 3, 1, 'slate');
    c.hline(0, base, 5, 'charcoal');
    c.hline(1, base - 1, 3, 'charcoal');
  };
}

// Plants. `plantVariants(width, height)` draws a leafy bush, a spiky plant and a small tree, each
// in a different pot, to any size.
export function plantVariants(width, height) {
  const potTones = [PAPER, MUSTARD, DARK];
  const draw = (kind) =>
    sheet(width, height, (c) => {
      const base = height - 1;
      const potHeight = Math.max(4, Math.round(height * 0.3));
      const potWidth = Math.max(4, width - 3);
      const potLeft = Math.floor((width - potWidth) / 2);
      const top = base - potHeight + 1;
      const foliage = top;
      if (kind === 0) {
        const bush = Math.max(4, Math.floor(width * 0.55));
        c.fillEllipse(0, Math.floor(foliage * 0.45), bush, Math.ceil(foliage * 0.6), 'leaf-dark');
        c.fillEllipse(width - bush, Math.floor(foliage * 0.4), bush, Math.ceil(foliage * 0.62), 'leaf-dark');
        c.fillEllipse(1, 0, bush, Math.ceil(foliage * 0.7), 'leaf');
        c.fillEllipse(width - bush - 1, Math.floor(foliage * 0.15), bush, Math.ceil(foliage * 0.65), 'leaf');
        c.fillEllipse(Math.floor(width * 0.25), Math.floor(foliage * 0.3), Math.ceil(width * 0.5), Math.ceil(foliage * 0.7), 'leaf');
        c.fillRect(Math.floor(width * 0.3), Math.floor(foliage * 0.2), 2, 2, 'leaf-light');
      } else if (kind === 1) {
        const blades = Math.max(3, Math.floor(width / 2) + 1);
        for (let i = 0; i < blades; i++) {
          const x = Math.round(((width - 2) * i) / (blades - 1));
          const bladeTop = Math.round(foliage * (i % 2 === 0 ? 0 : 0.3) + (i === Math.floor(blades / 2) ? 0 : 1));
          const tip = Math.min(bladeTop, foliage - 2);
          c.fillPolygon([[x, tip], [x + 2, foliage + 1], [x, foliage + 1]], i % 2 === 0 ? 'leaf' : 'leaf-dark');
          c.set(x, Math.min(tip + 1, foliage), 'leaf-light');
        }
      } else {
        const crown = Math.max(5, width - 1);
        const crownHeight = Math.max(5, Math.round(foliage * 0.6));
        c.fillEllipse(Math.floor((width - crown) / 2), 0, crown, crownHeight, 'leaf-dark');
        c.fillEllipse(Math.floor((width - crown) / 2), 0, crown - 1, crownHeight - 1, 'leaf');
        c.fillRect(Math.floor(width / 2) - 2, 1, 2, 2, 'leaf-light');
        c.fillRect(Math.floor(width / 2) - 1, crownHeight - 1, 2, foliage - crownHeight + 2, 'wood-dark');
      }
      const tones = potTones[kind];
      c.fillRoundRect(potLeft, top, potWidth, potHeight, 1, tones[2]);
      c.fillRoundRect(potLeft, top, potWidth, potHeight - 1, 1, tones[1]);
      c.hline(potLeft + 1, top, potWidth - 2, tones[0]);
      c.fillRect(potLeft + 1, base, potWidth - 2, 1, tones[2]);
    });
  return [0, 1, 2].map(draw);
}

const plantLooks = (width, height) => plantVariants(width, height).map((canvas) => ({ idle: canvas }));

// Storage and floor furniture.

function filingCabinet(style) {
  return (c, w, h) => {
    const tones = [METAL, STEEL, WOOD][style];
    solid(c, 0, 0, w, h, tones, 1);
    const count = h >= 18 ? 3 : 2;
    const step = Math.floor((h - 1) / count);
    for (let i = 0; i < count; i++) {
      const y = i * step;
      if (i > 0) c.hline(1, y, w - 2, tones[2]);
      if (style === 1) c.fillRect(2, y + 2, 5, 1, 'white');
      if (style === 2) c.fillRect(4, y + 2, 1, 2, 'lamp');
      else pull(c, 2, y + Math.floor(step / 2) + 1, 5, style === 0 ? 'slate' : 'charcoal');
    }
  };
}

const BOOKS = ['cloth-red', 'cloth-blue', 'cloud', 'leaf-dark', 'mustard', 'navy', 'wood-dark', 'white'];

// A row of books standing on `shelfRow`, `span` wide from `left`.
function bookRow(c, left, shelfRow, span, seed, maxHeight = 5) {
  let x = left;
  let i = seed;
  while (x < left + span) {
    const width = 1 + ((i * 7 + seed) % 2);
    const height = maxHeight - 1 + ((i * 3 + seed) % 2);
    const color = BOOKS[(i * 5 + seed) % BOOKS.length];
    if (x + width <= left + span) {
      c.fillRect(x, shelfRow - height, width, height, color);
      if (height > 3) c.set(x, shelfRow - height, 'white');
    }
    x += width;
    i += 1;
  }
}

export function bookshelfDrawers() {
  return [
    (c, w, h) => {
      solid(c, 0, 0, w, h, WOOD, 1);
      for (let row = 0; row < 3; row++) {
        const top = 2 + row * 9;
        c.fillRect(2, top, w - 4, 8, 'wood-dark');
        bookRow(c, 2, top + 8, w - 4, row * 3 + 1, 6);
        c.hline(1, top + 8, w - 2, 'wood-light');
      }
      c.fillRect(2, h - 2, w - 4, 1, 'wood-dark');
    },
    (c, w, h) => {
      solid(c, 0, 0, w, h, WOOD, 2);
      for (let row = 0; row < 2; row++) {
        const top = 2 + row * 9;
        c.fillRect(2, top, w - 4, 8, 'wood-dark');
        bookRow(c, 2, top + 8, w - 4, row * 2 + 2, 6);
        c.hline(1, top + 8, w - 2, 'wood-light');
      }
      c.fillRect(2, 20, w - 4, 7, 'wood-dark');
      c.fillRect(3, 21, w - 6, 5, 'glass');
      c.fillRect(4, 22, 3, 3, 'sky-light');
      c.vline(w / 2, 21, 5, 'wood-dark');
      c.hline(w / 2 - 2, 23, 1, 'lamp');
      c.hline(w / 2 + 2, 23, 1, 'lamp');
    },
    (c, w, h) => {
      // An open metal frame with sparse books, the wall showing through.
      for (const x of [0, w - 2]) c.fillRect(x, 0, 2, h, 'slate');
      c.vline(0, 0, h, 'gray');
      for (let row = 0; row < 4; row++) {
        const y = 6 + row * 7;
        c.fillRect(0, y, w, 2, row % 2 === 0 ? 'wood' : 'wood-light');
        c.hline(0, y + 2, w, 'wood-dark');
        if (row === 0) bookRow(c, 2, y, 9, 4, 5);
        if (row === 1) {
          c.fillRoundRect(3, y - 5, 5, 5, 1, 'mustard');
          bookRow(c, 10, y, 6, 1, 4);
        }
        if (row === 2) bookRow(c, 4, y, 11, 6, 5);
        if (row === 3) c.fillRoundRect(9, y - 4, 6, 4, 1, 'leaf');
      }
      c.hline(0, h - 1, w, 'charcoal');
    },
  ];
}

function credenza(style) {
  return (c, w, h, look) => {
    const base = h - 1;
    if (style === 0) {
      solid(c, 0, 7, w, 7, WOOD, 1);
      c.vline(10, 8, 5, 'wood-dark');
      pull(c, 8, 10, 1);
      pull(c, 12, 10, 1);
      c.hline(1, 8, w - 2, 'wood-light');
      feet(c, 0, w, base, 1);
      bookRow(c, 2, 7, 7, 3, 5);
      c.fillRoundRect(14, 3, 4, 4, 1, 'leaf');
      c.fillRect(15, 6, 2, 1, 'wood-dark');
    } else if (style === 1) {
      solid(c, 0, 6, w, 8, WOOD, 1);
      for (let i = 0; i < 3; i++) {
        c.fillRect(2 + i * 6, 8, 5, 5, 'wood-dark');
      }
      c.fillRect(3, 11, 3, 2, 'cloth-blue');
      c.fillRect(15, 10, 3, 3, 'cloth-red');
      c.fillRoundRect(9, 1, 3, 5, 1, 'sky');
      c.set(10, 2, 'sky-light');
      feet(c, 0, w, base, 1);
    } else {
      solid(c, 0, 6, w, 5, PAPER, 1);
      for (const x of [3, 9, 15]) {
        c.vline(x, 7, 3, 'silver');
      }
      pull(c, 5, 8, 2, 'gray');
      pull(c, 11, 8, 2, 'gray');
      for (const x of [2, 17]) c.fillPolygon([[x, 11], [x + 2, 11], [x + 3, base + 1], [x + 1, base + 1]], 'wood-dark');
      c.fillRect(8, 0, 1, 3, 'charcoal');
      c.fillPolygon([[6, 3], [11, 3], [12, 6], [5, 6]], 'cloud');
    }
  };
}

function waterCooler(style) {
  return (c, w, h) => {
    const base = h - 1;
    const bottle = (top, height) => {
      c.fillRoundRect(1, top, 7, height, 2, 'sky');
      c.fillRoundRect(1, top, 7, height - 1, 2, 'sky-light');
      c.vline(2, top + 1, height - 3, 'white');
    };
    if (style === 0) {
      bottle(0, 9);
      solid(c, 0, 9, 9, 11, PAPER, 1);
      c.set(2, 12, 'cloth-blue');
      c.set(6, 12, 'cloth-red');
      c.fillRect(2, 14, 5, 1, 'slate');
      c.hline(1, 15, 7, 'silver');
    } else if (style === 1) {
      bottle(0, 8);
      solid(c, 0, 8, 9, 12, STEEL, 1);
      c.fillRect(2, 11, 5, 2, 'charcoal');
      c.set(3, 11, 'cloth-blue');
      c.set(5, 11, 'cloth-red');
      c.fillRect(2, 15, 5, 2, 'slate');
    } else {
      solid(c, 0, 0, 9, 8, PAPER, 1);
      c.fillRect(2, 2, 2, 2, 'cloth-blue');
      c.fillRect(5, 2, 2, 2, 'cloth-red');
      c.hline(2, 5, 5, 'slate');
      solid(c, 0, 8, 9, 12, PAPER, 1);
      c.fillRoundRect(1, 11, 7, 7, 2, 'sky');
      c.vline(2, 12, 4, 'sky-light');
    }
    c.hline(1, base, 7, 'slate');
  };
}

function coffeeStation(style) {
  return (c, w, h, look) => {
    const busy = look === 'busy';
    const base = h - 1;
    const counter = (tones) => {
      solid(c, 0, 9, w, 9, tones, 1);
      c.vline(9, 11, 6, tones[2]);
      pull(c, 7, 12, 1);
      pull(c, 11, 12, 1);
    };
    if (style === 0) {
      counter(WOOD);
      solid(c, 1, 1, 8, 8, DARK, 1);
      c.fillRect(2, 5, 6, 3, 'glass');
      c.fillRect(3, 6, 4, 2, busy ? 'wood-dark' : 'cloud');
      c.set(7, 2, busy ? 'lamp-glow' : 'gray');
      mug(c, 12, 7);
      mug(c, 15, 7);
    } else if (style === 1) {
      counter(METAL);
      solid(c, 1, 2, 11, 7, STEEL, 2);
      c.fillRect(3, 4, 3, 1, 'charcoal');
      c.fillRect(7, 4, 3, 1, 'charcoal');
      c.fillRect(4, 6, 2, 3, busy ? 'wood-dark' : 'slate');
      c.set(10, 3, busy ? 'lamp-glow' : 'gray');
      mug(c, 14, 7);
    } else {
      counter(WOOD);
      solid(c, 2, 3, 6, 6, NAVY, 1);
      c.fillRect(3, 6, 4, 2, 'charcoal');
      c.set(5, 4, busy ? 'lamp-glow' : 'gray');
      c.fillRect(11, 0, 6, 1, 'wood');
      for (const x of [11, 14]) mug(c, x, 2);
      mug(c, 12, 7);
      c.fillRect(15, 6, 2, 3, 'white');
    }
    c.hline(1, base, w - 2, 'wood-dark');
  };
}

function trashBin(style) {
  return (c, w, h) => {
    if (style === 0) {
      c.fillRoundRect(1, 0, 6, 8, 1, 'slate');
      c.fillRoundRect(1, 0, 6, 7, 1, 'gray');
      c.hline(1, 1, 6, 'silver');
      c.fillRect(2, 3, 1, 3, 'slate');
      c.fillRect(5, 3, 1, 3, 'slate');
    } else if (style === 1) {
      solid(c, 0, 1, 8, 7, DARK, 1);
      c.hline(0, 0, 8, 'gray');
      c.fillRect(1, 1, 6, 1, 'slate');
      c.vline(3, 3, 4, 'ink');
    } else {
      solid(c, 0, 1, 8, 7, BLUE, 1);
      c.hline(0, 0, 8, 'cloth-blue-dark');
      c.fillRect(3, 3, 2, 2, 'white');
      c.hline(2, 5, 4, 'white');
    }
  };
}

function coatRack(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      c.vline(4, 1, 22, 'wood-dark');
      c.vline(3, 1, 22, 'wood');
      c.hline(1, 3, 3, 'charcoal');
      c.hline(5, 3, 3, 'charcoal');
      solid(c, 0, 4, 4, 11, NAVY, 2);
      solid(c, 5, 6, 3, 9, RED, 1);
      c.hline(1, base - 1, 7, 'wood-dark');
      c.hline(2, base, 5, 'wood-dark');
    } else if (style === 1) {
      c.vline(4, 2, 22, 'wood');
      c.vline(5, 2, 22, 'wood-dark');
      c.fillPolygon([[4, 5], [0, 3], [0, 4], [4, 7]], 'wood');
      c.fillPolygon([[5, 5], [9, 3], [9, 4], [5, 7]], 'wood');
      c.fillRect(2, 0, 5, 1, 'mustard');
      c.fillRect(3, 1, 3, 1, 'mustard-dark');
      c.fillRect(0, 2, 1, 2, 'leaf');
      c.fillRect(7, 8, 2, 8, 'gray');
      c.fillPolygon([[4, 23], [0, base], [9, base], [5, 23]], 'wood-dark');
    } else {
      c.fillRect(0, 0, 9, 1, 'silver');
      c.fillRect(0, 1, 9, 1, 'gray');
      for (const x of [1, 4, 7]) c.vline(x, 2, 2, 'charcoal');
      c.fillPolygon([[0, 4], [4, 4], [3, 15], [1, 15]], 'cloth-blue');
      c.fillPolygon([[5, 4], [8, 4], [8, 13], [6, 13]], 'mustard');
      c.vline(4, 2, 22, 'slate');
      c.fillRect(1, base - 1, 7, 2, 'charcoal');
    }
  };
}

// Sofas drawn to any size. Style 0 has square arms, 1 round arms, 2 a chaise end and a pillow.
export function sofaDrawer(style, tones, pillow) {
  return (c, w, h) => {
    const base = h - 1;
    const backHeight = Math.round(h * 0.62);
    const armTop = Math.round(h * 0.36);
    const seatTop = Math.round(h * 0.5);
    const legs = (x) => c.fillRect(x, base, 2, 1, 'wood-dark');
    if (style === 0) {
      solid(c, 2, 0, w - 4, backHeight, tones, 2);
      solid(c, 3, seatTop, w - 6, base - seatTop, tones, 1);
      solid(c, 0, armTop, 4, base - armTop, tones, 1);
      solid(c, w - 4, armTop, 4, base - armTop, tones, 1);
      c.vline(Math.floor(w / 2), seatTop + 1, base - seatTop - 2, tones[2]);
    } else if (style === 1) {
      solid(c, 3, 0, w - 6, backHeight, tones, 4);
      solid(c, 2, seatTop, w - 4, base - seatTop, tones, 2);
      solid(c, 0, armTop, 5, base - armTop, tones, 2);
      solid(c, w - 5, armTop, 5, base - armTop, tones, 2);
      c.vline(Math.floor(w / 2) - 3, seatTop + 1, base - seatTop - 2, tones[2]);
      c.vline(Math.floor(w / 2) + 3, seatTop + 1, base - seatTop - 2, tones[2]);
    } else {
      solid(c, 0, 1, w, backHeight - 1, tones, 2);
      solid(c, 0, seatTop, w - 3, base - seatTop, tones, 1);
      solid(c, 0, armTop, 4, base - armTop, tones, 1);
      c.hline(w - 8, seatTop, 5, tones[0]);
    }
    if (pillow) solid(c, style === 2 ? w - 10 : 5, armTop - 1, 5, 5, pillow, 1);
    legs(2);
    legs(w - 4);
  };
}

function lockers(style) {
  return (c, w, h) => {
    const base = h - 1;
    const tones = [METAL, STEEL, WOOD][style];
    const columns = style === 1 ? 3 : 2;
    const doorWidth = Math.floor((w - 2) / columns);
    solid(c, 0, 0, w, h, tones, 1);
    for (let i = 0; i < columns; i++) {
      const left = 1 + i * doorWidth;
      c.fillRect(left, 1, doorWidth - 1, base - 2, tones[1]);
      c.vline(left, 1, base - 2, tones[0]);
      if (style === 2) {
        c.fillRect(left + 1, 3, 2, 1, 'white');
      } else {
        for (const y of [3, 5]) c.hline(left + 1, y, Math.max(1, doorWidth - 3), tones[2]);
      }
      c.set(left + doorWidth - 2, 12, 'charcoal');
    }
    c.hline(1, base, w - 2, 'charcoal');
  };
}

function safe(style) {
  return (c, w, h) => {
    solid(c, 0, 0, w, h, DARK, 1);
    if (style === 0) {
      c.fillRect(1, 1, 10, 9, 'slate');
      c.fillEllipse(3, 2, 6, 6, 'gray');
      c.fillEllipse(4, 3, 4, 4, 'charcoal');
      c.set(5, 4, 'silver');
      c.vline(10, 3, 4, 'gray');
    } else if (style === 1) {
      c.fillEllipse(1, 1, 10, 9, 'gray');
      c.fillEllipse(2, 2, 8, 7, 'slate');
      c.hline(3, 5, 6, 'silver');
      c.vline(6, 3, 5, 'silver');
    } else {
      c.fillRect(1, 1, 10, 9, 'gray');
      c.fillRect(2, 2, 3, 3, 'charcoal');
      c.fillRect(3, 3, 1, 1, 'leaf');
      for (let i = 0; i < 6; i++) c.set(6 + (i % 2) * 2, 2 + Math.floor(i / 2) * 2, 'cloud');
      c.vline(2, 6, 3, 'silver');
    }
    c.fillRect(1, 11, 2, 1, 'ink');
    c.fillRect(9, 11, 2, 1, 'ink');
  };
}

function vendingMachine(style) {
  return (c, w, h, look) => {
    const busy = look === 'busy';
    const body = [RED, BLUE, NAVY][style];
    solid(c, 0, 0, w, h, body, 2);
    c.fillRect(1, 2, 9, 17, busy ? 'sky-light' : 'glass');
    if (style === 0) {
      const colors = ['cloth-blue', 'lamp', 'leaf', 'white', 'cloth-red'];
      for (let row = 0; row < 4; row++) {
        for (let col = 0; col < 4; col++) c.fillRect(2 + col * 2, 3 + row * 4, 2, 2, colors[(row + col * 2) % colors.length]);
        c.hline(1, 5 + row * 4, 9, 'gray');
      }
    } else if (style === 1) {
      for (let row = 0; row < 3; row++) {
        for (let col = 0; col < 4; col++) {
          c.fillRect(2 + col * 2, 3 + row * 5, 1, 3, ['white', 'lamp', 'cloth-red', 'leaf'][(row + col) % 4]);
        }
        c.hline(1, 6 + row * 5, 9, 'gray');
      }
    } else {
      c.fillRect(2, 3, 7, 3, busy ? 'leaf' : 'slate');
      c.hline(3, 4, 4, 'white');
      c.fillRect(3, 9, 5, 5, 'charcoal');
      mug(c, 4, 12);
      c.fillRect(2, 16, 7, 2, 'ink');
    }
    c.fillRect(11, 3, 3, 8, 'charcoal');
    c.set(12, 4, busy ? 'lamp-glow' : 'slate');
    for (let i = 0; i < 3; i++) c.set(12, 6 + i * 2, 'gray');
    c.fillRect(2, 21, 8, 5, 'charcoal');
    c.hline(2, 21, 8, 'ink');
    c.hline(1, 1, 8, 'white');
  };
}

// Props that hang on the wall.

function clockFace(style) {
  return (c) => {
    const hands = (x, y) => {
      c.vline(x, y - 2, 3, 'ink');
      c.hline(x, y, 3, 'ink');
    };
    if (style === 0) {
      c.fillEllipse(0, 0, 9, 9, 'charcoal');
      c.fillEllipse(1, 1, 7, 7, 'white');
      for (const [x, y] of [[4, 1], [4, 7], [1, 4], [7, 4]]) c.set(x, y, 'gray');
      hands(4, 4);
    } else if (style === 1) {
      solid(c, 0, 0, 9, 9, WOOD, 1);
      c.fillRect(1, 1, 7, 7, 'cloud');
      c.fillRect(1, 1, 7, 1, 'white');
      hands(4, 4);
    } else {
      c.fillEllipse(0, 0, 9, 9, 'mustard-dark');
      c.fillEllipse(0, 0, 9, 8, 'mustard');
      c.fillEllipse(1, 1, 7, 7, 'cloud');
      hands(4, 4);
      c.set(5, 5, 'cloth-red');
    }
  };
}

function frameOf(tones, scene) {
  return (c, w, h) => {
    solid(c, 0, 0, w, h, tones, 0);
    c.fillRect(1, 1, w - 2, h - 2, 'cloud');
    scene(c, 1, 1, w - 2, h - 2);
  };
}

const scenes = {
  landscape(c, x, y, w, h) {
    c.fillRect(x, y, w, h, 'sky-light');
    c.fillEllipse(x + w - 5, y + 1, 3, 3, 'lamp');
    c.fillEllipse(x - 2, y + Math.floor(h * 0.5), Math.ceil(w * 0.8), h, 'leaf');
    c.fillEllipse(x + Math.floor(w * 0.4), y + Math.floor(h * 0.62), Math.ceil(w * 0.8), h, 'leaf-dark');
  },
  abstract(c, x, y, w, h) {
    c.fillRect(x, y, w, h, 'cloud');
    c.fillRect(x, y, Math.ceil(w * 0.45), h, 'cloth-blue');
    c.fillEllipse(x + Math.floor(w * 0.3), y + 1, Math.ceil(w * 0.4), Math.max(3, h - 3), 'mustard');
    c.fillRect(x + Math.floor(w * 0.65), y + Math.floor(h * 0.45), Math.ceil(w * 0.35), Math.ceil(h * 0.55), 'cloth-red');
  },
  city(c, x, y, w, h) {
    c.fillRect(x, y, w, h, 'dusk');
    c.fillRect(x, y + Math.floor(h * 0.55), w, h, 'sky-deep');
    let left = x;
    let i = 0;
    while (left < x + w) {
      const width = 2 + (i % 2);
      const height = 2 + ((i * 3) % Math.max(2, Math.floor(h * 0.6)));
      c.fillRect(left, y + h - height, Math.min(width, x + w - left), height, 'night');
      if (height > 3) c.set(left, y + h - height + 1, 'lamp');
      left += width + 1;
      i += 1;
    }
    c.set(x + w - 3, y + 1, 'white');
  },
  vase(c, x, y, w, h) {
    c.fillRect(x, y, w, h, 'cloud');
    const mid = x + Math.floor(w / 2);
    c.fillEllipse(mid - 2, y + Math.floor(h * 0.45), 4, Math.ceil(h * 0.55), 'cloth-blue');
    c.vline(mid, y + 1, Math.floor(h * 0.45), 'leaf');
    c.set(mid - 1, y + 1, 'cloth-red');
    c.set(mid + 1, y + 2, 'cloth-red');
  },
};

function whiteboard(style) {
  return (c, w, h) => {
    solid(c, 0, 0, w, h - 2, METAL, 1);
    c.fillRect(1, 1, w - 2, h - 5, 'white');
    if (style === 0) {
      c.drawMap(3, 3, ['bbbbbb..rrrr', '.........r..', 'bbb.bbbb.rrr', '..........r.'], legend);
      c.drawMap(17, 3, ['.b...', 'bbb.b', '.b.bb'], legend);
    } else if (style === 1) {
      for (let i = 0; i < 5; i++) {
        const height = 3 + ((i * 5) % 7);
        c.fillRect(4 + i * 4, 11 - height, 3, height, ['cloth-blue', 'leaf', 'cloth-red', 'mustard', 'sky'][i]);
      }
      c.hline(3, 11, 21, 'slate');
      c.vline(3, 3, 9, 'slate');
    } else {
      for (let i = 0; i < 4; i++) {
        c.fillRect(3 + i * 6, 3, 4, 4, ['lamp', 'sky-light', 'cloth-red-light', 'leaf-light'][i]);
        c.hline(3 + i * 6, 9 + (i % 2), 4, 'gray');
      }
    }
    c.fillRect(3, h - 3, w - 6, 1, 'gray');
    c.set(5, h - 4, 'cloth-red');
    c.set(7, h - 4, 'cloth-blue');
    c.hline(2, h - 2, w - 4, 'silver');
  };
}

function corkboard(style) {
  return (c, w, h) => {
    solid(c, 0, 0, w, h, WOOD, style === 2 ? 3 : 1);
    c.fillRect(1, 1, w - 2, h - 2, 'wood-light');
    c.fillRect(1, 1, w - 2, 1, 'mustard-light');
    if (style === 0) {
      c.fillRect(3, 3, 4, 5, 'white');
      c.fillRect(9, 2, 4, 3, 'lamp');
      c.fillRect(11, 6, 5, 3, 'sky-light');
      c.set(4, 3, 'cloth-red');
      c.set(10, 2, 'cloth-blue');
    } else if (style === 1) {
      for (let i = 0; i < 3; i++) {
        c.fillRect(3 + i * 5, 3, 4, 3, 'white');
        c.fillRect(3 + i * 5, 7, 4, 3, i === 1 ? 'lamp' : 'cloud');
        c.set(4 + i * 5, 3, 'cloth-red');
      }
    } else {
      c.fillRect(3, 3, 6, 6, 'cloud');
      c.drawMap(4, 4, ['rrr', 'rwr', 'rrr'].map((row) => row.replace(/w/g, 'b')), legend);
      c.fillRect(11, 3, 4, 4, 'white');
      c.set(12, 3, 'cloth-blue');
      c.fillRect(11, 8, 4, 2, 'leaf-light');
    }
  };
}

function wallShelf(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      bookRow(c, 1, 5, 7, 2, 5);
      c.fillRoundRect(10, 1, 4, 4, 1, 'leaf');
      c.fillRect(11, 4, 2, 1, 'wood-dark');
    } else if (style === 1) {
      mug(c, 1, 3);
      mug(c, 4, 3);
      c.fillRect(8, 0, 5, 5, 'wood-dark');
      c.fillRect(9, 1, 3, 3, 'sky-light');
    } else {
      solid(c, 1, 1, 5, 4, MUSTARD, 1);
      solid(c, 7, 2, 6, 3, BLUE, 1);
      c.hline(2, 2, 3, 'white');
    }
    solid(c, 0, 5, w, 2, WOOD, 0);
    c.fillRect(1, 7, 2, 1, 'wood-dark');
    c.fillRect(w - 3, 7, 2, 1, 'wood-dark');
    c.hline(0, base, 0, 'wood-dark');
  };
}

function certificate(style) {
  return (c, w, h) => {
    if (style === 0) {
      solid(c, 0, 0, w, h, MUSTARD, 0);
      c.fillRect(1, 1, 6, 7, 'white');
      c.hline(2, 3, 4, 'slate');
      c.hline(2, 4, 3, 'slate');
      c.fillRect(4, 6, 2, 2, 'cloth-red');
    } else if (style === 1) {
      solid(c, 0, 0, w, h, DARK, 0);
      c.fillRect(1, 1, 6, 7, 'cloud');
      c.hline(2, 2, 4, 'slate');
      c.hline(2, 4, 4, 'slate');
      c.set(5, 6, 'lamp');
    } else {
      solid(c, 0, 1, w, h - 2, WOOD, 1);
      c.fillRect(1, 2, 6, 5, 'mustard');
      c.hline(2, 3, 4, 'mustard-dark');
      c.hline(2, 5, 3, 'mustard-dark');
    }
  };
}

function calendar(style) {
  return (c, w, h) => {
    const head = ['cloth-red', 'cloth-blue', 'leaf'][style];
    c.fillRect(0, 1, w, h - 1, 'white');
    c.fillRect(0, 1, w, 3, head);
    c.hline(0, 1, w, `${head}-light`.replace('leaf-light', 'leaf-light'));
    c.set(1, 0, 'charcoal');
    c.set(w - 2, 0, 'charcoal');
    if (style === 2) {
      c.fillRect(2, 5, 4, 4, 'cloud');
      c.fillRect(3, 6, 2, 2, 'ink');
    } else {
      for (let row = 0; row < 3; row++) {
        for (let col = 0; col < 3; col++) c.set(1 + col * 2, 5 + row * 2, row === 1 && col === 1 ? head : 'slate');
      }
    }
    c.hline(0, h - 1, w, 'silver');
  };
}

function wallScreen(style) {
  return (c, w, h, look) => {
    const lit = look === 'busy';
    if (style === 0) {
      screen(c, 0, 0, w, h - 2, lit);
    } else if (style === 1) {
      solid(c, 0, 0, w, h - 2, METAL, 1);
      c.fillRect(1, 1, w - 2, h - 4, lit ? 'night' : 'charcoal');
      if (lit) {
        for (let i = 0; i < 5; i++) {
          const height = 3 + ((i * 5) % 7);
          c.fillRect(3 + i * 4, h - 5 - height, 3, height, ['cloth-blue', 'leaf', 'lamp', 'cloth-red', 'sky'][i]);
        }
        c.hline(3, h - 5, 19, 'gray');
      }
    } else {
      screen(c, 0, 0, w, h - 2, false);
      if (lit) {
        c.fillRect(1, 1, w - 2, h - 4, 'sky');
        c.fillRect(1, h - 6, w - 2, 3, 'navy');
        c.hline(3, h - 5, 12, 'white');
        c.fillRect(4, 3, 8, 4, 'sky-light');
        c.fillRect(14, 3, 6, 6, 'leaf');
      }
    }
    c.fillRect(Math.floor(w / 2) - 2, h - 2, 4, 2, 'slate');
  };
}

// Mirrors 9 by 15: an oval, a tall pane with a rounded top and a full pane on a bracket.
export function mirrorDrawers() {
  return [
    (c, w, h) => {
      c.fillEllipse(0, 0, w, h, 'wood-dark');
      c.fillEllipse(1, 1, w - 2, h - 2, 'wood');
      c.fillEllipse(2, 2, w - 4, h - 4, 'sky-light');
      c.vline(3, 4, 4, 'white');
      c.set(4, 3, 'white');
    },
    (c, w, h) => {
      c.fillRoundRect(0, 0, w, h, 3, 'mustard-dark');
      c.fillRoundRect(1, 1, w - 2, h - 2, 2, 'sky-light');
      c.vline(2, 3, 5, 'white');
      c.set(3, 2, 'white');
      c.hline(1, h - 2, w - 2, 'sky');
    },
    (c, w, h) => {
      solid(c, 0, 0, w, h, METAL, 1);
      c.fillRect(1, 1, w - 2, h - 3, 'sky-light');
      c.fillPolygon([[2, 1], [5, 1], [2, 8], [1, 8]], 'white');
      c.fillRect(3, 8, 5, 5, 'sky');
    },
  ];
}

function single(canvas) {
  return { idle: canvas };
}

// The first variant of the shared props, for groups that draw only one.
const firstOf = (width, height, draw) => three(width, height, [draw])[0].idle;
export const clock = () => firstOf(9, 9, clockFace(0));
export const plantMedium = () => plantVariants(11, 18)[0];
export const plantTall = () => plantVariants(12, 26)[0];
export const bookshelf = () => firstOf(18, 29, bookshelfDrawers()[0]);
export const pictureSmall = () => firstOf(12, 9, frameOf(WOOD, scenes.landscape));
export const pictureWide = () => firstOf(21, 12, frameOf(WOOD, scenes.landscape));
export const corkboard1 = () => firstOf(18, 12, corkboard(0));
export { corkboard1 as corkboard };
export const wallShelf1 = () => firstOf(14, 8, wallShelf(0));
export { wallShelf1 as wallShelf };
export const calendar1 = () => firstOf(8, 11, calendar(0));
export { calendar1 as calendar };

// The clock, the pictures and the other props that several groups share, three variants each.
export const sharedProps = {
  clock: () => three(9, 9, [clockFace(0), clockFace(1), clockFace(2)]),
  'picture-small': () => three(12, 9, [frameOf(WOOD, scenes.landscape), frameOf(DARK, scenes.abstract), frameOf(PAPER, scenes.vase)]),
  'picture-wide': () => three(21, 12, [frameOf(WOOD, scenes.landscape), frameOf(DARK, scenes.city), frameOf(METAL, scenes.abstract)]),
  corkboard: () => three(18, 12, [corkboard(0), corkboard(1), corkboard(2)]),
  'wall-shelf': () => three(14, 8, [wallShelf(0), wallShelf(1), wallShelf(2)]),
  calendar: () => three(8, 11, [calendar(0), calendar(1), calendar(2)]),
  mirror: () => three(9, 15, mirrorDrawers()),
  'plant-small': () => plantLooks(8, 9),
  'plant-medium': () => plantLooks(11, 18),
  'plant-tall': () => plantLooks(12, 26),
  bookshelf: () => three(18, 29, bookshelfDrawers()),
};

export function officeProps() {
  const shared = (kind, size) => (kind in sharedProps ? sharedProps[kind]() : size);
  return {
    ...workstations(),
    'meeting-table': three(42, 14, [meetingTable(0), meetingTable(1), meetingTable(2)], ['idle', 'busy']),
    copier: three(18, 20, [copier(0), copier(1), copier(2)], ['idle', 'busy']),
    partition: three(5, 21, [partition(0), partition(1), partition(2)]),
    'plant-medium': shared('plant-medium'),
    'filing-cabinet': three(9, 20, [filingCabinet(0), filingCabinet(1), filingCabinet(2)]),
    'filing-cabinet-low': three(9, 14, [filingCabinet(1), filingCabinet(2), filingCabinet(0)]),
    bookshelf: shared('bookshelf'),
    credenza: three(21, 15, [credenza(0), credenza(1), credenza(2)]),
    'water-cooler': three(9, 21, [waterCooler(0), waterCooler(1), waterCooler(2)]),
    'coffee-station': three(18, 18, [coffeeStation(0), coffeeStation(1), coffeeStation(2)], ['idle', 'busy']),
    'plant-tall': shared('plant-tall'),
    'plant-small': plantLooks(8, 12),
    'trash-bin': three(8, 8, [trashBin(0), trashBin(1), trashBin(2)]),
    'coat-rack': three(9, 27, [coatRack(0), coatRack(1), coatRack(2)]),
    sofa: three(27, 14, [sofaDrawer(0, BLUE, RED), sofaDrawer(1, RED, MUSTARD), sofaDrawer(2, NAVY, null)]),
    locker: three(12, 26, [lockers(0), lockers(1), lockers(2)]),
    safe: three(12, 12, [safe(0), safe(1), safe(2)]),
    'vending-machine': three(15, 30, [vendingMachine(0), vendingMachine(1), vendingMachine(2)], ['idle', 'busy']),
    clock: shared('clock'),
    'picture-small': shared('picture-small'),
    'picture-wide': shared('picture-wide'),
    whiteboard: three(27, 15, [whiteboard(0), whiteboard(1), whiteboard(2)]),
    corkboard: shared('corkboard'),
    'wall-shelf': shared('wall-shelf'),
    certificate: three(8, 9, [certificate(0), certificate(1), certificate(2)]),
    calendar: shared('calendar'),
    'wall-screen': three(24, 15, [wallScreen(0), wallScreen(1), wallScreen(2)], ['idle', 'busy']),
  };
}

// Curtains over a window of `width` x `height` glass, drawn by the client on top of the room.
// Closed curtains: a rod with end knobs, cloth in vertical folds of two tones and a hem.
export function curtainsClosed(width, height) {
  const canvas = blank(width, height);
  canvas.fillRect(0, 1, width, height - 1, 'cloud');
  for (let x = 1; x < width; x += 4) {
    canvas.vline(x, 2, height - 3, 'white');
    if (x + 2 < width) canvas.vline(x + 2, 2, height - 3, 'silver');
  }
  canvas.hline(0, height - 1, width, 'silver');
  canvas.hline(0, 0, width, 'gray');
  canvas.set(0, 0, 'slate');
  canvas.set(width - 1, 0, 'slate');
  return canvas;
}

// Open curtains: the same rod and cloth gathered at both sides with a tie, the glass left clear.
export function curtainsOpen(width, height) {
  const canvas = blank(width, height);
  const gather = Math.max(3, Math.round(width / 6));
  for (const x of [0, width - gather]) {
    canvas.fillRect(x, 1, gather, height - 1, 'cloud');
    canvas.vline(x + 1, 2, height - 3, 'white');
    canvas.vline(x + gather - 2, 2, height - 3, 'silver');
    canvas.hline(x, height - 1, gather, 'silver');
    canvas.hline(x, Math.floor(height * 0.6), gather, 'gray');
  }
  canvas.hline(0, 0, width, 'gray');
  canvas.set(0, 0, 'slate');
  canvas.set(width - 1, 0, 'slate');
  return canvas;
}

// Curtains closed and open come for each window size (office windows are 21x12), named
// `<group>/curtains/<closed|open>_<width>x<height>`. Extra sprites (overlays) can be passed in.
// `props[kind]` is one looks object, or an array of three looks objects: the first is named
// `<group>/<kind>/<look>`, the others `<group>/<kind>-v2/<look>` and `<group>/<kind>-v3/<look>`.
export function propSprites(group, props, windowSizes = [[21, 12]], extra = []) {
  const sprites = [];
  for (const [kind, entry] of Object.entries(props)) {
    const variants = Array.isArray(entry) ? entry : [entry];
    variants.forEach((looks, index) => {
      const name = index === 0 ? kind : `${kind}-v${index + 1}`;
      for (const [look, canvas] of Object.entries(looks)) {
        sprites.push({ id: `${group}/${name}/${look}`, canvas });
      }
    });
  }
  for (const [width, height] of windowSizes) {
    const size = `${width}x${height}`;
    sprites.push({ id: `${group}/curtains/closed_${size}`, canvas: curtainsClosed(width, height) });
    sprites.push({ id: `${group}/curtains/open_${size}`, canvas: curtainsOpen(width, height) });
  }
  return [...sprites, ...extra];
}

export const officeGroup = {
  name: 'office',
  draw() {
    return propSprites('office', officeProps());
  },
};
