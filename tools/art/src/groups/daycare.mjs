import { PixelCanvas } from '../canvas.mjs';
import { clock, legend, propSprites } from './office.mjs';

// Daycare props, placed by the client on top of the bare room units/daycare/empty_day: small
// tables, mats, toys and cubbies in bright primary colors. Every prop has one `idle` look. No
// prop draws a person, a baby or a doll; the children walk in as people. The sizes here must
// match InteriorSpecs.Daycare in apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

function map(rows) {
  const width = Math.max(...rows.map((row) => row.length));
  const canvas = new PixelCanvas(width, rows.length);
  canvas.drawMap(0, 0, rows, legend);
  return canvas;
}

function idle(canvas) {
  return { idle: canvas };
}

const BRIGHT = ['cloth-red', 'lamp', 'leaf', 'sky', 'cloth-blue', 'dusk'];

// A low table with crayons and a sheet of paper, and a tiny chair on each side.
function kidsTable() {
  const canvas = new PixelCanvas(18, 9);
  canvas.hline(4, 3, 10, 'wood-light');
  canvas.hline(4, 4, 10, 'wood');
  canvas.vline(5, 5, 4, 'wood-dark');
  canvas.vline(12, 5, 4, 'wood-dark');
  canvas.set(6, 2, 'cloth-red');
  canvas.set(7, 2, 'lamp');
  canvas.set(8, 2, 'cloth-blue');
  canvas.hline(10, 2, 2, 'white');
  canvas.set(11, 2, 'leaf');
  // Left chair (red) and right chair (blue).
  canvas.vline(0, 1, 4, 'cloth-red');
  canvas.hline(0, 5, 3, 'cloth-red');
  canvas.vline(0, 6, 3, 'ink');
  canvas.vline(2, 6, 3, 'ink');
  canvas.vline(17, 1, 4, 'cloth-blue');
  canvas.hline(15, 5, 3, 'cloth-blue');
  canvas.vline(15, 6, 3, 'ink');
  canvas.vline(17, 6, 3, 'ink');
  return idle(canvas);
}

// Foam mat tiles with two letter blocks on top.
function playMat() {
  return idle(
    map([
      '..rr.........bb.....',
      '..rr....yy...bb.....',
      'rrrryyyyLLLLBBBBrrrr',
      'uuuuyyyyDDDDbbbbuuuu',
    ]),
  );
}

function rockingHorse() {
  return idle(
    map([
      '.......oo...',
      '......ollo..',
      '.....olkloo.',
      '..oo.oooooo.',
      '.ooooooooo..',
      '.oorrrrooo..',
      '..oooooooo..',
      '..d.d..d.d..',
      '.dddddddddd.',
      'dd........dd',
    ]),
  );
}

// A toy slide: ladder on the left, a yellow chute sloping down to the right.
function slide() {
  const canvas = new PixelCanvas(18, 12);
  canvas.hline(0, 2, 5, 'cloth-red');
  canvas.vline(0, 3, 9, 'silver');
  canvas.vline(3, 3, 9, 'silver');
  for (let y = 4; y < 12; y += 2) canvas.hline(1, y, 2, 'gray');
  canvas.vline(4, 3, 3, 'silver');
  for (let x = 5; x < 18; x++) {
    const y = 2 + Math.floor(((x - 5) * 8) / 12);
    canvas.set(x, y, 'lamp-glow');
    canvas.set(x, y + 1, 'lamp');
  }
  canvas.vline(6, 4, 8, 'silver');
  return idle(canvas);
}

function cot() {
  return idle(
    map([
      '.www............',
      'wwwwbbbbbbbbbbbb',
      'wwwwbBbBbBbBbBbb',
      'vvvvvvvvvvvvvvvv',
      'v..............v',
      'k..............k',
    ]),
  );
}

function toyBox() {
  return idle(
    map([
      '.yy..bb...',
      '.yy.bbbb..',
      'kkkkkkkkkk',
      'rrrrrrrrrr',
      'rYYYYYYYYr',
      'rrrrrrrrrr',
      'dd......dd',
    ]),
  );
}

function blockStack() {
  return idle(map(['..yy..', '..yy..', '.rrbb.', '.rrbb.', 'bbyyLL', 'bbyyLL']));
}

