import { propSprites } from './office.mjs';
import { T, clockTrio, cv, post, solid, trio } from './library.mjs';

// Gym props at 12 px per tile, placed by the client on top of the bare gym room
// (units/gym/empty_day). The gym is always lit, so every prop has only the `idle` look. Every
// kind has three variants that differ in shape or material. Nobody is drawn in a prop.
// The sizes must match the gym entry of packages/engine-cs/fixtures/client/interior.json.

// A small lit console: a dark case with a blue screen and two buttons.
function console_(canvas, left, top, width, height) {
  canvas.fillRoundRect(left, top, width, height, 1, 'charcoal');
  canvas.fillRect(left + 1, top + 1, width - 2, Math.max(1, height - 3), 'sky-light');
  canvas.hline(left + 1, top + 1, width - 2, 'white');
  canvas.set(left + 1, top + height - 1, 'cloth-red');
  if (width > 5) canvas.set(left + 3, top + height - 1, 'leaf-light');
}

function wheel(canvas, left, top, size, tire = 'charcoal', hub = 'gray') {
  canvas.fillEllipse(left, top, size, size, tire);
  canvas.fillEllipse(left + 1, top + 1, size - 2, size - 2, hub);
  canvas.fillEllipse(left + 2, top + 2, Math.max(1, size - 4), Math.max(1, size - 4), tire);
}

function treadmill(style) {
  const canvas = cv(30, 20);
  if (style === 0) {
    // Classic: a long dark belt deck, two rails and a console on a mast.
    solid(canvas, 1, 14, 28, 4, T.dark, 2);
    canvas.hline(4, 14, 24, 'gray');
    canvas.hline(3, 15, 26, 'slate');
    canvas.fillRect(1, 18, 4, 2, 'charcoal');
    canvas.fillRect(24, 18, 4, 2, 'charcoal');
    post(canvas, 4, 5, 10, T.steel);
    canvas.hline(4, 9, 11, 'gray');
    canvas.hline(4, 10, 11, 'slate');
    console_(canvas, 1, 0, 10, 6);
    canvas.fillRect(2, 6, 8, 1, 'gray-dark');
  } else if (style === 1) {
    // Modern: a white body, a big screen and one thick arch handle.
    solid(canvas, 0, 14, 30, 5, T.paper, 2);
    canvas.fillRect(3, 14, 25, 2, 'charcoal');
    canvas.hline(4, 14, 22, 'slate');
    canvas.fillRect(2, 19, 5, 1, 'gray');
    canvas.fillRect(23, 19, 5, 1, 'gray');
    canvas.fillRoundRect(2, 3, 5, 12, 2, 'cloud');
    canvas.fillRoundRect(2, 3, 4, 11, 2, 'white');
    canvas.fillRoundRect(2, 0, 14, 8, 3, 'slate');
    canvas.fillRoundRect(3, 1, 12, 5, 2, 'sky');
    canvas.hline(4, 2, 7, 'sky-light');
    canvas.fillRect(5, 4, 4, 1, 'white');
    canvas.hline(8, 7, 6, 'gray');
  } else {
    // Manual curved belt of slats on a frame, no motor and no console.
    canvas.fillPolygon([[3, 12], [27, 12], [29, 15], [26, 18], [5, 18], [1, 15]], 'mustard-dark');
    canvas.fillPolygon([[3, 12], [27, 12], [28, 14], [2, 14]], 'mustard');
    for (let x = 4; x < 27; x += 3) canvas.vline(x, 12, 5, 'mustard-dark');
    canvas.hline(4, 12, 22, 'mustard-light');
    post(canvas, 3, 2, 12, T.steel);
    post(canvas, 26, 2, 12, T.steel);
    canvas.hline(3, 2, 25, 'silver');
    canvas.fillRect(3, 3, 25, 1, 'gray');
    canvas.fillRect(4, 18, 4, 2, 'charcoal');
    canvas.fillRect(22, 18, 4, 2, 'charcoal');
  }
  return canvas;
}

function exerciseBike(style) {
  const canvas = cv(18, 18);
  if (style === 0) {
    // Upright bike: frame, saddle, handlebar and a flywheel.
    wheel(canvas, 8, 8, 9, 'charcoal', 'gray');
    canvas.fillPolygon([[4, 8], [6, 8], [10, 14], [8, 14]], 'cloth-red');
    canvas.fillRect(5, 6, 2, 8, 'cloth-red');
    canvas.fillRoundRect(2, 5, 6, 2, 1, 'charcoal');
    canvas.fillRect(10, 2, 2, 8, 'slate');
    canvas.fillRoundRect(9, 0, 7, 2, 1, 'charcoal');
    canvas.fillRect(2, 16, 14, 2, 'charcoal');
    canvas.hline(3, 16, 12, 'slate');
  } else if (style === 1) {
    // Recumbent bike: a low frame with a seat back, the pedals out front.
    canvas.fillRoundRect(0, 3, 4, 10, 2, 'cloth-blue');
    canvas.fillRoundRect(0, 3, 3, 9, 2, 'cloth-blue-light');
    canvas.fillRoundRect(1, 11, 9, 3, 1, 'cloth-blue');
    canvas.fillRect(8, 12, 9, 2, 'slate');
    canvas.fillRect(14, 5, 2, 9, 'gray');
    console_(canvas, 11, 2, 6, 4);
    wheel(canvas, 10, 11, 5, 'charcoal', 'gray');
    canvas.fillRect(0, 16, 18, 2, 'charcoal');
    canvas.hline(1, 16, 16, 'slate');
  } else {
    // Spin bike: a big red flywheel, a tall saddle post and a flat bar.
    wheel(canvas, 6, 7, 11, 'cloth-red-dark', 'cloth-red');
    canvas.fillEllipse(9, 10, 5, 5, 'cloth-red-light');
    canvas.fillEllipse(10, 11, 3, 3, 'charcoal');
    canvas.fillRect(3, 3, 2, 12, 'charcoal');
    canvas.fillRoundRect(0, 1, 7, 3, 1, 'slate');
    canvas.fillRect(13, 0, 2, 8, 'charcoal');
    canvas.fillRoundRect(11, 0, 6, 2, 1, 'gray');
    canvas.fillRect(1, 16, 16, 2, 'charcoal');
    canvas.hline(2, 16, 14, 'slate');
  }
  return canvas;
}

