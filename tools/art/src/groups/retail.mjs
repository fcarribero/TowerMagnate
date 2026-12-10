import { shopLooks } from '../units/retail.mjs';
import { closedShopOverlay } from '../units/storefront.mjs';
import { propSprites } from './office.mjs';
import {
  TONES,
  block,
  books,
  clockProp,
  cv,
  legs,
  mirrorProp,
  plantProp,
  posterProp,
  variants,
} from './restaurant.mjs';

// Shop props for the four lines a shop can sell (clothes, books, grocery, electronics), placed
// by the client on top of the line's bare shop (units/retail-shop[-line]/empty_day). Looks:
// `idle` is the shop open, `busy` is the shop with customers in (lights on screens, goods on
// the counter). Customers and staff walk in as people, never as part of a prop; a mannequin is
// a dress form with no head. Every kind has three variants that differ in shape or material.
// The overlay `retail/overlay/<line>-closed` is the line's unlit sign and shutter.
// The sizes here must match InteriorSpecs.RetailLines in
// apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

const r = Math.round;
const CLOTH = ['cloth-red', 'cloth-blue', 'mustard', 'leaf', 'white', 'navy', 'dusk'];

// A shelf unit: a frame with `rows` compartments, each filled by `fill(canvas, x, y, w, h, row)`.
function shelves(canvas, left, top, width, height, tones, rows, fill, inset = 1) {
  block(canvas, left, top, width, height, tones, 1);
  const inner = height - 2;
  const rowHeight = Math.floor(inner / rows);
  for (let row = 0; row < rows; row++) {
    const y = top + 1 + row * rowHeight;
    canvas.fillRect(left + inset, y, width - inset * 2, rowHeight - 1, tones[2]);
    fill(canvas, left + inset, y, width - inset * 2, rowHeight - 1, row);
    canvas.hline(left + inset, y + rowHeight - 1, width - inset * 2, tones[0]);
  }
}

function folded(canvas, x, bottom, width, count, seed) {
  for (let i = 0; i < count; i++) {
    const color = CLOTH[(seed + i) % CLOTH.length];
    canvas.fillRect(x, bottom - (i + 1) * 2, width, 2, color);
    canvas.hline(x, bottom - (i + 1) * 2, width, i % 2 === 0 ? 'white' : color);
  }
}

// The till on a counter, 27 by 15. With customers in, a bag waits on it.
function cashCounter() {
  return variants((variant, busy) => {
    const canvas = cv(27, 15);
    const tones = [TONES.wood, TONES.paper, TONES.dark][variant];
    canvas.fillRect(3, 3, 7, 3, 'charcoal');
    canvas.fillRect(4, 1, 5, 3, 'slate');
    canvas.fillRect(5, 2, 3, 1, busy ? 'lamp-glow' : 'sky');
    if (variant === 0) {
      canvas.fillRect(13, 3, 5, 3, 'cloud');
      canvas.hline(13, 3, 5, 'white');
    } else if (variant === 1) {
      canvas.fillRoundRect(13, 2, 6, 4, 2, 'glass');
      canvas.hline(14, 2, 4, 'white');
    } else {
      canvas.fillRect(13, 4, 5, 2, 'cloth-red');
      canvas.fillRect(14, 3, 3, 1, 'mustard');
    }
    block(canvas, 0, 6, 27, 3, tones, 1);
    canvas.hline(1, 6, 25, variant === 1 ? 'white' : tones[0]);
    canvas.fillRect(1, 9, 25, 6, tones[1]);
    canvas.hline(1, 9, 25, tones[2]);
    canvas.hline(1, 14, 25, tones[2]);
    if (variant === 0) {
      canvas.fillRect(4, 10, 8, 4, 'wood-dark');
      canvas.fillRect(15, 10, 8, 4, 'wood-dark');
    } else if (variant === 1) {
      for (let x = 3; x < 24; x += 5) canvas.fillRect(x, 11, 3, 2, 'silver');
    } else {
      canvas.fillRect(2, 10, 23, 1, 'mustard');
    }
    if (busy) {
      canvas.fillRect(20, 1, 5, 5, 'wood-light');
      canvas.hline(20, 1, 5, 'wood');
      canvas.fillRect(24, 2, 1, 4, 'wood');
      canvas.set(22, 3, 'cloth-red');
    }
    return canvas;
  }, ['idle', 'busy']);
}

