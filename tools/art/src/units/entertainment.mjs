import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { lightsOff, toNight } from '../night.mjs';
import { FLOOR_BAND, FLOOR_ROW, drawWindow, nightVersion, roomShell } from './shell.mjs';
import { TONES, feetOf, solid } from './fittings.mjs';

const { floorHeight, slabHeight, tileWidth } = metrics;
const FLOORS = 2;
const HEIGHT = FLOORS * floorHeight;

function floorRow(level) {
  return level * floorHeight + FLOOR_ROW;
}

// Both rooms are one tall space, so the slab between the two floors is replaced by wall,
// and the baseboard of the lower floor goes with it.
function openMidFloor(canvas, { wall, wallLight, wallDark }) {
  const top = FLOOR_ROW - FLOOR_BAND + 1;
  const width = canvas.width;
  const from = top - 3;
  canvas.fillRect(2, from, width - 4, floorHeight - from, wall);
  canvas.vline(1, from, floorHeight - from, wallLight);
  canvas.vline(width - 2, from, floorHeight - from, wallDark);
  canvas.fillRect(0, from, 1, floorHeight - from, 'ink');
  canvas.fillRect(width - 1, from, 1, floorHeight - from, 'ink');
}

// An empty and an active state, each drawn for day and for night.
function stateSprites(subject, activeState, { drawDay, drawNight }) {
  const sprites = [];
  for (const [state, active] of [
    ['empty', false],
    [activeState, true],
  ]) {
    const day = drawDay(active);
    sprites.push({ id: `units/${subject}/${state}_day`, canvas: day });
    sprites.push({ id: `units/${subject}/${state}_night`, canvas: drawNight(day, active) });
  }
  return sprites;
}

// Cinema, 31 x 2 tiles: a lobby with a ticket booth on the left and an auditorium
// on the right, with a screen that spans both floors above two blocks of seats.

const CINEMA_WIDTH = 31 * tileWidth;
const LOBBY_WIDTH = 9 * tileWidth;
const HALL_LEFT = LOBBY_WIDTH + 6;
const SCREEN = { left: HALL_LEFT + 36, top: 12, width: 204, height: 57 };
const SEAT_ROWS = [
  { top: 74, left: HALL_LEFT + 39, count: 18 },
  { top: floorRow(1) - 5, left: HALL_LEFT + 30, count: 20 },
];
const SEAT_PITCH = 9;
const PROJECTOR = { x: HALL_LEFT + 9, y: 30 };

const cinemaPalette = {
  wall: 'charcoal',
  wallLight: 'slate',
  wallDark: 'ink',
  floor: ['wood-dark', 'wood-dark', 'wood-dark', 'charcoal'],
};

function ticketBooth(room, left) {
  const base = feetOf(1);
  solid(room, left, base - 22, 22, 4, TONES.red, 1);
  room.fillRect(left + 1, base - 24, 20, 2, 'lamp');
  solid(room, left + 1, base - 18, 20, 19, TONES.wood, 1);
  room.fillRect(left + 4, base - 15, 14, 7, 'wood-dark');
  room.fillRect(left + 5, base - 14, 12, 5, 'glass');
  room.hline(left + 3, base - 7, 16, 'wood-light');
}

function poster(room, left, top) {
  room.fillRoundRect(left, top, 10, 14, 1, 'ink');
  room.fillRect(left + 1, top + 1, 8, 12, 'sky');
  room.fillRect(left + 1, top + 1, 8, 4, 'sky-light');
  room.fillEllipse(left + 2, top + 7, 6, 6, 'cloth-red');
  room.fillRect(left + 1, top + 11, 8, 2, 'lamp');
}

function popcorn(room, left) {
  const base = feetOf(1);
  room.fillEllipse(left + 1, base - 16, 5, 5, 'white');
  room.fillEllipse(left + 5, base - 17, 5, 5, 'lamp-glow');
  room.fillEllipse(left + 8, base - 15, 4, 4, 'white');
  solid(room, left + 1, base - 12, 10, 12, TONES.red, 1);
  room.fillRect(left + 4, base - 11, 4, 10, 'white');
}

