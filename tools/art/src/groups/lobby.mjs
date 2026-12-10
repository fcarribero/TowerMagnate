import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { toNight } from '../night.mjs';
import { TONES, solid } from '../units/fittings.mjs';

const { tileWidth } = metrics;

// Small interior props that stand on the lobby floor. Each sprite is a whole
// number of tiles wide, lower than the lobby ceiling, and its bottom row rests
// on the floor. The client picks and places them (see lobbyPlan.ts).

// Flat tones, light from the upper left, no outlines. The lamps are drawn off; the night
// version lights them in the top rows.

function sideTable() {
  const tile = new PixelCanvas(tileWidth, 21);
  tile.fillPolygon([[3, 0], [9, 0], [11, 5], [1, 5]], 'cloud');
  tile.fillPolygon([[3, 0], [6, 0], [5, 5], [1, 5]], 'white');
  tile.hline(1, 5, 10, 'silver');
  tile.fillRect(5, 6, 2, 3, 'slate');
  solid(tile, 0, 9, 12, 3, TONES.wood, 1);
  solid(tile, 1, 12, 10, 9, TONES.wood, 1);
  tile.hline(2, 15, 8, 'wood-dark');
  tile.fillRect(5, 13, 2, 1, 'silver');
  tile.fillRect(5, 17, 2, 1, 'silver');
  tile.fillRect(1, 20, 2, 1, 'wood-dark');
  tile.fillRect(9, 20, 2, 1, 'wood-dark');
  return tile;
}

function lightSideTable(tile) {
  tile.hline(3, 2, 6, 'lamp-glow');
  tile.hline(2, 3, 8, 'lamp');
  tile.hline(4, 1, 4, 'lamp-glow');
}

function coffeeTable() {
  const tile = new PixelCanvas(2 * tileWidth, 11);
  solid(tile, 0, 2, 24, 4, TONES.wood, 1);
  tile.fillRect(2, 6, 2, 5, 'wood-dark');
  tile.fillRect(20, 6, 2, 5, 'wood-dark');
  tile.hline(4, 9, 16, 'wood-dark');
  tile.fillRect(8, 0, 7, 2, 'cloud');
  tile.fillRect(9, 0, 3, 1, 'cloth-blue');
  tile.fillRect(16, 0, 3, 2, 'leaf');
  return tile;
}

function armchair() {
  const tile = new PixelCanvas(tileWidth, 15);
  solid(tile, 1, 0, 10, 11, TONES.red, 3);
  solid(tile, 0, 6, 12, 7, TONES.red, 2);
  tile.fillRoundRect(2, 7, 8, 3, 1, 'cloth-red-light');
  tile.hline(4, 6, 4, 'cloth-red-light');
  tile.fillRect(1, 13, 2, 2, 'wood-dark');
  tile.fillRect(9, 13, 2, 2, 'wood-dark');
  return tile;
}

// A sofa `tiles` wide: backrest over a seat with an armrest at each end.
function sofa(tiles, tones) {
  const width = tiles * tileWidth;
  const tile = new PixelCanvas(width, 15);
  solid(tile, 2, 0, width - 4, 9, tones, 3);
  const seats = tiles === 3 ? 3 : 2;
  const seat = Math.floor((width - 14) / seats);
  for (let index = 0; index < seats; index++) {
    solid(tile, 7 + index * seat, 6, seat, 6, tones, 2);
  }
  solid(tile, 1, 11, width - 2, 2, tones, 1);
  solid(tile, 0, 5, 7, 9, tones, 3);
  solid(tile, width - 7, 5, 7, 9, tones, 3);
  tile.fillRect(2, 14, 2, 1, 'wood-dark');
  tile.fillRect(width - 4, 14, 2, 1, 'wood-dark');
  return tile;
}

function plantSmall() {
  const tile = new PixelCanvas(tileWidth, 17);
  tile.fillEllipse(1, 4, 5, 8, 'leaf-dark');
  tile.fillEllipse(6, 4, 5, 8, 'leaf-dark');
  tile.fillEllipse(2, 0, 5, 9, 'leaf');
  tile.fillEllipse(5, 1, 5, 8, 'leaf');
  tile.fillEllipse(3, 1, 3, 4, 'leaf-light');
  solid(tile, 2, 10, 8, 7, TONES.wood, 1);
  tile.hline(1, 10, 10, 'wood-light');
  tile.hline(3, 13, 6, 'wood-dark');
  return tile;
}

