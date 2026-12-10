import { propSprites } from './office.mjs';
import {
  T,
  block,
  canvasOf,
  corkboard,
  legs,
  marks,
  sink,
  three,
  timeClock,
  twoLooks,
  wallClock,
} from './daycare.mjs';

// Props of the building's cleaning room, placed by the client on top of the bare room it shares
// with housekeeping (units/housekeeping/empty_day). The cleaning room keeps tools and products;
// it has no washers and no linen, which belong to the hotel's housekeeping. Looks: `idle` with
// the crew out, `busy` with the crew in (some tools taken off the rack). Every kind has three
// variants. The sizes match the cleaning-room Kind entries in
// packages/engine-cs/fixtures/client/interior.json.

function wheel(canvas, left, top, size = 3) {
  canvas.fillEllipse(left, top, size, size, 'charcoal');
  canvas.set(left + Math.floor(size / 2), top + Math.floor(size / 2), 'gray');
}

// A bottle of `tone` with a cap. `tall` is its height.
function bottle(canvas, left, base, width, tall, tone, cap = 'white') {
  canvas.fillRoundRect(left, base - tall, width, tall, 1, tone);
  canvas.fillRect(left + 1, base - tall - 1, Math.max(1, width - 2), 1, cap);
  canvas.fillRect(left + 1, base - Math.floor(tall / 2) - 1, Math.max(1, width - 2), 2, 'white');
  canvas.set(left, base - tall + 1, 'white');
}

function mop(canvas, x, top, length) {
  canvas.vline(x, top, length, 'wood');
  canvas.vline(x + 1, top, length, 'wood-dark');
  canvas.fillRoundRect(x - 2, top + length - 1, 6, 5, 2, 'cloud');
  canvas.fillRect(x - 1, top + length + 1, 1, 3, 'silver');
  canvas.fillRect(x + 1, top + length + 1, 1, 3, 'silver');
  canvas.fillRect(x - 1, top + length, 4, 1, 'white');
}

function broom(canvas, x, top, length) {
  canvas.vline(x, top, length, 'wood-light');
  canvas.vline(x + 1, top, length, 'wood');
  block(canvas, x - 2, top + length, 6, 3, T.mustard, 1);
  canvas.fillRect(x - 2, top + length + 3, 6, 3, 'mustard-dark');
  canvas.set(x - 1, top + length + 5, 'wood-dark');
  canvas.set(x + 2, top + length + 5, 'wood-dark');
}

function dustpan(canvas, x, top) {
  canvas.vline(x + 1, top, 4, 'charcoal');
  block(canvas, x - 1, top + 4, 5, 3, T.red, 1);
  canvas.set(x - 1, top + 6, 'cloth-red-dark');
}

function squeegee(canvas, x, top) {
  canvas.vline(x + 1, top, 11, 'silver');
  canvas.fillRect(x - 1, top + 11, 5, 2, 'cloth-blue');
  canvas.fillRect(x - 1, top + 13, 5, 1, 'charcoal');
}

