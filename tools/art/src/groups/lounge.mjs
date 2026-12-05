import { PixelCanvas } from '../canvas.mjs';
import { clock, legend, propSprites } from './office.mjs';

// Lounge props, placed by the client on top of the bare lounge room (units/lounge/empty_day):
// sofas and armchairs, tables, a fireplace, bookcases and a few things on the wall. The lounge is
// always open and lit, so every prop has only the `idle` look. Nobody is drawn in a prop.
// The sizes here must match InteriorSpecs.Lounge in
// apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

function map(rows, extra = {}) {
  const width = Math.max(...rows.map((row) => row.length));
  const canvas = new PixelCanvas(width, rows.length);
  canvas.drawMap(0, 0, rows, { ...legend, ...extra });
  return canvas;
}

function idle(canvas) {
  return { idle: canvas };
}

// A sofa: a tall back, two arms and two seat cushions, in one cloth color.
function sofa(main, light) {
  const canvas = new PixelCanvas(20, 10);
  canvas.fillRect(1, 0, 18, 5, main);
  canvas.strokeRect(1, 0, 18, 5, 'ink');
  canvas.hline(2, 1, 16, light);
  [0, 17].forEach((x) => {
    canvas.fillRect(x, 3, 3, 5, main);
    canvas.strokeRect(x, 3, 3, 5, 'ink');
    canvas.set(x + 1, 4, light);
  });
  canvas.fillRect(3, 4, 14, 4, main);
  canvas.hline(3, 4, 14, light);
  canvas.vline(10, 5, 3, 'ink');
  canvas.hline(3, 7, 14, 'ink');
  canvas.fillRect(2, 8, 2, 2, 'wood-dark');
  canvas.fillRect(16, 8, 2, 2, 'wood-dark');
  return canvas;
}

// A leather armchair.
function armchair() {
  const canvas = new PixelCanvas(11, 10);
  canvas.fillRect(1, 0, 9, 5, 'wood');
  canvas.strokeRect(1, 0, 9, 5, 'ink');
  canvas.hline(2, 1, 7, 'wood-light');
  [0, 8].forEach((x) => {
    canvas.fillRect(x, 3, 3, 5, 'wood');
    canvas.strokeRect(x, 3, 3, 5, 'ink');
    canvas.set(x + 1, 4, 'wood-light');
  });
  canvas.fillRect(3, 4, 5, 4, 'wood');
  canvas.hline(3, 4, 5, 'wood-light');
  canvas.hline(3, 7, 5, 'ink');
  canvas.fillRect(2, 8, 2, 2, 'wood-dark');
  canvas.fillRect(7, 8, 2, 2, 'wood-dark');
  return canvas;
}

// A low table with a stack of magazines and two mugs.
function coffeeTable() {
  const canvas = new PixelCanvas(14, 7);
  canvas.hline(3, 0, 3, 'cloud');
  canvas.hline(2, 1, 4, 'cloth-red');
  canvas.fillRect(9, 0, 2, 2, 'white');
  canvas.set(11, 1, 'cloud');
  canvas.set(12, 1, 'cloth-blue');
  canvas.hline(0, 2, 14, 'wood-light');
  canvas.hline(0, 3, 14, 'wood');
  canvas.hline(1, 4, 12, 'wood-dark');
  [1, 12].forEach((x) => canvas.vline(x, 5, 2, 'wood-dark'));
  return canvas;
}

function ottoman() {
  return map(['.kkkkkkk.', 'kSBBBBBBk', 'kbbbbbbbk', '.kkkkkkk.', '.dd...dd.']);
}

// A small table with a lit lamp.
function sideTable() {
  return map([
    '..kkk..',
    '.kyyyk.',
    'kyYYYyk',
    'kkkkkkk',
    '...d...',
    'lllllll',
    'ooooooo',
    'd.....d',
    'd.....d',
    'd.....d',
    'dd...dd',
  ]);
}

