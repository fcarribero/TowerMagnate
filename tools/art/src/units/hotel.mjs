import {
  TONES,
  armchair,
  bed,
  ceilingLight,
  coffeeTable,
  feetOf,
  nightstand,
  plant,
  solid,
  tableLamp,
  tvStand,
} from './fittings.mjs';
import { drawWindow, rentalSprites, roomShell } from './shell.mjs';

export const HOTEL_STATES = [
  'empty',
  'vacant',
  'closed',
  'occupied',
  'sleeping',
  'dirty',
  'infested',
];
const WAINSCOT_TOP = 27;
const PARTITION_LEFT = 64;
const BASE = feetOf();

const look = {
  wall: 'cloud',
  wallLight: 'white',
  wallDark: 'silver',
  floor: ['cloth-red-light', 'cloth-red', 'cloth-red', 'cloth-red-dark'],
};

function drawWainscot(room) {
  const bottom = 36;
  room.fillRect(2, WAINSCOT_TOP, room.width - 4, bottom - WAINSCOT_TOP, 'concrete-light');
  room.hline(2, WAINSCOT_TOP, room.width - 4, 'wood-light');
  room.hline(2, WAINSCOT_TOP + 1, room.width - 4, 'wood');
  for (let x = 8; x < room.width - 4; x += 12) {
    room.fillRect(x, WAINSCOT_TOP + 3, 7, bottom - WAINSCOT_TOP - 4, 'concrete');
    room.hline(x, WAINSCOT_TOP + 3, 7, 'concrete-light');
  }
}

function suitcase(room, left) {
  solid(room, left, BASE - 9, 10, 10, TONES.navy, 2);
  room.fillRect(left + 3, BASE - 12, 4, 3, 'gray');
  room.fillRect(left + 4, BASE - 11, 2, 1, 'charcoal');
  room.vline(left + 4, BASE - 8, 8, 'navy-light');
  room.fillRect(left + 1, BASE + 1, 2, 1, 'ink');
  room.fillRect(left + 7, BASE + 1, 2, 1, 'ink');
}

function towel(room, left) {
  solid(room, left, BASE - 1, 9, 3, TONES.paper, 1);
  room.hline(left + 2, BASE, 5, 'silver');
}

function tray(room, left, top) {
  room.fillRoundRect(left, top + 3, 12, 2, 1, 'silver');
  room.fillEllipse(left + 2, top, 4, 4, 'white');
  room.fillRect(left + 8, top + 1, 3, 3, 'cloth-red');
}

function drawGrime(room, spots) {
  spots.forEach(([x, y]) => {
    room.fillEllipse(x, y, 4, 3, 'leaf-dark');
  });
}

function drawRoaches(room, roaches) {
  for (const [x, y] of roaches) {
    room.hline(x, y, 3, 'wood-dark');
  }
}

function roomSprites(subject, { widthTiles, windows, drawFurniture, grime, roaches }) {
  const drawDay = (state) => {
    const room = roomShell(widthTiles, look);
    drawWainscot(room);
    windows.forEach((window) => drawWindow(room, window));
    // A room nobody has booked is bare; the furniture comes with the guest.
    if (state !== 'empty') {
      ceilingLight(room, 8, 14, state === 'occupied');
      drawFurniture(room, state);
    }
    if (state === 'dirty' || state === 'infested') {
      drawGrime(room, grime);
    }
    if (state === 'infested') {
      drawRoaches(room, roaches);
    }
    return room;
  };
  return rentalSprites(subject, { windows, drawDay, states: HOTEL_STATES });
}

// A guest has checked in: the bed is made and the luggage is out, lit or not.
function isGuestState(state) {
  return state === 'closed' || state === 'occupied' || state === 'sleeping';
}

// A clean room waiting for a guest: furnished with the bed made, but no luggage and no used towels.
function isReadyState(state) {
  return isGuestState(state) || state === 'vacant';
}

