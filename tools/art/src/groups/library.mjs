import { PixelCanvas } from '../canvas.mjs';
import { TONES, solid } from '../units/fittings.mjs';
import { propSprites } from './office.mjs';

// Library props at 12 px per tile, placed by the client on top of the bare library room
// (units/library/empty_day): bookshelves, a reading corner, the circulation desk and a few things
// on the wall. The library is always open and lit, so every prop has only the `idle` look.
// Every kind has three variants that differ in shape or material. Nobody is drawn in a prop.
// The sizes must match the library entry of packages/engine-cs/fixtures/client/interior.json.
// Flat style: two or three tones per material, light from the upper left, no outlines.
//
// The gym, spa and coworking files import the small drawing kit at the top of this file.

export const T = TONES;
export { solid };

export function cv(width, height) {
  return new PixelCanvas(width, height);
}

// Three drawing functions become three variants, each with only the `idle` look.
export function trio(...draws) {
  return draws.map((draw) => ({ idle: draw() }));
}

// A small deterministic generator, so the spines never change between builds.
export function rng(seed) {
  let state = seed;
  return () => {
    state = (state * 1103515245 + 12345) & 0x7fffffff;
    return state >> 8;
  };
}

// Highlight and base of each cover color.
export const COVER = {
  red: ['cloth-red-light', 'cloth-red'],
  blue: ['cloth-blue-light', 'cloth-blue'],
  green: ['leaf-light', 'leaf'],
  mustard: ['mustard-light', 'mustard'],
  cloud: ['white', 'cloud'],
  navy: ['navy-light', 'navy'],
  wood: ['wood-light', 'wood'],
  sky: ['sky-light', 'sky'],
};
const SPINES = {
  warm: ['red', 'mustard', 'cloud', 'wood', 'blue'],
  cool: ['blue', 'navy', 'sky', 'cloud', 'green'],
  green: ['green', 'mustard', 'cloud', 'red', 'navy'],
};

// A row of book spines standing on row `bottom`, from column `from` to `to`, both included.
export function books(canvas, from, to, bottom, minHeight, maxHeight, palette, seed) {
  const next = rng(seed);
  const names = typeof palette === 'string' ? SPINES[palette] : palette;
  let x = from;
  let last = '';
  while (x <= to) {
    const roll = next();
    if (roll % 9 === 0) {
      x += 1;
      continue;
    }
    const width = Math.min(roll % 3 === 0 ? 3 : 2, to - x + 1);
    const height = minHeight + (next() % (maxHeight - minHeight + 1));
    let name = names[next() % names.length];
    if (name === last) name = names[(names.indexOf(name) + 1) % names.length];
    last = name;
    const [light, base] = COVER[name];
    canvas.fillRect(x, bottom - height + 1, width, height, base);
    canvas.vline(x, bottom - height + 1, height, light);
    if (height >= 4 && next() % 3 === 0) canvas.hline(x, bottom - 1, width, 'lamp');
    x += width;
  }
}

// A post two pixels wide: highlight on the left, shadow on the right.
export function post(canvas, left, top, height, tones, width = 2) {
  canvas.fillRect(left, top, width, height, tones[1]);
  canvas.vline(left, top, height, tones[0]);
  if (width > 1) canvas.vline(left + width - 1, top, height, tones[2]);
}

// A wall clock, 9 by 9: round, square or with a rounded top.
export function clockProp(variant) {
  const canvas = cv(9, 9);
  const hands = (cx, cy) => {
    canvas.vline(cx, cy - 2, 3, 'charcoal');
    canvas.hline(cx, cy, 2, 'charcoal');
    canvas.set(cx, cy, 'cloth-red');
  };
  if (variant === 0) {
    canvas.fillEllipse(0, 0, 9, 9, 'wood');
    canvas.fillEllipse(1, 1, 7, 7, 'white');
    canvas.hline(2, 0, 3, 'wood-light');
    hands(4, 4);
  } else if (variant === 1) {
    solid(canvas, 0, 0, 9, 9, T.metal, 1);
    canvas.fillRect(1, 1, 7, 7, 'white');
    canvas.hline(1, 7, 7, 'cloud');
    hands(4, 4);
  } else {
    canvas.fillRoundRect(0, 0, 9, 9, 4, 'charcoal');
    canvas.fillRoundRect(1, 1, 7, 7, 3, 'cloud');
    canvas.fillRoundRect(1, 1, 6, 6, 3, 'white');
    canvas.set(4, 0, 'mustard');
    hands(4, 4);
  }
  return canvas;
}

export function clockTrio() {
  return [0, 1, 2].map((variant) => ({ idle: clockProp(variant) }));
}

// A potted leafy plant: `top` is the first row of leaves, the pot ends at the bottom row.
export function pot(canvas, left, width, top, tones, potHeight = 5) {
  const base = canvas.height - potHeight;
  solid(canvas, left, base, width, potHeight, tones, 1);
  canvas.hline(left, base, width, tones[0]);
  canvas.hline(left + 1, base + 1, width - 2, tones[2]);
  return top;
}

// A hanging wooden board: frame with a lighter top edge.
export function board(canvas, left, top, width, height, tones = T.wood) {
  canvas.fillRoundRect(left, top, width, height, 1, tones[2]);
  canvas.fillRoundRect(left, top, width, height - 1, 1, tones[1]);
  canvas.hline(left + 1, top, width - 2, tones[0]);
}

// Shelf boards: a light edge over a base row.
function boardRow(canvas, left, y, width, tones = T.wood) {
  canvas.hline(left, y, width, tones[0]);
  canvas.hline(left, y + 1, width, tones[1]);
}

