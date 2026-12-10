import { PixelCanvas } from '../canvas.mjs';
import { TONES, solid } from '../units/fittings.mjs';
import { propSprites } from './office.mjs';

// Rooftop pool props, placed by the client on top of the bare open deck
// (units/rooftop-pool/empty_day): deck furniture beside the basin and floats and a ladder in the
// water. Every prop has one look, `idle`, and three variants. Nobody is drawn in a prop;
// swimmers walk in as people. Flat tones, light from the upper left, no outlines.
// The sizes here must match InteriorSpecs.RooftopPool in
// apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

// Small drawing helpers shared with the terrace, viewpoint and helipad groups.

export function sprite(width, height) {
  return new PixelCanvas(width, height);
}

export function idle(canvas) {
  return { idle: canvas };
}

export function rect(canvas, left, top, width, height, color) {
  canvas.fillRect(left, top, width, height, color);
}

// A leaf or blade from (x0, y0) to (x1, y1), widest in the middle.
export function blade(canvas, x0, y0, x1, y1, width, color) {
  const dx = x1 - x0;
  const dy = y1 - y0;
  const length = Math.hypot(dx, dy) || 1;
  const nx = (-dy / length) * (width / 2);
  const ny = (dx / length) * (width / 2);
  const mx = x0 + dx * 0.45;
  const my = y0 + dy * 0.45;
  canvas.fillPolygon(
    [
      [x0, y0],
      [mx + nx, my + ny],
      [x1, y1],
      [mx - nx, my - ny],
    ],
    color,
  );
}

// A thick line between two points, drawn as a polygon.
export function stroke(canvas, x0, y0, x1, y1, width, color) {
  const dx = x1 - x0;
  const dy = y1 - y0;
  const length = Math.hypot(dx, dy) || 1;
  const nx = (-dy / length) * (width / 2);
  const ny = (dx / length) * (width / 2);
  canvas.fillPolygon(
    [
      [x0 + nx, y0 + ny],
      [x1 + nx, y1 + ny],
      [x1 - nx, y1 - ny],
      [x0 - nx, y0 - ny],
    ],
    color,
  );
}

// The top half of an ellipse, `colorAt(x, y)` picking the color of each pixel.
export function dome(canvas, left, top, width, height, colorAt) {
  const radiusX = width / 2;
  for (let y = top; y < top + height; y++) {
    for (let x = left; x < left + width; x++) {
      const dx = (x + 0.5 - (left + radiusX)) / radiusX;
      const dy = (y + 0.5 - (top + height)) / height;
      if (dx * dx + dy * dy <= 1) canvas.set(x, y, colorAt(x, y));
    }
  }
}

// Water ripples under a float: the bottom rows are the water line.
function water(canvas, rows = 1) {
  const top = canvas.height - rows;
  rect(canvas, 0, top, canvas.width, rows, 'sky-light');
  for (let x = 1; x < canvas.width - 1; x += 4) canvas.set(x, top, 'white');
}

// Deck, in front.

// A sun lounger seen from the side, back raised at the left.
function loungerPadded() {
  const c = sprite(24, 9);
  c.fillPolygon([[1, 0], [5, 0], [9, 5], [4, 5]], 'white');
  c.fillPolygon([[1, 0], [3, 0], [6, 5], [4, 5]], 'cloud');
  solid(c, 4, 4, 20, 3, TONES.paper, 1);
  rect(c, 8, 4, 3, 3, 'cloth-blue');
  rect(c, 14, 4, 3, 3, 'cloth-blue');
  rect(c, 5, 7, 2, 2, 'silver');
  rect(c, 20, 7, 2, 2, 'silver');
  rect(c, 6, 7, 14, 1, 'gray');
  return c;
}

