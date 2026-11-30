import { PixelCanvas } from '../canvas.mjs';
import { clock, legend as officeLegend, propSprites } from './office.mjs';

// Spa props, placed by the client on top of the bare room (units/spa/empty_day): treatment
// furniture, plants, candles and stone. The room is always open, so every prop has only its
// `idle` look. Visitors walk in as people, never as part of a prop. The sizes here must match
// apps/web/src/render/interior/spa.ts.

const legend = { ...officeLegend, H: 'concrete-light', h: 'concrete', W: 'sky-deep' };

function map(rows) {
  const width = Math.max(...rows.map((row) => row.length));
  const canvas = new PixelCanvas(width, rows.length);
  canvas.drawMap(0, 0, rows, legend);
  return canvas;
}

function idle(canvas) {
  return { idle: canvas };
}

// Padded massage table: a folded towel at the head end, a face bolster at the other.
function massageTable() {
  const canvas = new PixelCanvas(22, 9);
  canvas.fillRect(2, 0, 6, 2, 'white');
  canvas.hline(2, 1, 6, 'cloud');
  canvas.hline(2, 0, 6, 'white');
  canvas.hline(3, 1, 4, 'sky-light');
  canvas.fillRect(0, 2, 22, 3, 'cloud');
  canvas.hline(0, 2, 22, 'white');
  canvas.hline(0, 4, 22, 'silver');
  canvas.fillRect(16, 1, 5, 1, 'white');
  canvas.hline(0, 5, 22, 'wood');
  canvas.hline(0, 6, 22, 'wood-dark');
  canvas.vline(2, 7, 2, 'wood-dark');
  canvas.vline(3, 7, 2, 'wood');
  canvas.vline(18, 7, 2, 'wood-dark');
  canvas.vline(19, 7, 2, 'wood');
  canvas.hline(4, 7, 14, 'wood-dark');
  return idle(canvas);
}

// A small wooden hot tub brimming with water and a few bubbles.
function hotTub() {
  const canvas = new PixelCanvas(20, 9);
  canvas.hline(2, 0, 16, 'white');
  canvas.fillRect(0, 1, 20, 1, 'white');
  canvas.fillRect(1, 1, 18, 2, 'sky-light');
  canvas.hline(1, 2, 18, 'sky');
  [4, 9, 13, 16].forEach((x, i) => canvas.set(x, 1 + (i % 2), 'white'));
  canvas.set(0, 1, 'cloud');
  canvas.set(19, 1, 'cloud');
  canvas.hline(0, 3, 20, 'wood-light');
  canvas.fillRect(0, 4, 20, 4, 'wood');
  for (let x = 2; x < 20; x += 4) canvas.vline(x, 4, 4, 'wood-dark');
  for (let x = 0; x < 20; x += 4) canvas.vline(x, 4, 1, 'wood-light');
  canvas.hline(0, 8, 20, 'wood-dark');
  return idle(canvas);
}

// A reclined lounge chair with a cushion; leans back to the left.
function loungeChair() {
  return idle(
    map([
      '.ww.............',
      'wCCw............',
      'wCCCw...........',
      '.wCCCwwwwwwwwww.',
      '..wCCCCCCCCCCCCo',
      '...oooooooooooo.',
      '..od........do..',
      '..dd........dd..',
    ]),
  );
}

// A pedicure chair with a footbath at its foot.
function pedicureChair() {
  return idle(
    map([
      '.wwwww......',
      'wCCCCCw.....',
      'wCCCCCw.....',
      'wCCCCCw.....',
      'wCCCCCCCCCCw',
      '.vvvvvvvvvv.',
      '..s.........',
      '..s..wSSSSSw',
      '..s...wBBBw.',
      '..s....www..',
      '.ssss.......',
    ]),
  );
}

// A stone basin of water for soaking feet.
function footBath() {
  return idle(
    map([
      '.HHHHHHHH.',
      'HSSBSSBSSH',
      'hSSSSSSSSh',
      '.hHHHHHHh.',
      '..hhhhhh..',
      '..hh..hh..',
    ]),
  );
}

// Open shelves of rolled towels.
function towelShelf() {
  const canvas = new PixelCanvas(12, 16);
  canvas.vline(0, 0, 16, 'wood');
  canvas.vline(11, 0, 16, 'wood');
  [0, 5, 10, 15].forEach((y) => canvas.hline(0, y, 12, 'wood'));
  canvas.hline(1, 15, 10, 'wood-dark');
  const colors = [
    ['white', 'cloud', 'sky-light'],
    ['sky-light', 'white', 'cloud'],
    ['cloud', 'sky-light', 'white'],
  ];
  [0, 5, 10].forEach((top, row) => {
    [1, 4, 7].forEach((x, i) => {
      const color = colors[row][i];
      canvas.fillRect(x, top + 1, 3, 4, color);
      canvas.vline(x + 2, top + 1, 4, 'silver');
      canvas.hline(x, top + 2, 3, color === 'cloud' ? 'white' : 'cloud');
    });
    canvas.set(10, top + 1, 'cloud');
    canvas.vline(10, top + 2, 3, 'white');
  });
  return idle(canvas);
}

