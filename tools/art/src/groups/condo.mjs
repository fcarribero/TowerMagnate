import { TONES, screen, solid } from '../units/fittings.mjs';
import { propSprites, sharedProps, sofaDrawer, three } from './office.mjs';

// Condo props that the client places on top of the bare condo room (units/condo/empty_day),
// like the office props. Looks: `idle` always; `busy` when the condo is occupied and the prop
// changes (lamps lit, TV on); `sleep` when someone is asleep in it (the bed, slept in but empty).
// Every kind has three variants of one size. The sizes match
// packages/engine-cs/fixtures/client/interior.json. No prop draws a person.

const { wood: WOOD, metal: METAL, steel: STEEL, paper: PAPER, blue: BLUE, red: RED, mustard: MUSTARD, navy: NAVY, dark: DARK, leaf: LEAF } = TONES;

function pull(c, x, y, w = 2, color = 'silver') {
  c.hline(x, y, w, color);
}

function plate(c, x, y) {
  c.fillRect(x, y, 3, 1, 'white');
  c.set(x + 1, y, 'cloud');
}

// The lower cabinets of a kitchen run: doors with pulls under a counter top `top` rows from the
// sheet top.
function counterRun(c, left, top, width, base, tones, topTones) {
  solid(c, left, top, width, 2, topTones, 0);
  solid(c, left, top + 2, width, base - top - 1, tones, 1);
  const doors = Math.max(2, Math.floor(width / 9));
  const step = Math.floor(width / doors);
  for (let i = 1; i < doors; i++) c.vline(left + i * step, top + 3, base - top - 4, tones[2]);
  for (let i = 0; i < doors; i++) pull(c, left + i * step + step - 4, top + 5, 1);
  c.fillRect(left + 1, base, 2, 1, 'charcoal');
  c.fillRect(left + width - 3, base, 2, 1, 'charcoal');
}

function kitchen(style) {
  return (c, w, h, look) => {
    const busy = look === 'busy';
    const base = h - 1;
    const counterTop = 22;
    if (style === 0) {
      solid(c, 0, 0, w, 11, WOOD, 1);
      c.vline(13, 1, 9, 'wood-dark');
      pull(c, 11, 8, 1);
      pull(c, 15, 8, 1);
      c.fillRect(1, 11, w - 2, 1, busy ? 'lamp-glow' : 'wood-dark');
      counterRun(c, 0, counterTop, w, base, WOOD, STEEL);
      c.fillRect(3, counterTop - 1, 8, 1, 'gray');
      c.fillRect(15, counterTop - 1, 3, 1, 'charcoal');
      c.fillRect(19, counterTop - 1, 3, 1, 'charcoal');
      if (busy) c.fillRect(16, counterTop - 4, 5, 3, 'silver');
      c.fillRect(7, 14, 1, 7, 'gray');
      c.hline(7, 14, 3, 'gray');
    } else if (style === 1) {
      c.hline(1, 4, w - 2, 'gray');
      for (const [x, color] of [[4, 'charcoal'], [9, 'slate'], [14, 'charcoal'], [20, 'slate']]) {
        c.vline(x, 4, 3, 'gray');
        c.fillRoundRect(x - 2, 7, 5, 4, 1, color);
      }
      counterRun(c, 0, counterTop, w, base, MUSTARD, PAPER);
      c.fillRect(3, counterTop - 1, 7, 1, 'gray');
      c.fillRect(17, counterTop - 4, 4, 3, busy ? 'cloth-red' : 'slate');
      c.hline(17, counterTop - 5, 4, 'silver');
      c.fillRect(21, 12, 4, 4, 'wood-light');
      c.fillRect(23, 14, 1, 1, 'wood-dark');
    } else {
      solid(c, 0, 0, w, 12, STEEL, 1);
      c.fillRect(3, 2, 8, 6, 'charcoal');
      c.fillRect(4, 3, 6, 1, 'gray');
      c.set(14, 3, busy ? 'lamp-glow' : 'gray');
      pull(c, 16, 3, 6, 'slate');
      counterRun(c, 0, counterTop, w, base, STEEL, METAL);
      c.fillRect(2, counterTop - 1, 11, 1, 'charcoal');
      c.fillRect(15, 26, 9, 6, 'charcoal');
      c.fillRect(16, 27, 7, 4, busy ? 'lamp' : 'slate');
      c.fillRect(2, counterTop - 3, 3, 2, 'white');
    }
  };
}

