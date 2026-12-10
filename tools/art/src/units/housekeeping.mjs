import { TONES, ceilingLight, clock, feetOf, solid } from './fittings.mjs';
import { drawWindow, rentalSprites, roomShell } from './shell.mjs';

const WIDTH_TILES = 15;
export const HOUSEKEEPING_WINDOWS = [
  { left: 74, top: 6, width: 18, height: 11 },
  { left: 122, top: 6, width: 18, height: 11 },
];
const BASE = feetOf();

const look = {
  wall: 'concrete-light',
  wallLight: 'cloud',
  wallDark: 'concrete',
  floor: ['silver', 'gray', 'gray', 'slate'],
};

// A wooden linen shelf with four compartments of folded towels and sheets.
function linenShelf(room, left) {
  const top = BASE - 22;
  solid(room, left, top, 22, 23, TONES.wood, 1);
  const stacks = [
    ['white', 'cloth-blue'],
    ['cloth-blue-light', 'cloud'],
    ['cloud', 'white'],
    ['white', 'cloth-blue'],
  ];
  stacks.forEach((colors, index) => {
    const x = left + 2 + (index % 2) * 9;
    const y = top + 2 + Math.floor(index / 2) * 11;
    room.fillRect(x, y, 8, 9, 'wood-dark');
    room.fillRoundRect(x + 1, y + 3, 6, 3, 1, colors[0]);
    room.fillRoundRect(x + 1, y + 6, 6, 3, 1, colors[1]);
    room.hline(x + 2, y + 3, 4, 'white');
  });
  room.hline(left + 1, top + 11, 20, 'wood-light');
}

function washer(room, left, running) {
  const top = BASE - 16;
  solid(room, left, top, 16, 17, TONES.paper, 2);
  room.hline(left + 2, top + 3, 12, 'silver');
  room.set(left + 3, top + 1, 'gray');
  room.fillRect(left + 11, top + 1, 2, 1, running ? 'lamp' : 'gray');
  room.fillEllipse(left + 3, top + 5, 10, 10, 'silver');
  room.fillEllipse(left + 4, top + 6, 8, 8, 'slate');
  room.fillEllipse(left + 5, top + 7, 6, 6, running ? 'cloth-blue' : 'charcoal');
  room.fillRect(left + 5, top + 7, 2, 1, running ? 'cloth-blue-light' : 'slate');
  room.fillRect(left + 1, BASE + 1, 3, 1, 'gray');
  room.fillRect(left + 12, BASE + 1, 3, 1, 'gray');
}

// A housekeeping cart: a blue bag on a steel frame with a pile of towels on top.
function cart(room, left) {
  solid(room, left + 1, BASE - 15, 13, 11, TONES.blue, 2);
  room.hline(left + 3, BASE - 11, 9, 'cloth-blue-dark');
  solid(room, left + 2, BASE - 18, 10, 4, TONES.paper, 2);
  room.hline(left + 3, BASE - 16, 8, 'silver');
  room.vline(left + 14, BASE - 18, 14, 'gray');
  room.hline(left + 12, BASE - 18, 3, 'gray');
  room.fillRoundRect(left, BASE - 4, 14, 2, 1, 'gray');
  room.fillEllipse(left + 1, BASE - 2, 3, 3, 'charcoal');
  room.fillEllipse(left + 10, BASE - 2, 3, 3, 'charcoal');
}

function sink(room, left) {
  solid(room, left, 24, 14, 5, TONES.metal, 2);
  room.fillRect(left + 6, 20, 2, 4, 'gray');
  room.hline(left + 6, 20, 4, 'gray-light');
  room.fillRect(left + 6, 29, 2, BASE - 29, 'gray');
  room.fillRoundRect(left + 3, BASE - 1, 8, 2, 1, 'gray');
}

function drawHousekeeping(state) {
  const occupied = state === 'occupied';
  const room = roomShell(WIDTH_TILES, look);
  HOUSEKEEPING_WINDOWS.forEach((window) => drawWindow(room, window));
  // The bare room is the base the client puts seeded furniture on (InteriorSpecs).
  if (state === 'empty') return room;
  [20, 100, 150].forEach((left) => ceilingLight(room, left, 16, occupied));
  clock(room, 18, 13);
  linenShelf(room, 28);
  linenShelf(room, 52);
  washer(room, 78, occupied);
  washer(room, 96, occupied);
  cart(room, 113);
  sink(room, 146);
  cart(room, 162);
  return room;
}

export function housekeepingSprites() {
  return rentalSprites('housekeeping', {
    windows: HOUSEKEEPING_WINDOWS,
    drawDay: drawHousekeeping,
    states: ['empty', 'closed', 'occupied'],
  });
}
