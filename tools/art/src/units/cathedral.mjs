import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { lightsOff, toNight } from '../night.mjs';
import { TONES, solid } from './fittings.mjs';
import { FLOOR_BAND, SLAB_COLORS } from './shell.mjs';

const WIDTH_TILES = 28;
const FLOORS = 4;
const WIDTH = WIDTH_TILES * metrics.tileWidth;
const HEIGHT = FLOORS * metrics.floorHeight;
const SLAB_TOP = HEIGHT - metrics.slabHeight;
const FLOOR_ROW = SLAB_TOP - 1;
const FLOOR_TOP = FLOOR_ROW - FLOOR_BAND + 1;
const FLOOR_COLORS = ['concrete-light', 'concrete', 'concrete', 'concrete-dark'];

const TOWER = { left: 6, width: 54, spireApex: 12, belfryTop: 51, belfryBottom: 87 };
const NAVE_LEFT = TOWER.left + TOWER.width;
const NAVE_RIGHT = WIDTH - 1;
const ROOF = {
  apexX: Math.floor((NAVE_LEFT + NAVE_RIGHT) / 2),
  apexY: 21,
  eaveY: 60,
  thickness: 7,
};
const ROSE = { x: ROOF.apexX, y: 54, radius: 11 };
const LANCET_TOP = 81;
const LANCET_BOTTOM = 150;
const LANCET_WIDTH = 18;
const LANCET_LEFTS = [93, 162, 231];
const PILLAR_XS = [78, 147, 216, 273];
const PEW_LEFTS = [84, 114, 144, 174, 204, 234];
const ALTAR_LEFT = 285;

const stainedColors = ['cloth-blue', 'cloth-red', 'lamp', 'cloth-blue', 'leaf', 'cloth-red'];

function roofLineAt(x) {
  const halfSpan = ROOF.apexX - NAVE_LEFT;
  const distance = Math.abs(x - ROOF.apexX);
  return ROOF.apexY + Math.round(((ROOF.eaveY - ROOF.apexY) * distance) / halfSpan);
}

function drawNaveShell(canvas) {
  for (let x = NAVE_LEFT; x <= NAVE_RIGHT; x++) {
    const roofTop = roofLineAt(x);
    const ceiling = roofTop + ROOF.thickness;
    canvas.fillRect(x, ceiling, 1, FLOOR_TOP - ceiling, 'cloud');
    for (let y = ceiling; y < FLOOR_TOP; y++) {
      const isMortarRow = y % 12 === 0;
      const isMortarJoint = y % 12 < 6 ? x % 24 === 0 : x % 24 === 12;
      if (isMortarRow || isMortarJoint) {
        canvas.set(x, y, 'concrete-light');
      }
    }
    canvas.fillRect(x, roofTop, 1, ROOF.thickness, 'slate');
    canvas.set(x, roofTop + 1, x < ROOF.apexX ? 'gray' : 'slate');
    canvas.set(x, roofTop + 2, x < ROOF.apexX ? 'gray' : 'slate');
    canvas.set(x, roofTop + ROOF.thickness - 1, 'charcoal');
    canvas.set(x, roofTop, 'ink');
  }
  FLOOR_COLORS.forEach((color, row) => {
    canvas.hline(NAVE_LEFT, FLOOR_TOP + row, NAVE_RIGHT - NAVE_LEFT + 1, color);
  });
  canvas.vline(NAVE_RIGHT, roofLineAt(NAVE_RIGHT), FLOOR_ROW - roofLineAt(NAVE_RIGHT) + 1, 'ink');
  canvas.vline(
    NAVE_RIGHT - 1,
    roofLineAt(NAVE_RIGHT) + ROOF.thickness,
    FLOOR_TOP - roofLineAt(NAVE_RIGHT) - ROOF.thickness,
    'concrete',
  );
}