// A rack with mops, brooms, a dustpan and a squeegee hanging from it, and a bucket below.
function toolRack(variant, busy) {
  const canvas = canvasOf(21, 30);
  if (variant === 0) {
    block(canvas, 0, 0, 21, 2, T.steel, 1);
    for (const x of [2, 18]) canvas.vline(x, 2, 1, 'gray-dark');
    if (!busy) mop(canvas, 3, 2, 14);
    broom(canvas, 8, 2, 13);
    dustpan(canvas, 12, 2);
    if (!busy) squeegee(canvas, 16, 2);
    block(canvas, 12, 20, 8, 7, T.mustard, 1);
    canvas.fillRect(13, 21, 6, 1, 'charcoal');
    canvas.hline(3, 29, 15, 'slate');
  } else if (variant === 1) {
    block(canvas, 0, 0, 21, 22, T.steel, 1);
    for (let y = 3; y < 21; y += 4) for (let x = 2; x < 20; x += 4) canvas.set(x, y, 'gray-dark');
    canvas.hline(1, 1, 19, 'silver');
    if (!busy) mop(canvas, 4, 3, 10);
    broom(canvas, 10, 3, 10);
    if (!busy) squeegee(canvas, 15, 5);
    dustpan(canvas, 17, 3);
    block(canvas, 1, 22, 19, 2, T.steel, 1);
    block(canvas, 4, 24, 13, 6, T.blue, 1);
    canvas.fillRect(5, 25, 11, 1, 'cloth-blue-dark');
  } else {
    canvas.vline(1, 0, 30, 'wood-dark');
    canvas.vline(19, 0, 30, 'wood-dark');
    block(canvas, 0, 0, 21, 2, T.wood, 1);
    block(canvas, 0, 12, 21, 2, T.wood, 1);
    if (!busy) mop(canvas, 5, 2, 15);
    broom(canvas, 10, 2, 16);
    dustpan(canvas, 14, 2);
    legs(canvas, [1, 19], 14, 16);
    block(canvas, 11, 22, 8, 8, T.red, 1);
    canvas.fillRect(12, 23, 6, 1, 'cloth-red-dark');
    if (!busy) squeegee(canvas, 15, 14);
  }
  return canvas;
}

function chemicalShelf(variant) {
  const canvas = canvasOf(21, 27);
  const tones = [T.steel, T.wood, T.paper][variant];
  canvas.vline(0, 0, 27, tones[1]);
  canvas.vline(20, 0, 27, tones[1]);
  canvas.hline(0, 0, 21, tones[0]);
  const boards = [8, 15, 22];
  for (const y of boards) {
    block(canvas, 0, y, 21, 2, tones, 0);
    canvas.hline(0, y, 21, tones[0]);
  }
  canvas.fillRect(0, 25, 21, 2, tones[2]);
  if (variant === 0) {
    bottle(canvas, 2, 8, 3, 6, 'cloth-red');
    bottle(canvas, 6, 8, 4, 7, 'cloth-blue');
    bottle(canvas, 12, 8, 3, 5, 'lamp');
    bottle(canvas, 16, 8, 3, 6, 'leaf');
    marks(canvas, [[2, 11, 5, 4, 'cloud'], [8, 12, 4, 3, 'white'], [14, 11, 5, 4, 'cloth-blue']]);
    marks(canvas, [[2, 17, 6, 5, 'cloud'], [9, 18, 4, 4, 'cloth-blue-light'], [14, 16, 5, 6, 'lamp']]);
  } else if (variant === 1) {
    canvas.fillRoundRect(2, 1, 5, 7, 2, 'cloth-blue');
    canvas.fillRect(3, 2, 1, 4, 'cloth-blue-light');
    canvas.fillRoundRect(9, 2, 5, 6, 2, 'lamp');
    canvas.fillRoundRect(15, 3, 4, 5, 1, 'cloth-red');
    marks(canvas, [[2, 10, 8, 5, 'cloud'], [11, 11, 7, 4, 'white']]);
    canvas.fillRect(3, 12, 6, 1, 'cloth-blue');
    bottle(canvas, 3, 22, 4, 6, 'leaf');
    bottle(canvas, 9, 22, 4, 5, 'cloth-red');
    bottle(canvas, 15, 22, 4, 6, 'cloth-blue');
  } else {
    marks(canvas, [[2, 3, 6, 5, 'cloud'], [9, 2, 5, 6, 'white'], [15, 4, 4, 4, 'cloud']]);
    canvas.fillRect(3, 5, 4, 1, 'cloth-blue');
    canvas.fillRect(10, 4, 3, 1, 'cloth-red');
    bottle(canvas, 3, 15, 3, 6, 'sky');
    bottle(canvas, 7, 15, 3, 7, 'dusk');
    bottle(canvas, 11, 15, 3, 6, 'leaf');
    bottle(canvas, 16, 15, 3, 7, 'cloth-red');
    marks(canvas, [[2, 17, 17, 5, 'cloud'], [3, 18, 4, 3, 'lamp'], [9, 18, 4, 3, 'sky-light'], [14, 18, 4, 3, 'leaf-light']]);
  }
  return canvas;
}

