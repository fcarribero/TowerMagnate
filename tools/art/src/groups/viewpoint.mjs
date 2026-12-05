import { PixelCanvas } from '../canvas.mjs';
import { legend as officeLegend, propSprites } from './office.mjs';

// Viewpoint (the open rooftop deck) props, placed by the client on top of the bare deck
// (units/viewpoint/empty_day). There are no walls, so every prop stands on the floor, and each
// has an ink outline so it reads against both the day and the night sky. Each has one look,
// `idle`. No prop draws a person. The sizes here must match
// InteriorSpecs.Viewpoint in apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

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

// Layer 0: the back of the deck, in front of the railing.

// A coin-operated viewer: a binocular head on a post over a red coin box.
function binoculars() {
  return idle(
    map([
      '.kkkkkkk.',
      'kvvvvvggk',
      'kcckvkcck',
      'kcckvkcck',
      '.kkkkkkk.',
      '..kvgsk..',
      '..kvgsk..',
      '.kkkkkkk.',
      '.kryyrrk.',
      '.krrrrrk.',
      '.kkkkkkk.',
      '.kvgggsk.',
      'kvgggggsk',
      'kkkkkkkkk',
    ]),
  );
}

// A brass tube on a wooden tripod.
function telescope() {
  const head = map([
    '.........kkkk.',
    '........kvwwsk',
    '.......kvvgsk.',
    '......kvvgsk..',
    '.....kvvgsk...',
    '....kvvgsk....',
    '...kvvgsk.....',
    '..kvvgsk......',
    '..kkkkk.......',
    '....kssk......',
    '....kgsk......',
    '....kssk......',
  ]);
  const canvas = new PixelCanvas(14, 20);
  canvas.stamp(head, 0, 0);
  for (let y = 12; y < 20; y++) {
    const step = Math.round(((y - 12) * 4) / 7);
    canvas.set(5 - step, y, 'wood');
    canvas.set(6, y, 'wood-dark');
    canvas.set(6 + step, y, 'wood-dark');
  }
  return idle(canvas);
}

// A palm in a pot.
function pottedPalm() {
  return idle(
    map([
      '..kk...kk.kk..',
      '.kLLkkkLLkLLk.',
      'kLDLLkLLDLLLLk',
      '.kkLLLkDLLLkk.',
      '..kLLkkDkkLLk.',
      '.kLDk.kdk.kDLk',
      '.kk...kdk...kk',
      '.....kodk.....',
      '.....kodk.....',
      '.....kodk.....',
      '.....kodk.....',
      '.....kodk.....',
      '.....kodk.....',
      '.....kodk.....',
      '..kkkkkkkkkk..',
      '.kllllllllllk.',
      '.kkkkkkkkkkkk.',
      '..kloooooodk..',
      '..kloooooodk..',
      '..kooooooodk..',
      '..kodddddddk..',
      '...kkkkkkkk...',
    ]),
  );
}

// A tall lamp post with a lit lamp.
function lampPost() {
  const rows = ['.kkk.', 'kYYYk', 'kYyYk', 'kyyyk', '.kkk.'];
  for (let y = 0; y < 16; y++) rows.push('.kvk.');
  rows.push('.kgk.', 'kvgsk', 'kkkkk');
  return idle(map(rows));
}

// An information board with a drawing of the skyline.
function infoSign() {
  return idle(
    map([
      'kkkkkkkkkkkkkk',
      'kooooooooooook',
      'koSSSSSSSSSSok',
      'koSSSSSSyySSok',
      'koSSSSsSSSSSok',
      'koSSsSsSSSsSok',
      'koSssssSSsssok',
      'kossssssssssok',
      'kossssssssssok',
      'kossssssssssok',
      'kooooooooooook',
      'kkkkkkkkkkkkkk',
      '..kdk....kdk..',
      '..kdk....kdk..',
      '..kdk....kdk..',
      '..kdk....kdk..',
    ]),
  );
}

