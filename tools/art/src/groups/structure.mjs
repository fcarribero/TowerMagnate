import { toBurnt } from '../burnt.mjs';
import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { toNight } from '../night.mjs';
import { pixelNoise } from '../noise.mjs';
import { scalePx } from '../scale.mjs';

const { tileWidth, floorHeight, slabHeight } = metrics;
const EDGE_WIDTH = scalePx(3);
const ROOF_HEIGHT = scalePx(4);
const SOIL_TILE_WIDTH = scalePx(512);

function slabTopOf(tile) {
  return tile.height - slabHeight;
}

// The slab is 5 rows: 2 light, 2 mid and 1 dark, lit from the upper left.
function drawSlab(tile, topRowColors = ['concrete-light']) {
  const top = slabTopOf(tile);
  const segment = scalePx(4);
  for (let x = 0; x < tile.width; x++) {
    const color = topRowColors[Math.floor(x / segment) % topRowColors.length];
    tile.set(x, top, color);
    tile.set(x, top + 1, color);
  }
  tile.fillRect(0, top + 2, tile.width, 2, 'concrete');
  tile.hline(0, top + 4, tile.width, 'concrete-dark');
}

// A built floor with nothing on it yet.
function bareFloor() {
  const tile = new PixelCanvas(tileWidth, floorHeight);
  const slabTop = slabTopOf(tile);
  tile.fillRect(0, 0, tileWidth, slabTop, 'silver');
  tile.fillRect(0, 0, tileWidth, 2, 'gray');
  tile.fillRect(tileWidth - 2, 2, 2, slabTop - 4, 'gray');
  tile.fillRect(0, slabTop - 2, tileWidth, 2, 'gray');
  drawSlab(tile);
  return tile;
}

// The lamp hangs from the ceiling on a cord: a slate shade and a bulb under it.
function drawPendantLamp(tile) {
  tile.fillRect(5, 2, 2, 3, 'gray');
  tile.fillRoundRect(2, 5, 8, 4, 2, 'slate');
  tile.fillRect(4, 9, 4, 2, 'lamp');
}

function lightPendantLamp(tile) {
  tile.fillRect(4, 9, 4, 2, 'lamp-glow');
  tile.fillRect(3, 11, 6, 1, 'lamp');
}

function drawLobbyWindow(tile, top, bottom) {
  const height = bottom - top + 1;
  tile.fillRect(2, top, 8, height, 'gray');
  tile.fillRect(3, top + 2, 6, height - 4, 0);
  for (let y = top + 15; y <= bottom - 12; y += 15) {
    tile.fillRect(3, y, 6, 2, 'gray');
  }
}

// One column of lobby, 1 to 3 floors tall. With `window: false` the wall is
// solid: most of a lobby is wall and the client puts a pane of windows only
// every few tiles.
function lobby(floors, { window = true } = {}) {
  const tile = new PixelCanvas(tileWidth, floors * floorHeight);
  const slabTop = slabTopOf(tile);
  const wainscotTop = slabTop - 9;
  tile.fillRect(0, 0, tileWidth, slabTop, 'concrete-light');
  tile.fillRect(0, 0, tileWidth, 3, 'concrete');
  tile.hline(0, 3, tileWidth, 'concrete-dark');
  tile.fillRect(0, 9, tileWidth, 2, 'concrete');
  if (window) {
    drawLobbyWindow(tile, 14, wainscotTop - 5);
  } else {
    tile.vline(0, 11, wainscotTop - 11, 'concrete');
  }
  tile.fillRect(0, wainscotTop, tileWidth, 2, 'wood-light');
  tile.fillRect(0, wainscotTop + 2, tileWidth, 6, 'wood');
  tile.hline(0, slabTop - 1, tileWidth, 'wood-dark');
  drawSlab(tile, ['white', 'concrete-light']);
  drawPendantLamp(tile);
  return tile;
}