function supplyCabinet(variant) {
  const canvas = canvasOf(18, 30);
  const tones = [T.steel, T.mustard, T.blue][variant];
  block(canvas, 0, 0, 18, 30, tones, 1);
  canvas.fillRect(2, 2, 14, 17, tones[1]);
  canvas.fillRect(2, 2, 14, 1, tones[0]);
  canvas.vline(9, 2, 17, tones[2]);
  canvas.fillRect(7, 9, 1, 4, 'silver');
  canvas.fillRect(11, 9, 1, 4, 'silver');
  for (const x of [3, 12]) for (let y = 4; y < 8; y += 2) canvas.hline(x, y, 4, tones[2]);
  if (variant === 1) {
    for (let x = 2; x < 16; x += 4) canvas.fillRect(x, 17, 2, 2, 'charcoal');
  }
  canvas.fillRect(2, 21, 14, 7, 'charcoal');
  canvas.hline(2, 21, 14, 'slate');
  if (variant === 2) {
    marks(canvas, [[3, 23, 5, 4, 'white'], [9, 23, 6, 4, 'cloud']]);
    canvas.fillRect(4, 25, 3, 1, 'cloth-blue');
  } else {
    marks(canvas, [[3, 23, 4, 4, 'cloth-red'], [8, 24, 3, 3, 'white'], [12, 23, 3, 4, 'lamp']]);
  }
  canvas.hline(0, 29, 18, tones[2]);
  return canvas;
}

function drum(variant) {
  const canvas = canvasOf(11, 15);
  const tones = [T.blue, T.mustard, T.red][variant];
  block(canvas, 0, 1, 11, 14, tones, 2);
  canvas.fillEllipse(0, 0, 11, 3, tones[0]);
  canvas.fillEllipse(1, 0, 9, 2, tones[1]);
  canvas.hline(0, 4, 11, tones[2]);
  canvas.hline(0, 11, 11, tones[2]);
  canvas.fillRect(2, 6, 7, 4, 'white');
  if (variant === 0) {
    canvas.fillRect(3, 7, 5, 1, 'cloth-blue');
    canvas.fillRect(4, 8, 3, 1, 'sky');
  } else if (variant === 1) {
    canvas.fillRect(3, 7, 5, 1, 'charcoal');
    canvas.fillRect(3, 9, 5, 1, 'charcoal');
  } else {
    canvas.fillRect(5, 7, 1, 2, 'cloth-red');
    canvas.set(5, 9, 'cloth-red');
    canvas.fillRect(8, 2, 2, 1, 'silver');
  }
  return canvas;
}

function paperStock(variant) {
  const canvas = canvasOf(15, 14);
  if (variant === 0) {
    for (const [x, y] of [[0, 8], [8, 8], [4, 2]]) {
      block(canvas, x, y, 7, 6, T.wood, 1);
      canvas.fillRect(x + 1, y + 2, 5, 2, 'cloud');
      canvas.fillRect(x + 3, y + 1, 1, 4, 'wood-dark');
    }
    canvas.fillRect(2, 11, 3, 1, 'cloth-blue');
  } else if (variant === 1) {
    canvas.fillRect(0, 12, 15, 2, 'gray');
    canvas.hline(0, 12, 15, 'silver');
    for (let row = 0; row < 2; row++) {
      for (let i = 0; i < 3; i++) {
        const x = 1 + i * 5;
        const y = 1 + row * 6;
        canvas.fillRoundRect(x, y, 4, 5, 1, 'white');
        canvas.vline(x + 3, y, 5, 'cloud');
        canvas.set(x + 1, y + 2, 'silver');
      }
    }
    canvas.hline(0, 6, 15, 'silver');
  } else {
    block(canvas, 1, 6, 13, 8, T.paper, 1);
    canvas.fillRect(2, 8, 11, 1, 'silver');
    canvas.fillRect(2, 11, 11, 1, 'silver');
    block(canvas, 3, 1, 9, 5, T.paper, 1);
    canvas.fillRect(4, 3, 7, 1, 'cloth-blue-light');
    canvas.fillRect(6, 7, 3, 2, 'cloth-blue');
    canvas.fillRect(6, 12, 3, 1, 'cloth-blue');
  }
  return canvas;
}

