import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { pixelNoise } from '../noise.mjs';
import { scalePx } from '../scale.mjs';

const BAND_WIDTH = scalePx(64);
// The pattern of a band repeats every 12 px sideways, one tile.
const BAND_PERIOD = scalePx(8);
const FADE_LAYER_ROWS = 3;
const FADE_LAYERS = 4;
const SCATTER_CELL = BAND_PERIOD;
const BACKDROP_WIDTH = scalePx(128);
const SKYLINE_HEIGHT = scalePx(48);
const HILLS_HEIGHT = scalePx(16);

// The top band meets the color below it in 4 layers of 3 rows. Each layer covers more of the
// row with hard-edged blocks and the last one is solid, so the band ends without a seam. The
// middle band covers many floors in a row, so it mixes its two colors evenly instead and
// repeats without a seam in both directions. Dusk is shared by sunrise and sunset.
const bands = {
  day: {
    top: ['sky-deep', 'sky'],
    middle: ['sky', 'sky-light'],
    horizon: ['sky-light', 'sky-light'],
  },
  dusk: {
    top: ['night', 'sky-deep'],
    middle: ['sky-deep', 'dusk'],
    horizon: ['dusk', 'dusk'],
  },
  night: {
    top: ['night-deep', 'night'],
    middle: ['night', 'night'],
    horizon: ['night', 'night'],
  },
};

const starredBands = new Set(['night/top', 'night/middle']);
const FADE_ROWS = FADE_LAYER_ROWS * FADE_LAYERS;

function skyBand(color, nextColor) {
  const height = metrics.floorHeight;
  const tile = new PixelCanvas(BAND_WIDTH, height);
  tile.fillRect(0, 0, BAND_WIDTH, height, color);
  for (let layer = 0; layer < FADE_LAYERS; layer++) {
    const top = height - FADE_ROWS + layer * FADE_LAYER_ROWS;
    const covered = ((layer + 1) * BAND_PERIOD) / FADE_LAYERS;
    for (let x = 0; x < BAND_WIDTH; x++) {
      if (x % BAND_PERIOD < covered) {
        tile.fillRect(x, top, 1, FADE_LAYER_ROWS, nextColor);
      }
    }
  }
  return tile;
}

// One 3 x 3 fleck per 12 x 12 cell, shifted half a cell on every other row of
// cells, so the pattern stays even and wraps cleanly on all four edges.
function scatterBand(color, fleckColor) {
  const height = metrics.floorHeight;
  const tile = new PixelCanvas(BAND_WIDTH, height);
  tile.fillRect(0, 0, BAND_WIDTH, height, color);
  if (fleckColor === color) {
    return tile;
  }
  for (let cellY = 0; cellY < height; cellY += SCATTER_CELL) {
    const shift = (cellY / SCATTER_CELL) % 2 === 0 ? 0 : SCATTER_CELL / 2;
    for (let cellX = 0; cellX < BAND_WIDTH; cellX += SCATTER_CELL) {
      tile.fillRect(cellX + shift, cellY + 3, 3, 3, fleckColor);
    }
  }
  return tile;
}

// Stars are 2 x 2 squares on a 2 px grid: a few warm ones and more pale ones.
function addStars(tile, seed, starlessBottomRows) {
  for (let y = 0; y < tile.height - starlessBottomRows; y += 2) {
    for (let x = 0; x < tile.width; x += 2) {
      const chance = pixelNoise(x / 2, y / 2, seed);
      if (chance < 0.003) {
        tile.fillRect(x, y, 2, 2, 'lamp-glow');
      } else if (chance < 0.012) {
        tile.fillRect(x, y, 2, 2, 'cloud');
      }
    }
  }
}

function bandSprites() {
  const sprites = [];
  for (const [time, timeBands] of Object.entries(bands)) {
    for (const [band, [color, nextColor]] of Object.entries(timeBands)) {
      const id = `${time}/${band}`;
      const isRepeatedBand = band === 'middle';
      const tile = isRepeatedBand ? scatterBand(color, nextColor) : skyBand(color, nextColor);
      if (starredBands.has(id)) {
        addStars(tile, sprites.length, isRepeatedBand ? 0 : FADE_ROWS);
      }
      sprites.push({ id: `sky/${id}`, canvas: tile });
    }
  }
  return sprites;
}

const skylineLooks = {
  day: { body: 'sky', shade: 'sky-deep', window: 'sky-light', windowChance: 0.2 },
  dusk: { body: 'night', shade: 'night-deep', window: 'lamp', windowChance: 0.15 },
  night: { body: 'night-deep', shade: 'ink', window: 'lamp', windowChance: 0.3 },
};

// Building outlines across the backdrop, the same for every time of day.
function skylineBuildings() {
  const buildings = [];
  let left = 0;
  let index = 0;
  while (left < BACKDROP_WIDTH) {
    const width = 9 + Math.floor(pixelNoise(index, 0, 41) * 15);
    const height = 21 + Math.floor(pixelNoise(index, 1, 41) * 45);
    const hasSetback = width >= 15 && pixelNoise(index, 2, 41) < 0.5;
    const hasAntenna = height >= 54;
    buildings.push({ left, width, height, hasSetback, hasAntenna });
    left += width + Math.floor(pixelNoise(index, 3, 41) * 4);
    index++;
  }
  return buildings;
}

