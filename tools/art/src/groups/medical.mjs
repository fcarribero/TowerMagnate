import { propSprites } from './office.mjs';
import {
  T,
  block,
  canvasOf,
  legs,
  marks,
  plantMedium,
  sink,
  three,
  twoLooks,
  wallClock,
} from './daycare.mjs';

// Props of the medical center, placed by the client on top of the bare room
// (units/medical-center/empty_day). Looks: `idle` with nobody on shift, `busy` with the staff in
// (monitors lit, a bed slept in, a light box on). Every kind has three variants. No prop draws a
// patient, a nurse or a doctor; they are simulated people. The sizes match the medical-center
// Kind entries in packages/engine-cs/fixtures/client/interior.json.

function wheel(canvas, left, top, size = 3) {
  canvas.fillEllipse(left, top, size, size, 'charcoal');
  canvas.set(left + Math.floor(size / 2), top + Math.floor(size / 2), 'gray');
}

// A hospital bed seen from the side, 45 by 21. Busy means slept in: the blanket is rumpled and
// the pillow is dented.
function hospitalBed(variant, busy) {
  const canvas = canvasOf(45, 21);
  const blanket = [T.blue, T.leaf, T.mustard][variant];
  // Base, legs and wheels.
  block(canvas, 2, 14, 41, 3, T.steel, 1);
  legs(canvas, [5, 39], 17, 2, 'gray-dark');
  wheel(canvas, 3, 18);
  wheel(canvas, 39, 18);
  if (variant === 1) {
    // The head section is raised.
    canvas.fillPolygon([[3, 13], [5, 5], [16, 7], [15, 13]], 'cloud');
    canvas.fillPolygon([[3, 13], [5, 5], [7, 5], [5, 13]], 'white');
    block(canvas, 14, 10, 29, 4, T.paper, 1);
    canvas.fillRoundRect(5, 3, 8, 4, 2, 'white');
    canvas.hline(6, 6, 6, 'cloud');
    block(canvas, 16, 8, 26, 5, blanket, 2);
    block(canvas, 0, 6, 3, 11, T.steel, 1);
  } else {
    block(canvas, 3, 10, 39, 4, T.paper, 1);
    block(canvas, 0, variant === 2 ? 4 : 5, 4, variant === 2 ? 13 : 12, T.steel, 1);
    block(canvas, 41, 9, 4, 8, T.steel, 1);
    canvas.fillRoundRect(5, 6, 10, 4, 2, 'white');
    canvas.hline(6, 9, 8, 'cloud');
    block(canvas, 16, 7, 25, 5, blanket, 2);
  }
  canvas.hline(16, 8, 5, 'white');
  if (variant === 2) {
    canvas.hline(6, 6, 34, 'silver');
    legs(canvas, [8, 22, 36], 6, 5, 'silver');
    canvas.hline(6, 11, 34, 'gray');
  }
  if (busy) {
    canvas.fillEllipse(22, 5, 8, 4, blanket[1]);
    canvas.hline(24, 5, 4, blanket[0]);
    canvas.fillEllipse(32, 6, 7, 3, blanket[1]);
    canvas.hline(24, 9, 14, blanket[2]);
    canvas.fillRect(7, 8, 5, 1, 'silver');
    canvas.hline(6, variant === 1 ? 5 : 7, 4, 'cloud');
  }
  return canvas;
}

