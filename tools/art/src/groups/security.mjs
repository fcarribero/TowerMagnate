import { propSprites } from './office.mjs';
import {
  T,
  block,
  canvasOf,
  coatRack,
  corkboard,
  filingCabinet,
  legs,
  lockers,
  marks,
  plantMedium,
  three,
  twoLooks,
  wallClock,
  waterCooler,
} from './daycare.mjs';

// Props of the security office, placed by the client on top of the bare room
// (units/security/empty_day). Looks: `idle` with nobody on shift, `busy` with the officers in
// (screens lit, recorders running, radios charging). Every kind has three variants. No prop
// draws an officer or anyone on a camera feed; the feeds show empty corridors and doors. The sizes
// match the security Kind entries in packages/engine-cs/fixtures/client/interior.json.

// A small camera feed. `theme` 0 is a lobby, 1 a corridor, 2 a night-vision view.
function feed(canvas, left, top, width, height, theme) {
  if (theme === 2) {
    canvas.fillRect(left, top, width, height, 'leaf-dark');
    canvas.fillRect(left, top, width, Math.ceil(height / 2), 'leaf');
    canvas.fillRect(left + 1, top + height - 2, Math.max(1, width - 2), 1, 'leaf-light');
    return;
  }
  canvas.fillRect(left, top, width, height, theme === 0 ? 'sky-light' : 'cloud');
  canvas.fillRect(left, top + height - Math.max(1, Math.floor(height / 3)), width, Math.max(1, Math.floor(height / 3)), theme === 0 ? 'concrete-light' : 'silver');
  if (width >= 5) canvas.fillRect(left + Math.floor(width / 2) - 1, top, 2, height - 1, theme === 0 ? 'glass' : 'wood');
}

// A small screen with a dark bezel. Off it is dark gray with a glint, on it shows a feed.
function monitor(canvas, left, top, width, height, busy, theme) {
  canvas.fillRoundRect(left, top, width, height, 1, 'charcoal');
  if (busy) {
    feed(canvas, left + 1, top + 1, width - 2, height - 2, theme);
  } else {
    canvas.fillRect(left + 1, top + 1, width - 2, height - 2, 'slate');
    canvas.set(left + 1, top + 1, 'gray');
    if (width > 5) canvas.set(left + 2, top + 1, 'gray');
  }
}

function controlDesk(variant, busy) {
  const canvas = canvasOf(42, 17);
  if (variant === 0) {
    block(canvas, 0, 8, 42, 3, T.dark, 2);
    block(canvas, 1, 11, 40, 6, T.dark, 1);
    canvas.fillRect(3, 13, 36, 2, 'ink');
    canvas.fillRect(4, 8, 8, 1, 'gray');
    marks(canvas, [[28, 9, 2, 1, busy ? 'leaf-light' : 'gray'], [32, 9, 2, 1, busy ? 'cloth-red-light' : 'gray'], [36, 9, 2, 1, busy ? 'lamp' : 'gray']]);
    monitor(canvas, 3, 1, 10, 7, busy, 0);
    monitor(canvas, 16, 0, 10, 8, busy, 1);
    monitor(canvas, 29, 1, 10, 7, busy, 2);
  } else if (variant === 1) {
    block(canvas, 0, 8, 42, 3, T.steel, 1);
    block(canvas, 2, 11, 38, 6, T.steel, 1);
    for (const x of [4, 15, 26]) canvas.fillRect(x, 13, 10, 3, 'gray-dark');
    monitor(canvas, 4, 0, 14, 8, busy, 1);
    monitor(canvas, 24, 0, 14, 8, busy, 0);
    canvas.fillRect(19, 6, 4, 2, 'charcoal');
    canvas.fillRect(8, 8, 8, 1, 'silver');
  } else {
    block(canvas, 0, 8, 42, 3, T.paper, 2);
    block(canvas, 1, 11, 40, 6, T.navy, 1);
    canvas.fillRect(4, 13, 34, 1, 'navy-light');
    for (let i = 0; i < 4; i++) monitor(canvas, 2 + i * 10, 2, 9, 6, busy, i % 3);
    canvas.fillRoundRect(18, 6, 6, 2, 1, 'charcoal');
    canvas.set(21, 6, busy ? 'cloth-red-light' : 'slate');
  }
  return canvas;
}

