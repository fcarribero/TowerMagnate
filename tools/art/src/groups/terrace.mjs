import { TONES, solid } from '../units/fittings.mjs';
import { propSprites } from './office.mjs';
import { blade, dome, idle, rect, sprite, stroke } from './pool.mjs';

// Terrace (a rooftop cafe and bar deck) props, placed by the client on top of the bare deck
// (units/terrace/empty_day). There are no walls, so every prop stands on the floor. Each has one
// look, `idle`, and three variants. Flat tones, light from the upper left, no outlines. Lamps and
// lanterns are drawn lit. No prop draws a person. The sizes here must match
// InteriorSpecs.Terrace in apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

const three = (a, b, c) => [idle(a()), idle(b()), idle(c())];

// A parasol over a round table. The viewpoint group draws the same prop at its own size.
export function parasolTableCanvas(width, height, style) {
  const c = sprite(width, height);
  const canopy = Math.round(height * 0.34);
  const mid = Math.floor(width / 2);
  const tableTop = height - Math.round(height * 0.3);
  if (style === 0) {
    dome(c, 0, 0, width, canopy, (x) => (Math.floor(x / 3) % 2 === 0 ? 'cloth-red' : 'white'));
    rect(c, 0, canopy - 1, width, 1, 'cloth-red-dark');
  } else if (style === 1) {
    c.fillPolygon([[mid, 0], [width, canopy - 1], [0, canopy - 1]], 'sky-light');
    c.fillPolygon([[mid, 0], [mid + 4, 0], [width, canopy - 1], [mid + 4, canopy - 1]], 'sky');
    c.fillPolygon([[mid, 0], [mid - 4, 0], [0, canopy - 1], [mid - 4, canopy - 1]], 'white');
    rect(c, 0, canopy - 1, width, 1, 'cloth-blue');
    for (let x = 1; x < width; x += 4) rect(c, x, canopy, 2, 1, 'cloth-blue');
  } else {
    c.fillRoundRect(0, 1, width, canopy - 1, 3, 'mustard');
    c.fillRoundRect(0, 1, width, 2, 1, 'mustard-light');
    for (let x = 1; x < width - 1; x += 3) c.fillEllipse(x, canopy - 2, 3, 3, 'mustard-dark');
    rect(c, mid - 1, 0, 2, 1, 'wood-dark');
  }
  rect(c, mid - 1, canopy, 2, tableTop - canopy, style === 2 ? 'wood' : 'silver');
  rect(c, mid - 1, canopy, 1, tableTop - canopy, style === 2 ? 'wood-light' : 'white');
  const tableWidth = Math.round(width * 0.72);
  const tableLeft = mid - Math.floor(tableWidth / 2);
  const tones = [TONES.paper, TONES.wood, TONES.steel][style];
  solid(c, tableLeft, tableTop, tableWidth, 2, tones, 1);
  rect(c, mid - 1, tableTop + 2, 2, height - tableTop - 4, tones[2]);
  solid(c, mid - 5, height - 2, 10, 2, TONES.stone, 1);
  return c;
}

function bistroWicker() {
  const c = sprite(26, 11);
  c.fillEllipse(8, 0, 10, 3, 'wood-light');
  rect(c, 8, 1, 10, 1, 'wood');
  rect(c, 12, 3, 2, 6, 'wood-dark');
  solid(c, 9, 9, 8, 2, TONES.wood, 1);
  for (const x of [0, 21]) {
    solid(c, x, 3, 5, 3, TONES.mustard, 1);
    rect(c, x + (x === 0 ? 0 : 4), 1, 1, 6, 'mustard-dark');
    rect(c, x, 6, 1, 5, 'wood-dark');
    rect(c, x + 4, 6, 1, 5, 'wood-dark');
  }
  return c;
}

function bistroMetal() {
  const c = sprite(26, 11);
  solid(c, 7, 0, 12, 2, TONES.steel, 1);
  rect(c, 8, 0, 10, 1, 'white');
  rect(c, 12, 2, 2, 7, 'gray');
  c.fillEllipse(8, 9, 10, 2, 'slate');
  for (const x of [1, 20]) {
    c.fillEllipse(x, 4, 5, 2, 'cloth-red');
    rect(c, x, 4, 5, 1, 'cloth-red-light');
    rect(c, x + 1, 6, 1, 5, 'silver');
    rect(c, x + 3, 6, 1, 5, 'gray');
  }
  return c;
}

