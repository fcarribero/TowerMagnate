import { propSprites } from './office.mjs';
import {
  TONES,
  block,
  bottle,
  books,
  clockProp,
  cv,
  legs,
  mirrorProp,
  paintingProp,
  plantProp,
  sconceProp,
  tumbler,
  variants,
} from './restaurant.mjs';

// Lounge props, placed by the client on top of the bare lounge room (units/lounge/empty_day):
// sofas and armchairs, tables, a fireplace, bookcases and a few things on the wall. The lounge is
// always open and lit, so every prop has only the `idle` look. Nobody is drawn in a prop. Every
// kind has three variants that differ in shape or material (a sofa has square arms, round arms
// or a two-seat shape). The sizes here must match InteriorSpecs.Lounge in
// apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

const r = Math.round;

// A sofa, 30 by 15, in one cloth color.
function sofa(tones) {
  return variants((variant) => {
    const canvas = cv(30, 15);
    if (variant === 0) {
      // Square arms and three seat cushions.
      block(canvas, 2, 0, 26, 9, tones, 1);
      block(canvas, 0, 4, 5, 9, tones, 1);
      block(canvas, 25, 4, 5, 9, tones, 1);
      for (const x of [5, 12, 19]) block(canvas, x, 7, 7, 5, tones, 1);
      canvas.fillRect(5, 12, 20, 1, tones[2]);
      canvas.fillRect(1, 13, 3, 2, 'wood-dark');
      canvas.fillRect(26, 13, 3, 2, 'wood-dark');
    } else if (variant === 1) {
      // Rolled arms and a rounded back.
      block(canvas, 3, 0, 24, 9, tones, 3);
      block(canvas, 0, 3, 7, 10, tones, 3);
      block(canvas, 23, 3, 7, 10, tones, 3);
      canvas.fillRoundRect(1, 4, 5, 4, 2, tones[0]);
      canvas.fillRoundRect(24, 4, 5, 4, 2, tones[0]);
      block(canvas, 6, 7, 18, 5, tones, 2);
      canvas.vline(15, 7, 5, tones[2]);
      canvas.fillRect(2, 13, 2, 2, 'wood-dark');
      canvas.fillRect(26, 13, 2, 2, 'wood-dark');
    } else {
      // A tufted two-seater on tall legs, with a pillow.
      block(canvas, 1, 0, 28, 8, tones, 2);
      for (const x of [6, 11, 16, 21]) {
        for (const y of [2, 5]) canvas.set(x, y, tones[2]);
      }
      block(canvas, 0, 5, 4, 6, tones, 1);
      block(canvas, 26, 5, 4, 6, tones, 1);
      for (const x of [4, 15]) block(canvas, x, 7, 11, 4, tones, 2);
      canvas.fillRoundRect(21, 3, 5, 5, 2, 'cloud');
      canvas.hline(22, 3, 3, 'white');
      canvas.fillRect(2, 11, 1, 4, 'wood-dark');
      canvas.fillRect(27, 11, 1, 4, 'wood-dark');
      canvas.hline(1, 11, 28, tones[2]);
    }
    return canvas;
  });
}

// A leather armchair, 17 by 15.
function armchair() {
  return variants((variant) => {
    const canvas = cv(17, 15);
    const tones = [TONES.wood, TONES.mustard, TONES.navy][variant];
    if (variant === 0) {
      block(canvas, 2, 0, 13, 9, tones, 1);
      block(canvas, 0, 4, 5, 9, tones, 1);
      block(canvas, 12, 4, 5, 9, tones, 1);
      block(canvas, 4, 7, 9, 5, tones, 1);
      canvas.fillRect(1, 13, 2, 2, 'wood-dark');
      canvas.fillRect(14, 13, 2, 2, 'wood-dark');
    } else if (variant === 1) {
      canvas.fillRoundRect(1, 0, 15, 12, 6, tones[1]);
      canvas.fillRoundRect(2, 0, 13, 4, 3, tones[0]);
      canvas.fillRoundRect(0, 6, 6, 7, 3, tones[0]);
      canvas.fillRoundRect(11, 6, 6, 7, 3, tones[0]);
      canvas.fillRoundRect(0, 6, 6, 6, 3, tones[1]);
      canvas.fillRoundRect(11, 6, 6, 6, 3, tones[1]);
      block(canvas, 4, 8, 9, 5, tones, 2);
      canvas.fillRect(2, 13, 2, 2, 'charcoal');
      canvas.fillRect(13, 13, 2, 2, 'charcoal');
    } else {
      // A wing chair: tall back with side wings.
      block(canvas, 2, 0, 13, 12, tones, 3);
      block(canvas, 0, 2, 4, 9, tones, 2);
      block(canvas, 13, 2, 4, 9, tones, 2);
      block(canvas, 4, 7, 9, 5, TONES.mustard, 1);
      canvas.set(8, 3, tones[0]);
      canvas.fillRect(2, 12, 1, 3, 'wood-dark');
      canvas.fillRect(14, 12, 1, 3, 'wood-dark');
    }
    return canvas;
  });
}