// A small pool table: green felt, wood rails, a few balls and four pockets.
function poolTable() {
  const canvas = new PixelCanvas(22, 10);
  canvas.fillRect(0, 0, 22, 6, 'wood');
  canvas.strokeRect(0, 0, 22, 6, 'ink');
  canvas.hline(1, 1, 20, 'wood-light');
  canvas.fillRect(2, 2, 18, 3, 'leaf');
  canvas.hline(2, 2, 18, 'leaf-dark');
  [
    [2, 2],
    [19, 2],
    [2, 4],
    [19, 4],
  ].forEach(([x, y]) => canvas.set(x, y, 'ink'));
  canvas.set(5, 3, 'cloth-red');
  canvas.set(6, 3, 'lamp');
  canvas.set(7, 4, 'cloth-blue');
  canvas.set(15, 3, 'white');
  canvas.fillRect(1, 6, 20, 2, 'wood-dark');
  [1, 3, 18, 20].forEach((x) => canvas.vline(x, 8, 2, 'wood-dark'));
  return canvas;
}

// A table with a chess board and two pieces.
function gameTable() {
  const canvas = new PixelCanvas(12, 9);
  for (let i = 0; i < 6; i++) {
    canvas.set(3 + i, 0, i % 2 ? 'charcoal' : 'cloud');
    canvas.set(3 + i, 1, i % 2 ? 'cloud' : 'charcoal');
  }
  canvas.set(1, 1, 'cloth-red');
  canvas.set(10, 1, 'cloth-blue');
  canvas.hline(0, 2, 12, 'wood-light');
  canvas.hline(0, 3, 12, 'wood');
  canvas.hline(1, 4, 10, 'wood-dark');
  [1, 10].forEach((x) => canvas.vline(x, 5, 4, 'wood-dark'));
  return canvas;
}

// A tall bookcase: three shelves of books over a closed cupboard.
function bookcase() {
  const canvas = new PixelCanvas(12, 20);
  canvas.fillRect(0, 0, 12, 20, 'wood');
  canvas.strokeRect(0, 0, 12, 20, 'ink');
  canvas.fillRect(1, 1, 10, 15, 'wood-dark');
  const spines = ['cloth-red', 'cloud', 'cloth-blue', 'lamp', 'leaf', 'dusk', 'cloth-blue'];
  [4, 9, 14].forEach((bottom, row) => {
    canvas.hline(1, bottom + 1, 10, 'wood-light');
    for (let x = 1; x <= 10; x++) {
      const height = 3 - ((x + row) % 2 === 0 ? 1 : 0);
      canvas.vline(x, bottom - height + 1, height, spines[(x * 3 + row * 2) % spines.length]);
    }
  });
  canvas.fillRect(1, 16, 10, 3, 'wood');
  canvas.vline(6, 16, 3, 'wood-dark');
  canvas.set(4, 17, 'lamp');
  canvas.set(8, 17, 'lamp');
  return canvas;
}

// A stone fireplace with a lit fire, and a vase and a candle on the mantel.
function fireplace() {
  const canvas = new PixelCanvas(16, 18);
  canvas.fillRect(2, 1, 2, 2, 'cloth-blue');
  canvas.set(2, 1, 'sky');
  canvas.set(3, 0, 'leaf');
  canvas.set(12, 0, 'lamp');
  canvas.vline(12, 1, 2, 'white');
  canvas.fillRect(0, 3, 16, 2, 'wood');
  canvas.hline(0, 3, 16, 'wood-light');
  canvas.fillRect(1, 5, 14, 13, 'concrete');
  canvas.strokeRect(1, 5, 14, 13, 'ink');
  [7, 10, 13, 16].forEach((row, i) => {
    canvas.hline(2, row, 12, 'concrete-dark');
    for (let x = 2 + (i % 2) * 2; x < 14; x += 4) canvas.vline(x, row - 2, 2, 'concrete-dark');
  });
  canvas.fillRect(4, 8, 8, 9, 'charcoal');
  canvas.strokeRect(4, 8, 8, 9, 'ink');
  canvas.fillRect(6, 12, 4, 3, 'dusk');
  canvas.fillRect(7, 11, 2, 1, 'dusk');
  canvas.fillRect(6, 13, 4, 2, 'lamp');
  canvas.fillRect(7, 14, 2, 1, 'lamp-glow');
  canvas.hline(5, 15, 6, 'wood-dark');
  return canvas;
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
    '..d..',
    '..d..',
    '..d..',
    '..d..',
    '..d..',
    '..d..',
    '..d..',
    '..d..',
    '..d..',
    '..d..',
    '..d..',
    '..d..',
    '.ddd.',
    'kkkkk',
  ]);
}

