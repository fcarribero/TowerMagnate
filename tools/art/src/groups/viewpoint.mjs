import { TONES, solid } from '../units/fittings.mjs';
import { propSprites } from './office.mjs';
import { blade, idle, rect, sprite, stroke } from './pool.mjs';
import { parasolTableCanvas, stringLightPostCanvas } from './terrace.mjs';

// Viewpoint (a lookout deck with a view over the city) props, placed by the client on top of the
// bare deck (units/viewpoint/empty_day). There are no walls, so every prop stands on the floor.
// Each has one look, `idle`, and three variants. Flat tones, light from the upper left, no
// outlines. Lamps are drawn lit. No prop draws a person. The sizes here must match
// InteriorSpecs.Viewpoint in apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

const three = (a, b, c) => [idle(a()), idle(b()), idle(c())];

function benchSlats() {
  const c = sprite(27, 14);
  solid(c, 1, 0, 25, 3, TONES.wood, 1);
  solid(c, 1, 4, 25, 3, TONES.wood, 1);
  rect(c, 2, 3, 23, 1, 'wood-dark');
  solid(c, 0, 8, 27, 3, TONES.wood, 1);
  for (const x of [1, 23]) {
    rect(c, x, 0, 3, 14, 'charcoal');
    rect(c, x, 0, 1, 14, 'slate');
  }
  rect(c, 0, 11, 27, 1, 'wood-dark');
  return c;
}

function benchBackless() {
  const c = sprite(27, 14);
  solid(c, 0, 5, 27, 3, TONES.wood, 1);
  rect(c, 1, 8, 25, 1, 'wood-dark');
  for (const x of [3, 21]) {
    rect(c, x, 8, 2, 6, 'silver');
    rect(c, x, 8, 1, 6, 'white');
    rect(c, x - 1, 13, 4, 1, 'gray');
  }
  rect(c, 6, 2, 8, 3, 'cloud');
  rect(c, 6, 2, 8, 1, 'white');
  return c;
}

function benchStone() {
  const c = sprite(27, 14);
  c.fillRoundRect(0, 0, 27, 4, 2, 'concrete-light');
  solid(c, 0, 4, 27, 3, TONES.stone, 1);
  solid(c, 1, 7, 6, 7, TONES.stone, 1);
  solid(c, 20, 7, 6, 7, TONES.stone, 1);
  rect(c, 7, 8, 13, 1, 'concrete-dark');
  rect(c, 3, 9, 2, 1, 'concrete-light');
  return c;
}

function chairFold() {
  const c = sprite(18, 14);
  c.fillPolygon([[1, 0], [5, 0], [11, 8], [7, 8]], 'cloth-red');
  c.fillPolygon([[1, 0], [3, 0], [9, 8], [7, 8]], 'cloth-red-light');
  solid(c, 6, 7, 11, 2, TONES.red, 1);
  stroke(c, 6, 9, 15, 13, 1.4, 'wood');
  stroke(c, 15, 9, 6, 13, 1.4, 'wood-dark');
  stroke(c, 1, 0, 8, 13, 1.2, 'wood');
  rect(c, 10, 5, 7, 1, 'wood-light');
  rect(c, 16, 5, 1, 4, 'wood');
  return c;
}

function chairSlat() {
  const c = sprite(18, 14);
  c.fillPolygon([[0, 1], [4, 0], [10, 8], [6, 9]], 'wood');
  for (const x of [3, 5, 7]) stroke(c, x - 1, 1, x + 4, 8, 0.8, 'wood-dark');
  solid(c, 6, 8, 12, 2, TONES.wood, 1);
  rect(c, 8, 10, 2, 4, 'wood-dark');
  rect(c, 15, 10, 2, 4, 'wood-dark');
  solid(c, 9, 6, 6, 2, TONES.paper, 1);
  return c;
}

