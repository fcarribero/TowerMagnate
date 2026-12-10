import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { pixelNoise } from '../noise.mjs';
import { colorIndex } from '../palette.mjs';
import { scalePx } from '../scale.mjs';

const { tileWidth, floorHeight } = metrics;
const FLAME_HEIGHT = scalePx(16);
const BLAST_SIZE = scalePx(32);
const RUBBLE_HEIGHT = scalePx(12);

function numbered(id, canvases) {
  return canvases.map((canvas, index) => ({
    id: `${id}_${String(index + 1).padStart(2, '0')}`,
    canvas,
  }));
}

// Fire ---------------------------------------------------------------------

// Flame height in rows for each of the 8 columns of one old tile, per frame. The values are
// stretched to the 12 columns of a tile and 1.5 times as tall.
const flameFrames = [
  [6, 10, 13, 15, 12, 14, 9, 5],
  [8, 12, 15, 11, 14, 12, 7, 6],
  [5, 9, 12, 14, 15, 11, 10, 7],
  [7, 11, 14, 12, 13, 15, 8, 4],
];

// Smaller flames for the column the fire is about to reach.
const frontFrames = [
  [2, 4, 6, 5, 7, 4, 3, 1],
  [3, 5, 5, 7, 5, 6, 2, 2],
  [1, 3, 7, 6, 5, 5, 4, 2],
];

function stretchHeights(heights) {
  return Array.from({ length: tileWidth }, (_, x) => {
    const at = Math.min(Math.max(((x + 0.5) * heights.length) / tileWidth - 0.5, 0), heights.length - 1);
    const low = Math.floor(at);
    const high = Math.min(low + 1, heights.length - 1);
    const value = heights[low] + (heights[high] - heights[low]) * (at - low);
    return Math.max(1, Math.round(value * 1.5));
  });
}

// A flame is red at the tip, orange below it, yellow in the body and pale at the base.
function flameColor(rowsFromTop, rowsFromBottom) {
  if (rowsFromTop < 2) {
    return 'cloth-red';
  }
  if (rowsFromTop < 4) {
    return 'dusk';
  }
  return rowsFromBottom < 4 ? 'lamp-glow' : 'lamp';
}

function flames(heights, canvasHeight) {
  const canvas = new PixelCanvas(tileWidth, canvasHeight);
  stretchHeights(heights).forEach((height, x) => {
    const onEdge = x < 2 || x > tileWidth - 3;
    for (let row = 0; row < height; row++) {
      const color = flameColor(height - 1 - row, row);
      canvas.set(x, canvasHeight - 1 - row, onEdge && color === 'lamp' ? 'dusk' : color);
    }
  });
  return canvas;
}

function fireSprites() {
  return [
    ...numbered(
      'effects/fire/flame',
      flameFrames.map((heights) => flames(heights, FLAME_HEIGHT)),
    ),
    ...numbered(
      'effects/fire/front',
      frontFrames.map((heights) => flames(heights, FLAME_HEIGHT / 2)),
    ),
  ];
}

// Smoke --------------------------------------------------------------------

// Each puff rises, grows and fades from charcoal to gray. The last two have a hole in them.
const puffs = [
  { y: 12, radius: 3, color: 'charcoal', lit: 'slate', holes: [] },
  { y: 9, radius: 4, color: 'slate', lit: 'gray', holes: [] },
  { y: 7, radius: 5, color: 'slate', lit: 'gray', holes: [[7, 5, 2, 2]] },
  { y: 6, radius: 5, color: 'gray', lit: 'silver', holes: [[4, 4, 2, 2], [8, 7, 2, 3]] },
];

function smokePuff({ y, radius, color, lit, holes }) {
  const size = tileWidth + 3;
  const canvas = new PixelCanvas(tileWidth, size);
  const middle = tileWidth / 2;
  const side = Math.round(radius * 0.7);
  canvas.fillEllipse(middle - radius, y - radius, radius * 2, radius * 2, color);
  canvas.fillEllipse(middle - radius - side + 1, y - side + 1, side * 2, side * 2, color);
  canvas.fillEllipse(middle + radius - side - 1, y - side + 1, side * 2, side * 2, color);
  canvas.fillEllipse(middle - radius + 1, y - radius + 1, radius, radius - 1, lit);
  for (const [left, top, width, height] of holes) {
    canvas.fillEllipse(left, top, width, height, 'clear');
  }
  return canvas;
}

