import { PixelCanvas } from '../canvas.mjs';
import { clock, legend, propSprites } from './office.mjs';

// Library props, placed by the client on top of the bare library room (units/library/empty_day):
// bookshelves, a reading corner, the circulation desk and a few things on the wall. The library
// is always open and lit, so every prop has only the `idle` look. Nobody is drawn in a prop.
// The sizes here must match InteriorSpecs.Library in
// apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

function map(rows) {
  const width = Math.max(...rows.map((row) => row.length));
  const canvas = new PixelCanvas(width, rows.length);
  canvas.drawMap(0, 0, rows, legend);
  return canvas;
}

function idle(canvas) {
  return { idle: canvas };
}

// A small deterministic generator, so the spines never change between builds.
function rng(seed) {
  let state = seed;
  return () => {
    state = (state * 1103515245 + 12345) & 0x7fffffff;
    return state >> 8;
  };
}

const SPINES = {
  warm: ['cloth-red', 'cloth-red', 'dusk', 'wood-light', 'cloud', 'cloth-blue', 'lamp'],
  cool: ['cloth-blue', 'cloth-blue', 'sky', 'cloud', 'leaf', 'silver', 'cloth-red'],
  green: ['leaf', 'leaf-dark', 'wood-light', 'cloud', 'dusk', 'cloth-blue', 'lamp'],
};

// A row of book spines standing on row `bottom`, from column `from` to `to`, both included.
function books(canvas, from, to, bottom, minHeight, maxHeight, colors, seed) {
  const next = rng(seed);
  let x = from;
  while (x <= to) {
    const roll = next();
    if (roll % 11 === 0) {
      x += 1;
      continue;
    }
    const width = Math.min(1 + (roll % 2), to - x + 1);
    const height = minHeight + (next() % (maxHeight - minHeight + 1));
    const color = colors[next() % colors.length];
    canvas.fillRect(x, bottom - height + 1, width, height, color);
    if (height >= 3 && next() % 3 === 0) canvas.set(x, bottom - 1, 'lamp');
    x += width;
  }
}

// A tall bookcase: three shelves of books over a closed cupboard.
function bookshelf(width, spines, seed) {
  const canvas = new PixelCanvas(width, 20);
  canvas.fillRect(0, 0, width, 20, 'wood');
  canvas.strokeRect(0, 0, width, 20, 'ink');
  canvas.fillRect(1, 2, width - 2, 14, 'wood-dark');
  canvas.hline(1, 1, width - 2, 'wood-light');
  [6, 11, 16].forEach((row) => {
    canvas.hline(1, row, width - 2, 'wood-light');
    canvas.hline(1, row + 1, width - 2, 'wood');
  });
  canvas.hline(1, 2, width - 2, 'wood-dark');
  [5, 10, 15].forEach((bottom, index) =>
    books(canvas, 1, width - 2, bottom, 3, 4, SPINES[spines], seed + index * 7),
  );
  // Cupboard doors with knobs.
  canvas.fillRect(1, 18, width - 2, 1, 'wood');
  canvas.vline(Math.floor(width / 2), 18, 1, 'wood-dark');
  canvas.set(Math.floor(width / 2) - 2, 18, 'lamp');
  canvas.set(Math.floor(width / 2) + 2, 18, 'lamp');
  return canvas;
}

function lowShelf() {
  const canvas = new PixelCanvas(16, 10);
  canvas.fillRect(0, 0, 16, 10, 'wood');
  canvas.strokeRect(0, 0, 16, 10, 'ink');
  canvas.fillRect(1, 1, 14, 6, 'wood-dark');
  books(canvas, 1, 14, 6, 3, 5, SPINES.warm, 41);
  canvas.hline(1, 7, 14, 'wood-light');
  canvas.hline(1, 8, 14, 'wood');
  canvas.set(5, 8, 'lamp');
  canvas.set(10, 8, 'lamp');
  canvas.vline(8, 8, 1, 'wood-dark');
  return canvas;
}

// A rolling library ladder with a hook at the top and small wheels.
function libraryLadder() {
  const rows = [];
  for (let y = 0; y < 20; y++) rows.push(y % 3 === 1 && y > 1 && y < 18 ? 'olllllo' : 'od...do');
  rows[0] = 'gg...gg';
  rows[19] = 'kk...kk';
  rows[18] = 'od...do';
  return map(rows.map((row) => row.padEnd(8, '.')));
}