function plantTall() {
  const tile = new PixelCanvas(tileWidth, 30);
  tile.fillEllipse(0, 6, 7, 12, 'leaf-dark');
  tile.fillEllipse(5, 6, 7, 12, 'leaf-dark');
  tile.fillEllipse(1, 0, 6, 14, 'leaf');
  tile.fillEllipse(5, 1, 6, 13, 'leaf');
  tile.fillEllipse(3, 7, 6, 9, 'leaf');
  tile.fillEllipse(2, 1, 3, 6, 'leaf-light');
  tile.fillRect(5, 15, 2, 5, 'wood-dark');
  solid(tile, 1, 19, 10, 11, TONES.wood, 1);
  tile.hline(0, 19, 12, 'wood-light');
  tile.hline(2, 24, 8, 'wood-dark');
  return tile;
}

function flowerVase() {
  const tile = new PixelCanvas(tileWidth, 21);
  tile.fillRect(5, 4, 1, 5, 'leaf');
  tile.fillRect(7, 5, 1, 4, 'leaf-dark');
  tile.fillRect(3, 3, 1, 5, 'leaf');
  tile.fillEllipse(2, 1, 3, 3, 'cloth-red');
  tile.fillEllipse(4, 0, 3, 3, 'lamp');
  tile.fillEllipse(7, 2, 3, 3, 'dusk');
  tile.fillRoundRect(3, 8, 6, 5, 2, 'glass');
  tile.fillRect(4, 9, 1, 3, 'sky-light');
  tile.hline(4, 12, 4, 'silver');
  solid(tile, 1, 13, 10, 8, TONES.stone, 1);
  tile.hline(0, 13, 12, 'cloud');
  tile.hline(2, 17, 8, 'concrete-dark');
  return tile;
}

function flowerPot() {
  const tile = new PixelCanvas(tileWidth, 17);
  tile.fillRect(4, 5, 1, 5, 'leaf-dark');
  tile.fillRect(7, 4, 1, 6, 'leaf');
  tile.fillEllipse(2, 1, 4, 4, 'cloth-red');
  tile.fillEllipse(6, 0, 4, 4, 'cloud');
  tile.fillEllipse(0, 4, 4, 3, 'dusk');
  tile.fillEllipse(8, 5, 4, 3, 'stress-pink');
  tile.fillEllipse(2, 7, 4, 3, 'leaf');
  tile.fillEllipse(6, 7, 4, 3, 'leaf-dark');
  solid(tile, 2, 10, 8, 7, ['dusk', 'wood-light', 'wood'], 1);
  tile.hline(1, 10, 10, 'dusk');
  tile.hline(3, 13, 6, 'wood');
  return tile;
}

function receptionDesk() {
  const tile = new PixelCanvas(3 * tileWidth, 20);
  solid(tile, 0, 6, 36, 4, TONES.wood, 1);
  solid(tile, 1, 10, 34, 10, TONES.wood, 1);
  for (const x of [8, 17, 26]) {
    tile.vline(x, 11, 8, 'wood-dark');
    tile.vline(x + 1, 11, 8, 'wood-light');
  }
  tile.hline(2, 19, 32, 'wood-dark');
  tile.fillEllipse(5, 3, 5, 3, 'silver');
  tile.fillRect(7, 2, 1, 1, 'gray');
  tile.fillRect(23, 4, 8, 2, 'cloud');
  tile.fillRect(24, 3, 5, 1, 'white');
  solid(tile, 13, 0, 10, 6, TONES.paper, 1);
  tile.fillRect(15, 2, 6, 1, 'cloth-blue');
  return tile;
}

function bench() {
  const tile = new PixelCanvas(2 * tileWidth, 12);
  solid(tile, 0, 0, 24, 3, TONES.wood, 1);
  solid(tile, 0, 4, 24, 3, TONES.wood, 1);
  tile.hline(1, 3, 22, 'wood-dark');
  tile.fillRect(2, 7, 3, 5, 'wood-dark');
  tile.fillRect(19, 7, 3, 5, 'wood-dark');
  tile.vline(2, 7, 5, 'wood');
  tile.hline(5, 9, 14, 'wood-dark');
  return tile;
}

function floorLamp() {
  const tile = new PixelCanvas(tileWidth, 30);
  tile.fillPolygon([[3, 0], [9, 0], [12, 8], [0, 8]], 'cloud');
  tile.fillPolygon([[3, 0], [6, 0], [5, 8], [0, 8]], 'white');
  tile.hline(0, 7, 12, 'silver');
  tile.fillRect(5, 8, 2, 18, 'charcoal');
  tile.vline(5, 8, 18, 'slate');
  tile.fillEllipse(2, 26, 8, 4, 'charcoal');
  tile.fillEllipse(3, 26, 6, 2, 'slate');
  return tile;
}