function plateStack(canvas, left, top, height, colors) {
  canvas.fillRoundRect(left, top, 3, height, 1, colors[1]);
  canvas.vline(left, top + 1, height - 2, colors[0]);
}

function weightBench(style) {
  const canvas = cv(27, 15);
  if (style === 0) {
    // Flat bench with a barbell resting on two uprights.
    solid(canvas, 4, 8, 19, 3, T.red, 1);
    canvas.fillRect(6, 11, 2, 4, 'charcoal');
    canvas.fillRect(19, 11, 2, 4, 'charcoal');
    canvas.fillRect(1, 11, 2, 4, 'slate');
    canvas.fillRect(24, 11, 2, 4, 'slate');
    canvas.fillRect(2, 5, 2, 6, 'slate');
    canvas.fillRect(23, 5, 2, 6, 'slate');
    canvas.hline(0, 4, 27, 'silver');
    canvas.hline(0, 5, 27, 'gray');
    plateStack(canvas, 0, 0, 10, ['gray', 'charcoal']);
    plateStack(canvas, 24, 0, 10, ['gray', 'charcoal']);
  } else if (style === 1) {
    // Incline bench: a slanted back pad and a short seat.
    canvas.fillPolygon([[2, 3], [6, 1], [11, 7], [7, 9]], 'cloth-blue');
    canvas.fillPolygon([[2, 3], [6, 1], [7, 2], [3, 4]], 'cloth-blue-light');
    solid(canvas, 9, 8, 9, 3, T.blue, 1);
    canvas.fillRect(7, 9, 2, 6, 'charcoal');
    canvas.fillRect(16, 10, 2, 5, 'charcoal');
    canvas.fillRect(0, 14, 27, 1, 'slate');
    canvas.fillRect(20, 6, 2, 8, 'slate');
    canvas.fillRect(25, 6, 2, 8, 'slate');
    canvas.hline(19, 5, 8, 'silver');
    plateStack(canvas, 19, 2, 8, ['gray', 'charcoal']);
  } else {
    // Adjustable bench in black and gray with a stack of loose plates.
    solid(canvas, 0, 7, 17, 3, T.dark, 1);
    canvas.hline(1, 7, 15, 'gray');
    canvas.fillRect(3, 10, 2, 5, 'slate');
    canvas.fillRect(12, 10, 2, 5, 'slate');
    canvas.hline(2, 14, 4, 'charcoal');
    canvas.hline(11, 14, 4, 'charcoal');
    [0, 1, 2, 3].forEach((i) => {
      canvas.fillRoundRect(19, 14 - (i + 1) * 3, 8 - (i % 2), 3, 1, i % 2 ? 'gray' : 'slate');
      canvas.hline(20, 14 - (i + 1) * 3, 5, 'silver');
    });
  }
  return canvas;
}

function rowingMachine(style) {
  const canvas = cv(33, 9);
  if (style === 0) {
    // Air rower: a long rail, a sliding seat and a caged flywheel.
    canvas.fillRect(4, 6, 29, 2, 'gray');
    canvas.hline(4, 6, 29, 'silver');
    canvas.fillRoundRect(0, 1, 11, 8, 4, 'charcoal');
    canvas.fillEllipse(1, 2, 8, 6, 'gray');
    canvas.fillEllipse(3, 3, 4, 4, 'slate');
    canvas.fillRoundRect(17, 3, 7, 3, 1, 'cloth-red');
    canvas.hline(18, 3, 5, 'cloth-red-light');
    canvas.fillRect(29, 5, 4, 3, 'slate');
    canvas.fillRect(29, 1, 2, 4, 'charcoal');
  } else if (style === 1) {
    // Water rower: a wooden rail and a barrel of water at the front.
    canvas.fillRect(8, 6, 25, 2, 'wood');
    canvas.hline(8, 6, 25, 'wood-light');
    canvas.fillRoundRect(0, 0, 12, 9, 3, 'sky');
    canvas.fillRoundRect(1, 1, 10, 6, 2, 'sky-light');
    canvas.hline(2, 4, 8, 'sky');
    canvas.fillRect(1, 7, 10, 2, 'wood-dark');
    canvas.fillRoundRect(20, 3, 7, 3, 1, 'wood-dark');
    canvas.hline(21, 3, 5, 'wood');
    canvas.fillRect(29, 6, 4, 3, 'wood-dark');
  } else {
    // Folding magnetic rower: slim rail, low flywheel box and a padded seat.
    canvas.fillPolygon([[0, 6], [30, 5], [33, 7], [30, 8], [0, 8]], 'slate');
    canvas.hline(1, 6, 28, 'gray');
    solid(canvas, 0, 2, 7, 6, T.mustard, 2);
    canvas.fillEllipse(2, 3, 3, 3, 'mustard-dark');
    canvas.fillRoundRect(13, 3, 6, 3, 1, 'charcoal');
    canvas.hline(14, 3, 4, 'gray');
    canvas.fillRect(24, 1, 2, 6, 'gray');
    canvas.fillRect(31, 7, 2, 2, 'charcoal');
  }
  return canvas;
}