function examTable(variant) {
  const canvas = canvasOf(30, 14);
  if (variant === 0) {
    block(canvas, 4, 4, 26, 3, T.blue, 2);
    block(canvas, 0, 3, 6, 4, T.paper, 2);
    canvas.fillEllipse(0, 1, 5, 5, 'white');
    canvas.set(2, 3, 'cloud');
    block(canvas, 10, 7, 14, 4, T.steel, 1);
    block(canvas, 6, 11, 22, 3, T.steel, 1);
  } else if (variant === 1) {
    block(canvas, 0, 3, 30, 3, T.red, 2);
    block(canvas, 3, 6, 24, 8, T.paper, 1);
    for (const x of [5, 15]) {
      canvas.fillRect(x, 8, 9, 5, 'cloud');
      canvas.hline(x, 8, 9, 'white');
      canvas.fillRect(x + 3, 10, 3, 1, 'silver');
    }
    canvas.fillRect(0, 2, 5, 1, 'cloth-red-light');
  } else {
    block(canvas, 0, 3, 30, 3, T.leaf, 2);
    block(canvas, 0, 2, 8, 3, T.leaf, 1);
    canvas.vline(5, 6, 8, 'gray');
    canvas.vline(24, 6, 8, 'gray');
    canvas.hline(5, 9, 20, 'silver');
    canvas.hline(3, 13, 4, 'slate');
    canvas.hline(22, 13, 5, 'slate');
    canvas.fillRect(10, 10, 6, 3, 'silver');
    canvas.hline(10, 10, 6, 'white');
  }
  return canvas;
}

function gurney(variant) {
  const canvas = canvasOf(36, 14);
  if (variant === 0) {
    block(canvas, 0, 3, 36, 4, T.blue, 2);
    canvas.fillRoundRect(1, 1, 8, 3, 1, 'white');
    block(canvas, 1, 7, 34, 2, T.steel, 1);
    canvas.vline(6, 9, 3, 'gray-dark');
    canvas.vline(29, 9, 3, 'gray-dark');
    canvas.fillPolygon([[6, 9], [30, 9], [28, 11], [8, 11]], 'gray');
    wheel(canvas, 2, 11);
    wheel(canvas, 31, 11);
  } else if (variant === 1) {
    block(canvas, 0, 5, 36, 3, T.paper, 2);
    canvas.hline(1, 3, 34, 'silver');
    canvas.vline(1, 3, 3, 'silver');
    canvas.vline(34, 3, 3, 'silver');
    canvas.vline(18, 3, 3, 'silver');
    canvas.fillRect(2, 1, 7, 3, 'cloud');
    block(canvas, 0, 8, 36, 2, T.steel, 1);
    legs(canvas, [4, 31], 10, 2, 'gray-dark');
    wheel(canvas, 3, 11);
    wheel(canvas, 30, 11);
    canvas.fillRect(10, 5, 6, 1, 'cloth-red');
  } else {
    block(canvas, 0, 3, 36, 4, T.red, 2);
    canvas.fillRoundRect(1, 1, 8, 3, 1, 'white');
    canvas.fillRect(22, 3, 13, 4, 'cloth-red-dark');
    canvas.fillRect(22, 3, 13, 1, 'cloth-red');
    block(canvas, 3, 7, 30, 2, T.metal, 1);
    canvas.fillPolygon([[8, 9], [10, 9], [26, 13], [24, 13]], 'gray');
    canvas.fillPolygon([[24, 9], [26, 9], [10, 13], [8, 13]], 'gray');
    wheel(canvas, 5, 11);
    wheel(canvas, 28, 11);
  }
  return canvas;
}

function wheelchair(variant) {
  const canvas = canvasOf(14, 15);
  const seat = [T.blue, T.red, T.dark][variant];
  canvas.fillEllipse(0, 4, 11, 11, 'charcoal');
  canvas.fillEllipse(2, 6, 7, 7, 'clear');
  canvas.set(5, 9, 'silver');
  canvas.hline(3, 9, 5, 'slate');
  canvas.vline(5, 7, 5, 'slate');
  block(canvas, 2, 6, 8, 2, seat, 1);
  block(canvas, 1, 0, 3, 7, seat, 1);
  canvas.hline(0, 0, 3, variant === 2 ? 'gray' : 'silver');
  canvas.vline(10, 8, 4, 'silver');
  canvas.fillRect(10, 12, 4, 1, 'silver');
  canvas.fillEllipse(10, 12, 4, 3, 'charcoal');
  canvas.set(11, 13, 'gray');
  canvas.hline(5, 8, 4, 'gray');
  return canvas;
}

