import {
  TONES,
  bed,
  ceilingLight,
  counter,
  feetOf,
  floorLamp,
  nightstand,
  plant,
  solid,
  sofa,
  tableLamp,
  tvStand,
  wallCabinet,
} from './fittings.mjs';
import { SLEEPING_STATES, drawWindow, rentalSprites, roomShell } from './shell.mjs';

const WIDTH_TILES = 16;
export const CONDO_WINDOWS = [
  { left: 53, top: 6, width: 21, height: 12 },
  { left: 140, top: 6, width: 21, height: 12 },
];
const PARTITION_LEFT = 126;
const BASE = feetOf();

const look = {
  wall: 'concrete-light',
  wallLight: 'cloud',
  wallDark: 'concrete',
  floor: ['wood-light', 'wood', 'wood', 'wood-dark'],
  floorSeam: 'wood-dark',
};

function fridge(room, left) {
  solid(room, left, BASE - 29, 12, 30, TONES.paper, 2);
  room.hline(left + 1, BASE - 19, 10, 'silver');
  room.vline(left + 9, BASE - 26, 4, 'gray');
  room.vline(left + 9, BASE - 16, 6, 'gray');
}

function picture(room, left, top, width, height) {
  solid(room, left, top, width, height, TONES.wood, 1);
  room.fillRect(left + 2, top + 2, width - 4, height - 4, 'sky-light');
  room.fillEllipse(left + 2, top + height - 6, width - 4, 8, 'leaf');
  room.fillRect(left + 2, top + height - 3, width - 4, 1, 'leaf-dark');
}

function drawLivingRoom(room, occupied) {
  fridge(room, 3);
  wallCabinet(room, 17, 8, 24);
  counter(room, 17, BASE, 24);
  // A pot and a kettle on the counter.
  solid(room, 21, BASE - 20, 6, 5, TONES.red, 1);
  solid(room, 29, BASE - 20, 5, 5, TONES.paper, 1);
  plant(room, 43, BASE, 18);
  sofa(room, 58, BASE, 36);
  picture(room, 80, 8, 14, 10);
  floorLamp(room, 97, BASE, occupied);
  tvStand(room, 108, BASE, 17, occupied);
  // A rug under the sofa.
  room.fillRoundRect(54, BASE - 1, 46, 2, 1, 'cloth-red-dark');
  room.hline(56, BASE - 1, 42, 'cloth-red');
}

function drawPartition(room) {
  room.fillRect(PARTITION_LEFT, 1, 4, BASE - 1, 'concrete');
  room.vline(PARTITION_LEFT, 1, BASE - 1, 'cloud');
  room.vline(PARTITION_LEFT + 3, 1, BASE - 1, 'concrete-dark');
}

function drawBedroom(room, occupied, slept) {
  nightstand(room, 133, BASE, 14);
  tableLamp(room, 135, BASE - 24, occupied);
  bed(room, 150, BASE, 38, { rumpled: slept });
}

function drawCondo(state) {
  const occupied = state === 'occupied';
  const room = roomShell(WIDTH_TILES, look);
  CONDO_WINDOWS.forEach((window) => drawWindow(room, window));
  drawPartition(room);
  // A vacant condo is a bare room; the furniture arrives with the owner. A closed
  // one has it with the lamps and the TV off; an occupied one is in use. A sleeping one has
  // the bed slept in.
  if (state !== 'empty') {
    [26, 76, 150].forEach((left) => ceilingLight(room, left, 16, occupied));
    drawLivingRoom(room, occupied);
    drawBedroom(room, occupied, state === 'sleeping');
  }
  return room;
}

export function condoSprites() {
  return rentalSprites('condo', {
    windows: CONDO_WINDOWS,
    drawDay: drawCondo,
    states: SLEEPING_STATES,
  });
}