// A clothes rail, 18 by 15, with hanging garments.
function garmentRack() {
  return variants((variant) => {
    const canvas = cv(18, 15);
    if (variant === 0) {
      canvas.hline(1, 1, 16, 'silver');
      canvas.vline(1, 1, 14, 'gray');
      canvas.vline(16, 1, 14, 'gray');
      canvas.hline(0, 14, 4, 'slate');
      canvas.hline(13, 14, 4, 'slate');
      [[3, 'cloth-red'], [7, 'cloth-blue'], [11, 'mustard']].forEach(([x, color]) => {
        canvas.fillPolygon([[x, 2], [x + 4, 2], [x + 5, 10], [x - 1, 10]], color);
        canvas.vline(x, 2, 8, 'white');
        canvas.set(x + 2, 1, 'gray');
      });
    } else if (variant === 1) {
      canvas.hline(0, 0, 18, 'gray');
      canvas.vline(8, 0, 13, 'gray');
      canvas.fillEllipse(2, 13, 3, 2, 'charcoal');
      canvas.fillEllipse(13, 13, 3, 2, 'charcoal');
      canvas.hline(2, 13, 14, 'slate');
      [[1, 'leaf'], [5, 'cloth-red-light'], [10, 'navy'], [14, 'white']].forEach(([x, color]) => {
        canvas.fillPolygon([[x, 1], [x + 3, 1], [x + 4, 12], [x - 1, 12]], color);
        canvas.hline(x - 1, 12, 5, 'ink');
      });
    } else {
      canvas.hline(1, 1, 16, 'mustard');
      canvas.hline(1, 7, 16, 'mustard');
      canvas.vline(1, 1, 14, 'mustard-dark');
      canvas.vline(16, 1, 14, 'mustard-dark');
      canvas.hline(0, 14, 18, 'mustard-dark');
      for (let i = 0; i < 4; i++) {
        canvas.fillRect(2 + i * 4, 2, 3, 4, CLOTH[i]);
        canvas.fillRect(3 + i * 4, 8, 3, 5, CLOTH[i + 3]);
      }
    }
    return canvas;
  });
}

// A dress form, 5 by 14: a torso on a pole with a base, and no head.
function dressForm() {
  return variants((variant) => {
    const canvas = cv(5, 14);
    const cloth = ['cloth-red', 'cloth-blue', 'cloud'][variant];
    const light = ['cloth-red-light', 'cloth-blue-light', 'white'][variant];
    if (variant === 0) {
      canvas.fillPolygon([[0, 1], [5, 1], [4, 8], [1, 8]], cloth);
      canvas.vline(0, 1, 4, light);
      canvas.fillRect(2, 8, 1, 5, 'charcoal');
      canvas.hline(0, 13, 5, 'charcoal');
    } else if (variant === 1) {
      canvas.fillRoundRect(0, 0, 5, 6, 2, cloth);
      canvas.vline(1, 1, 3, light);
      canvas.fillPolygon([[0, 6], [5, 6], [5, 9], [0, 9]], 'cloth-blue-dark');
      canvas.fillRect(2, 9, 1, 3, 'wood');
      canvas.set(0, 13, 'wood-dark');
      canvas.set(2, 12, 'wood-dark');
      canvas.set(4, 13, 'wood-dark');
      canvas.hline(0, 13, 5, 'wood-dark');
    } else {
      canvas.fillPolygon([[1, 0], [4, 0], [4, 5], [1, 5]], cloth);
      canvas.vline(1, 0, 5, light);
      canvas.fillPolygon([[1, 5], [4, 5], [5, 11], [0, 11]], 'silver');
      canvas.fillRect(2, 11, 1, 2, 'gray');
      canvas.hline(1, 13, 3, 'gray');
    }
    return canvas;
  });
}

// A wall unit of folded clothes, 18 by 21.
function clothesShelf() {
  return variants((variant) => {
    const canvas = cv(18, 21);
    const tones = [TONES.wood, TONES.paper, TONES.metal][variant];
    const rows = variant === 1 ? 4 : 3;
    shelves(canvas, 0, 0, 18, 21, tones, rows, (c, x, y, w, h, row) => {
      const columns = variant === 1 ? 2 : 3;
      const slot = Math.floor(w / columns);
      for (let i = 0; i < columns; i++) {
        const count = Math.max(1, Math.floor(h / 2) - ((row + i) % 2));
        folded(c, x + i * slot + 1, y + h, slot - 2, count, row * 2 + i + variant);
      }
    });
    return canvas;
  });
}