function fridge(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      solid(c, 0, 0, w, h, PAPER, 1);
      c.hline(1, 10, w - 2, 'silver');
      c.vline(11, 3, 5, 'gray');
      c.vline(11, 13, 8, 'gray');
    } else if (style === 1) {
      solid(c, 0, 0, w, h, TONES.red, 5);
      c.hline(2, 9, w - 4, 'cloth-red-dark');
      c.vline(11, 3, 4, 'silver');
      c.vline(11, 12, 8, 'silver');
      c.fillRect(2, 24, w - 4, 1, 'cloth-red-light');
    } else {
      solid(c, 0, 0, w, h, STEEL, 1);
      c.vline(6, 1, h - 3, 'gray-dark');
      c.vline(5, 6, 8, 'silver');
      c.vline(8, 6, 8, 'silver');
      c.fillRect(2, 2, 3, 1, 'sky-light');
    }
    c.fillRect(1, base, 2, 1, 'charcoal');
    c.fillRect(w - 3, base, 2, 1, 'charcoal');
  };
}

function tvStand(style) {
  return (c, w, h, look) => {
    const lit = look === 'busy';
    const base = h - 1;
    if (style === 0) {
      screen(c, 1, 0, 16, 10, lit);
      c.fillRect(7, 10, 4, 1, 'charcoal');
      solid(c, 0, 11, w, 6, WOOD, 1);
      c.hline(2, 13, w - 4, 'wood-dark');
      pull(c, 8, 14, 2);
      feet(c, 0, w, base);
    } else if (style === 1) {
      solid(c, 1, 0, 16, 11, DARK, 3);
      c.fillRect(3, 2, 10, 7, lit ? 'sky-light' : 'charcoal');
      if (lit) c.hline(3, 5, 10, 'white');
      c.set(14, 8, lit ? 'leaf' : 'gray');
      solid(c, 0, 11, w, 6, METAL, 1);
      c.fillRect(2, 13, 6, 3, 'slate');
      c.fillRect(10, 13, 6, 3, 'slate');
      feet(c, 0, w, base, 1, 'charcoal');
    } else {
      screen(c, 0, 0, w, 11, lit);
      c.fillRect(1, 12, w - 2, 1, 'wood-light');
      solid(c, 2, 13, w - 4, 4, WOOD, 1);
      c.fillRect(4, 15, 4, 1, 'wood-dark');
      c.fillRect(11, 14, 3, 2, 'cloth-blue');
      feet(c, 2, w - 4, base, 1);
    }
  };
}

function feet(c, left, width, base, rows = 2, color = 'wood-dark') {
  c.fillRect(left + 1, base - rows + 1, 2, rows, color);
  c.fillRect(left + width - 3, base - rows + 1, 2, rows, color);
}

function coffeeTable(style) {
  return (c, w, h, look) => {
    const busy = look === 'busy';
    const base = h - 1;
    if (style === 0) {
      solid(c, 0, 1, w, 3, WOOD, 1);
      c.fillRect(2, 4, 2, 4, 'wood-dark');
      c.fillRect(w - 4, 4, 2, 4, 'wood-dark');
      if (busy) {
        c.fillRect(3, 0, 5, 1, 'cloth-blue');
        c.fillRect(12, 0, 2, 1, 'white');
      }
    } else if (style === 1) {
      c.fillEllipse(1, 1, w - 2, 3, 'sky');
      c.fillEllipse(1, 1, w - 2, 2, 'sky-light');
      c.fillRect(9, 4, 3, 3, 'gray');
      c.hline(5, base, 11, 'slate');
      if (busy) c.fillRect(8, 0, 5, 1, 'white');
    } else {
      solid(c, 0, 1, w, 4, STEEL, 2);
      solid(c, 2, 5, w - 4, 2, WOOD, 0);
      c.fillRect(1, 5, 1, 3, 'charcoal');
      c.fillRect(w - 2, 5, 1, 3, 'charcoal');
      if (busy) c.fillRect(4, 0, 4, 1, 'cloth-red');
    }
  };
}

