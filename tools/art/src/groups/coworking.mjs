import { PixelCanvas } from '../canvas.mjs';
import { clock, legend, propSprites } from './office.mjs';

// Coworking props, placed by the client on top of the bare coworking room (units/coworking/empty_day):
// shared desks, a coffee bar, a phone booth and a few things on the wall. The space is always open
// and lit, so every prop has only the `idle` look. Nobody is drawn in a prop.
// The sizes here must match InteriorSpecs.Coworking in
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

const LAPTOP = ['.kkkk.', 'kSSSSk', 'kkkkkk'];

// In the middle of the room.

// A long shared desk with three laptops, a mug and a plant pot.
function sharedDesk() {
  const canvas = new PixelCanvas(28, 11);
  [2, 11, 20].forEach((x) => canvas.drawMap(x, 0, LAPTOP, legend));
  canvas.drawMap(9, 1, ['C', 'C'], legend);
  canvas.drawMap(26, 0, ['L', 'o'], legend);
  canvas.hline(0, 3, 28, 'white');
  canvas.hline(0, 4, 28, 'cloud');
  canvas.hline(0, 5, 28, 'silver');
  canvas.hline(0, 6, 28, 'gray');
  [1, 25].forEach((x) => {
    canvas.vline(x, 7, 4, 'slate');
    canvas.vline(x + 1, 7, 4, 'gray');
  });
  canvas.hline(1, 10, 3, 'ink');
  canvas.hline(25, 10, 3, 'ink');
  return canvas;
}

// A hot desk: a monitor on the left and an office chair on the right.
function hotDesk() {
  return map([
    'kkkkkkkk......',
    'kSSSSSBk......',
    'kSBSSSSk..kbbk',
    'kkkkkkkk..kbbk',
    '...cc.....kbbk',
    'wwwwwwwwwwkbbk',
    'CCCCCCCCCCkkkk',
    '.s......s..cc.',
    '.s......s..cc.',
    '.s......s..cc.',
    '.k......k.kccc',
  ]);
}

function standingDesk() {
  const canvas = new PixelCanvas(12, 12);
  canvas.drawMap(3, 0, LAPTOP, legend);
  canvas.hline(0, 3, 12, 'white');
  canvas.hline(0, 4, 12, 'silver');
  canvas.vline(2, 5, 6, 'slate');
  canvas.vline(9, 5, 6, 'slate');
  canvas.hline(0, 11, 5, 'ink');
  canvas.hline(7, 11, 5, 'ink');
  return canvas;
}

// A beanbag, in three colors.
function beanbag(main, shade, light) {
  const rows = [
    '...kkkk...',
    '..khmmmk..',
    '.khmmmmmk.',
    'kmmmmmmmmk',
    'kmmmmmmmsk',
    'kssssssssk',
    '.kkkkkkkk.',
  ];
  const canvas = new PixelCanvas(10, 7);
  const local = { ...legend, m: main, s: shade, h: light };
  canvas.drawMap(0, 0, rows, local);
  return canvas;
}

// A round meeting table with a chair on each side.
function meetingTable() {
  const canvas = new PixelCanvas(18, 11);
  canvas.drawMap(3, 0, ['.kkkkkkkkkk.', 'kwwwwwwwwwwk', 'kCCCCCCCCCCk', '.kkkkkkkkkk.'], legend);
  canvas.vline(8, 4, 6, 'slate');
  canvas.vline(9, 4, 6, 'gray');
  canvas.hline(6, 10, 6, 'ink');
  canvas.vline(0, 2, 5, 'ink');
  canvas.vline(1, 2, 4, 'cloth-blue');
  canvas.hline(1, 6, 3, 'cloth-blue');
  canvas.hline(1, 7, 3, 'ink');
  canvas.vline(2, 8, 3, 'slate');
  canvas.vline(17, 2, 5, 'ink');
  canvas.vline(16, 2, 4, 'cloth-blue');
  canvas.hline(14, 6, 3, 'cloth-blue');
  canvas.hline(14, 7, 3, 'ink');
  canvas.vline(15, 8, 3, 'slate');
  return canvas;
}