// The bed stays made until the guest has slept in it.
const isRumpled = (state) => state === 'sleeping' || !isReadyState(state);

function drawSingleFurniture(room, state) {
  bed(room, 3, BASE, 29, { blanket: TONES.blue, rumpled: isRumpled(state) });
  nightstand(room, 34, BASE, 11);
  tableLamp(room, 34, BASE - 24, state === 'occupied');
  if (isGuestState(state)) suitcase(room, 7);
  if (!isReadyState(state)) towel(room, 22);
}

function drawDoubleFurniture(room, state) {
  bed(room, 6, BASE, 36, { blanket: TONES.blue, rumpled: isRumpled(state) });
  nightstand(room, 44, BASE, 12);
  tableLamp(room, 45, BASE - 24, state === 'occupied');
  plant(room, 58, BASE, 20);
  if (isGuestState(state)) suitcase(room, 12);
  if (!isReadyState(state)) towel(room, 28);
}

function drawSuiteFurniture(room, state) {
  const occupied = state === 'occupied';
  armchair(room, 5, BASE, TONES.mustard);
  coffeeTable(room, 29, BASE, 16);
  tvStand(room, 46, BASE, 17, occupied);
  if (!isReadyState(state)) tray(room, 31, BASE - 14);

  room.fillRect(PARTITION_LEFT, 1, 4, BASE - 1, 'concrete-light');
  room.vline(PARTITION_LEFT, 1, BASE - 1, 'white');
  room.vline(PARTITION_LEFT + 3, 1, BASE - 1, 'concrete');

  bed(room, 70, BASE, 38, { blanket: TONES.blue, rumpled: isRumpled(state) });
  nightstand(room, 109, BASE, 10);
  tableLamp(room, 108, BASE - 24, occupied);
  if (isGuestState(state)) suitcase(room, 76);
  if (!isReadyState(state)) towel(room, 90);
}

export function singleRoomSprites() {
  return roomSprites('single-room', {
    widthTiles: 4,
    windows: SINGLE_WINDOWS,
    drawFurniture: drawSingleFurniture,
    grime: [
      [16, 38],
      [21, 39],
      [38, 38],
      [43, 39],
      [18, 37],
      [42, 36],
    ],
    roaches: [
      [18, 10],
      [30, 21],
      [40, 5],
      [24, 31],
      [36, 39],
      [15, 40],
      [33, 33],
      [42, 26],
    ],
  });
}

export function doubleRoomSprites() {
  return roomSprites('double-room', {
    widthTiles: 6,
    windows: DOUBLE_WINDOWS,
    drawFurniture: drawDoubleFurniture,
    grime: [
      [16, 38],
      [22, 39],
      [39, 38],
      [50, 39],
      [60, 38],
      [68, 39],
      [18, 37],
      [66, 36],
    ],
    roaches: [
      [18, 10],
      [54, 5],
      [61, 20],
      [33, 22],
      [24, 34],
      [45, 39],
      [66, 40],
      [40, 30],
    ],
  });
}

export const SINGLE_WINDOWS = [{ left: 23, top: 6, width: 14, height: 11 }];
export const DOUBLE_WINDOWS = [{ left: 26, top: 6, width: 21, height: 11 }];
export const SUITE_WINDOWS = [
  { left: 23, top: 6, width: 21, height: 11 },
  { left: 83, top: 6, width: 21, height: 11 },
];

export function suiteSprites() {
  return roomSprites('suite', {
    widthTiles: 10,
    windows: SUITE_WINDOWS,
    drawFurniture: drawSuiteFurniture,
    grime: [
      [16, 38],
      [28, 39],
      [44, 38],
      [64, 39],
      [80, 38],
      [99, 39],
      [112, 38],
      [66, 36],
    ],
    roaches: [
      [18, 10],
      [50, 5],
      [57, 20],
      [65, 22],
      [78, 21],
      [92, 33],
      [105, 39],
      [38, 39],
    ],
  });
}