function elliptical(style) {
  const canvas = cv(24, 21);
  if (style === 0) {
    // Console on a mast, long pedal arms and a flywheel hood at the back.
    solid(canvas, 14, 8, 10, 11, T.dark, 3);
    canvas.fillEllipse(16, 10, 6, 6, 'gray');
    canvas.fillEllipse(17, 11, 4, 4, 'slate');
    post(canvas, 4, 5, 14, T.steel);
    console_(canvas, 1, 0, 9, 5);
    canvas.fillRect(2, 16, 14, 2, 'slate');
    canvas.fillRect(0, 18, 24, 3, 'charcoal');
    canvas.hline(1, 18, 22, 'slate');
  } else if (style === 1) {
    // A tall arched frame in red with a high console and two handles.
    canvas.fillRoundRect(1, 4, 10, 15, 5, 'cloth-red-dark');
    canvas.fillRoundRect(1, 4, 9, 14, 5, 'cloth-red');
    canvas.fillRoundRect(3, 8, 5, 8, 2, 'charcoal');
    console_(canvas, 0, 0, 12, 4);
    canvas.fillRect(8, 5, 12, 2, 'slate');
    canvas.fillRect(17, 5, 3, 11, 'gray');
    canvas.fillRoundRect(13, 15, 11, 3, 1, 'charcoal');
    canvas.fillRect(0, 18, 24, 3, 'charcoal');
    canvas.hline(1, 18, 22, 'slate');
  } else {
    // A low cross trainer: wide footplates, a short mast and a tablet holder.
    canvas.fillRoundRect(0, 15, 24, 4, 2, 'gray');
    canvas.hline(2, 15, 20, 'silver');
    canvas.fillRoundRect(0, 12, 8, 3, 1, 'cloth-blue');
    canvas.fillRoundRect(16, 12, 8, 3, 1, 'cloth-blue');
    post(canvas, 11, 3, 13, T.dark);
    canvas.fillRoundRect(7, 0, 10, 5, 1, 'charcoal');
    canvas.fillRect(8, 1, 8, 3, 'sky-light');
    canvas.fillRect(2, 5, 2, 8, 'slate');
    canvas.fillRect(20, 5, 2, 8, 'slate');
    canvas.fillRect(1, 19, 22, 2, 'charcoal');
  }
  return canvas;
}

function yogaMat(style) {
  const canvas = cv(24, 5);
  if (style === 0) {
    // A flat mat with a stripe down the middle.
    canvas.fillRoundRect(0, 1, 24, 4, 2, 'cloth-blue-dark');
    canvas.fillRoundRect(0, 1, 24, 3, 2, 'cloth-blue');
    canvas.hline(2, 1, 20, 'cloth-blue-light');
    canvas.hline(3, 3, 18, 'cloth-blue-light');
  } else if (style === 1) {
    // A rolled mat seen from the side, held with a strap.
    canvas.fillRoundRect(4, 0, 16, 5, 2, 'leaf-dark');
    canvas.fillRoundRect(4, 0, 16, 4, 2, 'leaf');
    canvas.hline(6, 0, 12, 'leaf-light');
    canvas.fillEllipse(0, 0, 6, 5, 'leaf');
    canvas.fillEllipse(1, 1, 4, 3, 'leaf-light');
    canvas.set(3, 2, 'leaf-dark');
    canvas.fillRect(12, 0, 2, 5, 'cloth-red');
  } else {
    // Two mats folded in a stack, mustard over mauve.
    canvas.fillRoundRect(1, 2, 22, 3, 1, 'cloth-red-dark');
    canvas.fillRoundRect(1, 2, 22, 2, 1, 'cloth-red');
    canvas.fillRoundRect(3, 0, 18, 3, 1, 'mustard-dark');
    canvas.fillRoundRect(3, 0, 18, 2, 1, 'mustard');
    canvas.hline(5, 0, 14, 'mustard-light');
  }
  return canvas;
}

function bell(canvas, left, base, size, tones) {
  const top = base - size;
  canvas.fillEllipse(left, top + 2, size, size - 1, tones[2]);
  canvas.fillEllipse(left, top + 2, size, size - 2, tones[1]);
  canvas.fillEllipse(left + 1, top + 3, 2, 2, tones[0]);
  canvas.fillRect(left + 2, top, size - 4, 1, tones[1]);
  canvas.vline(left + 2, top, 3, tones[1]);
  canvas.vline(left + size - 3, top, 3, tones[1]);
}