function bistroBench() {
  const c = sprite(26, 11);
  solid(c, 3, 0, 20, 3, TONES.wood, 1);
  rect(c, 4, 1, 18, 1, 'wood-dark');
  rect(c, 3, 3, 2, 8, 'wood-dark');
  rect(c, 21, 3, 2, 8, 'wood-dark');
  rect(c, 0, 5, 3, 2, 'cloth-blue');
  rect(c, 23, 5, 3, 2, 'cloth-blue');
  rect(c, 0, 7, 3, 4, 'cloth-blue-dark');
  rect(c, 23, 7, 3, 4, 'cloth-blue-dark');
  rect(c, 8, 4, 2, 2, 'white');
  rect(c, 15, 4, 3, 2, 'lamp');
  return c;
}

function sofaWicker() {
  const c = sprite(30, 14);
  solid(c, 3, 1, 24, 7, TONES.wood, 2);
  solid(c, 0, 5, 5, 8, TONES.wood, 2);
  solid(c, 25, 5, 5, 8, TONES.wood, 2);
  solid(c, 5, 7, 20, 4, TONES.wood, 1);
  for (let x = 6; x < 24; x += 3) rect(c, x, 2, 1, 5, 'wood-dark');
  solid(c, 5, 6, 9, 4, TONES.paper, 2);
  solid(c, 15, 6, 10, 4, TONES.paper, 2);
  solid(c, 7, 2, 6, 4, TONES.blue, 2);
  rect(c, 3, 13, 3, 1, 'wood-dark');
  rect(c, 24, 13, 3, 1, 'wood-dark');
  return c;
}

function sofaRound() {
  const c = sprite(30, 14);
  solid(c, 4, 0, 22, 9, TONES.navy, 4);
  c.fillEllipse(0, 4, 7, 9, 'navy');
  c.fillEllipse(23, 4, 7, 9, 'navy');
  c.fillEllipse(1, 4, 3, 4, 'navy-light');
  solid(c, 6, 6, 18, 5, TONES.mustard, 2);
  rect(c, 15, 7, 1, 3, 'mustard-dark');
  solid(c, 8, 2, 5, 4, TONES.mustard, 2);
  rect(c, 6, 12, 3, 2, 'wood-dark');
  rect(c, 21, 12, 3, 2, 'wood-dark');
  return c;
}

function sofaPallet() {
  const c = sprite(30, 14);
  solid(c, 0, 8, 30, 3, TONES.wood, 1);
  for (let x = 4; x < 28; x += 8) rect(c, x, 9, 4, 1, 'wood-dark');
  rect(c, 1, 11, 4, 3, 'wood-dark');
  rect(c, 25, 11, 4, 3, 'wood-dark');
  solid(c, 1, 5, 28, 4, TONES.paper, 2);
  solid(c, 0, 0, 30, 5, TONES.wood, 1);
  rect(c, 1, 2, 28, 1, 'wood-dark');
  solid(c, 4, 1, 7, 5, TONES.red, 2);
  solid(c, 20, 1, 7, 5, TONES.mustard, 2);
  return c;
}

function loungeChaise() {
  const c = sprite(21, 12);
  c.fillPolygon([[0, 1], [4, 0], [8, 7], [4, 8]], 'white');
  c.fillPolygon([[0, 1], [2, 1], [5, 8], [4, 8]], 'cloud');
  solid(c, 4, 6, 17, 3, TONES.paper, 1);
  rect(c, 9, 6, 3, 3, 'cloth-blue');
  rect(c, 15, 6, 3, 3, 'cloth-blue');
  rect(c, 5, 9, 2, 3, 'silver');
  rect(c, 18, 9, 2, 3, 'silver');
  rect(c, 7, 9, 11, 1, 'gray');
  return c;
}