function loungerSlatted() {
  const c = sprite(24, 9);
  c.fillPolygon([[0, 1], [3, 0], [8, 5], [5, 6]], 'wood');
  c.fillPolygon([[0, 1], [3, 0], [4, 1], [1, 2]], 'wood-light');
  for (let x = 6; x < 23; x += 3) rect(c, x, 4, 2, 2, 'wood-light');
  rect(c, 6, 5, 17, 1, 'wood');
  rect(c, 5, 6, 18, 1, 'wood-dark');
  rect(c, 6, 7, 2, 2, 'wood-dark');
  rect(c, 20, 7, 2, 2, 'wood-dark');
  solid(c, 9, 3, 9, 2, TONES.blue, 1);
  return c;
}

function loungerLow() {
  const c = sprite(24, 9);
  solid(c, 2, 2, 5, 4, TONES.mustard, 2);
  solid(c, 5, 4, 19, 3, TONES.mustard, 1);
  c.fillPolygon([[8, 4], [13, 4], [13, 7], [8, 7]], 'white');
  rect(c, 8, 4, 5, 1, 'cloud');
  rect(c, 4, 7, 3, 2, 'wood-dark');
  rect(c, 19, 7, 3, 2, 'wood-dark');
  rect(c, 7, 7, 12, 1, 'mustard-dark');
  return c;
}

// A folding deck chair.
function chairCanvas() {
  const c = sprite(14, 14);
  c.fillPolygon([[1, 0], [4, 0], [9, 8], [6, 8]], 'cloth-blue');
  c.fillPolygon([[1, 0], [2, 0], [7, 8], [6, 8]], 'cloth-blue-light');
  solid(c, 5, 7, 8, 2, TONES.blue, 1);
  stroke(c, 5, 9, 12, 13, 1.4, 'wood');
  stroke(c, 12, 9, 5, 13, 1.4, 'wood-dark');
  stroke(c, 1, 0, 6, 13, 1.2, 'wood');
  rect(c, 8, 5, 5, 1, 'wood-light');
  rect(c, 12, 5, 1, 4, 'wood');
  return c;
}

function chairDirector() {
  const c = sprite(14, 14);
  rect(c, 2, 0, 1, 14, 'wood');
  rect(c, 11, 0, 1, 14, 'wood-dark');
  solid(c, 3, 1, 8, 4, TONES.red, 1);
  solid(c, 2, 7, 10, 2, TONES.red, 1);
  stroke(c, 3, 9, 10, 13, 1.2, 'wood-light');
  stroke(c, 10, 9, 3, 13, 1.2, 'wood');
  rect(c, 1, 6, 12, 1, 'wood-light');
  return c;
}

function chairSling() {
  const c = sprite(14, 14);
  c.fillPolygon([[0, 3], [3, 1], [11, 8], [10, 10], [4, 10], [0, 7]], 'white');
  c.fillPolygon([[2, 2], [4, 1], [6, 3], [3, 5]], 'cloth-red');
  c.fillPolygon([[6, 5], [8, 6], [10, 9], [8, 9]], 'cloth-red');
  stroke(c, 1, 3, 4, 13, 1.2, 'silver');
  stroke(c, 11, 8, 8, 13, 1.2, 'gray');
  rect(c, 3, 13, 7, 1, 'gray');
  return c;
}

// A small table with a drink on it.
function sideTableRound() {
  const c = sprite(8, 11);
  rect(c, 3, 0, 2, 3, 'glass');
  rect(c, 4, 0, 1, 1, 'cloth-red');
  rect(c, 3, 2, 2, 1, 'lamp');
  solid(c, 0, 3, 8, 2, TONES.wood, 1);
  rect(c, 3, 5, 2, 5, 'wood-dark');
  rect(c, 1, 10, 6, 1, 'wood-dark');
  return c;
}

function sideTableSquare() {
  const c = sprite(8, 11);
  rect(c, 1, 1, 3, 2, 'cloth-blue');
  rect(c, 1, 1, 3, 1, 'cloth-blue-light');
  rect(c, 5, 0, 2, 3, 'white');
  solid(c, 0, 3, 8, 7, TONES.paper, 1);
  rect(c, 1, 5, 6, 1, 'silver');
  rect(c, 3, 6, 2, 1, 'gray');
  rect(c, 1, 10, 2, 1, 'gray');
  rect(c, 5, 10, 2, 1, 'gray');
  return c;
}

