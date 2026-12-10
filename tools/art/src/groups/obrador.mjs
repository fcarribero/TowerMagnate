import { propSprites } from './office.mjs';
import {
  T,
  block,
  canvasOf,
  legs,
  lockers,
  marks,
  three,
  timeClock,
  twoLooks,
  wallClock,
} from './daycare.mjs';

// Props of the obrador, the site workshop, placed by the client on top of the bare room it
// shares with housekeeping (units/housekeeping/empty_day): benches, materials, tools and
// safety gear. Looks: `idle` with the crew out of the room, `busy` with the crew in (vests and
// hard hats taken, tools off the board). Every kind has three variants. No prop draws a worker;
// the crew are simulated people. The sizes match the obrador Kind entries in
// packages/engine-cs/fixtures/client/interior.json.

function wheel(canvas, left, top, size = 3) {
  canvas.fillEllipse(left, top, size, size, 'charcoal');
  canvas.set(left + Math.floor(size / 2), top + Math.floor(size / 2), 'gray');
}

function workbench(variant) {
  const canvas = canvasOf(30, 15);
  if (variant === 0) {
    block(canvas, 0, 5, 30, 3, T.wood, 1);
    block(canvas, 1, 8, 6, 7, T.wood, 1);
    legs(canvas, [27, 28], 8, 7);
    canvas.fillRect(8, 8, 18, 1, 'wood-dark');
    canvas.fillRect(2, 10, 4, 3, 'wood-dark');
    canvas.fillRect(3, 11, 2, 1, 'silver');
    block(canvas, 22, 2, 5, 3, T.red, 1);
    canvas.fillRect(24, 0, 1, 2, 'gray');
    canvas.hline(21, 0, 4, 'silver');
    canvas.fillRect(9, 4, 8, 1, 'silver');
  } else if (variant === 1) {
    block(canvas, 0, 4, 30, 2, T.steel, 1);
    canvas.fillRect(1, 3, 28, 1, 'wood-light');
    legs(canvas, [2, 27], 6, 9, 'gray-dark');
    block(canvas, 2, 10, 26, 2, T.steel, 1);
    canvas.hline(2, 14, 26, 'slate');
    marks(canvas, [[5, 8, 4, 2, 'cloth-blue'], [18, 8, 6, 2, 'cloth-red']]);
    canvas.fillRect(10, 1, 6, 2, 'lamp');
    canvas.fillRect(11, 0, 4, 1, 'mustard-dark');
  } else {
    block(canvas, 0, 5, 30, 3, T.wood, 1);
    block(canvas, 0, 8, 3, 7, T.wood, 1);
    block(canvas, 27, 8, 3, 7, T.wood, 1);
    canvas.hline(3, 11, 24, 'wood-dark');
    canvas.fillRect(5, 3, 12, 2, 'wood-light');
    canvas.fillRect(5, 3, 12, 1, 'white');
    canvas.fillRect(19, 1, 6, 4, 'silver');
    canvas.fillRect(21, 0, 3, 1, 'gray');
    canvas.fillRect(25, 3, 3, 2, 'wood');
    canvas.fillRect(26, 1, 1, 2, 'gray');
    canvas.fillRect(25, 1, 3, 1, 'slate');
  }
  return canvas;
}

function wheelbarrow(variant) {
  const canvas = canvasOf(21, 11);
  const tones = [T.mustard, T.blue, T.red][variant];
  canvas.fillPolygon([[4, 1], [16, 1], [13, 8], [6, 8]], tones[2]);
  canvas.fillPolygon([[4, 1], [16, 1], [14, 6], [5, 6]], tones[1]);
  canvas.hline(4, 1, 12, tones[0]);
  if (variant === 0) {
    marks(canvas, [[7, 0, 4, 1, 'concrete'], [11, 0, 3, 1, 'concrete-light']]);
  } else if (variant === 1) {
    canvas.fillEllipse(6, -1, 8, 3, 'wood-light');
  }
  canvas.fillRect(13, 3, 8, 1, 'wood');
  canvas.fillRect(0, 4, 5, 1, 'wood');
  canvas.fillRect(1, 5, 1, 4, 'wood-dark');
  canvas.fillRect(5, 5, 1, 4, 'wood-dark');
  canvas.hline(1, 9, 5, 'wood-dark');
  wheel(canvas, 14, 6, 5);
  return canvas;
}

