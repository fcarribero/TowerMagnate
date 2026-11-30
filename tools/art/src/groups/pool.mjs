import { PixelCanvas } from '../canvas.mjs';
import { legend, propSprites } from './office.mjs';

// Rooftop pool props, placed by the client on top of the bare open deck
// (units/rooftop-pool/empty_day): deck furniture beside the basin and floats and a ladder in the
// water. Every prop has one look, `idle`. Nobody is drawn in a prop; swimmers walk in as people.
// The sizes here must match apps/web/src/render/interior/rooftopPool.ts.

function map(rows) {
  const width = rows[0].length;
  rows.forEach((row, index) => {
    if (row.length !== width) throw new Error(`pool prop row ${index} is ${row.length} wide, not ${width}`);
  });
  const canvas = new PixelCanvas(width, rows.length);
  canvas.drawMap(0, 0, rows, legend);
  return canvas;
}

function idle(canvas) {
  return { idle: canvas };
}

// Deck, in front.

// A sun lounger seen from the side: raised back at the left, a white pad with a blue stripe.
function lounger() {
  return idle(
    map([
      '.kk.............',
      'kwwk............',
      'kwwwk...........',
      'kwbwwkkkkkkkkkkk',
      'kwwbwwwwwwwwwwCk',
      '.k............k.',
    ]),
  );
}

// A folding deck chair with a blue canvas seat.
function deckChair() {
  return idle(
    map([
      'kbk......',
      'kbbk.....',
      'kbbbk....',
      'okbbbbbbk',
      '.o.kkk.o.',
      '.o.....o.',
      '..o...o..',
      '..o...o..',
      '.dd...dd.',
    ]),
  );
}

// A small table with a drink on it.
function sideTable() {
  return idle(
    map(['.wu..', '.uu..', 'lllll', 'kkkkk', 'd...d', 'd...d', 'dd.dd']),
  );
}

function cooler() {
  return idle(
    map([
      '.kkkkkk.',
      'kwwwwwwk',
      'kkkkkkkk',
      'krrrrrrk',
      'krwwwrrk',
      'kkkkkkkk',
    ]),
  );
}

// A bar cart: bottles on top, glasses on the lower shelf, two wheels.
function barCart() {
  return idle(
    map([
      '.k..k..k..',
      '.L..u..y..',
      '.L..u..y..',
      'llllllllll',
      'oooooooooo',
      'v.CC.....v',
      'llllllllll',
      'v........v',
      '.kk....kk.',
    ]),
  );
}

// Deck, at the back.

// A striped parasol on a pole with a round base.
function parasol() {
  return idle(
    map([
      '....kkkkkk....',
      '..kkrrwwrrkk..',
      '.krrwwrrwwrrk.',
      'krrwwrrrrwwrrk',
      'kkkkkkkkkkkkkk',
      '......vk......',
      '......vk......',
      '......vk......',
      '......vk......',
      '......vk......',
      '......vk......',
      '......vk......',
      '......vk......',
      '......vk......',
      '......vk......',
      '......vk......',
      '......vk......',
      '......vk......',
      '......vk......',
      '......vk......',
      '...kggggggk...',
      '...kkkkkkkk...',
    ]),
  );
}

// A lifeguard chair: a striped backrest, a seat high up on legs and a ladder.
function lifeguardChair() {
  const canvas = new PixelCanvas(12, 22);
  canvas.drawMap(
    0,
    0,
    ['kkkkk', 'krrrk', 'kwwwk', 'krrrk', 'kwwwk', 'kkkkkkkkkkkk', 'llllllllllll', 'oooooooooooo'].map(
      (row) => row.padEnd(12, '.'),
    ),
    legend,
  );
  canvas.vline(1, 8, 13, 'silver');
  canvas.vline(6, 8, 13, 'silver');
  canvas.hline(1, 12, 6, 'silver');
  canvas.hline(1, 17, 6, 'silver');
  canvas.vline(9, 8, 13, 'silver');
  canvas.vline(11, 8, 13, 'silver');
  [10, 13, 16, 19].forEach((y) => canvas.hline(9, y, 3, 'silver'));
  [1, 6, 9, 11].forEach((x) => canvas.set(x, 21, 'ink'));
  return idle(canvas);
}

// A potted palm: fronds on a short trunk in a terracotta pot.
function pottedPalm() {
  return idle(
    map([
      '..D..LL..D..',
      '.DLL.LL.LLD.',
      'DLLLLLLLLLLD',
      '.DDLLDDLLDD.',
      '...DLLLLD...',
      '..DL.od.LD..',
      '.D...od...D.',
      '.....od.....',
      '.....od.....',
      '.....od.....',
      '.....od.....',
      '.....od.....',
      '..kkkkkkkk..',
      '..klllooodk.',
      '..klooooodk.',
      '..koooooodk.',
      '...kooooddk.',
      '....kkkkkk..',
    ]),
  );
}

// An outdoor shower: a head on top, a valve and a drain plate.
function showerPost() {
  const rows = ['.vvv.', '.kvk.'];
  for (let index = 0; index < 12; index++) rows.push(index === 6 ? 'bkvk.' : '.kvk.');
  rows.push('kvvvk', 'kkkkk');
  return idle(map(rows));
}

// Towels folded on a rack: a stack on top and a shelf below.
function towelStand() {
  return idle(
    map([
      '.rrrrr.',
      'kwwwwwk',
      'kbbbbbk',
      'kwwwwwk',
      'lllllll',
      'd.....d',
      'dCCCCCd',
      'ddddddd',
      'd.....d',
      'd.....d',
    ]),
  );
}

function planter() {
  return idle(
    map([
      '.L.L..L.L.',
      'DLLLLLLLLD',
      'kllllllllk',
      'kooooooook',
      'kkkkkkkkkk',
    ]),
  );
}

// In the pool: short props that sit on the water, with their lower rows under it.

function poolRing() {
  return idle(
    map(['..kkkk..', '.krwwrk.', 'krBBBBrk', '.SSSSSS.']),
  );
}

// A flamingo float in orange and red, neck up at the left.
function flamingoFloat() {
  return idle(
    map([
      '.kk.........',
      'kuuk........',
      '.kuk........',
      '.kuwuuuuuuk.',
      'kuuuuurrrrrk',
      'SSSSSSSSSSSS',
    ]),
  );
}

// A rubber duck float facing left.
function duckFloat() {
  return idle(
    map(['.kk.....', 'kyyk..ky', 'uyyyyyyk', '.kyYyyyk', 'SSSSSSSS']),
  );
}

// A chrome ladder on the edge of the basin, over the coping and into the water.
function poolLadder() {
  return idle(
    map([
      '.kkkkk.',
      'kvwwwvk',
      'kv...vk',
      'kvkkkvk',
      'kv...vk',
      'kvkkkvk',
    ]),
  );
}

export function poolProps() {
  return {
    lounger: lounger(),
    'deck-chair': deckChair(),
    'side-table': sideTable(),
    cooler: cooler(),
    'bar-cart': barCart(),
    parasol: parasol(),
    'lifeguard-chair': lifeguardChair(),
    'potted-palm': pottedPalm(),
    'shower-post': showerPost(),
    'towel-stand': towelStand(),
    planter: planter(),
    'pool-ring': poolRing(),
    'flamingo-float': flamingoFloat(),
    'duck-float': duckFloat(),
    'pool-ladder': poolLadder(),
  };
}

export const poolGroup = {
  name: 'pool',
  draw() {
    return propSprites('pool', poolProps(), []);
  },
};
