import { propSprites } from './office.mjs';
import { T, clockTrio, cv, post, solid, trio } from './library.mjs';

// Spa props at 12 px per tile, placed by the client on top of the bare spa room
// (units/spa/empty_day). The spa is always lit, so every prop has only the `idle` look. Every
// kind has three variants that differ in shape or material. Nobody is drawn in a prop: the
// towels and robes lie on a table or hang on a rack by themselves.
// The sizes must match the spa entry of packages/engine-cs/fixtures/client/interior.json.

function flame(canvas, x, y) {
  canvas.set(x, y, 'lamp-glow');
  canvas.set(x, y + 1, 'lamp');
}

function candle(canvas, left, base, height, tones = T.paper) {
  canvas.fillRect(left, base - height, 2, height, tones[1]);
  canvas.vline(left, base - height, height, tones[0]);
  flame(canvas, left, base - height - 2);
}

function massageTable(style) {
  const canvas = cv(33, 14);
  if (style === 0) {
    // A padded table with a rolled towel at the head and wooden legs.
    solid(canvas, 0, 5, 33, 4, T.paper, 2);
    canvas.fillRoundRect(0, 5, 33, 2, 1, 'white');
    canvas.hline(2, 8, 29, 'silver');
    canvas.fillRoundRect(1, 2, 7, 4, 2, 'cloth-blue');
    canvas.hline(2, 2, 5, 'cloth-blue-light');
    canvas.fillRect(9, 9, 15, 1, 'wood-dark');
    post(canvas, 2, 9, 5, T.wood, 3);
    post(canvas, 28, 9, 5, T.wood, 3);
    canvas.hline(5, 12, 23, 'wood-dark');
  } else if (style === 1) {
    // A low platform with a mattress and a folded sheet.
    solid(canvas, 0, 8, 33, 6, T.wood, 1);
    canvas.hline(2, 11, 29, 'wood-dark');
    solid(canvas, 1, 3, 31, 5, T.mustard, 2);
    canvas.fillRoundRect(22, 1, 9, 3, 1, 'white');
    canvas.hline(23, 1, 7, 'cloud');
    canvas.fillRoundRect(2, 2, 5, 2, 1, 'cloth-red');
  } else {
    // A folding table with a face hole, steel legs and a sheet.
    canvas.fillRoundRect(0, 4, 33, 5, 2, 'slate');
    canvas.fillRoundRect(0, 3, 33, 5, 2, 'leaf');
    canvas.hline(2, 3, 29, 'leaf-light');
    canvas.fillRoundRect(1, 1, 6, 4, 2, 'leaf-dark');
    canvas.fillRoundRect(2, 2, 3, 2, 1, 'charcoal');
    canvas.fillRect(20, 3, 10, 1, 'white');
    [4, 27].forEach((x) => {
      canvas.fillPolygon([[x, 9], [x + 2, 9], [x + 4, 14], [x + 2, 14]], 'gray');
      canvas.fillPolygon([[x + 4, 9], [x + 2, 9], [x - 2, 14], [x, 14]], 'silver');
    });
  }
  return canvas;
}

function hotTub(style) {
  const canvas = cv(30, 14);
  if (style === 0) {
    // A round wooden tub, staves and two hoops, water on top.
    canvas.fillRoundRect(0, 3, 30, 11, 3, 'wood-dark');
    canvas.fillRoundRect(0, 3, 30, 10, 3, 'wood');
    for (let x = 4; x < 30; x += 5) canvas.vline(x, 5, 8, 'wood-dark');
    canvas.hline(1, 8, 28, 'gray');
    canvas.hline(1, 12, 28, 'gray');
    canvas.fillEllipse(1, 0, 28, 6, 'wood-light');
    canvas.fillEllipse(3, 1, 24, 4, 'sky');
    canvas.fillEllipse(6, 1, 10, 2, 'sky-light');
  } else if (style === 1) {
    // A stone tub with a flat rim, two jets and the water level.
    solid(canvas, 0, 3, 30, 11, T.stone, 2);
    canvas.fillRoundRect(2, 1, 26, 5, 2, 'concrete-dark');
    canvas.fillRoundRect(3, 2, 24, 3, 1, 'sky');
    canvas.hline(5, 2, 12, 'sky-light');
    canvas.fillEllipse(6, 8, 3, 3, 'gray');
    canvas.fillEllipse(21, 8, 3, 3, 'gray');
    canvas.hline(0, 12, 30, 'concrete-dark');
  } else {
    // A tiled sunken tub: blue tile band and a white rim.
    canvas.fillRoundRect(0, 1, 30, 13, 4, 'cloud');
    canvas.fillRoundRect(0, 1, 30, 12, 4, 'white');
    canvas.fillRoundRect(2, 3, 26, 9, 3, 'cloth-blue');
    canvas.fillRoundRect(3, 4, 24, 5, 2, 'sky');
    canvas.hline(6, 4, 10, 'sky-light');
    for (let x = 3; x < 27; x += 4) canvas.vline(x, 10, 2, 'cloth-blue-dark');
    canvas.hline(2, 9, 26, 'cloth-blue-light');
  }
  return canvas;
}

