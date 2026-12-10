import { toBurnt } from '../burnt.mjs';
import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { TONES, ceilingLight, feetOf, solid } from './fittings.mjs';
import { FLOOR_ROW, drawWindow, nightVersion, rentalSprites, roomShell } from './shell.mjs';

const { floorHeight, slabHeight } = metrics;
const STATES = ['closed', 'occupied'];
const BASE = feetOf();

function floorRowOf(level) {
  return level * floorHeight + FLOOR_ROW;
}

// Every service unit has a closed and an occupied sprite for day and night, and
// one burnt sprite that is the same at any hour.
// A unit with seeded furniture also has a bare `empty` room, the base the client puts the
// furniture on (apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs).
// None of these sprites has a person in it; people are drawn separately.
function serviceSprites(subject, { windows = [], drawDay, bare }) {
  const sprites = rentalSprites(subject, {
    windows,
    drawDay: (state) => (state === 'empty' ? bare() : drawDay(state === 'occupied')),
    states: bare === undefined ? STATES : ['empty', ...STATES],
  });
  sprites.push({
    id: `units/${subject}/burnt`,
    canvas: toBurnt(drawDay(false), { windows }),
  });
  return sprites;
}

// A car in side view, 30 wide and 14 tall, facing right. `top` is the row of the roof.
function drawCar(room, left, top, tones) {
  const [hi, mid, lo] = tones;
  room.fillEllipse(left + 3, top + 11, 6, 6, 'ink');
  room.fillEllipse(left + 21, top + 11, 6, 6, 'ink');
  room.fillPolygon(
    [
      [left + 6, top + 5],
      [left + 10, top],
      [left + 21, top],
      [left + 25, top + 5],
    ],
    mid,
  );
  room.fillPolygon(
    [
      [left + 8, top + 5],
      [left + 11, top + 1],
      [left + 15, top + 1],
      [left + 15, top + 5],
    ],
    'glass',
  );
  room.fillPolygon(
    [
      [left + 16, top + 5],
      [left + 16, top + 1],
      [left + 20, top + 1],
      [left + 23, top + 5],
    ],
    'glass',
  );
  solid(room, left, top + 5, 30, 7, [hi, mid, lo], 2);
  room.hline(left + 2, top + 8, 26, lo);
  room.fillEllipse(left + 4, top + 12, 4, 4, 'charcoal');
  room.fillEllipse(left + 22, top + 12, 4, 4, 'charcoal');
  room.fillEllipse(left + 5, top + 13, 2, 2, 'silver');
  room.fillEllipse(left + 23, top + 13, 2, 2, 'silver');
  room.fillRect(left + 27, top + 6, 3, 2, 'lamp-glow');
  room.fillRect(left, top + 6, 2, 2, 'cloth-red-light');
}

function parkingSign(room, left, top) {
  room.fillRoundRect(left, top, 13, 13, 2, 'white');
  room.fillRoundRect(left + 1, top + 1, 11, 11, 2, 'cloth-blue');
  room.vline(left + 4, top + 3, 7, 'white');
  room.hline(left + 4, top + 3, 4, 'white');
  room.hline(left + 4, top + 6, 4, 'white');
  room.vline(left + 8, top + 4, 2, 'white');
}

export const SECURITY_WINDOWS = [{ left: 9, top: 6, width: 18, height: 11 }];
const securityLook = {
  wall: 'concrete-light',
  wallLight: 'cloud',
  wallDark: 'concrete',
  floor: ['gray', 'slate', 'slate', 'charcoal'],
};

function shield(room, left, top) {
  const points = [
    [left, top],
    [left + 13, top],
    [left + 13, top + 7],
    [left + 6.5, top + 14],
    [left, top + 7],
  ];
  room.fillPolygon(points, 'ink');
  room.fillPolygon(
    [
      [left + 1, top + 1],
      [left + 12, top + 1],
      [left + 12, top + 7],
      [left + 6.5, top + 12.5],
      [left + 1, top + 7],
    ],
    'cloth-blue',
  );
  room.fillPolygon(
    [
      [left + 1, top + 1],
      [left + 6, top + 1],
      [left + 6, top + 11],
      [left + 1, top + 7],
    ],
    'cloth-blue-light',
  );
  room.fillEllipse(left + 4, top + 4, 5, 5, 'lamp');
}