function sideTableStool() {
  const c = sprite(8, 11);
  rect(c, 2, 2, 4, 1, 'lamp-glow');
  rect(c, 2, 3, 4, 1, 'lamp');
  rect(c, 2, 0, 4, 1, 'leaf');
  solid(c, 0, 4, 8, 7, TONES.mustard, 3);
  rect(c, 1, 6, 6, 1, 'mustard-dark');
  rect(c, 1, 8, 6, 1, 'mustard-dark');
  return c;
}

function coolerRed() {
  const c = sprite(12, 9);
  solid(c, 0, 0, 12, 3, TONES.paper, 2);
  rect(c, 4, 0, 4, 1, 'gray');
  solid(c, 0, 3, 12, 6, TONES.red, 1);
  rect(c, 1, 4, 10, 1, 'cloth-red-light');
  rect(c, 5, 5, 2, 1, 'white');
  return c;
}

function coolerBlue() {
  const c = sprite(12, 9);
  solid(c, 0, 0, 12, 3, TONES.paper, 1);
  rect(c, 4, 1, 4, 1, 'silver');
  solid(c, 0, 3, 12, 5, TONES.blue, 1);
  rect(c, 2, 8, 2, 1, 'charcoal');
  rect(c, 8, 8, 2, 1, 'charcoal');
  rect(c, 11, 4, 1, 3, 'silver');
  return c;
}

function coolerBasket() {
  const c = sprite(12, 9);
  c.fillPolygon([[2, 3], [4, 0], [8, 0], [10, 3]], 'mustard-light');
  rect(c, 4, 0, 4, 1, 'mustard-dark');
  solid(c, 0, 3, 12, 6, TONES.mustard, 1);
  for (let x = 1; x < 11; x += 3) rect(c, x, 4, 1, 4, 'mustard-dark');
  rect(c, 0, 5, 12, 1, 'mustard-dark');
  rect(c, 5, 3, 2, 2, 'cloth-red');
  return c;
}

// A bar cart.
function barCartWood() {
  const c = sprite(15, 14);
  rect(c, 2, 0, 2, 5, 'leaf');
  rect(c, 2, 0, 2, 1, 'leaf-dark');
  rect(c, 6, 1, 2, 4, 'dusk');
  rect(c, 6, 1, 2, 1, 'wood-dark');
  rect(c, 10, 2, 3, 3, 'glass');
  solid(c, 0, 5, 15, 2, TONES.wood, 1);
  rect(c, 3, 8, 2, 2, 'glass');
  rect(c, 7, 8, 3, 2, 'cloth-red');
  rect(c, 11, 8, 2, 2, 'glass');
  solid(c, 0, 10, 15, 2, TONES.wood, 1);
  rect(c, 1, 5, 1, 8, 'wood-dark');
  rect(c, 13, 5, 1, 8, 'wood-dark');
  c.fillEllipse(0, 12, 3, 2, 'charcoal');
  c.fillEllipse(12, 12, 3, 2, 'charcoal');
  return c;
}

function barCartMetal() {
  const c = sprite(15, 14);
  c.fillEllipse(3, 0, 9, 5, 'silver');
  rect(c, 3, 3, 9, 2, 'gray');
  rect(c, 5, 1, 5, 1, 'white');
  rect(c, 0, 5, 15, 1, 'glass');
  rect(c, 0, 6, 15, 1, 'gray');
  rect(c, 2, 7, 1, 6, 'silver');
  rect(c, 12, 7, 1, 6, 'gray');
  rect(c, 3, 8, 2, 3, 'cloth-blue');
  rect(c, 6, 9, 5, 2, 'white');
  rect(c, 0, 11, 15, 1, 'glass');
  rect(c, 0, 12, 15, 1, 'gray');
  c.fillEllipse(1, 12, 3, 2, 'charcoal');
  c.fillEllipse(11, 12, 3, 2, 'charcoal');
  return c;
}