export function bookshelf(width, palette, seed, style) {
  const canvas = cv(width, 30);
  const inner = width - 4;
  if (style === 0) {
    // Wooden cabinet: three shelves of books over a closed cupboard.
    solid(canvas, 0, 0, width, 30, T.wood, 1);
    canvas.fillRect(2, 2, inner, 22, 'wood-dark');
    [9, 17].forEach((y) => boardRow(canvas, 2, y, inner));
    [8, 16, 23].forEach((bottom, index) =>
      books(canvas, 2, width - 3, bottom, index === 2 ? 3 : 4, index === 2 ? 4 : 6, palette, seed + index * 7),
    );
    boardRow(canvas, 1, 24, width - 2);
    const middle = Math.floor(width / 2);
    canvas.fillRect(2, 26, inner, 3, 'wood');
    canvas.vline(middle, 26, 3, 'wood-dark');
    canvas.hline(2, 26, inner, 'wood-light');
    canvas.set(middle - 2, 27, 'mustard-light');
    canvas.set(middle + 2, 27, 'mustard-light');
  } else if (style === 1) {
    // Arched top, four shelves, a plinth and no cupboard.
    solid(canvas, 0, 0, width, 30, T.wood, 5);
    canvas.fillRect(0, 26, width, 4, 'wood-dark');
    canvas.hline(0, 26, width, 'wood');
    canvas.fillRoundRect(2, 3, inner, 22, 4, 'wood-dark');
    [9, 15, 21].forEach((y) => boardRow(canvas, 2, y, inner));
    [8, 14, 20, 25].forEach((bottom, index) =>
      books(canvas, 3, width - 4, bottom, 3, index === 0 ? 4 : 5, palette, seed + index * 5),
    );
    canvas.hline(1, 2, width - 2, 'wood-light');
  } else {
    // Open metal frame with a dark back, one shelf with a few boxes instead of books.
    canvas.fillRect(0, 0, width, 30, 'charcoal');
    post(canvas, 0, 0, 30, T.steel);
    post(canvas, width - 2, 0, 30, T.steel);
    canvas.hline(0, 0, width, 'gray-light');
    [6, 12, 18, 24].forEach((y) => boardRow(canvas, 2, y, inner, T.steel));
    [5, 11, 17].forEach((bottom, index) =>
      books(canvas, 3, width - 4, bottom, 3, 4, palette, seed + index * 3),
    );
    solid(canvas, 3, 19, 6, 5, T.paper, 1);
    solid(canvas, width - 10, 20, 6, 4, T.mustard, 1);
    canvas.fillRect(0, 26, width, 4, 'gray-dark');
    canvas.fillRect(2, 27, inner, 3, 'slate');
    canvas.hline(2, 27, inner, 'gray');
  }
  return canvas;
}

function lowShelf(style) {
  const canvas = cv(24, 15);
  if (style === 0) {
    solid(canvas, 0, 0, 24, 15, T.wood, 1);
    canvas.fillRect(2, 2, 20, 6, 'wood-dark');
    books(canvas, 2, 21, 7, 3, 5, 'warm', 41);
    boardRow(canvas, 1, 8, 22);
    canvas.fillRect(2, 11, 9, 3, 'wood');
    canvas.fillRect(13, 11, 9, 3, 'wood');
    canvas.hline(2, 11, 20, 'wood-light');
    canvas.set(9, 12, 'mustard-light');
    canvas.set(13, 12, 'mustard-light');
  } else if (style === 1) {
    // Two open cubes with a plant between them.
    solid(canvas, 0, 0, 24, 15, T.metal, 1);
    canvas.fillRect(1, 1, 10, 12, 'charcoal');
    canvas.fillRect(13, 1, 10, 12, 'charcoal');
    books(canvas, 2, 9, 12, 4, 7, 'cool', 7);
    books(canvas, 14, 21, 12, 3, 5, 'green', 19);
    canvas.fillRect(11, 1, 2, 12, 'gray');
    canvas.hline(0, 13, 24, 'slate');
    canvas.hline(0, 14, 24, 'charcoal');
  } else {
    // Low cabinet with a display on top: a box and a few leaning books.
    solid(canvas, 0, 6, 24, 9, T.wood, 1);
    canvas.fillRect(2, 8, 9, 5, 'wood-dark');
    canvas.fillRect(13, 8, 9, 5, 'wood-dark');
    books(canvas, 2, 10, 12, 3, 4, 'warm', 5);
    boardRow(canvas, 12, 11, 10);
    solid(canvas, 14, 9, 7, 2, T.wood, 0);
    canvas.fillRect(11, 8, 2, 6, 'wood');
    books(canvas, 1, 11, 5, 3, 5, 'green', 13);
    solid(canvas, 14, 1, 8, 5, T.mustard, 1);
    canvas.hline(15, 3, 6, 'mustard-dark');
  }
  return canvas;
}