function loungeChair(style) {
  const canvas = cv(24, 12);
  if (style === 0) {
    // A low wooden lounger with a thick cushion and a head roll.
    solid(canvas, 0, 6, 24, 3, T.wood, 1);
    solid(canvas, 2, 2, 20, 5, T.paper, 2);
    canvas.fillRoundRect(0, 1, 7, 6, 3, 'white');
    canvas.hline(1, 1, 5, 'white');
    canvas.hline(3, 6, 18, 'silver');
    post(canvas, 1, 9, 3, T.wood, 3);
    post(canvas, 20, 9, 3, T.wood, 3);
  } else if (style === 1) {
    // A curved chaise in rattan with a blue pad.
    canvas.fillPolygon([[0, 3], [8, 1], [24, 6], [24, 9], [0, 9]], 'mustard-dark');
    canvas.fillPolygon([[0, 3], [8, 1], [24, 6], [23, 7], [1, 7]], 'mustard');
    canvas.fillRoundRect(3, 2, 17, 4, 2, 'cloth-blue');
    canvas.hline(4, 2, 12, 'cloth-blue-light');
    for (let x = 2; x < 23; x += 3) canvas.set(x, 8, 'mustard-light');
    canvas.fillRect(1, 9, 3, 3, 'wood-dark');
    canvas.fillRect(20, 9, 3, 3, 'wood-dark');
  } else {
    // A reclined padded chair with a steel frame and a thin headrest.
    canvas.fillRoundRect(0, 2, 8, 6, 3, 'cloth-red');
    canvas.hline(1, 2, 5, 'cloth-red-light');
    solid(canvas, 4, 5, 20, 3, T.red, 1);
    canvas.fillRect(2, 8, 20, 1, 'gray');
    canvas.fillRect(3, 8, 2, 4, 'slate');
    canvas.fillRect(19, 8, 2, 4, 'slate');
    canvas.fillRoundRect(21, 4, 3, 3, 1, 'cloth-red-dark');
  }
  return canvas;
}

function pedicureChair(style) {
  const canvas = cv(18, 17);
  if (style === 0) {
    // A high back chair, a seat, and a foot basin in front.
    canvas.fillRoundRect(0, 0, 8, 11, 3, 'cloth-blue-dark');
    canvas.fillRoundRect(0, 0, 8, 10, 3, 'cloth-blue');
    canvas.hline(1, 1, 5, 'cloth-blue-light');
    solid(canvas, 0, 8, 12, 4, T.blue, 1);
    canvas.fillRect(3, 12, 4, 3, 'slate');
    canvas.fillRoundRect(2, 15, 9, 2, 1, 'charcoal');
    canvas.fillRoundRect(11, 11, 7, 6, 2, 'white');
    canvas.fillRoundRect(12, 11, 5, 2, 1, 'sky');
  } else if (style === 1) {
    // A leather chair on a pedestal with a rounded footrest.
    canvas.fillRoundRect(0, 0, 9, 11, 4, 'wood-dark');
    canvas.fillRoundRect(0, 0, 9, 10, 4, 'wood');
    canvas.hline(2, 1, 5, 'wood-light');
    solid(canvas, 0, 8, 13, 4, T.wood, 2);
    canvas.fillRect(4, 12, 3, 3, 'gray');
    canvas.fillRoundRect(1, 15, 9, 2, 1, 'charcoal');
    canvas.fillRoundRect(13, 11, 5, 3, 1, 'wood');
    canvas.fillRect(14, 14, 3, 3, 'wood-dark');
  } else {
    // A white massage chair with a footbath tray below the seat.
    canvas.fillRoundRect(0, 0, 8, 11, 3, 'silver');
    canvas.fillRoundRect(0, 0, 8, 10, 3, 'white');
    canvas.fillRoundRect(2, 2, 4, 6, 2, 'cloud');
    solid(canvas, 0, 8, 12, 4, T.paper, 1);
    canvas.fillRect(3, 12, 4, 3, 'gray');
    canvas.fillRoundRect(1, 15, 9, 2, 1, 'slate');
    canvas.fillRoundRect(11, 12, 7, 5, 2, 'mustard');
    canvas.fillRoundRect(12, 12, 5, 2, 1, 'sky');
  }
  return canvas;
}

