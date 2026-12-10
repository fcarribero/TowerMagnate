import { TONES, feetOf, plant, solid } from './fittings.mjs';
import { shopSprites } from './storefront.mjs';

const BASE = feetOf();

const shell = {
  wall: 'cloud',
  wallLight: 'white',
  wallDark: 'silver',
  floor: ['silver', 'gray', 'gray', 'slate'],
};

// A menu board: a dark panel with rows of red, white and gold lines.
function menuBoard(room, left, top) {
  room.fillRoundRect(left, top, 24, 9, 1, 'ink');
  room.fillRect(left + 1, top + 1, 22, 7, 'charcoal');
  [3, 6].forEach((offset) => {
    room.fillRect(left + 2, top + offset - 1, 3, 2, 'cloth-red-light');
    room.fillRect(left + 7, top + offset - 1, 7, 1, 'white');
    room.fillRect(left + 17, top + offset - 1, 4, 1, 'lamp');
  });
}

// The service counter: a wooden top, a red front with white diamonds and a dark base.
function serviceCounter(room, left, width) {
  solid(room, left, BASE - 14, width, 3, TONES.wood, 1);
  room.fillRect(left, BASE - 11, width, 9, 'cloth-red');
  room.hline(left, BASE - 11, width, 'cloth-red-light');
  for (let x = left + 3; x < left + width - 2; x += 6) {
    room.fillRect(x, BASE - 8, 2, 2, 'white');
    room.fillRect(x - 1, BASE - 7, 4, 1, 'white');
    room.fillRect(x, BASE - 6, 2, 1, 'white');
  }
  room.fillRect(left, BASE - 2, width, 3, 'wood-dark');
}

function register(room, left) {
  solid(room, left, BASE - 21, 9, 7, TONES.metal, 1);
  room.fillRect(left + 2, BASE - 19, 5, 3, 'charcoal');
  room.fillRect(left + 3, BASE - 19, 2, 1, 'lamp-glow');
}

function fryer(room, left) {
  solid(room, left, BASE - 14, 14, 15, TONES.steel, 2);
  solid(room, left + 1, BASE - 18, 12, 4, TONES.metal, 1);
  room.fillRect(left + 3, BASE - 12, 8, 4, 'gray-dark');
  room.fillRect(left + 4, BASE - 11, 6, 2, 'lamp');
  room.fillRect(left + 5, BASE - 6, 4, 1, 'silver');
  room.fillRect(left + 2, BASE + 1, 3, 1, 'charcoal');
  room.fillRect(left + 9, BASE + 1, 3, 1, 'charcoal');
}

// A round table on a post with two stools.
function stoolTable(room, left) {
  room.fillEllipse(left + 1, BASE - 16, 17, 4, 'wood-light');
  room.hline(left + 3, BASE - 14, 13, 'wood');
  room.fillRect(left + 8, BASE - 13, 2, 12, 'wood-dark');
  room.fillRoundRect(left + 5, BASE - 1, 9, 2, 1, 'wood-dark');
  for (const x of [left - 8, left + 18]) {
    room.fillEllipse(x, BASE - 10, 8, 3, 'cloth-red-light');
    room.fillEllipse(x, BASE - 9, 8, 3, 'cloth-red');
    room.fillRect(x + 3, BASE - 8, 2, 8, 'slate');
    room.hline(x + 1, BASE, 6, 'charcoal');
  }
}

export const fastFoodLook = {
  shell,
  signColor: 'cloth-red',
  textWidth: 60,
  awning: ['cloth-red', 'white'],
  lamps: [45, 96, 147],
  customers: [],
  drawInterior(room) {
    [14, 44, 74].forEach((left) => menuBoard(room, left, 21));
    serviceCounter(room, 12, 90);
    register(room, 56);
    solid(room, 30, BASE - 19, 6, 5, TONES.red, 1);
    solid(room, 40, BASE - 18, 8, 4, TONES.paper, 1);
    fryer(room, 108);
    stoolTable(room, 142);
    plant(room, 172, BASE, 22);
  },
};

// A restaurant table in front view: a cloth over a post, with a candle.
function tableSet(room, left) {
  room.fillRoundRect(left, BASE - 15, 18, 4, 2, 'white');
  for (let x = left + 2; x < left + 16; x += 4) {
    room.fillRect(x, BASE - 14, 2, 2, 'cloth-red-light');
  }
  room.hline(left, BASE - 12, 18, 'silver');
  room.fillRect(left + 8, BASE - 11, 3, 9, 'wood-dark');
  room.fillRoundRect(left + 4, BASE - 2, 11, 3, 1, 'ink');
  room.fillRect(left + 8, BASE - 20, 2, 5, 'lamp');
  room.set(left + 8, BASE - 21, 'lamp-glow');
  room.fillRect(left + 7, BASE - 16, 4, 1, 'gray');
}

// A dining chair in side view; `back` is the side with the backrest.
function diningChair(room, left, back) {
  const backLeft = back === 'left' ? left : left + 6;
  solid(room, backLeft, BASE - 14, 2, 14, TONES.wood, 1);
  solid(room, left, BASE - 6, 8, 2, TONES.wood, 1);
  room.fillRect(left + 1, BASE - 4, 2, 5, 'wood-dark');
  room.fillRect(left + 5, BASE - 4, 2, 5, 'wood-dark');
}

function painting(room, left, top) {
  solid(room, left, top, 14, 9, TONES.wood, 1);
  room.fillRect(left + 2, top + 2, 10, 5, 'sky');
  room.fillEllipse(left + 2, top + 4, 10, 6, 'leaf');
  room.fillRect(left + 2, top + 2, 10, 1, 'sky-light');
}

const TABLE_LEFTS = [30, 96, 162, 228];

export const restaurantLook = {
  shell: { ...shell, wall: 'concrete-light', wallLight: 'cloud', wallDark: 'concrete' },
  signColor: 'wood-dark',
  textWidth: 84,
  awning: ['wood-dark', 'cloth-red'],
  lamps: [57, 123, 189, 255],
  customers: [],
  drawInterior(room) {
    [63, 129, 195].forEach((left) => painting(room, left, 22));
    plant(room, 5, BASE, 22);
    plant(room, 271, BASE, 22);
    TABLE_LEFTS.forEach((left) => {
      diningChair(room, left - 8, 'left');
      tableSet(room, left);
      diningChair(room, left + 19, 'right');
    });
  },
};

export function fastFoodSprites() {
  return shopSprites('fast-food', 16, fastFoodLook);
}

export function restaurantSprites() {
  return shopSprites('restaurant', 24, restaurantLook);
}
