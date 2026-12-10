import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { FLOOR_ROW } from './shell.mjs';

// Fixed fittings shared by the unit sprites, drawn flat: two or three tones per material, light
// from the upper left, rounded shapes, no gradients. `base` is the row of the feet, so the
// piece stands on the floor band. No fitting draws a person.

export const FEET = FLOOR_ROW - 1;

// Highlight, base and shadow of each material.
export const TONES = {
  wood: ['wood-light', 'wood', 'wood-dark'],
  metal: ['silver', 'gray', 'slate'],
  steel: ['gray-light', 'gray', 'gray-dark'],
  paper: ['white', 'cloud', 'silver'],
  blue: ['cloth-blue-light', 'cloth-blue', 'cloth-blue-dark'],
  red: ['cloth-red-light', 'cloth-red', 'cloth-red-dark'],
  leaf: ['leaf-light', 'leaf', 'leaf-dark'],
  mustard: ['mustard-light', 'mustard', 'mustard-dark'],
  navy: ['navy-light', 'navy', 'charcoal'],
  dark: ['slate', 'charcoal', 'ink'],
  stone: ['concrete-light', 'concrete', 'concrete-dark'],
};

// The row of the feet on floor `level` of a tall room.
export function feetOf(level = 0) {
  return level * metrics.floorHeight + FEET;
}

// A rounded block: the shadow tone fills the shape, the base tone covers all but its bottom
// row and the highlight runs along the top edge.
export function solid(room, left, top, width, height, tones, radius = 1) {
  const [hi, mid, lo] = tones;
  room.fillRoundRect(left, top, width, height, radius, lo);
  if (height > 2) room.fillRoundRect(left, top, width, height - 1, radius, mid);
  if (width > radius * 2 + 1) room.hline(left + radius, top, width - radius * 2, hi);
}

// A rectangle of a material with a one pixel dark edge, for doors, screens and panels.
export function framed(room, left, top, width, height, fill, edge) {
  room.fillRect(left, top, width, height, edge);
  room.fillRect(left + 1, top + 1, width - 2, height - 2, fill);
}

export function plant(room, left, base, height = 20) {
  const top = base - height;
  room.fillEllipse(left, top + 4, 6, 9, 'leaf-dark');
  room.fillEllipse(left + 6, top + 5, 6, 9, 'leaf-dark');
  room.fillEllipse(left + 1, top + 1, 6, 10, 'leaf');
  room.fillEllipse(left + 5, top, 6, 10, 'leaf');
  room.fillEllipse(left + 3, top + 6, 6, 7, 'leaf');
  room.fillEllipse(left + 3, top + 1, 3, 4, 'leaf-light');
  solid(room, left + 2, base - 5, 8, 6, TONES.paper, 1);
  room.hline(left + 2, base - 5, 8, 'white');
}

export function floorLamp(room, left, base, lit) {
  const top = base - 27;
  room.fillRect(left + 5, top + 8, 2, 17, 'charcoal');
  room.fillEllipse(left + 2, base - 2, 8, 3, 'charcoal');
  room.fillPolygon(
    [
      [left + 3, top],
      [left + 9, top],
      [left + 12, top + 8],
      [left, top + 8],
    ],
    lit ? 'lamp-glow' : 'cloud',
  );
  room.hline(left + 1, top + 6, 10, lit ? 'lamp' : 'silver');
  room.hline(left, top + 7, 12, lit ? 'lamp' : 'silver');
}

// A table lamp whose shade has its top-left corner at (left, top).
export function tableLamp(room, left, top, lit) {
  room.fillPolygon(
    [
      [left + 2, top],
      [left + 8, top],
      [left + 10, top + 6],
      [left, top + 6],
    ],
    lit ? 'lamp-glow' : 'cloud',
  );
  room.hline(left + 1, top + 5, 8, lit ? 'lamp' : 'silver');
  room.fillRect(left + 4, top + 6, 2, 4, 'charcoal');
  room.fillRoundRect(left + 2, top + 10, 6, 2, 1, 'charcoal');
}