function sofa() {
  const canvas = new PixelCanvas(20, 10);
  canvas.fillRect(0, 0, 20, 8, 'gray');
  canvas.strokeRect(0, 0, 20, 8, 'ink');
  canvas.hline(1, 1, 18, 'silver');
  canvas.vline(1, 1, 6, 'silver');
  canvas.hline(3, 4, 14, 'silver');
  canvas.hline(3, 5, 14, 'gray');
  canvas.vline(10, 2, 5, 'slate');
  canvas.fillRect(1, 3, 2, 4, 'slate');
  canvas.fillRect(17, 3, 2, 4, 'slate');
  canvas.vline(2, 8, 2, 'ink');
  canvas.vline(17, 8, 2, 'ink');
  return canvas;
}

function coffeeTable() {
  const canvas = new PixelCanvas(12, 6);
  canvas.set(2, 1, 'white');
  canvas.set(3, 1, 'cloth-red');
  canvas.hline(6, 1, 4, 'cloth-blue');
  canvas.hline(0, 2, 12, 'wood-light');
  canvas.hline(0, 3, 12, 'wood');
  canvas.vline(1, 4, 2, 'wood-dark');
  canvas.vline(10, 4, 2, 'wood-dark');
  return canvas;
}

// Against the wall, on the floor.

// A glass phone booth with a small shelf, a laptop and a ceiling light.
function phoneBooth() {
  const canvas = new PixelCanvas(12, 22);
  canvas.fillRect(0, 0, 12, 22, 'glass');
  canvas.strokeRect(0, 0, 12, 22, 'ink');
  canvas.fillRect(1, 1, 10, 2, 'slate');
  canvas.hline(1, 1, 10, 'gray');
  canvas.hline(4, 3, 4, 'lamp-glow');
  canvas.vline(1, 3, 17, 'slate');
  canvas.vline(10, 3, 17, 'slate');
  [
    [3, 6],
    [4, 7],
    [5, 8],
    [3, 10],
    [4, 11],
  ].forEach(([x, y]) => canvas.set(x, y, 'sky-light'));
  canvas.hline(2, 15, 8, 'wood-light');
  canvas.hline(2, 16, 8, 'wood');
  canvas.drawMap(4, 13, ['kkkk', 'kSSk'], legend);
  canvas.vline(8, 8, 3, 'silver');
  canvas.fillRect(1, 20, 10, 1, 'slate');
  return canvas;
}

// A coffee bar: an espresso machine, a grinder and a stack of cups on a counter.
function coffeeBar() {
  const canvas = new PixelCanvas(20, 14);
  canvas.drawMap(
    2,
    0,
    ['kkkkkkkk', 'kvvvvvvk', 'kgccccgk', 'kgkkkkgk', 'kg.CC.gk', 'kkkkkkkk'],
    legend,
  );
  canvas.drawMap(12, 2, ['.kk.', 'kyyk', 'kccc', 'kccc'], legend);
  canvas.set(17, 5, 'white');
  canvas.set(18, 5, 'white');
  canvas.hline(0, 6, 20, 'white');
  canvas.hline(0, 7, 20, 'cloud');
  canvas.fillRect(0, 8, 20, 6, 'wood');
  canvas.hline(0, 8, 20, 'wood-light');
  for (let x = 0; x < 20; x += 5) canvas.vline(x, 9, 4, 'wood-dark');
  canvas.vline(19, 9, 4, 'wood-dark');
  canvas.hline(0, 13, 20, 'wood-dark');
  return canvas;
}