function lightFloorLamp(tile) {
  tile.hline(3, 1, 6, 'lamp');
  tile.hline(2, 2, 8, 'lamp-glow');
  tile.hline(2, 3, 8, 'lamp-glow');
  tile.hline(1, 4, 10, 'lamp');
}

function noticeBoard() {
  const tile = new PixelCanvas(tileWidth, 27);
  solid(tile, 0, 0, 12, 17, TONES.wood, 1);
  tile.fillRect(1, 1, 10, 14, 'concrete-light');
  tile.fillRect(2, 2, 4, 5, 'cloud');
  tile.fillRect(7, 4, 3, 6, 'white');
  tile.fillRect(3, 9, 5, 4, 'cloud');
  tile.fillRect(3, 2, 1, 1, 'cloth-red');
  tile.fillRect(8, 4, 1, 1, 'cloth-blue');
  tile.fillRect(4, 9, 1, 1, 'cloth-red');
  for (const y of [4, 11]) tile.hline(3, y, 2, 'silver');
  tile.fillRect(3, 17, 2, 10, 'wood-dark');
  tile.fillRect(7, 17, 2, 10, 'wood');
  tile.hline(1, 26, 10, 'wood-dark');
  return tile;
}

function umbrellaStand() {
  const tile = new PixelCanvas(tileWidth, 18);
  tile.fillPolygon([[3, 0], [4, 0], [5, 7], [2, 7]], 'cloth-blue');
  tile.fillPolygon([[3, 0], [4, 0], [3, 6], [2, 7]], 'cloth-blue-light');
  tile.fillPolygon([[8, 3], [9, 3], [10, 8], [7, 8]], 'cloth-red');
  tile.fillRect(5, 7, 1, 3, 'slate');
  tile.fillRect(7, 8, 1, 2, 'slate');
  solid(tile, 1, 9, 10, 9, TONES.steel, 2);
  tile.hline(1, 9, 10, 'white');
  tile.hline(2, 14, 8, 'gray-dark');
  return tile;
}

// Framed pictures that hang on the lobby wall, between the wainscot and the ceiling. The
// canvas is a whole number of tiles wide with the frame centered, and the frame fills the
// bottom row.
function frame(width, height, canvasTiles, scene) {
  const tile = new PixelCanvas(canvasTiles * tileWidth, height);
  const left = Math.floor((canvasTiles * tileWidth - width) / 2);
  solid(tile, left, 0, width, height, TONES.wood, 1);
  const inner = { x: left + 2, y: 2, width: width - 4, height: height - 4 };
  tile.fillRect(inner.x, inner.y, inner.width, inner.height, 'cloud');
  const art = new PixelCanvas(inner.width, inner.height);
  scene(art, { x: 0, y: 0, width: inner.width, height: inner.height });
  tile.stamp(art, inner.x, inner.y);
  return tile;
}

function pictureHills() {
  return frame(21, 15, 2, (tile, r) => {
    tile.fillRect(r.x, r.y, r.width, r.height, 'sky-light');
    tile.fillEllipse(r.x + r.width - 6, r.y + 1, 4, 4, 'lamp');
    tile.fillEllipse(r.x - 4, r.y + 5, 16, 12, 'leaf-dark');
    tile.fillEllipse(r.x + 5, r.y + 7, 16, 12, 'leaf');
    tile.fillEllipse(r.x + 8, r.y + 8, 6, 3, 'leaf-light');
  });
}

function pictureSea() {
  return frame(21, 15, 2, (tile, r) => {
    tile.fillRect(r.x, r.y, r.width, 5, 'sky-light');
    tile.fillRect(r.x, r.y + 5, r.width, r.height - 5, 'sky');
    tile.hline(r.x + 2, r.y + 8, 5, 'sky-light');
    tile.hline(r.x + 10, r.y + 9, 5, 'sky-light');
    tile.fillPolygon([[r.x + 8, r.y + 1], [r.x + 13, r.y + 6], [r.x + 8, r.y + 6]], 'white');
    tile.fillPolygon([[r.x + 7, r.y + 3], [r.x + 7, r.y + 6], [r.x + 4, r.y + 6]], 'cloud');
    tile.fillRoundRect(r.x + 4, r.y + 6, 10, 2, 1, 'wood-dark');
  });
}

function picturePortrait() {
  return frame(12, 17, 1, (tile, r) => {
    tile.fillRect(r.x, r.y, r.width, r.height, 'concrete-light');
    tile.fillEllipse(r.x + 1, r.y + 2, 6, 6, 'skin-light');
    tile.fillEllipse(r.x + 1, r.y + 1, 6, 4, 'wood-dark');
    tile.fillRoundRect(r.x, r.y + 8, 8, r.height - 8, 3, 'cloth-blue');
    tile.fillRect(r.x + 3, r.y + 8, 2, 2, 'skin-mid');
  });
}

