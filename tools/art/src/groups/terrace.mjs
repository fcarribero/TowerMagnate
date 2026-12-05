import { PixelCanvas } from '../canvas.mjs';
import { legend as officeLegend, propSprites } from './office.mjs';

// Terrace (a rooftop cafe and bar deck) props, placed by the client on top of the bare deck
// (units/terrace/empty_day). There are no walls, so every prop stands on the floor, and each has
// an ink outline so it reads against both the day and the night sky. Each has one look, `idle`.
// No prop draws a person. The sizes here must match InteriorSpecs.Terrace in
// apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

const legend = { ...officeLegend, e: 'dusk', n: 'night' };

function map(rows) {
  const width = rows[0].length;
  rows.forEach((row, index) => {
    if (row.length !== width) throw new Error(`ragged map row ${index}: ${row}`);
  });
  const canvas = new PixelCanvas(width, rows.length);
  canvas.drawMap(0, 0, rows, legend);
  return canvas;
}

function idle(canvas) {
  return { idle: canvas };
}

// An ink-outlined box with a one-pixel highlight along its top inside edge.
function box(canvas, x, y, w, h, fill, hi = null) {
  canvas.fillRect(x, y, w, h, 'ink');
  canvas.fillRect(x + 1, y + 1, w - 2, h - 2, fill);
  if (hi && h > 2) canvas.hline(x + 1, y + 1, w - 2, hi);
}

// Layer 0: the back of the deck, in front of the railing.

// A round table under a red and white parasol.
function parasolTable() {
  return idle(
    map([
      '........kk........',
      '......kkrrkk......',
      '....kkwrwrwrkk....',
      '..kkwrwrwrwrwrkk..',
      'kkkkkkkkkkkkkkkkkk',
      '........kvk.......',
      '........kvk.......',
      '........kvk.......',
      '........kvk.......',
      '........kvk.......',
      '..kllllllllllllk..',
      '..kkkkkkkkkkkkkk..',
      '........kvk.......',
      '........kvk.......',
      '........kvk.......',
      '........kvk.......',
      '........kvk.......',
      '........kvk.......',
      '......kgvvvvgk....',
      '......kkkkkkkk....',
    ]),
  );
}

// A bar counter with a few bottles on top and two stools beside it.
function barCounter() {
  const canvas = new PixelCanvas(26, 13);
  // Bottles.
  canvas.vline(2, 0, 1, 'ink');
  canvas.vline(2, 1, 2, 'glass');
  canvas.vline(5, 0, 1, 'ink');
  canvas.vline(5, 1, 2, 'cloth-red');
  canvas.vline(8, 0, 1, 'ink');
  canvas.vline(8, 1, 2, 'lamp');
  canvas.vline(11, 0, 1, 'ink');
  canvas.vline(11, 1, 2, 'cloth-blue');
  // The counter.
  box(canvas, 0, 3, 16, 10, 'wood', 'wood-light');
  for (let x = 4; x < 15; x += 4) canvas.vline(x, 6, 6, 'wood-dark');
  // Two stools.
  for (const x of [17, 22]) {
    box(canvas, x, 6, 4, 3, 'cloth-red', 'white');
    canvas.vline(x + 1, 9, 3, 'gray');
    canvas.vline(x + 2, 9, 3, 'ink');
    canvas.hline(x, 12, 4, 'ink');
  }
  return idle(canvas);
}

// A post with a string of lights hanging from an arm.
function stringLightPost() {
  const rows = [
    '.kkkkkkkkkkk',
    '.vggggggggsk',
    '.vkkkkkkkkkk',
    '.vk.kk.kk.kk',
    '.vk.Yy.Yy.Yy',
    '.vk.yy.yy.yy',
  ].map((row) => row.slice(0, 12));
  for (let y = 0; y < 12; y++) rows.push('.vk.........');
  rows.push('kvgk........', 'kkkk........');
  return idle(map(rows));
}

// An olive tree in a concrete pot.
function oliveTree() {
  const canvas = new PixelCanvas(14, 24);
  const inside = (x, y, rx, ry, cx, cy) => ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1;
  for (let y = 0; y < 12; y++) {
    for (let x = 0; x < 14; x++) {
      if (inside(x, y, 7, 6, 6.5, 5.5)) canvas.set(x, y, 'ink');
    }
  }
  for (let y = 0; y < 12; y++) {
    for (let x = 0; x < 14; x++) {
      if (!inside(x, y, 6, 5, 6.5, 5.5)) continue;
      let color = 'leaf';
      if (y < 6 && (x + y) % 4 === 0) color = 'silver';
      else if (x + y > 14 && (x + y) % 3 === 0) color = 'leaf-dark';
      canvas.set(x, y, color);
    }
  }
  // Trunk.
  canvas.vline(5, 12, 6, 'ink');
  canvas.vline(8, 12, 6, 'ink');
  canvas.vline(6, 12, 6, 'wood');
  canvas.vline(7, 12, 6, 'wood-dark');
  // Pot.
  canvas.fillRect(1, 18, 12, 2, 'ink');
  canvas.hline(2, 18, 10, 'concrete-light');
  canvas.fillRect(2, 20, 10, 4, 'ink');
  canvas.fillRect(3, 20, 8, 3, 'concrete');
  canvas.hline(3, 20, 8, 'concrete-light');
  canvas.hline(3, 22, 8, 'concrete-dark');
  return idle(canvas);
}

