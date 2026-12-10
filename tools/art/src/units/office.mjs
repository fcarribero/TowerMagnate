import { TONES, cabinet, ceilingLight, clock, feetOf, plant, screen, solid } from './fittings.mjs';
import { drawWindow, rentalSprites, roomShell } from './shell.mjs';

const WIDTH_TILES = 9;
export const OFFICE_WINDOWS = [
  { left: 8, top: 6, width: 21, height: 12 },
  { left: 50, top: 6, width: 21, height: 12 },
];
const DESKS = [5, 47];
const BASE = feetOf();

const look = {
  wall: 'cloud',
  wallLight: 'white',
  wallDark: 'silver',
  floor: ['silver', 'gray', 'gray', 'slate'],
};

// An office chair in side view with its backrest on `back`.
function chair(room, left, back) {
  const backLeft = back === 'left' ? left : left + 7;
  solid(room, backLeft, BASE - 15, 3, 11, TONES.navy, 1);
  solid(room, left, BASE - 8, 10, 4, TONES.navy, 1);
  room.fillRect(left + 4, BASE - 4, 2, 3, 'slate');
  room.hline(left + 1, BASE - 1, 8, 'slate');
  room.set(left + 1, BASE, 'charcoal');
  room.set(left + 8, BASE, 'charcoal');
}

// A desk 24 wide with a monitor, a keyboard, a mug and a paper stack.
function desk(room, left, occupied) {
  const top = BASE - 13;
  solid(room, left, top, 24, 3, TONES.wood, 1);
  room.fillRect(left + 5, top + 3, 14, 7, 'wood-dark');
  solid(room, left + 1, top + 3, 4, 11, TONES.wood, 1);
  solid(room, left + 19, top + 3, 4, 11, TONES.wood, 1);
  room.hline(left + 20, top + 8, 2, 'wood-dark');
  room.set(left + 21, top + 6, 'silver');
  // Monitor on a short stand.
  room.fillRect(left + 10, top - 2, 3, 2, 'gray');
  room.hline(left + 8, top - 1, 7, 'gray');
  screen(room, left + 6, top - 11, 11, 8, occupied);
  room.hline(left + 7, top - 1, 9, 'gray-dark');
  // Keyboard, mug and papers.
  room.fillRoundRect(left + 8, top - 2, 7, 1, 1, 'cloud');
  solid(room, left + 19, top - 5, 3, 4, TONES.red, 1);
  room.fillRect(left + 2, top - 2, 5, 2, 'white');
  room.hline(left + 2, top - 1, 5, 'cloud');
}

function drawOffice(state) {
  const room = roomShell(WIDTH_TILES, look);
  OFFICE_WINDOWS.forEach((window) => drawWindow(room, window));
  // A vacant office is a bare room; the furniture arrives with the tenant. A closed
  // office has it with the chairs tucked in; an occupied one has the chairs pulled out.
  if (state === 'empty') return room;
  const occupied = state === 'occupied';
  ceilingLight(room, 14, 18, occupied);
  ceilingLight(room, 58, 18, occupied);
  clock(room, 41, 12);
  // Pinboard with notes above the cabinet.
  solid(room, 82, 8, 13, 10, TONES.wood, 1);
  room.fillRect(83, 9, 11, 8, 'wood-light');
  room.fillRect(85, 11, 3, 3, 'white');
  room.fillRect(90, 10, 3, 3, 'mustard-light');
  room.fillRect(88, 14, 4, 2, 'cloth-red-light');
  DESKS.forEach((left, index) => {
    if (!occupied) chair(room, left + 12, index === 0 ? 'left' : 'right');
    desk(room, left, occupied);
    if (occupied) chair(room, left + 26, 'right');
  });
  cabinet(room, 82, BASE, 12, 27);
  plant(room, 96, BASE, 22);
  return room;
}

export function officeSprites() {
  return rentalSprites('office', { windows: OFFICE_WINDOWS, drawDay: drawOffice });
}