// A stuffed bear sitting up: a toy, not a person.
function teddy() {
  return idle(map(['oo..oo', 'llllll', 'lkllkl', '.lkkl.', 'olCClo', 'olCClo', 'oo..oo']));
}

function cubbyShelf() {
  const canvas = new PixelCanvas(16, 16);
  canvas.fillRect(0, 0, 16, 16, 'wood');
  canvas.strokeRect(0, 0, 16, 16, 'wood-dark');
  let color = 0;
  for (let row = 0; row < 3; row++) {
    for (let col = 0; col < 3; col++) {
      const x = 1 + col * 5;
      const y = 1 + row * 5;
      canvas.fillRect(x, y, 4, 4, 'wood-dark');
      canvas.hline(x, y + 1, 4, 'cloud');
      canvas.fillRect(x, y + 2, 4, 2, BRIGHT[color % BRIGHT.length]);
      color++;
    }
  }
  for (const p of [5, 10]) {
    canvas.vline(p, 1, 14, 'wood-light');
    canvas.hline(1, p, 14, 'wood-light');
  }
  return idle(canvas);
}

function pictureBooks() {
  const canvas = new PixelCanvas(12, 16);
  canvas.fillRect(0, 0, 12, 16, 'wood-dark');
  for (const y of [0, 5, 10, 15]) canvas.hline(0, y, 12, 'wood');
  canvas.vline(0, 0, 16, 'wood');
  canvas.vline(11, 0, 16, 'wood');
  const heights = [4, 3, 4, 3, 4, 2, 4, 3, 4, 3];
  let color = 0;
  for (let shelf = 0; shelf < 3; shelf++) {
    const base = 4 + shelf * 5;
    for (let i = 0; i < 10; i++) {
      const h = heights[(i + shelf * 3) % heights.length];
      const tint = BRIGHT[(color++ + shelf) % BRIGHT.length];
      canvas.vline(1 + i, base - h + 1, h, tint);
    }
  }
  return idle(canvas);
}

function toyKitchen() {
  return idle(
    map([
      '..vvv.........',
      '.vkkkv....v...',
      '.vkkkv....v.vv',
      '..vvv.....v...',
      'vvvvvvvvvvvvvv',
      'bbbbbbbbbBBBBb',
      'bwwwwwwbbBBBBb',
      'bwGGGGwbbbbbbb',
      'bwGGGGwbbyyyyb',
      'bwGGGGwbbyyyyb',
      'bwwwwwwbbyyyyb',
      'bvvvvvvbbbbbbb',
      'bbbbbbbbbbbbbb',
      'kk........kk..',
    ]),
  );
}

function easel() {
  const canvas = new PixelCanvas(10, 15);
  canvas.fillRect(0, 0, 10, 10, 'wood');
  canvas.fillRect(1, 1, 8, 8, 'white');
  canvas.drawMap(
    1,
    1,
    [
      '..yy....',
      '.yyyy..r',
      '..yy..rr',
      '.....rrr',
      '.LL..rrr',
      'LLLL.bbb',
      'LLLL.bbb',
      'DDDD.bbb',
    ].map((row) => row),
    legend,
  );
  canvas.hline(0, 10, 10, 'wood-light');
  canvas.set(2, 9, 'cloth-red');
  canvas.set(4, 9, 'lamp');
  canvas.set(6, 9, 'cloth-blue');
  canvas.vline(1, 11, 4, 'wood-dark');
  canvas.vline(8, 11, 4, 'wood-dark');
  canvas.vline(4, 11, 4, 'wood-dark');
  return idle(canvas);
}

// A row of hooks with three small coats, over a bench with two pairs of boots.
function coatBench() {
  const canvas = new PixelCanvas(16, 16);
  canvas.hline(0, 0, 16, 'wood-light');
  canvas.hline(0, 1, 16, 'wood');
  [
    [1, 'cloth-red'],
    [6, 'cloth-blue'],
    [11, 'lamp'],
  ].forEach(([left, color]) => {
    canvas.set(left + 1, 1, 'silver');
    canvas.set(left + 2, 1, 'silver');
    canvas.drawMap(left, 2, ['.cc.', 'cccc', 'cccc', 'cccc', 'cccc', 'cccc', 'cccc'], { c: color });
    canvas.vline(left + 1, 3, 5, color === 'lamp' ? 'lamp-glow' : 'white');
  });
  canvas.hline(0, 11, 16, 'wood-light');
  canvas.hline(0, 12, 16, 'wood');
  canvas.vline(1, 13, 3, 'wood-dark');
  canvas.vline(14, 13, 3, 'wood-dark');
  canvas.drawMap(4, 14, ['kk.kk', 'kk.kk'], legend);
  canvas.drawMap(
    9,
    14,
    ['bb.bb', 'bb.bb'].map((row) => row),
    legend,
  );
  return idle(canvas);
}