function drawMonitorWall(room, occupied) {
  solid(room, 54, 6, 78, 22, TONES.dark, 2);
  const screens = ['leaf', 'lamp-glow', 'glass'];
  screens.forEach((color, index) => {
    const left = 58 + index * 24;
    room.fillRoundRect(left, 9, 20, 15, 1, 'ink');
    room.fillRect(left + 1, 10, 18, 13, occupied ? color : 'charcoal');
    if (occupied) {
      room.hline(left + 3, 13, 7, 'white');
      room.hline(left + 7, 17, 9, 'white');
      room.hline(left + 3, 20, 5, 'white');
    } else {
      room.fillPolygon(
        [
          [left + 3, 10],
          [left + 7, 10],
          [left + 3, 18],
          [left + 1, 18],
        ],
        'slate',
      );
    }
  });
}

function drawLocker(room, left) {
  solid(room, left, BASE - 30, 11, 31, TONES.metal, 1);
  room.vline(left + 1, BASE - 28, 27, 'gray-light');
  room.hline(left + 3, BASE - 26, 6, 'slate');
  room.hline(left + 3, BASE - 24, 6, 'slate');
  room.fillRect(left + 8, BASE - 14, 2, 3, 'lamp');
  room.hline(left, BASE - 15, 11, 'slate');
}

function bareSecurity() {
  const room = roomShell(16, securityLook);
  SECURITY_WINDOWS.forEach((window) => drawWindow(room, window));
  return room;
}

function drawSecurity(occupied) {
  const room = bareSecurity();
  ceilingLight(room, 40, 24, occupied);
  ceilingLight(room, 110, 24, occupied);
  shield(room, 34, 8);
  drawMonitorWall(room, occupied);

  // The desk with a radio and a stack of forms.
  solid(room, 51, BASE - 14, 84, 4, TONES.wood, 1);
  solid(room, 53, BASE - 10, 80, 11, TONES.wood, 1);
  room.vline(54, BASE - 9, 10, 'wood-dark');
  room.vline(131, BASE - 9, 10, 'wood-dark');
  room.fillRect(80, BASE - 8, 26, 7, 'wood-dark');
  solid(room, 62, BASE - 19, 9, 5, TONES.metal, 1);
  room.set(65, BASE - 17, 'lamp');
  solid(room, 100, BASE - 17, 8, 3, TONES.paper, 1);
  solid(room, 116, BASE - 18, 5, 4, TONES.red, 1);

  [138, 150, 162].forEach((left) => drawLocker(room, left));
  return room;
}

export const MEDICAL_WINDOWS = [
  { left: 15, top: 6, width: 21, height: 12 },
  { left: 84, top: 6, width: 21, height: 12 },
  { left: 225, top: 6, width: 21, height: 12 },
];
const medicalLook = {
  wall: 'white',
  wallLight: 'white',
  wallDark: 'cloud',
  floor: ['cloud', 'silver', 'silver', 'gray'],
};

function drawRedCross(room, left, top) {
  solid(room, left, top, 18, 18, TONES.paper, 3);
  room.fillRoundRect(left + 7, top + 3, 4, 12, 1, 'cloth-red');
  room.fillRoundRect(left + 3, top + 7, 12, 4, 1, 'cloth-red');
}

// A hospital bed with rails, a blue blanket and a pillow. The head is at the left.
function drawBed(room, left) {
  const top = BASE - 22;
  room.fillRect(left + 2, BASE - 3, 3, 4, 'gray');
  room.fillRect(left + 40, BASE - 3, 3, 4, 'gray');
  solid(room, left, top + 10, 45, 5, TONES.metal, 2);
  solid(room, left + 1, top + 4, 43, 7, TONES.paper, 2);
  solid(room, left + 14, top + 3, 30, 9, TONES.blue, 3);
  solid(room, left + 2, top, 11, 6, TONES.paper, 3);
  solid(room, left, top - 4, 3, 19, TONES.metal, 1);
  solid(room, left + 42, top, 3, 15, TONES.metal, 1);
}