function loungeEgg() {
  const c = sprite(21, 12);
  c.fillEllipse(3, 0, 15, 12, 'wood-dark');
  c.fillEllipse(4, 1, 13, 10, 'wood');
  c.fillEllipse(5, 2, 7, 5, 'wood-light');
  c.fillEllipse(5, 3, 11, 7, 'cloud');
  c.fillEllipse(6, 4, 9, 5, 'white');
  solid(c, 7, 6, 7, 3, TONES.mustard, 1);
  rect(c, 6, 11, 9, 1, 'wood-dark');
  return c;
}

function loungeAdirondack() {
  const c = sprite(21, 12);
  c.fillPolygon([[2, 0], [10, 0], [12, 7], [4, 7]], 'wood');
  for (const x of [4, 6, 8]) stroke(c, x, 0, x + 2, 7, 0.8, 'wood-dark');
  rect(c, 2, 0, 8, 1, 'wood-light');
  solid(c, 4, 7, 14, 2, TONES.wood, 1);
  solid(c, 14, 4, 7, 2, TONES.wood, 1);
  rect(c, 17, 6, 2, 6, 'wood-dark');
  rect(c, 4, 9, 2, 3, 'wood-dark');
  rect(c, 10, 9, 2, 3, 'wood-dark');
  return c;
}

function planterTrough() {
  const c = sprite(21, 11);
  for (const [x, y, w, h, color] of [
    [0, 2, 7, 6, 'leaf-dark'], [5, 0, 8, 7, 'leaf'], [12, 1, 9, 7, 'leaf-dark'], [8, 3, 6, 5, 'leaf'],
  ]) {
    c.fillEllipse(x, y, w, h, color);
  }
  c.fillEllipse(6, 0, 4, 3, 'leaf-light');
  solid(c, 0, 6, 21, 5, TONES.wood, 1);
  for (let x = 4; x < 20; x += 5) rect(c, x, 7, 1, 3, 'wood-dark');
  return c;
}

function planterStone() {
  const c = sprite(21, 11);
  for (const [x, color] of [[2, 'cloth-red'], [6, 'stress-pink'], [10, 'lamp'], [14, 'white'], [17, 'cloth-red']]) {
    c.fillEllipse(x, 0, 3, 3, color);
  }
  c.fillEllipse(0, 2, 21, 5, 'leaf');
  c.fillEllipse(0, 3, 10, 3, 'leaf-dark');
  for (const x of [4, 8, 12, 16]) rect(c, x, 3, 1, 1, 'lamp-glow');
  solid(c, 0, 6, 21, 5, TONES.stone, 1);
  rect(c, 1, 7, 19, 1, 'concrete-light');
  return c;
}

function planterGrasses() {
  const c = sprite(21, 11);
  for (let x = 2; x < 20; x += 2) {
    const lean = ((x * 5) % 5) - 2;
    blade(c, x, 6, x + lean * 1.5, (x * 3) % 4, 1.8, x % 4 === 0 ? 'leaf-light' : 'leaf');
  }
  solid(c, 0, 6, 21, 5, TONES.steel, 1);
  rect(c, 1, 7, 19, 1, 'silver');
  for (const x of [4, 16]) rect(c, x, 8, 1, 2, 'gray-dark');
  return c;
}

function bucketStand() {
  const c = sprite(11, 18);
  rect(c, 4, 0, 1, 4, 'leaf');
  rect(c, 4, 0, 1, 1, 'lamp');
  rect(c, 6, 1, 1, 3, 'cloth-red-dark');
  c.fillPolygon([[0, 4], [11, 4], [10, 10], [1, 10]], 'silver');
  c.fillPolygon([[0, 4], [5, 4], [4, 10], [1, 10]], 'white');
  rect(c, 0, 4, 11, 1, 'cloud');
  rect(c, 1, 7, 9, 1, 'gray');
  stroke(c, 3, 10, 1, 18, 1, 'gray');
  stroke(c, 8, 10, 10, 18, 1, 'slate');
  rect(c, 5, 10, 1, 8, 'gray');
  rect(c, 1, 17, 9, 1, 'slate');
  return c;
}