function lumberPile(variant) {
  const canvas = canvasOf(27, 9);
  if (variant === 0) {
    for (let i = 0; i < 3; i++) {
      const y = i * 3;
      block(canvas, i === 1 ? 1 : 0, y, i === 1 ? 25 : 27, 3, T.wood, 1);
      canvas.hline(3, y + 1, 10, 'wood-light');
      canvas.set(24, y + 1, 'wood-dark');
    }
  } else if (variant === 1) {
    for (let row = 0; row < 2; row++) {
      for (let i = 0; i < 6 - row; i++) {
        const x = row * 2 + i * 4;
        canvas.fillEllipse(x, row * 4, 5, 5, 'wood-dark');
        canvas.fillEllipse(x + 1, row * 4 + 1, 3, 3, 'wood-light');
        canvas.set(x + 2, row * 4 + 2, 'wood');
      }
    }
    canvas.hline(2, 8, 23, 'wood-dark');
  } else {
    for (let i = 0; i < 3; i++) {
      block(canvas, 0, i * 3, 27, 3, T.steel, 1);
      for (let x = 2; x < 26; x += 5) canvas.set(x, i * 3 + 1, 'gray-dark');
    }
    canvas.fillRect(4, 0, 1, 9, 'cloth-red');
    canvas.fillRect(22, 0, 1, 9, 'cloth-red');
  }
  return canvas;
}

function sawhorse(variant) {
  const canvas = canvasOf(18, 11);
  if (variant === 0) {
    block(canvas, 0, 0, 18, 3, T.wood, 1);
    canvas.fillPolygon([[3, 3], [5, 3], [3, 11], [1, 11]], 'wood-dark');
    canvas.fillPolygon([[13, 3], [15, 3], [17, 11], [15, 11]], 'wood-dark');
    canvas.hline(3, 7, 12, 'wood');
  } else if (variant === 1) {
    block(canvas, 0, 0, 18, 2, T.mustard, 1);
    canvas.fillPolygon([[2, 2], [4, 2], [4, 11], [2, 11]], 'mustard-dark');
    canvas.fillPolygon([[14, 2], [16, 2], [16, 11], [14, 11]], 'mustard-dark');
    canvas.hline(4, 6, 10, 'mustard');
    canvas.fillRect(1, 10, 5, 1, 'charcoal');
    canvas.fillRect(13, 10, 5, 1, 'charcoal');
  } else {
    block(canvas, 0, 0, 18, 2, T.steel, 1);
    for (const x of [3, 12]) {
      canvas.fillPolygon([[x, 2], [x + 3, 2], [x + 4, 11], [x + 2, 11]], 'gray');
      canvas.fillPolygon([[x + 3, 2], [x, 2], [x - 1, 11], [x + 1, 11]], 'slate');
    }
    canvas.fillRect(5, 5, 8, 1, 'cloth-red');
    canvas.fillRect(7, 6, 4, 1, 'white');
  }
  return canvas;
}

function cones(variant) {
  const canvas = canvasOf(6, 9);
  if (variant === 0) {
    canvas.fillPolygon([[2, 0], [4, 0], [5, 7], [1, 7]], 'dusk');
    canvas.fillRect(2, 3, 2, 2, 'white');
    canvas.set(2, 1, 'mustard-light');
    block(canvas, 0, 7, 6, 2, T.dark, 1);
  } else if (variant === 1) {
    canvas.fillPolygon([[2, 1], [4, 1], [6, 7], [0, 7]], 'lamp');
    canvas.fillRect(2, 3, 2, 1, 'white');
    canvas.fillRect(1, 5, 4, 1, 'white');
    canvas.fillRect(0, 7, 6, 2, 'charcoal');
    canvas.set(2, 1, 'lamp-glow');
  } else {
    canvas.fillPolygon([[2, 0], [4, 0], [5, 6], [1, 6]], 'cloth-red');
    canvas.fillRect(2, 2, 2, 1, 'white');
    canvas.fillRect(1, 4, 4, 1, 'white');
    canvas.set(2, 0, 'cloth-red-light');
    canvas.fillRect(0, 6, 6, 3, 'cloth-red-dark');
    canvas.hline(0, 6, 6, 'cloth-red');
  }
  return canvas;
}

