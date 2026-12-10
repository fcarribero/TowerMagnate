import { PixelCanvas } from '../canvas.mjs';
import { TONES, solid } from '../units/fittings.mjs';
import { legend as officeLegend, propSprites, sharedProps, three } from './office.mjs';

// Housekeeping props, placed by the client on top of the bare room
// (units/housekeeping/empty_day). Looks: `idle` with nobody on shift, `busy` with the crew in
// (machines running). The crew walks in as people, never as props. Every kind has three
// variants of one size, as in packages/engine-cs/fixtures/client/interior.json.

export const legend = {
  ...officeLegend,
  n: 'night',
  y: 'lamp',
};

export function map(rows) {
  const width = Math.max(...rows.map((row) => row.length));
  const canvas = new PixelCanvas(width, rows.length);
  canvas.drawMap(0, 0, rows, legend);
  return canvas;
}

export function idle(canvas) {
  return { idle: canvas };
}

const { wood: WOOD, metal: METAL, steel: STEEL, paper: PAPER, blue: BLUE, red: RED, mustard: MUSTARD, navy: NAVY, dark: DARK } = TONES;

function wheels(c, left, width, base) {
  c.fillRect(left, base, 2, 1, 'ink');
  c.fillRect(left + width - 2, base, 2, 1, 'ink');
}

function cart(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      c.fillRect(0, 0, 1, h - 1, 'gray');
      c.fillRect(w - 1, 0, 1, h - 1, 'gray');
      for (const y of [4, 8]) solid(c, 0, y, w, 1, METAL, 0);
      solid(c, 1, 1, 6, 3, PAPER, 1);
      solid(c, 8, 2, 5, 2, BLUE, 1);
      solid(c, 2, 5, 7, 3, PAPER, 1);
      c.fillRect(10, 5, 3, 3, 'cloth-blue-light');
    } else if (style === 1) {
      c.fillPolygon([[1, 0], [w - 1, 0], [w - 2, 8], [2, 8]], 'cloth-blue');
      c.fillRect(2, 0, w - 4, 3, 'cloud');
      c.fillRect(4, 1, 4, 2, 'white');
      c.hline(1, 8, w - 2, 'gray');
      c.vline(1, 8, 3, 'gray');
      c.vline(w - 2, 8, 3, 'gray');
    } else {
      solid(c, 0, 4, w, 2, WOOD, 0);
      solid(c, 0, 8, w, 1, WOOD, 0);
      c.fillRect(1, 5, 1, 6, 'wood-dark');
      c.fillRect(w - 2, 5, 1, 6, 'wood-dark');
      c.fillRoundRect(2, 0, 4, 4, 1, 'mustard');
      c.fillRect(8, 1, 2, 3, 'sky');
      c.fillRect(11, 1, 2, 3, 'cloth-red');
      c.fillRect(3, 6, 8, 2, 'white');
    }
    wheels(c, 1, w - 2, base);
  };
}

function laundryBasket(style) {
  return (c, w, h) => {
    if (style === 0) {
      solid(c, 0, 2, w, 7, MUSTARD, 2);
      for (const y of [4, 6]) c.hline(1, y, w - 2, 'mustard-dark');
      for (let x = 2; x < w - 1; x += 3) c.vline(x, 3, 5, 'mustard-light');
      c.fillRoundRect(1, 0, 8, 3, 1, 'white');
    } else if (style === 1) {
      solid(c, 0, 1, w, 8, BLUE, 1);
      c.fillRect(0, 3, 2, 2, 'cloth-blue-dark');
      c.fillRect(w - 2, 3, 2, 2, 'cloth-blue-dark');
      c.fillRect(3, 0, 5, 2, 'cloud');
      c.hline(1, 6, w - 2, 'cloth-blue-dark');
    } else {
      c.fillPolygon([[1, 2], [w - 1, 2], [w - 2, 9], [2, 9]], 'gray');
      c.fillEllipse(1, 0, 9, 4, 'cloud');
      c.fillEllipse(3, 0, 5, 2, 'white');
      c.vline(3, 4, 4, 'slate');
    }
  };
}

