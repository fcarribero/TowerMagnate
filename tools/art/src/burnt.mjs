import { metrics } from './metrics.mjs';
import { pixelNoise } from './noise.mjs';
import { colors } from './palette.mjs';
import { scalePx } from './scale.mjs';

// A burnt slab steps down its own ramp; any other slab color turns charcoal.
const SLAB_STEP_DOWN = {
  'concrete-light': 'concrete-dark',
  concrete: 'concrete-dark',
  'concrete-dark': 'charcoal',
};
const SOOT_SEED = 7;
const EMBER_CHANCE = 0.03;
const CEILING_SOOT = 0.3;
const WALL_SOOT = 0.08;
const RUBBLE_ROWS = scalePx(3);
// Soot and rubble are laid in 2 x 2 blocks so they read as patches at 12 px per tile.
const BLOCK = 2;

function isInkFrame(canvas, x, y) {
  return x === 0 || x === canvas.width - 1 || y === 0;
}

function isSlabRow(canvas, y) {
  return y % metrics.floorHeight >= metrics.floorHeight - metrics.slabHeight;
}

function breakWindow(canvas, { left, top, width, height }) {
  canvas.fillRect(left - 2, top - 2, width + 4, height + 4, 'charcoal');
  canvas.fillRect(left, top, width, height, 0);
  canvas.fillRect(left - 2, top - 2, 2, 2, 'ink');
  canvas.fillRect(left + width, top + height, 2, 2, 'ink');
  for (let x = left; x < left + width; x += 4) {
    canvas.fillRect(x, top, 2, 2, 'slate');
    canvas.fillRect(x + 2, top + 2, 2, 2, 'slate');
  }
}

// Smoke gathers under the ceiling, so soot is densest on the top rows of a floor.
function sootChance(y) {
  const rowInFloor = y % metrics.floorHeight;
  const height = metrics.floorHeight - metrics.slabHeight;
  return CEILING_SOOT - (CEILING_SOOT - WALL_SOOT) * Math.min(rowInFloor / height, 1);
}

function blockNoise(x, y, seed) {
  return pixelNoise(Math.floor(x / BLOCK), Math.floor(y / BLOCK), seed);
}

function scatterRubble(canvas, y) {
  for (let x = 1; x < canvas.width - 1; x++) {
    const noise = blockNoise(x, y, SOOT_SEED);
    if (noise < 0.3) {
      canvas.set(x, y, 'ink');
    } else if (noise < 0.45) {
      canvas.set(x, y, 'slate');
    }
  }
}

function slabStep(daySprite, x, y) {
  return SLAB_STEP_DOWN[colors[daySprite.get(x, y)].id] ?? 'charcoal';
}

// Generic burnt look for any unit sprite: the ink frame and slabs stay, every
// other pixel becomes charcoal with soot, floors are covered in rubble and a few
// embers glow. Furniture is gone, so the drawn props are not kept.
export function toBurnt(daySprite, { windows = [] } = {}) {
  const burnt = daySprite.clone();
  for (let y = 0; y < burnt.height; y++) {
    for (let x = 0; x < burnt.width; x++) {
      if (burnt.get(x, y) === 0 || isInkFrame(burnt, x, y)) {
        continue;
      }
      if (isSlabRow(burnt, y)) {
        burnt.set(x, y, slabStep(daySprite, x, y));
        continue;
      }
      const soot = blockNoise(x, y, SOOT_SEED);
      burnt.set(x, y, soot < sootChance(y) ? 'ink' : 'charcoal');
    }
  }

  const floors = burnt.height / metrics.floorHeight;
  for (let level = 0; level < floors; level++) {
    const floorRow = (level + 1) * metrics.floorHeight - metrics.slabHeight - 1;
    for (let row = 0; row < RUBBLE_ROWS; row++) {
      scatterRubble(burnt, floorRow - row);
    }
    for (let x = 1; x < burnt.width - 2; x += BLOCK) {
      if (pixelNoise(x, floorRow, SOOT_SEED + 1) < EMBER_CHANCE * BLOCK) {
        burnt.fillRect(x, floorRow - 2, BLOCK, 1, 'dusk');
        burnt.fillRect(x, floorRow - 1, BLOCK, 2, 'lamp');
      }
    }
  }
  windows.forEach((window) => breakWindow(burnt, window));
  return burnt;
}