function libraryLadder(style) {
  const canvas = cv(12, 30);
  if (style === 0) {
    // Wooden ladder with a hook at the top.
    post(canvas, 1, 2, 28, T.wood);
    post(canvas, 9, 2, 28, T.wood);
    for (let y = 5; y < 28; y += 4) canvas.fillRect(3, y, 6, 2, 'wood-light');
    for (let y = 6; y < 28; y += 4) canvas.fillRect(3, y, 6, 1, 'wood');
    canvas.fillRect(0, 0, 12, 2, 'gray');
    canvas.hline(0, 0, 12, 'silver');
    canvas.fillRect(0, 28, 3, 2, 'charcoal');
    canvas.fillRect(9, 28, 3, 2, 'charcoal');
  } else if (style === 1) {
    // Metal rolling ladder: thin rails, round rungs and wheels.
    post(canvas, 2, 1, 27, T.steel, 1);
    post(canvas, 9, 1, 27, T.steel, 1);
    for (let y = 4; y < 28; y += 4) canvas.fillRect(2, y, 8, 1, 'silver');
    canvas.fillRect(1, 0, 10, 2, 'slate');
    canvas.hline(1, 0, 10, 'gray');
    canvas.fillEllipse(0, 27, 4, 3, 'charcoal');
    canvas.fillEllipse(8, 27, 4, 3, 'charcoal');
    canvas.set(1, 28, 'gray');
    canvas.set(9, 28, 'gray');
  } else {
    // Leaning ladder: the rails slant and the feet spread.
    canvas.fillPolygon([[3, 0], [5, 0], [3, 30], [0, 30]], 'wood');
    canvas.fillPolygon([[7, 0], [9, 0], [12, 30], [9, 30]], 'wood-dark');
    canvas.vline(3, 0, 6, 'wood-light');
    for (let y = 5; y < 28; y += 5) {
      const spread = Math.floor(y / 11);
      canvas.fillRect(3 - spread, y, 6 + spread * 2, 2, 'wood-light');
      canvas.hline(3 - spread, y + 1, 6 + spread * 2, 'wood');
    }
    canvas.fillRect(2, 0, 8, 1, 'mustard');
  }
  return canvas;
}

function cardCatalog(style) {
  const canvas = cv(21, 18);
  const drawer = (left, top, width, height, brass) => {
    canvas.fillRect(left, top, width, height, 'wood-light');
    canvas.hline(left, top + height - 1, width, 'wood');
    canvas.hline(left + 1, top + 1, width - 2, 'cloud');
    canvas.hline(left + Math.floor(width / 2) - 1, top + height - 2, 3, brass);
  };
  if (style === 0) {
    solid(canvas, 0, 0, 21, 15, T.wood, 1);
    [1, 8, 15].forEach((left) => [2, 6, 10].forEach((top) => drawer(left, top, 5, 4, 'mustard')));
    post(canvas, 1, 15, 3, T.wood);
    post(canvas, 18, 15, 3, T.wood);
  } else if (style === 1) {
    // Wider drawers in two columns, four rows, on a plinth.
    solid(canvas, 0, 0, 21, 16, T.wood, 1);
    [1, 11].forEach((left) =>
      [1, 5, 9, 13 - 1].forEach((top) => drawer(left, top + 1, 9, 3, 'mustard-light')),
    );
    canvas.vline(10, 1, 14, 'wood-dark');
    canvas.fillRect(1, 16, 19, 2, 'wood-dark');
  } else {
    // Metal cabinet with a pull out label slot, on four legs.
    solid(canvas, 0, 0, 21, 14, T.metal, 1);
    [1, 8, 15].forEach((left) =>
      [2, 7].forEach((top) => {
        canvas.fillRect(left, top, 5, 4, 'gray');
        canvas.hline(left, top, 5, 'white');
        canvas.fillRect(left + 1, top + 1, 3, 1, 'cloud');
        canvas.hline(left + 1, top + 2, 3, 'slate');
      }),
    );
    [1, 18].forEach((x) => post(canvas, x, 14, 4, T.dark));
  }
  return canvas;
}

function globe(style) {
  const canvas = cv(12, 18);
  const ball = (left, top, size) => {
    canvas.fillEllipse(left, top, size, size, 'sky');
    canvas.fillEllipse(left + 1, top + 1, size - 3, size - 3, 'sky-light');
    canvas.fillEllipse(left + 1, top + 2, 4, 4, 'leaf');
    canvas.fillEllipse(left + size - 5, top + size - 5, 3, 3, 'leaf-dark');
    canvas.hline(left + 2, top + size - 2, size - 4, 'sky-deep');
  };
  if (style === 0) {
    // On a tripod of three wooden legs.
    ball(1, 0, 10);
    canvas.hline(5, 10, 2, 'wood-dark');
    canvas.vline(5, 11, 2, 'wood');
    canvas.fillPolygon([[5, 12], [7, 12], [11, 18], [9, 18]], 'wood');
    canvas.fillPolygon([[5, 12], [7, 12], [3, 18], [1, 18]], 'wood-light');
    canvas.vline(6, 12, 6, 'wood-dark');
  } else if (style === 1) {
    // In a ring of brass with a round pedestal.
    canvas.fillEllipse(0, 0, 12, 12, 'mustard');
    canvas.fillEllipse(1, 1, 10, 10, 'cloud');
    ball(2, 2, 8);
    canvas.fillRect(5, 12, 2, 3, 'mustard-dark');
    solid(canvas, 2, 15, 8, 3, T.mustard, 1);
  } else {
    // A box base with a tilted globe.
    solid(canvas, 1, 12, 10, 6, T.wood, 1);
    canvas.hline(3, 15, 6, 'wood-dark');
    ball(1, 1, 10);
    canvas.hline(4, 11, 4, 'mustard');
    canvas.set(10, 3, 'mustard');
  }
  return canvas;
}

function floorLamp(style) {
  const canvas = cv(8, 30);
  if (style === 0) {
    // Drum shade.
    canvas.fillRoundRect(0, 0, 8, 8, 1, 'mustard');
    canvas.fillRect(1, 1, 3, 6, 'mustard-light');
    canvas.hline(0, 7, 8, 'mustard-dark');
    canvas.hline(1, 8, 6, 'lamp-glow');
    post(canvas, 3, 9, 18, T.dark);
    canvas.fillEllipse(0, 27, 8, 3, 'charcoal');
    canvas.hline(2, 27, 4, 'slate');
  } else if (style === 1) {
    // Cone shade over a thin stand with a round base.
    canvas.fillPolygon([[2, 0], [6, 0], [8, 9], [0, 9]], 'cloud');
    canvas.fillPolygon([[2, 0], [4, 0], [3, 9], [0, 9]], 'white');
    canvas.hline(0, 8, 8, 'silver');
    canvas.hline(1, 9, 6, 'lamp-glow');
    canvas.vline(4, 10, 17, 'gray');
    canvas.fillEllipse(0, 26, 8, 4, 'slate');
    canvas.fillEllipse(1, 26, 6, 3, 'gray');
  } else {
    // A ball shade on a curved wooden stem.
    canvas.fillEllipse(0, 0, 8, 8, 'lamp-glow');
    canvas.fillEllipse(0, 0, 6, 6, 'white');
    canvas.hline(2, 7, 4, 'lamp');
    post(canvas, 3, 8, 20, T.wood);
    canvas.fillRoundRect(0, 26, 8, 4, 2, 'wood-dark');
    canvas.hline(2, 26, 4, 'wood');
  }
  return canvas;
}