function ironingBoard(style) {
  return (c, w, h, look) => {
    const busy = look === 'busy';
    const base = h - 1;
    if (style === 0) {
      c.fillPolygon([[0, 6], [18, 6], [20, 8], [18, 9], [0, 9]], 'cloud');
      c.hline(1, 6, 16, 'white');
      c.fillPolygon([[4, 9], [6, 9], [13, base + 1], [11, base + 1]], 'gray');
      c.fillPolygon([[15, 9], [17, 9], [9, base + 1], [7, base + 1]], 'slate');
    } else if (style === 1) {
      c.fillRoundRect(0, 6, 21, 3, 1, 'sky-light');
      c.hline(2, 6, 17, 'white');
      c.fillRect(3, 9, 2, h - 9, 'charcoal');
      c.fillRect(16, 9, 2, h - 9, 'charcoal');
      c.hline(3, 12, 15, 'slate');
    } else {
      c.fillRoundRect(0, 5, 21, 3, 1, 'cloth-red-light');
      c.fillRect(8, 8, 5, 5, 'charcoal');
      c.hline(5, base, 11, 'charcoal');
      c.hline(4, 11, 4, 'gray');
      c.hline(13, 11, 4, 'gray');
    }
    // The iron stands on the board; hot and lit while someone irons.
    c.fillRoundRect(2, 3, 6, 3, 1, busy ? 'lamp' : 'gray');
    c.hline(2, 3, 6, busy ? 'lamp-glow' : 'silver');
    c.fillRect(3, 1, 3, 2, 'charcoal');
    if (busy) c.set(9, 4, 'white');
  };
}

function foldingTable(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      solid(c, 0, 5, w, 2, WOOD, 0);
      c.fillRect(2, 7, 2, 5, 'wood-dark');
      c.fillRect(w - 4, 7, 2, 5, 'wood-dark');
      solid(c, 2, 2, 8, 3, PAPER, 1);
      solid(c, 12, 1, 7, 4, BLUE, 1);
    } else if (style === 1) {
      solid(c, 0, 4, w, 2, METAL, 0);
      c.fillRect(1, 6, 1, 6, 'slate');
      c.fillRect(w - 2, 6, 1, 6, 'slate');
      solid(c, 2, 9, w - 4, 1, STEEL, 0);
      solid(c, 3, 1, 9, 3, PAPER, 1);
      c.fillRect(15, 2, 4, 2, 'cloth-blue-light');
    } else {
      solid(c, 0, 5, w, 3, PAPER, 1);
      c.fillPolygon([[2, 8], [4, 8], [8, base + 1], [6, base + 1]], 'gray');
      c.fillPolygon([[w - 4, 8], [w - 2, 8], [w - 6, base + 1], [w - 8, base + 1]], 'gray');
      c.fillRect(4, 3, 10, 2, 'cloud');
      c.fillRect(16, 3, 2, 2, 'silver');
      c.fillRect(19, 4, 3, 1, 'cloth-red');
    }
  };
}

function mopBucket(style) {
  return (c, w, h) => {
    const base = h - 1;
    const color = [MUSTARD, BLUE, STEEL][style];
    c.vline(8, 0, 6, 'wood-dark');
    c.fillRoundRect(6, 0, 4, 2, 1, 'cloud');
    c.fillRect(7, 1, 3, 3, 'cloud');
    solid(c, 1, 5, 9, 7, color, 2);
    c.hline(1, 5, 9, color[0]);
    c.fillRect(2, 6, 7, 1, 'sky');
    if (style === 1) c.fillRect(0, 7, 2, 3, 'gray');
    if (style === 2) c.fillRect(4, 8, 3, 2, 'lamp');
    c.fillRect(1, base, 2, 1, 'ink');
    c.fillRect(8, base, 2, 1, 'ink');
  };
}

function linenShelf(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      c.fillRect(0, 0, 2, h, 'wood-dark');
      c.fillRect(w - 2, 0, 2, h, 'wood-dark');
      for (const y of [8, 17, 25]) solid(c, 0, y, w, 2, WOOD, 0);
      for (let row = 0; row < 3; row++) {
        const y = [8, 17, 25][row];
        solid(c, 2, y - 6, 7, 6, row % 2 ? BLUE : PAPER, 1);
        solid(c, 10, y - 5, 8, 5, row === 1 ? PAPER : BLUE, 1);
      }
    } else if (style === 1) {
      for (const x of [0, w - 1]) c.vline(x, 0, h, 'gray');
      for (const y of [7, 15, 23]) c.hline(0, y, w, 'silver');
      for (let row = 0; row < 3; row++) {
        const y = [7, 15, 23][row];
        solid(c, 1, y - 5, 9, 5, PAPER, 1);
        solid(c, 11, y - 6, 9, 6, row === 0 ? RED : PAPER, 1);
      }
      c.hline(0, base, w, 'slate');
    } else {
      solid(c, 0, 0, w, h, WOOD, 1);
      for (let row = 0; row < 3; row++) {
        for (let col = 0; col < 2; col++) {
          const left = 2 + col * 9;
          const top = 2 + row * 8;
          c.fillRect(left, top, 8, 7, 'wood-dark');
          solid(c, left + 1, top + 2, 6, 5, [PAPER, BLUE, TONES.red][(row + col) % 3], 1);
        }
      }
    }
  };
}