function barCartTiki() {
  const c = sprite(15, 14);
  c.fillPolygon([[0, 4], [3, 0], [12, 0], [15, 4]], 'mustard');
  c.fillPolygon([[3, 0], [12, 0], [13, 2], [2, 2]], 'mustard-light');
  for (let x = 1; x < 15; x += 3) rect(c, x, 3, 1, 2, 'mustard-dark');
  rect(c, 2, 4, 1, 8, 'wood-dark');
  rect(c, 12, 4, 1, 8, 'wood-dark');
  rect(c, 3, 5, 3, 2, 'cloth-red');
  rect(c, 7, 5, 2, 2, 'white');
  rect(c, 10, 5, 2, 2, 'leaf-light');
  solid(c, 1, 7, 13, 5, TONES.wood, 1);
  rect(c, 3, 9, 9, 1, 'wood-dark');
  c.fillEllipse(0, 12, 3, 2, 'charcoal');
  c.fillEllipse(12, 12, 3, 2, 'charcoal');
  return c;
}

// Deck, at the back.

function canopyStripes(first, second, count) {
  return (x) => (Math.floor(x / count) % 2 === 0 ? first : second);
}

function pole(c, x, top, bottom, color = 'silver') {
  rect(c, x, top, 2, bottom - top, color);
  rect(c, x, top, 1, bottom - top, 'white');
}

function base(c, left, width, top, tones) {
  solid(c, left, top, width, 3, tones, 1);
}

function parasolRound() {
  const c = sprite(21, 33);
  dome(c, 0, 0, 21, 11, canopyStripes('cloth-red', 'white', 3));
  rect(c, 0, 10, 21, 1, 'cloth-red-dark');
  pole(c, 10, 10, 30);
  rect(c, 10, 0, 1, 2, 'silver');
  base(c, 5, 11, 30, TONES.stone);
  return c;
}

function parasolFlat() {
  const c = sprite(21, 33);
  c.fillPolygon([[10.5, 0], [21, 8], [0, 8]], 'sky-light');
  c.fillPolygon([[10.5, 0], [14, 0], [21, 8], [14, 8]], 'sky');
  c.fillPolygon([[10.5, 0], [7, 0], [0, 8], [7, 8]], 'white');
  rect(c, 0, 8, 21, 1, 'cloth-blue');
  for (let x = 1; x < 21; x += 4) rect(c, x, 9, 2, 1, 'cloth-blue');
  pole(c, 10, 9, 30, 'wood');
  base(c, 4, 13, 30, TONES.paper);
  return c;
}

function parasolThatch() {
  const c = sprite(21, 33);
  c.fillPolygon([[10.5, 0], [21, 11], [0, 11]], 'mustard');
  c.fillPolygon([[10.5, 0], [10.5, 11], [0, 11]], 'mustard-light');
  for (let x = 2; x < 20; x += 3) rect(c, x, 9, 1, 3, 'mustard-dark');
  rect(c, 0, 11, 21, 1, 'mustard-dark');
  pole(c, 10, 12, 30, 'wood');
  rect(c, 11, 12, 1, 18, 'wood-dark');
  base(c, 6, 9, 30, TONES.wood);
  return c;
}

// A lifeguard chair: a backrest or roof, a seat high up on legs and a ladder.
function chairLegs(c, frame) {
  stroke(c, 3, 13, 1, 31, 1.4, frame);
  stroke(c, 10, 13, 12, 31, 1.4, frame);
  rect(c, 2, 20, 10, 1, frame);
  rect(c, 1, 26, 12, 1, frame);
  rect(c, 13, 13, 1, 20, frame);
  rect(c, 17, 13, 1, 20, frame);
  for (const y of [16, 19, 22, 25, 28, 31]) rect(c, 14, y, 3, 1, 'silver');
}

function lifeguardWood() {
  const c = sprite(18, 33);
  solid(c, 0, 0, 10, 12, TONES.paper, 1);
  for (const y of [2, 6, 10]) rect(c, 1, y, 8, 2, 'cloth-red');
  solid(c, 0, 12, 14, 2, TONES.wood, 1);
  chairLegs(c, 'wood');
  return c;
}

