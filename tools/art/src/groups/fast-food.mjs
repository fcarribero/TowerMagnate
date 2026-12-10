import { fastFoodLook } from '../units/food.mjs';
import { closedShopOverlay } from '../units/storefront.mjs';
import { propSprites } from './office.mjs';
import {
  TONES,
  block,
  bottle,
  clockProp,
  cv,
  legs,
  plantProp,
  tumbler,
  variants,
} from './restaurant.mjs';

// Fast food props, placed by the client on top of the bare shop (units/fast-food/empty_day).
// Looks: `idle` is the shop open and waiting, `busy` is the shop serving (food on the grill and
// on the tables). Customers and crew walk in as people, never as part of a prop. Every kind has
// three variants that differ in shape or material.
// The overlay `fast-food/overlay/closed` is the sign with its lights off and the shutter down.
// The sizes here must match InteriorSpecs.FastFood in
// apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

const r = Math.round;

// A burger drawn flat: bun, leaf, patty and bun, `width` wide, 5 rows tall.
function burger(canvas, left, top, width = 6) {
  canvas.fillEllipse(left, top, width, 3, 'mustard');
  canvas.hline(left + 1, top, width - 2, 'mustard-light');
  canvas.hline(left, top + 2, width, 'leaf');
  canvas.hline(left, top + 3, width, 'wood-dark');
  canvas.hline(left + 1, top + 4, width - 2, 'mustard-dark');
}

function fries(canvas, left, top) {
  canvas.fillRect(left, top, 4, 2, 'mustard-light');
  canvas.set(left + 1, top - 1, 'mustard-light');
  canvas.set(left + 3, top - 1, 'mustard');
  canvas.fillRect(left, top + 2, 4, 3, 'cloth-red');
  canvas.hline(left, top + 2, 4, 'cloth-red-light');
}

function cup(canvas, left, top, color = 'cloth-red') {
  canvas.fillRect(left, top, 3, 1, 'white');
  canvas.fillRect(left, top + 1, 3, 3, color);
  canvas.set(left + 1, top + 2, 'white');
}

// The till on a counter.
function register(canvas, left, top) {
  canvas.fillRect(left, top + 2, 6, 3, 'charcoal');
  canvas.fillRect(left + 1, top, 4, 3, 'slate');
  canvas.fillRect(left + 2, top + 1, 2, 1, 'sky');
  canvas.hline(left, top + 2, 6, 'gray');
}

// The service counter, 39 by 15. Serving, a bag and a drink wait on it.
function counter() {
  return variants((variant, busy) => {
    const canvas = cv(39, 15);
    const tones = [TONES.wood, TONES.red, TONES.steel][variant];
    register(canvas, 4, 1);
    if (variant === 2) {
      // A glass guard over the counter.
      canvas.fillRect(13, 0, 24, 6, 'glass');
      canvas.hline(13, 0, 24, 'white');
      canvas.vline(13, 0, 6, 'silver');
      canvas.vline(36, 0, 6, 'silver');
    } else if (variant === 1) {
      canvas.fillRect(14, 1, 8, 5, 'charcoal');
      canvas.fillRect(15, 2, 6, 3, 'lamp');
      canvas.hline(15, 2, 6, 'lamp-glow');
    } else {
      canvas.fillRect(14, 3, 5, 3, 'cloud');
      canvas.hline(14, 3, 5, 'white');
      canvas.fillRect(21, 4, 4, 2, 'silver');
    }
    block(canvas, 0, 6, 39, 3, tones, 1);
    canvas.hline(1, 6, 37, variant === 2 ? 'white' : tones[0]);
    canvas.fillRect(1, 9, 37, 6, tones[1]);
    canvas.hline(1, 9, 37, tones[2]);
    canvas.hline(1, 14, 37, tones[2]);
    if (variant === 0) {
      for (let x = 7; x < 37; x += 8) canvas.vline(x, 10, 4, 'wood-dark');
    } else if (variant === 1) {
      canvas.fillRect(1, 11, 37, 2, 'white');
      for (let x = 3; x < 36; x += 4) canvas.fillRect(x, 11, 2, 2, 'cloth-red-light');
    } else {
      canvas.fillRect(3, 10, 14, 4, 'gray-dark');
      canvas.fillRect(22, 10, 14, 4, 'gray-dark');
      canvas.fillRect(4, 11, 12, 2, 'gray');
      canvas.fillRect(23, 11, 12, 2, 'gray');
    }
    if (busy) {
      // A paper bag and a drink.
      canvas.fillRect(28, 1, 5, 5, 'wood-light');
      canvas.hline(28, 1, 5, 'wood');
      canvas.fillRect(32, 2, 1, 4, 'wood');
      cup(canvas, 34, 2);
    }
    return canvas;
  }, ['idle', 'busy']);
}