function bucketBarrel() {
  const c = sprite(11, 18);
  rect(c, 3, 0, 1, 5, 'leaf-dark');
  rect(c, 6, 1, 2, 4, 'glass');
  c.fillEllipse(0, 4, 11, 9, 'wood');
  c.fillEllipse(1, 5, 4, 5, 'wood-light');
  for (const y of [6, 11]) rect(c, 1, y, 9, 1, 'slate');
  rect(c, 2, 4, 7, 1, 'wood-dark');
  rect(c, 1, 12, 9, 1, 'wood-dark');
  rect(c, 1, 13, 2, 5, 'wood-dark');
  rect(c, 8, 13, 2, 5, 'wood-dark');
  rect(c, 3, 15, 5, 1, 'wood-dark');
  return c;
}

function bucketTub() {
  const c = sprite(11, 18);
  rect(c, 2, 0, 2, 5, 'leaf');
  rect(c, 5, 1, 2, 4, 'lamp');
  rect(c, 8, 0, 2, 5, 'cloth-red');
  c.fillRoundRect(0, 4, 11, 6, 2, 'glass');
  c.fillRoundRect(1, 5, 9, 2, 1, 'sky-light');
  rect(c, 2, 5, 2, 1, 'white');
  rect(c, 3, 8, 2, 1, 'white');
  rect(c, 7, 7, 2, 1, 'white');
  stroke(c, 2, 10, 5, 18, 1, 'charcoal');
  stroke(c, 9, 10, 6, 18, 1, 'slate');
  stroke(c, 5, 10, 5, 18, 1, 'charcoal');
  return c;
}

function cushionsOttoman() {
  const c = sprite(15, 9);
  solid(c, 0, 4, 15, 5, TONES.blue, 2);
  solid(c, 1, 0, 6, 5, TONES.red, 2);
  solid(c, 8, 0, 6, 5, TONES.mustard, 2);
  rect(c, 2, 2, 4, 1, 'white');
  rect(c, 3, 8, 2, 1, 'wood-dark');
  rect(c, 10, 8, 2, 1, 'wood-dark');
  return c;
}

function cushionsPouf() {
  const c = sprite(15, 9);
  c.fillEllipse(0, 2, 15, 7, 'wood-light');
  c.fillEllipse(1, 2, 10, 5, 'wood-light');
  c.fillEllipse(0, 3, 15, 6, 'wood');
  for (let x = 2; x < 14; x += 3) rect(c, x, 4, 1, 4, 'wood-dark');
  c.fillEllipse(3, 0, 9, 4, 'white');
  c.fillEllipse(4, 0, 5, 2, 'white');
  rect(c, 4, 2, 7, 1, 'cloud');
  return c;
}

function cushionsPile() {
  const c = sprite(15, 9);
  solid(c, 0, 4, 9, 5, TONES.mustard, 2);
  solid(c, 7, 5, 8, 4, TONES.navy, 2);
  solid(c, 2, 0, 8, 5, TONES.paper, 2);
  rect(c, 4, 2, 4, 1, 'cloth-red');
  rect(c, 3, 6, 5, 1, 'mustard-dark');
  return c;
}

function lanternMetal() {
  const c = sprite(8, 9);
  rect(c, 3, 0, 2, 1, 'slate');
  c.fillPolygon([[1, 3], [3, 1], [5, 1], [7, 3]], 'charcoal');
  rect(c, 1, 3, 6, 5, 'lamp-glow');
  rect(c, 2, 4, 4, 3, 'lamp');
  rect(c, 3, 5, 2, 1, 'lamp-glow');
  for (const x of [0, 7]) rect(c, x, 3, 1, 6, 'charcoal');
  rect(c, 0, 8, 8, 1, 'charcoal');
  return c;
}

function lanternPaper() {
  const c = sprite(8, 9);
  rect(c, 3, 0, 2, 1, 'wood-dark');
  c.fillEllipse(0, 1, 8, 7, 'lamp');
  c.fillEllipse(2, 2, 4, 4, 'lamp-glow');
  rect(c, 0, 4, 8, 1, 'dusk');
  rect(c, 2, 8, 4, 1, 'wood-dark');
  return c;
}

