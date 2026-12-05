import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { FLOOR_ROW, TIMES, drawWindow, nightVersion, roomShell } from './shell.mjs';

// Bare rooms of the amenity units: the lounge, the coworking, the library, the gym, the spa, the daycare and, on the roof,
// the terrace, the helipad, the viewpoint and the pool. Each has one sprite per time, `units/<type>/empty_<time>`; the
// client puts the unit's seeded props on the day sprite. The window rectangles here must match the
// specs in apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

export const LIBRARY_WINDOWS = [
  { left: 34, top: 4, width: 12, height: 7 },
  { left: 74, top: 4, width: 12, height: 7 },
];
export const GYM_WINDOWS = [
  { left: 18, top: 4, width: 24, height: 8 },
  { left: 78, top: 4, width: 24, height: 8 },
];
export const LOUNGE_WINDOWS = [
  { left: 14, top: 4, width: 12, height: 7 },
  { left: 54, top: 4, width: 12, height: 7 },
];
export const COWORKING_WINDOWS = [
  { left: 14, top: 4, width: 16, height: 8 },
  { left: 66, top: 4, width: 16, height: 8 },
];
export const SPA_WINDOWS = [{ left: 34, top: 4, width: 12, height: 7 }];
export const DAYCARE_WINDOWS = [
  { left: 26, top: 5, width: 12, height: 7 },
  { left: 90, top: 5, width: 12, height: 7 },
];

/** Columns of the pool basin in the bare rooftop pool, both ends included. */
export const POOL_BASIN = { left: 30, right: 97 };

function indoorRoom(widthTiles, look, windows, accent) {
  const room = roomShell(widthTiles, look);
  accent?.(room);
  windows.forEach((window) => drawWindow(room, window));
  return room;
}

function library() {
  const room = indoorRoom(
    15,
    {
      wall: 'leaf-dark',
      wallLight: 'leaf',
      wallDark: 'charcoal',
      floor: ['wood-light', 'wood', 'wood-dark'],
    },
    LIBRARY_WINDOWS,
    (canvas) => {
      // Wood panelling below a picture rail.
      canvas.fillRect(1, 17, canvas.width - 2, 9, 'wood');
      canvas.hline(1, 16, canvas.width - 2, 'wood-light');
      canvas.hline(1, 17, canvas.width - 2, 'wood-dark');
      for (let x = 9; x < canvas.width - 2; x += 12) canvas.vline(x, 18, 8, 'wood-dark');
    },
  );
  return room;
}

function lounge() {
  return indoorRoom(
    10,
    {
      wall: 'dusk',
      wallLight: 'lamp-glow',
      wallDark: 'wood',
      floor: ['wood-light', 'wood', 'wood-dark'],
    },
    LOUNGE_WINDOWS,
    (canvas) => {
      // A warm wall over a dark wainscot, and a rug in the middle of the floor.
      canvas.fillRect(1, 20, canvas.width - 2, 6, 'wood-dark');
      canvas.hline(1, 20, canvas.width - 2, 'wood');
      canvas.fillRect(16, 26, 48, 2, 'cloth-red');
      canvas.hline(16, 26, 48, 'dusk');
    },
  );
}

function coworking() {
  return indoorRoom(
    12,
    {
      wall: 'white',
      wallLight: 'white',
      wallDark: 'cloud',
      floor: ['concrete', 'concrete-dark', 'concrete-dark'],
    },
    COWORKING_WINDOWS,
    (canvas) => {
      // A bare brick strip at the foot of the wall and a teal accent line.
      canvas.fillRect(1, 18, canvas.width - 2, 8, 'concrete-light');
      for (let y = 18; y < 26; y += 2) canvas.hline(1, y, canvas.width - 2, 'concrete');
      canvas.hline(1, 15, canvas.width - 2, 'glass');
    },
  );
}

function gym() {
  return indoorRoom(
    15,
    {
      wall: 'concrete-light',
      wallLight: 'cloud',
      wallDark: 'concrete',
      floor: ['charcoal', 'slate', 'charcoal'],
    },
    GYM_WINDOWS,
    (canvas) => {
      canvas.hline(1, 15, canvas.width - 2, 'cloth-red');
      canvas.hline(1, 16, canvas.width - 2, 'cloth-red');
      canvas.hline(1, 25, canvas.width - 2, 'slate');
    },
  );
}