function pictureAbstract() {
  return frame(12, 14, 1, (tile, r) => {
    tile.fillRect(r.x, r.y, r.width, r.height, 'white');
    tile.fillRect(r.x, r.y, 3, 5, 'cloth-red');
    tile.fillRect(r.x + 3, r.y + 3, 4, 4, 'cloth-blue');
    tile.fillEllipse(r.x, r.y + 6, 3, 3, 'lamp');
    tile.hline(r.x + 3, r.y + 1, 4, 'ink');
    tile.hline(r.x, r.y + 8, 7, 'charcoal');
  });
}

function pictureVase() {
  return frame(12, 17, 1, (tile, r) => {
    tile.fillRect(r.x, r.y, r.width, r.height, 'concrete-light');
    tile.fillEllipse(r.x + 1, r.y + 5, 5, 7, 'cloth-red');
    tile.fillRect(r.x + 2, r.y + 3, 3, 3, 'cloth-red-dark');
    tile.fillEllipse(r.x, r.y + 1, 3, 3, 'leaf');
    tile.fillEllipse(r.x + 4, r.y, 3, 4, 'leaf-dark');
    tile.hline(r.x, r.y + r.height - 1, r.width, 'wood-light');
  });
}

function pictureMountains() {
  return frame(33, 17, 3, (tile, r) => {
    tile.fillRect(r.x, r.y, r.width, r.height, 'sky-light');
    tile.fillPolygon([[r.x + 2, r.y + r.height], [r.x + 8, r.y + 3], [r.x + 14, r.y + r.height]], 'slate');
    tile.fillPolygon([[r.x + 8, r.y + 3], [r.x + 10, r.y + 6], [r.x + 6, r.y + 6]], 'white');
    tile.fillPolygon([[r.x + 11, r.y + r.height], [r.x + 20, r.y + 5], [r.x + 28, r.y + r.height]], 'gray');
    tile.fillPolygon([[r.x + 20, r.y + 5], [r.x + 22, r.y + 8], [r.x + 18, r.y + 8]], 'white');
    tile.fillRect(r.x, r.y + r.height - 3, r.width, 3, 'leaf-dark');
    tile.fillEllipse(r.x + r.width - 5, r.y + 1, 3, 3, 'lamp');
  });
}

function picturePair() {
  const tile = new PixelCanvas(2 * tileWidth, 12);
  for (const [left, color] of [
    [2, 'cloth-blue'],
    [14, 'leaf'],
  ]) {
    solid(tile, left, 0, 8, 12, TONES.wood, 1);
    tile.fillRect(left + 1, 1, 6, 9, 'cloud');
    tile.fillRect(left + 1, 5, 6, 5, color);
    tile.hline(left + 1, 1, 6, 'sky-light');
    tile.fillEllipse(left + 4, 2, 2, 2, 'lamp');
  }
  return tile;
}

export const lobbyPictures = [
  { subject: 'picture-hills', draw: pictureHills },
  { subject: 'picture-sea', draw: pictureSea },
  { subject: 'picture-portrait', draw: picturePortrait },
  { subject: 'picture-abstract', draw: pictureAbstract },
  { subject: 'picture-vase', draw: pictureVase },
  { subject: 'picture-mountains', draw: pictureMountains },
  { subject: 'picture-pair', draw: picturePair },
];

export const lobbyProps = [
  { subject: 'side-table', draw: sideTable, lightUp: lightSideTable },
  { subject: 'coffee-table', draw: coffeeTable },
  { subject: 'armchair', draw: armchair },
  { subject: 'loveseat', draw: () => sofa(2, TONES.blue) },
  { subject: 'sofa', draw: () => sofa(3, TONES.red) },
  { subject: 'plant-small', draw: plantSmall },
  { subject: 'plant-tall', draw: plantTall },
  { subject: 'flower-vase', draw: flowerVase },
  { subject: 'flower-pot', draw: flowerPot },
  { subject: 'reception-desk', draw: receptionDesk },
  { subject: 'bench', draw: bench },
  { subject: 'floor-lamp', draw: floorLamp, lightUp: lightFloorLamp },
  { subject: 'notice-board', draw: noticeBoard },
  { subject: 'umbrella-stand', draw: umbrellaStand },
];

export const lobbyGroup = {
  name: 'lobby',
  draw() {
    return [...lobbyProps, ...lobbyPictures].flatMap(({ subject, draw, lightUp }) => {
      const day = draw();
      const night = toNight(day);
      lightUp?.(night);
      return [
        { id: `lobby/${subject}/day`, canvas: day },
        { id: `lobby/${subject}/night`, canvas: night },
      ];
    });
  },
};