function vacuum(variant) {
  const canvas = canvasOf(8, 20);
  const tones = [T.red, T.blue, T.mustard][variant];
  canvas.vline(5, 1, 10, 'charcoal');
  canvas.fillRect(3, 0, 4, 2, 'charcoal');
  canvas.fillRect(3, 0, 4, 1, 'slate');
  canvas.vline(6, 2, 8, 'slate');
  if (variant === 2) {
    block(canvas, 3, 9, 3, 7, T.dark, 1);
    block(canvas, 0, 16, 8, 3, tones, 1);
    canvas.fillRect(4, 11, 1, 2, 'lamp');
  } else {
    block(canvas, 2, 9, 5, 8, tones, 2);
    canvas.fillRect(3, 11, 2, 1, tones[0]);
    canvas.fillRect(3, 14, 3, 1, 'charcoal');
    block(canvas, 0, 16, 8, 3, T.dark, 1);
  }
  wheel(canvas, 0, 18, 2);
  wheel(canvas, 6, 18, 2);
  return canvas;
}

function janitorCart(variant) {
  const canvas = canvasOf(21, 17);
  if (variant === 0) {
    block(canvas, 0, 6, 15, 8, T.mustard, 2);
    canvas.fillRect(2, 8, 11, 4, 'charcoal');
    canvas.fillRoundRect(3, 5, 9, 5, 2, 'cloud');
    canvas.fillRect(5, 7, 5, 1, 'silver');
    canvas.hline(1, 6, 13, 'mustard-light');
    canvas.vline(17, 0, 14, 'wood');
    canvas.fillRoundRect(15, 8, 6, 6, 1, 'cloth-blue');
    canvas.fillRect(16, 9, 4, 1, 'sky-light');
    bottle(canvas, 1, 6, 2, 4, 'cloth-red');
    bottle(canvas, 11, 6, 2, 3, 'leaf');
  } else if (variant === 1) {
    canvas.vline(1, 4, 11, 'silver');
    canvas.vline(14, 4, 11, 'silver');
    block(canvas, 0, 4, 16, 2, T.blue, 1);
    block(canvas, 0, 9, 16, 2, T.blue, 1);
    marks(canvas, [[2, 1, 4, 3, 'white'], [8, 0, 3, 4, 'cloth-red'], [12, 2, 2, 2, 'lamp']]);
    marks(canvas, [[2, 6, 5, 3, 'cloud'], [9, 7, 5, 2, 'sky-light']]);
    canvas.fillRoundRect(3, 11, 9, 4, 1, 'charcoal');
    canvas.vline(18, 0, 15, 'wood');
    canvas.fillRoundRect(16, 9, 5, 6, 1, 'lamp');
    canvas.fillRect(17, 10, 3, 1, 'lamp-glow');
  } else {
    block(canvas, 0, 7, 21, 2, T.steel, 1);
    block(canvas, 1, 13, 19, 1, T.steel, 0);
    legs(canvas, [1, 19], 9, 4, 'gray-dark');
    canvas.fillRoundRect(2, 1, 7, 7, 1, 'cloth-blue');
    canvas.fillRect(3, 2, 5, 1, 'sky-light');
    canvas.fillRoundRect(11, 3, 8, 5, 1, 'lamp');
    canvas.fillRect(12, 4, 6, 1, 'lamp-glow');
    canvas.fillRect(3, 10, 7, 3, 'cloud');
    canvas.fillRect(12, 10, 6, 3, 'white');
  }
  wheel(canvas, 1, 14);
  wheel(canvas, 13, 14);
  return canvas;
}