function spa() {
  return indoorRoom(
    10,
    {
      wall: 'cloud',
      wallLight: 'white',
      wallDark: 'silver',
      floor: ['wood-light', 'wood', 'wood'],
    },
    SPA_WINDOWS,
    (canvas) => {
      // Stone tiles at the foot of the wall.
      canvas.fillRect(1, 20, canvas.width - 2, 6, 'concrete-light');
      for (let x = 1; x < canvas.width - 2; x += 6) canvas.vline(x, 20, 6, 'concrete');
      canvas.hline(1, 20, canvas.width - 2, 'concrete');
      canvas.hline(1, 23, canvas.width - 2, 'concrete');
    },
  );
}

function daycare() {
  return indoorRoom(
    16,
    {
      wall: 'lamp-glow',
      wallLight: 'white',
      wallDark: 'lamp',
      floor: ['sky-light', 'sky', 'sky-deep'],
    },
    DAYCARE_WINDOWS,
    (canvas) => {
      // A band of colored squares at child height.
      const colors = ['cloth-red', 'lamp', 'leaf', 'sky'];
      for (let x = 2, i = 0; x < canvas.width - 4; x += 4, i++) {
        canvas.fillRect(x, 21, 3, 3, colors[i % colors.length]);
      }
    },
  );
}

// An open deck on the roof: nothing above the railing, so the sky shows through.
function deck(widthTiles) {
  const width = widthTiles * metrics.tileWidth;
  const canvas = new PixelCanvas(width, metrics.floorHeight);
  const floorTop = FLOOR_ROW - 2;
  ['wood-light', 'wood', 'wood-dark'].forEach((color, row) =>
    canvas.hline(0, floorTop + row, width, color),
  );
  for (let x = 3; x < width; x += 6) canvas.set(x, floorTop + 1, 'wood-dark');
  ['concrete-light', 'concrete', 'concrete-dark'].forEach((color, row) =>
    canvas.hline(0, FLOOR_ROW + 1 + row, width, color),
  );
  // A glass railing at the back edge with a steel top rail and posts.
  canvas.hline(0, floorTop - 9, width, 'silver');
  canvas.hline(0, floorTop - 8, width, 'gray');
  for (let x = 0; x < width; x += 16) canvas.vline(x, floorTop - 7, 7, 'gray');
  canvas.vline(width - 1, floorTop - 7, 7, 'gray');
  return canvas;
}

function terrace() {
  return deck(12);
}

// A helipad: a raised concrete pad with a lit, striped edge on the deck.
function helipad() {
  const canvas = deck(16);
  const top = FLOOR_ROW - 5;
  canvas.fillRect(8, top, canvas.width - 16, 6, 'concrete');
  canvas.hline(8, top, canvas.width - 16, 'concrete-light');
  canvas.hline(8, FLOOR_ROW, canvas.width - 16, 'concrete-dark');
  for (let x = 10; x < canvas.width - 10; x += 8) canvas.fillRect(x, top + 2, 4, 2, 'lamp');
  canvas.vline(8, top, 6, 'ink');
  canvas.vline(canvas.width - 9, top, 6, 'ink');
  return canvas;
}

function viewpoint() {
  return deck(10);
}

function pool() {
  const canvas = deck(16);
  const { left, right } = POOL_BASIN;
  const width = right - left + 1;
  // The basin in section: a white coping, water and tiled walls down to the slab.
  canvas.fillRect(left, FLOOR_ROW - 4, width, 5, 'sky');
  canvas.hline(left, FLOOR_ROW - 4, width, 'sky-light');
  for (let x = left + 3; x < right; x += 9) canvas.hline(x, FLOOR_ROW - 2, 3, 'sky-light');
  canvas.hline(left - 2, FLOOR_ROW - 5, width + 4, 'white');
  canvas.vline(left - 1, FLOOR_ROW - 4, 5, 'cloud');
  canvas.vline(right + 1, FLOOR_ROW - 4, 5, 'cloud');
  canvas.hline(left, FLOOR_ROW, width, 'sky-deep');
  return canvas;
}

const ROOMS = [
  ['lounge', lounge, LOUNGE_WINDOWS],
  ['coworking', coworking, COWORKING_WINDOWS],
  ['library', library, LIBRARY_WINDOWS],
  ['gym', gym, GYM_WINDOWS],
  ['spa', spa, SPA_WINDOWS],
  ['daycare', daycare, DAYCARE_WINDOWS],
  ['terrace', terrace, []],
  ['helipad', helipad, []],
  ['viewpoint', viewpoint, []],
  ['rooftop-pool', pool, []],
];

export function amenitySprites() {
  const sprites = [];
  for (const [subject, draw, windows] of ROOMS) {
    const day = draw();
    for (const time of TIMES) {
      // The rooms are always open, so their lights are on at night.
      const canvas = time === 'day' ? day : nightVersion(day, windows, true);
      sprites.push({ id: `units/${subject}/empty_${time}`, canvas });
    }
  }
  return sprites;
}