function paper(canvas, left, top, width, height, ink, accent) {
  canvas.fillRect(left, top, width, height, 'white');
  canvas.hline(left + 1, top + 1, width - 2, ink);
  canvas.set(left + 1, top + height - 2, accent);
  canvas.set(left + width - 2, top + height - 2, ink);
  canvas.set(left + 1, top, 'silver');
}

function kidsDrawings() {
  const canvas = new PixelCanvas(14, 8);
  paper(canvas, 0, 1, 4, 5, 'cloth-red', 'leaf');
  paper(canvas, 5, 0, 5, 7, 'cloth-blue', 'lamp');
  paper(canvas, 11, 2, 3, 5, 'leaf', 'cloth-red');
  canvas.set(7, 3, 'lamp');
  canvas.hline(6, 4, 3, 'leaf');
  canvas.set(2, 3, 'cloth-blue');
  return idle(canvas);
}

function alphabetBanner() {
  const canvas = new PixelCanvas(19, 5);
  canvas.hline(0, 0, 19, 'silver');
  const letters = [
    ['.w.', 'w.w', 'www', 'w.w'],
    ['ww.', 'w.w', 'ww.', 'www'],
    ['.ww', 'w..', 'w..', '.ww'],
    ['ww.', 'w.w', 'w.w', 'ww.'],
    ['www', 'ww.', 'ww.', 'www'],
  ];
  letters.forEach((glyph, index) => {
    const left = index * 4;
    canvas.fillRect(left, 1, 3, 4, BRIGHT[index % BRIGHT.length]);
    canvas.drawMap(left, 1, glyph, legend);
  });
  return idle(canvas);
}

function bunting() {
  const canvas = new PixelCanvas(17, 4);
  canvas.hline(0, 0, 17, 'ink');
  [1, 5, 9, 13].forEach((left, index) => {
    const color = BRIGHT[index % BRIGHT.length];
    canvas.hline(left, 1, 3, color);
    canvas.hline(left, 2, 3, color);
    canvas.set(left + 1, 3, color);
  });
  return idle(canvas);
}

function rainbow() {
  const canvas = new PixelCanvas(14, 7);
  const bands = ['cloth-red', 'dusk', 'lamp', 'leaf', 'sky'];
  for (let y = 0; y < 7; y++) {
    for (let x = 0; x < 14; x++) {
      const dist = Math.hypot(x + 0.5 - 7, y + 0.5 - 7);
      if (dist > 7 || dist < 2) continue;
      canvas.set(x, y, bands[Math.min(4, Math.floor(7 - dist))]);
    }
  }
  canvas.drawMap(0, 5, ['.ww', 'www'], legend);
  canvas.drawMap(11, 5, ['ww.', 'www'], legend);
  return idle(canvas);
}

export function daycareProps() {
  return {
    'kids-table': kidsTable(),
    'play-mat': playMat(),
    'rocking-horse': rockingHorse(),
    slide: slide(),
    cot: cot(),
    'toy-box': toyBox(),
    'block-stack': blockStack(),
    teddy: teddy(),
    'cubby-shelf': cubbyShelf(),
    'picture-books': pictureBooks(),
    'toy-kitchen': toyKitchen(),
    easel: easel(),
    'coat-bench': coatBench(),
    'kids-drawings': kidsDrawings(),
    'alphabet-banner': alphabetBanner(),
    bunting: bunting(),
    rainbow: rainbow(),
    clock: idle(clock()),
  };
}

export const daycareGroup = {
  name: 'daycare',
  draw() {
    return propSprites('daycare', daycareProps(), [[12, 7]]);
  },
};