function chairWicker() {
  const c = sprite(18, 14);
  c.fillEllipse(1, 0, 8, 12, 'mustard-dark');
  c.fillEllipse(2, 1, 6, 9, 'mustard');
  c.fillEllipse(2, 2, 3, 4, 'mustard-light');
  solid(c, 6, 7, 11, 3, TONES.mustard, 1);
  for (let x = 7; x < 16; x += 3) rect(c, x, 8, 1, 1, 'mustard-dark');
  rect(c, 6, 10, 2, 4, 'wood-dark');
  rect(c, 15, 10, 2, 4, 'wood-dark');
  rect(c, 8, 5, 5, 2, 'white');
  return c;
}

function binocularsClassic() {
  const c = sprite(14, 21);
  c.fillRoundRect(1, 0, 5, 8, 2, 'charcoal');
  c.fillRoundRect(7, 0, 5, 8, 2, 'charcoal');
  rect(c, 2, 1, 1, 5, 'slate');
  rect(c, 8, 1, 1, 5, 'slate');
  rect(c, 5, 3, 3, 2, 'gray');
  rect(c, 5, 8, 4, 3, 'silver');
  rect(c, 6, 11, 3, 8, 'gray');
  rect(c, 6, 11, 1, 8, 'silver');
  rect(c, 7, 13, 2, 2, 'lamp');
  solid(c, 2, 19, 10, 2, TONES.dark, 1);
  return c;
}

function binocularsBox() {
  const c = sprite(14, 21);
  c.fillRoundRect(0, 0, 14, 7, 3, 'cloth-blue');
  c.fillEllipse(1, 1, 5, 5, 'charcoal');
  c.fillEllipse(8, 1, 5, 5, 'charcoal');
  c.fillEllipse(2, 2, 2, 2, 'glass');
  c.fillEllipse(9, 2, 2, 2, 'glass');
  solid(c, 3, 7, 8, 11, TONES.blue, 1);
  rect(c, 6, 9, 2, 3, 'lamp');
  rect(c, 6, 14, 2, 1, 'slate');
  solid(c, 1, 18, 12, 3, TONES.steel, 1);
  return c;
}

function binocularsTall() {
  const c = sprite(14, 21);
  stroke(c, 2, 0, 5, 4, 5, 'wood');
  stroke(c, 11, 0, 8, 4, 5, 'wood');
  c.fillEllipse(1, 0, 4, 3, 'glass');
  c.fillEllipse(9, 0, 4, 3, 'glass');
  rect(c, 3, 4, 8, 3, 'wood-dark');
  rect(c, 5, 7, 4, 2, 'silver');
  rect(c, 6, 9, 2, 10, 'gray');
  rect(c, 4, 12, 6, 1, 'silver');
  stroke(c, 7, 12, 2, 20, 1, 'slate');
  stroke(c, 7, 12, 12, 20, 1, 'slate');
  rect(c, 1, 20, 12, 1, 'charcoal');
  return c;
}

function planterBedWood() {
  const c = sprite(24, 12);
  for (const [x, y, w, h, color] of [[0, 3, 8, 6, 'leaf-dark'], [6, 0, 10, 8, 'leaf'], [15, 2, 9, 7, 'leaf-dark']]) {
    c.fillEllipse(x, y, w, h, color);
  }
  c.fillEllipse(7, 1, 4, 3, 'leaf-light');
  for (const [x, y] of [[3, 4], [12, 3], [19, 4]]) rect(c, x, y, 2, 2, 'stress-pink');
  solid(c, 0, 7, 24, 5, TONES.wood, 1);
  for (let x = 4; x < 23; x += 6) rect(c, x, 8, 1, 3, 'wood-dark');
  return c;
}

function planterBedStone() {
  const c = sprite(24, 12);
  c.fillEllipse(1, 1, 22, 8, 'leaf');
  c.fillEllipse(2, 2, 10, 5, 'leaf-light');
  for (const [x, y, color] of [[4, 2, 'cloth-red'], [9, 1, 'lamp'], [14, 2, 'white'], [18, 3, 'cloth-red']]) {
    c.fillEllipse(x, y, 3, 3, color);
  }
  solid(c, 0, 7, 24, 5, TONES.stone, 2);
  rect(c, 2, 8, 20, 1, 'concrete-light');
  return c;
}