// A table with a bench on each side, 27 by 15. Serving, a tray waits on the table.
function booth() {
  return variants((variant, busy) => {
    const canvas = cv(27, 15);
    const seat = [TONES.red, TONES.blue, TONES.mustard][variant];
    const base = [TONES.wood, TONES.metal, TONES.wood][variant];
    for (const flip of [false, true]) {
      const x = flip ? 21 : 0;
      const back = flip ? 24 : 0;
      block(canvas, back, 2, 3, 11, seat, 1);
      block(canvas, x, 8, 6, 5, seat, 1);
      canvas.fillRect(flip ? 21 : 3, 13, 3, 2, 'charcoal');
    }
    // The table.
    canvas.fillRoundRect(6, 5, 15, 2, 1, base[0]);
    canvas.hline(7, 5, 13, variant === 1 ? 'white' : 'wood-light');
    canvas.fillRect(7, 7, 13, 1, base[2]);
    canvas.fillRect(13, 8, 2, 6, 'charcoal');
    canvas.fillRect(11, 14, 6, 1, 'charcoal');
    if (variant === 2) {
      canvas.fillRect(8, 3, 3, 2, 'cloud');
      canvas.set(9, 2, 'cloth-red');
    }
    if (busy) {
      canvas.fillRect(9, 3, 9, 2, 'cloth-red');
      canvas.hline(9, 3, 9, 'cloth-red-light');
      burger(canvas, 10, -1 + 0, 4);
      fries(canvas, 15, 0);
    }
    return canvas;
  }, ['idle', 'busy']);
}

// A table with a chair on each side, facing it, 24 by 14.
function tableChairs() {
  return variants((variant, busy) => {
    const canvas = cv(24, 14);
    const chair = [TONES.red, TONES.blue, TONES.mustard][variant];
    for (const flip of [false, true]) {
      const x = flip ? 18 : 0;
      canvas.fillRect(flip ? 22 : 0, 2, 2, 7, chair[1]);
      canvas.set(flip ? 22 : 0, 2, chair[0]);
      block(canvas, x, 8, 6, 2, chair, 0);
      canvas.fillRect(flip ? x : x + 5, 10, 1, 4, 'charcoal');
      canvas.fillRect(flip ? x + 5 : x, 10, 1, 4, 'charcoal');
    }
    if (variant === 0) {
      canvas.fillEllipse(6, 5, 12, 3, 'white');
      canvas.hline(8, 5, 8, 'cloud');
      canvas.fillRect(11, 8, 2, 5, 'charcoal');
      canvas.fillEllipse(8, 12, 8, 2, 'charcoal');
    } else if (variant === 1) {
      block(canvas, 6, 5, 12, 3, TONES.wood, 1);
      legs(canvas, 7, 10, 8, 14, 'wood-dark', 1);
    } else {
      block(canvas, 6, 5, 12, 2, TONES.steel, 1);
      canvas.hline(7, 5, 10, 'white');
      canvas.fillRect(11, 7, 2, 6, 'slate');
      canvas.fillRect(8, 13, 8, 1, 'slate');
    }
    if (busy) {
      burger(canvas, 8, 0, 5);
      cup(canvas, 15, 1);
    }
    return canvas;
  }, ['idle', 'busy']);
}