function drawPillar(canvas, x) {
  const top = roofLineAt(x) + ROOF.thickness;
  canvas.fillRect(x - 3, top, 7, FLOOR_TOP - top, 'concrete-light');
  canvas.vline(x - 3, top, FLOOR_TOP - top, 'white');
  canvas.vline(x + 3, top, FLOOR_TOP - top, 'concrete');
  canvas.fillRect(x - 3, top, 7, 2, 'concrete');
  solid(canvas, x - 5, FLOOR_TOP - 5, 11, 5, TONES.stone, 1);
}

// Pointed arch: full width below the arch, narrowing one pixel per row above it.
function lancetRows(left) {
  const rows = [];
  const archRows = Math.floor(LANCET_WIDTH / 2);
  for (let y = LANCET_TOP; y <= LANCET_BOTTOM; y++) {
    const inset = Math.max(0, archRows - (y - LANCET_TOP));
    rows.push({ y, from: left + inset, to: left + LANCET_WIDTH - 1 - inset });
  }
  return rows;
}

function stainedColorAt(x, y) {
  const diamond = Math.floor((x + y) / 6) + Math.floor((x - y + 96) / 6);
  return stainedColors[diamond % stainedColors.length];
}

function drawLancet(canvas, left, lit) {
  const rows = lancetRows(left);
  for (const { y, from, to } of rows) {
    canvas.set(from - 1, y, 'silver');
    canvas.set(to + 1, y, 'silver');
    for (let x = from; x <= to; x++) {
      canvas.set(x, y, lit ? stainedColorAt(x, y) : 'night-deep');
    }
  }
  canvas.hline(left + LANCET_WIDTH / 2 - 2, LANCET_TOP - 1, 4, 'silver');
  canvas.hline(left - 2, LANCET_BOTTOM + 1, LANCET_WIDTH + 4, 'silver');
  canvas.hline(left - 2, LANCET_BOTTOM + 2, LANCET_WIDTH + 4, 'gray');
  for (let y = LANCET_TOP + 15; y < LANCET_BOTTOM; y += 18) {
    canvas.hline(left, y, LANCET_WIDTH, 'charcoal');
  }
  canvas.fillRect(left + LANCET_WIDTH / 2 - 1, LANCET_TOP + 9, 2, LANCET_BOTTOM - LANCET_TOP - 8, 'charcoal');
}

function drawRoseWindow(canvas, lit) {
  const { x: cx, y: cy, radius } = ROSE;
  for (let y = cy - radius - 2; y <= cy + radius + 2; y++) {
    for (let x = cx - radius - 2; x <= cx + radius + 2; x++) {
      const distance = Math.hypot(x - cx, y - cy);
      if (distance > radius + 0.5 && distance <= radius + 2.5) {
        canvas.set(x, y, 'silver');
      } else if (distance <= radius + 0.5) {
        const isSpoke = Math.abs(x - cx) <= 0 || Math.abs(y - cy) <= 0 || Math.abs(Math.abs(x - cx) - Math.abs(y - cy)) <= 0;
        if (isSpoke || distance < 2.5) {
          canvas.set(x, y, 'charcoal');
        } else if (!lit) {
          canvas.set(x, y, 'night-deep');
        } else {
          canvas.set(x, y, distance < radius / 2 ? 'lamp' : stainedColorAt(x, y));
        }
      }
    }
  }
}

// A bell: a gold dome and flare with a lit left side, hung by its crown.
function drawBell(canvas, cx, top, swing) {
  const shift = swing ? 2 : 0;
  canvas.fillRect(cx - 1 + shift, top - 3, 2, 3, 'wood-dark');
  canvas.fillPolygon(
    [
      [cx - 4 + shift, top],
      [cx + 4 + shift, top],
      [cx + 6 + shift, top + 9],
      [cx + 10 + shift, top + 13],
      [cx - 10 + shift, top + 13],
      [cx - 6 + shift, top + 9],
    ],
    'mustard',
  );
  canvas.fillPolygon(
    [
      [cx - 4 + shift, top],
      [cx - 1 + shift, top],
      [cx - 3 + shift, top + 9],
      [cx - 8 + shift, top + 13],
      [cx - 10 + shift, top + 13],
      [cx - 6 + shift, top + 9],
    ],
    'mustard-light',
  );
  canvas.hline(cx - 10 + shift, top + 12, 21, 'mustard-dark');
  canvas.fillEllipse(cx - 2 + shift + (swing ? 2 : 0), top + 12, 4, 4, 'wood-dark');
}