// A floor mirror, 9 by 21, on feet.
function standingMirror() {
  return variants((variant) => {
    const canvas = cv(9, 21);
    const top = mirrorProp(9, 18, variant);
    canvas.stamp(top, 0, 0);
    const foot = ['wood-dark', 'mustard-dark', 'charcoal'][variant];
    canvas.fillRect(0, 18, 2, 3, foot);
    canvas.fillRect(7, 18, 2, 3, foot);
    canvas.hline(0, 20, 9, foot);
    return canvas;
  });
}

// A table of goods, 21 by 11.
function displayTable() {
  return variants((variant) => {
    const canvas = cv(21, 11);
    if (variant === 0) {
      block(canvas, 0, 5, 21, 3, TONES.wood, 1);
      legs(canvas, 1, 19, 8, 11, 'wood-dark', 2);
      folded(canvas, 2, 5, 7, 3, 0);
      folded(canvas, 11, 5, 7, 2, 3);
    } else if (variant === 1) {
      canvas.fillEllipse(1, 5, 19, 3, 'cloud');
      canvas.hline(3, 5, 15, 'white');
      canvas.fillRect(9, 8, 3, 3, 'gray');
      canvas.hline(5, 10, 11, 'gray');
      canvas.fillEllipse(3, 2, 6, 3, 'cloth-red');
      canvas.fillEllipse(12, 2, 6, 3, 'navy');
      canvas.hline(3, 4, 6, 'cloth-red-dark');
      canvas.hline(12, 4, 6, 'charcoal');
    } else {
      canvas.fillRect(0, 4, 21, 4, 'glass');
      canvas.hline(0, 4, 21, 'white');
      canvas.hline(0, 7, 21, 'silver');
      legs(canvas, 0, 21, 8, 11, 'silver', 1);
      canvas.fillRect(3, 5, 5, 2, 'cloth-blue');
      canvas.fillRect(10, 5, 4, 2, 'mustard');
      canvas.fillRect(15, 5, 4, 2, 'leaf');
    }
    return canvas;
  });
}

function shoe(canvas, x, y, color) {
  canvas.fillRect(x, y, 4, 2, color);
  canvas.fillRect(x, y - 1, 2, 1, color);
  canvas.hline(x, y + 2, 5, 'charcoal');
}

// A rack of shoes, 15 by 12.
function shoeRack() {
  return variants((variant) => {
    const canvas = cv(15, 12);
    if (variant === 0) {
      canvas.fillRect(0, 0, 1, 12, 'wood-dark');
      canvas.fillRect(14, 0, 1, 12, 'wood-dark');
      for (const y of [3, 7, 11]) {
        canvas.hline(0, y, 15, 'wood');
        shoe(canvas, 2, y - 3, 'cloth-red');
        shoe(canvas, 8, y - 3, y > 7 ? 'navy' : 'mustard');
      }
    } else if (variant === 1) {
      canvas.fillPolygon([[0, 11], [15, 11], [15, 9], [0, 3]], 'gray');
      canvas.fillRect(0, 9, 15, 3, 'slate');
      for (let i = 0; i < 3; i++) shoe(canvas, 1 + i * 5, 3 + i * 2 - 1, ['leaf', 'cloth-blue', 'dusk'][i]);
      canvas.hline(0, 11, 15, 'charcoal');
    } else {
      block(canvas, 0, 4, 15, 4, TONES.red, 1);
      legs(canvas, 1, 13, 8, 12, 'charcoal', 2);
      shoe(canvas, 2, 1, 'white');
      shoe(canvas, 8, 1, 'cloud');
      canvas.fillRect(11, 2, 3, 2, 'mustard');
    }
    return canvas;
  });
}

// A bookcase, 24 by 21.
function bookcase() {
  return variants((variant) => {
    const canvas = cv(24, 21);
    const tones = [TONES.wood, TONES.dark, TONES.paper][variant];
    const rows = variant === 1 ? 4 : 3;
    shelves(canvas, 0, 0, 24, 21, tones, rows, (c, x, y, w, h, row) => {
      books(c, x + 1, y + h, w - 2, h - 1, row * 3 + variant * 2);
    });
    return canvas;
  });
}