function chairBack(c, x, base, tones) {
  solid(c, x, base - 12, 5, 6, tones, 2);
  c.fillRect(x + 1, base - 6, 3, 2, tones[2]);
  c.vline(x + 1, base - 4, 4, 'wood-dark');
  c.vline(x + 3, base - 4, 4, 'wood-dark');
}

function diningTable(style) {
  return (c, w, h, look) => {
    const busy = look === 'busy';
    const base = h - 1;
    if (style === 0) {
      chairBack(c, 4, base - 2, WOOD);
      chairBack(c, 26, base - 2, WOOD);
      solid(c, 0, 5, w, 3, WOOD, 1);
      c.fillRect(2, 8, 2, 9, 'wood-dark');
      c.fillRect(w - 4, 8, 2, 9, 'wood-dark');
    } else if (style === 1) {
      chairBack(c, 5, base - 2, RED);
      chairBack(c, 26, base - 2, RED);
      c.fillEllipse(2, 5, 32, 4, 'wood-dark');
      c.fillEllipse(2, 4, 32, 4, 'wood-light');
      c.fillRect(16, 8, 4, 8, 'charcoal');
      c.hline(11, base, 14, 'charcoal');
    } else {
      solid(c, 0, 5, w, 3, PAPER, 1);
      c.fillRect(2, 8, 2, 9, 'gray');
      c.fillRect(w - 4, 8, 2, 9, 'gray');
      solid(c, 6, 11, 24, 3, WOOD, 1);
      c.fillRect(8, 14, 2, 3, 'wood-dark');
      c.fillRect(26, 14, 2, 3, 'wood-dark');
      chairBack(c, 4, 9, NAVY);
    }
    if (busy) {
      plate(c, 7, 4);
      plate(c, 24, 4);
      c.fillRect(15, 2, 2, 3, 'lamp');
      c.fillRect(15, 1, 2, 1, 'cloth-red');
      c.fillRect(19, 3, 3, 2, 'leaf');
    } else if (style !== 2) {
      c.fillRect(13, 4, 10, 1, 'cloud');
    }
  };
}

export function bedFrame(style, tones, blanket) {
  return (c, w, h, look) => {
    const base = h - 1;
    const sleep = look === 'sleep';
    const left = 0;
    if (style === 0) {
      solid(c, w - 6, 0, 6, h - 1, WOOD, 2);
      solid(c, left, 8, w - 4, 2, WOOD, 0);
      c.fillRect(1, 10, 3, 2, 'wood-dark');
      c.fillRect(w - 6, 10, 3, 2, 'wood-dark');
    } else if (style === 1) {
      solid(c, w - 4, 3, 4, h - 4, DARK, 1);
      solid(c, left, 7, w - 2, 4, DARK, 1);
      c.fillRect(2, 11, 3, 1, 'charcoal');
      c.fillRect(w - 8, 11, 3, 1, 'charcoal');
    } else {
      c.fillEllipse(w - 6, 0, 6, 8, 'gray');
      c.fillEllipse(w - 5, 1, 4, 6, 'wood-light');
      c.fillRect(w - 6, 4, 6, h - 4, 'slate');
      c.fillRect(w - 5, 4, 4, h - 6, 'cloud');
      c.vline(w - 6, 2, h - 3, 'gray');
      solid(c, left, 8, w - 4, 2, METAL, 0);
      c.vline(1, 10, 2, 'gray');
      c.vline(w - 7, 10, 2, 'gray');
    }
    const edge = style === 1 ? 6 : 7;
    const pillowWidth = w < 30 ? 6 : 9;
    const pillowLeft = w - 8 - pillowWidth;
    solid(c, 1, edge - 1, w - 9, 4, PAPER, 2);
    if (sleep) {
      solid(c, 1, edge - 1, Math.round(pillowLeft * 0.6), 5, blanket, 2);
      solid(c, pillowLeft, edge - 4, pillowWidth, 4, PAPER, 2);
      c.hline(pillowLeft + 2, edge - 1, pillowWidth - 4, 'silver');
    } else {
      solid(c, 1, edge - 2, pillowLeft + 1, 6, blanket, 2);
      c.vline(Math.floor(pillowLeft / 2), edge - 1, 4, blanket[2]);
      solid(c, pillowLeft, edge - 4, pillowWidth, 4, PAPER, 2);
      if (look === 'busy') c.fillRect(4, edge - 3, 3, 1, 'mustard');
    }
  };
}