function plant(style) {
  const canvas = cv(12, 18);
  if (style === 0) {
    // Round leafy bush in a pot.
    canvas.fillEllipse(0, 3, 6, 8, 'leaf-dark');
    canvas.fillEllipse(6, 3, 6, 8, 'leaf-dark');
    canvas.fillEllipse(1, 0, 6, 9, 'leaf');
    canvas.fillEllipse(5, 0, 6, 8, 'leaf');
    canvas.fillEllipse(3, 4, 6, 7, 'leaf');
    canvas.fillEllipse(2, 1, 3, 4, 'leaf-light');
    pot(canvas, 2, 8, 0, T.red, 5);
  } else if (style === 1) {
    // A fern with long arching leaves.
    for (const [x, y, w, h, color] of [
      [0, 6, 4, 6, 'leaf-dark'],
      [8, 6, 4, 6, 'leaf-dark'],
      [2, 1, 4, 11, 'leaf'],
      [6, 1, 4, 11, 'leaf'],
      [4, 0, 4, 10, 'leaf-light'],
    ]) {
      canvas.fillEllipse(x, y, w, h, color);
    }
    canvas.vline(6, 3, 8, 'leaf-dark');
    pot(canvas, 3, 6, 0, T.paper, 5);
  } else {
    // Snake plant: stiff upright blades in a round pot.
    for (const [x, top, w, color] of [
      [2, 3, 2, 'leaf'],
      [4, 0, 2, 'leaf-light'],
      [6, 1, 2, 'leaf'],
      [8, 4, 2, 'leaf-dark'],
    ]) {
      canvas.fillRect(x, top, w, 11 - top, color);
      canvas.vline(x + w - 1, top, 11 - top, 'leaf-dark');
    }
    canvas.fillRoundRect(2, 10, 8, 8, 3, 'navy');
    canvas.fillRoundRect(2, 10, 8, 7, 3, 'navy-light');
    canvas.hline(3, 10, 6, 'leaf-dark');
    canvas.hline(3, 16, 6, 'charcoal');
  }
  return canvas;
}

function magazineRack(style) {
  const canvas = cv(12, 15);
  const mags = (left, top, count, colors) => {
    colors.slice(0, count).forEach((name, index) => {
      const [light, base] = COVER[name];
      canvas.fillRect(left + index * 3, top, 3, 4, base);
      canvas.hline(left + index * 3, top, 3, light);
      canvas.hline(left + index * 3, top + 2, 2, 'white');
    });
  };
  if (style === 0) {
    // Wood rack with three slanted shelves.
    [0, 5, 10].forEach((top, row) => {
      mags(0, top, 4, ['red', 'cloud', 'blue', 'mustard']);
      boardRow(canvas, 0, top + 4, 12);
      if (row < 2) canvas.fillRect(0, top + 4, 1, 1, 'wood-dark');
    });
    canvas.fillRect(0, 14, 12, 1, 'wood-dark');
  } else if (style === 1) {
    // Wire rack: metal frame, two rows of pockets.
    canvas.fillRect(0, 0, 12, 15, 'gray');
    canvas.fillRect(1, 1, 10, 13, 'charcoal');
    mags(1, 1, 3, ['green', 'red', 'cloud']);
    mags(2, 2, 3, ['sky', 'mustard', 'blue']);
    canvas.hline(1, 6, 10, 'silver');
    mags(1, 7, 3, ['mustard', 'blue', 'red']);
    mags(2, 8, 3, ['cloud', 'green', 'navy']);
    canvas.hline(0, 12, 12, 'silver');
    canvas.hline(0, 14, 12, 'slate');
    canvas.hline(0, 0, 12, 'gray-light');
  } else {
    // A tall box with magazines standing in it.
    solid(canvas, 0, 7, 12, 8, T.wood, 1);
    canvas.fillRect(1, 9, 10, 5, 'wood-dark');
    mags(1, 2, 3, ['blue', 'red', 'mustard']);
    mags(2, 4, 3, ['cloud', 'green', 'sky']);
    canvas.hline(1, 8, 10, 'wood-light');
    canvas.hline(0, 7, 12, 'wood-light');
    canvas.fillRect(1, 9, 10, 1, 'wood-dark');
    mags(1, 6, 3, ['navy', 'red', 'cloud']);
  }
  return canvas;
}