function drawScreen(canvas, showing) {
  const { left, top, width, height } = SCREEN;
  canvas.fillRoundRect(left - 3, top - 3, width + 6, height + 6, 2, 'ink');
  canvas.hline(left - 2, top - 3, width + 4, 'silver');
  solid(canvas, left - 9, top - 3, 6, height + 6, TONES.red, 2);
  solid(canvas, left + width + 3, top - 3, 6, height + 6, TONES.red, 2);
  if (!showing) {
    canvas.fillRect(left, top, width, height, 'charcoal');
    canvas.fillPolygon(
      [
        [left + 10, top],
        [left + 22, top],
        [left + 6, top + height],
        [left, top + height],
        [left, top + height - 6],
      ],
      'slate',
    );
    return;
  }
  const picture = new PixelCanvas(width, height);
  picture.fillRect(0, 0, width, height, 'sky');
  picture.fillRect(0, 0, width, 18, 'sky-light');
  picture.fillEllipse(-20, height - 22, 120, 60, 'leaf-dark');
  picture.fillEllipse(50, height - 18, 190, 60, 'leaf');
  picture.fillEllipse(156, 6, 18, 18, 'lamp');
  picture.fillEllipse(159, 9, 12, 12, 'lamp-glow');
  picture.fillEllipse(27, 12, 20, 8, 'white');
  picture.fillEllipse(40, 8, 20, 9, 'white');
  picture.fillEllipse(90, 20, 18, 7, 'white');
  picture.fillRoundRect(100, 24, 10, 14, 3, 'cloth-red');
  picture.fillRect(102, 28, 6, 3, 'white');
  canvas.stamp(picture, left, top);
}

function drawProjectorBeam(canvas) {
  const { left, top, height } = SCREEN;
  const length = left - PROJECTOR.x;
  for (let x = PROJECTOR.x + 6; x < left; x += 3) {
    const spread = Math.round(((x - PROJECTOR.x) * height) / length / 2);
    canvas.set(x, PROJECTOR.y - spread, 'lamp-glow');
    canvas.set(x, PROJECTOR.y + spread, 'lamp-glow');
  }
  solid(canvas, PROJECTOR.x - 5, PROJECTOR.y - 3, 10, 7, TONES.metal, 1);
  canvas.fillRect(PROJECTOR.x + 5, PROJECTOR.y - 1, 2, 3, 'lamp-glow');
  canvas.set(left, top + Math.floor(height / 2), 'lamp-glow');
}

// A cinema seat: a rounded back and a cushion in red, no one in it.
function drawSeats(canvas) {
  SEAT_ROWS.forEach(({ top, left, count }) => {
    for (let index = 0; index < count; index++) {
      const x = left + index * SEAT_PITCH;
      solid(canvas, x + 1, top, 6, 4, TONES.red, 2);
      solid(canvas, x, top + 3, 8, 3, TONES.red, 1);
    }
  });
}

function drawLobby(canvas) {
  const wallHeight = HEIGHT - slabHeight;
  canvas.fillRect(LOBBY_WIDTH, 0, 6, wallHeight, 'slate');
  canvas.vline(LOBBY_WIDTH, 0, wallHeight, 'ink');
  canvas.vline(LOBBY_WIDTH + 1, 1, wallHeight - 1, 'gray');
  [40, 56, 72].forEach((x) => poster(canvas, x, 56));
  ticketBooth(canvas, 12);
  popcorn(canvas, 84);
}

function drawCinema(showing) {
  const canvas = roomShell(31, cinemaPalette, FLOORS);
  openMidFloor(canvas, cinemaPalette);
  drawLobby(canvas);
  drawScreen(canvas, showing);
  if (showing) {
    drawProjectorBeam(canvas);
  }
  drawSeats(canvas);
  // The exit lamp over the door.
  canvas.fillRoundRect(CINEMA_WIDTH - 20, 8, 12, 6, 2, 'lamp');
  canvas.fillRect(CINEMA_WIDTH - 17, 10, 6, 2, 'lamp-glow');
  return canvas;
}

// The auditorium has no windows, so night only steps the materials down. The
// screen picture keeps its colors because toNight leaves sky and lamp alone.
export function cinemaSprites() {
  return stateSprites('cinema', 'show', {
    drawDay: drawCinema,
    drawNight: (day, showing) => (showing ? toNight(day) : lightsOff(toNight(day))),
  });
}

// Party hall, 24 x 2 tiles: a double-height room with tall windows, a dance floor
// and a bar. The party state adds streamers, balloons and confetti and a lit floor.

const PARTY_WIDTH = 24 * tileWidth;
export const PARTY_WINDOWS = [
  { left: 21, top: 15, width: 21, height: 60 },
  { left: PARTY_WIDTH - 42, top: 15, width: 21, height: 60 },
];
const DANCE_FLOOR = { left: 72, width: 120 };
const DISCO_BALL = { x: 140, y: 14 };

const partyPalette = {
  wall: 'cloud',
  wallLight: 'white',
  wallDark: 'silver',
  floor: ['wood-light', 'wood', 'wood', 'wood-dark'],
};