function nightstand(style) {
  return (c, w, h, look) => {
    const lit = look === 'busy';
    const lamp = (x) => {
      c.fillPolygon([[x + 1, 0], [x + 5, 0], [x + 6, 5], [x, 5]], lit ? 'lamp-glow' : 'cloud');
      c.hline(x, 5, 7, lit ? 'lamp' : 'silver');
      c.fillRect(x + 3, 6, 1, 2, 'charcoal');
    };
    if (style === 0) {
      lamp(1);
      solid(c, 0, 8, w, 10, WOOD, 1);
      c.hline(1, 12, w - 2, 'wood-dark');
      pull(c, 3, 10, 3);
      pull(c, 3, 15, 3);
    } else if (style === 1) {
      lamp(1);
      solid(c, 0, 8, w, 2, WOOD, 0);
      c.fillRect(0, 10, 2, 8, 'wood-dark');
      c.fillRect(w - 2, 10, 2, 8, 'wood-dark');
      c.fillRect(2, 13, 5, 3, 'cloth-blue');
      c.hline(2, 12, 5, 'wood-dark');
      c.hline(1, 17, 7, 'wood-dark');
    } else {
      lamp(1);
      c.fillEllipse(0, 8, w, 3, 'gray');
      c.fillEllipse(0, 8, w, 2, 'silver');
      c.vline(4, 10, 7, 'slate');
      c.hline(1, 17, 7, 'slate');
    }
  };
}

function floorLamp(style) {
  return (c, w, h, look) => {
    const lit = look === 'busy';
    const base = h - 1;
    if (style === 0) {
      c.fillPolygon([[1, 0], [7, 0], [8, 7], [0, 7]], lit ? 'lamp-glow' : 'cloud');
      c.hline(0, 6, 8, lit ? 'lamp' : 'silver');
      c.vline(3, 7, 11, 'charcoal');
      c.fillEllipse(1, base - 1, 6, 2, 'charcoal');
    } else if (style === 1) {
      c.fillEllipse(0, 0, 8, 8, lit ? 'lamp-glow' : 'cloud');
      c.fillEllipse(0, 0, 8, 4, lit ? 'lamp' : 'white');
      c.vline(3, 8, 10, 'wood-dark');
      c.fillRect(1, base, 6, 1, 'wood-dark');
    } else {
      c.fillPolygon([[0, 0], [8, 0], [5, 5], [3, 5]], lit ? 'lamp-glow' : 'silver');
      c.hline(1, 0, 6, lit ? 'lamp' : 'white');
      c.vline(3, 5, 12, 'slate');
      c.fillPolygon([[3, 17], [0, base], [8, base], [4, 17]], 'charcoal');
    }
  };
}

function wardrobe(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      solid(c, 0, 0, w, h - 1, WOOD, 1);
      c.fillRect(1, 1, w - 2, 2, 'wood-light');
      c.vline(10, 4, 24, 'wood-dark');
      c.fillRect(1, 4, 9, 23, 'wood');
      c.fillRect(11, 4, 9, 23, 'wood');
      c.vline(8, 14, 3, 'silver');
      c.vline(12, 14, 3, 'silver');
      c.hline(1, 28, w - 2, 'wood-dark');
    } else if (style === 1) {
      solid(c, 0, 0, w, h - 1, PAPER, 1);
      c.fillRect(1, 2, 9, 27, 'sky-light');
      c.fillRect(11, 2, 9, 27, 'sky');
      c.fillPolygon([[3, 2], [6, 2], [3, 10], [1, 10]], 'white');
      c.fillPolygon([[13, 2], [16, 2], [13, 10], [11, 10]], 'sky-light');
      c.vline(10, 1, 28, 'silver');
    } else {
      solid(c, 0, 0, w, h - 1, MUSTARD, 1);
      c.fillRect(2, 2, 17, 17, 'mustard-dark');
      c.vline(10, 2, 17, 'mustard');
      pull(c, 8, 10, 1, 'charcoal');
      pull(c, 12, 10, 1, 'charcoal');
      for (const y of [21, 26]) {
        solid(c, 2, y, 17, 4, MUSTARD, 1);
        pull(c, 9, y + 1, 3, 'charcoal');
      }
    }
    c.fillRect(1, base, 3, 1, 'wood-dark');
    c.fillRect(w - 4, base, 3, 1, 'wood-dark');
  };
}