// A table with stacks of books, 21 by 12.
function bookTable() {
  return variants((variant) => {
    const canvas = cv(21, 12);
    const tones = [TONES.wood, TONES.paper, TONES.blue][variant];
    block(canvas, 0, 6, 21, 2, tones, 1);
    legs(canvas, 1, 19, 8, 12, tones[2], 2);
    if (variant === 2) canvas.hline(1, 8, 19, tones[2]);
    for (const [x, count] of [[2, 3], [8, 2], [14, 4]]) {
      for (let i = 0; i < count; i++) {
        const color = ['cloth-red', 'cloth-blue', 'leaf', 'mustard', 'cloud'][(x + i + variant) % 5];
        canvas.fillRect(x, 5 - i, 5, 1, color);
      }
      canvas.hline(x, 5 - count, 5, 'white');
    }
    return canvas;
  });
}

// A reading chair, 12 by 12: an armchair, a wing chair and a bean bag.
function readingChair() {
  return variants((variant) => {
    const canvas = cv(12, 12);
    if (variant === 0) {
      block(canvas, 2, 0, 8, 8, TONES.red, 2);
      block(canvas, 0, 4, 3, 6, TONES.red, 1);
      block(canvas, 9, 4, 3, 6, TONES.red, 1);
      block(canvas, 3, 6, 6, 3, TONES.red, 1);
      canvas.fillRect(1, 10, 2, 2, 'wood-dark');
      canvas.fillRect(9, 10, 2, 2, 'wood-dark');
    } else if (variant === 1) {
      block(canvas, 1, 0, 10, 8, TONES.blue, 3);
      block(canvas, 0, 3, 3, 7, TONES.blue, 1);
      block(canvas, 9, 3, 3, 7, TONES.blue, 1);
      block(canvas, 3, 6, 6, 3, TONES.blue, 1);
      canvas.fillRect(2, 10, 1, 2, 'wood-dark');
      canvas.fillRect(9, 10, 1, 2, 'wood-dark');
      canvas.set(5, 3, 'mustard');
      canvas.set(6, 3, 'mustard');
    } else {
      canvas.fillEllipse(0, 3, 12, 9, 'mustard');
      canvas.fillEllipse(1, 0, 8, 7, 'mustard');
      canvas.fillEllipse(2, 1, 4, 3, 'mustard-light');
      canvas.fillEllipse(3, 6, 7, 5, 'mustard-dark');
      canvas.hline(2, 11, 8, 'mustard-dark');
    }
    return canvas;
  });
}

// A magazine rack, 12 by 15.
function magazineRack() {
  return variants((variant) => {
    const canvas = cv(12, 15);
    const tones = [TONES.wood, TONES.metal, TONES.dark][variant];
    block(canvas, 0, 1, 12, 14, tones, 1);
    const covers = ['cloth-red', 'sky', 'mustard', 'leaf', 'white', 'cloth-blue'];
    for (let row = 0; row < 3; row++) {
      const y = 2 + row * 4;
      canvas.fillRect(1, y, 10, 3, tones[2]);
      for (let i = 0; i < 3; i++) {
        canvas.fillRect(1 + i * 3, y - (row === 0 ? 1 : 0), 3, 3 + (row === 0 ? 1 : 0), covers[(row * 3 + i + variant) % 6]);
        canvas.set(1 + i * 3, y - (row === 0 ? 1 : 0), 'white');
      }
      canvas.hline(0, y + 3, 12, tones[0]);
    }
    return canvas;
  });
}

// A grocery shelf of cans and boxes, 18 by 21.
function grocerShelf() {
  return variants((variant) => {
    const canvas = cv(18, 21);
    const tones = [TONES.metal, TONES.wood, TONES.blue][variant];
    shelves(canvas, 0, 0, 18, 21, tones, 3, (c, x, y, w, h, row) => {
      for (let i = 0; i < Math.floor(w / 3); i++) {
        const color = ['cloth-red', 'mustard', 'leaf', 'cloth-blue', 'white'][(row * 2 + i + variant) % 5];
        const tall = h - ((i + row) % 2);
        if ((i + row + variant) % 3 === 0) {
          c.fillRect(x + i * 3, y + h - tall, 2, tall, color);
        } else {
          c.fillRoundRect(x + i * 3, y + h - tall + 1, 3, tall - 1, 1, color);
        }
        c.set(x + i * 3, y + h - tall + 1, 'white');
      }
    });
    return canvas;
  });
}