function kettlebells(style) {
  const canvas = cv(15, 8);
  if (style === 0) {
    // Three bells in a row, small to large.
    bell(canvas, 0, 8, 4, T.dark);
    bell(canvas, 4, 8, 5, T.red);
    bell(canvas, 9, 8, 6, T.dark);
  } else if (style === 1) {
    // Two big bells on a low rubber tray.
    canvas.fillRoundRect(0, 6, 15, 2, 1, 'charcoal');
    bell(canvas, 1, 6, 6, T.mustard);
    bell(canvas, 8, 6, 6, T.steel);
  } else {
    // Three round hex weights with a handle each, gray and blue.
    bell(canvas, 0, 8, 5, T.steel);
    bell(canvas, 5, 8, 5, T.blue);
    bell(canvas, 10, 8, 5, T.steel);
    canvas.hline(0, 7, 15, 'slate');
  }
  return canvas;
}

function plyoBox(style) {
  const canvas = cv(12, 9);
  if (style === 0) {
    solid(canvas, 0, 0, 12, 9, T.wood, 1);
    canvas.fillRoundRect(4, 2, 4, 3, 1, 'wood-dark');
    canvas.hline(1, 6, 10, 'wood-dark');
  } else if (style === 1) {
    // Two boxes stacked, a small one on a big one.
    solid(canvas, 0, 4, 12, 5, T.blue, 1);
    solid(canvas, 2, 0, 8, 4, T.blue, 1);
    canvas.hline(3, 5, 6, 'cloth-blue-dark');
    canvas.fillRect(5, 1, 2, 1, 'cloth-blue-dark');
  } else {
    // A soft foam box with rounded corners.
    canvas.fillRoundRect(0, 0, 12, 9, 3, 'mustard-dark');
    canvas.fillRoundRect(0, 0, 12, 8, 3, 'mustard');
    canvas.hline(3, 1, 6, 'mustard-light');
    canvas.hline(2, 5, 8, 'mustard-dark');
  }
  return canvas;
}

function squatRack(style) {
  const canvas = cv(21, 33);
  if (style === 0) {
    // Power rack: four posts, a bar on hooks and a pull-up bar on top.
    [0, 17].forEach((x) => post(canvas, x, 0, 33, T.dark, 4));
    canvas.hline(0, 0, 21, 'gray');
    canvas.fillRect(4, 2, 13, 2, 'slate');
    canvas.fillRect(4, 10, 13, 2, 'silver');
    canvas.fillRect(0, 9, 3, 3, 'mustard');
    canvas.fillRect(18, 9, 3, 3, 'mustard');
    plateStack(canvas, 4, 6, 10, ['gray', 'charcoal']);
    plateStack(canvas, 14, 6, 10, ['gray', 'charcoal']);
    canvas.fillRect(0, 30, 21, 3, 'charcoal');
    canvas.hline(0, 30, 21, 'slate');
  } else if (style === 1) {
    // Half rack: two tall uprights joined by a base and a spotter arm.
    post(canvas, 2, 0, 33, T.steel, 4);
    post(canvas, 15, 0, 33, T.steel, 4);
    canvas.fillRect(6, 3, 9, 2, 'silver');
    canvas.fillRect(6, 15, 9, 2, 'silver');
    canvas.hline(2, 0, 17, 'silver');
    canvas.fillRect(0, 30, 21, 3, 'slate');
    canvas.hline(0, 30, 21, 'gray');
    canvas.fillRect(5, 22, 11, 1, 'gray');
    canvas.fillRect(2, 12, 4, 1, 'cloth-red');
    canvas.fillRect(15, 12, 4, 1, 'cloth-red');
  } else {
    // Smith machine: a bar on guide rails, with plates and an angled safety.
    post(canvas, 1, 0, 33, T.dark, 3);
    post(canvas, 17, 0, 33, T.dark, 3);
    canvas.vline(4, 1, 30, 'silver');
    canvas.vline(16, 1, 30, 'silver');
    canvas.hline(1, 0, 19, 'gray');
    canvas.fillRect(0, 12, 21, 2, 'cloth-red');
    canvas.hline(0, 12, 21, 'cloth-red-light');
    canvas.fillRoundRect(0, 9, 3, 8, 1, 'charcoal');
    canvas.fillRoundRect(18, 9, 3, 8, 1, 'charcoal');
    canvas.fillRect(0, 30, 21, 3, 'charcoal');
    canvas.hline(0, 30, 21, 'slate');
  }
  return canvas;
}