// A card catalog: three columns of small drawers with a label card and a knob each.
function cardCatalog() {
  const canvas = new PixelCanvas(14, 12);
  canvas.fillRect(0, 0, 14, 10, 'wood');
  canvas.strokeRect(0, 0, 14, 10, 'ink');
  [
    [1, 3],
    [5, 7],
    [9, 12],
  ].forEach(([from, to]) => {
    [1, 4, 7].forEach((top) => {
      canvas.fillRect(from, top, to - from + 1, 3, 'wood-light');
      canvas.hline(from, top + 2, to - from + 1, 'wood');
      canvas.hline(from + 1, top, 2, 'cloud');
      canvas.set(from + 1, top + 1, 'lamp');
    });
  });
  canvas.vline(4, 1, 9, 'wood-dark');
  canvas.vline(8, 1, 9, 'wood-dark');
  canvas.drawMap(0, 10, ['kd..........dk', 'kk..........kk'], legend);
  return canvas;
}

function globe() {
  return map([
    '..kkkk..',
    '.kSBLLk.',
    'kBLLBBBk',
    'kBLBBLBk',
    'kBBBLLBk',
    '.kBBLBk.',
    '..kkkk..',
    '...yy...',
    '...dd...',
    '...dd...',
    '..oddo..',
    '.oooooo.',
  ]);
}

// A standing lamp with a warm shade and a lit bulb under it.
function floorLamp() {
  return map([
    '.kkk.',
    'kyyyk',
    'kyYyk',
    'kyyyk',
    'kkkkk',
    '..Y..',
    '..c..',
    '..c..',
    '..c..',
    '..c..',
    '..c..',
    '..c..',
    '..c..',
    '..c..',
    '..c..',
    '..c..',
    '..c..',
    '..c..',
    '.ccc.',
    'sssss',
  ]);
}

function plant() {
  return map([
    '...L..L.',
    '.L.LDLL.',
    'LDLLLDLL',
    '.LDLLLD.',
    '..LDLL..',
    '...DL...',
    '...D....',
    'kllllllk',
    '.kloodk.',
    '.kloodk.',
    '..kodk..',
    '..kkkk..',
  ]);
}

function magazineRack() {
  return map([
    '.rbCyL..',
    '.rbCyL..',
    'oooooooo',
    'bbrCLLyy',
    'bbrCLLyy',
    'oooooooo',
    'rCCbyyLL',
    'rCCbyyLL',
    'oooooooo',
    'd......d',
  ]);
}

// In the middle of the room.

// A reading table with a banker's lamp, an open book and a stack of books.
function readingTable() {
  const canvas = new PixelCanvas(22, 11);
  canvas.drawMap(2, 0, ['.DDDDD.', 'DLLLLLD', '.DLLLD.', '...v...', '..vvv..'], legend);
  canvas.drawMap(10, 2, ['.wwkww.', 'CwCkCwC'], legend);
  canvas.drawMap(17, 1, ['..rrrrr', '..bbbbb', '..rrrrr'], legend);
  canvas.hline(0, 4, 22, 'wood-light');
  canvas.hline(0, 5, 22, 'wood');
  canvas.hline(1, 6, 20, 'wood-dark');
  [1, 19].forEach((x) => {
    canvas.vline(x, 7, 4, 'wood');
    canvas.vline(x + 1, 7, 4, 'wood-dark');
  });
  return canvas;
}

function armchair() {
  return map([
    '.kkkkkkkkk.',
    'kruurrrrrrk',
    'krrrrrrrrrk',
    'krrrrrrrrrk',
    'kkrrrrrrrkk',
    'kurrrrrrruk',
    'kurrrrrrruk',
    'kkkkkkkkkkk',
    '.d.......d.',
    '.d.......d.',
  ]);
}

// A study carrel: wood side panels, a green pinboard and a desk with a book.
function carrelWithBook() {
  const canvas = map([
    'llllllllllll',
    'oLLLLLLLLLLo',
    'oLCCLLLLyyLo',
    'oLCCLLLLyyLo',
    'oLLLLLLLLLLo',
    'llllllllllll',
    'oooooooooooo',
    'od........do',
    'od........do',
    'od........do',
    'dd........dd',
  ]);
  canvas.drawMap(4, 4, ['bbb'], legend);
  return canvas;
}