function bareMedical() {
  const room = roomShell(26, medicalLook);
  MEDICAL_WINDOWS.forEach((window) => drawWindow(room, window));
  return room;
}

function drawMedical(occupied) {
  const room = bareMedical();
  [30, 110, 200, 260].forEach((left) => ceilingLight(room, left, 20, occupied));
  drawRedCross(room, 150, 8);

  drawBed(room, 21);
  drawBed(room, 90);
  // A glass privacy screen between the beds on a steel rail.
  room.fillRect(69, BASE - 24, 8, 25, 'glass');
  room.vline(70, BASE - 24, 25, 'white');
  room.hline(66, BASE - 25, 14, 'gray');
  room.fillRect(72, BASE - 1, 2, 3, 'gray');

  // A medicine cabinet with a red cross.
  solid(room, 162, 20, 27, 21, TONES.paper, 2);
  room.hline(163, 30, 25, 'silver');
  room.fillRect(174, 23, 2, 5, 'cloth-red');
  room.fillRect(172, 25, 6, 2, 'cloth-red');
  room.fillRect(174, 33, 2, 5, 'cloth-red');
  room.fillRect(172, 35, 6, 2, 'cloth-red');

  // A monitor on a stand.
  solid(room, 201, 20, 12, 21, TONES.metal, 1);
  room.fillRect(203, 22, 8, 6, 'charcoal');
  room.hline(204, 25, 6, occupied ? 'leaf' : 'slate');
  room.fillRect(202, BASE, 10, 1, 'gray');

  // The reception counter.
  solid(room, 252, BASE - 14, 40, 3, TONES.wood, 1);
  solid(room, 253, BASE - 11, 38, 12, TONES.wood, 1);
  room.vline(272, BASE - 10, 10, 'wood-dark');
  return room;
}

const garageLook = {
  wall: 'concrete-dark',
  wallLight: 'concrete',
  wallDark: 'charcoal',
  floor: ['concrete', 'concrete-dark', 'concrete-dark', 'charcoal'],
};

const RAMP_LEFT = 6;
const RAMP_RIGHT = 177;
const RAMP_TOP_START = 12;
const RAMP_TOP_END = 33;
const RAMP_CAR_LEFT = 72;

function rampTop(x) {
  const progress = (x - RAMP_LEFT) / (RAMP_RIGHT - RAMP_LEFT);
  return Math.round(RAMP_TOP_START + progress * (RAMP_TOP_END - RAMP_TOP_START));
}

function drawRamp(room) {
  for (let x = RAMP_LEFT; x <= RAMP_RIGHT; x++) {
    const top = rampTop(x);
    room.vline(x, top, FLOOR_ROW - top + 1, 'concrete');
    room.set(x, top, 'concrete-light');
    room.set(x, top + 1, 'concrete-light');
    room.set(x, top + 2, x % 12 < 6 ? 'lamp' : 'concrete');
    room.set(x, top + 3, x % 12 < 6 ? 'lamp' : 'concrete');
    room.set(x, top + 4, 'concrete-dark');
    room.set(x, top + 5, 'concrete-dark');
  }
}

function drawBarrier(room, left) {
  solid(room, left, 21, 6, 21, TONES.steel, 1);
  room.fillRect(left + 1, 25, 2, 2, 'ink');
  room.fillRect(left - 33, 24, 33, 4, 'white');
  for (let x = left - 33; x < left; x += 6) {
    room.fillRect(x, 24, 3, 4, 'cloth-red');
  }
  room.set(left + 3, 26, 'cloth-red');
}

function drawParkingRamp(occupied) {
  const room = roomShell(16, garageLook);
  parkingSign(room, 144, 8);
  [45, 105, 165].forEach((left) => ceilingLight(room, left - 8, 16, true));
  drawRamp(room);
  drawBarrier(room, 180);
  if (occupied) {
    const surface = rampTop(RAMP_CAR_LEFT + 15);
    drawCar(room, RAMP_CAR_LEFT, surface - 13, TONES.red);
  }
  return room;
}

