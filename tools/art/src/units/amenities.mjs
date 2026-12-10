import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { ceilingLight } from './fittings.mjs';
import { FLOOR_ROW, SLAB_COLORS, TIMES, drawWindow, nightVersion, roomShell } from './shell.mjs';

// Bare rooms of the amenity units: the lounge, the coworking, the library, the gym, the spa, the daycare and, on the roof,
// the terrace, the helipad, the viewpoint and the pool. Each has one sprite per time, `units/<type>/empty_<time>`; the
// client puts the unit's seeded props on the day sprite. The window rectangles here must match the
// specs in apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

export const LIBRARY_WINDOWS = [
  { left: 51, top: 6, width: 18, height: 11 },
  { left: 111, top: 6, width: 18, height: 11 },
];
export const GYM_WINDOWS = [
  { left: 27, top: 6, width: 36, height: 12 },
  { left: 117, top: 6, width: 36, height: 12 },
];
export const LOUNGE_WINDOWS = [
  { left: 21, top: 6, width: 18, height: 11 },
  { left: 81, top: 6, width: 18, height: 11 },
];
export const COWORKING_WINDOWS = [
  { left: 21, top: 6, width: 24, height: 12 },
  { left: 99, top: 6, width: 24, height: 12 },
];
export const SPA_WINDOWS = [{ left: 51, top: 6, width: 18, height: 11 }];
export const DAYCARE_WINDOWS = [
  { left: 39, top: 8, width: 18, height: 11 },
  { left: 135, top: 8, width: 18, height: 11 },
];

/** Columns of the pool basin in the bare rooftop pool, both ends included. */
export const POOL_BASIN = { left: 45, right: 146 };

// Rows of the wall treatments, above the baseboard that starts at row 36.
const WALL_FOOT = 36;

function indoorRoom(widthTiles, look, windows, accent) {
  const room = roomShell(widthTiles, look);
  accent?.(room);
  windows.forEach((window) => drawWindow(room, window));
  // The rooms are always open, so a light strip burns in each.
  for (let left = 12; left < room.width - 30; left += 60) {
    ceilingLight(room, left, 18, true);
  }
  return room;
}

function library() {
  return indoorRoom(
    15,
    {
      wall: 'leaf-dark',
      wallLight: 'leaf',
      wallDark: 'charcoal',
      floor: ['wood-light', 'wood', 'wood', 'wood-dark'],
      floorSeam: 'wood-dark',
    },
    LIBRARY_WINDOWS,
    (canvas) => {
      // Wood panelling below a picture rail.
      canvas.fillRect(2, 26, canvas.width - 4, WALL_FOOT - 26, 'wood');
      canvas.hline(2, 24, canvas.width - 4, 'wood-light');
      canvas.hline(2, 25, canvas.width - 4, 'wood-light');
      canvas.hline(2, 26, canvas.width - 4, 'wood-dark');
      for (let x = 12; x < canvas.width - 4; x += 18) {
        canvas.fillRect(x, 28, 12, 7, 'wood-dark');
        canvas.fillRect(x + 1, 29, 10, 5, 'wood');
        canvas.hline(x + 1, 29, 10, 'wood-light');
      }
    },
  );
}