// A low table, 21 by 11, with magazines and mugs.
function coffeeTable() {
  return variants((variant) => {
    const canvas = cv(21, 11);
    if (variant === 0) {
      block(canvas, 0, 5, 21, 2, TONES.wood, 1);
      legs(canvas, 1, 19, 7, 11, 'wood-dark', 2);
      canvas.hline(3, 9, 15, 'wood-dark');
      canvas.fillRect(3, 3, 6, 2, 'cloth-red');
      canvas.fillRect(4, 2, 5, 1, 'cloud');
      canvas.fillRect(12, 3, 3, 2, 'white');
      canvas.fillRect(17, 3, 3, 2, 'white');
      canvas.set(13, 3, 'dusk');
    } else if (variant === 1) {
      canvas.fillRect(0, 5, 21, 2, 'glass');
      canvas.hline(0, 5, 21, 'white');
      canvas.hline(0, 6, 21, 'silver');
      legs(canvas, 1, 19, 7, 11, 'gray', 1);
      canvas.hline(2, 10, 17, 'gray');
      canvas.fillRect(7, 2, 7, 3, 'leaf');
      canvas.fillRect(8, 1, 5, 1, 'leaf-light');
      canvas.fillRect(2, 4, 3, 1, 'mustard');
    } else {
      canvas.fillEllipse(0, 4, 21, 4, 'concrete-light');
      canvas.fillEllipse(0, 5, 21, 3, 'concrete');
      canvas.hline(3, 4, 15, 'white');
      canvas.fillRect(8, 8, 5, 3, 'concrete-dark');
      canvas.fillRect(5, 10, 11, 1, 'concrete-dark');
      canvas.fillRect(9, 2, 4, 2, 'cloth-blue');
      canvas.fillRect(10, 1, 2, 1, 'cloud');
    }
    return canvas;
  });
}

// A footstool, 14 by 8.
function ottoman() {
  return variants((variant) => {
    const canvas = cv(14, 8);
    const tones = [TONES.red, TONES.mustard, TONES.blue][variant];
    if (variant === 0) {
      block(canvas, 0, 0, 14, 6, tones, 2);
      canvas.fillRect(2, 6, 2, 2, 'wood-dark');
      canvas.fillRect(10, 6, 2, 2, 'wood-dark');
    } else if (variant === 1) {
      canvas.fillEllipse(0, 0, 14, 8, tones[1]);
      canvas.fillEllipse(1, 0, 12, 4, tones[0]);
      canvas.hline(2, 7, 10, tones[2]);
    } else {
      block(canvas, 1, 0, 12, 5, tones, 1);
      for (const x of [4, 7, 10]) canvas.set(x, 2, tones[2]);
      canvas.fillRect(2, 5, 1, 3, 'charcoal');
      canvas.fillRect(11, 5, 1, 3, 'charcoal');
    }
    return canvas;
  });
}

function lampHead(canvas, left, top, shape) {
  if (shape === 0) {
    canvas.fillPolygon([[left + 2, top], [left + 7, top], [left + 9, top + 5], [left, top + 5]], 'lamp-glow');
    canvas.hline(left + 1, top + 4, 8, 'lamp');
  } else if (shape === 1) {
    canvas.fillEllipse(left + 1, top, 7, 6, 'lamp-glow');
    canvas.fillEllipse(left + 2, top + 2, 5, 3, 'lamp');
    canvas.fillEllipse(left + 2, top + 1, 2, 2, 'lamp-glow');
  } else {
    canvas.fillRect(left + 1, top, 7, 5, 'lamp-glow');
    canvas.hline(left + 1, top + 4, 7, 'lamp');
    canvas.hline(left, top + 5, 9, 'mustard-dark');
  }
}