function cableMachine(style) {
  const canvas = cv(18, 30);
  if (style === 0) {
    // A weight stack tower with a pulley on top and a handle.
    solid(canvas, 0, 0, 18, 30, T.dark, 2);
    canvas.fillRect(2, 3, 8, 22, 'charcoal');
    for (let y = 4; y < 24; y += 3) {
      canvas.fillRect(3, y, 6, 2, 'gray');
      canvas.hline(3, y, 6, 'silver');
    }
    canvas.fillRect(5, 4, 1, 20, 'ink');
    canvas.fillEllipse(11, 1, 5, 5, 'silver');
    canvas.vline(14, 5, 12, 'silver');
    canvas.fillRoundRect(11, 16, 6, 2, 1, 'cloth-red');
    canvas.fillRect(0, 27, 18, 3, 'slate');
  } else if (style === 1) {
    // A dual pulley frame: two stacks under a high crossbar.
    post(canvas, 0, 0, 30, T.steel, 3);
    post(canvas, 15, 0, 30, T.steel, 3);
    canvas.fillRect(3, 0, 12, 3, 'silver');
    canvas.fillRect(0, 26, 18, 4, 'charcoal');
    canvas.fillEllipse(1, 3, 3, 3, 'charcoal');
    canvas.fillEllipse(14, 3, 3, 3, 'charcoal');
    canvas.vline(2, 6, 12, 'silver');
    canvas.vline(15, 6, 10, 'silver');
    canvas.fillRoundRect(0, 17, 5, 2, 1, 'mustard');
    canvas.fillRoundRect(13, 16, 5, 2, 1, 'mustard');
    canvas.fillRect(4, 8, 10, 1, 'gray');
    canvas.fillRect(7, 24, 4, 2, 'gray');
  } else {
    // A lat pulldown: seat, thigh pad, high bar and a stack behind.
    solid(canvas, 10, 0, 8, 30, T.dark, 2);
    for (let y = 3; y < 22; y += 3) canvas.fillRect(12, y, 4, 2, 'gray');
    canvas.hline(0, 1, 14, 'silver');
    canvas.fillRect(2, 2, 2, 8, 'gray');
    canvas.fillRoundRect(0, 9, 5, 2, 1, 'charcoal');
    canvas.fillRoundRect(0, 18, 9, 3, 1, 'cloth-blue');
    canvas.hline(1, 18, 7, 'cloth-blue-light');
    canvas.fillRoundRect(0, 14, 4, 2, 1, 'cloth-blue');
    canvas.fillRect(2, 21, 2, 7, 'slate');
    canvas.fillRect(0, 27, 18, 3, 'charcoal');
  }
  return canvas;
}

function wallBars(style) {
  const canvas = cv(15, 30);
  if (style === 0) {
    // A wooden ladder wall: two rails and many rungs.
    post(canvas, 0, 0, 30, T.wood, 2);
    post(canvas, 13, 0, 30, T.wood, 2);
    for (let y = 2; y < 29; y += 3) {
      canvas.fillRect(2, y, 11, 1, 'wood-light');
      canvas.fillRect(2, y + 1, 11, 1, 'wood-dark');
    }
  } else if (style === 1) {
    // A metal frame with round rungs and a pull-up bar on top.
    post(canvas, 0, 0, 30, T.steel, 2);
    post(canvas, 13, 0, 30, T.steel, 2);
    canvas.fillRect(0, 0, 15, 2, 'gray-dark');
    canvas.hline(0, 0, 15, 'silver');
    for (let y = 5; y < 29; y += 4) {
      canvas.fillRect(2, y, 11, 2, 'silver');
      canvas.hline(2, y + 1, 11, 'gray');
    }
  } else {
    // Wood bars with a folded bench against the rails.
    post(canvas, 0, 0, 30, T.wood, 2);
    post(canvas, 13, 0, 30, T.wood, 2);
    for (let y = 2; y < 18; y += 3) {
      canvas.fillRect(2, y, 11, 1, 'wood-light');
      canvas.fillRect(2, y + 1, 11, 1, 'wood-dark');
    }
    solid(canvas, 2, 19, 11, 6, T.blue, 1);
    canvas.hline(3, 22, 9, 'cloth-blue-dark');
    canvas.fillRect(2, 26, 11, 2, 'wood-dark');
    canvas.fillRect(4, 28, 2, 2, 'charcoal');
    canvas.fillRect(10, 28, 2, 2, 'charcoal');
  }
  return canvas;
}

function lockers(style) {
  const canvas = cv(23, 30);
  const door = (left, top, width, height, tones, vent = true) => {
    solid(canvas, left, top, width, height, tones, 1);
    if (vent) {
      canvas.fillRect(left + 2, top + 2, width - 4, 1, tones[2]);
      canvas.fillRect(left + 2, top + 4, width - 4, 1, tones[2]);
    }
    canvas.fillRect(left + width - 3, top + Math.floor(height / 2), 1, 3, 'silver');
  };
  if (style === 0) {
    // Four tall doors in blue.
    canvas.fillRect(0, 0, 23, 30, 'charcoal');
    [0, 6, 12, 18].forEach((left) => door(left, 0, 5, 28, T.blue));
    canvas.fillRect(0, 28, 23, 2, 'slate');
  } else if (style === 1) {
    // Three wide wooden doors.
    canvas.fillRect(0, 0, 23, 30, 'wood-dark');
    [0, 8, 16].forEach((left) => door(left, 0, 7, 28, T.wood, false));
    [0, 8, 16].forEach((left) => canvas.fillRect(left + 2, 3, 3, 1, 'wood-dark'));
    canvas.fillRect(0, 28, 23, 2, 'wood-dark');
  } else {
    // Two columns of short doors, stacked in two rows.
    canvas.fillRect(0, 0, 23, 30, 'gray-dark');
    [0, 6, 12, 18].forEach((left) => {
      door(left, 0, 5, 13, T.red);
      door(left, 14, 5, 14, T.steel);
    });
    canvas.fillRect(0, 28, 23, 2, 'charcoal');
  }
  return canvas;
}