function ivStand(variant) {
  const canvas = canvasOf(8, 24);
  canvas.vline(3, 2, 19, 'silver');
  canvas.vline(4, 2, 19, 'gray');
  canvas.hline(0, 1, 8, 'silver');
  canvas.fillRect(0, 2, 1, 1, 'silver');
  canvas.fillRect(7, 2, 1, 1, 'silver');
  canvas.fillPolygon([[3, 21], [5, 21], [8, 23], [0, 23]], 'slate');
  wheel(canvas, 0, 21, 2);
  wheel(canvas, 6, 21, 2);
  const bag = (x, top, tone) => {
    canvas.fillRoundRect(x, top, 3, 6, 1, 'glass');
    canvas.fillRect(x, top + 3, 3, 3, tone);
    canvas.set(x, top + 1, 'white');
  };
  if (variant === 0) {
    bag(0, 3, 'sky-light');
    canvas.set(1, 9, 'silver');
    canvas.vline(1, 10, 6, 'sky-light');
  } else if (variant === 1) {
    bag(0, 3, 'sky-light');
    bag(5, 3, 'lamp');
    canvas.vline(1, 9, 4, 'sky-light');
    canvas.vline(6, 9, 4, 'lamp');
  } else {
    bag(0, 3, 'cloth-red-light');
    canvas.fillRoundRect(2, 10, 5, 4, 1, 'white');
    canvas.fillRect(3, 11, 3, 1, 'leaf');
    canvas.fillRect(3, 13, 3, 1, 'cloud');
  }
  return canvas;
}

function privacyScreen(variant) {
  const canvas = canvasOf(20, 23);
  const cloth = [T.blue, T.paper, T.leaf][variant];
  for (let i = 0; i < 3; i++) {
    const left = 1 + i * 6;
    block(canvas, left, 1 + (i % 2), 6, 20 - (i % 2), cloth, 1);
    canvas.hline(left, 1 + (i % 2), 6, 'silver');
    canvas.vline(left + 5, 2, 19, cloth[2]);
    if (variant === 1) canvas.fillRect(left + 1, 12, 4, 2, 'leaf');
    if (variant === 2) {
      canvas.fillRect(left + 1, 5, 3, 5, 'sky-light');
      canvas.set(left + 1, 5, 'white');
    }
  }
  legs(canvas, [1, 7, 13, 18], 21, 2, 'gray');
  canvas.hline(0, 22, 20, 'gray');
  return canvas;
}

function receptionDesk(variant) {
  const canvas = canvasOf(30, 15);
  if (variant === 0) {
    block(canvas, 0, 3, 30, 3, T.wood, 1);
    block(canvas, 1, 6, 28, 9, T.wood, 1);
    canvas.fillRect(3, 8, 24, 5, 'wood-dark');
    canvas.fillRect(5, 9, 20, 1, 'wood');
    canvas.fillRect(13, 10, 4, 2, 'white');
    canvas.fillRect(14, 11, 2, 1, 'cloth-red');
    canvas.fillRect(3, 1, 5, 2, 'cloud');
    canvas.set(23, 2, 'cloth-red');
    canvas.fillRect(22, 2, 5, 1, 'silver');
  } else if (variant === 1) {
    block(canvas, 0, 3, 30, 3, T.paper, 2);
    block(canvas, 1, 6, 28, 9, T.blue, 2);
    canvas.fillRect(3, 8, 24, 1, 'cloth-blue-light');
    canvas.fillRect(12, 10, 6, 3, 'white');
    canvas.fillRect(14, 10, 2, 3, 'cloth-red');
    canvas.fillRect(13, 11, 4, 1, 'cloth-red');
    canvas.fillRoundRect(21, 0, 6, 4, 1, 'charcoal');
    canvas.fillRect(22, 1, 4, 2, 'sky-light');
    canvas.fillRect(5, 1, 4, 2, 'white');
  } else {
    block(canvas, 0, 4, 30, 2, T.steel, 1);
    canvas.fillRect(1, 3, 28, 1, 'glass');
    block(canvas, 1, 6, 28, 9, T.steel, 1);
    for (let x = 4; x < 27; x += 5) canvas.vline(x, 7, 7, 'gray-dark');
    canvas.fillRect(13, 9, 4, 3, 'cloth-blue');
    canvas.fillRoundRect(3, 1, 6, 3, 1, 'charcoal');
    canvas.fillRect(4, 2, 4, 1, 'leaf-light');
    canvas.fillEllipse(23, 1, 4, 3, 'lamp');
    canvas.fillRect(24, 0, 2, 1, 'mustard-dark');
  }
  return canvas;
}