function readingTable(style) {
  const canvas = cv(33, 17);
  const stack = (left, bottom, names) =>
    names.forEach((name, index) => {
      const [light, base] = COVER[name];
      const width = 8 - (index % 2) * 2;
      canvas.fillRect(left + (index % 2), bottom - index * 2 - 1, width, 2, base);
      canvas.hline(left + (index % 2), bottom - index * 2 - 1, width, light);
    });
  const openBook = (left, bottom) => {
    canvas.fillRoundRect(left, bottom - 3, 9, 3, 1, 'cloud');
    canvas.fillRect(left, bottom - 3, 4, 2, 'white');
    canvas.fillRect(left + 5, bottom - 3, 4, 2, 'white');
    canvas.vline(left + 4, bottom - 3, 3, 'wood-dark');
  };
  const bankerLamp = (left, bottom) => {
    canvas.fillRect(left + 2, bottom - 4, 2, 4, 'wood-dark');
    canvas.fillRoundRect(left, bottom - 1, 6, 1, 0, 'charcoal');
    canvas.fillRoundRect(left - 1, bottom - 8, 8, 4, 2, 'leaf');
    canvas.hline(left, bottom - 8, 6, 'leaf-light');
    canvas.hline(left, bottom - 5, 6, 'leaf-dark');
    canvas.set(left + 2, bottom - 4, 'lamp-glow');
  };
  if (style === 0) {
    solid(canvas, 0, 8, 33, 3, T.wood, 1);
    canvas.fillRect(2, 11, 29, 2, 'wood-dark');
    post(canvas, 2, 11, 6, T.wood, 3);
    post(canvas, 28, 11, 6, T.wood, 3);
    post(canvas, 2, 13, 4, T.wood, 3);
    post(canvas, 28, 13, 4, T.wood, 3);
    bankerLamp(3, 8);
    openBook(14, 8);
    stack(25, 8, ['red', 'blue', 'mustard']);
  } else if (style === 1) {
    // Round table on a pedestal.
    canvas.fillEllipse(0, 7, 33, 6, 'wood-dark');
    canvas.fillEllipse(0, 6, 33, 5, 'wood');
    canvas.fillEllipse(3, 6, 22, 2, 'wood-light');
    canvas.fillRect(15, 12, 3, 3, 'wood-dark');
    canvas.vline(15, 12, 3, 'wood');
    canvas.fillRoundRect(9, 14, 15, 3, 1, 'wood-dark');
    canvas.hline(10, 14, 12, 'wood');
    stack(4, 8, ['navy', 'cloud']);
    openBook(15, 8);
    canvas.fillRoundRect(26, 4, 4, 3, 1, 'white');
    canvas.hline(27, 4, 2, 'cloud');
    canvas.set(30, 5, 'cloud');
  } else {
    // Writing desk with a drawer block and a mustard lamp.
    solid(canvas, 0, 7, 33, 3, T.wood, 1);
    solid(canvas, 2, 10, 11, 7, T.wood, 0);
    canvas.fillRect(3, 11, 9, 2, 'wood-light');
    canvas.fillRect(3, 14, 9, 2, 'wood-light');
    canvas.hline(6, 12, 3, 'mustard');
    canvas.hline(6, 15, 3, 'mustard');
    post(canvas, 28, 10, 7, T.wood, 3);
    canvas.fillRoundRect(21, 1, 7, 4, 2, 'mustard');
    canvas.hline(22, 1, 5, 'mustard-light');
    canvas.fillRect(24, 5, 1, 2, 'charcoal');
    canvas.fillRect(22, 6, 5, 1, 'charcoal');
    stack(15, 7, ['red', 'cloud', 'green']);
    openBook(3, 7);
    canvas.hline(29, 6, 3, 'cloud');
    canvas.hline(29, 5, 3, 'white');
  }
  return canvas;
}

function armchair(style) {
  const canvas = cv(17, 15);
  if (style === 0) {
    // Square arms and a square back.
    solid(canvas, 2, 0, 13, 10, T.red, 1);
    solid(canvas, 0, 5, 4, 8, T.red, 0);
    solid(canvas, 13, 5, 4, 8, T.red, 0);
    solid(canvas, 3, 8, 11, 5, T.red, 1);
    canvas.hline(4, 8, 9, 'cloth-red-light');
    canvas.vline(8, 9, 4, 'cloth-red-dark');
    post(canvas, 1, 13, 2, T.wood);
    post(canvas, 14, 13, 2, T.wood);
  } else if (style === 1) {
    // Round arms rolled outward, a low rounded back.
    canvas.fillRoundRect(2, 1, 13, 10, 5, 'cloth-blue-dark');
    canvas.fillRoundRect(2, 1, 13, 9, 5, 'cloth-blue');
    canvas.fillRoundRect(0, 6, 5, 8, 2, 'cloth-blue-dark');
    canvas.fillRoundRect(12, 6, 5, 8, 2, 'cloth-blue-dark');
    canvas.fillRoundRect(0, 6, 5, 7, 2, 'cloth-blue');
    canvas.fillRoundRect(12, 6, 5, 7, 2, 'cloth-blue');
    canvas.fillRoundRect(4, 8, 9, 5, 2, 'cloth-blue-light');
    canvas.hline(5, 1, 7, 'cloth-blue-light');
    canvas.fillRect(3, 14, 2, 1, 'charcoal');
    canvas.fillRect(12, 14, 2, 1, 'charcoal');
  } else {
    // Wing back: tall back with side wings, a thin seat on dark legs.
    canvas.fillRoundRect(3, 0, 11, 12, 4, 'mustard-dark');
    canvas.fillRoundRect(3, 0, 11, 11, 4, 'mustard');
    canvas.fillRoundRect(0, 3, 4, 8, 2, 'mustard');
    canvas.fillRoundRect(13, 3, 4, 8, 2, 'mustard-dark');
    canvas.fillRoundRect(4, 7, 9, 5, 2, 'mustard-light');
    canvas.hline(5, 1, 6, 'mustard-light');
    canvas.set(8, 4, 'mustard-dark');
    canvas.set(7, 5, 'mustard-dark');
    canvas.set(9, 5, 'mustard-dark');
    canvas.fillRect(2, 12, 2, 3, 'wood-dark');
    canvas.fillRect(13, 12, 2, 3, 'wood-dark');
    canvas.hline(3, 12, 11, 'wood');
  }
  return canvas;
}