function dumbbellRack(style) {
  const canvas = cv(27, 15);
  const bar = (left, top, size) => {
    canvas.fillRect(left, top, size, 1, 'silver');
    canvas.fillRoundRect(left - 1, top - 1, 2, 3, 1, 'charcoal');
    canvas.fillRoundRect(left + size - 1, top - 1, 2, 3, 1, 'charcoal');
  };
  if (style === 0) {
    // Two levels of dumbbells on a frame.
    post(canvas, 0, 0, 15, T.steel);
    post(canvas, 25, 0, 15, T.steel);
    canvas.hline(0, 6, 27, 'silver');
    canvas.hline(0, 7, 27, 'gray');
    canvas.hline(0, 14, 27, 'gray');
    for (let x = 3; x < 24; x += 6) {
      bar(x, 4, 4);
      bar(x, 11, 4);
    }
  } else if (style === 1) {
    // A single tray of rubber coated dumbbells, tall legs.
    canvas.fillRoundRect(0, 4, 27, 4, 1, 'slate');
    canvas.hline(1, 4, 25, 'gray');
    [2, 24].forEach((x) => canvas.fillRect(x, 8, 2, 7, 'charcoal'));
    for (let x = 2; x < 24; x += 5) {
      canvas.fillRoundRect(x, 1, 5, 4, 2, 'cloth-red');
      canvas.hline(x + 1, 1, 3, 'cloth-red-light');
    }
  } else {
    // A vertical A-frame with a dumbbell on each rung.
    canvas.fillPolygon([[2, 0], [25, 0], [27, 15], [0, 15]], 'charcoal');
    canvas.fillPolygon([[3, 1], [24, 1], [25, 14], [2, 14]], 'slate');
    [4, 9].forEach((y) => {
      canvas.hline(3, y + 3, 21, 'silver');
      for (let x = 5; x < 22; x += 5) {
        canvas.fillRoundRect(x, y, 4, 3, 1, 'mustard');
        canvas.hline(x + 1, y, 2, 'mustard-light');
      }
    });
    canvas.hline(0, 14, 27, 'charcoal');
  }
  return canvas;
}

function waterCooler(style) {
  const canvas = cv(8, 18);
  if (style === 0) {
    // A water bottle on top of a cabinet.
    canvas.fillRoundRect(1, 0, 6, 7, 3, 'sky-light');
    canvas.hline(2, 1, 3, 'white');
    canvas.hline(2, 4, 4, 'sky');
    solid(canvas, 0, 7, 8, 11, T.paper, 1);
    canvas.fillRect(2, 9, 2, 2, 'cloth-blue');
    canvas.fillRect(4, 9, 2, 2, 'cloth-red');
    canvas.fillRect(2, 14, 4, 1, 'silver');
  } else if (style === 1) {
    // A slim steel tower with a tap and a cup tray.
    solid(canvas, 1, 0, 6, 18, T.steel, 1);
    canvas.fillRect(2, 2, 4, 5, 'charcoal');
    canvas.fillRect(3, 3, 2, 2, 'sky');
    canvas.fillRect(2, 10, 2, 2, 'cloth-blue');
    canvas.fillRect(4, 10, 2, 2, 'cloth-red');
    canvas.fillRect(2, 14, 4, 1, 'slate');
  } else {
    // A drinking fountain on a post.
    canvas.fillRoundRect(0, 4, 8, 3, 1, 'silver');
    canvas.hline(1, 4, 6, 'white');
    canvas.fillRect(3, 2, 2, 2, 'gray');
    canvas.fillRect(2, 7, 4, 9, 'gray');
    canvas.vline(2, 7, 9, 'silver');
    canvas.fillRoundRect(0, 15, 8, 3, 1, 'slate');
  }
  return canvas;
}

function plateTree(style) {
  const canvas = cv(12, 17);
  const disc = (left, top, width, tones) => {
    canvas.fillRoundRect(left, top, width, 3, 1, tones[2]);
    canvas.fillRoundRect(left, top, width, 2, 1, tones[1]);
    canvas.hline(left + 1, top, width - 2, tones[0]);
  };
  if (style === 0) {
    // A post with plates stacked on it.
    canvas.fillRect(5, 0, 2, 15, 'gray');
    disc(1, 11, 10, T.dark);
    disc(2, 8, 8, T.steel);
    disc(2, 5, 8, T.dark);
    disc(3, 2, 6, T.steel);
    canvas.fillRoundRect(0, 14, 12, 3, 1, 'charcoal');
  } else if (style === 1) {
    // A wide rack with plates standing on edge.
    canvas.fillRoundRect(0, 13, 12, 4, 1, 'slate');
    canvas.hline(1, 13, 10, 'gray');
    [1, 4, 7].forEach((x, i) => {
      canvas.fillEllipse(x, 1 + i, 4, 13 - i * 2, i % 2 ? 'charcoal' : 'cloth-red-dark');
      canvas.fillEllipse(x, 1 + i, 3, 12 - i * 2, i % 2 ? 'slate' : 'cloth-red');
    });
    canvas.fillRect(10, 2, 2, 12, 'gray');
  } else {
    // A sloped wooden tray with three plates leaning on it.
    canvas.fillPolygon([[0, 17], [2, 6], [10, 6], [12, 17]], 'wood-dark');
    canvas.fillPolygon([[1, 17], [3, 7], [9, 7], [11, 17]], 'wood');
    [0, 1, 2].forEach((i) => {
      canvas.fillEllipse(2 + i * 3, 0, 4, 9, 'charcoal');
      canvas.fillEllipse(2 + i * 3, 0, 3, 8, i === 1 ? 'mustard' : 'gray');
    });
    canvas.hline(2, 15, 8, 'wood-light');
  }
  return canvas;
}