function waitingChairs(variant) {
  const canvas = canvasOf(30, 12);
  if (variant === 0) {
    for (let i = 0; i < 3; i++) {
      const left = i * 10;
      block(canvas, left, 1, 9, 5, T.blue, 2);
      block(canvas, left, 6, 9, 2, T.blue, 1);
      canvas.vline(left + 4, 8, 2, 'gray');
    }
    canvas.hline(2, 10, 26, 'gray');
    legs(canvas, [3, 13, 23], 10, 2, 'slate');
  } else if (variant === 1) {
    block(canvas, 0, 3, 30, 4, T.red, 2);
    block(canvas, 0, 0, 30, 3, T.red, 1);
    canvas.vline(10, 1, 6, 'cloth-red-dark');
    canvas.vline(20, 1, 6, 'cloth-red-dark');
    block(canvas, 1, 7, 28, 2, T.steel, 1);
    legs(canvas, [3, 26], 9, 3, 'gray-dark');
    canvas.hline(1, 11, 5, 'slate');
    canvas.hline(24, 11, 5, 'slate');
  } else {
    for (let i = 0; i < 3; i++) {
      const left = i * 10 + 1;
      block(canvas, left, 0, 7, 6, T.wood, 1);
      canvas.fillRect(left + 1, 1, 5, 3, 'wood-light');
      block(canvas, left, 6, 8, 2, T.wood, 1);
      legs(canvas, [left, left + 7], 8, 4);
    }
  }
  return canvas;
}

function medicineCabinet(variant) {
  const canvas = canvasOf(27, 21);
  const frame = [T.paper, T.wood, T.steel][variant];
  block(canvas, 0, 0, 27, 19, frame, 1);
  legs(canvas, [2, 24], 19, 2, frame[2]);
  const door = (left, width) => {
    canvas.fillRect(left, 2, width, 15, 'charcoal');
    canvas.fillRect(left + 1, 3, width - 2, 13, variant === 2 ? 'glass' : 'sky-light');
  };
  door(2, 10);
  door(15, 10);
  canvas.vline(13, 2, 15, frame[2]);
  canvas.vline(12, 2, 15, frame[1]);
  for (const left of [3, 16]) {
    canvas.hline(left, 8, 8, frame[1]);
    marks(canvas, [[left + 1, 5, 2, 3, 'cloth-red'], [left + 4, 4, 2, 4, 'white'], [left + 7, 6, 1, 2, 'lamp']]);
    marks(canvas, [[left + 1, 11, 3, 3, 'cloth-blue'], [left + 5, 12, 3, 2, 'white']]);
  }
  canvas.hline(0, 0, 27, frame[0]);
  if (variant === 2) canvas.fillRect(10, 18, 7, 1, 'gray-dark');
  return canvas;
}