function securityDesk(variant, busy) {
  const canvas = canvasOf(27, 17);
  if (variant === 0) {
    block(canvas, 0, 8, 27, 3, T.wood, 1);
    block(canvas, 1, 11, 6, 6, T.wood, 1);
    block(canvas, 20, 11, 6, 6, T.wood, 1);
    canvas.fillRect(8, 11, 11, 1, 'wood-dark');
    canvas.fillRect(4, 14, 1, 1, 'silver');
    canvas.fillRect(22, 14, 1, 1, 'silver');
    monitor(canvas, 9, 1, 10, 7, busy, 1);
    canvas.fillRect(13, 7, 2, 1, 'charcoal');
    canvas.fillRect(2, 7, 4, 1, 'white');
    canvas.fillRect(2, 6, 4, 1, 'cloud');
    canvas.fillEllipse(21, 5, 4, 3, busy ? 'lamp' : 'cloud');
  } else if (variant === 1) {
    block(canvas, 0, 8, 27, 3, T.steel, 1);
    legs(canvas, [2, 24], 11, 6, 'gray-dark');
    canvas.hline(2, 16, 23, 'gray-dark');
    canvas.fillRoundRect(9, 5, 9, 3, 1, 'charcoal');
    canvas.fillRect(10, 6, 7, 1, busy ? 'sky-light' : 'slate');
    canvas.fillRoundRect(10, 2, 8, 3, 1, 'charcoal');
    canvas.fillRect(11, 3, 6, 1, busy ? 'sky-light' : 'slate');
    canvas.fillRect(3, 7, 4, 1, 'white');
    canvas.fillRect(20, 7, 3, 1, 'cloud');
  } else {
    block(canvas, 0, 8, 27, 3, T.navy, 1);
    block(canvas, 1, 11, 25, 6, T.navy, 1);
    canvas.fillRect(3, 13, 7, 3, 'charcoal');
    canvas.fillRect(4, 14, 5, 1, 'silver');
    canvas.fillRect(12, 13, 12, 1, 'navy-light');
    monitor(canvas, 14, 0, 10, 8, busy, 2);
    canvas.fillRect(18, 7, 2, 1, 'charcoal');
    canvas.fillRect(3, 6, 5, 2, 'white');
    canvas.set(4, 5, 'cloth-red');
  }
  return canvas;
}

function bench(variant) {
  const canvas = canvasOf(21, 9);
  if (variant === 0) {
    for (let i = 0; i < 3; i++) block(canvas, 0, i * 2, 21, 2, T.wood, 0);
    block(canvas, 0, 0, 21, 2, T.wood, 1);
    canvas.hline(0, 3, 21, 'wood-dark');
    block(canvas, 0, 4, 21, 2, T.wood, 1);
    legs(canvas, [2, 18], 6, 3);
    canvas.fillRect(1, 8, 4, 1, 'wood-dark');
    canvas.fillRect(16, 8, 4, 1, 'wood-dark');
  } else if (variant === 1) {
    block(canvas, 0, 3, 21, 2, T.steel, 1);
    for (let x = 2; x < 20; x += 3) canvas.set(x, 4, 'gray-dark');
    canvas.hline(0, 0, 21, 'silver');
    canvas.vline(0, 0, 3, 'gray');
    canvas.vline(20, 0, 3, 'gray');
    legs(canvas, [2, 18], 5, 4, 'gray-dark');
    canvas.hline(2, 7, 17, 'slate');
  } else {
    block(canvas, 0, 3, 21, 3, T.navy, 2);
    block(canvas, 0, 0, 21, 3, T.navy, 1);
    canvas.vline(10, 0, 5, 'charcoal');
    block(canvas, 0, 6, 21, 1, T.steel, 0);
    legs(canvas, [2, 18], 7, 2, 'gray-dark');
  }
  return canvas;
}