function carrel(style) {
  const canvas = cv(18, 17);
  if (style === 0) {
    // Wood side panels, a pinboard and a desk with a book.
    solid(canvas, 0, 0, 18, 8, T.wood, 1);
    canvas.fillRect(2, 2, 14, 5, 'leaf-dark');
    canvas.fillRect(3, 3, 4, 3, 'cloud');
    canvas.fillRect(9, 3, 3, 3, 'mustard');
    canvas.set(13, 3, 'cloth-red');
    solid(canvas, 0, 9, 18, 3, T.wood, 1);
    post(canvas, 1, 12, 5, T.wood);
    post(canvas, 15, 12, 5, T.wood);
    canvas.fillRect(6, 6, 6, 3, 'cloth-blue');
    canvas.hline(6, 6, 6, 'cloth-blue-light');
  } else if (style === 1) {
    // Desk with a small bookcase hutch on top.
    solid(canvas, 1, 0, 16, 8, T.wood, 1);
    canvas.fillRect(2, 1, 14, 6, 'wood-dark');
    books(canvas, 2, 15, 6, 3, 5, 'warm', 71);
    solid(canvas, 0, 9, 18, 3, T.wood, 1);
    solid(canvas, 11, 12, 6, 5, T.wood, 0);
    canvas.hline(12, 14, 4, 'mustard-light');
    post(canvas, 1, 12, 5, T.wood);
  } else {
    // Metal carrel with a rounded partition and a task lamp.
    canvas.fillRoundRect(0, 0, 18, 9, 3, 'gray-dark');
    canvas.fillRoundRect(0, 0, 18, 8, 3, 'gray');
    canvas.fillRoundRect(1, 1, 16, 5, 2, 'gray-light');
    canvas.fillRect(5, 3, 5, 3, 'cloud');
    canvas.set(12, 3, 'mustard');
    canvas.fillRect(0, 9, 18, 3, 'white');
    canvas.hline(0, 11, 18, 'silver');
    post(canvas, 1, 12, 5, T.steel);
    post(canvas, 15, 12, 5, T.steel);
    canvas.fillRect(13, 6, 1, 3, 'charcoal');
    canvas.fillRoundRect(12, 4, 3, 2, 1, 'mustard');
  }
  return canvas;
}

function circulationDesk(style) {
  const canvas = cv(36, 17);
  const monitor = (left, top) => {
    canvas.fillRoundRect(left, top, 8, 6, 1, 'charcoal');
    canvas.fillRect(left + 1, top + 1, 6, 4, 'sky-light');
    canvas.hline(left + 1, top + 2, 4, 'white');
    canvas.fillRect(left + 3, top + 6, 2, 1, 'slate');
  };
  if (style === 0) {
    // Straight wood counter with panels.
    solid(canvas, 0, 7, 36, 3, T.wood, 1);
    canvas.fillRect(1, 10, 34, 7, 'wood');
    canvas.hline(1, 10, 34, 'wood-dark');
    [1, 10, 19, 28].forEach((x) => {
      canvas.fillRect(x, 11, 7, 5, 'wood-light');
      canvas.hline(x, 15, 7, 'wood');
    });
    canvas.hline(0, 16, 36, 'wood-dark');
    monitor(3, 0);
    canvas.fillRect(13, 5, 4, 2, 'cloth-red');
    canvas.hline(13, 5, 4, 'cloth-red-light');
    [0, 1, 2].forEach((i) => {
      const names = ['red', 'blue', 'cloud'];
      const [light, base] = COVER[names[i]];
      canvas.fillRect(24, 4 + i * 1, 9, 1, base);
      canvas.set(24, 4 + i, light);
    });
    canvas.fillRect(24, 7 - 1, 9, 1, 'wood-dark');
  } else if (style === 1) {
    // Two level counter: a high return desk on the right.
    solid(canvas, 0, 8, 24, 3, T.wood, 1);
    canvas.fillRect(1, 11, 22, 6, 'wood');
    canvas.hline(1, 11, 22, 'wood-dark');
    solid(canvas, 24, 3, 12, 14, T.metal, 1);
    canvas.fillRect(26, 6, 8, 5, 'charcoal');
    canvas.hline(26, 6, 8, 'slate');
    canvas.hline(26, 11, 8, 'silver');
    canvas.fillRect(26, 13, 8, 2, 'gray');
    monitor(3, 1);
    canvas.fillRect(15, 6, 6, 2, 'cloth-blue');
    canvas.hline(15, 6, 6, 'cloth-blue-light');
    canvas.hline(2, 16, 20, 'wood-dark');
  } else {
    // Curved front counter in a lighter wood, with a scanner stand.
    canvas.fillRoundRect(0, 6, 36, 11, 4, 'wood-dark');
    canvas.fillRoundRect(0, 6, 36, 10, 4, 'wood-light');
    canvas.fillRoundRect(2, 11, 32, 5, 2, 'wood');
    canvas.hline(3, 6, 30, 'white');
    canvas.hline(2, 10, 32, 'wood-dark');
    monitor(24, 0);
    canvas.fillRect(5, 3, 2, 3, 'charcoal');
    canvas.fillRoundRect(3, 2, 6, 2, 1, 'cloth-red');
    canvas.fillRect(13, 4, 7, 2, 'mustard');
    canvas.hline(13, 4, 7, 'mustard-light');
    canvas.fillRect(14, 3, 5, 1, 'cloud');
  }
  return canvas;
}