function smokeSprites() {
  return numbered('effects/smoke/puff', puffs.map(smokePuff));
}

// Bomb ---------------------------------------------------------------------

const blastStages = [
  { radius: 8, rings: ['dusk', 'lamp', 'lamp-glow'], debris: 0 },
  { radius: 15, rings: ['cloth-red', 'dusk', 'lamp-glow'], debris: 4 },
  { radius: 21, rings: ['cloth-red', 'dusk', 'lamp'], debris: 8 },
  { radius: 22, rings: ['charcoal', 'cloth-red', 'dusk'], debris: 10 },
  { radius: 22, rings: ['slate', 'charcoal', 'slate'], debris: 12 },
];

const BLAST_POINTS = 10;

// A burst is a star with rounded middle: points alternate between the full radius and 70 percent.
function burstPoints(center, radius, turn) {
  return Array.from({ length: BLAST_POINTS * 2 }, (_, index) => {
    const angle = turn + (index * Math.PI) / BLAST_POINTS;
    const reach = index % 2 === 0 ? radius : radius * 0.7;
    return [center + Math.cos(angle) * reach, center + Math.sin(angle) * reach];
  });
}

function blastFrame({ radius, rings, debris }, frame) {
  const canvas = new PixelCanvas(BLAST_SIZE, BLAST_SIZE);
  const center = BLAST_SIZE / 2;
  const [outer, middle, core] = rings;
  canvas.fillPolygon(burstPoints(center, radius, frame * 0.3), outer);
  const inner = Math.round(radius * 0.7);
  canvas.fillEllipse(center - inner, center - inner, inner * 2, inner * 2, middle);
  const heart = Math.round(radius * 0.35);
  canvas.fillEllipse(center - heart, center - heart, heart * 2, heart * 2, core);
  for (let piece = 0; piece < debris; piece++) {
    const angle = pixelNoise(piece, frame, 31) * 2 * Math.PI;
    const distance = Math.min(
      radius + 1 + Math.floor(pixelNoise(piece, frame, 32) * 4),
      center - 2,
    );
    const x = Math.round(center + Math.cos(angle) * distance);
    const y = Math.round(center + Math.sin(angle) * distance);
    canvas.fillRect(x, y, 2, 2, piece % 2 === 0 ? 'ink' : 'concrete');
  }
  return canvas;
}

// Heights of the pile in each column of a tile. Both piles start and end at the same height so
// a run of tiles joins up.
const RUBBLE_PROFILES = {
  5: [6, 8, 11, 14, 16, 18, 15, 12, 13, 10, 8, 6],
  17: [6, 9, 8, 12, 15, 14, 17, 18, 14, 11, 8, 6],
};

// A pile one tile wide that sits on the floor of a destroyed cell: a charcoal mound with
// rounded chunks of concrete on it and a bent bar. The two variants let the client alternate
// them along a ruined span.
function rubblePile(seed) {
  const canvas = new PixelCanvas(tileWidth, floorHeight);
  RUBBLE_PROFILES[seed].forEach((height, x) => {
    canvas.fillRect(x, floorHeight - height, 1, height, 'charcoal');
    canvas.set(x, floorHeight - height, 'ink');
  });
  for (let chunk = 0; chunk < 3; chunk++) {
    const left = 1 + Math.floor(pixelNoise(chunk, 0, seed) * (tileWidth - 6));
    const column = RUBBLE_PROFILES[seed][left + 2];
    const top = floorHeight - column + 1 + Math.floor(pixelNoise(chunk, 1, seed) * (column - 5));
    canvas.fillEllipse(left, top, 5, 4, 'concrete-dark');
    canvas.fillEllipse(left, top, 3, 2, 'concrete');
    canvas.fillRect(left + 3, top + 3, 2, 1, 'slate');
  }
  const barX = 1 + Math.floor(pixelNoise(seed, 1, 3) * (tileWidth - 4));
  canvas.fillRect(barX, floorHeight - RUBBLE_HEIGHT - 6, 2, 6, 'gray');
  canvas.fillRect(barX + 2, floorHeight - RUBBLE_HEIGHT - 6, 2, 2, 'gray');
  return canvas;
}