function lanternJar() {
  const c = sprite(8, 9);
  rect(c, 1, 0, 6, 1, 'silver');
  rect(c, 1, 1, 6, 8, 'glass');
  rect(c, 1, 1, 1, 7, 'sky-light');
  rect(c, 3, 3, 2, 5, 'white');
  rect(c, 3, 2, 2, 1, 'lamp-glow');
  rect(c, 3, 1, 2, 1, 'lamp');
  rect(c, 1, 8, 6, 1, 'gray');
  return c;
}

function barWood() {
  const c = sprite(39, 20);
  for (const [x, color] of [[3, 'leaf'], [6, 'dusk'], [9, 'glass'], [28, 'cloth-red'], [31, 'leaf-dark']]) {
    rect(c, x, 0, 2, 5, color);
    rect(c, x, 0, 2, 1, 'wood-dark');
  }
  rect(c, 16, 3, 6, 2, 'white');
  solid(c, 0, 5, 39, 3, TONES.wood, 1);
  solid(c, 1, 8, 37, 10, TONES.wood, 1);
  for (let x = 4; x < 37; x += 5) rect(c, x, 9, 1, 8, 'wood-dark');
  rect(c, 1, 14, 37, 1, 'silver');
  rect(c, 1, 18, 37, 2, 'wood-dark');
  return c;
}

function barStone() {
  const c = sprite(39, 20);
  for (const x of [4, 8, 12]) rect(c, x, 2, 2, 3, 'glass');
  rect(c, 26, 1, 3, 4, 'silver');
  rect(c, 26, 1, 3, 1, 'white');
  solid(c, 0, 5, 39, 3, TONES.stone, 1);
  solid(c, 2, 8, 35, 10, TONES.navy, 1);
  for (let x = 4; x < 36; x += 6) rect(c, x, 9, 1, 8, 'navy-light');
  rect(c, 2, 18, 35, 2, 'charcoal');
  rect(c, 0, 14, 2, 2, 'silver');
  rect(c, 37, 14, 2, 2, 'silver');
  return c;
}

function barTiki() {
  const c = sprite(39, 20);
  c.fillPolygon([[0, 5], [4, 0], [35, 0], [39, 5]], 'mustard');
  c.fillPolygon([[4, 0], [35, 0], [37, 2], [2, 2]], 'mustard-light');
  for (let x = 1; x < 39; x += 3) rect(c, x, 4, 1, 3, 'mustard-dark');
  rect(c, 2, 5, 2, 15, 'wood-dark');
  rect(c, 35, 5, 2, 15, 'wood-dark');
  rect(c, 12, 8, 3, 3, 'cloth-red');
  rect(c, 18, 8, 2, 3, 'white');
  rect(c, 24, 8, 3, 3, 'leaf-light');
  solid(c, 4, 11, 31, 2, TONES.wood, 1);
  solid(c, 4, 13, 31, 7, TONES.wood, 1);
  for (let x = 6; x < 34; x += 4) rect(c, x, 14, 1, 5, 'wood-dark');
  return c;
}

// A post with a string of bulbs. The viewpoint group draws the same prop.
export function stringLightPostCanvas(style) {
  const c = sprite(18, 30);
  const bulb = (x, y) => {
    rect(c, x, y, 2, 2, 'lamp');
    rect(c, x, y, 1, 1, 'lamp-glow');
  };
  if (style === 0) {
    rect(c, 3, 3, 2, 26, 'wood');
    rect(c, 3, 3, 1, 26, 'wood-light');
    rect(c, 3, 3, 14, 1, 'wood-dark');
    for (const [x, y] of [[6, 5], [10, 6], [14, 5]]) bulb(x, y);
    rect(c, 1, 28, 6, 2, 'concrete');
  } else if (style === 1) {
    rect(c, 2, 4, 2, 24, 'silver');
    rect(c, 2, 4, 1, 24, 'white');
    c.fillEllipse(2, 1, 14, 8, 'gray');
    c.fillEllipse(4, 3, 10, 6, 'clear');
    for (const [x, y] of [[5, 6], [8, 7], [11, 7], [14, 5]]) bulb(x, y);
    rect(c, 0, 28, 6, 2, 'slate');
  } else {
    rect(c, 8, 4, 2, 17, 'charcoal');
    for (const [x, y] of [[1, 8], [4, 5], [8, 2], [12, 5], [15, 8]]) {
      stroke(c, 9, 3, x + 1, y, 0.8, 'slate');
      bulb(x, y);
    }
    solid(c, 4, 21, 10, 9, TONES.stone, 1);
    c.fillEllipse(5, 19, 8, 4, 'leaf');
  }
  return c;
}