function vest(canvas, left, top, tones, hung = true) {
  canvas.fillRect(left + 2, top - 1, 2, 1, 'silver');
  block(canvas, left, top, 6, 9, tones, 2);
  canvas.fillRect(left + 2, top, 2, 2, 'clear');
  canvas.fillRect(left, top + 4, 6, 1, 'silver');
  canvas.fillRect(left, top + 6, 6, 1, 'white');
  if (!hung) canvas.fillRect(left, top, 6, 9, 'clear');
}

// A rail with safety vests, over a shelf of boots.
function uniformRack(variant, busy) {
  const canvas = canvasOf(24, 27);
  const vestTones = [T.mustard, T.red, T.blue];
  if (variant === 0) {
    canvas.fillRect(0, 0, 24, 2, 'gray');
    canvas.hline(0, 0, 24, 'silver');
    canvas.vline(0, 2, 25, 'gray');
    canvas.vline(23, 2, 25, 'gray');
    [2, 9, 16].forEach((x, i) => {
      if (busy && i !== 1) return;
      vest(canvas, x, 4, vestTones[0]);
    });
    block(canvas, 0, 16, 24, 2, T.steel, 1);
    if (!busy) {
      block(canvas, 3, 19, 6, 6, T.dark, 1);
      block(canvas, 14, 19, 6, 6, T.dark, 1);
    }
    block(canvas, 0, 24, 24, 2, T.steel, 1);
  } else if (variant === 1) {
    canvas.fillRect(0, 0, 24, 2, 'wood');
    canvas.hline(0, 0, 24, 'wood-light');
    legs(canvas, [0, 1, 22, 23], 2, 25);
    [3, 9, 15].forEach((x, i) => {
      if (busy && i !== 0) return;
      vest(canvas, x, 4, i === 1 ? T.red : T.mustard);
    });
    block(canvas, 1, 18, 22, 2, T.wood, 1);
    if (!busy) {
      block(canvas, 4, 20, 7, 5, T.wood, 1);
      canvas.fillRect(5, 22, 5, 1, 'wood-dark');
    }
  } else {
    canvas.fillRect(2, 0, 20, 2, 'slate');
    canvas.vline(12, 2, 24, 'gray');
    canvas.vline(11, 2, 24, 'slate');
    canvas.fillEllipse(5, 24, 14, 3, 'slate');
    canvas.hline(8, 24, 8, 'gray');
    if (!busy) {
      vest(canvas, 1, 4, T.blue);
      vest(canvas, 17, 4, T.mustard);
    } else {
      vest(canvas, 17, 4, T.mustard);
    }
    if (!busy) canvas.fillRect(4, 14, 5, 3, 'cloth-blue');
  }
  return canvas;
}

function toolChest(variant) {
  const canvas = canvasOf(18, 18);
  if (variant === 0) {
    block(canvas, 0, 0, 18, 18, T.red, 1);
    for (let i = 0; i < 4; i++) {
      canvas.fillRect(1, 5 + i * 3, 16, 2, 'cloth-red');
      canvas.hline(1, 5 + i * 3, 16, 'cloth-red-light');
      canvas.fillRect(7, 6 + i * 3, 4, 1, 'silver');
    }
    canvas.fillRect(0, 1, 18, 3, 'cloth-red-dark');
    canvas.hline(0, 0, 18, 'cloth-red-light');
    canvas.fillRect(1, 15, 3, 3, 'charcoal');
    canvas.fillRect(14, 15, 3, 3, 'charcoal');
  } else if (variant === 1) {
    canvas.fillRoundRect(6, 0, 6, 4, 2, 'clear');
    canvas.strokeRect(5, 1, 8, 4, 'gray-dark');
    block(canvas, 0, 4, 18, 14, T.steel, 1);
    canvas.fillRect(1, 8, 16, 1, 'gray-dark');
    canvas.fillRect(7, 6, 4, 3, 'silver');
    canvas.fillRect(8, 7, 2, 1, 'gray-dark');
    canvas.fillRect(2, 11, 14, 5, 'slate');
    marks(canvas, [[3, 12, 3, 3, 'lamp'], [7, 12, 3, 3, 'cloth-red'], [11, 12, 4, 3, 'cloth-blue']]);
  } else {
    block(canvas, 0, 4, 18, 14, T.wood, 1);
    canvas.fillRect(1, 5, 16, 3, 'wood-dark');
    canvas.hline(1, 5, 16, 'wood');
    canvas.fillRect(0, 10, 18, 1, 'gray');
    canvas.fillRect(0, 14, 18, 1, 'gray');
    canvas.strokeRect(6, 0, 6, 5, 'gray-dark');
    canvas.fillRect(8, 11, 2, 2, 'lamp');
    canvas.fillRect(2, 1, 3, 4, 'wood-light');
    canvas.fillRect(13, 2, 3, 3, 'silver');
  }
  return canvas;
}