function bombSprites() {
  return [
    ...numbered(
      'effects/bomb/blast',
      blastStages.map((stage, frame) => blastFrame(stage, frame)),
    ),
    { id: 'effects/bomb/rubble_a', canvas: rubblePile(5) },
    { id: 'effects/bomb/rubble_b', canvas: rubblePile(17) },
  ];
}

// Cockroaches --------------------------------------------------------------

const ROACH_WIDTH = scalePx(8);
const ROACH_HEIGHT = scalePx(5);

// Each pose lists the x of its six legs in 2 rows under the body, and where the feelers point.
const roachPoses = [
  { legs: [2, 5, 8], feelers: [[10, 1], [11, 0]] },
  { legs: [3, 6, 9], feelers: [[10, 0], [11, 1]] },
  { legs: [1, 4, 7], feelers: [[10, 1], [11, 1]] },
];

function roach({ legs, feelers }) {
  const canvas = new PixelCanvas(ROACH_WIDTH, ROACH_HEIGHT);
  canvas.fillEllipse(1, 2, 9, 5, 'wood-dark');
  canvas.fillEllipse(2, 2, 5, 3, 'wood');
  canvas.fillEllipse(9, 3, 3, 3, 'wood-dark');
  canvas.fillRect(5, 3, 1, 2, 'wood-dark');
  for (const x of legs) {
    canvas.fillRect(x, 6, 1, 2, 'ink');
  }
  for (const [x, y] of feelers) {
    canvas.set(x, y, 'ink');
  }
  return canvas;
}

function roachSprites() {
  return numbered('effects/roach/crawl', roachPoses.map(roach));
}

// Helicopter ---------------------------------------------------------------

const HELICOPTER_FRAME = { width: scalePx(25), height: scalePx(13) };

// Faces left, like the old drawing: cockpit on the left and the tail boom on the right.
const rotorPoses = [
  { left: 6, width: 29, y: 2 },
  { left: 12, width: 17, y: 2 },
  { left: 3, width: 33, y: 2 },
];

function helicopterFrame({ left, width, y }) {
  const canvas = new PixelCanvas(HELICOPTER_FRAME.width, HELICOPTER_FRAME.height);
  // Tail boom, fin and tail rotor.
  canvas.fillRect(26, 8, 11, 3, 'cloth-red');
  canvas.fillPolygon(
    [
      [32, 8],
      [36, 2],
      [38, 2],
      [38, 8],
    ],
    'dusk',
  );
  canvas.fillRect(36, 4, 2, 5, 'slate');
  // Body, with the lower rows in the shade tone.
  canvas.fillEllipse(3, 6, 25, 11, 'cloth-red');
  for (let row = 14; row < 17; row++) {
    for (let x = 0; x < canvas.width; x++) {
      if (canvas.get(x, row) === colorIndex('cloth-red')) {
        canvas.set(x, row, 'cloth-red-dark');
      }
    }
  }
  canvas.fillRect(13, 12, 12, 2, 'dusk');
  // Cockpit glass with a glint.
  canvas.fillEllipse(4, 7, 11, 8, 'glass');
  canvas.fillRect(7, 9, 3, 2, 'white');
  // Skids and struts.
  canvas.fillRect(10, 16, 2, 2, 'slate');
  canvas.fillRect(20, 16, 2, 2, 'slate');
  canvas.fillRect(4, 18, 24, 2, 'silver');
  canvas.fillRect(2, 17, 2, 2, 'silver');
  // Mast and rotor blade.
  canvas.fillRect(18, y + 2, 2, 5, 'slate');
  canvas.fillRect(left, y, width, 2, 'silver');
  canvas.fillRect(left + 2, y + 2, width - 4, 1, 'slate');
  return canvas;
}

const WATER_SIZE = scalePx(16);

// The bucket empties in a stream that widens and splashes toward the bottom.
const waterStages = [
  { spread: 2, bottom: 12, splash: false },
  { spread: 5, bottom: 18, splash: false },
  { spread: 8, bottom: 24, splash: true },
];