// A tall table with two stools, 17 by 15.
function stoolTable() {
  return variants((variant) => {
    const canvas = cv(17, 15);
    const stool = [TONES.red, TONES.blue, TONES.mustard][variant];
    for (const x of [0, 11]) {
      block(canvas, x, 8, 6, 2, stool, 1);
      canvas.vline(x + 3, 10, 5, 'charcoal');
      canvas.hline(x + 1, 14, 5, 'charcoal');
    }
    if (variant === 0) {
      canvas.fillEllipse(3, 1, 11, 3, 'white');
      canvas.hline(5, 1, 7, 'cloud');
      canvas.fillRect(8, 4, 2, 10, 'gray');
      canvas.fillRect(6, 14, 6, 1, 'gray');
    } else if (variant === 1) {
      block(canvas, 3, 1, 11, 3, TONES.wood, 1);
      legs(canvas, 4, 9, 4, 15, 'wood-dark', 1);
    } else {
      canvas.fillRoundRect(4, 0, 9, 8, 2, 'wood');
      canvas.fillRect(4, 3, 9, 1, 'wood-dark');
      canvas.fillRect(4, 6, 9, 1, 'wood-dark');
      canvas.fillRect(5, 1, 7, 1, 'wood-light');
      canvas.fillRect(5, 8, 7, 6, 'wood-dark');
      canvas.hline(4, 14, 9, 'wood-dark');
    }
    return canvas;
  });
}

// A deep fryer, 14 by 15.
function fryer() {
  return variants((variant, busy) => {
    const canvas = cv(14, 15);
    if (variant === 0) {
      block(canvas, 0, 4, 14, 11, TONES.steel, 1);
      canvas.fillRect(1, 5, 12, 3, 'gray-dark');
      canvas.fillRect(2, 6, 4, 2, 'mustard-dark');
      canvas.fillRect(8, 6, 4, 2, 'mustard-dark');
      canvas.fillRect(2, 10, 4, 3, 'gray-dark');
      canvas.fillRect(8, 10, 4, 3, 'gray-dark');
      canvas.set(3, 9, 'lamp');
      canvas.set(9, 9, 'cloth-red');
      for (const x of [3, 9]) canvas.vline(x, 1, 4, 'ink');
      canvas.hline(2, 1, 5, 'ink');
      canvas.hline(8, 1, 5, 'ink');
    } else if (variant === 1) {
      block(canvas, 0, 6, 14, 9, TONES.red, 1);
      canvas.fillRect(1, 5, 12, 2, 'charcoal');
      canvas.fillRect(2, 5, 10, 1, 'mustard-dark');
      canvas.fillRect(2, 9, 10, 4, 'cloth-red-dark');
      canvas.fillRect(3, 10, 8, 2, 'cloth-red');
      canvas.fillRect(5, 0, 1, 5, 'ink');
      canvas.hline(4, 0, 6, 'ink');
      canvas.set(10, 1, 'ink');
    } else {
      block(canvas, 0, 7, 14, 8, TONES.dark, 1);
      canvas.fillRect(1, 3, 12, 5, 'silver');
      canvas.fillRect(2, 4, 10, 3, 'mustard-dark');
      canvas.hline(1, 3, 12, 'white');
      canvas.fillRect(2, 10, 3, 3, 'ink');
      canvas.set(10, 10, 'lamp');
      canvas.set(11, 10, 'cloth-red');
      canvas.fillRect(6, 0, 2, 3, 'gray');
    }
    if (busy) {
      canvas.fillRect(2, variant === 2 ? 1 : 3, 4, 2, 'mustard-light');
      canvas.fillRect(8, variant === 2 ? 1 : 3, 4, 2, 'mustard-light');
      canvas.set(3, variant === 2 ? 0 : 2, 'mustard');
      canvas.set(9, variant === 2 ? 0 : 2, 'mustard');
      canvas.set(2, 8, 'lamp-glow');
    }
    return canvas;
  }, ['idle', 'busy']);
}

