import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { toNight } from '../night.mjs';
import { scalePx } from '../scale.mjs';
import { drawEscalator, drawStairs, ESCALATOR_FRAMES } from '../transport/walkways.mjs';

const { tileWidth, floorHeight, elevatorCar } = metrics;
const SHAFT_TILES = { standard: 4, service: 4, express: 6 };
const WALL_WIDTH = scalePx(2);
const RAIL_WIDTH = scalePx(2);
const CABLE_WIDTH = 2;
const BEAM_ROW = floorHeight - metrics.slabHeight;
const TOP_CAP_HEIGHT = floorHeight;
const BOTTOM_CAP_HEIGHT = floorHeight;
const SHEAVE_SIZE = scalePx(6);
const SHEAVE_TOP = scalePx(10);
const PIT_SHEAVE_TOP = scalePx(11);

// Each elevator type has its own ramp for the car frame and its own pattern on
// the beam that crosses the shaft at every slab.
const STYLES = {
  standard: {
    frame: { light: 'silver', base: 'gray', dark: 'slate' },
    backWall: 'cloud',
    beam: ['slate'],
  },
  service: {
    frame: { light: 'concrete-light', base: 'concrete', dark: 'concrete-dark' },
    backWall: 'concrete-light',
    beam: ['lamp', 'lamp', 'lamp', 'ink', 'ink', 'ink'],
  },
  express: {
    frame: { light: 'wood-light', base: 'wood', dark: 'wood-dark' },
    backWall: 'wood-light',
    beam: ['cloth-blue', 'cloth-blue', 'cloth-blue', 'cloth-blue', 'silver', 'silver'],
  },
};

function shaftWidth(type) {
  return SHAFT_TILES[type] * tileWidth;
}

// Left edge of each of the two cables, symmetric around the middle of the shaft.
function cableColumns(width) {
  return [width / 2 - 5, width / 2 + 3];
}

function drawShaftWalls(tile) {
  const right = tile.width - WALL_WIDTH;
  tile.vline(0, 0, tile.height, 'gray');
  tile.fillRect(1, 0, WALL_WIDTH - 1, tile.height, 'slate');
  tile.fillRect(right, 0, 1, tile.height, 'slate');
  tile.fillRect(right + 1, 0, WALL_WIDTH - 1, tile.height, 'charcoal');
}

// A guide rail is 3 columns: 2 of the lit tone and 1 of shade, with a bracket every 12 rows.
function drawGuideRails(tile, top, height) {
  const leftRail = WALL_WIDTH;
  const rightRail = tile.width - WALL_WIDTH - RAIL_WIDTH;
  for (const x of [leftRail, rightRail]) {
    tile.fillRect(x, top, RAIL_WIDTH - 1, height, 'gray');
    tile.vline(x + RAIL_WIDTH - 1, top, height, 'slate');
    for (let y = top + 4; y < top + height; y += 12) {
      tile.fillRect(x, y, RAIL_WIDTH, 2, 'silver');
    }
  }
}

function drawCables(tile, top, height) {
  for (const x of cableColumns(tile.width)) {
    tile.fillRect(x, top, CABLE_WIDTH - 1, height, 'gray');
    tile.vline(x + 1, top, height, 'slate');
  }
}

function drawBeam(tile, type) {
  const pattern = STYLES[type].beam;
  for (let x = WALL_WIDTH; x < tile.width - WALL_WIDTH; x++) {
    const color = pattern[(x - WALL_WIDTH) % pattern.length];
    tile.set(x, BEAM_ROW, color);
    tile.set(x, BEAM_ROW + 1, color);
  }
  tile.fillRect(WALL_WIDTH, BEAM_ROW + 2, tile.width - 2 * WALL_WIDTH, 2, 'ink');
}

const BRICK_HEIGHT = scalePx(4);
const BRICK_LENGTH = scalePx(8);