function footBath(style) {
  const canvas = cv(15, 9);
  if (style === 0) {
    canvas.fillRoundRect(0, 2, 15, 7, 3, 'wood-dark');
    canvas.fillRoundRect(0, 2, 15, 6, 3, 'wood');
    canvas.fillEllipse(1, 0, 13, 5, 'wood-light');
    canvas.fillEllipse(2, 1, 11, 3, 'sky');
    canvas.hline(4, 1, 5, 'sky-light');
    canvas.hline(1, 5, 13, 'gray');
  } else if (style === 1) {
    // A white basin on a short stand with flower petals on the water.
    canvas.fillRoundRect(0, 0, 15, 6, 3, 'white');
    canvas.fillRoundRect(1, 1, 13, 3, 2, 'sky');
    canvas.set(5, 2, 'cloth-red-light');
    canvas.set(8, 2, 'cloth-red-light');
    canvas.set(10, 3, 'cloth-red');
    canvas.hline(0, 5, 15, 'silver');
    canvas.fillRect(3, 6, 9, 2, 'cloud');
    canvas.fillRect(2, 8, 11, 1, 'gray');
  } else {
    // A plastic tub in blue with two round jets on the side.
    solid(canvas, 0, 1, 15, 8, T.blue, 3);
    canvas.fillRoundRect(2, 0, 11, 3, 1, 'sky');
    canvas.hline(3, 0, 6, 'sky-light');
    canvas.fillEllipse(3, 5, 3, 3, 'cloud');
    canvas.fillEllipse(9, 5, 3, 3, 'cloud');
    canvas.set(4, 6, 'gray');
    canvas.set(10, 6, 'gray');
  }
  return canvas;
}

function towelStack(canvas, left, top, width, count, names) {
  for (let i = 0; i < count; i++) {
    const y = top - (i + 1) * 3;
    const [light, base] = names[i % names.length];
    canvas.fillRoundRect(left, y, width, 3, 1, base);
    canvas.hline(left + 1, y, width - 2, light);
  }
}

const TOWEL = [
  ['white', 'cloud'],
  ['sky-light', 'sky'],
  ['cloth-blue-light', 'cloth-blue'],
];

function towelShelf(style) {
  const canvas = cv(18, 24);
  if (style === 0) {
    // A wooden shelf unit with three shelves of folded towels.
    solid(canvas, 0, 0, 18, 24, T.wood, 1);
    canvas.fillRect(2, 2, 14, 20, 'wood-dark');
    [8, 15].forEach((y) => canvas.fillRect(2, y, 14, 2, 'wood'));
    canvas.fillRect(2, 22, 14, 2, 'wood');
    towelStack(canvas, 3, 8, 12, 2, TOWEL);
    towelStack(canvas, 3, 15, 12, 2, [TOWEL[1], TOWEL[0]]);
    towelStack(canvas, 3, 22, 12, 2, [TOWEL[2], TOWEL[0]]);
  } else if (style === 1) {
    // Rolled towels standing in cubbies.
    solid(canvas, 0, 0, 18, 24, T.stone, 1);
    canvas.fillRect(1, 1, 16, 22, 'concrete-dark');
    canvas.hline(1, 11, 16, 'concrete');
    for (let row = 0; row < 2; row++) {
      for (let col = 0; col < 3; col++) {
        const top = 2 + row * 11;
        const [light, base] = TOWEL[(row + col) % 3];
        canvas.fillEllipse(2 + col * 5, top + 1, 4, 8, base);
        canvas.vline(3 + col * 5, top + 2, 6, light);
      }
    }
    canvas.fillRect(0, 22, 18, 2, 'concrete');
  } else {
    // A steel frame with towels hanging over the rails.
    post(canvas, 0, 0, 24, T.steel, 2);
    post(canvas, 16, 0, 24, T.steel, 2);
    [3, 11].forEach((y, i) => {
      canvas.fillRect(0, y, 18, 1, 'silver');
      const [light, base] = TOWEL[i];
      canvas.fillRect(3, y, 5, 7, base);
      canvas.vline(3, y, 7, light);
      const [light2, base2] = TOWEL[i + 1];
      canvas.fillRect(10, y, 5, 5, base2);
      canvas.vline(10, y, 5, light2);
    });
    towelStack(canvas, 3, 23, 12, 2, [TOWEL[0], TOWEL[2]]);
    canvas.fillRect(0, 22, 18, 2, 'gray');
  }
  return canvas;
}