function ladder(variant) {
  const canvas = canvasOf(11, 30);
  if (variant === 0) {
    canvas.vline(1, 0, 30, 'wood-light');
    canvas.vline(2, 0, 30, 'wood');
    canvas.vline(8, 0, 30, 'wood-light');
    canvas.vline(9, 0, 30, 'wood');
    for (let y = 2; y < 30; y += 4) canvas.fillRect(3, y, 5, 1, 'wood-dark');
  } else if (variant === 1) {
    canvas.fillPolygon([[2, 0], [4, 0], [2, 30], [0, 30]], 'silver');
    canvas.fillPolygon([[6, 0], [8, 0], [11, 30], [9, 30]], 'gray');
    for (let y = 4; y < 28; y += 5) {
      const left = 2 - Math.round((y * 2) / 30);
      const right = 7 + Math.round((y * 2) / 30);
      canvas.fillRect(left + 1, y, Math.max(1, right - left - 1), 1, 'gray-dark');
    }
    canvas.fillRect(2, 0, 6, 2, 'cloth-red');
  } else {
    canvas.vline(1, 0, 30, 'lamp');
    canvas.vline(2, 0, 30, 'mustard');
    canvas.vline(8, 0, 30, 'lamp');
    canvas.vline(9, 0, 30, 'mustard');
    for (let y = 3; y < 30; y += 4) canvas.fillRect(3, y, 5, 2, 'silver');
    canvas.fillRect(0, 28, 3, 2, 'charcoal');
    canvas.fillRect(8, 28, 3, 2, 'charcoal');
  }
  return canvas;
}

function cementBags(variant) {
  const canvas = canvasOf(18, 11);
  const tones = [T.stone, [ 'wood-light', 'concrete-light', 'concrete' ], T.paper][variant];
  const bag = (x, y, w, h) => {
    block(canvas, x, y, w, h, tones, 2);
    canvas.fillRect(x + 1, y + 2, w - 2, 1, tones[2]);
    if (variant === 2) canvas.fillRect(x + 1, y + 3, w - 2, 2, 'cloth-blue');
    else if (variant === 0) canvas.fillRect(x + 2, y + 3, w - 4, 2, 'white');
    else canvas.fillRect(x + 2, y + 4, w - 4, 1, 'wood-dark');
  };
  bag(0, 5, 9, 6);
  bag(9, 5, 9, 6);
  bag(4, 0, 10, 6);
  return canvas;
}

function paintCans(variant) {
  const canvas = canvasOf(12, 8);
  const can = (x, y, w, h, tone) => {
    block(canvas, x, y, w, h, [tone === 'sky' ? 'sky-light' : 'white', tone, 'charcoal'], 1);
    canvas.fillRect(x, y, w, 1, 'silver');
    canvas.fillRect(x + 1, y + 2, w - 2, 2, tone);
    canvas.fillRect(x + 1, y + 4, w - 2, 1, 'cloud');
  };
  if (variant === 0) {
    can(0, 4, 5, 4, 'cloth-red');
    can(6, 4, 5, 4, 'cloth-blue');
    can(3, 0, 5, 4, 'leaf');
  } else if (variant === 1) {
    can(0, 0, 8, 8, 'cloth-blue');
    canvas.fillRect(1, 5, 6, 2, 'white');
    can(8, 4, 4, 4, 'lamp');
  } else {
    can(0, 3, 5, 5, 'lamp');
    can(5, 4, 5, 4, 'cloth-red');
    canvas.vline(10, 0, 4, 'wood');
    canvas.fillRect(9, 0, 3, 2, 'cloud');
    canvas.set(10, 0, 'cloth-red');
  }
  return canvas;
}