// Brick wall behind the shaft on a level with no structure. Rows
// of bricks offset by half a brick, with a mortar line under each row.
function drawBrickWall(tile) {
  tile.fillRect(0, 0, tile.width, tile.height, 'concrete-dark');
  for (let row = 0; row * BRICK_HEIGHT < tile.height; row++) {
    const top = row * BRICK_HEIGHT;
    const shift = row % 2 === 0 ? 0 : BRICK_LENGTH / 2;
    for (let left = -shift; left < tile.width; left += BRICK_LENGTH) {
      const brick = Math.floor((left + shift) / BRICK_LENGTH);
      const color = (brick + row * 3) % 5 === 0 ? 'wood' : 'skin-dark';
      const from = Math.max(left, 0);
      const to = Math.min(left + BRICK_LENGTH - 1, tile.width);
      tile.fillRect(from, top, to - from, BRICK_HEIGHT - 1, color);
      tile.hline(from, top, to - from, 'wood');
    }
  }
}

// One level of a shaft, drawn under the hall frame and the car. `brick` is for a level with
// no structure behind the shaft; otherwise the back is a flat neutral gray. `open` is for a
// stop with structure behind the shaft: nothing is painted behind the rails, so the level
// behind shows through.
function shaftBody(type, backdrop) {
  const tile = new PixelCanvas(shaftWidth(type), floorHeight);
  if (backdrop === 'brick') {
    drawBrickWall(tile);
  } else if (backdrop !== 'open') {
    tile.fillRect(0, 0, tile.width, tile.height, 'slate');
  }
  drawShaftWalls(tile);
  drawGuideRails(tile, 0, tile.height);
  drawCables(tile, 0, tile.height);
  drawBeam(tile, type);
  return tile;
}

// A round sheave 9 px wide: a gray rim, a slate groove and a silver hub lit from the upper left.
function drawSheave(tile, centreX, top) {
  const size = SHEAVE_SIZE;
  tile.fillEllipse(centreX - Math.floor(size / 2), top, size, size, 'gray');
  tile.fillEllipse(centreX - Math.floor(size / 2) + 2, top + 2, size - 4, size - 4, 'slate');
  tile.fillEllipse(centreX - 1, top + Math.floor(size / 2) - 1, 2, 2, 'silver');
}

// The machine room above the top level, one full floor tall: the hoist sheave hangs from a
// beam, a motor and a control cabinet stand on a platform, and both cables leave the sheave
// downward.
function shaftTop(type) {
  const tile = new PixelCanvas(shaftWidth(type), TOP_CAP_HEIGHT);
  const centreX = tile.width / 2;
  const [cableLeft, cableRight] = cableColumns(tile.width);
  tile.fillRect(0, 0, tile.width, tile.height, 'charcoal');
  drawShaftWalls(tile);
  tile.fillRect(0, 0, tile.width, 2, 'silver');
  tile.hline(0, 2, tile.width, 'gray');

  const beamTop = 6;
  tile.fillRect(WALL_WIDTH, beamTop, tile.width - 2 * WALL_WIDTH, 2, 'silver');
  tile.fillRect(WALL_WIDTH, beamTop + 2, tile.width - 2 * WALL_WIDTH, 1, 'slate');
  tile.fillRect(centreX - 2, beamTop + 3, 2, 9, 'gray');
  tile.fillRect(centreX, beamTop + 3, 2, 9, 'slate');
  drawSheave(tile, centreX, SHEAVE_TOP);

  const platformTop = 36;
  const motorLeft = centreX + 7;
  const motorTop = 19;
  tile.fillRoundRect(motorLeft, motorTop, 11, platformTop - motorTop, 2, 'gray');
  tile.fillRect(motorLeft + 1, motorTop, 9, 2, 'silver');
  tile.fillRect(motorLeft + 9, motorTop + 2, 2, platformTop - motorTop - 2, 'slate');
  for (let y = motorTop + 4; y < platformTop - 3; y += 4) {
    tile.fillRect(motorLeft + 2, y, 6, 2, 'slate');
  }
  tile.fillRect(motorLeft + 4, motorTop + 2, 2, 2, 'lamp');
  tile.fillRect(centreX + 4, SHEAVE_TOP + 3, 3, 2, 'slate');

  const cabinetLeft = centreX - 17;
  const cabinetTop = 18;
  tile.fillRoundRect(cabinetLeft, cabinetTop, 10, platformTop - cabinetTop, 2, 'gray');
  tile.fillRect(cabinetLeft + 1, cabinetTop, 8, 2, 'silver');
  tile.fillRect(cabinetLeft + 8, cabinetTop + 2, 2, platformTop - cabinetTop - 2, 'slate');
  tile.vline(cabinetLeft + 4, cabinetTop + 4, platformTop - cabinetTop - 5, 'slate');
  tile.fillRect(cabinetLeft + 1, cabinetTop + 5, 2, 2, 'lamp');
  tile.fillRect(cabinetLeft + 1, cabinetTop + 9, 2, 2, 'cloth-red');
  tile.fillRect(cabinetLeft + 6, cabinetTop + 5, 2, 2, 'lamp-glow');

  tile.fillRect(WALL_WIDTH, platformTop, tile.width - 2 * WALL_WIDTH, 2, 'silver');
  tile.fillRect(WALL_WIDTH, platformTop + 2, tile.width - 2 * WALL_WIDTH, 2, 'slate');
  tile.fillRect(WALL_WIDTH, platformTop + 4, tile.width - 2 * WALL_WIDTH, 1, 'ink');
  drawGuideRails(tile, platformTop + 5, tile.height - platformTop - 5);
  for (const x of [cableLeft, cableRight]) {
    tile.fillRect(x, SHEAVE_TOP + 2, CABLE_WIDTH - 1, tile.height - SHEAVE_TOP - 2, 'gray');
    tile.vline(x + 1, SHEAVE_TOP + 2, tile.height - SHEAVE_TOP - 2, 'slate');
  }
  drawBeam(tile, type);
  return tile;
}