// A printer on a small cabinet, with paper in the tray.
function printerStation() {
  const full = new PixelCanvas(12, 12);
  full.drawMap(
    0,
    0,
    [
      '...kwwwwk...',
      'kkkkkkkkkkkk',
      'kCCCCCCCCCCk',
      'kCggggggyyCk',
      'kCCCCCCCCCCk',
      'kkkkkkkkkkkk',
    ],
    legend,
  );
  full.hline(0, 6, 12, 'silver');
  full.fillRect(0, 7, 12, 5, 'gray');
  full.hline(1, 9, 10, 'slate');
  full.set(5, 8, 'ink');
  full.set(6, 8, 'ink');
  full.set(5, 10, 'ink');
  full.set(6, 10, 'ink');
  full.hline(0, 11, 12, 'slate');
  return full;
}

// Four lockers in two colors.
function lockers() {
  const canvas = new PixelCanvas(14, 20);
  canvas.fillRect(0, 0, 14, 20, 'slate');
  canvas.strokeRect(0, 0, 14, 20, 'ink');
  ['glass', 'sky', 'glass', 'sky'].forEach((color, index) => {
    const x = 1 + index * 3;
    canvas.fillRect(x, 1, 3, 17, color);
    canvas.hline(x, 1, 3, 'sky-light');
    canvas.set(x + 1, 3, 'slate');
    canvas.set(x + 1, 5, 'slate');
    canvas.set(x + 2, 10, 'silver');
  });
  canvas.hline(1, 18, 12, 'slate');
  return canvas;
}

function tallPlant() {
  return map([
    '...LL...',
    '..LDLL..',
    '.LLLDLL.',
    'LDLLLLDL',
    '.LLDLLL.',
    'LLLLDLLL',
    '.DLLLDL.',
    '..LDLD..',
    '...DL...',
    '...D....',
    '...D....',
    '...D....',
    'kkkkkkkk',
    'kwwwwwCk',
    'kwwwwCCk',
    '.kwwwCk.',
    '.kwwCCk.',
    '.kwCCCk.',
    '..kCCk..',
    '..kkkk..',
  ]);
}

// A bookshelf of binders in a few colors.
function bookshelf() {
  const canvas = new PixelCanvas(14, 20);
  canvas.fillRect(0, 0, 14, 20, 'wood');
  canvas.strokeRect(0, 0, 14, 20, 'ink');
  canvas.fillRect(1, 1, 12, 18, 'wood-dark');
  const colors = ['cloth-blue', 'cloud', 'leaf', 'cloth-red', 'silver', 'sky'];
  [5, 11, 17].forEach((bottom, row) => {
    for (let i = 0; i < 6; i++) {
      const height = 3 + ((i + row) % 2);
      const x = 1 + i * 2;
      canvas.fillRect(x, bottom - height + 1, 2, height, colors[(i + row * 2) % colors.length]);
      canvas.set(x, bottom - height + 2, 'white');
    }
    canvas.hline(1, bottom + 1, 12, 'wood-light');
  });
  return canvas;
}

// A bike on a rack. No rider.
function bikeRack() {
  const canvas = new PixelCanvas(16, 12);
  const wheel = ['..kkk..', '.k...k.', 'k.....k', 'k..s..k', 'k.....k', '.k...k.', '..kkk..'];
  canvas.drawMap(1, 4, wheel, legend);
  canvas.drawMap(8, 4, wheel, legend);
  canvas.hline(5, 1, 3, 'ink');
  canvas.vline(6, 2, 5, 'cloth-red');
  canvas.hline(6, 5, 6, 'cloth-red');
  canvas.hline(4, 7, 3, 'cloth-red');
  canvas.vline(11, 3, 5, 'cloth-red');
  canvas.hline(10, 2, 3, 'ink');
  canvas.vline(0, 9, 2, 'gray');
  canvas.vline(15, 9, 2, 'gray');
  canvas.hline(0, 11, 16, 'gray');
  return canvas;
}

function fridge() {
  const canvas = new PixelCanvas(8, 18);
  canvas.fillRect(0, 0, 8, 18, 'cloud');
  canvas.strokeRect(0, 0, 8, 18, 'ink');
  canvas.vline(1, 1, 16, 'white');
  canvas.hline(1, 6, 6, 'ink');
  canvas.vline(6, 2, 3, 'silver');
  canvas.vline(6, 8, 5, 'silver');
  canvas.set(3, 3, 'cloth-red');
  canvas.set(4, 10, 'leaf');
  return canvas;
}