// A crate of fruit and vegetables, 17 by 12.
function produceStand() {
  return variants((variant) => {
    const canvas = cv(17, 12);
    const tones = [TONES.wood, TONES.leaf, TONES.dark][variant];
    block(canvas, 0, 6, 17, 6, tones, 1);
    canvas.fillRect(1, 7, 15, 1, tones[2]);
    const colors = [
      ['cloth-red', 'leaf', 'mustard'],
      ['leaf-light', 'leaf', 'dusk'],
      ['dusk', 'cloth-red', 'leaf-light'],
    ][variant];
    for (let i = 0; i < 5; i++) {
      const color = colors[i % 3];
      const y = i % 2 === 0 ? 2 : 3;
      canvas.fillEllipse(1 + i * 3, y, 4, 4, color);
      canvas.set(2 + i * 3, y + 1, 'white');
    }
    canvas.hline(1, 6, 15, tones[2]);
    if (variant === 1) {
      canvas.fillRect(0, 1, 1, 6, 'wood-dark');
      canvas.fillRect(16, 1, 1, 6, 'wood-dark');
    }
    return canvas;
  });
}

// A cold cabinet of drinks and dairy, 15 by 21.
function grocerFridge() {
  return variants((variant) => {
    const canvas = cv(15, 21);
    const tones = [TONES.steel, TONES.blue, TONES.paper][variant];
    block(canvas, 0, 0, 15, 21, tones, 1);
    canvas.fillRect(1, 1, 13, 2, variant === 2 ? 'cloth-blue' : 'white');
    canvas.fillRect(1, 4, 13, 15, 'glass');
    canvas.vline(2, 5, 5, 'white');
    for (let row = 0; row < 3; row++) {
      const y = 5 + row * 5;
      for (let i = 0; i < 4; i++) {
        const color = ['white', 'sky', 'mustard', 'cloth-red', 'leaf'][(row * 2 + i + variant) % 5];
        if (variant === 1) canvas.fillRect(2 + i * 3, y, 2, 4, color);
        else canvas.fillRoundRect(2 + i * 3, y, 3, 4, 1, color);
      }
      canvas.hline(1, y + 4, 13, 'silver');
    }
    canvas.vline(13, 6, 6, 'silver');
    canvas.fillRect(1, 19, 13, 1, tones[2]);
    canvas.hline(2, 20, 3, 'charcoal');
    canvas.hline(10, 20, 3, 'charcoal');
    return canvas;
  });
}

// A chest freezer with sliding glass lids, 24 by 12.
function chestFreezer() {
  return variants((variant) => {
    const canvas = cv(24, 12);
    const tones = [TONES.paper, TONES.blue, TONES.steel][variant];
    block(canvas, 0, 3, 24, 8, tones, 2);
    canvas.fillRect(2, 0, 20, 4, 'glass');
    canvas.hline(2, 0, 20, 'white');
    canvas.vline(12, 0, 4, 'silver');
    canvas.hline(2, 3, 20, 'silver');
    canvas.set(4, 1, 'white');
    canvas.set(5, 1, 'white');
    canvas.fillRect(3, 5, 18, 1, tones[2]);
    canvas.fillRect(3, 7, 4, 2, 'cloth-red');
    canvas.fillRect(9, 7, 4, 2, 'mustard');
    canvas.fillRect(15, 7, 4, 2, 'leaf');
    if (variant === 1) canvas.hline(3, 9, 18, 'white');
    canvas.fillRect(1, 11, 3, 1, 'charcoal');
    canvas.fillRect(20, 11, 3, 1, 'charcoal');
    return canvas;
  });
}

// A shelf of bread, 18 by 15.
function breadShelf() {
  return variants((variant) => {
    const canvas = cv(18, 15);
    const tones = [TONES.wood, TONES.paper, TONES.dark][variant];
    shelves(canvas, 0, 0, 18, 15, tones, 2, (c, x, y, w, h, row) => {
      for (let i = 0; i < 3; i++) {
        const loaf = ['wood-light', 'mustard-light', 'dusk'][(i + row + variant) % 3];
        if ((i + row) % 2 === 0) {
          c.fillEllipse(x + i * 5, y + h - 4, 5, 4, loaf);
          c.hline(x + i * 5 + 1, y + h - 4, 3, 'white');
        } else {
          c.fillRect(x + i * 5, y + h - 4, 5, 4, loaf);
          c.fillRect(x + i * 5, y + h - 4, 5, 1, 'mustard');
          c.set(x + i * 5 + 2, y + h - 3, 'mustard-dark');
        }
      }
    });
    return canvas;
  });
}

