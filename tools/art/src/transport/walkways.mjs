import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { scalePx } from '../scale.mjs';

// Escalators are 8 tiles wide and rise one floor. The canvas covers both levels, so the
// sprite is drawn at its real size, never stretched. The flight is a 1:1 diagonal like the
// stairs, over the central 4 tiles. Two tiles of flat deck on each side are the landings:
// the left one at the floor of the lower level, the right one at the floor of the level above.
export const WALKWAY_WIDTH = 8 * metrics.tileWidth;
export const WALKWAY_HEIGHT = 2 * metrics.floorHeight;
export const ESCALATOR_FRAMES = 4;

export const ESCALATOR_FLOOR_ROW = WALKWAY_HEIGHT - metrics.slabHeight - 1;
const FLOOR_ROW = ESCALATOR_FLOOR_ROW;
export const ESCALATOR_LANDING = 2 * metrics.tileWidth;
export const ESCALATOR_RISE = metrics.floorHeight;
const FIRST_STEP_X = ESCALATOR_LANDING;
const LAST_RISING_X = ESCALATOR_LANDING + ESCALATOR_RISE - 1;

function newWalkwayCanvas() {
  return new PixelCanvas(WALKWAY_WIDTH, WALKWAY_HEIGHT);
}

// The deck line: flat on the left landing, one pixel up for every pixel to the right over the
// flight, flat again on the right landing one floor higher.
export function escalatorDeckRow(x) {
  const climbed = Math.max(0, Math.min(ESCALATOR_RISE, x - FIRST_STEP_X));
  return FLOOR_ROW - climbed;
}
const slopeRow = escalatorDeckRow;

// Stairs: a 48x48 box, one level tall and 4 tiles wide, on a canvas with spare
// columns at each side because the steps stick out of the box on the left.
//
// A straight light gray beam climbs one pixel for every pixel along, from the floor
// of the lower level (bottom left) up to the floor of the level above (top right).
// A wooden handrail bar runs above it to the very top, with no posts. Each of the 8 steps is a
// darker gray horizontal tread, 6 pixels wide and 2 thick, one every 6 pixels along and 6 up.
// The first step is on the bottom row. No riser.
export const STAIRS_SIZE = scalePx(32);
export const STAIRS_MARGIN = scalePx(8);
// Spare rows above the box, for the handrail that rises past the top step.
export const STAIRS_TOP_MARGIN = scalePx(8);
const STAIRS_WIDTH = STAIRS_SIZE + 2 * STAIRS_MARGIN;
const STAIRS_HEIGHT = STAIRS_SIZE + STAIRS_TOP_MARGIN;
const STEP_LENGTH = scalePx(4);
const STEP_RISE = scalePx(4);
const STEP_THICKNESS = 2;
const STEP_COUNT = STAIRS_SIZE / STEP_RISE;
// The steps sit 6 pixels left of where the beam would put them.
const STEPS_SHIFT = -scalePx(4);
const BEAM_THICKNESS = scalePx(5);
const BEAM_COLOR = 'silver';
const BEAM_SHADE = 'gray';
const STEP_COLOR = 'slate';
// The handrail is just the bar, parallel to the beam and this many rows above it.
const RAIL_HEIGHT = scalePx(6);

// Column x of the box has its beam top at row 43 - x, and the beam goes 8 rows down. The
// lowest row of the beam is a darker shade, so it reads as a thick plank.
function drawBeam(stairs) {
  for (let x = 0; x < STAIRS_SIZE; x++) {
    const top = STAIRS_SIZE - scalePx(3) - x;
    for (let row = Math.max(0, top); row < Math.min(STAIRS_SIZE, top + BEAM_THICKNESS); row++) {
      const lowest = row >= top + BEAM_THICKNESS - 2;
      stairs.set(STAIRS_MARGIN + x, STAIRS_TOP_MARGIN + row, lowest ? BEAM_SHADE : BEAM_COLOR);
    }
  }
}

function drawSteps(stairs) {
  for (let step = 0; step < STEP_COUNT; step++) {
    const left = STAIRS_MARGIN + step * STEP_LENGTH + STEPS_SHIFT;
    const row = STAIRS_HEIGHT - STEP_THICKNESS - step * STEP_RISE;
    stairs.fillRect(left, row, STEP_LENGTH, STEP_THICKNESS, STEP_COLOR);
  }
}