// A tall potted plant.
function plant() {
  return map([
    '...L.L...',
    '.L.LDL.L.',
    '.LLLDLLL.',
    'LDLLLLLDL',
    '.LLDLDLL.',
    'LLDLLLDLL',
    '.LLLDLLL.',
    '..LDLLD..',
    '...LDL...',
    '....D....',
    '....D....',
    '.kkkkkkk.',
    'klooooodk',
    'koooooodk',
    '.koooodk.',
    '..kkkkk..',
  ]);
}

// An upright piano with sheet music on the stand and a row of keys.
function piano() {
  const canvas = new PixelCanvas(18, 17);
  canvas.fillRect(0, 0, 18, 15, 'wood-dark');
  canvas.strokeRect(0, 0, 18, 15, 'ink');
  canvas.hline(1, 1, 16, 'wood');
  canvas.fillRect(5, 3, 8, 4, 'cloud');
  canvas.hline(6, 4, 6, 'silver');
  canvas.hline(6, 6, 6, 'silver');
  canvas.hline(1, 8, 16, 'ink');
  canvas.fillRect(1, 9, 16, 3, 'white');
  [2, 4, 7, 9, 11, 14].forEach((x) => canvas.fillRect(x, 9, 1, 2, 'ink'));
  canvas.hline(1, 12, 16, 'wood');
  canvas.hline(1, 13, 16, 'wood-dark');
  canvas.fillRect(1, 15, 2, 2, 'wood-dark');
  canvas.fillRect(15, 15, 2, 2, 'wood-dark');
  return canvas;
}

// A cabinet with a TV on it, switched on.
function tvCabinet() {
  const canvas = new PixelCanvas(16, 16);
  canvas.fillRect(2, 0, 12, 7, 'ink');
  canvas.fillRect(3, 1, 10, 5, 'night');
  canvas.set(4, 2, 'sky');
  canvas.set(5, 2, 'sky');
  canvas.set(4, 3, 'sky');
  canvas.set(11, 4, 'sky-deep');
  canvas.hline(6, 7, 4, 'charcoal');
  canvas.fillRect(0, 8, 16, 7, 'wood');
  canvas.strokeRect(0, 8, 16, 7, 'ink');
  canvas.hline(1, 9, 14, 'wood-light');
  canvas.vline(8, 10, 4, 'wood-dark');
  canvas.set(6, 11, 'lamp');
  canvas.set(9, 11, 'lamp');
  canvas.set(1, 15, 'wood-dark');
  canvas.set(14, 15, 'wood-dark');
  return canvas;
}

// A cabinet with a record player on it and records inside.
function recordCabinet() {
  const canvas = new PixelCanvas(12, 12);
  canvas.set(10, 0, 'silver');
  canvas.set(10, 1, 'silver');
  canvas.set(9, 1, 'silver');
  canvas.fillRect(2, 1, 7, 1, 'ink');
  canvas.set(5, 1, 'cloth-red');
  canvas.fillRect(1, 2, 10, 2, 'wood-light');
  canvas.hline(1, 3, 10, 'wood');
  canvas.fillRect(0, 4, 12, 7, 'wood');
  canvas.strokeRect(0, 4, 12, 7, 'ink');
  canvas.hline(1, 5, 10, 'wood-light');
  const records = ['ink', 'cloth-red', 'charcoal', 'cloud', 'ink', 'cloth-blue', 'charcoal', 'ink'];
  records.forEach((color, i) => canvas.vline(2 + i, 6, 3, color));
  canvas.set(1, 11, 'wood-dark');
  canvas.set(10, 11, 'wood-dark');
  return canvas;
}