function bamboo(style) {
  const canvas = cv(12, 24);
  const cane = (x, top, height, tones) => {
    canvas.fillRect(x, top, 2, height, tones[1]);
    canvas.vline(x, top, height, tones[0]);
    for (let y = top + 3; y < top + height; y += 5) canvas.hline(x, y, 2, tones[2]);
  };
  if (style === 0) {
    // Three canes in a ceramic pot with leaf tufts.
    cane(3, 2, 15, T.leaf);
    cane(6, 0, 17, T.leaf);
    cane(9, 4, 13, T.leaf);
    canvas.fillEllipse(0, 4, 4, 2, 'leaf-light');
    canvas.fillEllipse(8, 1, 4, 2, 'leaf-light');
    canvas.fillEllipse(5, 6, 4, 2, 'leaf');
    solid(canvas, 1, 16, 10, 8, T.paper, 2);
    canvas.hline(1, 16, 10, 'white');
    canvas.hline(2, 19, 8, 'silver');
  } else if (style === 1) {
    // Tall canes in a round dark pot with pebbles.
    cane(2, 3, 17, T.leaf);
    cane(5, 0, 20, T.leaf);
    cane(8, 5, 15, T.leaf);
    canvas.fillEllipse(0, 2, 5, 2, 'leaf');
    canvas.fillEllipse(7, 0, 5, 2, 'leaf-light');
    canvas.fillRoundRect(1, 17, 10, 7, 3, 'charcoal');
    canvas.fillRoundRect(1, 17, 10, 6, 3, 'slate');
    canvas.hline(3, 17, 6, 'gray');
    canvas.set(4, 18, 'silver');
    canvas.set(7, 18, 'silver');
  } else {
    // A cluster of five thin canes tied with a band, in a wooden box.
    [1, 3, 5, 7, 9].forEach((x, i) => cane(x, [4, 1, 0, 2, 5][i], 16 - [4, 1, 0, 2, 5][i], T.leaf));
    canvas.fillRect(1, 12, 10, 1, 'cloth-red');
    canvas.fillEllipse(2, 2, 3, 2, 'leaf-light');
    canvas.fillEllipse(7, 3, 3, 2, 'leaf');
    solid(canvas, 0, 16, 12, 8, T.wood, 1);
    canvas.hline(1, 19, 10, 'wood-dark');
  }
  return canvas;
}

function candleStand(style) {
  const canvas = cv(8, 18);
  if (style === 0) {
    // A tall stand with three candles on a round tray.
    canvas.vline(3, 10, 6, 'charcoal');
    canvas.vline(4, 10, 6, 'slate');
    canvas.fillRoundRect(0, 15, 8, 3, 1, 'charcoal');
    canvas.hline(1, 15, 6, 'slate');
    canvas.fillRoundRect(0, 8, 8, 2, 1, 'mustard');
    candle(canvas, 0, 8, 4);
    candle(canvas, 3, 8, 6);
    candle(canvas, 6, 8, 3);
  } else if (style === 1) {
    // A brass holder with one thick candle.
    canvas.fillRect(2, 6, 4, 8, 'cloud');
    canvas.vline(2, 6, 8, 'white');
    flame(canvas, 3, 2);
    canvas.fillRoundRect(1, 11, 6, 2, 1, 'mustard');
    canvas.fillRect(3, 13, 2, 3, 'mustard-dark');
    canvas.fillRoundRect(0, 15, 8, 3, 1, 'mustard');
    canvas.hline(1, 15, 6, 'mustard-light');
  } else {
    // A glass jar with a candle inside, on a wooden stool.
    canvas.fillRoundRect(0, 5, 8, 7, 2, 'glass');
    canvas.fillRect(1, 6, 6, 6, 'sky-light');
    canvas.fillRect(2, 8, 4, 4, 'cloud');
    canvas.hline(2, 8, 4, 'white');
    flame(canvas, 3, 6);
    canvas.fillRect(0, 12, 8, 2, 'wood');
    canvas.hline(0, 12, 8, 'wood-light');
    canvas.fillRect(1, 14, 2, 4, 'wood-dark');
    canvas.fillRect(5, 14, 2, 4, 'wood-dark');
  }
  return canvas;
}