function planterBedMetal() {
  const c = sprite(24, 12);
  for (let x = 2; x < 23; x += 2) {
    blade(c, x, 8, x + ((x * 3) % 5) - 2, (x * 5) % 4, 1.8, x % 4 === 0 ? 'leaf-light' : 'leaf-dark');
  }
  solid(c, 0, 7, 24, 5, TONES.steel, 1);
  for (const x of [3, 19]) rect(c, x, 8, 2, 3, 'gray-dark');
  rect(c, 1, 8, 22, 1, 'silver');
  return c;
}

function potsClay() {
  const c = sprite(14, 9);
  for (const [x, top, w, color] of [[0, 3, 5, 'dusk'], [5, 1, 4, 'wood-light'], [9, 3, 5, 'dusk']]) {
    solid(c, x, top + 2, w, 9 - top - 2, [color, color === 'dusk' ? 'wood-light' : 'wood', 'wood'], 1);
  }
  c.fillEllipse(0, 0, 5, 4, 'leaf');
  rect(c, 1, 0, 2, 1, 'cloth-red');
  c.fillEllipse(5, 0, 4, 3, 'leaf-dark');
  rect(c, 6, 0, 2, 1, 'lamp');
  c.fillEllipse(9, 0, 5, 4, 'leaf');
  rect(c, 11, 0, 2, 1, 'stress-pink');
  return c;
}

function potsWhite() {
  const c = sprite(14, 9);
  solid(c, 0, 4, 6, 5, TONES.paper, 2);
  solid(c, 8, 2, 6, 7, TONES.paper, 2);
  c.fillEllipse(0, 0, 6, 5, 'leaf-dark');
  c.fillEllipse(1, 0, 4, 3, 'leaf-light');
  c.fillEllipse(7, 0, 7, 4, 'leaf');
  for (const x of [8, 12]) rect(c, x, 1, 1, 1, 'white');
  return c;
}

function potsHanging() {
  const c = sprite(14, 9);
  solid(c, 0, 5, 14, 4, TONES.wood, 1);
  for (const [x, color] of [[1, 'cloth-red'], [5, 'lamp'], [9, 'stress-pink']]) {
    c.fillEllipse(x, 1, 4, 4, 'leaf');
    rect(c, x + 1, 1, 2, 2, color);
  }
  rect(c, 0, 6, 14, 1, 'wood-dark');
  return c;
}

function birdBathStone() {
  const c = sprite(12, 15);
  c.fillEllipse(0, 2, 12, 5, 'concrete-light');
  c.fillEllipse(2, 3, 8, 3, 'sky-light');
  rect(c, 4, 3, 2, 1, 'white');
  rect(c, 5, 7, 2, 5, 'concrete');
  rect(c, 5, 7, 1, 5, 'concrete-light');
  solid(c, 2, 12, 8, 3, TONES.stone, 1);
  rect(c, 5, 0, 2, 2, 'cloth-blue');
  return c;
}

function birdBathBowl() {
  const c = sprite(12, 15);
  c.fillEllipse(1, 0, 10, 8, 'wood-dark');
  c.fillEllipse(2, 1, 8, 4, 'wood-light');
  c.fillEllipse(3, 2, 6, 2, 'sky');
  rect(c, 4, 8, 4, 4, 'wood');
  c.fillEllipse(0, 11, 12, 4, 'wood-dark');
  c.fillEllipse(1, 11, 10, 2, 'wood');
  return c;
}

function birdFeeder() {
  const c = sprite(12, 15);
  c.fillPolygon([[0, 4], [6, 0], [12, 4]], 'cloth-red');
  c.fillPolygon([[0, 4], [6, 0], [6, 4]], 'cloth-red-light');
  rect(c, 1, 4, 10, 1, 'cloth-red-dark');
  rect(c, 2, 5, 8, 5, 'glass');
  rect(c, 3, 6, 6, 4, 'lamp');
  rect(c, 2, 5, 1, 5, 'white');
  rect(c, 1, 10, 10, 1, 'wood');
  rect(c, 5, 11, 2, 4, 'wood-dark');
  rect(c, 2, 14, 8, 1, 'wood-dark');
  return c;
}