// A flag pole with a red and white pennant.
function flagPole() {
  const rows = ['.kk.......', 'kyyk......', '.kk.......'];
  rows.push('.vkkkkkkkk', '.vkrrrrrrk', '.vkwwwwwwk', '.vkrrrrrrk', '.vkkkkkkkk');
  for (let y = 0; y < 14; y++) rows.push('.vk.......');
  rows.push('kvgk......', 'kkkk......');
  return idle(map(rows));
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

// A snack kiosk: striped awning, a shelf of goods and a wooden counter.
function kiosk() {
  const canvas = new PixelCanvas(18, 20);
  canvas.hline(1, 0, 16, 'ink');
  for (let y = 1; y <= 2; y++) {
    canvas.set(0, y, 'ink');
    canvas.set(17, y, 'ink');
    for (let x = 1; x < 17; x++) canvas.set(x, y, x % 2 === 1 ? 'white' : 'cloth-red');
  }
  canvas.hline(0, 3, 18, 'ink');
  canvas.vline(0, 4, 16, 'ink');
  canvas.vline(17, 4, 16, 'ink');
  canvas.vline(1, 4, 16, 'wood-dark');
  canvas.vline(16, 4, 16, 'wood-dark');
  canvas.fillRect(2, 4, 14, 8, 'charcoal');
  canvas.hline(2, 7, 14, 'slate');
  canvas.drawMap(3, 5, ['y.r.b..w.y.r', 'y.r.b..w.y.r'], legend);
  canvas.hline(0, 12, 18, 'ink');
  canvas.hline(1, 13, 16, 'wood-light');
  canvas.hline(1, 14, 16, 'wood');
  canvas.fillRect(2, 15, 14, 4, 'wood');
  canvas.fillRect(2, 15, 14, 1, 'wood-dark');
  canvas.fillRect(5, 16, 8, 2, 'ink');
  canvas.fillRect(6, 16, 6, 1, 'white');
  canvas.hline(1, 19, 16, 'ink');
  return idle(canvas);
}

// Layer 1: the front of the deck.

// A park bench with a slatted back.
function bench() {
  return idle(
    map([
      '.kkkkkkkkkkkkkkkk.',
      'kllllllllllllllllk',
      'kooooooooooooooook',
      '.kkkkkkkkkkkkkkkk.',
      'kkllllllllllllllkk',
      'kdoooooooooooooodk',
      'kkkkkkkkkkkkkkkkkk',
      '.kg............gk.',
      '.kg............gk.',
    ]),
  );
}

// A striped lounger.
function deckChair() {
  return idle(
    map([
      '........kkk.',
      '.......kbwk.',
      '......kbwbk.',
      '.....kbwbk..',
      '..kkkkbwbkk.',
      'kbwbwbwbwbk.',
      'kkkkkkkkkkk.',
      'kd.......kd.',
      'kd.......kd.',
    ]),
  );
}

// A planter box with a hedge of shrubs.
function planter() {
  return idle(
    map([
      '..kkk..kkkk.kk..',
      '.kLLLkkLLLLkLLk.',
      'kLLDLLLLDLLLLDLk',
      'kLDLLLDLLLLDLLLk',
      'kkkkkkkkkkkkkkkk',
      'kllllllllllllllk',
      'kooooooooooooook',
      'kkkkkkkkkkkkkkkk',
    ]),
  );
}

// Two flower pots.
function flowerPots() {
  return idle(map(['..r....y.', '.rwr..yYy', '..L....L.', 'kkkkk.kkk', 'koook.kok', 'kkkkk.kkk']));
}

function trashBin() {
  return idle(map(['kkkkk', 'ksssk', 'kvgsk', 'kvgsk', 'kvgsk', 'kvgsk', 'kgggk', 'kkkkk']));
}

// A stone bird bath: a basin of water on a pedestal.
function birdBath() {
  return idle(
    map([
      '.kkkkkk.',
      'kSSwSBBk',
      'kvvvvggk',
      '.kkkkkk.',
      '..kvgk..',
      '..kvgk..',
      '..kvgk..',
      '.kvvggk.',
      'kvvvgggk',
      'kkkkkkkk',
    ]),
  );
}

// A round table under a red and white parasol.
function parasolTable() {
  return idle(
    map([
      '.......kk.......',
      '.....kkrrkk.....',
      '...kkwrwrwrkk...',
      '.kkwrwrwrwrwrkk.',
      'kkkkkkkkkkkkkkkk',
      '.......vk.......',
      '.......vk.......',
      '.......vk.......',
      '.......vk.......',
      '.......vk.......',
      '..kwwwwwwwwwwk..',
      '..kkkkkkkkkkkk..',
      '.......kk.......',
      '.....kkkkkk.....',
    ]),
  );
}

export function viewpointProps() {
  return {
    binoculars: binoculars(),
    telescope: telescope(),
    'potted-palm': pottedPalm(),
    'lamp-post': lampPost(),
    'info-sign': infoSign(),
    'flag-pole': flagPole(),
    'string-light-post': stringLightPost(),
    kiosk: kiosk(),
    bench: bench(),
    'deck-chair': deckChair(),
    planter: planter(),
    'flower-pots': flowerPots(),
    'trash-bin': trashBin(),
    'bird-bath': birdBath(),
    'parasol-table': parasolTable(),
  };
}

export const viewpointGroup = {
  name: 'viewpoint',
  draw() {
    return propSprites('viewpoint', viewpointProps(), []);
  },
};