// Bamboo stalks in a white pot.
function bamboo() {
  const canvas = new PixelCanvas(8, 16);
  [
    [2, 3],
    [4, 0],
    [6, 5],
  ].forEach(([x, top]) => {
    canvas.vline(x, top, 11 - top, 'leaf');
    for (let y = top + 3; y < 11; y += 4) canvas.set(x, y, 'leaf-dark');
  });
  [
    [1, 3],
    [3, 1],
    [5, 2],
    [7, 6],
    [5, 6],
    [1, 6],
  ].forEach(([x, y]) => canvas.set(x, y, 'leaf'));
  canvas.set(3, 2, 'leaf-dark');
  canvas.set(5, 3, 'leaf-dark');
  canvas.set(1, 7, 'leaf-dark');
  canvas.drawMap(
    0,
    11,
    ['.dddddd.', 'wwwwwwww', '.wCCCCw.', '.wCCCCw.', '..CCCC..'],
    legend,
  );
  return idle(canvas);
}

function candleStand() {
  return idle(
    map([
      '..y..',
      '.CwC.',
      '.CwC.',
      '.ooo.',
      '..o..',
      '..o..',
      '..d..',
      '..o..',
      '..o..',
      '..d..',
      '.ooo.',
      'ooooo',
    ]),
  );
}

// A cabinet of massage oils: bottles on top, double doors below.
function oilCabinet() {
  return idle(
    map([
      '.k...k.k..',
      '.L...y.S..',
      '.L..yy.SS.',
      '.L..yy.SS.',
      'llllllllll',
      'oooooooooo',
      'oooooddooo',
      'oooooddooo',
      'ooo' + 'y' + 'dd' + 'y' + 'ooo',
      'oooooddooo',
      'oooooddooo',
      'oooooddooo',
      'dddddddddd',
      'd........d',
    ]),
  );
}

// A wooden sauna door with a small window and a handle.
function saunaDoor() {
  const canvas = new PixelCanvas(12, 20);
  canvas.fillRect(0, 0, 12, 20, 'wood-dark');
  canvas.fillRect(1, 1, 10, 19, 'wood');
  for (let x = 3; x < 11; x += 3) canvas.vline(x, 1, 19, 'wood-light');
  canvas.hline(0, 0, 12, 'wood');
  canvas.fillRect(3, 3, 6, 6, 'wood-dark');
  canvas.fillRect(4, 4, 4, 4, 'glass');
  canvas.set(4, 4, 'white');
  canvas.set(5, 4, 'sky-light');
  canvas.vline(9, 12, 4, 'silver');
  canvas.set(9, 12, 'white');
  canvas.hline(0, 19, 12, 'wood-dark');
  return idle(canvas);
}

// A two tier stone fountain.
function fountain() {
  return idle(
    map([
      '....SS....',
      '...S..S...',
      '...HhhH...',
      '..HSSSSH..',
      '...hhhh...',
      '....hh....',
      '....hh....',
      '...hhhh...',
      'HHHHHHHHHH',
      'HSSBSSBSSH',
      'hHHHHHHHHh',
      '.hhhhhhhh.',
    ]),
  );
}

// Bathrobes on a rack, with slippers underneath. The robes hang empty.
function robeRack() {
  return idle(
    map([
      'oooooooo',
      '.wCwwCw.',
      '.wwwwww.',
      '.wwwwww.',
      '.CwwwwC.',
      '.CwSSwC.',
      '.CwwwwC.',
      '.CwwwwC.',
      '.CwwwwC.',
      '.CwwwwC.',
      '.CwwwwC.',
      '.CCCCCC.',
      'oooooooo',
      'd......d',
      'd......d',
      'd......d',
      'dCC..CCd',
      'dCC..CCd',
    ]),
  );
}

// On the wall.

function lantern() {
  return idle(
    map([
      '..k..',
      '.ooo.',
      'oyYyo',
      'oyYyo',
      'oyYyo',
      'oyYyo',
      '.ooo.',
      '..d..',
      '..d..',
    ]),
  );
}

// A framed lotus over water.
function zenArt() {
  return idle(
    map([
      'oooooooo',
      'owwwwwwo',
      'owwwSSwo',
      'owwSSSwo',
      'owwwrwwo',
      'owwrrrwo',
      'owLrrrLo',
      'owLLLLwo',
      'owBBBBwo',
      'oooooooo',
    ]),
  );
}

function candleShelf() {
  return idle(
    map([
      '..y...y.....',
      '..w...w..HH.',
      '..w...w.hhHh',
      'oooooooooooo',
      'd..........d',
    ]),
  );
}

export function spaProps() {
  return {
    'massage-table': massageTable(),
    'hot-tub': hotTub(),
    'lounge-chair': loungeChair(),
    'pedicure-chair': pedicureChair(),
    'foot-bath': footBath(),
    'towel-shelf': towelShelf(),
    bamboo: bamboo(),
    'candle-stand': candleStand(),
    'oil-cabinet': oilCabinet(),
    'sauna-door': saunaDoor(),
    fountain: fountain(),
    'robe-rack': robeRack(),
    lantern: lantern(),
    'zen-art': zenArt(),
    'candle-shelf': candleShelf(),
    clock: idle(clock()),
  };
}

export const spaGroup = {
  name: 'spa',
  draw() {
    return propSprites('spa', spaProps(), [[12, 7]]);
  },
};
