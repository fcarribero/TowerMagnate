import { PixelCanvas } from '../canvas.mjs';
import { clock, legend as officeLegend, propSprites } from './office.mjs';

// Gym props, placed by the client on top of the bare room units/gym/empty_day (light concrete
// wall with a red stripe, dark rubber floor): machines and benches in the middle, racks and
// shelves against the wall, a mirror, a TV and posters on it. The gym is always open and lit, so
// every prop has only the `idle` look. No prop draws a person; members walk in as people.
// The sizes here must match InteriorSpecs.Gym in
// apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

const legend = { ...officeLegend, h: 'sky-deep' };

function map(rows) {
  const width = rows[0].length;
  rows.forEach((row, index) => {
    if (row.length !== width)
      throw new Error(`gym map row ${index} is ${row.length}, not ${width}`);
  });
  const canvas = new PixelCanvas(width, rows.length);
  canvas.drawMap(0, 0, rows, legend);
  return canvas;
}

function idle(canvas) {
  return { idle: canvas };
}

// A weight plate seen from the side: `top` highlight, `body` fill, ink underside.
function plate(canvas, x, y, width, height, top, body) {
  canvas.fillRect(x, y, width, height, body);
  canvas.hline(x, y, width, top);
  canvas.hline(x, y + height - 1, width, 'ink');
}

// A ball: a rounded 6x5 sphere with a highlight and a shaded side.
function ball(light, body, dark) {
  return map([
    '.kkkk.',
    `k${light}${body}${body}${body}k`,
    `k${body}${body}${body}${body}k`,
    `k${body}${body}${body}${dark}k`,
    '.kkkk.',
  ]);
}

// Layer 1: the middle of the room.

function treadmill() {
  const canvas = new PixelCanvas(20, 13);
  canvas.drawMap(13, 0, ['kkkkkk', 'kGGyGk', 'kkkkkk'], legend);
  canvas.vline(15, 3, 5, 'silver');
  canvas.vline(16, 3, 5, 'slate');
  // Handrail and its post.
  canvas.hline(3, 5, 13, 'silver');
  canvas.vline(3, 6, 2, 'gray');
  // Deck with the belt.
  canvas.hline(0, 8, 19, 'silver');
  canvas.set(0, 9, 'ink');
  canvas.hline(1, 9, 17, 'slate');
  canvas.set(18, 9, 'ink');
  canvas.set(0, 10, 'ink');
  canvas.hline(1, 10, 17, 'charcoal');
  canvas.set(18, 10, 'ink');
  canvas.hline(0, 11, 19, 'gray');
  canvas.hline(1, 12, 2, 'ink');
  canvas.hline(16, 12, 2, 'ink');
  return idle(canvas);
}

function exerciseBike() {
  return idle(
    map([
      '.........kkk',
      '.........sg.',
      '.........s..',
      '.kkkk....s..',
      '..ss.....s..',
      '..s.....ss..',
      '..s..kkkkk..',
      '..s.kgggggk.',
      '..s.kgvvvgk.',
      '..s.kgggggk.',
      '..s..kkkkk..',
      '.kkkkkkkkkk.',
    ]),
  );
}

function weightBench() {
  const canvas = new PixelCanvas(18, 10);
  // Barbell with a plate at each end, resting on two uprights.
  canvas.vline(0, 0, 4, 'ink');
  canvas.vline(1, 0, 4, 'slate');
  canvas.vline(16, 0, 4, 'slate');
  canvas.vline(17, 0, 4, 'ink');
  canvas.hline(2, 1, 14, 'silver');
  canvas.hline(2, 2, 14, 'gray');
  canvas.vline(3, 3, 7, 'slate');
  canvas.vline(14, 3, 7, 'slate');
  // The bench.
  canvas.fillRect(5, 5, 8, 2, 'cloth-red');
  canvas.hline(5, 7, 8, 'ink');
  canvas.vline(6, 8, 2, 'slate');
  canvas.vline(11, 8, 2, 'slate');
  canvas.hline(2, 9, 3, 'ink');
  canvas.hline(13, 9, 3, 'ink');
  return idle(canvas);
}

function rowingMachine() {
  const canvas = new PixelCanvas(22, 6);
  canvas.drawMap(0, 0, ['.kkkk.', 'kgggsk', 'kgvgsk', 'kgggsk', '.kkkk.'], legend);
  canvas.hline(5, 4, 17, 'silver');
  canvas.hline(5, 5, 17, 'slate');
  canvas.set(1, 5, 'ink');
  canvas.set(20, 5, 'ink');
  // Chain to the handle, the seat on its rail and the foot plates.
  canvas.hline(6, 2, 4, 'gray');
  canvas.fillRect(11, 2, 4, 2, 'cloth-red');
  canvas.hline(11, 3, 4, 'ink');
  canvas.vline(19, 0, 4, 'slate');
  canvas.hline(19, 1, 3, 'ink');
  return idle(canvas);
}