// A flat screen whose top-left corner is at (left, top).
export function screen(room, left, top, width, height, lit) {
  room.fillRoundRect(left, top, width, height, 1, 'charcoal');
  const inner = { left: left + 1, top: top + 1, width: width - 2, height: height - 2 };
  if (!lit) {
    room.fillRect(inner.left, inner.top, inner.width, inner.height, 'slate');
    room.fillPolygon(
      [
        [inner.left + 2, inner.top],
        [inner.left + 5, inner.top],
        [inner.left + 2, inner.top + inner.height],
        [inner.left, inner.top + inner.height],
      ],
      'gray',
    );
    return;
  }
  const picture = new PixelCanvas(inner.width, inner.height);
  picture.fillRect(0, 0, inner.width, inner.height, 'sky');
  picture.fillRect(0, 0, inner.width, Math.ceil(inner.height / 3), 'sky-light');
  const hillTop = Math.floor(inner.height * 0.55);
  picture.fillEllipse(2, hillTop, inner.width - 2, inner.height, 'leaf');
  picture.fillEllipse(-3, hillTop + 2, Math.round(inner.width * 0.6), inner.height, 'leaf-dark');
  room.stamp(picture, inner.left, inner.top);
}

// A low wooden cabinet with a flat screen on it, `width` wide.
export function tvStand(room, left, base, width, lit) {
  solid(room, left, base - 8, width, 7, TONES.wood, 1);
  room.hline(left + 2, base - 5, width - 4, 'wood-dark');
  room.fillRect(left + Math.floor(width / 2) - 1, base - 4, 3, 1, 'silver');
  room.fillRect(left + 2, base - 1, 2, 2, 'wood-dark');
  room.fillRect(left + width - 4, base - 1, 2, 2, 'wood-dark');
  const screenWidth = width - 4;
  room.fillRect(left + Math.floor(width / 2) - 2, base - 10, 4, 2, 'charcoal');
  screen(room, left + 2, base - 10 - 13, screenWidth, 13, lit);
}

export function sofa(room, left, base, width = 36, tones = TONES.blue, accent = TONES.red) {
  solid(room, left + 3, base - 15, width - 6, 10, tones, 3);
  const seat = Math.floor((width - 10) / 2);
  solid(room, left + 5, base - 10, seat, 6, tones, 2);
  solid(room, left + 5 + seat + 1, base - 10, seat, 6, tones, 2);
  solid(room, left + 2, base - 5, width - 4, 4, tones, 1);
  solid(room, left, base - 10, 6, 10, tones, 2);
  solid(room, left + width - 6, base - 10, 6, 10, tones, 2);
  room.vline(left + 5 + seat, base - 9, 5, tones[2]);
  solid(room, left + 8, base - 13, 8, 8, accent, 2);
  room.fillRect(left + 2, base - 1, 2, 2, 'wood-dark');
  room.fillRect(left + width - 4, base - 1, 2, 2, 'wood-dark');
}

export function nightstand(room, left, base, width = 14) {
  solid(room, left, base - 11, width, 11, TONES.wood, 1);
  room.hline(left + 1, base - 6, width - 2, 'wood-dark');
  room.fillRect(left + Math.floor(width / 2) - 1, base - 8, 3, 1, 'silver');
  room.fillRect(left + Math.floor(width / 2) - 1, base - 3, 3, 1, 'silver');
  room.fillRect(left + 1, base, 2, 1, 'wood-dark');
  room.fillRect(left + width - 3, base, 2, 1, 'wood-dark');
}

// A bed seen from the side with the headboard at the right end. A made bed has a smooth
// blanket and a plumped pillow; a rumpled one has the blanket pushed down and the pillow askew.
export function bed(room, left, base, width, { blanket = TONES.red, rumpled = false } = {}) {
  const right = left + width;
  solid(room, right - 6, base - 20, 6, 21, TONES.wood, 2);
  solid(room, left, base - 6, width - 5, 5, TONES.wood, 1);
  room.fillRect(left + 2, base - 1, 3, 2, 'wood-dark');
  room.fillRect(right - 10, base - 1, 3, 2, 'wood-dark');
  solid(room, left + 1, base - 11, width - 8, 6, TONES.paper, 2);
  if (rumpled) {
    solid(room, left + 1, base - 11, Math.round((width - 8) * 0.45), 7, blanket, 2);
    solid(room, right - 17, base - 15, 10, 5, TONES.paper, 2);
    room.hline(right - 14, base - 11, 6, 'silver');
    return;
  }
  solid(room, left + 1, base - 12, width - 20, 7, blanket, 2);
  for (let x = left + 8; x < left + width - 20; x += 8) {
    room.vline(x, base - 10, 4, blanket[2]);
  }
  solid(room, right - 17, base - 15, 11, 6, TONES.paper, 3);
}

export function armchair(room, left, base, tones = TONES.mustard) {
  solid(room, left + 1, base - 17, 9, 13, tones, 3);
  solid(room, left + 6, base - 10, 14, 6, tones, 2);
  solid(room, left + 5, base - 12, 4, 9, tones, 2);
  solid(room, left + 17, base - 13, 6, 9, tones, 2);
  room.fillRect(left + 4, base - 1, 2, 2, 'wood-dark');
  room.fillRect(left + 18, base - 1, 2, 2, 'wood-dark');
}