function waterDrop({ spread, bottom, splash }) {
  const canvas = new PixelCanvas(WATER_SIZE, WATER_SIZE);
  const center = WATER_SIZE / 2;
  for (let y = 0; y < bottom; y++) {
    const half = Math.floor((spread * y) / WATER_SIZE) + 2;
    canvas.fillRect(center - half, y, half * 2, 1, 'sky-light');
    canvas.fillRect(center - half, y, 2, 1, 'sky');
    if (y % 9 < 4) {
      canvas.fillRect(center - 1, y, 2, 1, 'white');
    }
  }
  if (splash) {
    canvas.fillRoundRect(3, WATER_SIZE - 3, 18, 3, 1, 'sky-light');
    canvas.fillRoundRect(6, WATER_SIZE - 2, 12, 2, 1, 'sky');
    canvas.fillRect(1, WATER_SIZE - 6, 2, 2, 'white');
    canvas.fillRect(21, WATER_SIZE - 8, 2, 2, 'white');
  }
  return canvas;
}

function helicopterSprites() {
  return [
    ...numbered('effects/helicopter/fly', rotorPoses.map(helicopterFrame)),
    ...numbered('effects/helicopter/water', waterStages.map(waterDrop)),
  ];
}

// Santa sleigh -------------------------------------------------------------

const SLEIGH_FRAME = { width: scalePx(56), height: scalePx(22) };
const SLEIGH_WIDTH = scalePx(22);

// Sleigh and reindeer travel left, the way they cross the sky. The sleigh carries a sack and a
// gift; nobody is drawn in it. The two deer gallop out of step.
function drawSleigh(canvas, left, top) {
  canvas.fillRect(left + 1, top + 23, 31, 2, 'ink');
  canvas.fillRect(left, top + 20, 2, 4, 'ink');
  canvas.fillRect(left + 5, top + 19, 2, 4, 'wood-dark');
  canvas.fillRect(left + 25, top + 19, 2, 4, 'wood-dark');
  canvas.fillRect(left + 2, top + 17, 29, 3, 'wood-dark');
  canvas.fillRect(left + 3, top + 17, 27, 1, 'wood');
  canvas.fillRoundRect(left + 2, top + 6, 29, 12, 4, 'cloth-red');
  canvas.fillRect(left + 4, top + 13, 25, 2, 'cloth-red-dark');
  canvas.fillRect(left + 5, top + 8, 17, 1, 'cloth-red-light');
  canvas.fillRoundRect(left + 1, top + 5, 31, 3, 1, 'lamp');
  // The sack, tied at the top, and a wrapped gift beside it.
  canvas.fillEllipse(left + 13, top, 16, 7, 'wood');
  canvas.fillEllipse(left + 15, top + 1, 6, 3, 'wood-light');
  canvas.fillRect(left + 19, top, 4, 2, 'lamp');
  canvas.fillRect(left + 4, top + 1, 7, 5, 'leaf');
  canvas.fillRect(left + 4, top + 1, 7, 1, 'leaf-light');
  canvas.fillRect(left + 7, top + 1, 1, 5, 'white');
}

// The legs of one gallop pose: [x, lift] for each of the four legs.
const reindeerLegs = [
  [[3, 0], [6, 2], [12, 0], [15, 2]],
  [[4, 2], [7, 0], [11, 2], [14, 0]],
  [[2, 0], [5, 0], [10, 2], [13, 2]],
];

function drawReindeer(canvas, left, top, frame) {
  canvas.fillEllipse(left + 4, top + 5, 13, 7, 'wood');
  canvas.fillRect(left + 5, top + 10, 11, 2, 'wood-dark');
  canvas.fillEllipse(left, top + 2, 6, 5, 'wood');
  canvas.fillRect(left, top + 4, 2, 2, 'cloth-red');
  canvas.set(left + 3, top + 3, 'ink');
  canvas.fillRect(left + 3, top, 2, 3, 'wood-dark');
  canvas.fillRect(left + 1, top, 2, 1, 'wood-dark');
  canvas.fillRect(left + 15, top + 4, 2, 2, 'white');
  for (const [x, lift] of reindeerLegs[frame]) {
    canvas.fillRect(left + x, top + 11, 2, 4 - lift, 'wood-dark');
  }
}