function lifeguardRoof() {
  const c = sprite(18, 33);
  c.fillPolygon([[0, 4], [3, 0], [10, 0], [13, 4]], 'cloth-blue');
  c.fillPolygon([[3, 0], [10, 0], [11, 2], [2, 2]], 'cloth-blue-light');
  rect(c, 0, 4, 13, 1, 'cloth-blue-dark');
  rect(c, 1, 5, 1, 7, 'white');
  rect(c, 11, 5, 1, 7, 'cloud');
  solid(c, 0, 12, 14, 2, TONES.paper, 1);
  chairLegs(c, 'cloud');
  return c;
}

function lifeguardSteel() {
  const c = sprite(18, 33);
  solid(c, 0, 1, 10, 11, TONES.steel, 1);
  for (let x = 2; x < 9; x += 2) rect(c, x, 2, 1, 9, 'gray-dark');
  c.fillEllipse(3, 4, 6, 6, 'cloth-red');
  c.fillEllipse(5, 6, 2, 2, 'gray');
  solid(c, 0, 12, 14, 2, TONES.steel, 1);
  chairLegs(c, 'silver');
  return c;
}

// Potted plants share a pot.
function pot(c, left, top, width, height, tones) {
  solid(c, left, top, width, height, tones, 1);
  rect(c, left - 1, top, width + 2, 2, tones[1]);
  rect(c, left - 1, top, width + 2, 1, tones[0]);
}

const TERRACOTTA = ['dusk', 'wood-light', 'wood'];

function palmCoconut() {
  const c = sprite(18, 27);
  stroke(c, 9, 20, 10, 8, 2, 'wood');
  rect(c, 9, 8, 1, 12, 'wood-light');
  for (const [x, y] of [[9, 12], [10, 15], [9, 18]]) rect(c, x, y, 2, 1, 'wood-dark');
  blade(c, 10, 8, 0, 6, 4, 'leaf');
  blade(c, 10, 8, 17, 6, 4, 'leaf-dark');
  blade(c, 10, 8, 2, 14, 4, 'leaf-dark');
  blade(c, 10, 8, 16, 14, 4, 'leaf');
  blade(c, 10, 8, 5, 0, 4, 'leaf-light');
  blade(c, 10, 8, 13, 0, 4, 'leaf-light');
  c.fillEllipse(9, 8, 3, 3, 'wood-dark');
  pot(c, 4, 21, 10, 6, TERRACOTTA);
  return c;
}

function palmFan() {
  const c = sprite(18, 27);
  for (const [x, w, color] of [
    [2, 5, 'leaf-dark'], [6, 6, 'leaf'], [10, 5, 'leaf-dark'], [4, 5, 'leaf'], [8, 5, 'leaf-light'],
  ]) {
    c.fillEllipse(x, 3, w, 18, color);
  }
  c.fillEllipse(0, 9, 5, 12, 'leaf-dark');
  c.fillEllipse(13, 8, 5, 13, 'leaf');
  rect(c, 8, 8, 1, 13, 'leaf-dark');
  pot(c, 4, 21, 10, 6, TONES.paper);
  return c;
}

function palmBanana() {
  const c = sprite(18, 27);
  blade(c, 9, 21, 1, 3, 7, 'leaf');
  blade(c, 9, 21, 16, 5, 7, 'leaf-dark');
  blade(c, 9, 21, 9, 0, 7, 'leaf-light');
  blade(c, 9, 21, 3, 10, 5, 'leaf-dark');
  blade(c, 9, 21, 15, 12, 5, 'leaf');
  stroke(c, 9, 21, 9, 2, 1, 'leaf-dark');
  pot(c, 4, 21, 10, 6, TONES.stone);
  return c;
}

// An outdoor shower.
function showerChrome() {
  const c = sprite(8, 24);
  c.fillEllipse(0, 0, 6, 3, 'silver');
  rect(c, 1, 0, 3, 1, 'white');
  rect(c, 4, 2, 2, 2, 'gray');
  rect(c, 5, 3, 2, 18, 'silver');
  rect(c, 5, 3, 1, 18, 'white');
  rect(c, 2, 11, 3, 2, 'cloth-blue');
  rect(c, 0, 21, 8, 3, 'slate');
  rect(c, 1, 21, 6, 1, 'gray');
  return c;
}