function bottle(canvas, left, base, height, tones) {
  canvas.fillRoundRect(left, base - height, 3, height, 1, tones[1]);
  canvas.vline(left, base - height + 1, height - 2, tones[0]);
  canvas.fillRect(left + 1, base - height - 1, 1, 2, 'wood-dark');
}

function oilCabinet(style) {
  const canvas = cv(15, 21);
  if (style === 0) {
    // A wooden cabinet: bottles behind glass on top, a closed door below.
    solid(canvas, 0, 0, 15, 21, T.wood, 1);
    canvas.fillRect(2, 2, 11, 9, 'wood-dark');
    bottle(canvas, 3, 10, 6, ['sky-light', 'sky']);
    bottle(canvas, 7, 10, 7, ['leaf-light', 'leaf']);
    bottle(canvas, 11, 10, 5, ['mustard-light', 'mustard']);
    canvas.fillRect(2, 11, 11, 1, 'wood-light');
    canvas.fillRect(2, 13, 11, 6, 'wood');
    canvas.fillRect(2, 13, 11, 1, 'wood-light');
    canvas.set(11, 15, 'mustard-light');
  } else if (style === 1) {
    // A small apothecary chest of drawers with brass pulls.
    solid(canvas, 0, 0, 15, 21, T.wood, 1);
    [[1, 1], [1, 6], [1, 11], [1, 16]].forEach(([left, top], row) => {
      canvas.fillRect(left, top, 13, 4, 'wood-light');
      canvas.hline(left, top + 3, 13, 'wood');
      canvas.hline(left + 5, top + 1, 3, 'mustard-light');
      canvas.fillRect(left + 2, top + 1, 2, 1, 'cloud');
      canvas.set(left + 10, top + 1, row % 2 ? 'cloth-red' : 'leaf');
    });
    canvas.fillRect(2, 20, 11, 1, 'wood-dark');
  } else {
    // An open metal rack with bottles on three levels.
    post(canvas, 0, 0, 21, T.steel, 2);
    post(canvas, 13, 0, 21, T.steel, 2);
    [6, 13, 20].forEach((y) => canvas.hline(0, y, 15, 'silver'));
    [6, 13].forEach((y, i) => {
      bottle(canvas, 3, y, 4, i ? ['cloth-red-light', 'cloth-red'] : ['sky-light', 'sky']);
      bottle(canvas, 7, y, 5, ['mustard-light', 'mustard']);
      bottle(canvas, 10, y, 3, ['leaf-light', 'leaf']);
    });
    canvas.fillRect(2, 14, 11, 5, 'wood');
    canvas.hline(2, 14, 11, 'wood-light');
  }
  return canvas;
}