function ballRack(style) {
  const canvas = cv(18, 12);
  const ball = (x, y, size, tones) => {
    canvas.fillEllipse(x, y, size, size, tones[2]);
    canvas.fillEllipse(x, y, size - 1, size - 1, tones[1]);
    canvas.set(x + 1, y + 1, tones[0]);
  };
  if (style === 0) {
    // Wire cage on wheels with three balls.
    canvas.fillRect(0, 0, 18, 10, 'slate');
    canvas.fillRect(1, 1, 16, 8, 'charcoal');
    ball(2, 3, 6, T.red);
    ball(8, 3, 6, T.mustard);
    ball(12, 5, 5, T.blue);
    for (let x = 3; x < 16; x += 4) canvas.vline(x, 0, 10, 'gray');
    canvas.hline(0, 0, 18, 'silver');
    canvas.fillEllipse(1, 10, 3, 2, 'charcoal');
    canvas.fillEllipse(14, 10, 3, 2, 'charcoal');
  } else if (style === 1) {
    // Open metal frame with two medicine balls.
    canvas.fillRect(0, 7, 18, 2, 'gray');
    canvas.hline(0, 7, 18, 'silver');
    post(canvas, 0, 7, 5, T.steel);
    post(canvas, 16, 7, 5, T.steel);
    ball(1, 0, 8, T.dark);
    ball(9, 0, 8, T.leaf);
    canvas.hline(2, 4, 6, 'gray');
  } else {
    // A wooden crate with soft balls piled up.
    solid(canvas, 0, 6, 18, 6, T.wood, 1);
    canvas.hline(1, 8, 16, 'wood-dark');
    ball(1, 2, 6, T.blue);
    ball(6, 0, 6, T.mustard);
    ball(11, 2, 6, T.red);
  }
  return canvas;
}

function mirror(style) {
  const canvas = cv(30, 15);
  const glass = (left, top, width, height) => {
    canvas.fillRect(left, top, width, height, 'sky-light');
    canvas.fillRect(left, top + Math.floor(height / 2), width, Math.ceil(height / 2), 'cloud');
    for (let i = 0; i < 3; i++) canvas.hline(left + 2 + i * 2, top + 1 + i, 4, 'white');
  };
  if (style === 0) {
    canvas.fillRoundRect(0, 0, 30, 15, 1, 'wood-dark');
    canvas.fillRoundRect(0, 0, 30, 14, 1, 'wood');
    glass(2, 2, 26, 11);
  } else if (style === 1) {
    // Frameless with rounded corners.
    canvas.fillRoundRect(0, 0, 30, 15, 4, 'gray');
    canvas.fillRoundRect(1, 1, 28, 13, 3, 'sky-light');
    canvas.fillRoundRect(1, 8, 28, 6, 2, 'cloud');
    canvas.hline(5, 2, 8, 'white');
    canvas.hline(8, 3, 6, 'white');
  } else {
    // Three panels with a steel frame.
    canvas.fillRect(0, 0, 30, 15, 'gray-dark');
    [1, 11, 21].forEach((left) => glass(left, 1, 8, 13));
    canvas.hline(0, 0, 30, 'silver');
  }
  return canvas;
}

function tv(style) {
  const canvas = cv(18, 11);
  const picture = (left, top, width, height) => {
    canvas.fillRect(left, top, width, height, 'sky');
    canvas.fillRect(left, top, width, 2, 'sky-light');
    canvas.fillEllipse(left + 1, top + height - 3, width - 2, 5, 'leaf');
    canvas.fillEllipse(left + width - 5, top + 2, 2, 2, 'lamp');
  };
  if (style === 0) {
    canvas.fillRoundRect(0, 0, 18, 10, 1, 'charcoal');
    picture(1, 1, 16, 8);
    canvas.fillRect(7, 10, 4, 1, 'slate');
  } else if (style === 1) {
    // Curved: a thin white bezel and a wider base.
    canvas.fillRoundRect(0, 0, 18, 9, 3, 'cloud');
    canvas.fillRoundRect(1, 1, 16, 7, 2, 'charcoal');
    picture(2, 2, 14, 5);
    canvas.fillRoundRect(5, 9, 8, 2, 1, 'silver');
  } else {
    // Screen showing a score board, with a gray frame.
    canvas.fillRect(0, 0, 18, 11, 'slate');
    canvas.fillRect(1, 1, 16, 9, 'charcoal');
    canvas.fillRect(3, 3, 5, 5, 'cloth-red');
    canvas.fillRect(10, 3, 5, 2, 'lamp');
    canvas.fillRect(10, 6, 5, 2, 'leaf');
    canvas.hline(0, 0, 18, 'gray');
  }
  return canvas;
}