// A bar cart: bottles and a glass on top, a decanter and an ice bucket below, on wheels.
function barCart() {
  const canvas = new PixelCanvas(12, 13);
  canvas.set(2, 0, 'ink');
  canvas.set(2, 1, 'leaf-dark');
  canvas.fillRect(1, 2, 3, 2, 'leaf-dark');
  canvas.set(1, 2, 'leaf');
  canvas.set(6, 1, 'dusk');
  canvas.fillRect(5, 2, 3, 2, 'dusk');
  canvas.set(5, 2, 'lamp');
  canvas.fillRect(9, 2, 2, 2, 'glass');
  canvas.set(9, 2, 'white');
  canvas.hline(0, 4, 12, 'silver');
  canvas.fillRect(2, 6, 3, 2, 'cloth-red');
  canvas.set(3, 5, 'cloth-red');
  canvas.fillRect(7, 5, 4, 3, 'silver');
  canvas.hline(7, 5, 4, 'cloud');
  canvas.hline(0, 8, 12, 'silver');
  canvas.vline(0, 4, 8, 'gray');
  canvas.vline(11, 4, 8, 'gray');
  canvas.hline(0, 11, 12, 'gray');
  canvas.fillRect(0, 12, 2, 1, 'ink');
  canvas.fillRect(10, 12, 2, 1, 'ink');
  return canvas;
}

// On the wall.

// A framed seascape.
function painting() {
  const canvas = new PixelCanvas(12, 9);
  canvas.fillRect(0, 0, 12, 9, 'wood-light');
  canvas.strokeRect(0, 0, 12, 9, 'ink');
  canvas.fillRect(2, 2, 8, 5, 'sky');
  canvas.fillRect(2, 5, 8, 2, 'sky-deep');
  canvas.set(8, 3, 'lamp');
  canvas.vline(5, 3, 2, 'white');
  canvas.hline(4, 5, 3, 'wood-dark');
  return canvas;
}

// A mirror in a gold frame.
function mirror() {
  const canvas = new PixelCanvas(8, 12);
  canvas.strokeRect(0, 0, 8, 12, 'ink');
  canvas.fillRect(1, 1, 6, 10, 'lamp');
  canvas.fillRect(2, 2, 4, 8, 'glass');
  canvas.set(2, 2, 'white');
  canvas.set(2, 3, 'white');
  canvas.set(3, 2, 'white');
  canvas.set(5, 8, 'sky-light');
  return canvas;
}

// A wall sconce with a lit bulb.
function sconce() {
  return map(['.kkk.', 'kyYyk', 'kyYyk', '.kkk.', '..d..', '.ddd.']);
}

// A wall shelf with a vase of flowers, a few books and a small jar.
function shelf() {
  const canvas = new PixelCanvas(12, 8);
  canvas.set(2, 0, 'cloth-red');
  canvas.set(3, 1, 'leaf');
  canvas.set(2, 1, 'leaf');
  canvas.fillRect(1, 2, 3, 4, 'cloth-blue');
  canvas.set(1, 3, 'sky');
  canvas.hline(5, 5, 4, 'cloth-red');
  canvas.hline(5, 4, 4, 'cloth-blue');
  canvas.hline(6, 3, 3, 'cloud');
  canvas.fillRect(10, 3, 2, 3, 'cloud');
  canvas.set(10, 3, 'white');
  canvas.hline(0, 6, 12, 'wood-light');
  canvas.hline(0, 7, 12, 'wood-dark');
  return canvas;
}

export function loungeProps() {
  return {
    'sofa-red': idle(sofa('cloth-red', 'dusk')),
    'sofa-blue': idle(sofa('cloth-blue', 'sky')),
    'sofa-green': idle(sofa('leaf-dark', 'leaf')),
    armchair: idle(armchair()),
    'coffee-table': idle(coffeeTable()),
    ottoman: idle(ottoman()),
    'side-table': idle(sideTable()),
    'pool-table': idle(poolTable()),
    'game-table': idle(gameTable()),
    bookcase: idle(bookcase()),
    fireplace: idle(fireplace()),
    'floor-lamp': idle(floorLamp()),
    plant: idle(plant()),
    piano: idle(piano()),
    'tv-cabinet': idle(tvCabinet()),
    'record-cabinet': idle(recordCabinet()),
    'bar-cart': idle(barCart()),
    painting: idle(painting()),
    mirror: idle(mirror()),
    clock: idle(clock()),
    sconce: idle(sconce()),
    shelf: idle(shelf()),
  };
}

export const loungeGroup = {
  name: 'lounge',
  draw() {
    return propSprites('lounge', loungeProps(), [[12, 7]]);
  },
};