// Shopping baskets, 9 by 9: a stack of two red plastic ones, a round wire one with a handle
// and a square wooden crate with fruit in it.
function baskets() {
  return variants((variant) => {
    const canvas = cv(9, 9);
    if (variant === 0) {
      for (const [x, y] of [[0, 3], [2, 0]]) {
        block(canvas, x, y + 2, 7, 4, TONES.red, 1);
        canvas.fillRect(x + 1, y + 2, 5, 1, 'cloth-red-dark');
        canvas.hline(x + 1, y + 4, 5, 'cloth-red-dark');
        canvas.hline(x + 1, y + 1, 5, 'silver');
        canvas.set(x, y + 2, 'silver');
        canvas.set(x + 6, y + 2, 'silver');
      }
      canvas.hline(0, 8, 8, 'cloth-red-dark');
    } else if (variant === 1) {
      // A round wire basket with an arched handle.
      canvas.fillRect(1, 1, 1, 3, 'gray');
      canvas.fillRect(7, 1, 1, 3, 'gray');
      canvas.hline(2, 0, 5, 'silver');
      canvas.fillEllipse(0, 3, 9, 6, 'gray');
      canvas.fillEllipse(1, 4, 7, 4, 'slate');
      canvas.hline(1, 3, 7, 'silver');
      for (const x of [2, 4, 6]) canvas.vline(x, 4, 4, 'gray');
      canvas.hline(2, 6, 5, 'silver');
    } else {
      // A square wooden crate of oranges.
      canvas.fillEllipse(0, 1, 4, 4, 'dusk');
      canvas.fillEllipse(4, 0, 4, 4, 'mustard');
      canvas.fillEllipse(2, 2, 4, 4, 'dusk');
      canvas.set(1, 2, 'white');
      canvas.set(5, 1, 'white');
      block(canvas, 0, 4, 9, 5, TONES.wood, 0);
      canvas.hline(0, 6, 9, 'wood-dark');
      canvas.vline(4, 4, 5, 'wood-dark');
    }
    return canvas;
  });
}

// A price board on the wall, 18 by 11.
function priceBoard() {
  return variants((variant) => {
    const canvas = cv(18, 11);
    const edge = ['wood-dark', 'cloth-red-dark', 'slate'][variant];
    const face = ['charcoal', 'white', 'navy'][variant];
    const text = ['white', 'charcoal', 'cloud'][variant];
    canvas.fillRoundRect(0, 0, 18, 11, 1, edge);
    canvas.fillRect(1, 1, 16, 9, face);
    canvas.fillRect(2, 2, 14, 2, ['mustard', 'cloth-red', 'mustard-dark'][variant]);
    for (let row = 0; row < 3; row++) {
      canvas.hline(2, 5 + row * 2, 8, text);
      canvas.fillRect(12, 5 + row * 2, 4, 1, ['mustard-light', 'cloth-red', 'lamp'][variant]);
    }
    return canvas;
  });
}

function screenOn(canvas, left, top, width, height, on, color = 'sky') {
  canvas.fillRect(left, top, width, height, on ? color : 'slate');
  if (on) {
    canvas.hline(left, top, width, 'white');
    canvas.hline(left, top + height - 1, width, 'cloth-blue');
  } else {
    canvas.hline(left, top, Math.max(1, r(width / 2)), 'gray');
  }
}