// A spring buffer: a silver cap, a coil drawn as alternating bands and a base plate.
function drawBuffer(tile, centre, topRow, baseRow) {
  tile.fillRect(centre - 5, topRow, 10, 2, 'silver');
  tile.fillRect(centre - 5, topRow + 2, 10, 1, 'slate');
  for (let y = topRow + 3; y < baseRow; y++) {
    const turn = (y - topRow) % 4 < 2;
    tile.fillRect(centre - 3, y, 6, 1, turn ? 'silver' : 'slate');
    tile.set(centre - 3, y, 'gray');
    tile.set(centre + 2, y, 'gray');
  }
  tile.fillRect(centre - 5, baseRow, 10, 2, 'gray');
  tile.fillRect(centre - 5, baseRow + 2, 10, 1, 'slate');
}

// The pit under the lowest level, one full floor tall: the tension sheave the cables wrap
// around, two spring buffers for the car and a solid concrete base.
function shaftBottom(type) {
  const tile = new PixelCanvas(shaftWidth(type), BOTTOM_CAP_HEIGHT);
  const centreX = tile.width / 2;
  const [cableLeft, cableRight] = cableColumns(tile.width);
  const baseTop = 33;
  tile.fillRect(0, 0, tile.width, tile.height, 'charcoal');
  drawShaftWalls(tile);
  drawGuideRails(tile, 0, baseTop);
  for (const x of [cableLeft, cableRight]) {
    tile.fillRect(x, 0, CABLE_WIDTH - 1, PIT_SHEAVE_TOP + 2, 'gray');
    tile.vline(x + 1, 0, PIT_SHEAVE_TOP + 2, 'slate');
  }
  drawSheave(tile, centreX, PIT_SHEAVE_TOP);
  tile.fillRect(centreX - 2, PIT_SHEAVE_TOP + 9, 2, baseTop - PIT_SHEAVE_TOP - 9, 'gray');
  tile.fillRect(centreX, PIT_SHEAVE_TOP + 9, 2, baseTop - PIT_SHEAVE_TOP - 9, 'slate');
  tile.fillRect(centreX - 5, baseTop - 2, 10, 2, 'slate');
  const spread = Math.floor(tile.width / 4);
  drawBuffer(tile, spread, 12, baseTop - 3);
  drawBuffer(tile, tile.width - spread, 12, baseTop - 3);

  tile.fillRect(0, baseTop, tile.width, tile.height - baseTop, 'concrete');
  tile.fillRect(0, baseTop, tile.width, 2, 'concrete-light');
  tile.fillRect(0, tile.height - 2, tile.width, 2, 'concrete-dark');
  for (let x = 11; x < tile.width; x += 12) {
    tile.vline(x, baseTop + 2, tile.height - baseTop - 4, 'concrete-dark');
  }
  tile.fillRect(0, baseTop + 8, tile.width, 1, 'concrete-dark');
  return tile;
}

const DOOR_TOP = scalePx(4);
const DOOR_BOTTOM = floorHeight - metrics.slabHeight - 1;
const DOOR_INSET = scalePx(3);