function vitalsMonitor(variant, busy) {
  const canvas = canvasOf(12, 21);
  const face = busy ? 'charcoal' : 'slate';
  if (variant === 0) {
    block(canvas, 0, 0, 12, 9, T.dark, 2);
    canvas.fillRect(1, 1, 10, 7, face);
    canvas.vline(5, 9, 9, 'gray');
    canvas.vline(6, 9, 9, 'slate');
    canvas.fillPolygon([[1, 20], [5, 18], [7, 18], [11, 20]], 'gray');
    canvas.hline(0, 20, 12, 'slate');
  } else if (variant === 1) {
    block(canvas, 0, 2, 12, 8, T.paper, 2);
    canvas.fillRect(1, 3, 10, 6, face);
    block(canvas, 1, 10, 10, 9, T.steel, 1);
    canvas.fillRect(3, 12, 6, 1, 'gray-dark');
    canvas.fillRect(3, 14, 6, 1, 'gray-dark');
    wheel(canvas, 1, 18);
    wheel(canvas, 8, 18);
  } else {
    canvas.fillRoundRect(2, 0, 8, 6, 1, 'charcoal');
    canvas.fillRect(3, 1, 6, 4, face);
    canvas.vline(5, 6, 13, 'silver');
    canvas.vline(6, 6, 13, 'gray');
    canvas.fillRoundRect(3, 8, 6, 4, 1, 'cloud');
    canvas.fillRect(4, 9, 2, 2, 'cloth-red');
    canvas.fillRect(0, 19, 12, 2, 'slate');
    canvas.hline(0, 19, 12, 'gray');
  }
  if (busy) {
    const inner = variant === 1 ? [2, 4, 8, 4] : variant === 2 ? [3, 1, 6, 4] : [2, 2, 8, 5];
    const [x, y, w, h] = inner;
    const mid = y + Math.floor(h / 2);
    for (let i = 0; i < w; i++) {
      const dy = [0, 0, 0, -1, 1, 0, 0, 0][i % 8];
      canvas.set(x + i, Math.min(y + h - 1, Math.max(y, mid + dy)), 'leaf-light');
    }
    canvas.set(x + w - 1, y, 'cloth-red-light');
  }
  return canvas;
}

function cross(canvas, left, top, size, color) {
  const arm = Math.max(2, Math.round(size / 3));
  const offset = Math.floor((size - arm) / 2);
  canvas.fillRect(left + offset, top, arm, size, color);
  canvas.fillRect(left, top + offset, size, arm, color);
}

function redCross(variant) {
  const canvas = canvasOf(18, 15);
  if (variant === 0) {
    canvas.fillRoundRect(0, 0, 18, 15, 3, 'cloud');
    canvas.fillRoundRect(0, 0, 18, 14, 3, 'white');
    cross(canvas, 4, 2, 10, 'cloth-red');
    cross(canvas, 4, 2, 10, 'cloth-red');
    canvas.fillRect(8, 3, 1, 3, 'cloth-red-light');
  } else if (variant === 1) {
    block(canvas, 0, 0, 18, 15, T.red, 2);
    cross(canvas, 4, 2, 10, 'white');
    canvas.fillRect(7, 5, 4, 4, 'cloud');
    canvas.fillRect(8, 5, 2, 4, 'white');
  } else {
    canvas.fillEllipse(0, 0, 18, 15, 'leaf-dark');
    canvas.fillEllipse(0, 0, 18, 14, 'leaf');
    canvas.fillEllipse(2, 1, 14, 11, 'white');
    cross(canvas, 4, 2, 10, 'cloth-red');
  }
  return canvas;
}