// The bar runs from above the first step to the end of the beam, past the top of the box.
// It is 3 rows: a light top, then two of the wood tone.
function drawHandrail(stairs) {
  for (let x = STEPS_SHIFT; x < STAIRS_SIZE; x++) {
    const bar = STAIRS_HEIGHT - scalePx(3) - x - RAIL_HEIGHT;
    if (bar >= 0) {
      stairs.set(STAIRS_MARGIN + x, bar, 'wood-light');
      stairs.set(STAIRS_MARGIN + x, bar + 1, 'wood');
      stairs.set(STAIRS_MARGIN + x, bar + 2, 'wood');
    }
  }
}

export function drawStairs() {
  const stairs = new PixelCanvas(STAIRS_WIDTH, STAIRS_HEIGHT);
  drawBeam(stairs);
  drawSteps(stairs);
  drawHandrail(stairs);
  return stairs;
}

const TRUSS_DEPTH = scalePx(6);
const GLASS_HEIGHT = scalePx(6);
const STEP_EVERY = scalePx(8);
const POST_WIDTH = 2;

// The truss is a slate body under the deck with a silver top edge, a gray line under it
// and a charcoal underside.
function drawTruss(escalator) {
  for (let x = 0; x < escalator.width; x++) {
    const deck = slopeRow(x);
    const bottom = Math.min(FLOOR_ROW, deck + TRUSS_DEPTH);
    escalator.vline(x, deck, bottom - deck + 1, 'slate');
    escalator.set(x, deck, 'silver');
    escalator.set(x, deck + 1, 'silver');
    escalator.set(x, deck + 2, 'gray');
    if (bottom > deck + 3) {
      escalator.set(x, bottom, 'charcoal');
      escalator.set(x, bottom - 1, 'charcoal');
    }
  }
}

// Step edges move up the slope three pixels per frame, so four frames loop.
function drawMovingSteps(escalator, frame) {
  const shift = frame * (STEP_EVERY / ESCALATOR_FRAMES);
  for (let x = FIRST_STEP_X; x <= LAST_RISING_X; x++) {
    const along = (x - FIRST_STEP_X - shift + STEP_EVERY) % STEP_EVERY;
    if (along < 2) {
      const deck = slopeRow(x);
      escalator.fillRect(x, deck - 2, 1, 2, 'gray');
      escalator.fillRect(x, deck, 1, 2, 'ink');
    }
  }
}

// Glass panels with a wooden handrail on top, like the stairs, along the landings and the flight.
function drawBalustrade(escalator) {
  const postLeft = 2;
  const postRight = escalator.width - 2 - POST_WIDTH;
  for (let x = postLeft + POST_WIDTH; x < postRight; x++) {
    const deck = slopeRow(x);
    const glassTop = deck - GLASS_HEIGHT - 1;
    escalator.vline(x, glassTop, GLASS_HEIGHT, 'glass');
    escalator.set(x, glassTop - 3, 'wood-light');
    escalator.set(x, glassTop - 2, 'wood');
    escalator.set(x, glassTop - 1, 'wood');
  }
  for (let x = FIRST_STEP_X + 9; x <= LAST_RISING_X; x += scalePx(16)) {
    const glassTop = slopeRow(x) - GLASS_HEIGHT - 1;
    escalator.fillRect(x, glassTop + 3, 2, 2, 'white');
    escalator.fillRect(x + 2, glassTop + 1, 2, 2, 'white');
  }
  const leftTop = slopeRow(postLeft) - GLASS_HEIGHT - 5;
  escalator.fillRect(postLeft, leftTop, POST_WIDTH, FLOOR_ROW - leftTop, 'ink');
  escalator.fillRect(postLeft, leftTop, POST_WIDTH, 1, 'charcoal');
  const rightDeck = slopeRow(postRight);
  const rightTop = rightDeck - GLASS_HEIGHT - 5;
  escalator.fillRect(postRight, rightTop, POST_WIDTH, GLASS_HEIGHT + 5 + 2, 'ink');
  escalator.fillRect(postRight, rightTop, POST_WIDTH, 1, 'charcoal');
  escalator.fillRect(0, FLOOR_ROW - 1, 9, 2, 'gray');
}

// One frame of an escalator going up to the right, on a slate truss with a glass balustrade.
export function drawEscalator(frame) {
  const escalator = newWalkwayCanvas();
  drawTruss(escalator);
  drawBalustrade(escalator);
  drawMovingSteps(escalator, frame);
  return escalator;
}