// A small table with a lit lamp, 11 by 17.
function sideTable() {
  return variants((variant) => {
    const canvas = cv(11, 17);
    if (variant === 0) {
      lampHead(canvas, 1, 0, 0);
      canvas.fillRect(5, 5, 1, 3, 'charcoal');
      block(canvas, 0, 8, 11, 2, TONES.wood, 1);
      canvas.fillRect(1, 10, 2, 7, 'wood-dark');
      canvas.fillRect(8, 10, 2, 7, 'wood-dark');
      canvas.fillRect(1, 12, 9, 1, 'wood-dark');
    } else if (variant === 1) {
      lampHead(canvas, 1, 0, 1);
      canvas.fillRect(5, 6, 1, 2, 'gray');
      canvas.fillEllipse(0, 8, 11, 3, 'silver');
      canvas.hline(2, 8, 7, 'white');
      canvas.fillRect(5, 11, 1, 5, 'gray');
      canvas.fillEllipse(2, 15, 7, 2, 'gray');
    } else {
      lampHead(canvas, 1, 0, 2);
      canvas.fillRect(5, 6, 1, 2, 'charcoal');
      block(canvas, 0, 8, 11, 9, TONES.paper, 1);
      canvas.fillRect(1, 10, 9, 3, 'cloud');
      canvas.set(5, 11, 'mustard');
      canvas.fillRect(1, 15, 2, 2, 'silver');
      canvas.fillRect(8, 15, 2, 2, 'silver');
    }
    return canvas;
  });
}

function ball(canvas, x, y, color) {
  canvas.set(x, y, color);
  canvas.set(x + 1, y, color);
}

// A small pool table, 33 by 15: felt, rails, balls and four legs.
function poolTable() {
  return variants((variant) => {
    const canvas = cv(33, 15);
    const felt = ['leaf', 'cloth-blue', 'cloth-red'][variant];
    const feltLight = ['leaf-light', 'cloth-blue-light', 'cloth-red-light'][variant];
    const rail = [TONES.wood, TONES.dark, TONES.wood][variant];
    block(canvas, 0, 3, 33, 6, rail, 2);
    canvas.fillRect(2, 4, 29, 3, felt);
    canvas.hline(2, 4, 29, feltLight);
    for (const x of [1, 15, 30]) canvas.fillRect(x, 4, 2, 1, 'ink');
    canvas.fillRect(0, 9, 33, 2, rail[2]);
    canvas.fillRect(1, 11, 3, 4, rail[2]);
    canvas.fillRect(29, 11, 3, 4, rail[2]);
    canvas.hline(1, 14, 3, 'ink');
    canvas.hline(29, 14, 3, 'ink');
    ball(canvas, 8, 5, 'white');
    ball(canvas, 18, 5, 'lamp');
    ball(canvas, 21, 4, 'cloth-red-light');
    ball(canvas, 24, 5, 'ink');
    if (variant === 1) canvas.fillRect(10, 1, 14, 1, 'wood-light');
    if (variant === 2) {
      canvas.hline(4, 0, 22, 'wood-light');
      canvas.hline(5, 1, 20, 'wood');
    }
    return canvas;
  });
}

// A table with a board game, 18 by 14.
function gameTable() {
  return variants((variant) => {
    const canvas = cv(18, 14);
    if (variant === 0) {
      block(canvas, 0, 6, 18, 2, TONES.wood, 1);
      legs(canvas, 2, 14, 8, 14, 'wood-dark', 2);
      canvas.fillRect(3, 4, 12, 2, 'cloud');
      for (let x = 3; x < 15; x += 2) canvas.set(x, 5, 'charcoal');
      canvas.fillRect(5, 1, 2, 3, 'ink');
      canvas.fillRect(11, 1, 2, 3, 'white');
      canvas.set(5, 0, 'ink');
      canvas.set(11, 0, 'white');
    } else if (variant === 1) {
      canvas.fillEllipse(0, 5, 18, 4, 'leaf');
      canvas.hline(3, 5, 12, 'leaf-light');
      canvas.fillRect(8, 9, 2, 4, 'wood-dark');
      canvas.fillEllipse(4, 12, 10, 2, 'wood-dark');
      canvas.fillRect(5, 3, 3, 3, 'white');
      canvas.fillRect(9, 3, 3, 3, 'white');
      canvas.fillRect(6, 4, 1, 1, 'cloth-red');
      canvas.fillRect(10, 4, 1, 1, 'ink');
      canvas.fillRect(13, 4, 3, 2, 'cloth-red');
    } else {
      block(canvas, 0, 5, 18, 3, TONES.dark, 1);
      legs(canvas, 1, 16, 8, 14, 'charcoal', 2);
      canvas.fillRect(2, 3, 14, 2, 'wood-light');
      canvas.fillRect(3, 4, 12, 1, 'wood');
      for (let x = 4; x < 14; x += 2) canvas.set(x, 3, x % 4 === 0 ? 'ink' : 'white');
      canvas.fillRect(7, 1, 4, 2, 'cloud');
    }
    return canvas;
  });
}

