import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { toNight } from '../night.mjs';
import { TONES, solid } from '../units/fittings.mjs';

const { tileWidth } = metrics;

// Props that stand on the parapet of a roof with nothing built above it. Each
// sprite is a whole number of tiles wide and its bottom row rests on the
// parapet. The client picks and places them (see rooftopPlan.ts).

// Flat tones, light from the upper left, no outlines. Every sprite rests on its bottom row.

const metal = TONES.steel;
const concrete = TONES.stone;

function fan(tile, left, top) {
  tile.fillEllipse(left, top, 7, 7, 'slate');
  tile.fillEllipse(left + 1, top + 1, 5, 5, 'charcoal');
  tile.hline(left + 1, top + 3, 5, 'gray');
  tile.vline(left + 3, top + 1, 5, 'gray');
  tile.fillRect(left + 3, top + 3, 1, 1, 'silver');
}

function vent() {
  const tile = new PixelCanvas(tileWidth, 9);
  solid(tile, 1, 0, 10, 3, TONES.steel, 1);
  tile.hline(2, 0, 8, 'white');
  solid(tile, 2, 3, 8, 6, TONES.steel, 1);
  for (const y of [4, 6]) tile.hline(3, y, 6, 'slate');
  tile.vline(9, 3, 5, 'gray-dark');
  return tile;
}

function antenna() {
  const tile = new PixelCanvas(tileWidth, 27);
  tile.fillRect(5, 1, 2, 24, 'gray');
  tile.vline(5, 1, 24, 'silver');
  tile.hline(2, 6, 8, 'gray');
  tile.hline(3, 12, 6, 'gray');
  tile.hline(1, 18, 10, 'silver');
  tile.hline(2, 6, 3, 'silver');
  tile.hline(3, 12, 2, 'silver');
  tile.fillRect(4, 0, 3, 1, 'slate');
  solid(tile, 1, 22, 10, 5, TONES.steel, 1);
  tile.hline(3, 24, 6, 'slate');
  return tile;
}

function lightAntenna(tile) {
  tile.hline(4, 0, 3, 'lamp');
  tile.set(5, 0, 'lamp-glow');
  tile.hline(4, 1, 3, 'lamp-glow');
}

function stack() {
  const tile = new PixelCanvas(tileWidth, 17);
  solid(tile, 2, 3, 8, 14, concrete, 1);
  tile.vline(3, 4, 12, 'concrete-light');
  solid(tile, 0, 0, 12, 4, concrete, 1);
  tile.hline(1, 0, 10, 'cloud');
  tile.hline(3, 9, 6, 'concrete-dark');
  tile.hline(3, 12, 6, 'concrete-dark');
  return tile;
}

function airConditioner() {
  const tile = new PixelCanvas(2 * tileWidth, 14);
  solid(tile, 0, 1, 24, 13, metal, 2);
  tile.hline(1, 1, 22, 'white');
  fan(tile, 2, 4);
  fan(tile, 11, 4);
  for (const x of [20, 22]) tile.vline(x, 4, 7, 'silver');
  tile.fillRect(2, 12, 2, 2, 'slate');
  tile.fillRect(20, 12, 2, 2, 'slate');
  return tile;
}

function airConditionerBank() {
  const tile = new PixelCanvas(3 * tileWidth, 14);
  solid(tile, 0, 1, 36, 13, metal, 2);
  tile.hline(1, 1, 34, 'white');
  tile.vline(17, 3, 10, 'gray-dark');
  tile.vline(18, 3, 10, 'silver');
  fan(tile, 4, 4);
  fan(tile, 23, 4);
  for (const x of [13, 32]) tile.vline(x, 4, 7, 'silver');
  tile.fillRect(2, 12, 2, 2, 'slate');
  tile.fillRect(32, 12, 2, 2, 'slate');
  return tile;
}

function waterTank() {
  const tile = new PixelCanvas(2 * tileWidth, 24);
  tile.fillPolygon([[8, 3], [16, 0], [16, 0], [18, 3], [20, 4], [4, 4]], 'wood-dark');
  tile.fillPolygon([[4, 4], [8, 1], [14, 1], [18, 4]], 'wood');
  tile.hline(8, 1, 6, 'wood-light');
  solid(tile, 3, 4, 18, 13, TONES.wood, 1);
  tile.vline(5, 5, 11, 'wood-light');
  tile.vline(9, 5, 11, 'wood-light');
  tile.vline(14, 5, 11, 'wood-dark');
  for (const y of [7, 12]) tile.hline(3, y, 18, 'slate');
  for (const x of [5, 18]) tile.fillRect(x, 17, 2, 7, 'slate');
  tile.hline(5, 19, 14, 'gray');
  tile.hline(5, 23, 14, 'slate');
  tile.vline(11, 17, 6, 'silver');
  return tile;
}

function satelliteDish() {
  const tile = new PixelCanvas(2 * tileWidth, 17);
  tile.fillEllipse(2, 0, 15, 12, 'gray');
  tile.fillEllipse(3, 1, 13, 10, 'silver');
  tile.fillEllipse(5, 3, 9, 6, 'cloud');
  tile.fillEllipse(6, 4, 4, 3, 'white');
  tile.fillRect(15, 5, 2, 3, 'slate');
  tile.vline(16, 3, 3, 'charcoal');
  tile.set(17, 3, 'cloth-red');
  tile.fillPolygon([[7, 11], [9, 11], [12, 17], [4, 17]], 'gray');
  tile.fillRect(6, 15, 8, 2, 'slate');
  tile.hline(6, 15, 8, 'silver');
  return tile;
}

function penthouse() {
  const tile = new PixelCanvas(3 * tileWidth, 20);
  solid(tile, 0, 3, 36, 17, concrete, 1);
  solid(tile, 0, 0, 36, 4, concrete, 1);
  tile.hline(1, 0, 34, 'cloud');
  tile.fillRect(21, 8, 9, 12, 'wood-dark');
  tile.fillRect(22, 9, 7, 11, 'wood');
  tile.vline(22, 9, 11, 'wood-light');
  tile.fillRect(27, 14, 1, 3, 'lamp');
  solid(tile, 4, 8, 9, 6, [ 'sky-light', 'glass', 'sky' ], 1);
  tile.vline(8, 9, 4, 'cloud');
  tile.hline(3, 14, 11, 'concrete-dark');
  return tile;
}

export const rooftopProps = [
  { subject: 'vent', draw: vent },
  { subject: 'antenna', draw: antenna, lightUp: lightAntenna },
  { subject: 'stack', draw: stack },
  { subject: 'air-conditioner', draw: airConditioner },
  { subject: 'dish', draw: satelliteDish },
  { subject: 'water-tank', draw: waterTank },
  { subject: 'air-conditioner-bank', draw: airConditionerBank },
  { subject: 'penthouse', draw: penthouse },
];

export const rooftopGroup = {
  name: 'rooftop',
  draw() {
    return rooftopProps.flatMap(({ subject, draw, lightUp }) => {
      const day = draw();
      const night = toNight(day);
      lightUp?.(night);
      return [
        { id: `rooftop/${subject}/day`, canvas: day },
        { id: `rooftop/${subject}/night`, canvas: night },
      ];
    });
  },
};