function sleighFrame(frame) {
  const canvas = new PixelCanvas(SLEIGH_FRAME.width, SLEIGH_FRAME.height);
  const bob = frame === 1 ? 2 : 0;
  canvas.fillRect(17, 21 + bob, 36, 1, 'lamp');
  drawSleigh(canvas, SLEIGH_FRAME.width - SLEIGH_WIDTH, 8 - bob);
  drawReindeer(canvas, 18, 9 + bob, frame);
  drawReindeer(canvas, 0, 14 + bob, (frame + 1) % reindeerLegs.length);
  canvas.fillRect(SLEIGH_FRAME.width - 3, 3 + 2 * frame, 2, 2, 'lamp-glow');
  canvas.fillRect(SLEIGH_FRAME.width - 8, 6 - 2 * frame, 2, 2, 'white');
  return canvas;
}

function santaSprites() {
  return numbered(
    'effects/santa/sleigh',
    reindeerLegs.map((_, frame) => sleighFrame(frame)),
  );
}

// Treasure chest -----------------------------------------------------------

const CHEST_WIDTH = scalePx(14);
const CHEST_HEIGHT = scalePx(9);

// The sparkle moves across the lid so the chest glints.
const sparkles = [
  [4, 3],
  [10, 4],
  [15, 3],
];

function chestBody() {
  const canvas = new PixelCanvas(CHEST_WIDTH, CHEST_HEIGHT);
  canvas.fillRoundRect(0, 0, CHEST_WIDTH, CHEST_HEIGHT, 3, 'ink');
  canvas.fillRoundRect(1, 1, CHEST_WIDTH - 2, CHEST_HEIGHT - 2, 2, 'wood');
  canvas.fillRect(3, 2, CHEST_WIDTH - 6, 2, 'wood-light');
  canvas.fillRect(1, 6, CHEST_WIDTH - 2, 1, 'ink');
  canvas.fillRect(1, 10, CHEST_WIDTH - 2, 3, 'wood-dark');
  for (const x of [4, 15]) {
    canvas.fillRect(x, 1, 2, CHEST_HEIGHT - 2, 'gray');
  }
  canvas.fillRect(9, 5, 3, 4, 'lamp');
  canvas.set(10, 7, 'ink');
  return canvas;
}

function chestFrame([x, y], frame) {
  const canvas = chestBody();
  canvas.fillRect(x, y - 1, 2, 4, 'lamp-glow');
  canvas.fillRect(x - 1, y, 4, 2, 'lamp-glow');
  canvas.fillRect(x, y, 2, 2, 'white');
  if (frame === 1) {
    canvas.fillRect(9, 5, 2, 2, 'lamp-glow');
  }
  return canvas;
}

function treasureSprites() {
  return numbered('effects/treasure/chest', sparkles.map(chestFrame));
}

// Burnt overlay ------------------------------------------------------------

const SOOT_SEED = 61;
const SOOT_BLOCK = 2;

// One floor of loose soot over any sprite: dense under the ceiling, sparse lower down,
// with a little ash along the slab. The client lays it over rooms that are burning or just burned.
// Soot is laid in 2 x 2 blocks.
function burntOverlay() {
  const canvas = new PixelCanvas(tileWidth, floorHeight);
  const wallRows = floorHeight - metrics.slabHeight;
  for (let y = 0; y < wallRows; y += SOOT_BLOCK) {
    const density = 0.55 - 0.45 * (y / wallRows);
    for (let x = 0; x < tileWidth; x += SOOT_BLOCK) {
      const noise = pixelNoise(x / SOOT_BLOCK, y / SOOT_BLOCK, SOOT_SEED);
      if (noise < density * 0.6) {
        canvas.fillRect(x, y, SOOT_BLOCK, SOOT_BLOCK, 'ink');
      } else if (noise < density) {
        canvas.fillRect(x, y, SOOT_BLOCK, SOOT_BLOCK, 'charcoal');
      }
    }
  }
  for (let x = 0; x < tileWidth; x += SOOT_BLOCK) {
    if (pixelNoise(x / SOOT_BLOCK, wallRows, SOOT_SEED) < 0.5) {
      canvas.fillRect(x, wallRows - 2, SOOT_BLOCK, 2, 'slate');
    }
  }
  return canvas;
}