function treeOlive() {
  const c = sprite(21, 36);
  stroke(c, 10, 26, 11, 12, 2.4, 'wood');
  stroke(c, 11, 18, 5, 10, 1.4, 'wood-dark');
  stroke(c, 11, 18, 16, 9, 1.4, 'wood-dark');
  c.fillEllipse(0, 3, 12, 11, 'leaf-dark');
  c.fillEllipse(9, 2, 12, 11, 'leaf-dark');
  c.fillEllipse(4, 0, 13, 11, 'leaf');
  c.fillEllipse(4, 1, 6, 5, 'leaf-light');
  c.fillRoundRect(5, 26, 11, 10, 2, 'dusk');
  rect(c, 5, 26, 11, 1, 'wood-light');
  rect(c, 5, 35, 11, 1, 'wood');
  return c;
}

function treeLemon() {
  const c = sprite(21, 36);
  rect(c, 10, 18, 2, 12, 'wood');
  c.fillEllipse(2, 2, 17, 18, 'leaf-dark');
  c.fillEllipse(3, 1, 13, 14, 'leaf');
  c.fillEllipse(5, 2, 6, 6, 'leaf-light');
  for (const [x, y] of [[5, 8], [12, 5], [14, 11], [8, 13], [4, 14]]) {
    c.fillEllipse(x, y, 3, 3, 'lamp');
    rect(c, x, y, 1, 1, 'lamp-glow');
  }
  solid(c, 3, 26, 15, 10, TONES.wood, 1);
  rect(c, 3, 29, 15, 1, 'slate');
  rect(c, 3, 33, 15, 1, 'slate');
  return c;
}

function treeCypress() {
  const c = sprite(21, 36);
  c.fillEllipse(6, 0, 9, 30, 'leaf-dark');
  c.fillEllipse(7, 1, 6, 26, 'leaf');
  c.fillEllipse(8, 3, 2, 14, 'leaf-light');
  for (const y of [8, 14, 20]) rect(c, 7, y, 7, 1, 'leaf-dark');
  rect(c, 10, 28, 2, 3, 'wood-dark');
  solid(c, 4, 30, 13, 6, TONES.stone, 1);
  rect(c, 3, 30, 15, 1, 'concrete-light');
  return c;
}

function heaterMushroom() {
  const c = sprite(12, 36);
  c.fillPolygon([[6, 0], [12, 6], [0, 6]], 'silver');
  c.fillPolygon([[6, 0], [6, 6], [0, 6]], 'white');
  rect(c, 1, 6, 10, 1, 'gray');
  rect(c, 3, 7, 6, 2, 'dusk');
  rect(c, 4, 7, 4, 1, 'lamp');
  rect(c, 5, 9, 2, 22, 'silver');
  rect(c, 5, 9, 1, 22, 'white');
  solid(c, 3, 21, 6, 8, TONES.steel, 1);
  c.fillEllipse(1, 31, 10, 5, 'slate');
  c.fillEllipse(2, 31, 8, 3, 'gray');
  return c;
}

function heaterTower() {
  const c = sprite(12, 36);
  solid(c, 3, 0, 6, 4, TONES.dark, 1);
  rect(c, 4, 1, 4, 2, 'dusk');
  rect(c, 3, 4, 6, 18, 'glass');
  rect(c, 4, 4, 1, 18, 'sky-light');
  rect(c, 5, 6, 2, 14, 'lamp');
  rect(c, 6, 8, 1, 10, 'dusk');
  rect(c, 2, 22, 8, 1, 'charcoal');
  solid(c, 2, 23, 8, 10, TONES.steel, 1);
  rect(c, 4, 26, 4, 1, 'slate');
  rect(c, 0, 33, 12, 3, 'slate');
  rect(c, 1, 33, 10, 1, 'gray');
  return c;
}