// A flat grill, 15 by 15. Serving, patties sizzle on it.
function grill() {
  return variants((variant, busy) => {
    const canvas = cv(15, 15);
    const tones = [TONES.steel, TONES.dark, TONES.red][variant];
    block(canvas, 0, 5, 15, 10, tones, 1);
    canvas.fillRect(0, 4, 15, 2, variant === 1 ? 'slate' : 'silver');
    canvas.fillRect(1, 4, 13, 1, variant === 1 ? 'gray' : 'white');
    canvas.fillRect(1, 6, 13, 1, tones[2]);
    for (let i = 0; i < 4; i++) canvas.fillRect(2 + i * 3, 9, 2, 2, 'ink');
    canvas.set(2, 9, 'lamp');
    canvas.set(11, 9, 'dusk');
    canvas.hline(2, 13, 11, tones[2]);
    if (variant === 0) {
      canvas.fillRect(2, 0, 11, 3, 'gray');
      canvas.hline(2, 0, 11, 'silver');
      canvas.fillRect(1, 3, 13, 1, 'gray-dark');
    } else if (variant === 1) {
      canvas.fillRect(0, 1, 1, 4, 'slate');
      canvas.fillRect(14, 1, 1, 4, 'slate');
      canvas.hline(0, 1, 15, 'gray');
    } else {
      canvas.fillRoundRect(3, 0, 9, 4, 2, 'gray');
      canvas.hline(4, 0, 7, 'silver');
    }
    if (busy) {
      for (const x of [2, 7, 11]) {
        canvas.fillRect(x, 2, 3, 2, 'wood-dark');
        canvas.set(x, 2, 'wood');
      }
      canvas.set(4, 0, 'white');
      canvas.set(9, 1, 'white');
      canvas.set(13, 0, 'white');
      canvas.hline(0, 14, 15, 'dusk');
    }
    return canvas;
  }, ['idle', 'busy']);
}

// A soda fountain, 12 by 18. Serving, a cup fills under a tap.
function sodaFountain() {
  return variants((variant, busy) => {
    const canvas = cv(12, 18);
    const tones = [TONES.red, TONES.blue, TONES.steel][variant];
    if (variant === 2) {
      // Two tall tanks on top of a drip tray.
      canvas.fillRoundRect(1, 0, 4, 6, 1, 'cloth-red');
      canvas.fillRoundRect(7, 0, 4, 6, 1, 'leaf');
      canvas.set(2, 1, 'white');
      canvas.set(8, 1, 'white');
    } else if (variant === 1) {
      canvas.fillRoundRect(2, 0, 8, 6, 2, 'cloth-blue');
      canvas.hline(3, 0, 6, 'cloth-blue-light');
      canvas.fillRect(4, 2, 4, 2, 'white');
    } else {
      canvas.fillRect(2, 1, 8, 5, 'white');
      canvas.fillRect(3, 2, 6, 1, 'cloth-red');
      canvas.fillRect(3, 4, 6, 1, 'mustard');
    }
    block(canvas, 0, 6, 12, 12, tones, 1);
    canvas.fillRect(1, 7, 10, 3, tones[2]);
    for (const [x, color] of [[2, 'cloth-red'], [5, 'mustard'], [8, 'leaf']]) {
      canvas.fillRect(x, 8, 2, 1, color);
      canvas.fillRect(x, 9, 2, 2, 'silver');
    }
    canvas.fillRect(2, 12, 8, 1, 'charcoal');
    canvas.fillRect(2, 13, 8, 3, 'gray-dark');
    canvas.hline(2, 16, 8, 'silver');
    canvas.hline(0, 17, 12, tones[2]);
    if (busy) {
      cup(canvas, 4, 12, 'cloth-red');
      canvas.set(5, 11, 'cloth-red');
      canvas.set(3, 8, 'lamp-glow');
    }
    return canvas;
  }, ['idle', 'busy']);
}