function recorderRack(variant, busy) {
  const canvas = canvasOf(14, 27);
  const led = (x, y, color) => canvas.set(x, y, busy ? color : 'slate');
  if (variant === 0) {
    block(canvas, 0, 0, 14, 27, T.dark, 1);
    for (let i = 0; i < 5; i++) {
      const y = 2 + i * 5;
      canvas.fillRect(1, y, 12, 4, 'charcoal');
      canvas.hline(1, y, 12, 'slate');
      canvas.fillRect(2, y + 2, 5, 1, 'gray-dark');
      led(9, y + 2, 'leaf-light');
      led(11, y + 2, i % 2 ? 'cloth-red-light' : 'lamp');
    }
    canvas.fillRect(0, 26, 14, 1, 'ink');
  } else if (variant === 1) {
    canvas.vline(0, 0, 27, 'gray');
    canvas.vline(13, 0, 27, 'gray');
    canvas.hline(0, 0, 14, 'silver');
    canvas.hline(0, 26, 14, 'slate');
    for (let i = 0; i < 4; i++) {
      const y = 2 + i * 6;
      block(canvas, 1, y, 12, 4, T.steel, 1);
      canvas.fillRect(2, y + 1, 6, 1, 'gray-dark');
      led(10, y + 1, 'leaf-light');
      led(11, y + 1, 'lamp');
      led(10, y + 2, 'cloth-red-light');
    }
    canvas.fillRect(1, 25, 12, 1, 'cloth-blue');
  } else {
    block(canvas, 0, 0, 14, 27, T.navy, 1);
    canvas.fillRect(1, 1, 12, 20, 'charcoal');
    canvas.fillRect(2, 2, 10, 18, 'glass');
    canvas.fillRect(2, 2, 2, 18, 'sky-light');
    for (let i = 0; i < 3; i++) {
      canvas.fillRect(3, 4 + i * 5, 8, 3, 'slate');
      canvas.set(10, 5 + i * 5, busy ? 'leaf-light' : 'gray');
    }
    canvas.fillRect(5, 23, 4, 1, 'silver');
    canvas.fillRect(2, 22, 10, 1, 'navy-light');
  }
  return canvas;
}

function monitorWall(variant, busy) {
  const canvas = canvasOf(48, 18);
  if (variant === 0) {
    block(canvas, 0, 0, 48, 18, T.dark, 1);
    for (let i = 0; i < 4; i++) {
      monitor(canvas, 1 + i * 12, 1, 11, 8, busy, i % 3);
      monitor(canvas, 1 + i * 12, 9, 11, 8, busy, (i + 1) % 3);
    }
  } else if (variant === 1) {
    block(canvas, 0, 0, 48, 18, T.steel, 1);
    monitor(canvas, 2, 2, 26, 14, busy, 0);
    for (let i = 0; i < 3; i++) monitor(canvas, 30 + (i % 1) * 0, 2 + i * 5, 17, 4, busy, 1);
    if (busy) canvas.fillRect(8, 8, 6, 1, 'cloud');
  } else {
    block(canvas, 0, 0, 48, 18, T.navy, 1);
    for (let i = 0; i < 3; i++) monitor(canvas, 2 + i * 15, 1, 14, 9, busy, i);
    for (let i = 0; i < 6; i++) monitor(canvas, 2 + i * 7, 11, 6, 5, busy, (i + 1) % 3);
  }
  return canvas;
}