function machine(style, body, accent) {
  return (c, w, h, look) => {
    const busy = look === 'busy';
    const base = h - 1;
    if (style === 0) {
      solid(c, 0, 0, w, h - 1, body, 1);
      c.fillRect(1, 1, 8, 2, accent[1]);
      c.set(11, 2, busy ? 'lamp-glow' : 'gray');
      c.fillEllipse(2, 5, 11, 10, 'charcoal');
      c.fillEllipse(3, 6, 9, 8, busy ? 'sky' : 'slate');
      if (busy) c.fillEllipse(4, 8, 5, 4, 'sky-light');
    } else if (style === 1) {
      solid(c, 0, 0, w, h - 1, STEEL, 1);
      c.fillRect(1, 1, w - 2, 4, 'charcoal');
      c.set(3, 2, busy ? 'leaf' : 'gray');
      c.set(6, 2, busy ? 'lamp' : 'gray');
      c.fillRoundRect(3, 7, 9, 8, 3, 'slate');
      c.fillRoundRect(4, 8, 7, 6, 2, busy ? 'sky' : 'charcoal');
    } else {
      solid(c, 0, 4, w, h - 5, body, 1);
      solid(c, 0, 0, w, 5, accent, 1);
      c.hline(1, 3, w - 2, 'silver');
      c.fillRect(2, 6, 3, 1, 'charcoal');
      c.set(9, 6, busy ? 'lamp-glow' : 'gray');
      c.fillRect(3, 9, 9, 5, 'slate');
      if (busy) c.fillRect(4, 10, 7, 3, 'sky');
    }
    c.fillRect(1, base, 2, 1, 'charcoal');
    c.fillRect(w - 3, base, 2, 1, 'charcoal');
  };
}

function sink(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      c.vline(5, 0, 3, 'silver');
      c.hline(5, 0, 3, 'silver');
      c.set(7, 1, 'sky');
      solid(c, 0, 3, w, 4, PAPER, 2);
      c.fillRect(4, 7, 4, 9, 'white');
      c.vline(7, 7, 9, 'cloud');
      c.hline(2, base, 8, 'silver');
    } else if (style === 1) {
      c.vline(6, 0, 3, 'gray');
      c.hline(4, 0, 3, 'gray');
      solid(c, 0, 3, w, 3, STEEL, 1);
      c.fillRect(1, 4, w - 2, 1, 'slate');
      solid(c, 0, 6, w, 11, WOOD, 1);
      c.vline(6, 8, 7, 'wood-dark');
      c.hline(3, 9, 1, 'silver');
      c.hline(8, 9, 1, 'silver');
      c.fillRect(1, base, 2, 1, 'wood-dark');
      c.fillRect(w - 3, base, 2, 1, 'wood-dark');
    } else {
      c.vline(3, 0, 3, 'silver');
      c.hline(3, 0, 4, 'silver');
      c.set(6, 1, 'sky');
      solid(c, 0, 4, w, 5, METAL, 2);
      c.fillRect(2, 5, w - 4, 2, 'slate');
      c.fillRect(1, 9, 2, h - 9, 'gray');
      c.fillRect(w - 3, 9, 2, h - 9, 'gray');
      c.hline(3, 14, w - 6, 'gray');
    }
  };
}

function supplyCabinet(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      solid(c, 0, 0, w, h, METAL, 1);
      c.vline(9, 2, h - 4, 'slate');
      c.fillRect(1, 2, 8, h - 5, 'gray');
      c.fillRect(10, 2, 7, h - 5, 'gray');
      pull(c, 7, 14, 1);
      pull(c, 11, 14, 1);
      c.hline(1, h - 4, w - 2, 'slate');
    } else if (style === 1) {
      solid(c, 0, 0, w, h, WOOD, 1);
      c.fillRect(2, 2, 14, 13, 'wood-dark');
      c.fillRect(3, 3, 5, 11, 'glass');
      c.fillRect(10, 3, 5, 11, 'glass');
      c.fillRect(4, 10, 2, 3, 'cloth-blue');
      c.fillRect(11, 8, 3, 5, 'lamp');
      c.vline(9, 3, 11, 'wood');
      c.vline(9, 18, 8, 'wood-dark');
      c.vline(8, 22, 2, 'silver');
      c.vline(10, 22, 2, 'silver');
    } else {
      solid(c, 0, 0, w, h, STEEL, 1);
      for (const y of [6, 12, 18, 24]) c.hline(1, y, w - 2, 'slate');
      for (const [x, y, color] of [[2, 1, 'cloth-blue'], [8, 2, 'lamp'], [13, 1, 'cloth-red'], [3, 8, 'white'], [10, 7, 'leaf'], [5, 14, 'cloud'], [12, 14, 'sky']]) {
        c.fillRect(x, y, 3, 4, color);
      }
      c.fillRect(2, 25, 14, 3, 'slate');
    }
    c.fillRect(1, base, 3, 1, 'charcoal');
    c.fillRect(w - 4, base, 3, 1, 'charcoal');
  };
}