function doorOpening(car) {
  return { left: DOOR_INSET, right: car.width - DOOR_INSET - 1, top: DOOR_TOP, bottom: DOOR_BOTTOM };
}

function drawCarFrame(car, type) {
  const { light, base, dark } = STYLES[type].frame;
  car.fillRect(0, 0, car.width, car.height, base);
  car.fillRect(1, 1, car.width - 2, 2, light);
  car.fillRect(1, 1, 2, car.height - 2, light);
  car.fillRect(car.width - 3, 3, 2, car.height - 4, dark);
  car.fillRect(1, car.height - 3, car.width - 2, 2, dark);
  car.fillRect(car.width / 2 - 3, 3, 3, 2, 'lamp');
  car.fillRect(car.width / 2, 3, 3, 2, 'lamp-glow');
  if (type === 'service') {
    for (let x = 3; x < car.width - 3; x++) {
      const color = Math.floor(x / 3) % 2 === 0 ? 'lamp' : 'ink';
      car.fillRect(x, car.height - 5, 1, 2, color);
    }
  }
  if (type === 'express') {
    car.fillRect(3, 5, car.width - 6, 1, 'lamp');
  }
  car.strokeRect(0, 0, car.width, car.height, 'ink');
}

function drawDoorLeaf(car, left, width, top, height) {
  car.fillRect(left, top, width, height, 'silver');
  car.vline(left, top, height, 'white');
  car.vline(left + width - 1, top, height, 'gray');
  car.fillRect(left + 1, top + height - 6, width - 2, 2, 'gray');
}

function drawClosedDoors(car, opening) {
  const { left, right, top, bottom } = opening;
  const height = bottom - top + 1;
  const leafWidth = (right - left + 1) / 2;
  drawDoorLeaf(car, left, leafWidth, top, height);
  drawDoorLeaf(car, left + leafWidth, leafWidth, top, height);
  car.vline(left + leafWidth, top, height, 'ink');
}

function drawInterior(car, type, opening) {
  const { left, right, top, bottom } = opening;
  const width = right - left + 1;
  const { base, dark } = STYLES[type].frame;
  car.fillRect(left, top, width, bottom - top + 1, STYLES[type].backWall);
  car.fillRect(left, top, width, 2, dark);
  const lampLeft = car.width / 2 - 3;
  car.fillRoundRect(lampLeft, top + 2, 6, 2, 1, 'lamp-glow');
  car.fillRect(left, top + 17, width, 2, 'silver');
  car.fillRect(left, top + 19, width, 2, 'gray');
  car.fillRect(left, bottom - 3, width, 2, base);
  car.fillRect(left, bottom - 1, width, 2, dark);
  if (type === 'express') {
    for (let x = left + 5; x < right - 2; x += 8) {
      car.fillRect(x, top + 4, 2, 12, 'wood');
    }
  }
}

function drawOpenDoors(car, type, opening) {
  drawInterior(car, type, opening);
  const { left, right, top, bottom } = opening;
  const height = bottom - top + 1;
  const leaf = scalePx(2);
  drawDoorLeaf(car, left, leaf, top, height);
  drawDoorLeaf(car, right - leaf + 1, leaf, top, height);
}

// An elevator car, stopped at a floor, with its doors open or closed.
function car(type, doors) {
  const { width, height } = elevatorCar[type];
  const canvas = new PixelCanvas(width, height);
  drawCarFrame(canvas, type);
  const opening = doorOpening(canvas);
  if (doors === 'open') {
    drawOpenDoors(canvas, type, opening);
  } else {
    drawClosedDoors(canvas, opening);
  }
  return canvas;
}

const JAMB_LEFT = WALL_WIDTH;
const HEADER_HEIGHT = 4;