function drawParkingSpace(occupied) {
  const room = roomShell(4, garageLook);
  parkingSign(room, 6, 8);
  ceilingLight(room, 20, 10, true);
  room.vline(3, 33, 6, 'lamp');
  room.vline(44, 33, 6, 'lamp');
  // A charging post.
  solid(room, 38, 21, 6, 20, TONES.steel, 1);
  for (let y = 24; y < 38; y += 5) {
    room.hline(39, y, 4, 'lamp');
  }
  if (occupied) {
    drawCar(room, 6, 29, TONES.blue);
  }
  return room;
}

// A parking space with no road link: the lamps are dead and a red cross covers the sign.
function drawDisconnectedParkingSpace() {
  const room = drawParkingSpace(false);
  room.fillRect(3, 33, 1, 6, 'slate');
  room.fillRect(44, 33, 1, 6, 'slate');
  for (let y = 24; y < 38; y += 5) {
    room.hline(39, y, 4, 'slate');
  }
  room.hline(20, 3, 10, 'gray');
  for (let i = 0; i < 13; i++) {
    for (const dx of [0, 1]) {
      room.set(6 + i + dx, 8 + i, 'cloth-red');
      room.set(18 - i + dx, 8 + i, 'cloth-red');
    }
  }
  return room;
}

// What a disconnected parking space adds to the bare one (dead lamps, the red cross), with
// every other pixel clear, to lay over the bare space and its seeded vehicle.
export function parkingDisconnectedOverlay() {
  const bare = drawParkingSpace(false);
  const cut = drawDisconnectedParkingSpace();
  const overlay = new PixelCanvas(bare.width, bare.height);
  for (let y = 0; y < bare.height; y++) {
    for (let x = 0; x < bare.width; x++) {
      if (cut.get(x, y) !== bare.get(x, y)) overlay.set(x, y, cut.get(x, y));
    }
  }
  return overlay;
}

const RECYCLING_FLOORS = 2;
// The recycling center and the subway station are always underground, so they have no windows.
const RECYCLING_WINDOWS = [];
const recyclingLook = {
  wall: 'concrete-light',
  wallLight: 'cloud',
  wallDark: 'concrete',
  floor: ['silver', 'gray', 'gray', 'slate'],
};
const CONVEYOR = { left: 66, width: 174 };

function drawBin(room, left, top, tones) {
  solid(room, left, top, 21, 21, tones, 2);
  room.fillRect(left + 2, top + 21, 17, 2, 'slate');
  room.fillRoundRect(left + 6, top + 6, 9, 9, 2, 'white');
  room.fillRoundRect(left + 7, top + 7, 7, 7, 2, tones[1]);
}

function drawConveyor(room, top, loaded) {
  solid(room, CONVEYOR.left, top, CONVEYOR.width, 6, TONES.dark, 2);
  for (let x = CONVEYOR.left + 3; x < CONVEYOR.left + CONVEYOR.width - 2; x += 9) {
    room.fillRect(x, top + 3, 3, 1, loaded ? 'gray' : 'slate');
  }
  for (let x = CONVEYOR.left + 12; x < CONVEYOR.left + CONVEYOR.width; x += 36) {
    room.fillRect(x, top + 6, 2, FLOOR_ROW + floorHeight - top - 6 - (FLOOR_ROW - 42), 'slate');
  }
  if (loaded) {
    const items = [
      { x: 72, color: TONES.blue },
      { x: 93, color: TONES.leaf },
      { x: 192, color: TONES.mustard },
      { x: 216, color: TONES.wood },
    ];
    items.forEach(({ x, color }) => solid(room, x, top - 8, 9, 8, color, 1));
  }
}

function drawSorter(room, top, running) {
  const glow = (color) => (running ? color : 'charcoal');
  solid(room, 120, top, 63, 42, TONES.metal, 3);
  room.fillRoundRect(129, top + 6, 18, 12, 2, 'ink');
  room.fillRect(131, top + 8, 14, 8, glow('lamp-glow'));
  room.set(159, top + 9, glow('leaf'));
  room.set(165, top + 9, glow('lamp'));
  room.set(171, top + 9, glow('cloth-red'));
  room.hline(129, top + 27, 45, 'slate');
  room.hline(129, top + 32, 45, 'slate');
}