function binGreen() {
  const c = sprite(8, 12);
  solid(c, 0, 0, 8, 2, TONES.leaf, 1);
  solid(c, 1, 2, 6, 10, TONES.leaf, 1);
  rect(c, 2, 4, 4, 1, 'leaf-dark');
  rect(c, 2, 7, 4, 1, 'leaf-dark');
  rect(c, 3, 0, 2, 1, 'charcoal');
  return c;
}

function binMesh() {
  const c = sprite(8, 12);
  rect(c, 0, 0, 8, 1, 'slate');
  rect(c, 1, 1, 6, 11, 'charcoal');
  for (let y = 2; y < 11; y += 2) for (let x = 1 + (y % 4 === 0 ? 1 : 0); x < 7; x += 2) c.set(x, y, 'gray');
  rect(c, 0, 11, 8, 1, 'slate');
  rect(c, 1, 3, 1, 8, 'slate');
  return c;
}

function binWood() {
  const c = sprite(8, 12);
  rect(c, 0, 0, 8, 2, 'wood-light');
  rect(c, 3, 0, 2, 1, 'charcoal');
  solid(c, 0, 2, 8, 10, TONES.wood, 1);
  for (const x of [2, 4, 6]) rect(c, x, 3, 1, 8, 'wood-dark');
  rect(c, 0, 5, 8, 1, 'slate');
  rect(c, 0, 9, 8, 1, 'slate');
  return c;
}

function telescopeBrass() {
  const c = sprite(21, 30);
  stroke(c, 3, 11, 17, 2, 4, 'mustard');
  stroke(c, 3, 10, 17, 1, 1.4, 'mustard-light');
  stroke(c, 17, 2, 20, 1, 5, 'charcoal');
  rect(c, 2, 9, 4, 4, 'mustard-dark');
  rect(c, 9, 10, 2, 2, 'wood-dark');
  stroke(c, 10, 11, 10, 22, 2, 'wood');
  stroke(c, 10, 21, 3, 30, 1.6, 'wood-dark');
  stroke(c, 10, 21, 17, 30, 1.6, 'wood');
  stroke(c, 10, 21, 10, 30, 1.6, 'wood-light');
  return c;
}

function telescopeCoin() {
  const c = sprite(21, 30);
  c.fillRoundRect(2, 0, 17, 7, 3, 'charcoal');
  c.fillRoundRect(2, 0, 17, 2, 1, 'slate');
  c.fillEllipse(0, 1, 5, 5, 'sky-deep');
  c.fillEllipse(1, 2, 3, 3, 'glass');
  rect(c, 8, 7, 5, 4, 'silver');
  rect(c, 9, 11, 3, 14, 'gray');
  rect(c, 9, 11, 1, 14, 'silver');
  rect(c, 10, 14, 2, 2, 'lamp');
  solid(c, 4, 25, 13, 5, TONES.dark, 2);
  return c;
}

function telescopeTripod() {
  const c = sprite(21, 30);
  stroke(c, 6, 14, 18, 3, 3.5, 'white');
  stroke(c, 6, 14, 12, 8, 1.6, 'cloud');
  stroke(c, 18, 3, 20, 2, 3, 'charcoal');
  rect(c, 3, 13, 4, 4, 'gray');
  rect(c, 9, 12, 2, 2, 'slate');
  stroke(c, 8, 16, 2, 30, 1.4, 'silver');
  stroke(c, 8, 16, 15, 30, 1.4, 'gray');
  stroke(c, 8, 16, 9, 30, 1.4, 'white');
  rect(c, 3, 25, 11, 1, 'slate');
  return c;
}

function palmBase(c, style) {
  const tones = [['dusk', 'wood-light', 'wood'], TONES.paper, TONES.stone][style];
  solid(c, 5, 25, 11, 8, tones, 1);
  rect(c, 4, 25, 13, 2, tones[1]);
  rect(c, 4, 25, 13, 1, tones[0]);
}