function saunaDoor(style) {
  const canvas = cv(18, 30);
  if (style === 0) {
    // A plank door with a small high window and a long handle.
    canvas.fillRect(0, 0, 18, 30, 'wood-dark');
    canvas.fillRect(1, 1, 16, 29, 'wood');
    for (let x = 4; x < 17; x += 4) canvas.vline(x, 1, 29, 'wood-dark');
    canvas.vline(1, 1, 29, 'wood-light');
    canvas.fillRoundRect(5, 4, 8, 7, 2, 'wood-dark');
    canvas.fillRoundRect(6, 5, 6, 5, 1, 'sky');
    canvas.hline(6, 5, 4, 'sky-light');
    canvas.fillRect(14, 13, 2, 9, 'wood-light');
  } else if (style === 1) {
    // A glass door in a dark wood frame, wood panel at the foot.
    canvas.fillRect(0, 0, 18, 30, 'wood-dark');
    canvas.fillRect(2, 2, 14, 19, 'sky');
    canvas.fillRect(2, 2, 14, 8, 'sky-light');
    canvas.fillPolygon([[4, 2], [8, 2], [4, 10], [2, 10]], 'white');
    canvas.fillRect(2, 22, 14, 7, 'wood');
    canvas.hline(2, 22, 14, 'wood-light');
    canvas.fillRect(13, 12, 2, 8, 'silver');
    canvas.vline(0, 0, 30, 'wood');
  } else {
    // A rounded arch of cedar boards over a narrow window slit.
    canvas.fillRoundRect(0, 0, 18, 30, 8, 'wood-dark');
    canvas.fillRect(0, 14, 18, 16, 'wood-dark');
    canvas.fillRoundRect(1, 1, 16, 29, 7, 'wood');
    canvas.fillRect(1, 14, 16, 16, 'wood');
    canvas.vline(1, 8, 22, 'wood-light');
    for (let x = 5; x < 17; x += 4) canvas.vline(x, 10, 20, 'wood-dark');
    canvas.fillRoundRect(7, 3, 4, 8, 2, 'mustard');
    canvas.fillRect(8, 5, 2, 4, 'lamp-glow');
    canvas.fillRect(14, 16, 2, 7, 'mustard-light');
  }
  return canvas;
}

function fountain(style) {
  const canvas = cv(15, 18);
  if (style === 0) {
    // A two tier stone fountain with water falling between the bowls.
    solid(canvas, 0, 12, 15, 6, T.stone, 3);
    canvas.fillEllipse(1, 11, 13, 4, 'sky');
    canvas.fillRect(6, 6, 3, 6, 'concrete');
    canvas.fillRoundRect(3, 4, 9, 3, 1, 'concrete-light');
    canvas.hline(4, 4, 7, 'white');
    canvas.vline(7, 0, 5, 'sky-light');
    canvas.set(6, 1, 'sky-light');
    canvas.set(8, 1, 'sky-light');
    canvas.vline(4, 7, 4, 'sky');
    canvas.vline(10, 7, 4, 'sky');
  } else if (style === 1) {
    // A bamboo spout filling a wooden tub, with a stone base.
    canvas.fillRect(0, 15, 15, 3, 'concrete');
    canvas.hline(0, 15, 15, 'concrete-light');
    canvas.fillRoundRect(2, 9, 11, 7, 2, 'wood-dark');
    canvas.fillRoundRect(2, 9, 11, 6, 2, 'wood');
    canvas.fillEllipse(3, 8, 9, 3, 'sky');
    canvas.fillRect(2, 2, 8, 2, 'leaf');
    canvas.hline(2, 2, 8, 'leaf-light');
    canvas.fillRect(2, 3, 2, 8, 'leaf-dark');
    canvas.vline(9, 4, 4, 'sky-light');
    canvas.fillRect(9, 2, 1, 2, 'leaf-dark');
  } else {
    // A round bowl on a slim pillar with three jets of water.
    canvas.fillRoundRect(1, 15, 13, 3, 1, 'slate');
    canvas.fillRect(6, 7, 3, 8, 'gray');
    canvas.vline(6, 7, 8, 'silver');
    canvas.fillEllipse(0, 6, 15, 5, 'concrete-dark');
    canvas.fillEllipse(1, 5, 13, 4, 'sky');
    canvas.hline(4, 5, 5, 'sky-light');
    [4, 7, 10].forEach((x) => canvas.vline(x, 0 + Math.abs(x - 7), 5 - Math.abs(x - 7), 'sky-light'));
  }
  return canvas;
}

function robe(canvas, left, top, height, tones) {
  canvas.fillRoundRect(left, top, 5, height, 1, tones[1]);
  canvas.vline(left, top + 1, height - 2, tones[0]);
  canvas.fillRect(left + 2, top + 1, 1, 6, tones[2]);
  canvas.fillRect(left - 1, top + 3, 2, 5, tones[1]);
}