// A mushroom patio heater with a glowing element.
function patioHeater() {
  const rows = ['..kkkk..', '.kvvvgk.', 'kvvvvggk', 'kkkkkkkk', '..kYYk..', '..kyyk..', '...kk...'];
  for (let y = 0; y < 13; y++) rows.push('...kvgk.');
  rows.push('...kvgk.', '..kvvggk', '.kvvvggk', 'kkkkkkkk');
  return idle(map(rows.slice(0, 24)));
}

// A menu board on an A-frame easel.
function chalkboard() {
  const canvas = new PixelCanvas(10, 16);
  box(canvas, 0, 0, 10, 10, 'wood', 'wood-light');
  canvas.fillRect(2, 2, 6, 6, 'charcoal');
  canvas.hline(3, 3, 4, 'white');
  canvas.hline(3, 5, 3, 'cloud');
  canvas.hline(3, 7, 4, 'lamp');
  for (const [ink, wood] of [
    [1, 2],
    [8, 7],
  ]) {
    canvas.vline(ink, 10, 6, 'ink');
    canvas.vline(wood, 10, 5, 'wood');
  }
  canvas.hline(0, 15, 4, 'ink');
  canvas.hline(6, 15, 4, 'ink');
  return idle(canvas);
}

// Layer 1: the front of the deck.

// Two wooden chairs at a small round table.
function bistroSet() {
  return idle(
    map([
      '.kk..kkkkkkk..kk.',
      'kllk.kwwwwwk.kllk',
      'kook.kkkkkkk.kook',
      'kkkk...kvk...kkkk',
      'k..k...kvk...k..k',
      'k..k...kvk...k..k',
      'k..k..kkkkk..k..k',
    ]),
  );
}

// A wicker sofa with blue seat cushions and a red scatter cushion.
function outdoorSofa() {
  const canvas = new PixelCanvas(20, 9);
  box(canvas, 2, 0, 16, 5, 'cloth-blue', 'sky');
  box(canvas, 5, 1, 4, 3, 'cloth-red', 'white');
  box(canvas, 0, 3, 4, 5, 'wood', 'wood-light');
  box(canvas, 16, 3, 4, 5, 'wood', 'wood-light');
  box(canvas, 4, 4, 12, 4, 'cloth-blue', 'sky');
  canvas.vline(1, 8, 1, 'ink');
  canvas.vline(18, 8, 1, 'ink');
  return idle(canvas);
}

// A reclined lounger with a red and white striped pad.
function loungeChair() {
  return idle(
    map([
      '.........kkk..',
      '........krwrk.',
      '.......krwrk..',
      '......krwrk...',
      'kkkkkkkrwrkk..',
      'krwrwrwrwrk...',
      'kkkkkkkkkkk...',
      'kd......kd....',
    ]),
  );
}

// A planter box with flowers.
function planterBox() {
  return idle(
    map([
      '..r..y..r..y..',
      '.LrLLyLLrLLyL.',
      'kLDLLDLLDLLDLk',
      'kkkkkkkkkkkkkk',
      'kooooooooooook',
      'kddddddddddddk',
      'kkkkkkkkkkkkkk',
    ]),
  );
}

// A bucket of bottles on a folding stand.
function iceBucket() {
  return idle(
    map([
      '..k.k..',
      '.kGkGk.',
      'kkkkkkk',
      'kvvvvvk',
      'kvwvvgk',
      '.kvvgk.',
      '.kkkkk.',
      '..kgk..',
      '..kgk..',
      '.kg.gk.',
      'kg...gk',
      'kk...kk',
    ]),
  );
}

// An ottoman with two cushions on top.
function cushions() {
  const canvas = new PixelCanvas(10, 6);
  box(canvas, 0, 2, 10, 4, 'cloth-blue', 'sky');
  box(canvas, 1, 0, 4, 3, 'cloth-red', 'white');
  box(canvas, 5, 0, 4, 3, 'lamp', 'lamp-glow');
  return idle(canvas);
}

// A small lit lantern.
function lantern() {
  return idle(map(['..k..', '.kkk.', 'kYYYk', 'kYyYk', 'kyyyk', 'kkkkk']));
}

export function terraceProps() {
  return {
    'parasol-table': parasolTable(),
    'bar-counter': barCounter(),
    'string-light-post': stringLightPost(),
    'olive-tree': oliveTree(),
    'patio-heater': patioHeater(),
    chalkboard: chalkboard(),
    'bistro-set': bistroSet(),
    'outdoor-sofa': outdoorSofa(),
    'lounge-chair': loungeChair(),
    'planter-box': planterBox(),
    'ice-bucket': iceBucket(),
    cushions: cushions(),
    lantern: lantern(),
  };
}

export const terraceGroup = {
  name: 'terrace',
  draw() {
    return propSprites('terrace', terraceProps(), []);
  },
};