function showerPanel() {
  const c = sprite(8, 24);
  solid(c, 0, 4, 8, 17, TONES.wood, 1);
  for (const x of [2, 4, 6]) rect(c, x, 5, 1, 15, 'wood-dark');
  c.fillEllipse(1, 1, 6, 3, 'silver');
  rect(c, 3, 3, 2, 2, 'gray');
  rect(c, 3, 12, 2, 2, 'cloth-blue-light');
  rect(c, 0, 21, 8, 3, 'concrete');
  rect(c, 1, 22, 6, 1, 'concrete-dark');
  return c;
}

function showerFoot() {
  const c = sprite(8, 24);
  solid(c, 1, 6, 5, 16, TONES.stone, 2);
  rect(c, 2, 8, 1, 12, 'concrete-light');
  rect(c, 2, 4, 4, 3, 'silver');
  rect(c, 3, 2, 2, 2, 'gray');
  rect(c, 2, 0, 4, 2, 'silver');
  rect(c, 6, 10, 2, 2, 'silver');
  rect(c, 0, 22, 8, 2, 'concrete-dark');
  return c;
}

// Towels folded on a rack.
function towelWood() {
  const c = sprite(11, 15);
  rect(c, 0, 0, 1, 15, 'wood');
  rect(c, 10, 0, 1, 15, 'wood-dark');
  rect(c, 0, 0, 11, 1, 'wood-light');
  rect(c, 1, 1, 4, 10, 'white');
  rect(c, 1, 1, 1, 10, 'cloud');
  rect(c, 1, 8, 4, 1, 'cloth-blue');
  rect(c, 6, 1, 4, 8, 'cloth-blue');
  rect(c, 6, 1, 1, 8, 'cloth-blue-light');
  rect(c, 0, 11, 11, 1, 'wood-light');
  rect(c, 1, 12, 9, 2, 'cloth-red');
  rect(c, 1, 12, 9, 1, 'cloth-red-light');
  rect(c, 0, 14, 11, 1, 'wood-dark');
  return c;
}

function towelLadder() {
  const c = sprite(11, 15);
  c.fillPolygon([[1, 0], [3, 0], [3, 15], [0, 15]], 'silver');
  c.fillPolygon([[8, 0], [10, 0], [11, 15], [8, 15]], 'gray');
  for (const [y, color] of [[2, 'cloth-red'], [6, 'white'], [10, 'mustard']]) {
    rect(c, 2, y, 8, 3, color);
    rect(c, 2, y, 8, 1, 'white');
    rect(c, 2, y + 2, 8, 1, 'cloud');
  }
  rect(c, 2, 2, 8, 1, 'cloth-red-light');
  rect(c, 2, 10, 8, 1, 'mustard-light');
  return c;
}

function towelBasket() {
  const c = sprite(11, 15);
  c.fillEllipse(0, 0, 5, 5, 'white');
  c.fillEllipse(6, 1, 5, 4, 'cloth-blue');
  rect(c, 1, 2, 3, 1, 'cloud');
  rect(c, 6, 2, 4, 1, 'cloth-blue-light');
  c.fillEllipse(2, 4, 7, 5, 'mustard-light');
  solid(c, 0, 6, 11, 9, TONES.mustard, 1);
  for (let y = 8; y < 14; y += 2) rect(c, 1, y, 9, 1, 'mustard-dark');
  rect(c, 3, 7, 1, 7, 'mustard-dark');
  rect(c, 7, 7, 1, 7, 'mustard-dark');
  return c;
}

// Planters.
function planterWood() {
  const c = sprite(15, 8);
  for (const [x, y, w, h, color] of [[1, 0, 5, 5, 'leaf-dark'], [4, 0, 6, 5, 'leaf'], [9, 1, 5, 4, 'leaf-dark']]) {
    c.fillEllipse(x, y, w, h, color);
  }
  c.fillEllipse(5, 0, 3, 3, 'leaf-light');
  solid(c, 0, 4, 15, 4, TONES.wood, 1);
  rect(c, 2, 5, 11, 1, 'wood-dark');
  return c;
}