// A tall bookcase, 18 by 30.
function bookcase() {
  return variants((variant) => {
    const canvas = cv(18, 30);
    const tones = [TONES.wood, TONES.dark, TONES.paper][variant];
    block(canvas, 0, 0, 18, 30, tones, 1);
    const rows = variant === 1 ? 4 : 3;
    const rowHeight = variant === 1 ? 6 : 8;
    for (let row = 0; row < rows; row++) {
      const y = 1 + row * rowHeight;
      canvas.fillRect(1, y, 16, rowHeight - 1, tones[2]);
      books(canvas, 2, y + rowHeight - 1, 14, rowHeight - 2, row * 3 + variant);
      canvas.hline(1, y + rowHeight - 1, 16, tones[0]);
    }
    const cupboard = 1 + rows * rowHeight;
    canvas.fillRect(1, cupboard, 16, 29 - cupboard, tones[1]);
    canvas.vline(9, cupboard, 29 - cupboard, tones[2]);
    canvas.set(8, cupboard + 2, 'mustard');
    canvas.set(10, cupboard + 2, 'mustard');
    if (variant === 2) {
      canvas.fillRect(13, 1, 3, 3, 'mustard');
      canvas.fillRect(0, 29, 18, 1, 'silver');
    }
    return canvas;
  });
}

// A fireplace with a fire and things on the mantel, 24 by 27.
function fireplace() {
  return variants((variant) => {
    const canvas = cv(24, 27);
    if (variant === 0) {
      // Stone surround.
      block(canvas, 0, 6, 24, 21, TONES.stone, 1);
      for (let y = 8; y < 26; y += 4) {
        canvas.hline(1, y, 22, 'concrete-dark');
        for (let x = 3 + ((y / 4) % 2) * 3; x < 22; x += 6) canvas.vline(x, y + 1, 3, 'concrete-dark');
      }
      canvas.fillRect(0, 4, 24, 3, 'wood');
      canvas.hline(0, 4, 24, 'wood-light');
      canvas.fillRect(0, 7, 24, 1, 'wood-dark');
      canvas.fillRect(6, 13, 12, 14, 'ink');
      canvas.fillRect(7, 14, 10, 13, 'charcoal');
      canvas.fillRect(5, 12, 14, 1, 'concrete-dark');
      canvas.fillPolygon([[8, 26], [16, 26], [15, 19], [12, 15], [9, 19]], 'dusk');
      canvas.fillPolygon([[10, 26], [14, 26], [13, 21], [12, 18], [11, 21]], 'lamp');
      canvas.fillRect(11, 23, 2, 3, 'lamp-glow');
      canvas.fillRect(2, 0, 3, 4, 'cloth-blue');
      canvas.fillRect(3, 0, 1, 1, 'leaf');
      canvas.fillRect(15, 1, 2, 3, 'cloud');
      canvas.set(15, 0, 'lamp-glow');
      canvas.fillRect(19, 2, 3, 2, 'mustard');
    } else if (variant === 1) {
      // Brick with a white mantel.
      block(canvas, 1, 8, 22, 19, TONES.red, 1);
      for (let y = 9; y < 26; y += 3) {
        canvas.hline(2, y, 20, 'cloth-red-dark');
        for (let x = 4 + (((y - 9) / 3) % 2) * 3; x < 22; x += 6) canvas.vline(x, y + 1, 2, 'cloth-red-dark');
      }
      canvas.fillRect(0, 5, 24, 3, 'white');
      canvas.hline(0, 7, 24, 'silver');
      canvas.fillRect(5, 12, 14, 15, 'ink');
      canvas.fillRect(6, 13, 12, 14, 'charcoal');
      canvas.fillPolygon([[7, 26], [17, 26], [16, 20], [12, 16], [8, 20]], 'dusk');
      canvas.fillPolygon([[9, 26], [15, 26], [14, 22], [12, 19], [10, 22]], 'lamp');
      canvas.fillRect(11, 24, 2, 2, 'lamp-glow');
      canvas.fillEllipse(3, 0, 6, 5, 'sky-light');
      canvas.fillRect(5, 4, 2, 1, 'sky-light');
      canvas.fillRect(14, 1, 7, 4, 'wood');
      canvas.fillRect(15, 2, 5, 2, 'sky');
    } else {
      // A dark hood over a glass fire box.
      canvas.fillPolygon([[8, 0], [16, 0], [20, 9], [4, 9]], 'slate');
      canvas.fillPolygon([[9, 1], [15, 1], [17, 8], [7, 8]], 'gray-dark');
      canvas.hline(9, 1, 6, 'gray');
      block(canvas, 1, 9, 22, 18, TONES.dark, 1);
      canvas.fillRect(4, 12, 16, 12, 'ink');
      canvas.fillRect(5, 13, 14, 10, 'charcoal');
      canvas.fillRect(5, 13, 3, 9, 'slate');
      canvas.fillPolygon([[8, 23], [16, 23], [15, 18], [12, 15], [9, 18]], 'dusk');
      canvas.fillPolygon([[10, 23], [14, 23], [13, 19], [12, 17], [11, 19]], 'lamp');
      canvas.fillRect(11, 21, 2, 2, 'lamp-glow');
      canvas.fillRect(3, 24, 18, 3, 'wood');
      canvas.fillRect(3, 24, 18, 1, 'wood-light');
      canvas.fillRect(3, 25, 5, 1, 'wood-dark');
    }
    return canvas;
  });
}