// The hall door frame around the car on every level where the elevator stops.
// It is drawn over the shaft body and under the car. The opening has no doors, so the
// level behind the shaft shows through.
function landingFrame(type) {
  const { light, base, dark } = STYLES[type].frame;
  const frame = new PixelCanvas(shaftWidth(type), floorHeight);
  const jambRight = frame.width - WALL_WIDTH - 3;
  const jambHeight = BEAM_ROW;
  frame.fillRect(JAMB_LEFT, 0, frame.width - 2 * WALL_WIDTH, 2, light);
  frame.fillRect(JAMB_LEFT, 2, frame.width - 2 * WALL_WIDTH, 2, base);
  frame.vline(JAMB_LEFT, 0, jambHeight, light);
  frame.fillRect(JAMB_LEFT + 1, HEADER_HEIGHT, 2, jambHeight - HEADER_HEIGHT, base);
  frame.fillRect(jambRight, HEADER_HEIGHT, 2, jambHeight - HEADER_HEIGHT, base);
  frame.vline(jambRight + 2, 2, jambHeight - 2, dark);
  const middle = frame.width / 2;
  frame.fillRect(middle - 3, 1, 6, 2, 'lamp');
  drawCables(frame, HEADER_HEIGHT, BEAM_ROW - HEADER_HEIGHT);
  return frame;
}

export const CALL_PANEL_TOP = scalePx(12);
const CALL_LIGHTS = {
  idle: { up: false, down: false },
  up: { up: true, down: false },
  down: { up: false, down: true },
  both: { up: true, down: true },
};

// A 5 x 11 call panel with an up and a down button, placed at the right edge of
// the shaft at row CALL_PANEL_TOP. A lit button means a call is waiting.
function callButtons({ up, down }) {
  const panel = new PixelCanvas(5, 11);
  panel.fillRect(0, 0, 5, 11, 'gray');
  panel.strokeRect(0, 0, 5, 11, 'slate');
  panel.fillRect(1, 2, 3, 3, up ? 'lamp-glow' : 'charcoal');
  panel.fillRect(1, 6, 3, 3, down ? 'lamp' : 'charcoal');
  return panel;
}

// Maintenance hatch for the wall of a service shaft: a gray door with hazard stripes.
function serviceHatch() {
  const width = scalePx(10);
  const height = scalePx(14);
  const hatch = new PixelCanvas(width, height);
  hatch.fillRect(0, 0, width, height, 'gray');
  hatch.strokeRect(0, 0, width, height, 'ink');
  hatch.fillRect(1, 1, 2, height - 2, 'silver');
  for (let y = 3; y < height - 4; y += 6) {
    hatch.fillRect(4, y, width - 6, 2, 'lamp');
    hatch.fillRect(4, y + 2, width - 6, 2, 'ink');
  }
  hatch.fillRect(width - 3, 10, 2, 2, 'cloth-red');
  return hatch;
}

const TYPES = ['standard', 'service', 'express'];
const TIMES = ['day', 'night'];

function frameNumber(frame) {
  return String(frame + 1).padStart(2, '0');
}

function byTime(dayCanvas, time) {
  return time === 'day' ? dayCanvas : toNight(dayCanvas);
}

function elevatorSprites() {
  return TYPES.flatMap((type) => [
    { id: `transport/${type}-shaft/body`, canvas: shaftBody(type, 'plain') },
    { id: `transport/${type}-shaft/body-open`, canvas: shaftBody(type, 'open') },
    { id: `transport/${type}-shaft/brick`, canvas: shaftBody(type, 'brick') },
    { id: `transport/${type}-shaft/top`, canvas: shaftTop(type) },
    { id: `transport/${type}-shaft/bottom`, canvas: shaftBottom(type) },
    { id: `transport/${type}-shaft/landing`, canvas: landingFrame(type) },
    { id: `transport/${type}-car/open`, canvas: car(type, 'open') },
    { id: `transport/${type}-car/closed`, canvas: car(type, 'closed') },
  ]);
}

function callButtonSprites() {
  return Object.entries(CALL_LIGHTS).map(([state, lights]) => ({
    id: `transport/call-button/${state}`,
    canvas: callButtons(lights),
  }));
}

function walkwaySprites() {
  const stairs = drawStairs();
  const escalatorFrames = Array.from({ length: ESCALATOR_FRAMES }, (_, frame) =>
    drawEscalator(frame),
  );
  return TIMES.flatMap((time) => [
    { id: `transport/stairs/${time}`, canvas: byTime(stairs, time) },
    ...escalatorFrames.map((canvas, frame) => ({
      id: `transport/escalator/${time}_${frameNumber(frame)}`,
      canvas: byTime(canvas, time),
    })),
  ]);
}

export const transportGroup = {
  name: 'transport',
  draw() {
    return [
      ...elevatorSprites(),
      { id: 'transport/service-shaft/hatch', canvas: serviceHatch() },
      ...callButtonSprites(),
      ...walkwaySprites(),
    ];
  },
};