function viewPalmCoconut() {
  const c = sprite(21, 33);
  stroke(c, 10, 26, 11, 10, 2.2, 'wood');
  for (const y of [14, 18, 22]) rect(c, 10, y, 2, 1, 'wood-dark');
  blade(c, 11, 9, 0, 7, 5, 'leaf');
  blade(c, 11, 9, 20, 7, 5, 'leaf-dark');
  blade(c, 11, 9, 2, 17, 4, 'leaf-dark');
  blade(c, 11, 9, 19, 17, 4, 'leaf');
  blade(c, 11, 9, 6, 0, 4, 'leaf-light');
  blade(c, 11, 9, 15, 0, 4, 'leaf-light');
  c.fillEllipse(10, 9, 3, 3, 'wood-dark');
  palmBase(c, 0);
  return c;
}

function viewPalmFan() {
  const c = sprite(21, 33);
  for (const [x, w, color] of [[1, 6, 'leaf-dark'], [6, 8, 'leaf'], [13, 6, 'leaf-dark'], [4, 6, 'leaf'], [10, 6, 'leaf-light']]) {
    c.fillEllipse(x, 2, w, 24, color);
  }
  c.fillEllipse(0, 10, 5, 14, 'leaf-dark');
  c.fillEllipse(16, 10, 5, 14, 'leaf');
  rect(c, 10, 10, 1, 16, 'leaf-dark');
  palmBase(c, 1);
  return c;
}

function viewPalmBanana() {
  const c = sprite(21, 33);
  blade(c, 10, 26, 1, 4, 8, 'leaf');
  blade(c, 10, 26, 19, 6, 8, 'leaf-dark');
  blade(c, 10, 26, 10, 0, 8, 'leaf-light');
  blade(c, 10, 26, 3, 14, 6, 'leaf-dark');
  blade(c, 10, 26, 18, 16, 6, 'leaf');
  stroke(c, 10, 26, 10, 3, 1, 'leaf-dark');
  palmBase(c, 2);
  return c;
}

function lampClassic() {
  const c = sprite(8, 36);
  c.fillPolygon([[1, 4], [2, 0], [6, 0], [7, 4]], 'charcoal');
  rect(c, 1, 4, 6, 5, 'lamp-glow');
  rect(c, 2, 5, 4, 3, 'lamp');
  rect(c, 0, 9, 8, 1, 'charcoal');
  rect(c, 3, 10, 2, 22, 'charcoal');
  rect(c, 3, 10, 1, 22, 'slate');
  rect(c, 2, 16, 4, 1, 'slate');
  solid(c, 1, 32, 6, 4, TONES.dark, 1);
  return c;
}

function lampGlobe() {
  const c = sprite(8, 36);
  c.fillEllipse(0, 0, 8, 8, 'lamp');
  c.fillEllipse(1, 1, 5, 5, 'lamp-glow');
  rect(c, 2, 8, 4, 2, 'silver');
  rect(c, 3, 10, 2, 22, 'silver');
  rect(c, 3, 10, 1, 22, 'white');
  rect(c, 2, 28, 4, 1, 'gray');
  solid(c, 1, 32, 6, 4, TONES.steel, 1);
  return c;
}

function lampHook() {
  const c = sprite(8, 36);
  rect(c, 3, 4, 2, 28, 'wood-dark');
  rect(c, 3, 4, 1, 28, 'wood');
  c.fillEllipse(0, 0, 5, 5, 'wood-dark');
  c.fillEllipse(1, 1, 3, 3, 'clear');
  rect(c, 0, 5, 3, 1, 'wood-dark');
  rect(c, 0, 6, 3, 5, 'lamp-glow');
  rect(c, 1, 7, 1, 3, 'lamp');
  rect(c, 0, 5, 3, 1, 'charcoal');
  solid(c, 1, 32, 6, 4, TONES.stone, 1);
  return c;
}