function elliptical() {
  return idle(
    map([
      '...........kkkk.',
      '...........kGyk.',
      '...........kkkk.',
      '...........sg...',
      '..........sg....',
      '..kkkk....sg....',
      '.kgggkk...sg....',
      '.kgvgkvvvvsg....',
      '.kgggk..ss......',
      '..kkk...ss......',
      '........ss......',
      '..vvvvvvvvvvvv..',
      '..kkkkkkkkkkkk..',
      '..k..........k..',
    ]),
  );
}

function yogaMat() {
  const canvas = new PixelCanvas(16, 3);
  canvas.hline(2, 0, 14, 'sky');
  canvas.hline(0, 1, 16, 'cloth-blue');
  canvas.hline(0, 2, 16, 'sky-deep');
  canvas.vline(0, 0, 3, 'sky-deep');
  canvas.set(1, 0, 'cloth-blue');
  return idle(canvas);
}

function kettlebells() {
  return idle(map(['.kkk..kkk.', '.k.k..k.k.', 'kccckkrrrk', 'kgcckkwrrk', '.kkk..kkk.']));
}

function plyoBox() {
  const canvas = new PixelCanvas(8, 6);
  canvas.fillRect(0, 0, 8, 6, 'wood');
  canvas.strokeRect(0, 0, 8, 6, 'ink');
  canvas.hline(1, 1, 6, 'wood-light');
  canvas.hline(2, 3, 4, 'wood-dark');
  return idle(canvas);
}

// Layer 0: against the wall, on the floor.

function dumbbellRack() {
  const canvas = new PixelCanvas(18, 10);
  canvas.vline(0, 0, 10, 'slate');
  canvas.vline(17, 0, 10, 'slate');
  canvas.hline(0, 4, 18, 'silver');
  canvas.hline(0, 5, 18, 'slate');
  canvas.hline(0, 9, 18, 'slate');
  [
    [2, 1, 'charcoal'],
    [7, 1, 'cloth-red'],
    [12, 1, 'charcoal'],
    [2, 6, 'cloth-red'],
    [7, 6, 'charcoal'],
    [12, 6, 'cloth-red'],
  ].forEach(([x, y, color]) => {
    canvas.vline(x, y, 3, color);
    canvas.vline(x + 4, y, 3, color);
    canvas.hline(x + 1, y + 1, 3, 'silver');
  });
  return idle(canvas);
}

function squatRack() {
  const canvas = new PixelCanvas(14, 22);
  [1, 11].forEach((x) => {
    canvas.vline(x, 0, 22, 'silver');
    canvas.vline(x + 1, 0, 22, 'slate');
  });
  canvas.hline(1, 0, 12, 'silver');
  canvas.hline(1, 1, 12, 'gray');
  canvas.hline(3, 5, 8, 'slate');
  canvas.hline(3, 15, 8, 'slate');
  // The loaded barbell on the hooks.
  canvas.hline(0, 9, 14, 'silver');
  canvas.hline(0, 10, 14, 'gray');
  canvas.vline(0, 7, 6, 'cloth-red');
  canvas.vline(13, 7, 6, 'cloth-red');
  canvas.hline(0, 21, 5, 'ink');
  canvas.hline(9, 21, 5, 'ink');
  return idle(canvas);
}

function cableMachine() {
  const canvas = new PixelCanvas(12, 20);
  canvas.strokeRect(0, 0, 12, 20, 'ink');
  canvas.fillRect(1, 1, 10, 18, 'slate');
  canvas.hline(1, 1, 10, 'gray');
  canvas.vline(1, 1, 18, 'gray');
  // The weight stack with its pin, the cable and the handle.
  canvas.fillRect(2, 4, 5, 13, 'ink');
  for (let y = 5; y < 17; y += 2) canvas.hline(2, y, 5, 'silver');
  canvas.set(4, 9, 'cloth-red');
  canvas.set(9, 1, 'white');
  canvas.vline(9, 2, 11, 'silver');
  canvas.hline(8, 13, 3, 'cloth-red');
  return idle(canvas);
}

// A Swedish ladder: two rails with rungs between them.
function wallBars() {
  const canvas = new PixelCanvas(10, 20);
  canvas.vline(0, 0, 20, 'wood-light');
  canvas.vline(1, 0, 20, 'wood');
  canvas.vline(8, 0, 20, 'wood');
  canvas.vline(9, 0, 20, 'wood-dark');
  for (let y = 1; y < 19; y += 3) {
    canvas.hline(2, y, 6, 'wood-light');
    canvas.hline(2, y + 1, 6, 'wood-dark');
  }
  return idle(canvas);
}

function waterCooler() {
  return idle(
    map([
      '.kkk.',
      'kSBBk',
      'kSBBk',
      'kBBBk',
      '.kkk.',
      'kCCCk',
      'kbCrk',
      'kCCCk',
      'kCCCk',
      'kCCgk',
      'kgggk',
      'kkkkk',
    ]),
  );
}