export function dresserDrawer(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      solid(c, 0, 0, w, h - 1, WOOD, 1);
      for (const y of [5, 9]) c.hline(1, y, w - 2, 'wood-dark');
      for (const y of [2, 7, 11]) pull(c, 9, y, 3);
      c.fillRect(1, base, 3, 1, 'wood-dark');
      c.fillRect(w - 4, base, 3, 1, 'wood-dark');
    } else if (style === 1) {
      solid(c, 0, 0, w, h - 3, PAPER, 1);
      c.vline(10, 3, h - 8, 'silver');
      c.hline(1, 3, w - 2, 'silver');
      pull(c, 8, 8, 1, 'gray');
      pull(c, 12, 8, 1, 'gray');
      pull(c, 9, 1, 3, 'gray');
      c.fillRect(2, h - 3, 2, 3, 'wood-dark');
      c.fillRect(w - 4, h - 3, 2, 3, 'wood-dark');
    } else {
      solid(c, 0, 4, w, 5, WOOD, 1);
      solid(c, 0, 0, 7, 4, MUSTARD, 1);
      c.fillRect(10, 1, 5, 3, 'sky-light');
      for (const x of [3, 9, 15]) c.vline(x, 5, 3, 'wood-dark');
      c.fillPolygon([[1, 9], [4, 9], [3, base + 1], [1, base + 1]], 'wood-dark');
      c.fillPolygon([[w - 5, 9], [w - 2, 9], [w - 2, base + 1], [w - 4, base + 1]], 'wood-dark');
      pull(c, 5, 6, 1);
    }
  };
}

const lookNames = { busy: ['idle', 'busy'], sleep: ['idle', 'busy', 'sleep'] };

export function condoProps() {
  const set = (draw) => [draw(0), draw(1), draw(2)];
  return {
    kitchen: three(27, 36, set(kitchen), lookNames.busy),
    fridge: three(14, 30, set(fridge)),
    sofa: three(
      29,
      12,
      [sofaDrawer(0, BLUE, RED), sofaDrawer(1, TONES.mustard, null), sofaDrawer(2, TONES.leaf, TONES.mustard)],
      lookNames.busy,
    ),
    armchair: three(14, 14, [sofaDrawer(0, TONES.mustard, null), sofaDrawer(1, RED, null), sofaDrawer(2, NAVY, null)]),
    'coffee-table': three(21, 8, set(coffeeTable), lookNames.busy),
    'tv-stand': three(18, 18, set(tvStand), lookNames.busy),
    'dining-table': three(36, 17, set(diningTable), lookNames.busy),
    bookshelf: sharedProps.bookshelf(),
    'floor-lamp': three(8, 20, set(floorLamp), lookNames.busy),
    'plant-small': sharedProps['plant-small'](),
    'plant-medium': sharedProps['plant-medium'](),
    'plant-tall': sharedProps['plant-tall'](),
    bed: three(
      38,
      12,
      [bedFrame(0, WOOD, RED), bedFrame(1, DARK, BLUE), bedFrame(2, METAL, MUSTARD)],
      lookNames.sleep,
    ),
    nightstand: three(9, 18, set(nightstand), lookNames.busy),
    wardrobe: three(21, 32, set(wardrobe)),
    dresser: three(21, 15, set(dresserDrawer)),
    mirror: sharedProps.mirror(),
    clock: sharedProps.clock(),
    'picture-small': sharedProps['picture-small'](),
    'picture-wide': sharedProps['picture-wide'](),
    'wall-shelf': sharedProps['wall-shelf'](),
  };
}

// Shared with the hotel rooms, which use the same dresser, lamp and nightstand sizes.
export const condoDrawers = { dresser: dresserDrawer, floorLamp, nightstand };
export { feet as tableFeet };

export const condoGroup = {
  name: 'condo',
  draw() {
    return propSprites('condo', condoProps(), [[21, 12]]);
  },
};