// Sky lobby: a glass band with the view outside, a handrail and parquet.
function skyLobby() {
  const tile = new PixelCanvas(tileWidth, floorHeight);
  const slabTop = slabTopOf(tile);
  tile.fillRect(0, 0, tileWidth, slabTop, 'silver');
  tile.fillRect(0, 0, tileWidth, 2, 'slate');
  tile.fillRect(0, 2, tileWidth, 2, 'gray');
  tile.fillRect(0, 6, tileWidth, 22, 0);
  tile.fillRect(0, 4, tileWidth, 2, 'gray');
  tile.fillRect(0, 28, tileWidth, 2, 'gray');
  tile.fillRect(0, 6, 2, 22, 'gray');
  tile.fillRect(0, 31, tileWidth, 2, 'wood-light');
  tile.fillRect(0, 33, tileWidth, slabTop - 33, 'wood');
  tile.vline(0, 33, slabTop - 33, 'wood-dark');
  tile.vline(6, 33, slabTop - 33, 'wood-dark');
  drawSlab(tile, ['wood-light', 'wood']);
  tile.fillRect(4, 2, 4, 2, 'silver');
  return tile;
}

function lightSkyLobby(tile) {
  tile.fillRect(4, 2, 4, 2, 'lamp-glow');
}

function drawBasementBlocks(tile) {
  const slabTop = slabTopOf(tile);
  const blockHeight = scalePx(8);
  for (let y = 10; y < slabTop; y += blockHeight) {
    tile.hline(0, y, tileWidth, 'concrete');
  }
  for (let band = 0; band * blockHeight < slabTop; band++) {
    const seamX = band % 2 === 0 ? 0 : 6;
    tile.vline(seamX, band * blockHeight, blockHeight - 1, 'concrete');
  }
}

// An excavated basement level with nothing on it yet. A pipe runs under the ceiling.
function basement() {
  const tile = new PixelCanvas(tileWidth, floorHeight);
  const slabTop = slabTopOf(tile);
  tile.fillRect(0, 0, tileWidth, slabTop, 'concrete-dark');
  drawBasementBlocks(tile);
  tile.fillRect(0, 0, tileWidth, 2, 'charcoal');
  tile.fillRect(0, 4, tileWidth, 2, 'silver');
  tile.fillRect(0, 6, tileWidth, 2, 'gray');
  tile.fillRect(9, 3, 2, 6, 'slate');
  drawSlab(tile);
  return tile;
}

// The soil is one picture cut into nine levels, S1 at the top. A level tile is 768 px wide so the
// pattern repeats about six times across the site, and its rows continue the rows of the level
// above, so the colors move down from level to level. Bands have flat edges that wave sideways.
const SOIL_LEVELS = 9;
const SOIL_COLORS = ['wood', 'wood-dark', 'concrete-dark', 'charcoal'];
const SOIL_DEPTH_ROWS = SOIL_LEVELS * floorHeight;
const SOIL_WAVE_CELL = scalePx(64);

// A smooth value between 0 and 1 along x that wraps at the tile width: the soil gets a little
// lighter and darker from side to side without any visible repeat of a small tile.
function soilWave(x, width, seed) {
  const cells = width / SOIL_WAVE_CELL;
  const left = Math.floor(x / SOIL_WAVE_CELL);
  const blend = (x % SOIL_WAVE_CELL) / SOIL_WAVE_CELL;
  const soft = blend * blend * (3 - 2 * blend);
  const a = pixelNoise(left % cells, 0, seed);
  const b = pixelNoise((left + 1) % cells, 0, seed);
  return a + (b - a) * soft;
}

function soilColorAt(x, depthRow) {
  const sideways = (soilWave(x, SOIL_TILE_WIDTH, 71) - 0.5) * 0.12;
  const ripple = Math.sin((x / SOIL_TILE_WIDTH) * 2 * Math.PI * 6) * 0.006;
  const t = Math.min(Math.max(depthRow / SOIL_DEPTH_ROWS + sideways + ripple, 0), 1);
  const index = Math.round(t * (SOIL_COLORS.length - 1));
  return SOIL_COLORS[index];
}