// A milkshake machine, 9 by 17.
function shakeMachine() {
  return variants((variant) => {
    const canvas = cv(9, 17);
    const tones = [TONES.red, TONES.paper, TONES.blue][variant];
    block(canvas, 0, 3, 9, 14, tones, 1);
    if (variant === 0) {
      canvas.fillRect(2, 0, 5, 3, 'silver');
      canvas.fillRect(3, 1, 3, 1, 'white');
    } else if (variant === 1) {
      canvas.fillRoundRect(2, 0, 5, 4, 2, 'cloth-red');
      canvas.hline(3, 0, 3, 'cloth-red-light');
    } else {
      canvas.fillRect(1, 0, 7, 3, 'gray');
      canvas.hline(1, 0, 7, 'silver');
    }
    canvas.fillRect(2, 5, 5, 3, 'charcoal');
    canvas.set(3, 6, 'lamp');
    canvas.set(5, 6, 'leaf');
    canvas.fillRect(2, 9, 5, 4, 'cloud');
    canvas.fillRect(3, 10, 3, 2, variant === 1 ? 'dusk' : 'white');
    canvas.hline(1, 14, 7, tones[2]);
    canvas.hline(0, 16, 9, tones[2]);
    return canvas;
  });
}

// A heated shelf of wrapped burgers, 15 by 18.
function warmer() {
  return variants((variant, busy) => {
    const canvas = cv(15, 18);
    const wraps = busy ? 4 : 2;
    if (variant === 0) {
      // A heat lamp on an arm over two shelves.
      canvas.fillRect(0, 0, 15, 2, 'gray');
      canvas.fillRect(2, 2, 11, 1, busy ? 'lamp-glow' : 'silver');
      block(canvas, 0, 3, 15, 15, TONES.steel, 1);
      canvas.fillRect(1, 4, 13, 5, busy ? 'dusk' : 'gray-dark');
      canvas.fillRect(1, 10, 13, 6, 'gray-dark');
    } else if (variant === 1) {
      // A glass case.
      canvas.fillRoundRect(0, 1, 15, 17, 1, 'slate');
      canvas.fillRect(1, 2, 13, 11, 'glass');
      canvas.hline(1, 2, 13, 'white');
      canvas.vline(2, 3, 5, 'white');
      canvas.fillRect(1, 8, 13, 1, 'silver');
      canvas.fillRect(1, 14, 13, 3, 'charcoal');
      if (busy) canvas.hline(2, 15, 11, 'dusk');
    } else {
      // A wire rack with a dome light.
      canvas.fillRoundRect(2, 0, 11, 4, 2, 'cloth-red');
      canvas.hline(3, 0, 9, 'cloth-red-light');
      if (busy) canvas.hline(3, 4, 9, 'lamp-glow');
      canvas.fillRect(1, 5, 1, 13, 'gray');
      canvas.fillRect(13, 5, 1, 13, 'gray');
      canvas.hline(1, 10, 13, 'gray');
      canvas.hline(1, 17, 13, 'slate');
    }
    // Wrapped burgers on the two shelves.
    const rows = variant === 1 ? [6, 12] : [6, 14];
    for (let row = 0; row < 2; row++) {
      for (let i = 0; i < wraps / 2; i++) {
        const x = 2 + i * 6;
        const y = rows[row] - (variant === 0 ? 1 : 0);
        canvas.fillRect(x, y, 5, 3, row === 0 ? 'mustard-light' : 'cloth-red-light');
        canvas.hline(x, y, 5, 'white');
        canvas.hline(x, y + 2, 5, row === 0 ? 'mustard' : 'cloth-red');
      }
    }
    return canvas;
  }, ['idle', 'busy']);
}