// No-access sticker ----------------------------------------------------------

const STICKER_SIZE = scalePx(24);

// A die-cut no-entry sticker: white border with a shaded lower right, ink ring, red disc with a
// light patch at the top left and a dark rim at the bottom right. The client sticks it on a unit
// that no route reaches.
function noAccessSticker() {
  const size = STICKER_SIZE;
  const canvas = new PixelCanvas(size, size);
  canvas.fillEllipse(0, 0, size, size, 'silver');
  canvas.fillEllipse(0, 0, size - 2, size - 2, 'white');
  canvas.fillEllipse(2, 2, size - 4, size - 4, 'ink');
  canvas.fillEllipse(4, 4, size - 8, size - 8, 'cloth-red-dark');
  canvas.fillEllipse(4, 4, size - 11, size - 11, 'cloth-red');
  canvas.fillEllipse(8, 7, 9, 4, 'cloth-red-light');
  // The bar: ink outline, white face, light shade underneath.
  canvas.fillRect(6, 12, 24, 12, 'ink');
  canvas.fillRect(8, 14, 20, 8, 'white');
  canvas.fillRect(8, 20, 20, 2, 'cloud');
  for (const [x, y] of [
    [6, 12],
    [28, 12],
    [6, 22],
    [28, 22],
  ]) {
    canvas.fillRect(x, y, 2, 2, 'cloth-red');
  }
  return canvas;
}

// Garbage pile ---------------------------------------------------------------

export const GARBAGE_PILE_MAX = 10;
const PILE_WIDTH = scalePx(26);
const PILE_HEIGHT = scalePx(20);
const BAG_WIDTH = scalePx(7);
const BAG_HEIGHT = scalePx(6);
const BAG_ROW_STEP = scalePx(4);

// Left edge and row of each bag, in the order the pile fills: the bottom row from the middle
// out, then three bags on top of it, two, and one on the peak.
const PILE_SLOTS = [
  [9, 0],
  [18, 0],
  [0, 0],
  [27, 0],
  [14, 1],
  [5, 1],
  [23, 1],
  [9, 2],
  [18, 2],
  [14, 3],
];

// One black bag: a tied neck, a rounded body with a gray shine and a lighter rim on top so
// it separates from the bag below. Each bag moves the neck and the shine a little.
function drawBag(canvas, left, bottom, index) {
  const top = bottom - BAG_HEIGHT;
  const neck = left + 3 + (index % 3) * 2;
  canvas.fillEllipse(left, top + 2, BAG_WIDTH, 7, 'charcoal');
  canvas.fillEllipse(left + 1, top + 4, BAG_WIDTH - 1, 5, 'ink');
  canvas.fillRect(neck, top, 2, 3, 'ink');
  canvas.fillRect(neck, top, 2, 1, 'charcoal');
  canvas.fillEllipse(left + 3 + (index % 3), top + 4, 3, 2, 'slate');
}

function garbagePile(bags) {
  const canvas = new PixelCanvas(PILE_WIDTH, PILE_HEIGHT);
  PILE_SLOTS.slice(0, bags).forEach(([left, row], index) => {
    drawBag(canvas, left, PILE_HEIGHT - row * BAG_ROW_STEP, index);
  });
  return canvas;
}

function garbageSprites() {
  return Array.from({ length: GARBAGE_PILE_MAX }, (_, index) => ({
    id: `effects/garbage/pile_${index + 1}`,
    canvas: garbagePile(index + 1),
  }));
}

// Availability tape ------------------------------------------------------------

// The lettering is 141 px long, so the tape is longer than that with room for the torn ends.
const TAPE_WIDTH = scalePx(120);
const TAPE_HEIGHT = scalePx(64);
const TAPE_LENGTH = scalePx(112);
const TAPE_THICKNESS = scalePx(26);
const TAPE_ANGLE = (-18 * Math.PI) / 180;
const GLYPH_SCALE = 3;