// A standing lamp, 8 by 30, with a lit bulb.
function floorLamp() {
  return variants((variant) => {
    const canvas = cv(8, 30);
    if (variant === 0) {
      canvas.fillPolygon([[2, 0], [6, 0], [8, 8], [0, 8]], 'lamp-glow');
      canvas.hline(1, 6, 6, 'lamp');
      canvas.hline(0, 7, 8, 'lamp');
      canvas.vline(3, 8, 20, 'charcoal');
      canvas.vline(4, 8, 20, 'slate');
      canvas.fillEllipse(0, 27, 8, 3, 'charcoal');
      canvas.hline(2, 27, 4, 'slate');
    } else if (variant === 1) {
      // An arc over the seat.
      canvas.fillEllipse(0, 0, 8, 6, 'lamp-glow');
      canvas.hline(1, 4, 6, 'lamp');
      canvas.set(3, 6, 'gray');
      canvas.set(4, 6, 'gray');
      canvas.vline(3, 7, 4, 'gray');
      canvas.vline(4, 11, 17, 'gray');
      canvas.fillRoundRect(1, 27, 6, 3, 1, 'slate');
      canvas.hline(2, 27, 4, 'silver');
    } else {
      // A tripod with a drum shade.
      canvas.fillRect(0, 0, 8, 7, 'lamp-glow');
      canvas.hline(0, 6, 8, 'lamp');
      canvas.hline(0, 0, 8, 'mustard-dark');
      canvas.vline(3, 7, 6, 'wood-dark');
      canvas.fillPolygon([[3, 12], [4, 12], [7, 29], [6, 29]], 'wood');
      canvas.fillPolygon([[3, 12], [4, 12], [1, 29], [0, 29]], 'wood-dark');
      canvas.fillPolygon([[3, 12], [4, 12], [4, 29], [3, 29]], 'wood-light');
    }
    return canvas;
  });
}