function heaterWall() {
  const c = sprite(12, 36);
  c.fillRoundRect(0, 0, 12, 6, 3, 'cloth-red');
  c.fillRoundRect(0, 0, 12, 2, 1, 'cloth-red-light');
  rect(c, 2, 4, 8, 1, 'dusk');
  rect(c, 5, 6, 2, 25, 'charcoal');
  rect(c, 3, 30, 6, 2, 'slate');
  c.fillEllipse(0, 31, 12, 5, 'charcoal');
  c.fillEllipse(1, 31, 10, 3, 'slate');
  return c;
}

function boardEasel() {
  const c = sprite(15, 24);
  c.fillPolygon([[3, 0], [12, 0], [14, 22], [1, 22]], 'wood');
  c.fillPolygon([[4, 2], [11, 2], [12, 16], [3, 16]], 'charcoal');
  for (const [x, y, w] of [[5, 4, 5], [5, 7, 3], [5, 10, 5], [4, 13, 6]]) rect(c, x, y, w, 1, 'white');
  rect(c, 8, 7, 2, 1, 'lamp');
  rect(c, 3, 17, 9, 2, 'wood-light');
  rect(c, 1, 22, 3, 2, 'wood-dark');
  rect(c, 11, 22, 3, 2, 'wood-dark');
  rect(c, 3, 0, 9, 1, 'wood-light');
  return c;
}

function boardFramed() {
  const c = sprite(15, 24);
  solid(c, 0, 0, 15, 17, TONES.wood, 1);
  rect(c, 2, 2, 11, 13, 'slate');
  rect(c, 2, 2, 11, 13, 'charcoal');
  for (const [x, y, w] of [[3, 4, 9], [3, 7, 6], [3, 10, 8]]) rect(c, x, y, w, 1, 'white');
  rect(c, 3, 13, 3, 1, 'cloth-red-light');
  rect(c, 2, 17, 2, 7, 'wood-dark');
  rect(c, 11, 17, 2, 7, 'wood-dark');
  rect(c, 2, 20, 11, 1, 'wood-dark');
  return c;
}

function boardPost() {
  const c = sprite(15, 24);
  rect(c, 7, 0, 2, 24, 'wood-dark');
  solid(c, 0, 3, 15, 8, TONES.paper, 1);
  rect(c, 1, 4, 13, 6, 'charcoal');
  for (const [x, y, w] of [[2, 5, 9], [2, 8, 6]]) rect(c, x, y, w, 1, 'white');
  c.fillEllipse(10, 7, 3, 3, 'lamp');
  solid(c, 1, 12, 13, 5, TONES.mustard, 1);
  rect(c, 2, 14, 10, 1, 'mustard-dark');
  rect(c, 4, 22, 7, 2, 'concrete');
  return c;
}

export function terraceProps() {
  return {
    'parasol-table': three(
      () => parasolTableCanvas(27, 30, 0),
      () => parasolTableCanvas(27, 30, 1),
      () => parasolTableCanvas(27, 30, 2),
    ),
    'bar-counter': three(barWood, barStone, barTiki),
    'string-light-post': three(
      () => stringLightPostCanvas(0),
      () => stringLightPostCanvas(1),
      () => stringLightPostCanvas(2),
    ),
    'olive-tree': three(treeOlive, treeLemon, treeCypress),
    'patio-heater': three(heaterMushroom, heaterTower, heaterWall),
    chalkboard: three(boardEasel, boardFramed, boardPost),
    'bistro-set': three(bistroWicker, bistroMetal, bistroBench),
    'outdoor-sofa': three(sofaWicker, sofaRound, sofaPallet),
    'lounge-chair': three(loungeChaise, loungeEgg, loungeAdirondack),
    'planter-box': three(planterTrough, planterStone, planterGrasses),
    'ice-bucket': three(bucketStand, bucketBarrel, bucketTub),
    cushions: three(cushionsOttoman, cushionsPouf, cushionsPile),
    lantern: three(lanternMetal, lanternPaper, lanternJar),
  };
}

export const terraceGroup = {
  name: 'terrace',
  draw() {
    return propSprites('terrace', terraceProps(), []);
  },
};