// On the wall.

// A whiteboard with sticky notes and scribbles.
function whiteboard() {
  const canvas = new PixelCanvas(16, 10);
  canvas.strokeRect(0, 0, 16, 10, 'gray');
  canvas.fillRect(1, 1, 14, 8, 'white');
  canvas.fillRect(2, 2, 2, 2, 'lamp');
  canvas.fillRect(5, 2, 2, 2, 'sky-light');
  canvas.fillRect(8, 2, 2, 2, 'dusk');
  canvas.fillRect(11, 2, 2, 2, 'leaf');
  canvas.hline(2, 5, 8, 'cloth-blue');
  canvas.hline(2, 7, 11, 'cloth-red');
  canvas.hline(11, 5, 3, 'ink');
  canvas.hline(1, 9, 14, 'slate');
  return canvas;
}

function neonSign() {
  return map([
    'kkkkkkkkkkkk',
    'kcScSScScSck',
    'kcSSScScSSck',
    'kcScSScScSck',
    'kcccccccccck',
    'kkkkkkkkkkkk',
  ]);
}

// A wall screen for meetings, showing a small bar chart.
function screen() {
  const canvas = new PixelCanvas(14, 8);
  canvas.fillRect(0, 0, 14, 7, 'ink');
  canvas.fillRect(1, 1, 12, 5, 'night');
  canvas.vline(2, 4, 2, 'leaf');
  canvas.vline(4, 3, 3, 'lamp');
  canvas.vline(6, 2, 4, 'sky');
  canvas.vline(8, 3, 3, 'leaf');
  canvas.vline(10, 2, 4, 'lamp');
  canvas.hline(2, 5, 9, 'sky-light');
  canvas.set(1, 1, 'sky');
  canvas.hline(5, 7, 4, 'slate');
  return canvas;
}

// A wall shelf with two small plants and a few books.
function wallShelf() {
  const canvas = new PixelCanvas(12, 6);
  canvas.drawMap(1, 0, ['.L.', 'LDL', '.o.'], legend);
  canvas.hline(4, 1, 3, 'cloth-blue');
  canvas.hline(4, 2, 3, 'cloud');
  canvas.drawMap(8, 0, ['L.L', 'LDL', '.d.'], legend);
  canvas.hline(0, 3, 12, 'wood-light');
  canvas.hline(0, 4, 12, 'wood');
  canvas.set(1, 5, 'wood-dark');
  canvas.set(10, 5, 'wood-dark');
  return canvas;
}

export function coworkingProps() {
  return {
    'shared-desk': idle(sharedDesk()),
    'hot-desk': idle(hotDesk()),
    'standing-desk': idle(standingDesk()),
    'beanbag-a': idle(beanbag('cloth-red', 'ink', 'dusk')),
    'beanbag-b': idle(beanbag('cloth-blue', 'ink', 'sky')),
    'meeting-table': idle(meetingTable()),
    sofa: idle(sofa()),
    'coffee-table': idle(coffeeTable()),
    'phone-booth': idle(phoneBooth()),
    'coffee-bar': idle(coffeeBar()),
    'printer-station': idle(printerStation()),
    lockers: idle(lockers()),
    'tall-plant': idle(tallPlant()),
    bookshelf: idle(bookshelf()),
    'bike-rack': idle(bikeRack()),
    fridge: idle(fridge()),
    whiteboard: idle(whiteboard()),
    'neon-sign': idle(neonSign()),
    screen: idle(screen()),
    'wall-shelf': idle(wallShelf()),
    clock: idle(clock()),
  };
}

export const coworkingGroup = {
  name: 'coworking',
  draw() {
    return propSprites('coworking', coworkingProps(), [[16, 8]]);
  },
};