// An upright piano, 27 by 26, with the keys at the front.
function piano() {
  return variants((variant) => {
    const canvas = cv(27, 26);
    if (variant === 0) {
      block(canvas, 0, 2, 27, 18, TONES.wood, 1);
      canvas.fillRect(2, 3, 23, 6, 'wood-dark');
      canvas.fillRect(8, 4, 11, 5, 'cloud');
      canvas.hline(8, 4, 11, 'white');
      for (let x = 10; x < 18; x += 2) canvas.set(x, 6, 'ink');
      canvas.fillRect(1, 12, 25, 3, 'wood-dark');
      canvas.fillRect(3, 13, 21, 2, 'white');
      for (let x = 4; x < 23; x += 3) canvas.fillRect(x, 13, 1, 1, 'ink');
      canvas.fillRect(1, 20, 3, 6, 'wood-dark');
      canvas.fillRect(23, 20, 3, 6, 'wood-dark');
      canvas.fillRect(5, 20, 17, 1, 'wood-dark');
      canvas.fillRect(11, 22, 5, 1, 'mustard');
    } else if (variant === 1) {
      block(canvas, 0, 4, 27, 16, TONES.dark, 1);
      canvas.fillRect(2, 5, 23, 6, 'ink');
      canvas.fillRect(8, 6, 11, 4, 'cloud');
      canvas.fillRect(1, 13, 25, 3, 'ink');
      canvas.fillRect(3, 14, 21, 2, 'white');
      for (let x = 4; x < 23; x += 3) canvas.fillRect(x, 14, 1, 1, 'ink');
      canvas.fillRect(1, 20, 3, 6, 'charcoal');
      canvas.fillRect(23, 20, 3, 6, 'charcoal');
      // Two candles on top.
      canvas.fillRect(4, 1, 2, 3, 'cloud');
      canvas.set(4, 0, 'lamp-glow');
      canvas.fillRect(21, 1, 2, 3, 'cloud');
      canvas.set(21, 0, 'lamp-glow');
    } else {
      // A digital piano on an X stand.
      block(canvas, 0, 7, 27, 7, TONES.paper, 2);
      canvas.fillRect(2, 8, 23, 2, 'charcoal');
      canvas.fillRect(20, 8, 4, 1, 'sky');
      canvas.fillRect(2, 10, 23, 4, 'white');
      for (let x = 4; x < 25; x += 3) canvas.fillRect(x, 10, 1, 3, 'ink');
      canvas.fillRect(0, 0, 27, 1, 'cloud');
      canvas.fillRect(5, 1, 17, 6, 'white');
      canvas.fillRect(6, 2, 15, 4, 'cloud');
      canvas.fillRect(8, 3, 5, 1, 'gray');
      canvas.fillRect(15, 3, 4, 1, 'gray');
      canvas.fillPolygon([[4, 14], [6, 14], [22, 25], [20, 25]], 'gray');
      canvas.fillPolygon([[20, 14], [22, 14], [6, 25], [4, 25]], 'slate');
      canvas.hline(3, 25, 5, 'charcoal');
      canvas.hline(19, 25, 5, 'charcoal');
    }
    return canvas;
  });
}

// A cabinet with a TV switched on, 24 by 24.
function tvCabinet() {
  return variants((variant) => {
    const canvas = cv(24, 24);
    const picture = (left, top, width, height, ground) => {
      canvas.fillRect(left, top, width, height, 'sky');
      canvas.fillRect(left, top, width, Math.ceil(height / 3), 'sky-light');
      canvas.fillEllipse(left, top + r(height * 0.5), r(width * 0.7), height, ground);
      canvas.fillEllipse(left + r(width * 0.4), top + r(height * 0.6), r(width * 0.7), height, 'leaf-dark');
      canvas.set(left + width - 3, top + 1, 'lamp-glow');
    };
    if (variant === 0) {
      canvas.fillRoundRect(1, 0, 22, 14, 1, 'charcoal');
      picture(2, 1, 20, 12, 'leaf');
      canvas.fillRect(10, 14, 4, 1, 'gray');
      block(canvas, 0, 15, 24, 9, TONES.wood, 1);
      canvas.fillRect(2, 17, 9, 5, 'wood-dark');
      canvas.fillRect(13, 17, 9, 5, 'wood-dark');
      canvas.set(11, 19, 'mustard');
      canvas.set(12, 19, 'mustard');
    } else if (variant === 1) {
      canvas.fillRoundRect(0, 0, 24, 15, 1, 'ink');
      picture(1, 1, 22, 13, 'leaf-light');
      canvas.fillRect(10, 15, 4, 1, 'gray');
      block(canvas, 0, 16, 24, 8, TONES.paper, 2);
      canvas.fillRect(2, 18, 20, 3, 'cloud');
      canvas.vline(12, 18, 3, 'silver');
      canvas.fillRect(2, 23, 2, 1, 'silver');
      canvas.fillRect(20, 23, 2, 1, 'silver');
    } else {
      canvas.fillRoundRect(1, 0, 22, 12, 1, 'slate');
      picture(2, 1, 20, 10, 'leaf');
      block(canvas, 0, 12, 24, 3, TONES.dark, 1);
      canvas.fillRect(3, 14, 5, 1, 'sky');
      canvas.fillRect(14, 14, 7, 1, 'gray');
      block(canvas, 1, 15, 22, 9, TONES.dark, 1);
      canvas.fillRect(3, 17, 18, 3, 'ink');
      canvas.fillRect(4, 18, 16, 1, 'charcoal');
      canvas.set(18, 18, 'leaf-light');
      canvas.fillRect(2, 22, 20, 1, 'ink');
    }
    return canvas;
  });
}