// Streaks that wander sideways, a few over the whole depth, 2 rows thick and cut into dashes.
function drawStrata(tile, level) {
  const first = (level - 1) * floorHeight;
  for (const seamRow of [51, 119, 192, 266, 332, 393]) {
    const phase = seamRow * 0.37;
    for (let x = 0; x < tile.width; x++) {
      const wave = Math.sin((x / tile.width) * 2 * Math.PI * 3 + phase) * 4;
      const y = Math.round(seamRow + wave) - first;
      const segment = Math.floor(x / 9);
      if (pixelNoise(segment, seamRow, 73) > 0.6) {
        continue;
      }
      const color = pixelNoise(segment, seamRow, 74) < 0.5 ? 'wood-dark' : 'slate';
      tile.fillRect(x, y, 1, 2, color);
    }
  }
}

// A rounded stone: a mid body, a light patch at the upper left and a dark patch at the lower right.
function drawStone(tile, left, top, [light, mid, dark]) {
  tile.fillEllipse(left, top, 7, 5, mid);
  tile.fillEllipse(left + 1, top + 1, 3, 2, light);
  tile.fillRect(left + 4, top + 3, 2, 1, dark);
}

function drawSoilStones(tile, level) {
  const first = (level - 1) * floorHeight;
  const count = Math.round((6 + level * 2) * 2.25);
  for (let index = 0; index < count; index++) {
    const left = Math.floor(pixelNoise(index, level, 75) * (tile.width - 8));
    const top = Math.floor(pixelNoise(index, level, 76) * (tile.height - 6));
    const darkness = (first + top) / SOIL_DEPTH_ROWS;
    const rock =
      darkness > 0.5 ? ['gray', 'slate', 'charcoal'] : ['concrete', 'concrete-dark', 'wood-dark'];
    drawStone(tile, left, top, rock);
  }
}

// Light grains of dry earth near the surface, 2 px each, fewer with depth.
function drawSoilGrains(tile, level) {
  const count = Math.max(40 - level * 4, 4);
  for (let index = 0; index < count; index++) {
    const left = Math.floor(pixelNoise(index, level, 77) * (tile.width - 3));
    const top = Math.floor(pixelNoise(index, level, 78) * (tile.height - 2));
    tile.fillRect(left, top, 3, 2, 'wood-light');
  }
}

function drawGrass(tile) {
  tile.fillRect(0, 0, tile.width, 3, 'leaf');
  for (let x = 0; x < tile.width; x++) {
    if (x % 12 < 6) {
      tile.set(x, 0, 'leaf-light');
    }
    tile.set(x, 3, 'leaf-dark');
    tile.set(x, 4, 'leaf-dark');
    if (x % 8 < 4) {
      tile.set(x, 5, 'leaf-dark');
    }
  }
}

function soilLevel(level) {
  const tile = new PixelCanvas(SOIL_TILE_WIDTH, floorHeight);
  const first = (level - 1) * floorHeight;
  for (let y = 0; y < tile.height; y++) {
    for (let x = 0; x < tile.width; x++) {
      tile.set(x, y, soilColorAt(x, first + y));
    }
  }
  drawStrata(tile, level);
  drawSoilGrains(tile, level);
  drawSoilStones(tile, level);
  if (level === 1) {
    drawGrass(tile);
  }
  return tile;
}

// Solid rock under the subway tunnel, filling the canvas below the deepest level. The tile
// repeats both ways, so every stone stays inside it and nothing crosses an edge.
function bedrock() {
  const tile = new PixelCanvas(SOIL_TILE_WIDTH, floorHeight);
  for (let y = 0; y < tile.height; y++) {
    for (let x = 0; x < tile.width; x++) {
      const patch =
        soilWave(x, tile.width, 81) + Math.sin((y / tile.height) * 2 * Math.PI * 2 + x / 40) * 0.12;
      tile.set(x, y, patch > 0.62 ? 'slate' : 'charcoal');
    }
  }
  for (const seamRow of [14, 35]) {
    for (let x = 0; x < tile.width; x++) {
      const y = seamRow + Math.round(Math.sin((x / tile.width) * 2 * Math.PI * 4 + seamRow) * 3);
      if (pixelNoise(Math.floor(x / 8), seamRow, 83) < 0.55) {
        tile.fillRect(x, y, 1, 2, 'ink');
      }
    }
  }
  for (let index = 0; index < 60; index++) {
    const left = Math.floor(pixelNoise(index, 0, 86) * (tile.width - 8));
    const top = Math.floor(pixelNoise(index, 0, 87) * (tile.height - 6));
    drawStone(tile, left, top, ['gray', 'slate', 'ink']);
  }
  return tile;
}