function monitorPair(variant, busy) {
  const canvas = canvasOf(27, 14);
  if (variant === 0) {
    canvas.fillRect(5, 11, 17, 2, 'gray');
    canvas.fillRect(12, 9, 3, 2, 'slate');
    monitor(canvas, 0, 0, 13, 10, busy, 0);
    monitor(canvas, 14, 0, 13, 10, busy, 1);
    canvas.fillRect(0, 10, 13, 1, 'charcoal');
  } else if (variant === 1) {
    canvas.fillRect(5, 9, 2, 3, 'silver');
    canvas.fillRect(20, 9, 2, 3, 'silver');
    canvas.fillRoundRect(2, 12, 8, 2, 1, 'gray');
    canvas.fillRoundRect(17, 12, 8, 2, 1, 'gray');
    monitor(canvas, 0, 0, 13, 9, busy, 1);
    monitor(canvas, 14, 0, 13, 9, busy, 2);
  } else {
    block(canvas, 0, 0, 27, 12, T.navy, 1);
    monitor(canvas, 1, 1, 12, 9, busy, 2);
    monitor(canvas, 14, 1, 12, 9, busy, 0);
    canvas.fillRect(10, 12, 7, 2, 'gray');
    canvas.hline(10, 12, 7, 'silver');
  }
  return canvas;
}

function shield(variant) {
  const canvas = canvasOf(14, 14);
  if (variant === 0) {
    canvas.fillPolygon([[0, 0], [14, 0], [14, 7], [7, 14], [0, 7]], 'navy');
    canvas.fillPolygon([[1, 1], [13, 1], [13, 7], [7, 12], [1, 7]], 'navy-light');
    canvas.fillPolygon([[2, 2], [12, 2], [12, 7], [7, 11], [2, 7]], 'navy');
    canvas.fillPolygon([[7, 3], [8, 6], [11, 6], [8, 8], [9, 10], [7, 8], [5, 10], [6, 8], [3, 6], [6, 6]], 'mustard-light');
  } else if (variant === 1) {
    canvas.fillEllipse(0, 0, 14, 14, 'mustard-dark');
    canvas.fillEllipse(0, 0, 14, 13, 'mustard');
    canvas.fillEllipse(2, 2, 10, 10, 'mustard-light');
    canvas.fillEllipse(3, 3, 8, 8, 'navy');
    canvas.fillRect(6, 4, 2, 6, 'mustard-light');
    canvas.fillRect(4, 6, 6, 2, 'mustard-light');
  } else {
    canvas.fillPolygon([[0, 1], [7, 0], [14, 1], [14, 8], [7, 14], [0, 8]], 'gray-dark');
    canvas.fillPolygon([[1, 2], [7, 1], [13, 2], [13, 8], [7, 12], [1, 8]], 'silver');
    canvas.fillRect(6, 2, 2, 9, 'cloth-red');
    canvas.fillRect(2, 5, 10, 2, 'cloth-red');
    canvas.fillRect(2, 2, 4, 1, 'white');
  }
  return canvas;
}

function floorPlan(variant) {
  const canvas = canvasOf(21, 14);
  if (variant === 0) {
    block(canvas, 0, 0, 21, 14, T.blue, 1);
    canvas.strokeRect(2, 2, 17, 10, 'sky-light');
    canvas.vline(8, 2, 6, 'sky-light');
    canvas.hline(8, 7, 11, 'sky-light');
    canvas.vline(13, 7, 5, 'sky-light');
    canvas.hline(2, 9, 6, 'sky-light');
  } else if (variant === 1) {
    block(canvas, 0, 0, 21, 14, T.paper, 1);
    canvas.fillRect(2, 2, 7, 5, 'sky-light');
    canvas.fillRect(10, 2, 9, 5, 'lamp');
    canvas.fillRect(2, 8, 5, 4, 'leaf');
    canvas.fillRect(8, 8, 11, 4, 'cloth-red-light');
    canvas.set(4, 4, 'white');
    canvas.set(14, 4, 'white');
  } else {
    block(canvas, 0, 0, 21, 14, T.wood, 1);
    canvas.fillRect(1, 1, 19, 12, 'cloud');
    canvas.strokeRect(3, 3, 15, 8, 'gray');
    canvas.hline(3, 7, 15, 'gray');
    canvas.vline(10, 3, 8, 'gray');
    canvas.fillRect(5, 5, 2, 2, 'cloth-red');
    canvas.fillRect(13, 8, 2, 2, 'cloth-red');
  }
  return canvas;
}