// A record player and records, 18 by 18.
function recordCabinet() {
  return variants((variant) => {
    const canvas = cv(18, 18);
    if (variant === 0) {
      block(canvas, 0, 8, 18, 10, TONES.wood, 1);
      canvas.fillRect(2, 10, 14, 6, 'wood-dark');
      for (let x = 3; x < 15; x += 2) canvas.vline(x, 11, 5, x % 4 === 3 ? 'cloth-red' : 'cloud');
      canvas.fillRect(2, 4, 14, 4, 'charcoal');
      canvas.fillEllipse(3, 4, 8, 4, 'ink');
      canvas.fillEllipse(5, 5, 4, 2, 'cloth-red');
      canvas.hline(12, 4, 4, 'silver');
      canvas.set(12, 5, 'silver');
    } else if (variant === 1) {
      canvas.fillRoundRect(1, 0, 16, 8, 2, 'mustard-dark');
      canvas.fillRect(2, 1, 14, 6, 'mustard');
      canvas.fillEllipse(3, 1, 6, 5, 'ink');
      canvas.fillEllipse(4, 2, 4, 3, 'cloth-red');
      canvas.fillRect(11, 2, 4, 3, 'cloud');
      canvas.hline(11, 2, 4, 'white');
      canvas.fillRect(2, 8, 14, 6, 'wood');
      canvas.fillRect(3, 9, 12, 4, 'wood-dark');
      canvas.fillRect(2, 14, 1, 4, 'wood-dark');
      canvas.fillRect(15, 14, 1, 4, 'wood-dark');
    } else {
      // A crate of records on a stool, seen from the side.
      block(canvas, 1, 5, 16, 9, TONES.wood, 1);
      for (let x = 2; x < 16; x += 2) {
        const color = ['cloth-red', 'cloth-blue', 'mustard', 'cloud', 'leaf'][(x / 2) % 5];
        canvas.fillRect(x, 1, 2, 7, color);
        canvas.set(x, 1, 'white');
      }
      canvas.hline(1, 8, 16, 'wood');
      canvas.fillRect(2, 14, 2, 4, 'wood-dark');
      canvas.fillRect(14, 14, 2, 4, 'wood-dark');
      canvas.hline(2, 12, 14, 'wood-dark');
    }
    return canvas;
  });
}

// A bar cart, 18 by 20, with bottles on top and wheels.
function barCart() {
  return variants((variant) => {
    const canvas = cv(18, 20);
    const frame = ['wood', 'mustard', 'charcoal'][variant];
    const dark = ['wood-dark', 'mustard-dark', 'ink'][variant];
    const light = ['wood-light', 'mustard-light', 'slate'][variant];
    bottle(canvas, 2, 0, 8, 'leaf-dark');
    bottle(canvas, 6, 1, 7, 'dusk');
    tumbler(canvas, 11, 4, 'cloth-red');
    tumbler(canvas, 14, 4, 'lamp');
    canvas.hline(0, 7, 18, frame);
    canvas.hline(0, 7, 18, light);
    canvas.fillRect(0, 8, 18, 1, dark);
    canvas.fillRect(1, 9, 1, 9, frame);
    canvas.fillRect(16, 9, 1, 9, frame);
    canvas.hline(0, 13, 18, frame);
    canvas.hline(0, 14, 18, dark);
    if (variant === 0) {
      canvas.fillRoundRect(3, 9, 4, 4, 1, 'glass');
      canvas.fillRect(9, 9, 5, 4, 'silver');
      canvas.fillRect(9, 9, 5, 1, 'white');
    } else if (variant === 1) {
      canvas.fillRoundRect(4, 9, 5, 4, 2, 'cloud');
      canvas.fillRect(11, 10, 3, 3, 'cloth-blue');
    } else {
      canvas.fillRoundRect(3, 8, 6, 5, 2, 'silver');
      canvas.hline(4, 8, 4, 'white');
      canvas.fillRect(11, 9, 4, 4, 'cloth-red');
    }
    canvas.fillEllipse(0, 17, 4, 3, 'charcoal');
    canvas.fillEllipse(14, 17, 4, 3, 'charcoal');
    canvas.set(1, 18, 'gray');
    canvas.set(15, 18, 'gray');
    canvas.hline(2, 15, 14, dark);
    return canvas;
  });
}