function bookCart(style) {
  const canvas = cv(21, 15);
  const wheels = () => {
    canvas.fillEllipse(1, 12, 3, 3, 'charcoal');
    canvas.fillEllipse(17, 12, 3, 3, 'charcoal');
  };
  if (style === 0) {
    // Wood cart: two shelves between two posts, a push bar.
    post(canvas, 0, 0, 13, T.wood);
    post(canvas, 19, 0, 13, T.wood);
    canvas.hline(0, 0, 21, 'gray');
    books(canvas, 2, 18, 5, 3, 4, 'green', 17);
    boardRow(canvas, 0, 6, 21);
    books(canvas, 2, 18, 10, 3, 4, 'cool', 23);
    solid(canvas, 0, 11, 21, 2, T.wood, 0);
    wheels();
  } else if (style === 1) {
    // Metal cart with three open shelves.
    post(canvas, 0, 0, 13, T.steel, 1);
    post(canvas, 20, 0, 13, T.steel, 1);
    [0, 4, 8].forEach((top) => canvas.hline(0, top + 4, 21, 'silver'));
    [4, 8].forEach((bottom, index) => books(canvas, 1, 19, bottom, 2, 3, 'warm', 31 + index));
    books(canvas, 1, 19, 12, 2, 3, 'cool', 37);
    canvas.hline(0, 12, 21, 'gray');
    canvas.hline(0, 0, 21, 'gray-light');
    wheels();
  } else {
    // Book truck with sloped shelves held by solid wooden sides.
    solid(canvas, 0, 0, 3, 13, T.wood, 1);
    solid(canvas, 18, 0, 3, 13, T.wood, 1);
    canvas.fillPolygon([[3, 1], [18, 1], [18, 5], [3, 5]], 'wood-dark');
    books(canvas, 3, 17, 5, 3, 4, 'green', 3);
    canvas.fillRect(3, 6, 15, 1, 'wood-light');
    books(canvas, 3, 17, 9, 3, 4, 'warm', 14);
    canvas.fillRect(3, 10, 15, 2, 'wood');
    canvas.hline(3, 10, 15, 'wood-light');
    wheels();
  }
  return canvas;
}

function bench(style) {
  const canvas = cv(24, 11);
  if (style === 0) {
    // Plank bench with turned legs.
    solid(canvas, 0, 0, 24, 3, T.wood, 1);
    canvas.fillRect(2, 3, 20, 1, 'wood-dark');
    post(canvas, 2, 4, 7, T.wood, 3);
    post(canvas, 19, 4, 7, T.wood, 3);
    canvas.hline(5, 7, 14, 'wood-dark');
  } else if (style === 1) {
    // Cushioned bench in blue with short dark legs.
    solid(canvas, 0, 1, 24, 6, T.blue, 3);
    canvas.hline(3, 2, 18, 'cloth-blue-light');
    canvas.vline(8, 3, 3, 'cloth-blue-dark');
    canvas.vline(15, 3, 3, 'cloth-blue-dark');
    canvas.fillRect(2, 7, 20, 1, 'wood-dark');
    post(canvas, 2, 8, 3, T.dark);
    post(canvas, 20, 8, 3, T.dark);
  } else {
    // Bench with a shelf under the seat and books on it.
    solid(canvas, 0, 0, 24, 3, T.wood, 1);
    post(canvas, 1, 3, 8, T.wood, 2);
    post(canvas, 21, 3, 8, T.wood, 2);
    boardRow(canvas, 3, 8, 18, T.wood);
    books(canvas, 4, 19, 7, 2, 3, 'warm', 61);
    canvas.hline(3, 10, 18, 'wood-dark');
  }
  return canvas;
}

function painting(style) {
  const canvas = cv(15, 12);
  if (style === 0) {
    // A landscape in a wooden frame.
    board(canvas, 0, 0, 15, 12);
    canvas.fillRect(2, 2, 11, 7, 'sky-light');
    canvas.fillEllipse(0, 6, 11, 8, 'leaf');
    canvas.fillEllipse(6, 7, 9, 6, 'leaf-dark');
    canvas.fillRect(2, 8, 11, 1, 'leaf-dark');
    canvas.fillEllipse(8, 2, 3, 3, 'lamp');
  } else if (style === 1) {
    // An abstract in a thin metal frame.
    canvas.fillRect(0, 0, 15, 12, 'gray');
    canvas.fillRect(1, 1, 13, 10, 'cloud');
    canvas.fillRect(2, 2, 5, 8, 'cloth-blue');
    canvas.fillRect(7, 2, 6, 4, 'mustard');
    canvas.fillRect(7, 6, 6, 4, 'cloth-red');
    canvas.fillEllipse(8, 3, 3, 3, 'mustard-light');
    canvas.hline(0, 0, 15, 'silver');
  } else {
    // An oval frame around a still life.
    canvas.fillEllipse(0, 0, 15, 12, 'mustard-dark');
    canvas.fillEllipse(0, 0, 15, 11, 'mustard');
    canvas.fillEllipse(2, 2, 11, 8, 'cloud');
    canvas.fillEllipse(4, 5, 4, 4, 'cloth-red');
    canvas.fillEllipse(8, 4, 4, 5, 'leaf');
    canvas.hline(5, 9, 6, 'wood-dark');
  }
  return canvas;
}

function quietSign(style) {
  const canvas = cv(14, 8);
  if (style === 0) {
    // Dark blue plaque with white lines of text and a red dot.
    solid(canvas, 0, 0, 14, 8, T.navy, 1);
    canvas.fillEllipse(1, 1, 4, 4, 'cloth-red');
    canvas.hline(7, 2, 5, 'cloud');
    canvas.hline(7, 4, 5, 'cloud');
    canvas.hline(2, 6, 10, 'silver');
  } else if (style === 1) {
    // Wooden plaque with engraved lines.
    solid(canvas, 0, 0, 14, 8, T.wood, 2);
    canvas.hline(2, 2, 10, 'wood-dark');
    canvas.hline(3, 4, 8, 'wood-dark');
    canvas.hline(4, 6, 6, 'wood-dark');
    canvas.set(1, 1, 'mustard-light');
    canvas.set(12, 1, 'mustard-light');
  } else {
    // White sign with a red ring and a bar across it.
    canvas.fillRoundRect(0, 0, 14, 8, 2, 'silver');
    canvas.fillRoundRect(0, 0, 14, 7, 2, 'white');
    canvas.fillEllipse(4, 0, 6, 7, 'cloth-red');
    canvas.fillEllipse(5, 1, 4, 5, 'white');
    canvas.hline(5, 3, 4, 'cloth-red');
  }
  return canvas;
}