function drawTower(canvas, swingingBell) {
  const { left, width, spireApex, belfryTop, belfryBottom } = TOWER;
  const centre = left + width / 2;

  // The gold cross on top of the spire.
  canvas.fillRect(centre - 1, 0, 3, 12, 'lamp');
  canvas.fillRect(centre - 4, 3, 9, 3, 'lamp');
  canvas.fillRect(centre - 1, 0, 1, 12, 'lamp-glow');

  // The spire: a lit left face and a shaded right face with ink edges.
  canvas.fillPolygon(
    [
      [centre, spireApex],
      [left + width, belfryTop],
      [left, belfryTop],
    ],
    'slate',
  );
  canvas.fillPolygon(
    [
      [centre, spireApex],
      [centre, belfryTop],
      [left, belfryTop],
    ],
    'gray',
  );
  const spireRows = belfryTop - spireApex;
  for (let row = 0; row < spireRows; row++) {
    const half = Math.round(((row + 1) * (width / 2)) / spireRows);
    const y = spireApex + row;
    canvas.set(centre - half, y, 'ink');
    canvas.set(centre - half + 1, y, 'silver');
    canvas.set(centre + half - 1, y, 'ink');
    if (row % 6 === 5) {
      canvas.hline(centre - half + 2, y, half * 2 - 3, 'gray-dark');
    }
  }

  canvas.fillRect(left, belfryTop, width, FLOOR_TOP - belfryTop, 'concrete-light');
  for (let y = belfryTop + 9; y < FLOOR_TOP; y += 9) {
    const offset = (y / 9) % 2 === 0 ? 0 : 6;
    canvas.hline(left + 1, y, width - 2, 'concrete');
    for (let x = left + offset + 3; x < left + width - 1; x += 12) {
      canvas.vline(x, y + 1, 3, 'concrete');
    }
  }
  canvas.vline(left + 1, belfryTop, FLOOR_TOP - belfryTop, 'white');
  canvas.vline(left + 2, belfryTop, FLOOR_TOP - belfryTop, 'white');
  canvas.vline(left + width - 3, belfryTop, FLOOR_TOP - belfryTop, 'concrete');
  canvas.vline(left + width - 2, belfryTop, FLOOR_TOP - belfryTop, 'concrete');
  canvas.hline(left, belfryTop, width, 'ink');
  canvas.vline(left, belfryTop, FLOOR_ROW - belfryTop + 1, 'ink');
  canvas.vline(left + width - 1, belfryTop, FLOOR_TOP - belfryTop, 'concrete-dark');

  const opening = {
    left: left + 12,
    top: belfryTop + 9,
    width: width - 24,
    height: belfryBottom - belfryTop - 15,
  };
  canvas.fillRect(opening.left, opening.top, opening.width, opening.height, 'charcoal');
  canvas.fillRect(opening.left + 3, opening.top - 2, opening.width - 6, 2, 'charcoal');
  canvas.hline(opening.left - 1, opening.top + opening.height, opening.width + 2, 'concrete-dark');
  canvas.hline(centre - 9, opening.top + 1, 18, 'wood-dark');
  canvas.hline(centre - 9, opening.top + 2, 18, 'wood');
  drawBell(canvas, centre, opening.top + 5, swingingBell);
  if (swingingBell) {
    // A white and red bow tied to the bell rope.
    canvas.fillRect(centre + 9, opening.top + 6, 3, 2, 'white');
    canvas.fillRect(centre + 9, opening.top + 8, 3, 2, 'cloth-red');
  }

  for (const slitTop of [belfryBottom + 9, belfryBottom + 39]) {
    canvas.fillRect(centre - 1, slitTop, 3, 12, 'night-deep');
    canvas.vline(centre - 3, slitTop, 12, 'concrete');
    canvas.vline(centre - 2, slitTop, 12, 'concrete');
  }

  // The door: a round-topped plank door with an iron handle.
  const doorTop = FLOOR_TOP - 21;
  canvas.fillRect(centre - 8, doorTop + 6, 16, 15, 'wood-dark');
  canvas.fillEllipse(centre - 8, doorTop, 16, 14, 'wood-dark');
  canvas.fillRect(centre - 6, doorTop + 7, 12, 14, 'wood');
  canvas.fillEllipse(centre - 6, doorTop + 2, 12, 11, 'wood');
  canvas.vline(centre - 5, doorTop + 6, 15, 'wood-light');
  canvas.vline(centre, doorTop + 4, 17, 'wood-dark');
  canvas.fillRect(centre + 3, doorTop + 12, 2, 2, 'lamp');

  FLOOR_COLORS.forEach((color, row) => {
    canvas.hline(left, FLOOR_TOP + row, width, color);
  });
}