function mopBucket(variant) {
  const canvas = canvasOf(11, 14);
  const tones = [T.mustard, T.blue, T.steel][variant];
  canvas.vline(8, 0, 8, 'wood');
  canvas.vline(9, 0, 8, 'wood-dark');
  canvas.fillRoundRect(6, 8, 5, 3, 1, 'cloud');
  if (variant === 2) {
    block(canvas, 0, 6, 8, 3, T.steel, 1);
    canvas.fillRect(1, 7, 6, 1, 'gray-dark');
    canvas.vline(1, 2, 4, 'silver');
    canvas.fillRect(1, 2, 4, 1, 'silver');
  }
  canvas.fillPolygon([[0, 8], [10, 8], [9, 13], [1, 13]], tones[2]);
  canvas.fillPolygon([[0, 8], [10, 8], [9, 12], [1, 12]], tones[1]);
  canvas.fillEllipse(0, 7, 10, 3, tones[0]);
  canvas.fillEllipse(1, 8, 8, 2, 'sky');
  if (variant === 1) wheel(canvas, 1, 12, 2);
  return canvas;
}

function wetFloorSign(variant) {
  const canvas = canvasOf(8, 12);
  if (variant === 0) {
    // A folding A-frame sign.
    canvas.fillPolygon([[2, 0], [6, 0], [8, 12], [0, 12]], 'mustard-dark');
    canvas.fillPolygon([[2, 0], [6, 0], [7, 11], [1, 11]], 'lamp');
    canvas.fillPolygon([[2, 0], [3, 0], [2, 11], [1, 11]], 'mustard-light');
    canvas.fillRect(3, 2, 2, 5, 'charcoal');
    canvas.fillRect(3, 8, 2, 2, 'charcoal');
    canvas.set(3, 2, 'white');
  } else if (variant === 1) {
    // A cone sign with two white bands.
    canvas.fillPolygon([[3, 0], [5, 0], [7, 10], [1, 10]], 'cloth-red');
    canvas.fillPolygon([[3, 0], [4, 0], [3, 10], [2, 10]], 'cloth-red-light');
    canvas.fillRect(3, 3, 2, 1, 'white');
    canvas.fillRect(2, 6, 4, 2, 'white');
    block(canvas, 0, 10, 8, 2, T.dark, 1);
  } else {
    // A flat plate on a post with a cross foot.
    canvas.fillRoundRect(0, 0, 8, 7, 1, 'leaf-dark');
    canvas.fillRoundRect(1, 1, 6, 5, 1, 'leaf');
    canvas.fillRect(3, 2, 2, 2, 'white');
    canvas.fillRect(3, 4, 2, 1, 'white');
    canvas.vline(3, 7, 4, 'gray');
    canvas.vline(4, 7, 4, 'slate');
    canvas.fillRect(0, 10, 8, 2, 'charcoal');
    canvas.hline(1, 10, 6, 'slate');
  }
  return canvas;
}

function floorScrubber(variant) {
  const canvas = canvasOf(18, 15);
  const tones = [T.blue, T.mustard, T.red][variant];
  canvas.vline(13, 0, 8, 'charcoal');
  canvas.fillRect(11, 0, 5, 2, 'charcoal');
  canvas.fillRect(11, 0, 5, 1, 'slate');
  canvas.vline(12, 2, 6, 'slate');
  block(canvas, 1, 5, 12, 6, tones, 2);
  canvas.fillRect(3, 6, 6, 3, tones[0]);
  canvas.fillRect(4, 7, 4, 1, 'white');
  canvas.fillRect(10, 7, 1, 2, 'lamp-glow');
  block(canvas, 0, 11, 18, 2, T.dark, 1);
  canvas.fillRect(1, 13, 16, 2, 'cloth-blue-dark');
  canvas.hline(1, 13, 16, 'ink');
  wheel(canvas, 13, 11, 4);
  if (variant === 2) canvas.fillRect(2, 5, 3, 1, 'cloth-red-light');
  return canvas;
}