// A shelf on the wall, 18 by 12, with a vase, books and a jar.
function shelf() {
  return variants((variant) => {
    const canvas = cv(18, 12);
    const top = [TONES.wood, TONES.paper, TONES.metal][variant];
    // Things on it.
    if (variant === 0) {
      canvas.fillEllipse(1, 3, 4, 5, 'cloth-blue');
      canvas.set(2, 4, 'white');
      canvas.set(2, 2, 'leaf');
      canvas.set(3, 1, 'leaf-light');
      canvas.set(4, 2, 'cloth-red');
      books(canvas, 7, 9, 6, 6, 1);
      canvas.fillRect(14, 5, 3, 4, 'cloud');
      canvas.hline(14, 5, 3, 'white');
    } else if (variant === 1) {
      plantSmall(canvas, 1, 1);
      canvas.fillRect(8, 4, 4, 5, 'mustard');
      canvas.hline(8, 4, 4, 'mustard-light');
      canvas.fillRect(13, 6, 4, 3, 'cloth-red');
    } else {
      canvas.fillRect(2, 5, 2, 4, 'cloud');
      canvas.set(2, 4, 'lamp-glow');
      canvas.fillRect(8, 5, 2, 4, 'cloud');
      canvas.set(8, 4, 'lamp-glow');
      canvas.fillEllipse(12, 4, 5, 5, 'glass');
      canvas.hline(13, 4, 3, 'white');
    }
    block(canvas, 0, 9, 18, 2, top, 1);
    canvas.hline(1, 9, 16, top[0]);
    if (variant === 2) {
      canvas.fillRect(1, 11, 1, 1, 'slate');
      canvas.fillRect(16, 11, 1, 1, 'slate');
    } else {
      canvas.fillRect(2, 11, 2, 1, top[2]);
      canvas.fillRect(14, 11, 2, 1, top[2]);
    }
    return canvas;
  });
}

function plantSmall(canvas, left, top) {
  canvas.fillEllipse(left, top, 4, 4, 'leaf');
  canvas.set(left + 1, top + 1, 'leaf-light');
  canvas.fillRect(left, top + 4, 4, 4, 'white');
  canvas.hline(left, top + 7, 4, 'cloud');
}

export function loungeProps() {
  return {
    'sofa-red': sofa(TONES.red),
    'sofa-blue': sofa(TONES.blue),
    'sofa-green': sofa(TONES.leaf),
    armchair: armchair(),
    'coffee-table': coffeeTable(),
    ottoman: ottoman(),
    'side-table': sideTable(),
    'pool-table': poolTable(),
    'game-table': gameTable(),
    bookcase: bookcase(),
    fireplace: fireplace(),
    'floor-lamp': floorLamp(),
    plant: variants((variant) => plantProp(14, 24, variant)),
    piano: piano(),
    'tv-cabinet': tvCabinet(),
    'record-cabinet': recordCabinet(),
    'bar-cart': barCart(),
    painting: variants((variant) => paintingProp(18, 14, variant)),
    mirror: variants((variant) => mirrorProp(12, 18, variant)),
    clock: variants((variant) => clockProp(variant)),
    sconce: variants((variant) => sconceProp(8, 9, variant, true)),
    shelf: shelf(),
  };
}

export const loungeGroup = {
  name: 'lounge',
  draw() {
    return propSprites('lounge', loungeProps(), [[18, 11]]);
  },
};