function flagsSea() {
  const c = sprite(15, 36);
  rect(c, 1, 0, 2, 35, 'silver');
  rect(c, 1, 0, 1, 35, 'white');
  c.fillEllipse(0, 0, 4, 3, 'lamp');
  c.fillPolygon([[3, 2], [15, 3], [13, 8], [15, 13], [3, 12]], 'cloth-red');
  c.fillPolygon([[3, 2], [9, 2.5], [8, 7], [3, 7]], 'cloth-red-light');
  rect(c, 5, 6, 6, 2, 'white');
  solid(c, 0, 33, 7, 3, TONES.dark, 1);
  return c;
}

function flagsStripes() {
  const c = sprite(15, 36);
  rect(c, 1, 0, 2, 35, 'wood');
  rect(c, 1, 0, 1, 35, 'wood-light');
  c.fillEllipse(0, 0, 4, 3, 'mustard');
  c.fillPolygon([[3, 2], [15, 2], [15, 14], [3, 14]], 'white');
  for (const y of [2, 6, 10]) rect(c, 3, y, 12, 2, 'cloth-blue');
  rect(c, 3, 2, 5, 6, 'cloth-blue-dark');
  rect(c, 5, 4, 1, 1, 'white');
  solid(c, 0, 33, 7, 3, TONES.stone, 1);
  return c;
}

function flagsPennants() {
  const c = sprite(15, 36);
  rect(c, 1, 0, 2, 35, 'gray');
  rect(c, 1, 0, 1, 35, 'silver');
  for (const [y, color] of [[2, 'mustard'], [10, 'sky'], [18, 'cloth-red']]) {
    c.fillPolygon([[3, y], [15, y + 3], [3, y + 6]], color);
    rect(c, 3, y, 6, 1, color === 'mustard' ? 'mustard-light' : 'white');
  }
  solid(c, 0, 33, 7, 3, TONES.dark, 1);
  return c;
}

function signBoard() {
  const c = sprite(21, 24);
  solid(c, 0, 0, 21, 16, TONES.wood, 1);
  rect(c, 2, 2, 17, 12, 'cloud');
  c.fillEllipse(3, 7, 9, 12, 'leaf');
  c.fillEllipse(8, 5, 11, 12, 'leaf-dark');
  rect(c, 2, 2, 17, 4, 'sky-light');
  rect(c, 14, 3, 3, 3, 'lamp');
  rect(c, 9, 9, 1, 1, 'white');
  rect(c, 8, 10, 3, 1, 'white');
  rect(c, 9, 16, 3, 8, 'wood-dark');
  rect(c, 6, 22, 9, 2, 'wood-dark');
  return c;
}

function signDirections() {
  const c = sprite(21, 24);
  rect(c, 9, 0, 3, 24, 'charcoal');
  c.fillPolygon([[0, 3], [14, 3], [18, 6], [14, 9], [0, 9]], 'cloth-blue');
  c.fillPolygon([[3, 11], [21, 11], [21, 17], [3, 17], [0, 14]], 'cloth-red');
  rect(c, 2, 5, 9, 1, 'white');
  rect(c, 6, 13, 12, 1, 'white');
  rect(c, 6, 15, 7, 1, 'white');
  rect(c, 6, 21, 9, 3, 'slate');
  return c;
}

function signMap() {
  const c = sprite(21, 24);
  solid(c, 1, 0, 19, 17, TONES.navy, 2);
  rect(c, 3, 2, 15, 13, 'white');
  c.fillPolygon([[4, 12], [8, 4], [12, 8], [16, 3], [17, 12]], 'leaf-light');
  rect(c, 4, 7, 15, 1, 'sky');
  rect(c, 12, 10, 3, 3, 'cloth-red');
  rect(c, 2, 17, 2, 7, 'charcoal');
  rect(c, 17, 17, 2, 7, 'charcoal');
  rect(c, 2, 22, 17, 1, 'charcoal');
  return c;
}