function drawCompactor(room, top, running) {
  solid(room, 249, top, 27, 36, TONES.metal, 2);
  room.fillRoundRect(252, top + 3, 21, 12, 2, 'slate');
  room.fillRect(259, top + 15, 7, running ? 6 : 12, 'gray');
  room.fillRect(252, top + 30, 21, 3, 'cloth-red');
}

function drawRecyclingSign(room, left, top) {
  solid(room, left, top, 21, 21, [ 'leaf', 'leaf-dark', 'ink' ], 3);
  room.fillRoundRect(left + 1, top + 1, 19, 19, 3, 'leaf-dark');
  room.hline(left + 6, top + 5, 9, 'white');
  room.fillRect(left + 14, top + 6, 2, 3, 'white');
  room.vline(left + 5, top + 6, 8, 'white');
  room.fillRect(left + 6, top + 13, 2, 2, 'white');
  room.hline(left + 8, top + 15, 7, 'white');
  room.fillRect(left + 15, top + 13, 2, 2, 'white');
}

// The chute drops from the upper floor through the slab to the lower floor.
function drawChute(room) {
  const left = 12;
  solid(room, left, 9, 9, 78, TONES.steel, 1);
  room.vline(left + 7, 10, 76, 'gray-dark');
  solid(room, left - 4, 9, 17, 5, TONES.metal, 1);
}

function drawHopper(room) {
  solid(room, 129, 30, 45, 12, TONES.steel, 2);
  room.hline(131, 32, 41, 'silver');
  room.fillRect(148, 42, 7, 7, 'slate');
}

function drawRecycling(occupied) {
  const room = roomShell(25, recyclingLook, RECYCLING_FLOORS);
  RECYCLING_WINDOWS.forEach((window) => drawWindow(room, window));
  [30, 120, 220].forEach((left) => ceilingLight(room, left, 20, occupied));
  drawRecyclingSign(room, 190, 9);
  drawHopper(room);
  drawBin(room, 240, floorRowOf(0) - 22, TONES.leaf);
  drawBin(room, 264, floorRowOf(0) - 22, TONES.blue);

  const lowerFloor = floorRowOf(1);
  drawConveyor(room, lowerFloor - 18, occupied);
  drawSorter(room, lowerFloor - 42, occupied);
  drawCompactor(room, lowerFloor - 36, occupied);
  drawBin(room, 36, lowerFloor - 22, TONES.blue);
  drawChute(room);
  return room;
}

const SUBWAY_FLOORS = 3;
const PLATFORM_LEVEL = SUBWAY_FLOORS - 1;
const SUBWAY_WINDOWS = [];
const ESCALATOR_LENGTH = 84;
const TRAIN = { left: 105, width: 234, cars: 3 };
const subwayLook = {
  wall: 'concrete',
  wallLight: 'concrete-light',
  wallDark: 'concrete-dark',
  floor: ['concrete-light', 'concrete', 'concrete', 'concrete-dark'],
};

function drawSubwaySign(room, left, top) {
  solid(room, left, top, 36, 13, TONES.blue, 2);
  room.fillRoundRect(left + 4, top + 3, 8, 8, 4, 'white');
  room.fillRoundRect(left + 6, top + 5, 4, 4, 2, 'cloth-blue');
  room.hline(left + 15, top + 5, 17, 'white');
  room.hline(left + 15, top + 8, 12, 'white');
}

// Opens the slab under `level` so an escalator can pass through.
function drawEscalatorRun(room, left, level) {
  const topRow = floorRowOf(level);
  const bottomRow = floorRowOf(level + 1);
  room.fillRect(left, topRow + 1, ESCALATOR_LENGTH, slabHeight, 'charcoal');
  for (let step = 0; step < ESCALATOR_LENGTH; step++) {
    const y = topRow + Math.round((step * (bottomRow - topRow)) / ESCALATOR_LENGTH);
    room.set(left + step, y, 'silver');
    room.set(left + step, y + 1, 'silver');
    room.set(left + step, y + 2, 'slate');
    room.set(left + step, y - 12, 'gray-light');
    room.set(left + step, y - 11, 'gray');
    if (step % 6 === 0) {
      room.vline(left + step, y + 3, bottomRow - y - 3, 'charcoal');
    }
  }
}