function wallMap(style) {
  const canvas = cv(18, 12);
  const land = (left, top, width, height) => {
    canvas.fillRect(left, top, width, height, 'sky-light');
    canvas.fillEllipse(left + 1, top + 1, 5, 4, 'leaf');
    canvas.fillEllipse(left + 7, top + 2, 4, 5, 'leaf-dark');
    canvas.fillEllipse(left + width - 5, top + 1, 4, 3, 'leaf');
    canvas.fillRect(left + 3, top + height - 2, 7, 1, 'leaf');
  };
  if (style === 0) {
    // A pinned paper map with a wood bar at the bottom.
    canvas.fillRect(0, 0, 18, 11, 'cloud');
    land(1, 1, 16, 8);
    canvas.fillRect(0, 10, 18, 2, 'wood');
    canvas.hline(0, 10, 18, 'wood-light');
    canvas.set(1, 1, 'cloth-red');
    canvas.set(16, 1, 'cloth-red');
  } else if (style === 1) {
    // A framed map.
    board(canvas, 0, 0, 18, 12);
    canvas.fillRect(2, 2, 14, 8, 'cloud');
    land(2, 2, 14, 8);
    canvas.set(10, 5, 'cloth-red');
  } else {
    // A scroll map with rolled ends.
    canvas.fillRect(1, 0, 16, 12, 'cloud');
    land(2, 2, 14, 8);
    canvas.fillRoundRect(0, 0, 18, 2, 1, 'wood');
    canvas.fillRoundRect(0, 10, 18, 2, 1, 'wood-dark');
    canvas.hline(1, 0, 16, 'wood-light');
    canvas.set(0, 1, 'mustard');
    canvas.set(17, 1, 'mustard');
  }
  return canvas;
}

function wallShelf(style) {
  const canvas = cv(18, 8);
  if (style === 0) {
    books(canvas, 1, 16, 5, 3, 5, 'warm', 59);
    solid(canvas, 0, 6, 18, 2, T.wood, 0);
  } else if (style === 1) {
    // Books lean on a small plant.
    books(canvas, 1, 9, 5, 3, 5, 'cool', 8);
    canvas.fillEllipse(11, 0, 5, 5, 'leaf');
    canvas.fillEllipse(12, 0, 2, 3, 'leaf-light');
    solid(canvas, 11, 4, 5, 2, T.red, 0);
    solid(canvas, 0, 6, 18, 2, T.wood, 0);
  } else {
    // Floating shelf in metal with a brass lamp at the end.
    books(canvas, 1, 11, 5, 3, 4, 'green', 21);
    canvas.fillRoundRect(13, 0, 4, 4, 2, 'mustard');
    canvas.hline(14, 0, 2, 'mustard-light');
    canvas.fillRect(14, 4, 2, 2, 'mustard-dark');
    solid(canvas, 0, 6, 18, 2, T.metal, 0);
  }
  return canvas;
}

export function libraryProps() {
  return {
    'bookshelf-a': trio(
      () => bookshelf(21, 'warm', 3, 0),
      () => bookshelf(21, 'warm', 13, 1),
      () => bookshelf(21, 'warm', 23, 2),
    ),
    'bookshelf-b': trio(
      () => bookshelf(24, 'green', 11, 0),
      () => bookshelf(24, 'green', 17, 1),
      () => bookshelf(24, 'green', 31, 2),
    ),
    'bookshelf-c': trio(
      () => bookshelf(21, 'cool', 29, 0),
      () => bookshelf(21, 'cool', 37, 1),
      () => bookshelf(21, 'cool', 43, 2),
    ),
    'low-shelf': trio(() => lowShelf(0), () => lowShelf(1), () => lowShelf(2)),
    'library-ladder': trio(() => libraryLadder(0), () => libraryLadder(1), () => libraryLadder(2)),
    'card-catalog': trio(() => cardCatalog(0), () => cardCatalog(1), () => cardCatalog(2)),
    globe: trio(() => globe(0), () => globe(1), () => globe(2)),
    'floor-lamp': trio(() => floorLamp(0), () => floorLamp(1), () => floorLamp(2)),
    plant: trio(() => plant(0), () => plant(1), () => plant(2)),
    'magazine-rack': trio(() => magazineRack(0), () => magazineRack(1), () => magazineRack(2)),
    'reading-table': trio(() => readingTable(0), () => readingTable(1), () => readingTable(2)),
    armchair: trio(() => armchair(0), () => armchair(1), () => armchair(2)),
    carrel: trio(() => carrel(0), () => carrel(1), () => carrel(2)),
    'circulation-desk': trio(() => circulationDesk(0), () => circulationDesk(1), () => circulationDesk(2)),
    'book-cart': trio(() => bookCart(0), () => bookCart(1), () => bookCart(2)),
    bench: trio(() => bench(0), () => bench(1), () => bench(2)),
    painting: trio(() => painting(0), () => painting(1), () => painting(2)),
    clock: clockTrio(),
    'quiet-sign': trio(() => quietSign(0), () => quietSign(1), () => quietSign(2)),
    map: trio(() => wallMap(0), () => wallMap(1), () => wallMap(2)),
    'wall-shelf': trio(() => wallShelf(0), () => wallShelf(1), () => wallShelf(2)),
  };
}

export const libraryGroup = {
  name: 'library',
  draw() {
    return propSprites('library', libraryProps(), [[18, 11]]);
  },
};