// A drinks fridge with a glass door, 12 by 21.
function drinksFridge() {
  return variants((variant) => {
    const canvas = cv(12, 21);
    const tones = [TONES.red, TONES.steel, TONES.blue][variant];
    block(canvas, 0, 0, 12, 21, tones, 1);
    canvas.fillRect(1, 1, 10, 3, variant === 1 ? 'white' : 'cloud');
    canvas.hline(2, 2, 6, tones[2]);
    canvas.fillRect(1, 5, 10, 13, 'glass');
    canvas.vline(2, 6, 4, 'white');
    for (let row = 0; row < 3; row++) {
      const y = 6 + row * 4;
      for (let i = 0; i < 3; i++) {
        const color = ['cloth-red', 'mustard', 'leaf', 'cloth-blue'][(row + i + variant) % 4];
        canvas.fillRect(2 + i * 3, y, 2, 3, color);
        canvas.set(2 + i * 3, y, 'white');
      }
      canvas.hline(1, y + 3, 10, 'silver');
    }
    canvas.vline(10, 6, 5, 'silver');
    canvas.fillRect(1, 19, 10, 1, tones[2]);
    canvas.fillRect(1, 20, 2, 1, 'charcoal');
    canvas.fillRect(9, 20, 2, 1, 'charcoal');
    return canvas;
  });
}

// A trash bin, 9 by 14.
function trashBin() {
  return variants((variant) => {
    const canvas = cv(9, 14);
    if (variant === 0) {
      block(canvas, 1, 3, 7, 11, TONES.steel, 1);
      canvas.fillRoundRect(0, 1, 9, 3, 1, 'slate');
      canvas.hline(1, 1, 7, 'gray');
      canvas.fillRect(2, 2, 5, 1, 'ink');
      canvas.fillRect(3, 6, 3, 4, 'gray-dark');
      canvas.fillRect(3, 6, 3, 1, 'white');
    } else if (variant === 1) {
      canvas.fillRoundRect(0, 0, 9, 14, 2, 'leaf-dark');
      canvas.fillRect(0, 0, 9, 3, 'leaf');
      canvas.hline(1, 0, 7, 'leaf-light');
      canvas.fillRect(2, 1, 5, 1, 'ink');
      canvas.fillRect(3, 6, 3, 3, 'cloud');
      canvas.fillRect(0, 13, 9, 1, 'ink');
    } else {
      block(canvas, 0, 2, 9, 12, TONES.dark, 1);
      canvas.fillRect(0, 0, 9, 3, 'cloth-blue');
      canvas.hline(0, 0, 9, 'cloth-blue-light');
      canvas.fillRect(2, 1, 5, 1, 'ink');
      canvas.fillRect(3, 6, 3, 4, 'slate');
      canvas.fillRect(1, 13, 2, 1, 'ink');
      canvas.fillRect(6, 13, 2, 1, 'ink');
    }
    return canvas;
  });
}

// Napkins, ketchup and mustard on a stand, 11 by 15.
function condimentStand() {
  return variants((variant) => {
    const canvas = cv(11, 15);
    if (variant === 0) {
      bottle(canvas, 1, 0, 7, 'cloth-red');
      bottle(canvas, 5, 0, 7, 'mustard');
      canvas.fillRect(8, 2, 3, 5, 'white');
      canvas.hline(8, 2, 3, 'cloud');
      block(canvas, 0, 7, 11, 2, TONES.wood, 1);
      canvas.fillRect(1, 9, 9, 5, 'wood-dark');
      canvas.fillRect(2, 10, 7, 3, 'wood');
      canvas.hline(0, 14, 11, 'wood-dark');
    } else if (variant === 1) {
      canvas.fillRoundRect(0, 4, 11, 3, 1, 'silver');
      canvas.fillRect(1, 1, 3, 3, 'cloth-red');
      canvas.fillRect(5, 1, 3, 3, 'mustard');
      canvas.fillRect(9, 1, 2, 3, 'white');
      canvas.vline(5, 7, 7, 'gray');
      canvas.fillRect(2, 14, 7, 1, 'slate');
    } else {
      block(canvas, 0, 6, 11, 9, TONES.red, 1);
      canvas.fillRect(2, 7, 7, 3, 'white');
      canvas.fillRect(3, 8, 5, 1, 'cloth-red');
      canvas.fillRect(1, 2, 4, 4, 'white');
      canvas.fillRect(6, 1, 4, 5, 'cloud');
      canvas.hline(6, 1, 4, 'white');
      canvas.fillRect(3, 11, 5, 3, 'cloth-red-dark');
    }
    return canvas;
  });
}