// A television on a stand, 18 by 17.
function tvStand() {
  return variants((variant, busy) => {
    const canvas = cv(18, 17);
    if (variant === 0) {
      canvas.fillRoundRect(0, 0, 18, 11, 1, 'charcoal');
      screenOn(canvas, 1, 1, 16, 9, busy);
      block(canvas, 1, 11, 16, 6, TONES.wood, 1);
      canvas.fillRect(2, 12, 14, 3, 'wood-dark');
      canvas.fillRect(3, 13, 5, 1, 'charcoal');
    } else if (variant === 1) {
      canvas.fillRoundRect(1, 0, 16, 9, 1, 'ink');
      screenOn(canvas, 2, 1, 14, 7, busy, 'cloth-red-light');
      canvas.fillRect(8, 9, 2, 2, 'gray');
      canvas.fillRect(5, 11, 8, 1, 'gray');
      canvas.fillRect(0, 12, 18, 5, 'slate');
      canvas.fillRect(1, 13, 16, 3, 'charcoal');
      canvas.hline(0, 12, 18, 'gray');
    } else {
      canvas.fillRoundRect(0, 0, 18, 12, 2, 'navy');
      screenOn(canvas, 2, 2, 14, 8, busy, 'leaf-light');
      block(canvas, 3, 12, 12, 5, TONES.paper, 1);
      canvas.fillRect(5, 14, 8, 1, 'gray');
    }
    return canvas;
  }, ['idle', 'busy']);
}

// A wall of screens, 23 by 9.
function tvWall() {
  return variants((variant, busy) => {
    const canvas = cv(23, 9);
    if (variant === 0) {
      canvas.fillRoundRect(0, 0, 23, 9, 1, 'charcoal');
      screenOn(canvas, 1, 1, 21, 7, busy);
      if (busy) {
        canvas.fillEllipse(14, 2, 5, 4, 'cloth-red');
        canvas.fillRect(4, 3, 6, 1, 'white');
      }
    } else if (variant === 1) {
      for (const x of [0, 8, 16]) {
        canvas.fillRoundRect(x, 1, 7, 7, 1, 'ink');
        screenOn(canvas, x + 1, 2, 5, 5, busy, ['sky', 'leaf-light', 'dusk'][x / 8]);
      }
      canvas.hline(0, 0, 23, 'gray');
    } else {
      canvas.fillRoundRect(0, 0, 11, 9, 1, 'slate');
      canvas.fillRoundRect(12, 0, 11, 9, 1, 'slate');
      screenOn(canvas, 1, 1, 9, 7, busy, 'cloth-blue-light');
      screenOn(canvas, 13, 1, 9, 7, busy, 'mustard-light');
    }
    return canvas;
  }, ['idle', 'busy']);
}

// A table with a computer, 24 by 14.
function computerTable() {
  return variants((variant, busy) => {
    const canvas = cv(24, 14);
    const tones = [TONES.wood, TONES.paper, TONES.dark][variant];
    block(canvas, 0, 8, 24, 2, tones, 1);
    legs(canvas, 1, 22, 10, 14, tones[2], 2);
    if (variant === 0) {
      canvas.fillRoundRect(3, 0, 10, 7, 1, 'charcoal');
      screenOn(canvas, 4, 1, 8, 5, busy);
      canvas.fillRect(7, 7, 2, 1, 'gray');
      canvas.fillRect(15, 3, 4, 5, 'cloud');
      canvas.fillRect(16, 4, 2, 1, 'gray');
    } else if (variant === 1) {
      canvas.fillRoundRect(2, 3, 9, 5, 1, 'silver');
      canvas.fillRect(3, 4, 7, 3, busy ? 'sky' : 'slate');
      canvas.hline(1, 7, 11, 'gray');
      canvas.fillRoundRect(14, 1, 8, 6, 1, 'charcoal');
      screenOn(canvas, 15, 2, 6, 4, busy);
      canvas.set(17, 7, 'gray');
    } else {
      canvas.fillRoundRect(2, 1, 9, 6, 1, 'ink');
      screenOn(canvas, 3, 2, 7, 4, busy, 'leaf-light');
      canvas.fillRoundRect(13, 1, 9, 6, 1, 'ink');
      screenOn(canvas, 14, 2, 7, 4, busy, 'dusk');
    }
    return canvas;
  }, ['idle', 'busy']);
}

// A counter of phones on display, 18 by 12.
function phoneCounter() {
  return variants((variant, busy) => {
    const canvas = cv(18, 12);
    const tones = [TONES.paper, TONES.dark, TONES.wood][variant];
    block(canvas, 0, 5, 18, 7, tones, 1);
    canvas.fillRect(1, 8, 16, 3, tones[2]);
    canvas.fillRect(2, 9, 14, 1, tones[1]);
    for (let i = 0; i < 4; i++) {
      const x = 2 + i * 4;
      canvas.fillRect(x, 2, 3, 3, 'charcoal');
      canvas.fillRect(x + 1, 2, 1, 2, busy ? 'sky-light' : 'slate');
      canvas.hline(x, 5, 3, 'gray');
    }
    if (variant === 2) canvas.fillRect(0, 4, 18, 1, 'wood-light');
    if (busy) canvas.hline(1, 6, 16, 'lamp-glow');
    return canvas;
  }, ['idle', 'busy']);
}