function robeRack(style) {
  const canvas = cv(12, 27);
  if (style === 0) {
    // A standing wooden rack with two robes on hooks.
    canvas.fillRect(5, 0, 2, 25, 'wood');
    canvas.vline(5, 0, 25, 'wood-light');
    canvas.fillRect(0, 2, 12, 2, 'wood');
    canvas.hline(0, 2, 12, 'wood-light');
    canvas.fillRoundRect(0, 24, 12, 3, 1, 'wood-dark');
    robe(canvas, 1, 5, 17, ['white', 'cloud', 'silver']);
    robe(canvas, 7, 5, 15, ['sky-light', 'sky', 'cloth-blue']);
  } else if (style === 1) {
    // A wall panel with pegs and a robe hanging from each.
    canvas.fillRoundRect(0, 0, 12, 27, 1, 'wood-dark');
    canvas.fillRect(1, 1, 10, 25, 'wood');
    canvas.vline(1, 1, 25, 'wood-light');
    [2, 7].forEach((x) => canvas.fillRect(x, 3, 3, 1, 'mustard'));
    robe(canvas, 2, 4, 20, ['white', 'cloud', 'silver']);
    robe(canvas, 8, 4, 18, ['cloth-red-light', 'cloth-red', 'cloth-red-dark']);
  } else {
    // A steel stand with a crossbar and hangers.
    canvas.fillRect(5, 1, 2, 23, 'gray');
    canvas.vline(5, 1, 23, 'silver');
    canvas.fillRect(0, 4, 12, 1, 'silver');
    canvas.fillEllipse(0, 24, 12, 3, 'slate');
    robe(canvas, 1, 5, 16, ['cloth-blue-light', 'cloth-blue', 'cloth-blue-dark']);
    robe(canvas, 7, 5, 14, ['leaf-light', 'leaf', 'leaf-dark']);
  }
  return canvas;
}

function lantern(style) {
  const canvas = cv(8, 14);
  if (style === 0) {
    // A paper lantern, red with two bands.
    canvas.vline(3, 0, 2, 'charcoal');
    canvas.fillRect(2, 2, 4, 1, 'mustard-dark');
    canvas.fillEllipse(0, 2, 8, 9, 'cloth-red');
    canvas.fillEllipse(1, 3, 3, 5, 'cloth-red-light');
    canvas.hline(1, 5, 6, 'cloth-red-dark');
    canvas.hline(1, 8, 6, 'cloth-red-dark');
    canvas.fillRect(2, 11, 4, 1, 'mustard-dark');
    canvas.vline(3, 12, 2, 'mustard');
    canvas.vline(4, 12, 2, 'mustard');
  } else if (style === 1) {
    // A square wooden frame lantern with cream paper panels.
    canvas.fillRect(3, 0, 2, 2, 'charcoal');
    canvas.fillRect(0, 2, 8, 2, 'wood-dark');
    canvas.fillRect(0, 3, 8, 1, 'wood');
    canvas.fillRect(1, 4, 6, 7, 'lamp-glow');
    canvas.fillRect(1, 4, 3, 7, 'white');
    canvas.vline(1, 4, 7, 'wood');
    canvas.vline(6, 4, 7, 'wood-dark');
    canvas.vline(3, 4, 7, 'wood');
    canvas.fillRect(0, 11, 8, 2, 'wood-dark');
    canvas.vline(3, 13, 1, 'mustard');
  } else {
    // A hanging metal lantern with a small glowing window.
    canvas.vline(3, 0, 3, 'charcoal');
    canvas.fillPolygon([[2, 3], [6, 3], [8, 5], [0, 5]], 'slate');
    canvas.fillRect(1, 5, 6, 6, 'charcoal');
    canvas.fillRect(2, 6, 4, 4, 'lamp-glow');
    canvas.fillRect(2, 6, 2, 4, 'lamp');
    canvas.fillRect(3, 6, 1, 4, 'lamp-glow');
    canvas.fillRect(0, 11, 8, 1, 'slate');
    canvas.fillRect(2, 12, 4, 2, 'charcoal');
  }
  return canvas;
}