function detergentShelf(variant) {
  const canvas = canvasOf(17, 8);
  const board = [T.wood, T.steel, T.paper][variant];
  block(canvas, 0, 6, 17, 2, board, 1);
  canvas.hline(0, 6, 17, board[0]);
  if (variant === 0) {
    bottle(canvas, 1, 6, 3, 5, 'cloth-blue');
    bottle(canvas, 5, 6, 3, 6, 'cloth-red');
    bottle(canvas, 9, 6, 3, 4, 'leaf');
    bottle(canvas, 13, 6, 3, 5, 'lamp');
  } else if (variant === 1) {
    canvas.fillRoundRect(1, 1, 5, 5, 1, 'cloth-blue');
    canvas.fillRect(2, 2, 1, 3, 'cloth-blue-light');
    canvas.fillRoundRect(7, 2, 4, 4, 1, 'white');
    canvas.fillRect(8, 3, 2, 1, 'cloth-red');
    canvas.fillRoundRect(12, 0, 4, 6, 1, 'lamp');
  } else {
    marks(canvas, [[1, 2, 5, 4, 'cloud'], [7, 1, 4, 5, 'white'], [12, 3, 4, 3, 'sky-light']]);
    canvas.fillRect(2, 3, 3, 1, 'cloth-blue');
    canvas.fillRect(8, 2, 2, 1, 'cloth-red');
  }
  return canvas;
}

function calendar(variant) {
  const canvas = canvasOf(8, 11);
  if (variant === 0) {
    block(canvas, 0, 0, 8, 11, T.paper, 1);
    canvas.fillRect(0, 0, 8, 3, 'cloth-red');
    canvas.set(2, 0, 'silver');
    canvas.set(5, 0, 'silver');
    for (let y = 4; y < 10; y += 2) for (let x = 1; x < 7; x += 2) canvas.set(x, y, 'slate');
  } else if (variant === 1) {
    block(canvas, 0, 0, 8, 11, T.paper, 1);
    canvas.fillRect(0, 0, 8, 2, 'cloth-blue');
    canvas.fillRect(2, 3, 4, 4, 'white');
    canvas.fillRect(3, 4, 2, 2, 'charcoal');
    canvas.fillRect(1, 8, 6, 1, 'silver');
  } else {
    block(canvas, 0, 0, 8, 11, T.wood, 1);
    canvas.fillRect(1, 1, 6, 4, 'sky-light');
    canvas.fillRect(1, 3, 6, 2, 'leaf');
    canvas.fillRect(1, 6, 6, 4, 'white');
    for (let x = 1; x < 7; x += 2) canvas.set(x, 8, 'slate');
  }
  return canvas;
}

export function cleaningProps() {
  return {
    'tool-rack': three(twoLooks(toolRack)),
    'chemical-shelf': three(chemicalShelf),
    'supply-cabinet': three(supplyCabinet),
    drum: three(drum),
    'paper-stock': three(paperStock),
    vacuum: three(vacuum),
    sink: three(sink),
    'janitor-cart': three(janitorCart),
    'mop-bucket': three(mopBucket),
    'wet-floor-sign': three(wetFloorSign),
    'floor-scrubber': three(floorScrubber),
    'time-clock': three(timeClock),
    'detergent-shelf': three(detergentShelf),
    corkboard: three(corkboard),
    calendar: three(calendar),
    clock: three(wallClock),
  };
}

export const cleaningGroup = {
  name: 'cleaning',
  draw() {
    return propSprites('cleaning', cleaningProps(), [[18, 11]]);
  },
};