// A speaker on a stand, 8 by 15.
function speaker() {
  return variants((variant) => {
    const canvas = cv(8, 15);
    if (variant === 0) {
      block(canvas, 0, 0, 8, 12, TONES.dark, 1);
      canvas.fillEllipse(1, 1, 6, 5, 'ink');
      canvas.fillEllipse(2, 2, 4, 3, 'gray');
      canvas.fillEllipse(2, 7, 4, 4, 'ink');
      canvas.fillEllipse(3, 8, 2, 2, 'slate');
      canvas.fillRect(2, 12, 4, 3, 'charcoal');
    } else if (variant === 1) {
      block(canvas, 1, 0, 6, 15, TONES.wood, 1);
      canvas.fillEllipse(2, 1, 4, 4, 'charcoal');
      canvas.fillEllipse(2, 6, 4, 6, 'charcoal');
      canvas.set(3, 2, 'gray');
      canvas.set(3, 8, 'gray');
    } else {
      canvas.fillRoundRect(0, 0, 8, 10, 2, 'cloud');
      canvas.fillEllipse(1, 1, 6, 8, 'charcoal');
      canvas.fillEllipse(2, 3, 4, 4, 'gray');
      canvas.vline(3, 10, 5, 'gray');
      canvas.hline(0, 14, 8, 'gray');
    }
    return canvas;
  });
}

// A shelf of boxed products, 18 by 18.
function boxShelf() {
  return variants((variant) => {
    const canvas = cv(18, 18);
    const tones = [TONES.metal, TONES.dark, TONES.wood][variant];
    shelves(canvas, 0, 0, 18, 18, tones, 3, (c, x, y, w, h, row) => {
      let cursor = x;
      let i = row + variant;
      while (cursor + 3 <= x + w) {
        const bw = 3 + (i % 2);
        const bh = h - (i % 3 === 0 ? 1 : 0);
        const color = ['cloth-blue', 'cloth-red', 'white', 'mustard', 'leaf'][i % 5];
        c.fillRect(cursor, y + h - bh, Math.min(bw, x + w - cursor), bh, color);
        c.set(cursor, y + h - bh, 'white');
        cursor += bw;
        i++;
      }
    });
    return canvas;
  });
}

export function retailProps() {
  return {
    'cash-counter': cashCounter(),
    'shop-poster': variants((variant) => posterProp(12, 11, variant)),
    'plant-medium': variants((variant) => plantProp(11, 18, variant)),
    clock: variants((variant) => clockProp(variant)),
    'garment-rack': garmentRack(),
    'dress-form': dressForm(),
    'clothes-shelf': clothesShelf(),
    'standing-mirror': standingMirror(),
    'display-table': displayTable(),
    'shoe-rack': shoeRack(),
    bookcase: bookcase(),
    'book-table': bookTable(),
    'reading-chair': readingChair(),
    'magazine-rack': magazineRack(),
    'grocer-shelf': grocerShelf(),
    'produce-stand': produceStand(),
    'grocer-fridge': grocerFridge(),
    'chest-freezer': chestFreezer(),
    'bread-shelf': breadShelf(),
    baskets: baskets(),
    'price-board': priceBoard(),
    'tv-stand': tvStand(),
    'tv-wall': tvWall(),
    'computer-table': computerTable(),
    'phone-counter': phoneCounter(),
    speaker: speaker(),
    'box-shelf': boxShelf(),
  };
}

/** The shop lines and the units/ subject of each line's bare shop. */
export const RETAIL_LINES = {
  clothes: 'retail-shop',
  books: 'retail-shop-books',
  grocery: 'retail-shop-grocery',
  electronics: 'retail-shop-electronics',
};

export const retailGroup = {
  name: 'retail',
  draw() {
    return propSprites(
      'retail',
      retailProps(),
      [],
      Object.entries(RETAIL_LINES).map(([line, subject]) => ({
        id: `retail/overlay/${line}-closed`,
        canvas: closedShopOverlay(12, shopLooks[subject]),
      })),
    );
  },
};