function lightBox(variant, busy) {
  const canvas = canvasOf(21, 14);
  const panel = (left, width) => {
    canvas.fillRect(left, 2, width, 11, busy ? 'cloud' : 'charcoal');
    if (busy) {
      canvas.fillRect(left, 2, width, 11, 'lamp-glow');
      canvas.fillRect(left + 1, 3, width - 2, 9, 'white');
      const mid = left + Math.floor(width / 2);
      canvas.vline(mid, 3, 9, 'silver');
      for (let y = 4; y < 11; y += 2) {
        canvas.hline(left + 1, y, Math.floor((width - 2) / 2) - 1, 'cloud');
        canvas.hline(mid + 2, y, Math.floor((width - 2) / 2) - 1, 'cloud');
      }
    } else {
      canvas.hline(left + 1, 3, 3, 'slate');
    }
  };
  if (variant === 0) {
    block(canvas, 0, 1, 21, 13, T.steel, 1);
    panel(2, 17);
  } else if (variant === 1) {
    block(canvas, 0, 1, 21, 13, T.paper, 1);
    panel(2, 8);
    panel(11, 8);
    canvas.vline(10, 2, 11, 'silver');
  } else {
    block(canvas, 0, 1, 21, 13, T.dark, 1);
    panel(2, 17);
    canvas.fillRect(8, 0, 5, 2, 'gray');
    canvas.fillRect(9, 0, 3, 1, 'silver');
  }
  return canvas;
}

function eyeChart(variant) {
  const canvas = canvasOf(11, 15);
  const frame = [T.paper, T.wood, T.navy][variant];
  block(canvas, 0, 0, 11, 15, frame, 1);
  canvas.fillRect(1, 1, 9, 13, 'white');
  if (variant === 2) {
    for (let row = 0; row < 5; row++) {
      for (let col = 0; col < row + 1 && col < 4; col++) {
        canvas.fillRect(2 + col * 2, 2 + row * 2, 1, 1, 'charcoal');
      }
    }
    canvas.fillRect(2, 12, 7, 1, 'cloth-red');
    return canvas;
  }
  canvas.fillRect(3, 2, 5, 3, 'charcoal');
  canvas.fillRect(4, 3, 3, 1, 'white');
  canvas.fillRect(2, 6, 7, 2, 'charcoal');
  canvas.fillRect(3, 6, 1, 2, 'white');
  canvas.fillRect(7, 6, 1, 2, 'white');
  for (let x = 2; x < 9; x += 2) canvas.set(x, 9, 'charcoal');
  for (let x = 2; x < 9; x++) canvas.set(x, 11, x % 2 ? 'slate' : 'gray');
  if (variant === 1) canvas.fillRect(1, 13, 9, 1, 'cloth-red');
  return canvas;
}

function firstAid(variant) {
  const canvas = canvasOf(12, 9);
  if (variant === 0) {
    block(canvas, 0, 0, 12, 9, T.paper, 1);
    cross(canvas, 3, 1, 6, 'cloth-red');
    canvas.hline(0, 0, 12, 'white');
  } else if (variant === 1) {
    block(canvas, 0, 0, 12, 9, T.leaf, 1);
    cross(canvas, 3, 1, 6, 'white');
    canvas.set(5, 3, 'cloud');
  } else {
    block(canvas, 0, 2, 12, 7, T.red, 2);
    canvas.fillRect(4, 0, 4, 2, 'cloth-red-dark');
    canvas.fillRect(5, 1, 2, 1, 'cloth-red');
    cross(canvas, 4, 3, 5, 'white');
    canvas.fillRect(4, 5, 5, 1, 'white');
  }
  return canvas;
}

export function medicalProps() {
  return {
    'hospital-bed': three(twoLooks(hospitalBed)),
    'exam-table': three(examTable),
    gurney: three(gurney),
    wheelchair: three(wheelchair),
    'iv-stand': three(ivStand),
    'privacy-screen': three(privacyScreen),
    'reception-desk': three(receptionDesk),
    'waiting-chairs': three(waitingChairs),
    'medicine-cabinet': three(medicineCabinet),
    'vitals-monitor': three(twoLooks(vitalsMonitor)),
    sink: three(sink),
    'plant-medium': three(plantMedium),
    'red-cross': three(redCross),
    'light-box': three(twoLooks(lightBox)),
    'eye-chart': three(eyeChart),
    'first-aid': three(firstAid),
    clock: three(wallClock),
  };
}

export const medicalGroup = {
  name: 'medical',
  draw() {
    return propSprites('medical', medicalProps(), [[21, 12]]);
  },
};