function plateTree() {
  const canvas = new PixelCanvas(8, 11);
  canvas.vline(3, 0, 10, 'gray');
  canvas.vline(4, 0, 10, 'slate');
  plate(canvas, 0, 1, 3, 2, 'slate', 'charcoal');
  plate(canvas, 0, 4, 3, 2, 'cloth-red', 'cloth-red');
  plate(canvas, 0, 7, 3, 2, 'slate', 'charcoal');
  plate(canvas, 5, 2, 3, 2, 'cloth-red', 'cloth-red');
  plate(canvas, 5, 5, 3, 2, 'slate', 'charcoal');
  plate(canvas, 5, 8, 3, 2, 'slate', 'charcoal');
  canvas.hline(0, 10, 8, 'ink');
  return idle(canvas);
}

function ballRack() {
  const canvas = new PixelCanvas(12, 8);
  canvas.stamp(ball('S', 'B', 'h'), 0, 1);
  canvas.stamp(ball('w', 'r', 'k'), 6, 1);
  canvas.hline(0, 6, 12, 'silver');
  canvas.hline(0, 7, 12, 'slate');
  return idle(canvas);
}

function lockers() {
  const canvas = new PixelCanvas(15, 20);
  [0, 8].forEach((left) => {
    canvas.fillRect(left, 0, 7, 20, 'sky-deep');
    canvas.strokeRect(left, 0, 7, 20, 'ink');
    canvas.vline(left + 1, 1, 18, 'sky');
    canvas.hline(left + 2, 2, 3, 'ink');
    canvas.hline(left + 2, 4, 3, 'ink');
    canvas.set(left + 5, 9, 'silver');
  });
  return idle(canvas);
}

// On the wall.

function mirror() {
  const canvas = new PixelCanvas(20, 10);
  canvas.strokeRect(0, 0, 20, 10, 'ink');
  canvas.fillRect(1, 1, 18, 8, 'glass');
  [
    [3, 7],
    [4, 6],
    [5, 5],
    [6, 4],
    [11, 7],
    [12, 6],
    [13, 5],
    [14, 4],
  ].forEach(([x, y]) => canvas.set(x, y, 'white'));
  return idle(canvas);
}

function tv() {
  const canvas = new PixelCanvas(12, 7);
  canvas.strokeRect(0, 0, 12, 6, 'ink');
  canvas.fillRect(1, 1, 10, 4, 'sky');
  canvas.hline(1, 4, 10, 'leaf');
  canvas.set(3, 2, 'white');
  canvas.set(8, 3, 'lamp');
  canvas.hline(4, 6, 4, 'slate');
  return idle(canvas);
}

// A motivational poster with a dumbbell.
function poster() {
  return idle(
    map([
      'kkkkkkkk',
      'krrrrrrk',
      'krwwrwrk',
      'kcwwwwck',
      'kcvvvvck',
      'kcwwwwck',
      'kwwwwwwk',
      'kwbbbbwk',
      'kwwwwwwk',
      'kkkkkkkk',
    ]),
  );
}

// A whiteboard with the day's workout.
function workoutBoard() {
  const canvas = new PixelCanvas(14, 9);
  canvas.fillRect(0, 0, 14, 8, 'silver');
  canvas.fillRect(1, 1, 12, 6, 'white');
  canvas.hline(2, 2, 5, 'cloth-blue');
  canvas.hline(8, 2, 3, 'gray');
  canvas.hline(2, 4, 4, 'cloth-blue');
  canvas.hline(7, 4, 4, 'gray');
  canvas.hline(2, 6, 6, 'cloth-red');
  canvas.hline(2, 8, 10, 'gray');
  canvas.set(4, 8, 'cloth-red');
  canvas.set(6, 8, 'cloth-blue');
  return idle(canvas);
}

export function gymProps() {
  return {
    treadmill: treadmill(),
    'exercise-bike': exerciseBike(),
    'weight-bench': weightBench(),
    'rowing-machine': rowingMachine(),
    elliptical: elliptical(),
    'yoga-mat': yogaMat(),
    kettlebells: kettlebells(),
    'plyo-box': plyoBox(),
    'dumbbell-rack': dumbbellRack(),
    'squat-rack': squatRack(),
    'cable-machine': cableMachine(),
    'wall-bars': wallBars(),
    'water-cooler': waterCooler(),
    'plate-tree': plateTree(),
    'ball-rack': ballRack(),
    lockers: lockers(),
    mirror: mirror(),
    tv: tv(),
    poster: poster(),
    'workout-board': workoutBoard(),
    clock: idle(clock()),
  };
}

export const gymGroup = {
  name: 'gym',
  draw() {
    return propSprites('gym', gymProps(), [[24, 8]]);
  },
};