function poster(style) {
  const canvas = cv(12, 15);
  if (style === 0) {
    // A dumbbell icon on a red poster.
    canvas.fillRect(0, 0, 12, 15, 'cloth-red');
    canvas.fillRect(1, 1, 10, 13, 'cloth-red-dark');
    canvas.fillRect(2, 2, 8, 11, 'cloth-red');
    canvas.fillRect(3, 6, 6, 2, 'white');
    canvas.fillRect(2, 5, 2, 4, 'white');
    canvas.fillRect(8, 5, 2, 4, 'white');
    canvas.hline(3, 11, 6, 'cloud');
    canvas.hline(0, 0, 12, 'cloth-red-light');
  } else if (style === 1) {
    // Bars of text in blue on white.
    canvas.fillRect(0, 0, 12, 15, 'white');
    canvas.strokeRect(0, 0, 12, 15, 'cloud');
    canvas.fillRect(2, 2, 8, 3, 'cloth-blue');
    [7, 9, 11].forEach((y, i) => canvas.hline(2, y, 8 - i * 2, 'silver'));
    canvas.fillRect(2, 13, 3, 1, 'cloth-red');
  } else {
    // A sunrise over hills.
    canvas.fillRect(0, 0, 12, 15, 'sky-deep');
    canvas.fillRect(1, 1, 10, 13, 'dusk');
    canvas.fillEllipse(3, 4, 6, 6, 'lamp');
    canvas.fillEllipse(-3, 9, 12, 8, 'leaf-dark');
    canvas.fillEllipse(4, 10, 12, 8, 'leaf');
    canvas.hline(0, 0, 12, 'sky');
  }
  return canvas;
}

function workoutBoard(style) {
  const canvas = cv(21, 14);
  if (style === 0) {
    // White board with colored lines and a red header.
    canvas.fillRoundRect(0, 0, 21, 14, 1, 'gray');
    canvas.fillRect(1, 1, 19, 11, 'white');
    canvas.fillRect(2, 2, 7, 2, 'cloth-red');
    [5, 7, 9].forEach((y, i) => canvas.hline(2, y, 15 - i * 3, i % 2 ? 'cloth-blue' : 'slate'));
    canvas.fillRect(2, 13, 17, 1, 'slate');
  } else if (style === 1) {
    // Chalkboard in a wooden frame.
    canvas.fillRoundRect(0, 0, 21, 14, 1, 'wood');
    canvas.fillRect(1, 1, 19, 12, 'wood-dark');
    canvas.fillRect(2, 2, 17, 10, 'leaf-dark');
    canvas.fillRect(2, 2, 17, 10, 'charcoal');
    [3, 5, 7, 9].forEach((y, i) => canvas.hline(3, y, 11 - (i % 2) * 3, 'cloud'));
    canvas.hline(14, 10, 3, 'lamp');
  } else {
    // Cork board with pinned sheets.
    canvas.fillRoundRect(0, 0, 21, 14, 1, 'wood-dark');
    canvas.fillRect(1, 1, 19, 12, 'wood-light');
    canvas.fillRect(3, 2, 6, 8, 'white');
    canvas.fillRect(11, 3, 7, 6, 'cloud');
    canvas.fillRect(12, 4, 5, 1, 'cloth-blue');
    canvas.hline(4, 4, 4, 'silver');
    canvas.hline(4, 6, 4, 'silver');
    canvas.set(5, 2, 'cloth-red');
    canvas.set(14, 3, 'cloth-red');
  }
  return canvas;
}

export function gymProps() {
  return {
    treadmill: trio(() => treadmill(0), () => treadmill(1), () => treadmill(2)),
    'exercise-bike': trio(() => exerciseBike(0), () => exerciseBike(1), () => exerciseBike(2)),
    'weight-bench': trio(() => weightBench(0), () => weightBench(1), () => weightBench(2)),
    'rowing-machine': trio(() => rowingMachine(0), () => rowingMachine(1), () => rowingMachine(2)),
    elliptical: trio(() => elliptical(0), () => elliptical(1), () => elliptical(2)),
    'yoga-mat': trio(() => yogaMat(0), () => yogaMat(1), () => yogaMat(2)),
    kettlebells: trio(() => kettlebells(0), () => kettlebells(1), () => kettlebells(2)),
    'plyo-box': trio(() => plyoBox(0), () => plyoBox(1), () => plyoBox(2)),
    'squat-rack': trio(() => squatRack(0), () => squatRack(1), () => squatRack(2)),
    'cable-machine': trio(() => cableMachine(0), () => cableMachine(1), () => cableMachine(2)),
    'wall-bars': trio(() => wallBars(0), () => wallBars(1), () => wallBars(2)),
    lockers: trio(() => lockers(0), () => lockers(1), () => lockers(2)),
    'dumbbell-rack': trio(() => dumbbellRack(0), () => dumbbellRack(1), () => dumbbellRack(2)),
    'water-cooler': trio(() => waterCooler(0), () => waterCooler(1), () => waterCooler(2)),
    'plate-tree': trio(() => plateTree(0), () => plateTree(1), () => plateTree(2)),
    'ball-rack': trio(() => ballRack(0), () => ballRack(1), () => ballRack(2)),
    mirror: trio(() => mirror(0), () => mirror(1), () => mirror(2)),
    tv: trio(() => tv(0), () => tv(1), () => tv(2)),
    poster: trio(() => poster(0), () => poster(1), () => poster(2)),
    'workout-board': trio(() => workoutBoard(0), () => workoutBoard(1), () => workoutBoard(2)),
    clock: clockTrio(),
  };
}

export const gymGroup = {
  name: 'gym',
  draw() {
    return propSprites('gym', gymProps(), [[36, 12]]);
  },
};