function drawTicketGates(room, left) {
  const top = floorRowOf(1) - 14;
  [0, 21, 42].forEach((offset) => {
    solid(room, left + offset, top, 9, 15, TONES.metal, 2);
    room.fillRect(left + offset + 3, top + 3, 3, 2, 'lamp');
  });
}

function drawTrain(room) {
  const top = floorRowOf(PLATFORM_LEVEL) - 32;
  const carWidth = TRAIN.width / TRAIN.cars;
  solid(room, TRAIN.left, top, TRAIN.width, 33, TONES.paper, 3);
  room.fillRect(TRAIN.left, top + 21, TRAIN.width, 9, 'cloth-blue');
  room.hline(TRAIN.left, top + 21, TRAIN.width, 'cloth-blue-light');
  room.hline(TRAIN.left, top + 30, TRAIN.width, 'cloth-blue-dark');
  for (let car = 0; car < TRAIN.cars; car++) {
    const left = TRAIN.left + car * carWidth;
    room.vline(left, top + 1, 31, 'silver');
    for (let window = 0; window < 3; window++) {
      room.fillRoundRect(left + 9 + window * 21, top + 6, 12, 10, 2, 'lamp');
      room.fillRoundRect(left + 12 + window * 21, top + 8, 6, 5, 1, 'lamp-glow');
    }
    room.fillRoundRect(left + carWidth - 15, top + 4, 6, 26, 2, 'lamp-glow');
    room.vline(left + carWidth - 12, top + 5, 24, 'silver');
  }
}

function drawPlatform(room) {
  const row = floorRowOf(PLATFORM_LEVEL);
  const top = PLATFORM_LEVEL * floorHeight;
  room.fillRect(1, top + 9, room.width - 2, 30, 'charcoal');
  for (let x = 9; x < room.width - 9; x += 60) {
    room.fillRoundRect(x, top + 5, 18, 3, 1, 'lamp');
  }
  room.fillRect(1, row - 3, room.width - 2, 4, 'lamp');
  for (let x = 1; x < room.width - 1; x += 9) {
    room.hline(x, row - 3, 4, 'ink');
    room.hline(x, row - 2, 4, 'ink');
  }
  room.hline(1, row + 1, room.width - 2, 'silver');
  room.hline(1, row + 2, room.width - 2, 'slate');
}

function drawSubwayStation(occupied) {
  const room = roomShell(30, subwayLook, SUBWAY_FLOORS);
  SUBWAY_WINDOWS.forEach((window) => drawWindow(room, window));
  drawSubwaySign(room, 162, 24);
  drawSubwaySign(room, 54, floorHeight + 9);
  drawTicketGates(room, 225);
  drawTicketGates(room, 288);
  drawPlatform(room);
  drawEscalatorRun(room, 114, 0);
  drawEscalatorRun(room, 12, 1);
  if (occupied) {
    drawTrain(room);
  }
  return room;
}

export function securitySprites() {
  return serviceSprites('security', {
    windows: SECURITY_WINDOWS,
    drawDay: drawSecurity,
    bare: bareSecurity,
  });
}

export function medicalCenterSprites() {
  return serviceSprites('medical-center', {
    windows: MEDICAL_WINDOWS,
    drawDay: drawMedical,
    bare: bareMedical,
  });
}

export function parkingRampSprites() {
  return serviceSprites('parking-ramp', { drawDay: drawParkingRamp });
}

export function parkingSpaceSprites() {
  const disconnected = drawDisconnectedParkingSpace();
  return [
    ...serviceSprites('parking-space', {
      drawDay: drawParkingSpace,
      bare: () => drawParkingSpace(false),
    }),
    { id: 'units/parking-space/disconnected_day', canvas: disconnected },
    { id: 'units/parking-space/disconnected_night', canvas: nightVersion(disconnected, []) },
  ];
}

export function recyclingCenterSprites() {
  return serviceSprites('recycling-center', {
    windows: RECYCLING_WINDOWS,
    drawDay: drawRecycling,
  });
}

export function subwayStationSprites() {
  return serviceSprites('subway-station', {
    windows: SUBWAY_WINDOWS,
    drawDay: drawSubwayStation,
  });
}