function zenArt(style) {
  const canvas = cv(12, 15);
  if (style === 0) {
    // An open brush circle on cream paper.
    canvas.fillRect(0, 0, 12, 15, 'wood-dark');
    canvas.fillRect(1, 1, 10, 13, 'cloud');
    canvas.fillEllipse(2, 3, 8, 8, 'charcoal');
    canvas.fillEllipse(3, 4, 6, 6, 'cloud');
    canvas.fillRect(7, 8, 3, 2, 'cloud');
    canvas.set(9, 12, 'cloth-red');
  } else if (style === 1) {
    // Three balanced stones over a thin line of water.
    canvas.fillRect(0, 0, 12, 15, 'charcoal');
    canvas.fillRect(1, 1, 10, 13, 'sky-light');
    canvas.fillEllipse(3, 9, 6, 3, 'gray');
    canvas.fillEllipse(4, 6, 4, 3, 'slate');
    canvas.fillEllipse(5, 4, 2, 2, 'gray');
    canvas.hline(2, 12, 8, 'sky');
    canvas.hline(1, 1, 10, 'white');
  } else {
    // A narrow scroll with a bamboo stem.
    canvas.fillRect(1, 0, 10, 15, 'cloud');
    canvas.fillRoundRect(0, 0, 12, 2, 1, 'wood');
    canvas.fillRoundRect(0, 13, 12, 2, 1, 'wood-dark');
    canvas.fillRect(5, 3, 2, 10, 'leaf');
    canvas.vline(5, 3, 10, 'leaf-light');
    canvas.hline(5, 6, 2, 'leaf-dark');
    canvas.hline(5, 10, 2, 'leaf-dark');
    canvas.fillEllipse(7, 4, 3, 2, 'leaf');
    canvas.fillEllipse(2, 8, 3, 2, 'leaf-dark');
  }
  return canvas;
}

function candleShelf(style) {
  const canvas = cv(18, 8);
  if (style === 0) {
    // A plank with three candles of different height.
    solid(canvas, 0, 6, 18, 2, T.wood, 0);
    candle(canvas, 3, 6, 3);
    candle(canvas, 8, 6, 4);
    candle(canvas, 13, 6, 2);
  } else if (style === 1) {
    // A shelf with a mustard tray and one fat candle on it.
    solid(canvas, 0, 6, 18, 2, T.metal, 0);
    canvas.fillRoundRect(3, 5, 12, 2, 1, 'mustard');
    canvas.hline(4, 5, 10, 'mustard-light');
    canvas.fillRect(7, 1, 4, 4, 'cloud');
    canvas.vline(7, 1, 4, 'white');
    flame(canvas, 8, -1);
    canvas.set(8, 0, 'lamp-glow');
  } else {
    // Small glass jars in a row, each with a candle.
    solid(canvas, 0, 6, 18, 2, T.wood, 0);
    [1, 7, 13].forEach((x) => {
      canvas.fillRoundRect(x, 2, 4, 4, 1, 'sky-light');
      canvas.fillRect(x + 1, 3, 2, 3, 'cloud');
      canvas.set(x + 1, 1, 'lamp-glow');
      canvas.set(x + 1, 2, 'lamp');
    });
  }
  return canvas;
}

export function spaProps() {
  return {
    'massage-table': trio(() => massageTable(0), () => massageTable(1), () => massageTable(2)),
    'hot-tub': trio(() => hotTub(0), () => hotTub(1), () => hotTub(2)),
    'lounge-chair': trio(() => loungeChair(0), () => loungeChair(1), () => loungeChair(2)),
    'pedicure-chair': trio(() => pedicureChair(0), () => pedicureChair(1), () => pedicureChair(2)),
    'foot-bath': trio(() => footBath(0), () => footBath(1), () => footBath(2)),
    'towel-shelf': trio(() => towelShelf(0), () => towelShelf(1), () => towelShelf(2)),
    bamboo: trio(() => bamboo(0), () => bamboo(1), () => bamboo(2)),
    'candle-stand': trio(() => candleStand(0), () => candleStand(1), () => candleStand(2)),
    'oil-cabinet': trio(() => oilCabinet(0), () => oilCabinet(1), () => oilCabinet(2)),
    'sauna-door': trio(() => saunaDoor(0), () => saunaDoor(1), () => saunaDoor(2)),
    fountain: trio(() => fountain(0), () => fountain(1), () => fountain(2)),
    'robe-rack': trio(() => robeRack(0), () => robeRack(1), () => robeRack(2)),
    lantern: trio(() => lantern(0), () => lantern(1), () => lantern(2)),
    'zen-art': trio(() => zenArt(0), () => zenArt(1), () => zenArt(2)),
    'candle-shelf': trio(() => candleShelf(0), () => candleShelf(1), () => candleShelf(2)),
    clock: clockTrio(),
  };
}

export const spaGroup = {
  name: 'spa',
  draw() {
    return propSprites('spa', spaProps(), [[18, 11]]);
  },
};