function lounge() {
  return indoorRoom(
    10,
    {
      wall: 'dusk',
      wallLight: 'lamp-glow',
      wallDark: 'wood',
      floor: ['wood-light', 'wood', 'wood', 'wood-dark'],
      floorSeam: 'wood-dark',
    },
    LOUNGE_WINDOWS,
    (canvas) => {
      // A warm wall over a dark wainscot, and a rug in the middle of the floor.
      canvas.fillRect(2, 30, canvas.width - 4, WALL_FOOT - 30, 'wood-dark');
      canvas.hline(2, 30, canvas.width - 4, 'wood');
      canvas.hline(2, 31, canvas.width - 4, 'wood-light');
      canvas.fillRoundRect(24, 39, 72, 3, 1, 'cloth-red-dark');
      canvas.fillRect(26, 40, 68, 1, 'cloth-red');
      canvas.hline(28, 39, 64, 'dusk');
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
      floor: ['concrete', 'concrete-dark', 'concrete-dark', 'charcoal'],
    },
    COWORKING_WINDOWS,
    (canvas) => {
      // A bare brick strip at the foot of the wall and a teal accent line.
      canvas.fillRect(2, 27, canvas.width - 4, WALL_FOOT - 27, 'concrete-light');
      for (let y = 27; y < WALL_FOOT; y += 3) canvas.hline(2, y, canvas.width - 4, 'concrete');
      for (let y = 28, row = 0; y < WALL_FOOT; y += 3, row++) {
        for (let x = 5 + (row % 2) * 6; x < canvas.width - 4; x += 12) canvas.vline(x, y, 2, 'concrete');
      }
      canvas.hline(2, 22, canvas.width - 4, 'glass');
      canvas.hline(2, 23, canvas.width - 4, 'glass');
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
      floor: ['charcoal', 'slate', 'slate', 'charcoal'],
    },
    GYM_WINDOWS,
    (canvas) => {
      canvas.fillRect(2, 22, canvas.width - 4, 3, 'cloth-red');
      canvas.hline(2, 22, canvas.width - 4, 'cloth-red-light');
      canvas.hline(2, 24, canvas.width - 4, 'cloth-red-dark');
      canvas.hline(2, 37, canvas.width - 4, 'slate');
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
      floor: ['wood-light', 'wood', 'wood', 'wood-dark'],
    },
    SPA_WINDOWS,
    (canvas) => {
      // Stone tiles at the foot of the wall.
      canvas.fillRect(2, 28, canvas.width - 4, WALL_FOOT - 28, 'concrete-light');
      for (let x = 2; x < canvas.width - 2; x += 9) canvas.vline(x, 28, WALL_FOOT - 28, 'concrete');
      canvas.hline(2, 28, canvas.width - 4, 'concrete');
      canvas.hline(2, 32, canvas.width - 4, 'concrete');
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
      floor: ['sky-light', 'sky', 'sky', 'sky-deep'],
    },
    DAYCARE_WINDOWS,
    (canvas) => {
      // A band of colored squares at child height.
      const colors = ['cloth-red', 'lamp', 'leaf', 'sky'];
      for (let x = 3, i = 0; x < canvas.width - 6; x += 6, i++) {
        canvas.fillRoundRect(x, 31, 5, 5, 1, colors[i % colors.length]);
      }
    },
  );
}

// An open deck on the roof: nothing above the railing, so the sky shows through.
function deck(widthTiles) {
  const width = widthTiles * metrics.tileWidth;
  const canvas = new PixelCanvas(width, metrics.floorHeight);
  const floorTop = FLOOR_ROW - 3;
  ['wood-light', 'wood', 'wood', 'wood-dark'].forEach((color, row) =>
    canvas.hline(0, floorTop + row, width, color),
  );
  for (let x = 5; x < width; x += 12) canvas.vline(x, floorTop + 1, 3, 'wood-dark');
  SLAB_COLORS.forEach((color, row) => canvas.hline(0, FLOOR_ROW + 1 + row, width, color));
  // A glass railing at the back edge with a steel top rail and posts.
  canvas.hline(0, floorTop - 14, width, 'silver');
  canvas.hline(0, floorTop - 13, width, 'silver');
  canvas.hline(0, floorTop - 12, width, 'gray');
  for (let x = 0; x < width; x += 24) canvas.fillRect(x, floorTop - 11, 2, 11, 'gray');
  canvas.fillRect(width - 2, floorTop - 11, 2, 11, 'gray');
  return canvas;
}

function terrace() {
  return deck(12);
}

// A helipad: a raised concrete pad with a lit, striped edge on the deck.
function helipad() {
  const canvas = deck(16);
  const top = FLOOR_ROW - 8;
  canvas.fillRect(12, top, canvas.width - 24, 9, 'concrete');
  canvas.hline(12, top, canvas.width - 24, 'concrete-light');
  canvas.hline(12, top + 1, canvas.width - 24, 'concrete-light');
  canvas.hline(12, FLOOR_ROW, canvas.width - 24, 'concrete-dark');
  for (let x = 15; x < canvas.width - 18; x += 12) canvas.fillRect(x, top + 3, 6, 3, 'lamp');
  canvas.vline(12, top, 9, 'ink');
  canvas.vline(canvas.width - 13, top, 9, 'ink');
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
  canvas.fillRect(left, FLOOR_ROW - 6, width, 7, 'sky');
  canvas.hline(left, FLOOR_ROW - 6, width, 'sky-light');
  canvas.hline(left, FLOOR_ROW - 5, width, 'sky-light');
  for (let x = left + 4; x < right - 4; x += 14) canvas.hline(x, FLOOR_ROW - 3, 5, 'sky-light');
  canvas.hline(left - 3, FLOOR_ROW - 8, width + 6, 'white');
  canvas.hline(left - 3, FLOOR_ROW - 7, width + 6, 'cloud');
  canvas.fillRect(left - 2, FLOOR_ROW - 6, 2, 7, 'cloud');
  canvas.fillRect(right + 1, FLOOR_ROW - 6, 2, 7, 'cloud');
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