// The circulation desk: a monitor, a date stamp and a pile of returned books on the counter.
function circulationDesk() {
  const canvas = new PixelCanvas(24, 11);
  canvas.drawMap(1, 0, ['kkkkkk', 'kSSSSk', 'kSBBSk', 'kkkkkk', '..cc..', '.cccc.'], legend);
  canvas.drawMap(10, 3, ['.d', 'rr'], legend);
  canvas.drawMap(15, 1, ['rrrrrrr', 'bbbbbbb', 'LLLLLLL'], legend);
  canvas.hline(0, 4, 24, 'wood-light');
  canvas.hline(0, 5, 24, 'wood');
  canvas.fillRect(0, 6, 24, 5, 'wood');
  for (let x = 0; x < 24; x += 6) canvas.vline(x, 6, 5, 'wood-dark');
  canvas.vline(23, 6, 5, 'wood-dark');
  canvas.hline(0, 10, 24, 'wood-dark');
  [3, 9, 15, 21].forEach((x) => canvas.set(x, 8, 'lamp'));
  return canvas;
}

// A book cart: two shelves of books between two posts, a push bar and small wheels.
function bookCart() {
  const canvas = new PixelCanvas(14, 10);
  canvas.hline(0, 0, 14, 'gray');
  canvas.vline(0, 1, 8, 'wood');
  canvas.vline(13, 1, 8, 'wood');
  books(canvas, 1, 12, 3, 2, 3, SPINES.green, 17);
  canvas.hline(0, 4, 14, 'wood-light');
  books(canvas, 1, 12, 7, 2, 3, SPINES.cool, 23);
  canvas.hline(0, 8, 14, 'wood');
  canvas.drawMap(0, 9, ['.kk......kk...'], legend);
  return canvas;
}

function bench() {
  return map([
    'llllllllllllllll',
    'oooooooooooooooo',
    '.dddddddddddddd.',
    '.d............d.',
    '.d............d.',
    '.d............d.',
    'kk............kk',
  ]);
}

// On the wall.

function painting() {
  const canvas = new PixelCanvas(10, 8);
  canvas.fillRect(0, 0, 10, 8, 'wood');
  canvas.strokeRect(0, 0, 10, 8, 'ink');
  canvas.fillRect(2, 2, 6, 4, 'sky-light');
  canvas.hline(2, 4, 6, 'leaf');
  canvas.hline(2, 5, 6, 'leaf-dark');
  canvas.set(6, 2, 'lamp');
  canvas.set(3, 3, 'leaf');
  return canvas;
}

function quietSign() {
  return map(['kkkkkkkkk', 'kCCCCCCCk', 'kCrCrCrCk', 'kCCCCCCCk', 'kkkkkkkkk']);
}

function wallMap() {
  return map([
    'oooooooooooo',
    'dSSLLSSCCSSd',
    'dSLLLLSSCLSd',
    'dSSLDLSSLLLd',
    'dCSSLLSSLLSd',
    'dCCSSSSSLSSd',
    'dCrCCSSCCCCd',
    'oooooooooooo',
  ]);
}

function wallShelf() {
  const canvas = new PixelCanvas(12, 5);
  books(canvas, 0, 11, 2, 2, 3, SPINES.warm, 59);
  canvas.hline(0, 3, 12, 'wood');
  canvas.set(0, 4, 'wood-dark');
  canvas.set(11, 4, 'wood-dark');
  return canvas;
}

export function libraryProps() {
  return {
    'bookshelf-a': idle(bookshelf(14, 'warm', 3)),
    'bookshelf-b': idle(bookshelf(16, 'green', 11)),
    'bookshelf-c': idle(bookshelf(14, 'cool', 29)),
    'low-shelf': idle(lowShelf()),
    'library-ladder': idle(libraryLadder()),
    'card-catalog': idle(cardCatalog()),
    globe: idle(globe()),
    'floor-lamp': idle(floorLamp()),
    plant: idle(plant()),
    'magazine-rack': idle(magazineRack()),
    'reading-table': idle(readingTable()),
    armchair: idle(armchair()),
    carrel: idle(carrelWithBook()),
    'circulation-desk': idle(circulationDesk()),
    'book-cart': idle(bookCart()),
    bench: idle(bench()),
    painting: idle(painting()),
    clock: idle(clock()),
    'quiet-sign': idle(quietSign()),
    map: idle(wallMap()),
    'wall-shelf': idle(wallShelf()),
  };
}

export const libraryGroup = {
  name: 'library',
  draw() {
    return propSprites('library', libraryProps(), [[12, 7]]);
  },
};