// The lining is 6 rows: charcoal, 2 light, 2 mid and 1 dark.
function drawTunnelLining(tile) {
  tile.hline(0, 0, tileWidth, 'charcoal');
  tile.fillRect(0, 1, tileWidth, 2, 'concrete-light');
  tile.fillRect(0, 3, tileWidth, 2, 'concrete');
  tile.hline(0, 5, tileWidth, 'concrete-dark');
}

const TUNNEL_WALL_TOP = 6;
const TRACK_TOP = 35;

function drawTunnelWall(tile) {
  tile.fillRect(0, TUNNEL_WALL_TOP, tileWidth, TRACK_TOP - TUNNEL_WALL_TOP, 'slate');
  tile.vline(tileWidth - 1, TUNNEL_WALL_TOP, TRACK_TOP - TUNNEL_WALL_TOP, 'charcoal');
  tile.hline(0, TUNNEL_WALL_TOP, tileWidth, 'charcoal');
  tile.fillRect(0, 18, tileWidth - 1, 2, 'gray');
  tile.hline(0, 20, tileWidth, 'charcoal');
}

// Rail head, sleepers and ballast stones.
function drawTrack(tile) {
  tile.hline(0, TRACK_TOP, tileWidth, 'charcoal');
  tile.fillRect(0, TRACK_TOP + 1, tileWidth, 2, 'silver');
  tile.hline(0, TRACK_TOP + 3, tileWidth, 'gray');
  tile.fillRect(0, TRACK_TOP + 4, 9, 2, 'wood-dark');
  tile.fillRect(9, TRACK_TOP + 4, 3, 2, 'slate');
  tile.fillRect(0, TRACK_TOP + 6, tileWidth, 2, 'slate');
  tile.fillRect(0, TRACK_TOP + 7, 4, 1, 'gray');
  tile.fillRect(6, TRACK_TOP + 6, 4, 1, 'gray');
}

// One column of the S10 subway tunnel. It is lit day and night; with `lamp`,
// a wall lamp hangs under the ceiling (the client places one every few tiles).
function subwayTunnel({ lamp }) {
  const tile = new PixelCanvas(tileWidth, floorHeight);
  drawTunnelLining(tile);
  drawTunnelWall(tile);
  drawTrack(tile);
  drawSlab(tile, ['concrete', 'concrete-dark']);
  if (lamp) {
    tile.fillRect(3, 6, 6, 2, 'gray');
    tile.fillRect(3, 8, 6, 2, 'lamp');
    tile.fillRect(4, 10, 4, 2, 'lamp-glow');
  }
  return tile;
}

const PORTAL_WIDTH = scalePx(3);

// The end of the S10 tunnel where it meets the soil: a concrete bulkhead on the
// outer side, the lining and track running into it.
function subwayTunnelEdge(side) {
  const tile = subwayTunnel({ lamp: false });
  const slabTop = slabTopOf(tile);
  const ramp = ['concrete-light', 'concrete-light', 'concrete', 'concrete', 'concrete-dark'];
  const outerX = side === 'left' ? 0 : tileWidth - PORTAL_WIDTH;
  ramp.forEach((color, step) => tile.vline(outerX + step, 0, slabTop, color));
  const innerX = side === 'left' ? PORTAL_WIDTH : tileWidth - PORTAL_WIDTH - 1;
  tile.vline(innerX, TUNNEL_WALL_TOP, slabTop - TUNNEL_WALL_TOP, 'charcoal');
  tile.fillRect(outerX + 2, 12, 2, 2, 'concrete-dark');
  tile.fillRect(outerX + 2, 27, 2, 2, 'concrete-dark');
  return tile;
}