// The backdrop repeats sideways, so pixels past the right edge wrap to the left.
function setWrapped(canvas, x, y, color) {
  canvas.set(x % canvas.width, y, color);
}

function drawBuilding(canvas, building, look) {
  const { left, width, height, hasSetback, hasAntenna } = building;
  const bottom = canvas.height;
  const top = bottom - height;
  for (let y = top; y < bottom; y++) {
    const inset = hasSetback && y < top + 6 ? 3 : 0;
    for (let x = left + inset; x < left + width - inset; x++) {
      const isRightEdge = x >= left + width - inset - 2;
      setWrapped(canvas, x, y, isRightEdge ? look.shade : look.body);
    }
  }
  for (let y = top + 9; y < bottom - 3; y += 6) {
    for (let x = left + 3; x < left + width - 5; x += 4) {
      if (pixelNoise(x, y, 42) < look.windowChance) {
        for (let dy = 0; dy < 3; dy++) {
          setWrapped(canvas, x, y + dy, look.window);
          setWrapped(canvas, x + 1, y + dy, look.window);
        }
      }
    }
  }
  if (hasAntenna) {
    const x = left + Math.floor(width / 2);
    for (let y = top - 6; y < top; y++) {
      setWrapped(canvas, x, y, look.shade);
      setWrapped(canvas, x + 1, y, look.shade);
    }
  }
}

function skyline(look) {
  const canvas = new PixelCanvas(BACKDROP_WIDTH, SKYLINE_HEIGHT);
  for (const building of skylineBuildings()) {
    drawBuilding(canvas, building, look);
  }
  return canvas;
}

const hillColors = { day: 'glass', dusk: 'night', night: 'night' };

function hills(color) {
  const canvas = new PixelCanvas(BACKDROP_WIDTH, HILLS_HEIGHT);
  for (let x = 0; x < BACKDROP_WIDTH; x++) {
    const turn = (2 * Math.PI * x) / BACKDROP_WIDTH;
    const height = Math.round(12 + 6 * Math.sin(2 * turn) + 3 * Math.sin(5 * turn + 1));
    canvas.vline(x, HILLS_HEIGHT - height, height, color);
  }
  return canvas;
}

// Each cloud is round blobs, a flat shaded underside and light patches at the upper left.
// Blobs are [left, top, width, height]; patches are lit tops of the blobs.
const cloudShapes = {
  'cloud-a': {
    size: [36, 12],
    blobs: [
      [0, 6, 14, 6],
      [5, 3, 14, 9],
      [14, 0, 12, 12],
      [22, 4, 14, 8],
    ],
    patches: [
      [7, 4, 6, 3],
      [16, 1, 6, 3],
      [24, 5, 6, 2],
    ],
  },
  'cloud-b': {
    size: [24, 9],
    blobs: [
      [0, 4, 10, 5],
      [5, 1, 10, 8],
      [13, 3, 11, 6],
    ],
    patches: [
      [6, 2, 5, 3],
      [14, 4, 5, 2],
    ],
  },
};

const cloudLooks = {
  day: { W: 'white', C: 'cloud', S: 'silver' },
  dusk: { W: 'lamp-glow', C: 'dusk', S: 'wood' },
  night: { W: 'gray', C: 'slate', S: 'night' },
};

function cloud({ size, blobs, patches }, legend) {
  const canvas = new PixelCanvas(size[0], size[1]);
  for (const [left, top, width, height] of blobs) {
    canvas.fillEllipse(left, top, width, height, legend.C);
  }
  // The underside is flat: the last 2 rows of the shape take the shade.
  for (let y = size[1] - 2; y < size[1]; y++) {
    for (let x = 0; x < size[0]; x++) {
      if (canvas.get(x, y) !== 0) {
        canvas.set(x, y, legend.S);
      }
    }
  }
  for (const [left, top, width, height] of patches) {
    canvas.fillEllipse(left, top, width, height, legend.W);
  }
  return canvas;
}

function sun() {
  const canvas = new PixelCanvas(18, 18);
  canvas.fillEllipse(0, 0, 18, 18, 'lamp');
  canvas.fillEllipse(0, 0, 15, 15, 'lamp-glow');
  return canvas;
}

function moon() {
  const canvas = new PixelCanvas(15, 15);
  canvas.fillEllipse(0, 0, 15, 15, 'silver');
  canvas.fillEllipse(0, 0, 13, 13, 'white');
  canvas.fillEllipse(3, 3, 3, 3, 'cloud');
  canvas.fillEllipse(7, 7, 4, 3, 'cloud');
  canvas.fillEllipse(3, 9, 3, 2, 'cloud');
  return canvas;
}

function backdropSprites() {
  const sprites = [];
  for (const time of Object.keys(skylineLooks)) {
    sprites.push({ id: `sky/skyline/${time}`, canvas: skyline(skylineLooks[time]) });
    sprites.push({ id: `sky/hills/${time}`, canvas: hills(hillColors[time]) });
    for (const [subject, shape] of Object.entries(cloudShapes)) {
      sprites.push({ id: `sky/${subject}/${time}`, canvas: cloud(shape, cloudLooks[time]) });
    }
  }
  sprites.push({ id: 'sky/sun/day', canvas: sun() });
  sprites.push({ id: 'sky/moon/night', canvas: moon() });
  return sprites;
}

export const skyGroup = {
  name: 'sky',
  draw() {
    return [...bandSprites(), ...backdropSprites()];
  },
};