function drill(variant) {
  const canvas = canvasOf(11, 9);
  if (variant === 0) {
    // A pistol drill: body on top, grip below, chuck at the front.
    block(canvas, 1, 0, 8, 4, T.mustard, 2);
    canvas.fillRect(8, 1, 3, 2, 'silver');
    canvas.fillRect(10, 1, 1, 2, 'gray');
    canvas.fillRect(0, 1, 2, 2, 'charcoal');
    block(canvas, 2, 4, 3, 5, T.dark, 1);
    block(canvas, 1, 7, 6, 2, T.dark, 1);
    canvas.fillRect(5, 3, 1, 2, 'silver');
    canvas.fillRect(3, 1, 3, 1, 'mustard-light');
  } else if (variant === 1) {
    // A long corded hammer drill with a side handle.
    block(canvas, 0, 2, 7, 4, T.red, 2);
    canvas.fillRect(7, 3, 2, 2, 'gray');
    canvas.fillRect(9, 3, 2, 2, 'silver');
    canvas.fillRect(10, 4, 1, 1, 'gray-dark');
    canvas.fillRect(2, 0, 3, 2, 'charcoal');
    canvas.fillRect(5, 6, 2, 3, 'charcoal');
    canvas.fillRect(7, 5, 1, 4, 'slate');
    canvas.fillRect(0, 7, 2, 1, 'slate');
    canvas.fillRect(1, 3, 4, 1, 'cloth-red-light');
  } else {
    // A short impact driver on a wide battery pack.
    block(canvas, 2, 0, 6, 3, T.blue, 1);
    canvas.fillRect(8, 1, 3, 1, 'silver');
    canvas.fillRect(0, 0, 2, 3, 'charcoal');
    canvas.fillRect(3, 3, 2, 3, 'charcoal');
    block(canvas, 0, 6, 8, 3, T.dark, 1);
    canvas.fillRect(1, 7, 6, 1, 'lamp');
    canvas.fillRect(3, 1, 3, 1, 'cloth-blue-light');
  }
  return canvas;
}

function tool(canvas, kind, x, y) {
  if (kind === 'hammer') {
    canvas.vline(x + 1, y + 1, 5, 'wood');
    canvas.fillRect(x, y, 4, 2, 'gray');
    canvas.hline(x, y, 4, 'silver');
  } else if (kind === 'saw') {
    canvas.fillPolygon([[x, y], [x + 6, y], [x + 4, y + 4], [x, y + 4]], 'silver');
    canvas.fillRect(x, y + 4, 2, 2, 'cloth-red');
  } else if (kind === 'wrench') {
    canvas.vline(x + 1, y + 2, 5, 'gray');
    canvas.fillRect(x, y, 3, 2, 'silver');
    canvas.set(x + 1, y, 'clear');
  } else {
    canvas.fillRect(x, y, 3, 6, 'lamp');
    canvas.fillRect(x, y, 3, 1, 'lamp-glow');
    canvas.fillRect(x + 1, y + 2, 1, 2, 'charcoal');
  }
}

// A pegboard with tools hung on it. Busy means the crew took some.
function pegboard(variant, busy) {
  const canvas = canvasOf(27, 15);
  const boards = [T.wood, T.steel, T.mustard];
  block(canvas, 0, 0, 27, 15, boards[variant], 1);
  for (let y = 2; y < 14; y += 3) for (let x = 2; x < 26; x += 3) canvas.set(x, y, boards[variant][2]);
  const slots = [
    ['hammer', 3],
    ['saw', 9],
    ['wrench', 17],
    ['level', 22],
  ];
  slots.forEach(([kind, x], index) => {
    if (busy && index % 2 === 0) return;
    tool(canvas, kind, x, variant === 1 ? 4 : 3);
  });
  if (variant === 1) canvas.hline(2, 12, 23, 'cloud');
  if (variant === 2) canvas.fillRect(3, 11, 21, 2, 'wood');
  return canvas;
}

// A shelf of hard hats. Busy means most are taken.
function hardHatShelf(variant, busy) {
  const canvas = canvasOf(18, 6);
  const board = [T.wood, T.steel, T.navy][variant];
  block(canvas, 0, 5, 18, 1, board, 0);
  canvas.hline(0, 5, 18, board[2]);
  const colors = ['lamp', 'white', 'dusk', 'lamp'];
  const spots = [1, 5, 9, 13];
  spots.forEach((x, index) => {
    if (busy && index !== 1) return;
    const color = colors[(index + variant) % colors.length];
    canvas.fillEllipse(x, 1, 4, 4, color);
    canvas.fillRect(x, 3, 4, 1, color);
    canvas.fillRect(x - 1, 4, 6, 1, color === 'white' ? 'cloud' : color);
    canvas.set(x + 1, 1, color === 'white' ? 'white' : 'lamp-glow');
  });
  return canvas;
}