// 5 x 7 capital letters, enough for SE RENTA and SE VENDE.
const GLYPHS = {
  S: ['.####', '#....', '#....', '.###.', '....#', '....#', '####.'],
  E: ['#####', '#....', '#....', '####.', '#....', '#....', '#####'],
  R: ['####.', '#...#', '#...#', '####.', '#.#..', '#..#.', '#...#'],
  N: ['#...#', '##..#', '#.#.#', '#.#.#', '#..##', '#...#', '#...#'],
  T: ['#####', '..#..', '..#..', '..#..', '..#..', '..#..', '..#..'],
  A: ['.###.', '#...#', '#...#', '#####', '#...#', '#...#', '#...#'],
  V: ['#...#', '#...#', '#...#', '#...#', '.#.#.', '.#.#.', '..#..'],
  D: ['####.', '#...#', '#...#', '#...#', '#...#', '#...#', '####.'],
};

// Lays the text out as rows of on/off pixels at GLYPH_SCALE canvas pixels per font pixel.
function textBitmap(text) {
  const width = text.length * 6 * GLYPH_SCALE - GLYPH_SCALE;
  const rows = Array.from({ length: 7 * GLYPH_SCALE }, () => Array(width).fill(false));
  [...text].forEach((letter, index) => {
    const glyph = GLYPHS[letter];
    if (!glyph) {
      return;
    }
    glyph.forEach((line, gy) => {
      [...line].forEach((cell, gx) => {
        if (cell !== '#') {
          return;
        }
        for (let dy = 0; dy < GLYPH_SCALE; dy++) {
          for (let dx = 0; dx < GLYPH_SCALE; dx++) {
            rows[gy * GLYPH_SCALE + dy][(index * 6 + gx) * GLYPH_SCALE + dx] = true;
          }
        }
      });
    });
  });
  return rows;
}

// A strip of red adhesive tape stuck on at a slant, with torn ends, a light top edge,
// a shaded lower edge and white lettering. It is drawn at twice the pixel density of
// the units and shown at half size, so the lettering stays readable.
function availabilityTape(text) {
  const canvas = new PixelCanvas(TAPE_WIDTH, TAPE_HEIGHT);
  const bitmap = textBitmap(text);
  const textWidth = bitmap[0].length;
  const textHeight = bitmap.length;
  const cos = Math.cos(TAPE_ANGLE);
  const sin = Math.sin(TAPE_ANGLE);
  const cx = (TAPE_WIDTH - 1) / 2;
  const cy = (TAPE_HEIGHT - 1) / 2;
  for (let y = 0; y < TAPE_HEIGHT; y++) {
    for (let x = 0; x < TAPE_WIDTH; x++) {
      // Position along the tape (u) and across it (v).
      const u = (x - cx) * cos + (y - cy) * sin;
      const v = -(x - cx) * sin + (y - cy) * cos;
      const tear = Math.floor(Math.abs(v) / 3) % 2 === 0 ? 0 : 3;
      if (Math.abs(u) > TAPE_LENGTH / 2 - tear || Math.abs(v) > TAPE_THICKNESS / 2) {
        continue;
      }
      const edge = TAPE_THICKNESS / 2 - Math.abs(v);
      let color = 'cloth-red';
      if (edge < 2) {
        color = 'ink';
      } else if (edge < 4.5 && v < 0) {
        color = 'cloth-red-light';
      } else if (edge < 5 && v > 0) {
        color = 'cloth-red-dark';
      }
      const tx = Math.round(u + textWidth / 2);
      const ty = Math.round(v + textHeight / 2);
      if (edge >= 5 && bitmap[ty]?.[tx]) {
        color = 'white';
      }
      canvas.set(x, y, color);
    }
  }
  return canvas;
}

export const effectsGroup = {
  name: 'effects',
  draw() {
    return [
      ...fireSprites(),
      ...smokeSprites(),
      ...bombSprites(),
      ...roachSprites(),
      ...helicopterSprites(),
      ...santaSprites(),
      ...treasureSprites(),
      { id: 'effects/burnt/overlay', canvas: burntOverlay() },
      { id: 'effects/no-access/sticker', canvas: noAccessSticker() },
      { id: 'effects/for-rent/sticker', canvas: availabilityTape('SE RENTA') },
      { id: 'effects/for-sale/sticker', canvas: availabilityTape('SE VENDE') },
      ...garbageSprites(),
    ];
  },
};