const BALLOONS = {
  red: TONES.red,
  blue: TONES.blue,
  gold: TONES.mustard,
};
const confetti = [
  [30, 45, 'cloth-red'],
  [51, 33, 'lamp'],
  [70, 51, 'cloth-blue'],
  [99, 27, 'leaf'],
  [132, 54, 'cloth-red'],
  [156, 36, 'lamp'],
  [181, 48, 'cloth-blue'],
  [210, 30, 'leaf'],
  [228, 57, 'cloth-red'],
  [45, 66, 'leaf'],
  [144, 69, 'lamp'],
  [225, 42, 'white'],
];

function balloon(canvas, left, top, name) {
  solid(canvas, left, top, 7, 9, BALLOONS[name], 3);
  canvas.fillRect(left + 3, top + 9, 1, 5, 'wood-dark');
}

function drawBar(canvas) {
  const base = feetOf(1);
  const left = 200;
  solid(canvas, left, base - 15, 40, 4, TONES.wood, 1);
  solid(canvas, left + 1, base - 11, 38, 12, TONES.wood, 1);
  for (let x = left + 4; x < left + 36; x += 8) {
    canvas.fillRect(x, base - 8, 5, 6, 'wood-dark');
    canvas.hline(x + 1, base - 8, 3, 'wood');
  }
  const bottles = [
    ['leaf', 8],
    ['lamp', 10],
    ['cloth-red', 9],
    ['cloth-blue', 10],
    ['leaf', 8],
  ];
  bottles.forEach(([color, height], index) => {
    const x = left + 4 + index * 7;
    canvas.fillRoundRect(x, base - 15 - height, 4, height, 1, color);
    canvas.fillRect(x + 1, base - 15 - height - 2, 2, 2, 'silver');
  });
}

function drawDanceFloor(canvas, partying) {
  const top = floorRow(1);
  const checkers = partying
    ? [
        ['cloth-red', 'lamp'],
        ['cloth-blue', 'leaf'],
      ]
    : [
        ['silver', 'gray'],
        ['gray', 'silver'],
      ];
  for (let x = DANCE_FLOOR.left; x < DANCE_FLOOR.left + DANCE_FLOOR.width; x += 6) {
    const [upper, lower] = checkers[((x - DANCE_FLOOR.left) / 6) % 2];
    canvas.fillRect(x, top - 2, 6, 2, upper);
    canvas.fillRect(x, top, 6, 1, lower);
  }
}

function drawStreamers(canvas) {
  const colors = ['cloth-red', 'lamp', 'cloth-blue', 'leaf'];
  const span = 57;
  for (let x = 60; x < PARTY_WIDTH - 60; x++) {
    const sag = Math.round(8 * Math.sin((Math.PI * ((x - 60) % span)) / span));
    const color = colors[Math.floor((x - 60) / span) % colors.length];
    canvas.fillRect(x, 5 + sag, 1, 2, color);
  }
}

function drawDiscoBall(canvas) {
  const { x, y } = DISCO_BALL;
  canvas.vline(x + 4, 0, y + 2, 'slate');
  canvas.fillEllipse(x, y, 10, 10, 'silver');
  canvas.fillEllipse(x + 1, y + 1, 5, 5, 'white');
  canvas.fillEllipse(x + 5, y + 5, 5, 5, 'gray');
}

function drawTable(canvas) {
  const base = feetOf(1);
  canvas.fillEllipse(45, base - 16, 18, 4, 'white');
  canvas.hline(47, base - 14, 14, 'silver');
  canvas.fillRect(53, base - 13, 2, 13, 'charcoal');
  canvas.fillRoundRect(48, base - 1, 12, 2, 1, 'charcoal');
}

function drawPartyHall(partying) {
  const canvas = roomShell(24, partyPalette, FLOORS);
  openMidFloor(canvas, partyPalette);
  PARTY_WINDOWS.forEach((window) => drawWindow(canvas, window));
  drawDanceFloor(canvas, partying);
  drawBar(canvas);
  drawTable(canvas);
  balloon(canvas, 54, 9, 'blue');
  balloon(canvas, PARTY_WIDTH - 60, 9, 'red');
  drawDiscoBall(canvas);
  if (!partying) {
    return canvas;
  }
  drawStreamers(canvas);
  balloon(canvas, 45, 12, 'red');
  balloon(canvas, 232, 12, 'gold');
  confetti.forEach(([x, y, color]) => canvas.fillRect(x, y, 2, 2, color));
  return canvas;
}

// Windows glow while the party runs and stay dark when the hall is empty.
export function partyHallSprites() {
  return stateSprites('party-hall', 'party', {
    drawDay: drawPartyHall,
    drawNight: (day, partying) => nightVersion(day, PARTY_WINDOWS, partying),
  });
}