function drawAltar(canvas) {
  const left = ALTAR_LEFT;
  const top = FLOOR_TOP - 24;
  // Two steps, the altar table with a white cloth and a red runner.
  solid(canvas, left - 3, FLOOR_TOP - 3, 45, 4, TONES.metal, 1);
  solid(canvas, left, FLOOR_TOP - 7, 39, 5, TONES.metal, 1);
  solid(canvas, left + 4, top + 7, 31, 10, TONES.wood, 1);
  canvas.fillRect(left + 7, top + 12, 25, 5, 'wood-dark');
  solid(canvas, left + 2, top, 35, 8, TONES.paper, 2);
  canvas.fillRect(left + 11, top + 1, 17, 7, 'cloth-red');
  canvas.hline(left + 11, top + 1, 17, 'cloth-red-light');
  // The gold cross on the wall behind.
  canvas.fillRect(left + 18, top - 44, 3, 17, 'lamp');
  canvas.fillRect(left + 14, top - 40, 11, 3, 'lamp');
  canvas.vline(left + 18, top - 44, 17, 'lamp-glow');
  for (const x of [left + 9, left + 28]) {
    canvas.fillRect(x, top - 9, 3, 9, 'white');
    canvas.hline(x, top - 9, 3, 'cloud');
    canvas.fillRect(x, top - 12, 3, 3, 'lamp-glow');
    canvas.set(x + 1, top - 13, 'lamp');
    canvas.fillRect(x - 1, top - 1, 5, 1, 'silver');
  }
}

function drawPews(canvas) {
  for (const left of PEW_LEFTS) {
    const base = FLOOR_TOP;
    solid(canvas, left, base - 14, 3, 14, TONES.wood, 1);
    solid(canvas, left, base - 7, 24, 3, TONES.wood, 1);
    canvas.fillRect(left + 1, base - 4, 2, 4, 'wood-dark');
    canvas.fillRect(left + 20, base - 4, 2, 4, 'wood-dark');
  }
}

function drawChandeliers(canvas) {
  for (const x of [129, 264]) {
    const top = roofLineAt(x) + ROOF.thickness;
    const drop = 90 - top;
    canvas.vline(x, top, drop, 'charcoal');
    canvas.hline(x - 7, top + drop, 15, 'charcoal');
    canvas.fillEllipse(x - 5, top + drop, 11, 6, 'slate');
    for (const dx of [-7, 0, 7]) {
      canvas.fillRect(x + dx - (dx === 0 ? 0 : 0), top + drop - 4, 2, 4, 'white');
      canvas.fillRect(x + dx, top + drop - 7, 2, 3, 'lamp-glow');
    }
  }
}