function kioskCafe() {
  const c = sprite(27, 30);
  c.fillPolygon([[0, 8], [3, 0], [24, 0], [27, 8]], 'cloth-red');
  for (let x = 3; x < 24; x += 6) c.fillPolygon([[x, 0], [x + 3, 0], [x + 3, 8], [x + 1, 8]], 'white');
  rect(c, 0, 8, 27, 1, 'cloth-red-dark');
  for (let x = 1; x < 27; x += 3) c.fillEllipse(x, 8, 3, 3, x % 6 === 1 ? 'cloth-red' : 'white');
  solid(c, 1, 12, 25, 18, TONES.wood, 1);
  rect(c, 4, 14, 19, 7, 'glass');
  rect(c, 4, 14, 19, 1, 'sky-light');
  rect(c, 6, 17, 3, 3, 'dusk');
  rect(c, 12, 17, 3, 3, 'white');
  solid(c, 2, 21, 23, 2, TONES.wood, 1);
  rect(c, 3, 25, 21, 1, 'wood-dark');
  return c;
}

function kioskTicket() {
  const c = sprite(27, 30);
  solid(c, 0, 0, 27, 4, TONES.blue, 1);
  solid(c, 2, 4, 23, 26, TONES.paper, 1);
  rect(c, 5, 7, 17, 8, 'glass');
  rect(c, 5, 7, 17, 1, 'sky-light');
  rect(c, 3, 15, 21, 2, 'cloth-blue');
  rect(c, 8, 20, 11, 6, 'charcoal');
  rect(c, 9, 21, 9, 1, 'gray');
  rect(c, 12, 12, 3, 2, 'lamp');
  rect(c, 2, 28, 23, 2, 'silver');
  return c;
}

function kioskTiki() {
  const c = sprite(27, 30);
  c.fillPolygon([[0, 9], [13.5, 0], [27, 9]], 'mustard');
  c.fillPolygon([[13.5, 0], [13.5, 9], [0, 9]], 'mustard-light');
  for (let x = 1; x < 27; x += 3) rect(c, x, 8, 1, 3, 'mustard-dark');
  rect(c, 2, 10, 2, 20, 'wood-dark');
  rect(c, 23, 10, 2, 20, 'wood-dark');
  rect(c, 5, 12, 17, 5, 'sky-light');
  rect(c, 8, 13, 3, 3, 'cloth-red');
  rect(c, 16, 13, 3, 3, 'leaf-light');
  solid(c, 4, 17, 19, 3, TONES.wood, 1);
  solid(c, 4, 20, 19, 10, TONES.wood, 1);
  for (let x = 7; x < 22; x += 4) rect(c, x, 21, 1, 8, 'wood-dark');
  return c;
}

export function viewpointProps() {
  return {
    binoculars: three(binocularsClassic, binocularsBox, binocularsTall),
    telescope: three(telescopeBrass, telescopeCoin, telescopeTripod),
    'potted-palm': three(viewPalmCoconut, viewPalmFan, viewPalmBanana),
    'lamp-post': three(lampClassic, lampGlobe, lampHook),
    'info-sign': three(signBoard, signDirections, signMap),
    'flag-pole': three(flagsSea, flagsStripes, flagsPennants),
    'string-light-post': three(
      () => stringLightPostCanvas(0),
      () => stringLightPostCanvas(1),
      () => stringLightPostCanvas(2),
    ),
    kiosk: three(kioskCafe, kioskTicket, kioskTiki),
    bench: three(benchSlats, benchBackless, benchStone),
    'deck-chair': three(chairFold, chairSlat, chairWicker),
    planter: three(planterBedWood, planterBedStone, planterBedMetal),
    'flower-pots': three(potsClay, potsWhite, potsHanging),
    'trash-bin': three(binGreen, binMesh, binWood),
    'bird-bath': three(birdBathStone, birdBathBowl, birdFeeder),
    'parasol-table': three(
      () => parasolTableCanvas(24, 21, 0),
      () => parasolTableCanvas(24, 21, 1),
      () => parasolTableCanvas(24, 21, 2),
    ),
  };
}

export const viewpointGroup = {
  name: 'viewpoint',
  draw() {
    return propSprites('viewpoint', viewpointProps(), []);
  },
};
