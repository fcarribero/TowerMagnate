import { TONES, bookcase, crate, feetOf, solid } from './fittings.mjs';
import { shopSprites } from './storefront.mjs';

const WIDTH_TILES = 12;
const BASE = feetOf();

const shell = {
  wall: 'cloud',
  wallLight: 'white',
  wallDark: 'silver',
  floor: ['silver', 'gray', 'gray', 'slate'],
};

// A clothes rail: a bar on a post with garments hanging in red and blue.
function garmentRack(room, left) {
  room.fillRoundRect(left, BASE - 22, 22, 2, 1, 'silver');
  const colors = [TONES.red, TONES.blue, TONES.red, TONES.blue, TONES.red];
  colors.forEach((tones, index) => {
    solid(room, left + 1 + index * 4, BASE - 20, 3, 13, tones, 1);
  });
  room.fillRect(left + 10, BASE - 20, 2, 20, 'slate');
  room.fillRoundRect(left + 5, BASE - 1, 12, 2, 1, 'slate');
}

// A shop dummy in a plain finish with a blue top, on a stand. It stands for no one.
function dummy(room, left) {
  room.fillEllipse(left + 3, BASE - 25, 5, 6, 'cloud');
  room.fillRect(left + 4, BASE - 20, 3, 2, 'silver');
  solid(room, left + 1, BASE - 18, 9, 11, TONES.blue, 2);
  room.fillRect(left + 3, BASE - 8, 5, 6, 'cloth-blue-dark');
  room.fillRect(left + 5, BASE - 3, 1, 3, 'slate');
  room.fillRoundRect(left + 1, BASE - 1, 9, 2, 1, 'slate');
}

// A grocery shelf with rows of tins and boxes in four colors.
function grocery(room, left) {
  const top = BASE - 24;
  solid(room, left, top, 24, 25, TONES.metal, 1);
  const goods = ['cloth-red', 'lamp', 'leaf', 'cloth-blue', 'dusk', 'white'];
  [0, 1, 2].forEach((row) => {
    const shelfTop = top + 2 + row * 8;
    room.fillRect(left + 2, shelfTop, 20, 6, 'gray-dark');
    for (let x = 0; x < 5; x++) {
      const color = goods[(x + row * 2) % goods.length];
      room.fillRoundRect(left + 3 + x * 4, shelfTop + 1, 3, 5, 1, color);
    }
    room.hline(left + 1, shelfTop + 6, 22, 'gray-light');
  });
}

function vegetableCrate(room, left) {
  crate(room, left, BASE, 21, 9);
  const colors = ['dusk', 'leaf', 'cloth-red', 'leaf-light', 'dusk', 'leaf'];
  colors.forEach((color, index) => {
    room.fillEllipse(left + 1 + index * 3, BASE - 12 + (index % 2), 4, 4, color);
  });
}

// A wall of televisions on a metal rack.
function televisions(room, left) {
  solid(room, left, BASE - 24, 27, 25, TONES.metal, 1);
  [
    [2, 2, 'sky'],
    [14, 2, 'charcoal'],
    [2, 13, 'charcoal'],
    [14, 13, 'sky'],
  ].forEach(([x, y, color]) => {
    room.fillRoundRect(left + x, BASE - 24 + y, 11, 9, 1, 'ink');
    room.fillRect(left + x + 1, BASE - 24 + y + 1, 9, 7, color);
    if (color === 'sky') {
      room.fillEllipse(left + x + 2, BASE - 24 + y + 4, 8, 6, 'leaf');
      room.fillRect(left + x + 1, BASE - 24 + y + 1, 9, 2, 'sky-light');
    }
  });
}

// A table with two laptops.
function computers(room, left) {
  solid(room, left, BASE - 11, 24, 3, TONES.metal, 1);
  room.fillRect(left + 2, BASE - 8, 2, 8, 'slate');
  room.fillRect(left + 20, BASE - 8, 2, 8, 'slate');
  [3, 14].forEach((x) => {
    room.fillRoundRect(left + x, BASE - 19, 8, 8, 1, 'ink');
    room.fillRect(left + x + 1, BASE - 18, 6, 6, 'cloth-blue-light');
    room.hline(left + x + 2, BASE - 16, 3, 'white');
  });
}

export const shopLooks = {
  'retail-shop': {
    shell,
    signColor: 'cloth-blue',
    textWidth: 36,
    awning: ['cloth-red', 'white'],
    lamps: [36, 108],
    customers: [],
    drawInterior(room) {
      garmentRack(room, 9);
      dummy(room, 38);
      garmentRack(room, 78);
      dummy(room, 117);
    },
  },
  'retail-shop-books': {
    shell: { ...shell, wall: 'concrete-light', wallLight: 'cloud', wallDark: 'concrete' },
    signColor: 'wood-dark',
    textWidth: 42,
    awning: ['leaf', 'cloud'],
    lamps: [36, 108],
    customers: [],
    drawInterior(room) {
      bookcase(room, 6, BASE, 26, 24);
      bookcase(room, 34, BASE, 26, 24);
      bookcase(room, 84, BASE, 26, 24);
      solid(room, 66, BASE - 11, 14, 3, TONES.wood, 1);
      room.fillRect(68, BASE - 8, 2, 8, 'wood-dark');
      room.fillRect(76, BASE - 8, 2, 8, 'wood-dark');
      solid(room, 68, BASE - 15, 8, 4, TONES.red, 1);
      solid(room, 70, BASE - 18, 7, 3, TONES.blue, 1);
    },
  },
  'retail-shop-grocery': {
    shell,
    signColor: 'leaf-dark',
    textWidth: 48,
    awning: ['dusk', 'white'],
    lamps: [36, 108],
    customers: [],
    drawInterior(room) {
      grocery(room, 6);
      vegetableCrate(room, 60);
      grocery(room, 120);
    },
  },
  'retail-shop-electronics': {
    shell: { ...shell, wall: 'silver', wallLight: 'cloud', wallDark: 'gray' },
    signColor: 'charcoal',
    textWidth: 54,
    awning: ['cloth-blue', 'silver'],
    lamps: [36, 108],
    customers: [],
    drawInterior(room) {
      televisions(room, 6);
      computers(room, 60);
      televisions(room, 120);
    },
  },
};

export const SHOP_TYPES = Object.keys(shopLooks);

export function retailSprites() {
  return SHOP_TYPES.flatMap((type) => shopSprites(type, WIDTH_TILES, shopLooks[type]));
}