function planterRound() {
  const c = sprite(15, 8);
  for (const [x, color] of [[2, 'cloth-red'], [6, 'lamp'], [10, 'stress-pink']]) {
    c.fillEllipse(x, 0, 3, 3, color);
  }
  c.fillEllipse(0, 1, 15, 4, 'leaf');
  c.fillEllipse(0, 2, 7, 3, 'leaf-dark');
  for (const x of [3, 7, 11]) rect(c, x, 1, 1, 1, 'white');
  solid(c, 1, 4, 13, 4, TONES.stone, 2);
  return c;
}

function planterGrass() {
  const c = sprite(15, 8);
  for (let x = 1; x < 14; x += 2) {
    const height = 5 - ((x * 7) % 3);
    blade(c, x + 0.5, 4, x + 0.5 + ((x % 3) - 1) * 1.5, 4 - height, 1.6, x % 4 === 1 ? 'leaf-light' : 'leaf');
  }
  solid(c, 0, 4, 15, 4, TONES.paper, 1);
  rect(c, 0, 4, 15, 1, 'white');
  rect(c, 1, 6, 13, 1, 'silver');
  return c;
}

// In the pool: short props that sit on the water, with their lower rows under it.

function ringLifebuoy() {
  const c = sprite(12, 6);
  c.fillEllipse(0, 0, 12, 5, 'white');
  c.fillEllipse(3, 1, 6, 3, 'sky');
  for (const x of [1, 9]) rect(c, x, 1, 2, 3, 'cloth-red');
  rect(c, 3, 0, 6, 1, 'cloud');
  water(c);
  return c;
}

function ringDonut() {
  const c = sprite(12, 6);
  c.fillEllipse(0, 0, 12, 5, 'cloth-blue');
  c.fillEllipse(3, 1, 6, 3, 'sky');
  rect(c, 2, 1, 4, 1, 'cloth-blue-light');
  water(c);
  return c;
}

function ringNoodle() {
  const c = sprite(12, 6);
  c.fillEllipse(0, 1, 12, 8, 'leaf');
  c.fillEllipse(2, 3, 8, 6, 'sky-light');
  c.fillEllipse(1, 1, 5, 2, 'leaf-light');
  c.fillRect(0, 4, 12, 2, 'sky-light');
  water(c);
  return c;
}

function flamingo() {
  const c = sprite(18, 9);
  c.fillEllipse(0, 0, 4, 3, 'stress-pink');
  rect(c, 0, 1, 1, 1, 'dusk');
  rect(c, 3, 3, 2, 3, 'stress-pink');
  c.fillEllipse(3, 4, 15, 4, 'stress-pink');
  c.fillEllipse(10, 4, 7, 3, 'cheek');
  rect(c, 5, 4, 4, 1, 'white');
  water(c);
  return c;
}

function swan() {
  const c = sprite(18, 9);
  c.fillEllipse(0, 0, 4, 3, 'white');
  rect(c, 0, 1, 1, 1, 'dusk');
  rect(c, 3, 2, 2, 4, 'white');
  c.fillEllipse(2, 4, 16, 4, 'white');
  rect(c, 11, 5, 5, 1, 'cloud');
  c.fillEllipse(10, 3, 6, 3, 'cloud');
  water(c);
  return c;
}

function lilo() {
  const c = sprite(18, 9);
  c.fillRoundRect(0, 4, 18, 4, 2, 'stress-pink');
  c.fillRoundRect(0, 3, 5, 3, 1, 'cheek');
  for (const x of [6, 10, 14]) rect(c, x, 4, 2, 3, 'white');
  rect(c, 1, 4, 16, 1, 'cheek');
  c.fillEllipse(12, 0, 4, 4, 'lamp');
  rect(c, 12, 1, 2, 1, 'lamp-glow');
  water(c);
  return c;
}