export function coffeeTable(room, left, base, width = 18) {
  solid(room, left, base - 9, width, 3, TONES.wood, 1);
  room.fillRect(left + 2, base - 6, 2, 6, 'wood-dark');
  room.fillRect(left + width - 4, base - 6, 2, 6, 'wood-dark');
}

// A wooden bookcase `width` by `height` filled with rows of books.
export function bookcase(room, left, base, width, height, books = ['cloth-red', 'cloth-blue', 'leaf', 'mustard', 'cloud']) {
  const top = base - height + 1;
  solid(room, left, top, width, height, TONES.wood, 1);
  const rows = Math.floor((height - 3) / 8);
  for (let row = 0; row < rows; row++) {
    const shelfTop = top + 2 + row * 8;
    room.fillRect(left + 2, shelfTop, width - 4, 6, 'wood-dark');
    let x = left + 2;
    let index = row;
    while (x < left + width - 4) {
      const bookWidth = 2 + ((index * 3) % 2);
      const bookHeight = 4 + ((index * 5) % 3);
      room.fillRect(x, shelfTop + 6 - bookHeight, bookWidth, bookHeight, books[index % books.length]);
      x += bookWidth;
      index++;
    }
    room.hline(left + 1, shelfTop + 6, width - 2, 'wood-light');
  }
}

// A metal filing cabinet.
export function cabinet(room, left, base, width = 12, height = 27) {
  const top = base - height + 1;
  solid(room, left, top, width, height, TONES.metal, 1);
  const drawers = Math.floor(height / 9);
  for (let drawer = 0; drawer < drawers; drawer++) {
    const drawerTop = top + 1 + drawer * 9;
    room.hline(left + 1, drawerTop + 8, width - 2, 'slate');
    room.fillRect(left + 3, drawerTop + 3, width - 6, 2, 'slate');
    room.hline(left + 4, drawerTop + 3, width - 8, 'cloud');
  }
}

// A kitchen run: wall cabinet above a counter with cupboards below.
export function counter(room, left, base, width, topColors = TONES.metal) {
  solid(room, left, base - 15, width, 4, topColors, 1);
  solid(room, left + 1, base - 11, width - 2, 11, TONES.wood, 1);
  const doors = Math.max(1, Math.floor(width / 14));
  const step = (width - 2) / doors;
  for (let door = 1; door < doors; door++) {
    room.vline(left + 1 + Math.round(step * door), base - 10, 10, 'wood-dark');
  }
  for (let door = 0; door < doors; door++) {
    room.fillRect(left + 1 + Math.round(step * door) + Math.round(step / 2) - 1, base - 8, 3, 1, 'silver');
  }
  room.fillRect(left + 2, base, 2, 1, 'wood-dark');
  room.fillRect(left + width - 4, base, 2, 1, 'wood-dark');
}

export function wallCabinet(room, left, top, width, height = 9) {
  solid(room, left, top, width, height, TONES.wood, 1);
  const doors = Math.max(1, Math.floor(width / 14));
  const step = width / doors;
  for (let door = 1; door < doors; door++) {
    room.vline(left + Math.round(step * door), top + 1, height - 2, 'wood-dark');
  }
  for (let door = 0; door < doors; door++) {
    room.fillRect(left + Math.round(step * door) + Math.round(step / 2) - 1, top + height - 3, 3, 1, 'silver');
  }
  room.hline(left + 1, top + height, width - 2, 'concrete');
}

// A ceiling strip light, lit or dull.
export function ceilingLight(room, left, width, lit, top = 2) {
  room.fillRoundRect(left, top, width, 2, 1, 'gray');
  room.fillRect(left + 1, top + 2, width - 2, 1, lit ? 'lamp' : 'gray');
}

// A wall clock with its centre at (x, y).
export function clock(room, x, y) {
  room.fillEllipse(x - 4, y - 4, 9, 9, 'silver');
  room.fillEllipse(x - 3, y - 3, 7, 7, 'white');
  room.vline(x, y - 2, 3, 'charcoal');
  room.hline(x, y, 3, 'charcoal');
}

// A cardboard-and-metal box, a crate or a bin, with a lighter lid line.
export function crate(room, left, base, width, height, tones = TONES.wood) {
  solid(room, left, base - height + 1, width, height, tones, 1);
  room.hline(left + 1, base - Math.floor(height / 2), width - 2, tones[2]);
}