function pull(c, x, y, w = 2) {
  c.hline(x, y, w, 'silver');
}

function timeClockDrawer(style) {
  return (c) => {
    if (style === 0) {
      solid(c, 0, 0, 8, 8, METAL, 1);
      c.fillEllipse(1, 1, 5, 5, 'white');
      c.set(3, 2, 'ink');
      c.set(3, 3, 'ink');
      c.hline(2, 3, 2, 'ink');
      c.hline(1, 7, 6, 'slate');
    } else if (style === 1) {
      solid(c, 0, 0, 8, 8, DARK, 1);
      c.fillRect(1, 1, 6, 3, 'leaf');
      c.hline(2, 2, 4, 'leaf-dark');
      c.fillRect(2, 5, 4, 1, 'ink');
    } else {
      c.fillRoundRect(0, 0, 8, 8, 3, 'gray');
      c.fillRoundRect(0, 0, 8, 7, 3, 'silver');
      c.fillRect(2, 1, 4, 3, 'charcoal');
      c.fillRect(3, 5, 2, 2, 'cloth-red');
    }
  };
}

function detergentDrawer(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      c.fillRoundRect(1, 0, 3, 5, 1, 'cloth-blue');
      c.fillRect(2, 2, 1, 2, 'white');
      c.fillRoundRect(5, 1, 3, 4, 1, 'white');
      c.fillRect(6, 0, 1, 1, 'cloth-red');
      c.fillRoundRect(9, 0, 4, 5, 1, 'leaf');
      c.fillRect(14, 1, 2, 4, 'lamp');
    } else if (style === 1) {
      solid(c, 1, 0, 5, 5, MUSTARD, 1);
      solid(c, 7, 1, 4, 4, BLUE, 1);
      solid(c, 12, 0, 4, 5, RED, 1);
    } else {
      c.fillRoundRect(1, 1, 2, 4, 1, 'sky');
      c.fillRoundRect(4, 0, 2, 5, 1, 'white');
      c.fillRoundRect(7, 1, 2, 4, 1, 'cloth-red');
      c.fillRoundRect(10, 0, 2, 5, 1, 'leaf');
      c.fillRoundRect(13, 1, 3, 4, 1, 'mustard');
    }
    solid(c, 0, 5, w, 2, WOOD, 0);
    c.fillRect(1, 7, 2, 1, 'wood-dark');
    c.fillRect(w - 3, 7, 2, 1, 'wood-dark');
    c.hline(0, base, 0, 'wood-dark');
  };
}

const set = (draw) => [draw(0), draw(1), draw(2)];
const first = (width, height, draw) => three(width, height, [draw])[0];

// Single-variant helpers kept for groups that borrow a housekeeping prop.
export const sink0 = () => first(12, 18, sink(0));
export { sink0 as sink };
export const supplyCabinet0 = () => first(18, 30, supplyCabinet(0));
export { supplyCabinet0 as supplyCabinet };
export const mopBucket0 = () => first(11, 14, mopBucket(0));
export { mopBucket0 as mopBucket };
export const timeClock = () => first(8, 8, timeClockDrawer(0));
export const detergentShelf = () => first(17, 8, detergentDrawer(0));

export function housekeepingProps() {
  const busy = ['idle', 'busy'];
  return {
    'linen-shelf': three(21, 27, set(linenShelf)),
    washer: three(15, 17, [machine(0, PAPER, BLUE), machine(1, STEEL, STEEL), machine(2, PAPER, RED)], busy),
    dryer: three(15, 17, [machine(0, METAL, MUSTARD), machine(1, STEEL, STEEL), machine(2, METAL, NAVY)], busy),
    sink: three(12, 18, set(sink)),
    'supply-cabinet': three(18, 30, set(supplyCabinet)),
    cart: three(15, 12, set(cart)),
    'laundry-basket': three(11, 9, set(laundryBasket)),
    'ironing-board': three(21, 15, set(ironingBoard), busy),
    'folding-table': three(24, 12, set(foldingTable)),
    'mop-bucket': three(11, 14, set(mopBucket)),
    'time-clock': three(8, 8, set(timeClockDrawer)),
    'detergent-shelf': three(17, 8, set(detergentDrawer)),
    corkboard: sharedProps.corkboard(),
    calendar: sharedProps.calendar(),
    clock: sharedProps.clock(),
  };
}

export const housekeepingGroup = {
  name: 'housekeeping',
  draw() {
    return propSprites('housekeeping', housekeepingProps(), [[18, 11]]);
  },
};