function wallEdge(colorsLeftToRight, jointColor) {
  const tile = new PixelCanvas(EDGE_WIDTH, floorHeight);
  colorsLeftToRight.forEach((color, x) => tile.vline(x, 0, floorHeight, color));
  const slabTop = floorHeight - slabHeight;
  for (let x = 0; x < EDGE_WIDTH; x++) {
    if (colorsLeftToRight[x] !== 'ink') {
      tile.fillRect(x, slabTop, 1, 2, jointColor);
    }
  }
  return tile;
}

function roof() {
  const tile = new PixelCanvas(tileWidth, ROOF_HEIGHT);
  tile.hline(0, 0, tileWidth, 'ink');
  tile.fillRect(0, 1, tileWidth, 2, 'concrete-light');
  tile.fillRect(0, 3, tileWidth, 2, 'concrete');
  tile.hline(0, 5, tileWidth, 'concrete-dark');
  return tile;
}

function roofCorner(side) {
  const tile = new PixelCanvas(EDGE_WIDTH, ROOF_HEIGHT);
  tile.stamp(roof(), 0, 0);
  tile.vline(side === 'left' ? 0 : EDGE_WIDTH - 1, 0, ROOF_HEIGHT, 'ink');
  return tile;
}

// The exterior wall carried up to about a person's waist above the top roof, as a railing.
const PARAPET_HEIGHT = scalePx(8);

function parapet(side) {
  const tile = new PixelCanvas(EDGE_WIDTH, PARAPET_HEIGHT);
  const outer = side === 'left' ? 0 : EDGE_WIDTH - 1;
  const inner = side === 'left' ? EDGE_WIDTH - 2 : 1;
  tile.fillRect(0, 0, EDGE_WIDTH, PARAPET_HEIGHT, 'concrete');
  tile.vline(inner, 3, PARAPET_HEIGHT - 3, 'concrete-light');
  tile.fillRect(0, 1, EDGE_WIDTH, 2, 'concrete-light');
  tile.hline(0, 0, EDGE_WIDTH, 'ink');
  tile.vline(outer, 0, PARAPET_HEIGHT, 'ink');
  return tile;
}

// The door at each end of the main lobby, standing open and ajar. The leaf is seen from
// the side, swung toward the left or the right and never facing the back of the lobby, so
// it shrinks in height toward its free edge.
const DOOR_WIDTH = scalePx(16);
const DOOR_HEIGHT = scalePx(24);
const LEAF_LENGTH = scalePx(9);

function lobbyDoor(side) {
  const tile = new PixelCanvas(DOOR_WIDTH, DOOR_HEIGHT);
  tile.fillRect(0, 0, DOOR_WIDTH, DOOR_HEIGHT, 'slate');
  tile.strokeRect(0, 0, DOOR_WIDTH, DOOR_HEIGHT, 'ink');
  // The opening: daylight outside, a lit strip on the floor.
  tile.fillRect(3, 3, DOOR_WIDTH - 6, DOOR_HEIGHT - 3, 'sky-light');
  tile.fillRect(3, DOOR_HEIGHT - 5, DOOR_WIDTH - 6, 2, 'silver');
  tile.fillRect(3, 3, DOOR_WIDTH - 6, 2, 'ink');
  // The leaf, hinged on the inner jamb and swung out toward `side`.
  const hinge = side === 'left' ? DOOR_WIDTH - 5 : 3;
  const step = side === 'left' ? -1 : 1;
  for (let i = 0; i < LEAF_LENGTH; i += 1) {
    const x = hinge + step * i;
    const shrink = Math.floor(i / 4);
    const top = 5 + 2 * shrink;
    const height = DOOR_HEIGHT - 8 - 4 * shrink;
    tile.vline(x, top, height, i === LEAF_LENGTH - 1 ? 'ink' : 'gray');
    if (i > 0 && i < LEAF_LENGTH - 1) {
      tile.vline(x, top + 3, height - 7, 'glass');
    }
  }
  const leftmost = Math.min(hinge, hinge + step * (LEAF_LENGTH - 1));
  tile.fillRect(leftmost, 5, LEAF_LENGTH, 2, 'silver');
  tile.vline(hinge, 5, DOOR_HEIGHT - 8, 'ink');
  tile.hline(0, 0, DOOR_WIDTH, 'ink');
  return tile;
}