// A menu panel, `width` by `height`, with rows of items and prices.
function menuPanel(width, height, variant) {
  const canvas = cv(width, height);
  const columns = width > 20 ? 3 : 2;
  const edge = ['charcoal', 'cloth-red-dark', 'wood-dark'][variant];
  const face = ['ink', 'cloud', 'charcoal'][variant];
  const text = ['white', 'charcoal', 'cloud'][variant];
  canvas.fillRoundRect(0, 0, width, height, 1, edge);
  canvas.fillRect(1, 1, width - 2, height - 2, face);
  canvas.fillRect(1, 1, width - 2, 3, ['cloth-red', 'cloth-red', 'mustard-dark'][variant]);
  canvas.hline(2, 2, width - 4, ['mustard-light', 'mustard', 'white'][variant]);
  const colWidth = r((width - 4) / columns);
  for (let c = 0; c < columns; c++) {
    const x = 2 + c * colWidth;
    for (let row = 0; row < Math.floor((height - 6) / 2); row++) {
      canvas.hline(x, 5 + row * 2, colWidth - 2, row % 2 === 0 ? text : 'gray');
    }
    if (variant === 1) canvas.fillRect(x, height - 4, 2, 2, 'mustard');
  }
  return canvas;
}

// A poster of a burger, fries or a cup, 11 by 14.
function promoPoster() {
  return variants((variant) => {
    const canvas = cv(11, 14);
    const backs = ['mustard-light', 'cloth-red', 'sky'];
    canvas.fillRect(0, 0, 11, 14, backs[variant]);
    canvas.hline(0, 0, 11, 'white');
    canvas.fillRect(0, 13, 11, 1, 'charcoal');
    if (variant === 0) {
      burger(canvas, 2, 3, 7);
      canvas.hline(2, 9, 7, 'cloth-red');
      canvas.hline(3, 11, 5, 'white');
    } else if (variant === 1) {
      canvas.fillRect(2, 2, 7, 5, 'mustard-light');
      canvas.vline(3, 1, 2, 'mustard');
      canvas.vline(5, 0, 3, 'mustard-light');
      canvas.vline(7, 1, 2, 'mustard');
      canvas.fillRect(2, 6, 7, 5, 'white');
      canvas.fillRect(3, 7, 5, 3, 'cloth-red-dark');
      canvas.hline(3, 11, 5, 'mustard-light');
    } else {
      canvas.fillRect(3, 6, 5, 5, 'white');
      canvas.fillRect(4, 7, 3, 3, 'cloth-red');
      canvas.fillRect(2, 5, 7, 1, 'cloud');
      canvas.vline(7, 1, 4, 'cloth-red');
      canvas.hline(5, 1, 3, 'cloth-red');
      canvas.hline(3, 12, 5, 'white');
    }
    return canvas;
  });
}

export function fastFoodProps() {
  return {
    fryer: fryer(),
    grill: grill(),
    'soda-fountain': sodaFountain(),
    'shake-machine': shakeMachine(),
    warmer: warmer(),
    'drinks-fridge': drinksFridge(),
    'trash-bin': trashBin(),
    'condiment-stand': condimentStand(),
    'plant-medium': variants((variant) => plantProp(11, 18, variant)),
    'menu-board': variants((variant) => menuPanel(27, 12, variant)),
    'menu-board-small': variants((variant) => menuPanel(15, 12, variant)),
    'promo-poster': promoPoster(),
    clock: variants((variant) => clockProp(variant)),
    counter: counter(),
    booth: booth(),
    'table-chairs': tableChairs(),
    'stool-table': stoolTable(),
  };
}

export const fastFoodGroup = {
  name: 'fast-food',
  draw() {
    return propSprites(
      'fast-food',
      fastFoodProps(),
      [],
      [{ id: 'fast-food/overlay/closed', canvas: closedShopOverlay(16, fastFoodLook) }],
    );
  },
};