function blueprint(variant) {
  const canvas = canvasOf(21, 12);
  if (variant === 0) {
    block(canvas, 0, 0, 21, 12, T.blue, 1);
    canvas.strokeRect(3, 3, 11, 6, 'sky-light');
    canvas.vline(8, 3, 6, 'sky-light');
    canvas.hline(8, 6, 6, 'sky-light');
    canvas.fillRect(16, 3, 3, 1, 'white');
    canvas.fillRect(16, 5, 3, 1, 'sky-light');
    canvas.fillRect(0, 10, 21, 2, 'cloth-blue-dark');
  } else if (variant === 1) {
    block(canvas, 0, 0, 21, 12, T.wood, 1);
    canvas.fillRect(1, 1, 19, 10, 'white');
    canvas.fillPolygon([[3, 9], [10, 2], [17, 9]], 'cloud');
    canvas.strokeRect(6, 6, 9, 3, 'cloth-blue');
    canvas.fillRect(9, 7, 3, 2, 'cloth-blue-light');
  } else {
    canvas.fillRect(0, 2, 21, 9, 'cloud');
    canvas.hline(0, 2, 21, 'white');
    canvas.fillRect(2, 4, 8, 1, 'cloth-blue');
    canvas.fillRect(2, 6, 12, 1, 'cloth-blue-light');
    canvas.strokeRect(14, 4, 5, 5, 'cloth-red');
    canvas.fillRoundRect(0, 0, 21, 3, 1, 'sky-light');
    canvas.hline(1, 0, 19, 'white');
    canvas.fillRect(0, 10, 21, 2, 'silver');
    canvas.fillRoundRect(0, 10, 4, 2, 1, 'gray');
  }
  return canvas;
}

function safetyPoster(variant) {
  const canvas = canvasOf(12, 14);
  if (variant === 0) {
    block(canvas, 0, 0, 12, 14, T.mustard, 1);
    canvas.fillRect(1, 1, 10, 12, 'lamp');
    canvas.fillPolygon([[6, 2], [10, 9], [2, 9]], 'charcoal');
    canvas.fillPolygon([[6, 3], [9, 8], [3, 8]], 'lamp-glow');
    canvas.fillRect(6, 4, 1, 2, 'charcoal');
    canvas.set(6, 7, 'charcoal');
    canvas.fillRect(2, 11, 8, 1, 'charcoal');
  } else if (variant === 1) {
    block(canvas, 0, 0, 12, 14, T.leaf, 1);
    canvas.fillRect(1, 1, 10, 12, 'leaf');
    canvas.fillRect(5, 3, 2, 6, 'white');
    canvas.fillRect(3, 5, 6, 2, 'white');
    canvas.fillRect(2, 10, 8, 1, 'white');
    canvas.fillRect(3, 12, 6, 1, 'leaf-light');
  } else {
    block(canvas, 0, 0, 12, 14, T.red, 1);
    canvas.fillRect(1, 1, 10, 12, 'white');
    canvas.fillEllipse(2, 2, 8, 7, 'lamp');
    canvas.fillRect(1, 6, 10, 2, 'lamp');
    canvas.fillRect(2, 5, 8, 1, 'mustard');
    canvas.fillRect(3, 3, 3, 1, 'lamp-glow');
    canvas.fillRect(2, 10, 8, 2, 'cloth-red');
  }
  return canvas;
}

export function obradorProps() {
  return {
    workbench: three(workbench),
    wheelbarrow: three(wheelbarrow),
    'lumber-pile': three(lumberPile),
    sawhorse: three(sawhorse),
    cones: three(cones),
    'uniform-rack': three(twoLooks(uniformRack)),
    lockers: three((v) => lockers(v, [T.mustard, T.steel, T.wood][v])),
    'tool-chest': three(toolChest),
    ladder: three(ladder),
    'cement-bags': three(cementBags),
    'paint-cans': three(paintCans),
    drill: three(drill),
    pegboard: three(twoLooks(pegboard)),
    'hard-hat-shelf': three(twoLooks(hardHatShelf)),
    blueprint: three(blueprint),
    'safety-poster': three(safetyPoster),
    'time-clock': three(timeClock),
    clock: three(wallClock),
  };
}

export const obradorGroup = {
  name: 'obrador',
  draw() {
    return propSprites('obrador', obradorProps(), [[18, 11]]);
  },
};