function duckLeft() {
  const c = sprite(12, 8);
  c.fillEllipse(0, 0, 5, 5, 'lamp');
  rect(c, 0, 2, 2, 1, 'dusk');
  rect(c, 2, 1, 1, 1, 'ink');
  c.fillEllipse(2, 3, 10, 4, 'lamp');
  c.fillEllipse(7, 2, 5, 3, 'lamp-glow');
  rect(c, 9, 4, 2, 1, 'mustard');
  water(c);
  return c;
}

function duckRight() {
  const c = duckLeft();
  const flipped = sprite(12, 8);
  for (let y = 0; y < 8; y++) for (let x = 0; x < 12; x++) flipped.pixels[y * 12 + x] = c.get(11 - x, y);
  rect(flipped, 4, 1, 3, 1, 'white');
  return flipped;
}

function turtle() {
  const c = sprite(12, 8);
  c.fillEllipse(2, 1, 9, 6, 'leaf');
  c.fillEllipse(3, 1, 4, 3, 'leaf-light');
  rect(c, 5, 4, 5, 1, 'leaf-dark');
  c.fillEllipse(0, 3, 3, 3, 'leaf-light');
  rect(c, 1, 4, 1, 1, 'ink');
  rect(c, 9, 6, 2, 1, 'leaf-light');
  water(c);
  return c;
}

// A chrome ladder on the edge of the basin, over the coping and into the water.
function ladderChrome() {
  const c = sprite(11, 9);
  c.fillEllipse(0, 0, 4, 4, 'silver');
  c.fillEllipse(7, 0, 4, 4, 'silver');
  rect(c, 1, 2, 1, 7, 'white');
  rect(c, 8, 2, 1, 7, 'gray');
  rect(c, 2, 2, 1, 7, 'silver');
  rect(c, 9, 2, 1, 7, 'silver');
  for (const y of [4, 7]) rect(c, 2, y, 7, 1, 'silver');
  return c;
}

function ladderSteps() {
  const c = sprite(11, 9);
  solid(c, 1, 0, 9, 3, TONES.paper, 1);
  solid(c, 2, 3, 7, 3, TONES.paper, 1);
  solid(c, 3, 6, 5, 3, TONES.paper, 1);
  rect(c, 3, 0, 5, 1, 'cloud');
  return c;
}

function ladderWood() {
  const c = sprite(11, 9);
  rect(c, 0, 0, 3, 1, 'wood-light');
  rect(c, 8, 0, 3, 1, 'wood-light');
  rect(c, 0, 1, 2, 8, 'wood');
  rect(c, 9, 1, 2, 8, 'wood-dark');
  for (const y of [3, 6]) rect(c, 2, y, 7, 2, 'wood-light');
  rect(c, 2, 4, 7, 1, 'wood');
  rect(c, 2, 7, 7, 1, 'wood');
  return c;
}

const three = (a, b, c) => [idle(a()), idle(b()), idle(c())];

export function poolProps() {
  return {
    lounger: three(loungerPadded, loungerSlatted, loungerLow),
    'deck-chair': three(chairCanvas, chairDirector, chairSling),
    'side-table': three(sideTableRound, sideTableSquare, sideTableStool),
    cooler: three(coolerRed, coolerBlue, coolerBasket),
    'bar-cart': three(barCartWood, barCartMetal, barCartTiki),
    parasol: three(parasolRound, parasolFlat, parasolThatch),
    'lifeguard-chair': three(lifeguardWood, lifeguardRoof, lifeguardSteel),
    'potted-palm': three(palmCoconut, palmFan, palmBanana),
    'shower-post': three(showerChrome, showerPanel, showerFoot),
    'towel-stand': three(towelWood, towelLadder, towelBasket),
    planter: three(planterWood, planterRound, planterGrass),
    'pool-ring': three(ringLifebuoy, ringDonut, ringNoodle),
    'flamingo-float': three(flamingo, swan, lilo),
    'duck-float': three(duckLeft, duckRight, turtle),
    'pool-ladder': three(ladderChrome, ladderSteps, ladderWood),
  };
}

export const poolGroup = {
  name: 'pool',
  draw() {
    return propSprites('pool', poolProps(), []);
  },
};
