import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { pixelNoise } from '../noise.mjs';
import { scalePx } from '../scale.mjs';
import { drawCalmPerson } from './people.mjs';

const BELL_FRAME = { width: scalePx(32), height: scalePx(26) };
const BELL_CENTER = BELL_FRAME.width / 2;
const BELL_PIVOT = { x: BELL_CENTER, y: scalePx(1) };
const BELL_SWING_DEGREES = [-26, -6, 26, 6];

// Half width of the old 8 px bell for each row, from the crown down to the lip. The bell is
// drawn at 1.5 times that, so each old row becomes 1.5 rows.
const OLD_HALF_WIDTHS = [2, 3, 4, 4, 5, 5, 5, 6, 6, 6, 7, 7];
const BELL_ROWS = scalePx(OLD_HALF_WIDTHS.length);
const BELL_TOP_ROW = scalePx(4);

function halfWidthOf(row) {
  const old = OLD_HALF_WIDTHS[Math.min(Math.floor(row / 1.5), OLD_HALF_WIDTHS.length - 1)];
  return scalePx(old);
}

// A gold bell in three tones: light on the upper left, shade on the right.
function bellAtRest() {
  const canvas = new PixelCanvas(BELL_FRAME.width, BELL_FRAME.height);
  canvas.fillRect(BELL_CENTER - 6, 0, 13, 3, 'wood-dark');
  canvas.fillRect(BELL_CENTER - 1, 3, 3, 3, 'wood-dark');
  for (let row = 0; row < BELL_ROWS; row++) {
    const half = halfWidthOf(row);
    const y = BELL_TOP_ROW + row;
    canvas.hline(BELL_CENTER - half, y, half * 2 + 1, 'mustard');
    canvas.fillRect(BELL_CENTER - half + 1, y, 3, 1, 'mustard-light');
    canvas.fillRect(BELL_CENTER + half - 2, y, 3, 1, 'mustard-dark');
  }
  const lipY = BELL_TOP_ROW + BELL_ROWS;
  canvas.fillRect(BELL_CENTER - 12, lipY, 25, 2, 'mustard-light');
  canvas.fillRect(BELL_CENTER - 12, lipY + 2, 25, 2, 'mustard-dark');
  canvas.fillEllipse(BELL_CENTER - 2, lipY + 3, 4, 4, 'wood-dark');
  return canvas;
}

// Turns the drawing around the pivot, sampling the nearest source pixel.
function swung(source, degrees) {
  const radians = (degrees * Math.PI) / 180;
  const cos = Math.cos(radians);
  const sin = Math.sin(radians);
  const turned = new PixelCanvas(source.width, source.height);
  for (let y = 0; y < source.height; y++) {
    for (let x = 0; x < source.width; x++) {
      const dx = x - BELL_PIVOT.x;
      const dy = y - BELL_PIVOT.y;
      const fromX = Math.round(BELL_PIVOT.x + dx * cos + dy * sin);
      const fromY = Math.round(BELL_PIVOT.y - dx * sin + dy * cos);
      turned.set(x, y, source.get(fromX, fromY));
    }
  }
  return turned;
}

const NEIGHBOURS = [
  [1, 0],
  [-1, 0],
  [0, 1],
  [0, -1],
];

function outlined(canvas) {
  const result = canvas.clone();
  for (let y = 0; y < canvas.height; y++) {
    for (let x = 0; x < canvas.width; x++) {
      const touchesBell = NEIGHBOURS.some(([dx, dy]) => canvas.get(x + dx, y + dy) !== 0);
      if (canvas.get(x, y) === 0 && touchesBell) {
        result.set(x, y, 'ink');
      }
    }
  }
  return result;
}

function numbered(id, canvases) {
  return canvases.map((canvas, index) => ({
    id: `${id}_${String(index + 1).padStart(2, '0')}`,
    canvas,
  }));
}

function bellSprites() {
  const rest = bellAtRest();
  const frames = BELL_SWING_DEGREES.map((degrees) => outlined(swung(rest, degrees)));
  return numbered('events/wedding-bell/swing', frames);
}

const PETAL_FRAME_SIZE = metrics.floorHeight;
const PETAL_ORIGIN = {
  x: PETAL_FRAME_SIZE / 2,
  y: PETAL_FRAME_SIZE - metrics.slabHeight - scalePx(4),
};
const PETAL_COUNT = 16;
const PETAL_SEED = 182;
const PETAL_COLORS = ['white', 'cloud', 'lamp-glow', 'cloth-red', 'white', 'cloth-red-light'];

// How far the petals have flown, how far gravity has pulled them down and
// how big each one is, for each frame.
const PETAL_FRAMES = [
  { reach: 4, fall: 0, size: 3 },
  { reach: 14, fall: 2, size: 3 },
  { reach: 21, fall: 6, size: 3 },
  { reach: 26, fall: 14, size: 2 },
];

// Petals are small ellipses; every other one is a little flatter.
function petalBurst({ reach, fall, size }) {
  const canvas = new PixelCanvas(PETAL_FRAME_SIZE, PETAL_FRAME_SIZE);
  for (let petal = 0; petal < PETAL_COUNT; petal++) {
    const spread = (petal + pixelNoise(petal, 0, PETAL_SEED)) / PETAL_COUNT;
    const angle = Math.PI * (1.08 + 0.84 * spread);
    const speed = 0.6 + 0.4 * pixelNoise(petal, 1, PETAL_SEED);
    const x = Math.round(PETAL_ORIGIN.x + Math.cos(angle) * reach * speed);
    const y = Math.round(PETAL_ORIGIN.y + Math.sin(angle) * reach * speed + fall * speed);
    const height = size === 3 && petal % 2 === 0 ? 2 : size;
    canvas.fillEllipse(x, y, size, height, PETAL_COLORS[petal % PETAL_COLORS.length]);
  }
  return canvas;
}

function petalSprites() {
  return numbered('events/wedding-petals/burst', PETAL_FRAMES.map(petalBurst));
}

const COUPLE_WIDTH = scalePx(16);
const GROOM_LEFT = scalePx(7);

function weddingCouple(pose) {
  const frameHeight = metrics.person.frameHeight;
  const canvas = new PixelCanvas(COUPLE_WIDTH, frameHeight);
  canvas.stamp(drawCalmPerson('bride', pose), 0, 0);
  canvas.stamp(drawCalmPerson('groom', pose), GROOM_LEFT, 0);
  return canvas;
}

function coupleSprites() {
  return [
    ...numbered('events/wedding-couple/walk', [weddingCouple('walk_01'), weddingCouple('walk_02')]),
    { id: 'events/wedding-couple/stand', canvas: weddingCouple('stand') },
  ];
}

export const eventsGroup = {
  name: 'events',
  draw() {
    return [...bellSprites(), ...petalSprites(), ...coupleSprites()];
  },
};