function drawFlowerStand(canvas, left) {
  const base = FLOOR_TOP;
  canvas.fillRect(left + 3, base - 9, 2, 9, 'silver');
  canvas.fillRoundRect(left, base - 2, 8, 2, 1, 'silver');
  canvas.fillEllipse(left, base - 18, 8, 8, 'leaf');
  canvas.fillEllipse(left + 4, base - 20, 6, 7, 'leaf-light');
  for (const [dx, dy, color] of [
    [1, -17, 'white'],
    [5, -21, 'lamp'],
    [4, -16, 'white'],
    [2, -20, 'cloth-red-light'],
  ]) {
    canvas.fillRect(left + dx, base + dy, 2, 2, color);
  }
}

function drawWeddingDecoration(canvas) {
  // The red carpet down the aisle.
  for (let row = 0; row < 3; row++) {
    canvas.hline(NAVE_LEFT + 3, FLOOR_TOP + row, ALTAR_LEFT - NAVE_LEFT, row === 0 ? 'cloth-red-light' : 'cloth-red');
  }
  for (const left of PEW_LEFTS) {
    const top = FLOOR_TOP - 20;
    canvas.fillRect(left - 1, top, 3, 3, 'white');
    canvas.fillRect(left + 3, top, 3, 3, 'white');
    canvas.fillRect(left + 1, top + 1, 3, 3, 'cloth-red');
  }
  for (const x of [ALTAR_LEFT - 12, WIDTH - 14]) {
    drawFlowerStand(canvas, x);
  }
  // A garland of white and leaves hung between the windows.
  for (let x = NAVE_LEFT + 6; x < NAVE_RIGHT - 6; x++) {
    const sag = Math.round(5 * Math.sin((Math.PI * ((x - NAVE_LEFT - 6) % 34)) / 34));
    canvas.fillRect(x, LANCET_TOP - 12 + sag, 1, 2, 'white');
    if ((x - NAVE_LEFT - 6) % 34 === 0) {
      canvas.fillEllipse(x - 2, LANCET_TOP - 14, 5, 5, 'leaf');
      canvas.fillRect(x - 1, LANCET_TOP - 13, 2, 2, 'white');
    }
  }
  // The wreath on the tower door.
  const centre = TOWER.left + TOWER.width / 2;
  const wreathTop = FLOOR_TOP - 38;
  canvas.fillEllipse(centre - 4, wreathTop, 9, 9, 'leaf');
  canvas.fillEllipse(centre - 2, wreathTop + 2, 5, 5, 'concrete-light');
  canvas.fillRect(centre - 1, wreathTop + 8, 3, 3, 'cloth-red');
  canvas.fillRect(centre - 3, wreathTop + 1, 2, 2, 'white');
  canvas.fillRect(centre + 2, wreathTop + 4, 2, 2, 'white');
}

function drawCathedral(wedding, lit) {
  const canvas = new PixelCanvas(WIDTH, HEIGHT);
  drawNaveShell(canvas);
  PILLAR_XS.forEach((x) => drawPillar(canvas, x));
  LANCET_LEFTS.forEach((left) => drawLancet(canvas, left, lit));
  drawRoseWindow(canvas, lit);
  drawChandeliers(canvas);
  drawPews(canvas);
  drawAltar(canvas);
  drawTower(canvas, wedding);
  if (wedding) {
    drawWeddingDecoration(canvas);
  }
  SLAB_COLORS.forEach((color, row) => {
    canvas.hline(TOWER.left, SLAB_TOP + row, WIDTH - TOWER.left, color);
  });
  return canvas;
}

// Stained glass is only drawn in color while light comes through it: by day from
// outside, and at night only during a wedding, when the nave is lit.
function nightCathedral(wedding) {
  const night = toNight(drawCathedral(wedding, wedding));
  return wedding ? night : lightsOff(night);
}

export const CATHEDRAL_STATES = ['empty', 'wedding'];

export function cathedralSprites() {
  const sprites = [];
  for (const state of CATHEDRAL_STATES) {
    const wedding = state === 'wedding';
    sprites.push({ id: `units/cathedral/${state}_day`, canvas: drawCathedral(wedding, true) });
    sprites.push({ id: `units/cathedral/${state}_night`, canvas: nightCathedral(wedding) });
  }
  return sprites;
}
