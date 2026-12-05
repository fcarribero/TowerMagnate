import { PixelCanvas } from '../canvas.mjs';
import { legend as officeLegend, propSprites } from './office.mjs';

// Helipad props, placed by the client on top of the bare pad (units/helipad/empty_day). The pad
// is a raised concrete slab with lamp stripes, so the props on it are small and the middle stays
// clear for the helicopter, which arrives as its own event and is never drawn here. The edges of
// the deck hold the taller gear. There are no walls, so every prop stands on the floor, and each
// has an ink outline so it reads against both the day and the night sky. Each has one look,
// `idle`. No prop draws a person. The sizes here must match
// InteriorSpecs.Helipad in apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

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

// On the pad (layer 1, at most 4 tall).

function landingLight() {
  return idle(map(['.kkk.', 'kYyYk', 'kkkkk']));
}

function tieDown() {
  return idle(map(['.kk.', 'k..k', 'kkkk']));
}

// A yellow wheel chock.
function chock() {
  return idle(map(['....kk', '..kkyk', 'kkyyyk', 'kkkkkk']));
}

// A small traffic cone.
function cone() {
  return idle(map(['.kk.', 'krrk', 'kwwk', 'kkkk']));
}

function markerLight() {
  return idle(map(['kYk', 'kkk']));
}

// A drain grate.
function drain() {
  return idle(map(['kkkkkk', 'ksgsgk', 'kkkkkk']));
}

// On the edges of the deck (layer 0).

// A windsock on a pole.
function windsockPole() {
  const rows = ['.kk....', 'kyyk...', '.kk....', '.vkkkkk', '.vkrrwk', '.vkwwrk', '.vkkkk.'];
  for (let y = 0; y < 15; y++) rows.push('.vk....');
  rows.push('kvgk...', 'kkkk...');
  return idle(map(rows));
}

// A floodlight on a mast.
function floodlightMast() {
  const rows = ['kkkkkk.', 'kYyYyk.', 'kkkkkk.'];
  for (let y = 0; y < 16; y++) rows.push('..kvk..');
  rows.push('.kvgsk.', 'kvvgggk', 'kkkkkkk');
  return idle(map(rows));
}

// A wall-less fire extinguisher cabinet on a post.
function fireExtinguisher() {
  return idle(
    map([
      'kkkkkk',
      'krrrrk',
      'krsgrk',
      'krsgrk',
      'krsgrk',
      'krrrrk',
      'kkkkkk',
      '..kgk.',
      '..kgk.',
      'kkkkkk',
    ]),
  );
}

// A narrow fuel pump.
function fuelPump() {
  return idle(
    map([
      '.kkkk.',
      'kYYYYk',
      'kkkkkk',
      'kvrrrk',
      'kvrrrk',
      'kvwwrk',
      'kvrrrk',
      'kvrrrk',
      'kvrrrk',
      'kkkkkk',
      'kggggk',
      'kkkkkk',
    ]),
  );
}

export function helipadProps() {
  return {
    'landing-light': landingLight(),
    'tie-down': tieDown(),
    chock: chock(),
    cone: cone(),
    'marker-light': markerLight(),
    drain: drain(),
    'windsock-pole': windsockPole(),
    'floodlight-mast': floodlightMast(),
    'fire-extinguisher': fireExtinguisher(),
    'fuel-pump': fuelPump(),
  };
}

export const helipadGroup = {
  name: 'helipad',
  draw() {
    return propSprites('helipad', helipadProps(), []);
  },
};