function keyCabinet(variant) {
  const canvas = canvasOf(12, 11);
  if (variant === 0) {
    block(canvas, 0, 0, 12, 11, T.steel, 1);
    canvas.fillRect(1, 1, 10, 8, 'charcoal');
    for (const x of [2, 5, 8]) {
      canvas.set(x, 2, 'silver');
      canvas.fillRect(x, 3, 1, 3, 'lamp');
      canvas.set(x + 1, 5, 'cloth-red');
    }
    canvas.fillRect(2, 7, 8, 1, 'slate');
  } else if (variant === 1) {
    block(canvas, 0, 0, 12, 11, T.dark, 1);
    canvas.fillRect(2, 2, 8, 5, 'glass');
    canvas.fillRect(2, 2, 3, 5, 'sky-light');
    canvas.fillRect(4, 3, 1, 2, 'lamp');
    canvas.fillRect(7, 3, 1, 2, 'cloth-red');
    canvas.fillRect(5, 8, 2, 2, 'silver');
  } else {
    block(canvas, 0, 0, 12, 11, T.wood, 1);
    canvas.fillRect(1, 1, 10, 9, 'wood-dark');
    for (let row = 0; row < 2; row++) {
      for (const x of [2, 4, 6, 8]) {
        canvas.set(x, 2 + row * 4, 'silver');
        canvas.fillRect(x, 3 + row * 4, 1, 2, row ? 'cloth-blue-light' : 'lamp');
      }
    }
  }
  return canvas;
}

function radioCharger(variant, busy) {
  const canvas = canvasOf(15, 6);
  const led = busy ? 'leaf-light' : 'gray';
  const radio = (left, body) => {
    canvas.fillRoundRect(left, 0, 4, 5, 1, body);
    canvas.vline(left + 3, 0, 1, 'silver');
    canvas.set(left + 1, 1, 'slate');
    canvas.set(left + 1, 3, 'gray');
  };
  if (variant === 0) {
    block(canvas, 0, 4, 15, 2, T.dark, 1);
    radio(2, 'charcoal');
    radio(9, 'charcoal');
    canvas.set(7, 5, led);
  } else if (variant === 1) {
    block(canvas, 0, 3, 15, 3, T.steel, 1);
    for (const x of [1, 6, 11]) radio(x, 'slate');
    for (const x of [2, 7, 12]) canvas.set(x, 5, led);
  } else {
    block(canvas, 3, 4, 9, 2, T.navy, 1);
    canvas.fillRoundRect(5, 0, 5, 5, 1, 'charcoal');
    canvas.set(9, 0, 'silver');
    canvas.fillRect(6, 1, 3, 1, 'slate');
    canvas.set(7, 5, led);
    canvas.set(3, 5, 'navy-light');
  }
  return canvas;
}

export function securityProps() {
  return {
    'control-desk': three(twoLooks(controlDesk)),
    desk: three(twoLooks(securityDesk)),
    bench: three(bench),
    lockers: three((v) => lockers(v, [T.navy, T.steel, T.mustard][v])),
    'filing-cabinet': three(filingCabinet),
    'water-cooler': three(waterCooler),
    'recorder-rack': three(twoLooks(recorderRack)),
    'coat-rack': three(coatRack),
    'plant-medium': three(plantMedium),
    'monitor-wall': three(twoLooks(monitorWall)),
    'monitor-pair': three(twoLooks(monitorPair)),
    shield: three(shield),
    'floor-plan': three(floorPlan),
    'key-cabinet': three(keyCabinet),
    'radio-charger': three(twoLooks(radioCharger)),
    corkboard: three(corkboard),
    clock: three(wallClock),
  };
}

export const securityGroup = {
  name: 'security',
  draw() {
    return propSprites('security', securityProps(), [[18, 11]]);
  },
};