// Each entry draws the day sprite; night is the same drawing one ramp step darker,
// with the lights switched on by `lightUp`.
const subjects = [
  { subject: 'floor', draw: bareFloor },
  { subject: 'ruins', draw: () => toBurnt(bareFloor()) },
  { subject: 'lobby-1', draw: () => lobby(1), lightUp: lightPendantLamp },
  {
    subject: 'lobby-1-wall',
    draw: () => lobby(1, { window: false }),
    lightUp: lightPendantLamp,
  },
  { subject: 'lobby-2', draw: () => lobby(2), lightUp: lightPendantLamp },
  {
    subject: 'lobby-2-wall',
    draw: () => lobby(2, { window: false }),
    lightUp: lightPendantLamp,
  },
  { subject: 'lobby-3', draw: () => lobby(3), lightUp: lightPendantLamp },
  {
    subject: 'lobby-3-wall',
    draw: () => lobby(3, { window: false }),
    lightUp: lightPendantLamp,
  },
  { subject: 'sky-lobby', draw: () => skyLobby(), lightUp: lightSkyLobby },
  { subject: 'basement', draw: basement },
  ...Array.from({ length: SOIL_LEVELS }, (_, index) => ({
    subject: `soil-${index + 1}`,
    draw: () => soilLevel(index + 1),
  })),
  { subject: 'bedrock', draw: bedrock },
  { subject: 'subway-tunnel', draw: () => subwayTunnel({ lamp: false }) },
  { subject: 'subway-tunnel-lamp', draw: () => subwayTunnel({ lamp: true }) },
  { subject: 'subway-tunnel-edge-left', draw: () => subwayTunnelEdge('left') },
  { subject: 'subway-tunnel-edge-right', draw: () => subwayTunnelEdge('right') },
  {
    subject: 'edge-left',
    draw: () =>
      wallEdge(
        ['ink', 'concrete-light', 'concrete-light', 'concrete', 'concrete'],
        'concrete-dark',
      ),
  },
  {
    subject: 'edge-right',
    draw: () =>
      wallEdge(['concrete', 'concrete', 'concrete-dark', 'concrete-dark', 'ink'], 'concrete-dark'),
  },
  {
    subject: 'basement-edge-left',
    draw: () =>
      wallEdge(['ink', 'concrete', 'concrete', 'concrete-dark', 'concrete-dark'], 'charcoal'),
  },
  {
    subject: 'basement-edge-right',
    draw: () => wallEdge(['concrete-dark', 'concrete-dark', 'charcoal', 'charcoal', 'ink'], 'ink'),
  },
  { subject: 'roof', draw: roof },
  { subject: 'roof-left', draw: () => roofCorner('left') },
  { subject: 'roof-right', draw: () => roofCorner('right') },
  { subject: 'lobby-door-left', draw: () => lobbyDoor('left') },
  { subject: 'lobby-door-right', draw: () => lobbyDoor('right') },
  { subject: 'parapet-left', draw: () => parapet('left') },
  { subject: 'parapet-right', draw: () => parapet('right') },
];

function nightVersion(dayCanvas, lightUp) {
  const night = toNight(dayCanvas);
  lightUp?.(night);
  return night;
}

export const structureGroup = {
  name: 'structure',
  draw() {
    return subjects.flatMap(({ subject, draw, lightUp }) => {
      const day = draw();
      return [
        { id: `structure/${subject}/day`, canvas: day },
        { id: `structure/${subject}/night`, canvas: nightVersion(day, lightUp) },
      ];
    });
  },
};
