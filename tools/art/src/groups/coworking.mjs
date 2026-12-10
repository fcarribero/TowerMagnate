import { propSprites } from './office.mjs';
import { T, bookshelf, clockTrio, cv, post, solid, trio } from './library.mjs';

// Coworking props at 12 px per tile, placed by the client on top of the bare coworking room
// (units/coworking/empty_day). The room is always lit, so every prop has only the `idle` look.
// Every kind has three variants that differ in shape or material. Nobody is drawn in a prop.
// The sizes must match the coworking entry of packages/engine-cs/fixtures/client/interior.json.

function monitor(canvas, left, top, width, height) {
  canvas.fillRoundRect(left, top, width, height, 1, 'charcoal');
  canvas.fillRect(left + 1, top + 1, width - 2, height - 2, 'sky');
  canvas.hline(left + 1, top + 1, width - 2, 'sky-light');
  canvas.fillRect(left + Math.floor(width / 2), top + height, 1, 1, 'slate');
  canvas.hline(left + Math.floor(width / 2) - 1, top + height + 1, 3, 'slate');
}

function laptop(canvas, left, base) {
  canvas.fillRoundRect(left + 1, base - 6, 7, 5, 1, 'slate');
  canvas.fillRect(left + 2, base - 5, 5, 3, 'sky-light');
  canvas.fillRect(left, base - 1, 9, 1, 'gray');
}

function mug(canvas, left, base, tones = T.red) {
  canvas.fillRect(left, base - 3, 3, 3, tones[1]);
  canvas.vline(left, base - 3, 3, tones[0]);
  canvas.set(left + 3, base - 2, tones[1]);
}

function sharedDesk(style) {
  const canvas = cv(42, 17);
  if (style === 0) {
    // A long wooden desk with three monitors and a mug.
    solid(canvas, 0, 8, 42, 3, T.wood, 1);
    canvas.fillRect(2, 11, 38, 1, 'wood-dark');
    post(canvas, 2, 11, 6, T.wood, 3);
    post(canvas, 37, 11, 6, T.wood, 3);
    post(canvas, 19, 11, 6, T.wood, 3);
    [3, 17, 31].forEach((x) => monitor(canvas, x, 1, 8, 5));
    mug(canvas, 13, 8);
    mug(canvas, 27, 8, T.blue);
  } else if (style === 1) {
    // A white bench desk with low partitions and a small plant.
    solid(canvas, 0, 8, 42, 3, T.paper, 1);
    post(canvas, 1, 11, 6, T.steel, 2);
    post(canvas, 39, 11, 6, T.steel, 2);
    post(canvas, 20, 11, 6, T.steel, 2);
    [13, 27].forEach((x) => {
      canvas.fillRoundRect(x, 2, 2, 7, 1, 'cloth-blue');
      canvas.vline(x, 2, 7, 'cloth-blue-light');
    });
    laptop(canvas, 3, 8);
    laptop(canvas, 17, 8);
    laptop(canvas, 31, 8);
    canvas.fillEllipse(36, 3, 5, 5, 'leaf');
    canvas.fillRect(37, 6, 3, 2, 'cloud');
  } else {
    // A dark steel desk, a shared cable tray under it and lamp on each side.
    solid(canvas, 0, 8, 42, 3, T.dark, 1);
    canvas.hline(0, 8, 42, 'gray');
    canvas.fillRect(4, 11, 34, 2, 'slate');
    canvas.hline(4, 12, 34, 'charcoal');
    post(canvas, 1, 11, 6, T.steel, 2);
    post(canvas, 39, 11, 6, T.steel, 2);
    post(canvas, 20, 13, 4, T.steel, 2);
    [5, 33].forEach((x) => {
      canvas.fillRect(x + 2, 3, 1, 5, 'silver');
      canvas.fillRoundRect(x, 1, 5, 3, 1, 'mustard');
    });
    monitor(canvas, 14, 1, 14, 6);
  }
  return canvas;
}

function hotDesk(style) {
  const canvas = cv(21, 17);
  if (style === 0) {
    solid(canvas, 0, 8, 21, 3, T.wood, 1);
    post(canvas, 1, 11, 6, T.wood, 2);
    post(canvas, 18, 11, 6, T.wood, 2);
    laptop(canvas, 3, 8);
    mug(canvas, 14, 8);
    canvas.fillRect(16, 7, 4, 1, 'cloud');
  } else if (style === 1) {
    // A desk with a drawer pedestal and a monitor.
    solid(canvas, 0, 8, 21, 3, T.paper, 1);
    solid(canvas, 1, 11, 7, 6, T.paper, 0);
    canvas.hline(2, 13, 5, 'silver');
    canvas.hline(2, 15, 5, 'silver');
    canvas.set(4, 12, 'gray');
    canvas.set(4, 14, 'gray');
    post(canvas, 18, 11, 6, T.steel, 2);
    monitor(canvas, 8, 1, 9, 5);
  } else {
    // A curved top desk in green with a task lamp.
    canvas.fillRoundRect(0, 7, 21, 4, 2, 'leaf-dark');
    canvas.fillRoundRect(0, 7, 21, 3, 2, 'leaf');
    canvas.hline(2, 7, 17, 'leaf-light');
    post(canvas, 2, 11, 6, T.dark, 2);
    post(canvas, 17, 11, 6, T.dark, 2);
    canvas.fillRect(16, 3, 1, 5, 'charcoal');
    canvas.fillRoundRect(13, 1, 5, 3, 1, 'mustard');
    canvas.fillRect(3, 5, 7, 2, 'cloud');
    canvas.hline(3, 5, 7, 'white');
  }
  return canvas;
}

function standingDesk(style) {
  const canvas = cv(18, 18);
  if (style === 0) {
    // A raised desk with a monitor, on one central leg.
    solid(canvas, 0, 7, 18, 2, T.wood, 0);
    post(canvas, 8, 9, 7, T.steel, 2);
    canvas.fillRoundRect(2, 15, 14, 3, 1, 'charcoal');
    monitor(canvas, 4, 0, 10, 5);
  } else if (style === 1) {
    // Two legs, a laptop and a wide keyboard on a white top.
    solid(canvas, 0, 8, 18, 2, T.paper, 0);
    post(canvas, 2, 10, 8, T.dark, 2);
    post(canvas, 14, 10, 8, T.dark, 2);
    canvas.fillRect(0, 16, 6, 2, 'charcoal');
    canvas.fillRect(12, 16, 6, 2, 'charcoal');
    laptop(canvas, 4, 8);
    canvas.fillRect(13, 7, 4, 1, 'slate');
  } else {
    // A cork lined top with a small plant and a notebook.
    solid(canvas, 0, 7, 18, 3, T.wood, 0);
    post(canvas, 8, 10, 6, T.steel, 2);
    canvas.fillRect(3, 15, 12, 3, 'slate');
    canvas.hline(3, 15, 12, 'gray');
    canvas.fillEllipse(2, 1, 6, 6, 'leaf');
    canvas.fillRect(3, 5, 4, 2, 'cloth-red');
    canvas.fillRect(10, 5, 6, 2, 'cloud');
    canvas.hline(10, 5, 6, 'white');
  }
  return canvas;
}

function beanbag(style, tones, accent) {
  const canvas = cv(15, 11);
  if (style === 0) {
    // A round slumped bag.
    canvas.fillEllipse(0, 1, 15, 10, tones[2]);
    canvas.fillEllipse(0, 1, 15, 9, tones[1]);
    canvas.fillEllipse(2, 2, 6, 3, tones[0]);
    canvas.set(8, 5, tones[2]);
    canvas.set(9, 6, tones[2]);
  } else if (style === 1) {
    // A pear shape: high back on the left, a low lap on the right.
    canvas.fillEllipse(0, 0, 9, 11, tones[2]);
    canvas.fillEllipse(0, 0, 9, 10, tones[1]);
    canvas.fillEllipse(4, 4, 11, 7, tones[2]);
    canvas.fillEllipse(4, 4, 11, 6, tones[1]);
    canvas.fillEllipse(1, 1, 4, 3, tones[0]);
    canvas.hline(7, 5, 5, tones[0]);
  } else {
    // A flat pouf with a stitched top and a band round the side.
    canvas.fillRoundRect(0, 3, 15, 8, 3, tones[2]);
    canvas.fillRoundRect(0, 3, 15, 7, 3, tones[1]);
    canvas.fillEllipse(1, 0, 13, 6, tones[0]);
    canvas.fillEllipse(3, 1, 9, 3, accent);
    canvas.hline(2, 7, 11, tones[2]);
  }
  return canvas;
}

function meetingTable(style) {
  const canvas = cv(27, 17);
  const chair = (left, top) => {
    canvas.fillRoundRect(left, top, 5, 8, 2, 'charcoal');
    canvas.fillRoundRect(left, top, 4, 7, 2, 'slate');
    canvas.fillRect(left + 1, top + 8, 2, 4, 'gray');
  };
  if (style === 0) {
    // A rectangular table with a chair at each end and a tablet in the middle.
    chair(0, 4);
    chair(22, 4);
    solid(canvas, 5, 7, 17, 3, T.wood, 1);
    post(canvas, 7, 10, 7, T.wood, 2);
    post(canvas, 18, 10, 7, T.wood, 2);
    canvas.fillRect(11, 5, 6, 2, 'charcoal');
    canvas.fillRect(12, 5, 4, 1, 'sky-light');
  } else if (style === 1) {
    // An oval table in white with two stacks of papers and four legs.
    canvas.fillEllipse(0, 5, 27, 6, 'silver');
    canvas.fillEllipse(0, 4, 27, 6, 'white');
    canvas.fillEllipse(4, 5, 19, 2, 'cloud');
    post(canvas, 4, 9, 8, T.steel, 2);
    post(canvas, 21, 9, 8, T.steel, 2);
    canvas.fillRect(7, 2, 5, 2, 'cloud');
    canvas.fillRect(15, 2, 5, 2, 'cloth-blue');
    canvas.hline(7, 2, 5, 'white');
  } else {
    // A round table on a column with a flower pot in the middle.
    canvas.fillEllipse(2, 5, 23, 6, 'wood-dark');
    canvas.fillEllipse(2, 4, 23, 6, 'wood');
    canvas.fillEllipse(5, 5, 14, 2, 'wood-light');
    canvas.fillRect(12, 9, 3, 6, 'wood-dark');
    canvas.vline(12, 9, 6, 'wood');
    canvas.fillRoundRect(6, 14, 15, 3, 1, 'charcoal');
    canvas.fillRoundRect(11, 1, 5, 3, 1, 'cloth-red');
    canvas.fillEllipse(11, 0, 5, 3, 'leaf');
  }
  return canvas;
}

function sofa(style) {
  const canvas = cv(30, 15);
  if (style === 0) {
    // Square arms and back, two seats.
    solid(canvas, 2, 0, 26, 10, T.navy, 1);
    solid(canvas, 0, 5, 5, 9, T.navy, 0);
    solid(canvas, 25, 5, 5, 9, T.navy, 0);
    solid(canvas, 5, 7, 10, 6, T.navy, 1);
    solid(canvas, 15, 7, 10, 6, T.navy, 1);
    canvas.hline(6, 7, 8, 'navy-light');
    canvas.hline(16, 7, 8, 'navy-light');
    solid(canvas, 7, 3, 5, 5, T.mustard, 1);
    canvas.fillRect(2, 13, 2, 2, 'wood-dark');
    canvas.fillRect(26, 13, 2, 2, 'wood-dark');
  } else if (style === 1) {
    // Round arms and a low curved back, in mustard.
    canvas.fillRoundRect(2, 2, 26, 11, 5, 'mustard-dark');
    canvas.fillRoundRect(2, 2, 26, 10, 5, 'mustard');
    canvas.fillRoundRect(0, 6, 7, 8, 3, 'mustard-dark');
    canvas.fillRoundRect(23, 6, 7, 8, 3, 'mustard-dark');
    canvas.fillRoundRect(0, 6, 7, 7, 3, 'mustard');
    canvas.fillRoundRect(23, 6, 7, 7, 3, 'mustard');
    canvas.fillRoundRect(6, 7, 18, 6, 2, 'mustard-light');
    canvas.vline(15, 8, 4, 'mustard');
    canvas.fillRect(3, 14, 3, 1, 'charcoal');
    canvas.fillRect(24, 14, 3, 1, 'charcoal');
  } else {
    // A slim three seat sofa in gray with thin metal legs and no arms to speak of.
    solid(canvas, 0, 1, 30, 9, T.steel, 2);
    solid(canvas, 1, 7, 28, 4, T.steel, 1);
    canvas.hline(2, 7, 26, 'gray-light');
    [10, 20].forEach((x) => canvas.vline(x, 2, 8, 'gray-dark'));
    canvas.fillRoundRect(3, 3, 5, 4, 1, 'cloth-red');
    canvas.fillRoundRect(21, 3, 5, 4, 1, 'sky');
    [2, 26].forEach((x) => canvas.fillRect(x, 11, 2, 4, 'slate'));
  }
  return canvas;
}

function coffeeTable(style) {
  const canvas = cv(18, 9);
  if (style === 0) {
    solid(canvas, 0, 3, 18, 2, T.wood, 0);
    post(canvas, 1, 5, 4, T.wood, 2);
    post(canvas, 15, 5, 4, T.wood, 2);
    canvas.fillRect(3, 2, 6, 1, 'cloth-red');
    canvas.hline(3, 2, 6, 'cloth-red-light');
    mug(canvas, 12, 3, T.paper);
  } else if (style === 1) {
    // A round glass top on a steel base with a small plant.
    canvas.fillEllipse(0, 2, 18, 3, 'sky');
    canvas.fillEllipse(1, 2, 16, 2, 'sky-light');
    canvas.fillRect(8, 5, 2, 3, 'gray');
    canvas.fillRoundRect(4, 7, 10, 2, 1, 'slate');
    canvas.fillEllipse(11, 0, 4, 3, 'leaf');
    canvas.fillRect(12, 2, 2, 1, 'cloud');
  } else {
    // Two wooden crates stacked side by side as a table.
    solid(canvas, 0, 3, 9, 6, T.wood, 0);
    solid(canvas, 9, 3, 9, 6, T.wood, 0);
    canvas.hline(2, 5, 5, 'wood-dark');
    canvas.hline(11, 5, 5, 'wood-dark');
    canvas.hline(2, 7, 5, 'wood-dark');
    canvas.hline(11, 7, 5, 'wood-dark');
    canvas.fillRect(2, 1, 5, 2, 'cloud');
    canvas.fillRect(12, 0, 4, 3, 'leaf');
  }
  return canvas;
}

function phoneBooth(style) {
  const canvas = cv(18, 33);
  if (style === 0) {
    // A glass booth in a wooden frame with a small lamp on top.
    canvas.fillRect(0, 0, 18, 33, 'wood-dark');
    canvas.fillRect(2, 3, 14, 26, 'sky-light');
    canvas.fillRect(2, 18, 14, 11, 'sky');
    canvas.fillPolygon([[4, 3], [9, 3], [4, 14], [2, 14]], 'white');
    canvas.fillRect(0, 0, 18, 2, 'wood');
    canvas.fillRect(0, 29, 18, 4, 'wood');
    canvas.hline(0, 0, 18, 'wood-light');
    canvas.fillRect(13, 14, 2, 8, 'silver');
    canvas.fillRect(7, 1, 4, 1, 'lamp-glow');
  } else if (style === 1) {
    // A solid dark panel booth with one small round window and a green light.
    solid(canvas, 0, 0, 18, 33, T.dark, 2);
    canvas.fillRect(2, 2, 14, 28, 'charcoal');
    canvas.fillEllipse(5, 6, 8, 8, 'sky');
    canvas.fillEllipse(6, 7, 4, 4, 'sky-light');
    canvas.fillRect(13, 17, 2, 8, 'silver');
    canvas.fillRect(7, 22, 4, 4, 'slate');
    canvas.fillRect(8, 29, 2, 1, 'leaf-light');
    canvas.fillRect(0, 30, 18, 3, 'slate');
  } else {
    // A rounded pod in red with a wide window and a roof light.
    canvas.fillRoundRect(0, 0, 18, 33, 6, 'cloth-red-dark');
    canvas.fillRoundRect(0, 0, 18, 32, 6, 'cloth-red');
    canvas.fillRect(0, 26, 18, 7, 'cloth-red-dark');
    canvas.fillRect(0, 26, 18, 6, 'cloth-red');
    canvas.fillRoundRect(3, 6, 12, 18, 3, 'charcoal');
    canvas.fillRoundRect(4, 7, 10, 16, 2, 'sky');
    canvas.hline(5, 8, 5, 'sky-light');
    canvas.fillRect(8, 1, 2, 1, 'lamp-glow');
    canvas.hline(2, 28, 14, 'cloth-red-dark');
  }
  return canvas;
}

function coffeeBar(style) {
  const canvas = cv(30, 21);
  const machine = (left, top, width) => {
    canvas.fillRoundRect(left, top, width, 8, 1, 'charcoal');
    canvas.fillRect(left + 1, top + 1, width - 2, 3, 'slate');
    canvas.fillRect(left + 2, top + 5, 2, 3, 'silver');
    canvas.set(left + width - 3, top + 2, 'cloth-red');
  };
  if (style === 0) {
    // A wooden counter with an espresso machine and cups.
    solid(canvas, 0, 9, 30, 12, T.wood, 1);
    canvas.fillRect(2, 12, 26, 7, 'wood-dark');
    [2, 12, 21].forEach((x) => canvas.fillRect(x, 12, 7, 7, 'wood'));
    canvas.hline(2, 12, 26, 'wood-light');
    machine(2, 1, 11);
    [16, 19, 22].forEach((x) => mug(canvas, x, 9, T.paper));
    canvas.fillRoundRect(25, 3, 4, 6, 1, 'silver');
  } else if (style === 1) {
    // A white counter with a tall grinder and a pastry dome.
    solid(canvas, 0, 9, 30, 12, T.paper, 1);
    canvas.fillRect(2, 12, 26, 8, 'cloud');
    canvas.hline(2, 12, 26, 'silver');
    canvas.fillRect(2, 18, 26, 2, 'wood');
    machine(14, 1, 8);
    canvas.fillRoundRect(3, 1, 4, 8, 2, 'charcoal');
    canvas.fillRect(4, 2, 2, 3, 'wood-light');
    canvas.fillEllipse(23, 3, 6, 6, 'sky-light');
    canvas.fillRect(24, 6, 4, 3, 'mustard');
  } else {
    // A counter with open shelves above holding cups and a kettle.
    solid(canvas, 0, 12, 30, 9, T.dark, 1);
    canvas.hline(0, 12, 30, 'gray');
    canvas.fillRect(2, 15, 26, 5, 'charcoal');
    canvas.fillRect(0, 0, 30, 1, 'wood-light');
    canvas.fillRect(0, 1, 30, 1, 'wood');
    post(canvas, 0, 0, 9, T.wood, 1);
    post(canvas, 29, 0, 9, T.wood, 1);
    canvas.hline(0, 8, 30, 'wood');
    [3, 7, 11].forEach((x) => mug(canvas, x, 8, T.paper));
    canvas.fillRoundRect(17, 3, 6, 5, 2, 'silver');
    canvas.hline(18, 3, 4, 'white');
    machine(19, 4, 10);
    canvas.fillRect(5, 11, 6, 1, 'mustard');
  }
  return canvas;
}

function printerStation(style) {
  const canvas = cv(18, 18);
  if (style === 0) {
    // A printer on a small cabinet with a paper ream.
    solid(canvas, 1, 10, 16, 8, T.wood, 1);
    canvas.hline(2, 13, 14, 'wood-dark');
    canvas.set(8, 15, 'mustard-light');
    solid(canvas, 2, 4, 14, 6, T.paper, 2);
    canvas.fillRect(4, 5, 10, 2, 'charcoal');
    canvas.set(13, 8, 'leaf-light');
    canvas.fillRect(5, 1, 8, 4, 'white');
    canvas.hline(5, 3, 8, 'cloud');
  } else if (style === 1) {
    // A tall copier with a lid, a panel and two paper trays.
    solid(canvas, 0, 0, 18, 18, T.paper, 2);
    canvas.fillRect(1, 1, 16, 4, 'slate');
    canvas.fillRect(2, 2, 6, 2, 'sky-light');
    canvas.set(12, 3, 'leaf-light');
    canvas.set(14, 3, 'cloth-red');
    canvas.hline(0, 6, 18, 'silver');
    canvas.fillRect(2, 8, 14, 3, 'cloud');
    canvas.fillRect(2, 13, 14, 3, 'cloud');
    canvas.hline(2, 8, 14, 'gray');
    canvas.hline(2, 13, 14, 'gray');
  } else {
    // A desk printer on a steel stand with paper coming out.
    canvas.fillRect(1, 8, 16, 2, 'gray');
    canvas.hline(1, 8, 16, 'silver');
    post(canvas, 1, 10, 8, T.steel, 2);
    post(canvas, 15, 10, 8, T.steel, 2);
    canvas.fillRect(3, 14, 12, 1, 'slate');
    solid(canvas, 2, 3, 14, 5, T.dark, 2);
    canvas.fillRect(4, 4, 7, 1, 'gray');
    canvas.set(13, 5, 'leaf-light');
    canvas.fillRect(4, 0, 9, 3, 'white');
    canvas.hline(4, 2, 9, 'cloud');
    canvas.fillRect(5, 8, 7, 1, 'white');
  }
  return canvas;
}

function lockers(style) {
  const canvas = cv(21, 30);
  const door = (left, top, width, height, tones) => {
    solid(canvas, left, top, width, height, tones, 1);
    canvas.fillRect(left + 2, top + 2, width - 4, 1, tones[2]);
    canvas.fillRect(left + width - 3, top + Math.floor(height / 2), 1, 3, 'silver');
  };
  if (style === 0) {
    // Three tall mustard doors.
    canvas.fillRect(0, 0, 21, 30, 'charcoal');
    [0, 7, 14].forEach((left) => door(left, 0, 7, 28, T.mustard));
    canvas.fillRect(0, 28, 21, 2, 'slate');
  } else if (style === 1) {
    // Two rows of six small gray cubbies, each with a number plate.
    canvas.fillRect(0, 0, 21, 30, 'gray-dark');
    [0, 7, 14].forEach((left) =>
      [0, 10, 20].forEach((top) => {
        door(left, top, 7, 9, T.steel);
        canvas.set(left + 2, top + 5, 'white');
      }),
    );
  } else {
    // Wooden lockers with open slats, two columns.
    canvas.fillRect(0, 0, 21, 30, 'wood-dark');
    [0, 11].forEach((left) => {
      door(left, 0, 10, 28, T.wood);
      for (let y = 4; y < 14; y += 2) canvas.hline(left + 2, y, 6, 'wood-dark');
    });
    canvas.fillRect(0, 28, 21, 2, 'wood-dark');
  }
  return canvas;
}

function tallPlant(style) {
  const canvas = cv(12, 30);
  const pot = (tones, height = 8) => {
    solid(canvas, 2, 30 - height, 8, height, tones, 2);
    canvas.hline(2, 30 - height, 8, tones[0]);
    canvas.hline(3, 31 - height, 6, tones[2]);
  };
  if (style === 0) {
    // A ficus: a trunk and a round crown.
    canvas.fillRect(5, 12, 2, 12, 'wood-dark');
    canvas.fillEllipse(0, 0, 12, 14, 'leaf-dark');
    canvas.fillEllipse(0, 0, 12, 12, 'leaf');
    canvas.fillEllipse(2, 1, 5, 5, 'leaf-light');
    canvas.fillEllipse(6, 5, 4, 3, 'leaf-dark');
    pot(T.paper);
  } else if (style === 1) {
    // A palm: long arching fronds from one stem.
    canvas.fillRect(5, 8, 2, 16, 'wood');
    canvas.vline(5, 8, 16, 'wood-light');
    [[0, 3, 6, 3], [6, 3, 6, 3], [1, 0, 5, 3], [6, 0, 5, 3], [3, 5, 6, 3]].forEach(([x, y, w, h], i) =>
      canvas.fillEllipse(x, y, w, h + 1, i % 2 ? 'leaf-dark' : 'leaf'),
    );
    canvas.fillEllipse(4, 0, 4, 3, 'leaf-light');
    pot(T.blue);
  } else {
    // A snake plant in a tall dark pot.
    [[2, 8, 2], [4, 3, 2], [6, 0, 2], [8, 6, 2]].forEach(([x, top, w], i) => {
      canvas.fillRect(x, top, w, 22 - top, i % 2 ? 'leaf-dark' : 'leaf');
      canvas.vline(x, top, 22 - top, i % 2 ? 'leaf' : 'leaf-light');
    });
    canvas.fillRoundRect(2, 18, 8, 12, 3, 'charcoal');
    canvas.fillRoundRect(2, 18, 8, 11, 3, 'slate');
    canvas.hline(3, 18, 6, 'gray');
  }
  return canvas;
}

function bikeRack(style) {
  const canvas = cv(24, 18);
  const bike = (left, color) => {
    canvas.fillEllipse(left, 9, 8, 8, 'charcoal');
    canvas.fillEllipse(left + 1, 10, 6, 6, 'sky-light');
    canvas.fillEllipse(left + 2, 11, 4, 4, 'charcoal');
    canvas.fillEllipse(left + 11, 9, 8, 8, 'charcoal');
    canvas.fillEllipse(left + 12, 10, 6, 6, 'sky-light');
    canvas.fillEllipse(left + 13, 11, 4, 4, 'charcoal');
    canvas.fillPolygon([[left + 4, 13], [left + 7, 6], [left + 14, 6], [left + 15, 13]], color);
    canvas.fillRect(left + 7, 4, 3, 2, 'charcoal');
    canvas.fillRect(left + 14, 3, 3, 2, 'slate');
  };
  if (style === 0) {
    // Two steel hoops with a red bike leaning on the first.
    [1, 11].forEach((left) => {
      canvas.fillRoundRect(left, 6, 8, 12, 4, 'silver');
      canvas.fillRoundRect(left + 1, 7, 6, 10, 3, 'sky-light');
    });
    canvas.fillRoundRect(0, 16, 24, 2, 1, 'slate');
    bike(2, 'cloth-red');
  } else if (style === 1) {
    // A low wheel rack with five slots and no bike.
    canvas.fillRect(0, 14, 24, 4, 'slate');
    canvas.hline(0, 14, 24, 'gray');
    for (let x = 2; x < 22; x += 4) {
      canvas.fillRoundRect(x, 6, 2, 9, 1, 'silver');
      canvas.vline(x, 7, 7, 'white');
      canvas.fillRect(x, 15, 2, 3, 'charcoal');
    }
    canvas.fillRect(0, 6, 24, 1, 'gray');
  } else {
    // Two bikes side by side on a floor rail, one blue and one mustard, drawn smaller.
    canvas.fillRect(0, 16, 24, 2, 'slate');
    [[1, 'cloth-blue'], [12, 'mustard']].forEach(([left, color]) => {
      canvas.fillEllipse(left, 10, 6, 6, 'charcoal');
      canvas.fillEllipse(left + 1, 11, 4, 4, 'sky-light');
      canvas.fillEllipse(left + 6, 10, 6, 6, 'charcoal');
      canvas.fillEllipse(left + 7, 11, 4, 4, 'sky-light');
      canvas.fillPolygon([[left + 3, 13], [left + 5, 7], [left + 9, 7], [left + 9, 13]], color);
      canvas.fillRect(left + 4, 5, 3, 2, 'charcoal');
      canvas.fillRect(left + 9, 4, 3, 2, 'slate');
    });
  }
  return canvas;
}

function fridge(style) {
  const canvas = cv(12, 27);
  if (style === 0) {
    // A white single door fridge.
    solid(canvas, 0, 0, 12, 27, T.paper, 2);
    canvas.hline(1, 8, 10, 'silver');
    canvas.fillRect(9, 3, 1, 3, 'gray');
    canvas.fillRect(9, 11, 1, 6, 'gray');
    canvas.fillRect(2, 24, 8, 1, 'cloud');
    canvas.fillRect(2, 26, 2, 1, 'charcoal');
    canvas.fillRect(8, 26, 2, 1, 'charcoal');
  } else if (style === 1) {
    // A steel two door fridge with a freezer drawer on the bottom.
    solid(canvas, 0, 0, 12, 27, T.steel, 1);
    canvas.hline(1, 17, 10, 'slate');
    canvas.fillRect(9, 4, 1, 8, 'white');
    canvas.fillRect(9, 20, 1, 3, 'white');
    canvas.fillRect(2, 2, 3, 1, 'sky-light');
  } else {
    // A rounded mint fridge with a chrome handle and a magnet.
    canvas.fillRoundRect(0, 0, 12, 27, 4, 'leaf-dark');
    canvas.fillRoundRect(0, 0, 12, 26, 4, 'leaf');
    canvas.fillRoundRect(1, 1, 3, 12, 1, 'leaf-light');
    canvas.hline(1, 9, 10, 'leaf-dark');
    canvas.fillRect(9, 3, 1, 4, 'silver');
    canvas.fillRect(9, 12, 1, 7, 'silver');
    canvas.fillRect(3, 14, 2, 2, 'cloth-red');
    canvas.fillRect(2, 25, 2, 2, 'charcoal');
    canvas.fillRect(8, 25, 2, 2, 'charcoal');
  }
  return canvas;
}

function whiteboard(style) {
  const canvas = cv(24, 15);
  if (style === 0) {
    // A white board with a metal frame, a marker tray and a diagram.
    canvas.fillRoundRect(0, 0, 24, 15, 1, 'gray');
    canvas.fillRect(1, 1, 22, 11, 'white');
    canvas.fillRoundRect(3, 3, 6, 4, 1, 'cloth-blue');
    canvas.fillRoundRect(14, 3, 6, 4, 1, 'cloth-red');
    canvas.hline(9, 5, 5, 'charcoal');
    canvas.hline(4, 9, 15, 'silver');
    canvas.fillRect(0, 12, 24, 3, 'silver');
    canvas.fillRect(4, 13, 3, 1, 'cloth-red');
    canvas.fillRect(9, 13, 3, 1, 'leaf');
  } else if (style === 1) {
    // A board covered in sticky notes.
    canvas.fillRoundRect(0, 0, 24, 15, 1, 'wood');
    canvas.fillRect(1, 1, 22, 13, 'white');
    [[2, 2, 'lamp'], [8, 2, 'cloth-red-light'], [14, 3, 'sky'], [19, 2, 'leaf-light'], [4, 8, 'sky-light'], [11, 8, 'lamp'], [17, 8, 'cloth-red-light']].forEach(
      ([x, y, color]) => {
        canvas.fillRect(x, y, 4, 4, color);
        canvas.hline(x + 1, y + 1, 2, 'cloud');
      },
    );
  } else {
    // A glass board with a thin line frame and a few scribbles.
    canvas.fillRect(0, 0, 24, 15, 'cloud');
    canvas.fillRect(1, 1, 22, 13, 'sky-light');
    canvas.fillPolygon([[3, 1], [8, 1], [3, 8], [1, 8]], 'white');
    canvas.hline(5, 4, 8, 'cloth-blue');
    canvas.hline(8, 7, 11, 'cloth-red');
    canvas.hline(5, 10, 6, 'cloth-blue');
    canvas.set(0, 0, 'silver');
    canvas.set(23, 14, 'silver');
  }
  return canvas;
}

function neonSign(style) {
  const canvas = cv(18, 9);
  canvas.fillRoundRect(0, 0, 18, 9, 2, 'charcoal');
  if (style === 0) {
    // A lightning bolt in yellow on a dark plate.
    canvas.fillPolygon([[9, 1], [13, 1], [10, 4], [14, 4], [7, 8], [9, 5], [5, 5]], 'lamp');
    canvas.hline(9, 2, 3, 'lamp-glow');
  } else if (style === 1) {
    // A pink heart.
    canvas.fillEllipse(4, 1, 5, 5, 'stress-pink');
    canvas.fillEllipse(9, 1, 5, 5, 'stress-pink');
    canvas.fillPolygon([[4, 4], [14, 4], [9, 8]], 'stress-pink');
    canvas.set(6, 2, 'white');
  } else {
    // A coffee cup in blue with steam lines.
    canvas.fillRect(5, 3, 7, 5, 'sky');
    canvas.fillRect(12, 4, 2, 3, 'sky-light');
    canvas.hline(5, 3, 7, 'sky-light');
    canvas.vline(7, 0, 2, 'white');
    canvas.vline(10, 0, 2, 'white');
  }
  return canvas;
}

function screenProp(style) {
  const canvas = cv(21, 12);
  if (style === 0) {
    // A wall TV with a sunrise picture.
    canvas.fillRoundRect(0, 0, 21, 12, 1, 'charcoal');
    canvas.fillRect(1, 1, 19, 10, 'sky');
    canvas.fillRect(1, 1, 19, 3, 'sky-light');
    canvas.fillEllipse(3, 7, 15, 8, 'leaf');
    canvas.fillEllipse(13, 2, 3, 3, 'lamp');
  } else if (style === 1) {
    // A dashboard with three bars and a line.
    canvas.fillRoundRect(0, 0, 21, 12, 1, 'slate');
    canvas.fillRect(1, 1, 19, 10, 'navy');
    [[3, 4], [7, 7], [11, 5]].forEach(([x, height], i) => {
      canvas.fillRect(x, 10 - height, 3, height, ['leaf', 'lamp', 'sky'][i]);
    });
    canvas.hline(14, 3, 5, 'white');
    canvas.hline(14, 5, 4, 'silver');
    canvas.hline(14, 7, 5, 'white');
  } else {
    // A pull down projector screen with a bar at the bottom.
    canvas.fillRect(0, 0, 21, 1, 'charcoal');
    canvas.fillRect(1, 1, 19, 9, 'white');
    canvas.fillRect(1, 1, 19, 1, 'cloud');
    canvas.fillRect(3, 3, 8, 4, 'sky-light');
    canvas.hline(13, 3, 5, 'silver');
    canvas.hline(13, 5, 4, 'silver');
    canvas.fillRect(0, 10, 21, 2, 'gray');
    canvas.hline(0, 10, 21, 'silver');
  }
  return canvas;
}

function wallShelf(style) {
  const canvas = cv(18, 9);
  if (style === 0) {
    // A shelf with two small pots.
    solid(canvas, 0, 7, 18, 2, T.wood, 0);
    [3, 11].forEach((x, i) => {
      canvas.fillEllipse(x, 0, 5, 5, i ? 'leaf-dark' : 'leaf');
      canvas.fillRect(x + 1, 4, 3, 3, 'cloud');
      canvas.hline(x + 1, 4, 3, 'white');
    });
  } else if (style === 1) {
    // A shelf with a few books and a mug.
    solid(canvas, 0, 7, 18, 2, T.metal, 0);
    [[1, 5, 'cloth-blue'], [4, 4, 'cloth-red'], [7, 5, 'mustard']].forEach(([x, h, color]) => {
      canvas.fillRect(x, 7 - h, 3, h, color);
      canvas.vline(x, 7 - h, h, `${color}-light`);
    });
    mug(canvas, 13, 7, T.paper);
  } else {
    // A floating shelf with archive boxes.
    solid(canvas, 0, 7, 18, 2, T.paper, 0);
    solid(canvas, 1, 1, 7, 6, T.wood, 0);
    solid(canvas, 9, 2, 7, 5, T.blue, 0);
    canvas.fillRect(3, 3, 3, 1, 'cloud');
    canvas.fillRect(11, 4, 3, 1, 'cloud');
  }
  return canvas;
}

const BEAN_A = [['cloth-blue-light', 'cloth-blue', 'cloth-blue-dark'], 'mustard'];
const BEAN_B = [['cloth-red-light', 'cloth-red', 'cloth-red-dark'], 'cloud'];

export function coworkingProps() {
  return {
    'shared-desk': trio(() => sharedDesk(0), () => sharedDesk(1), () => sharedDesk(2)),
    'hot-desk': trio(() => hotDesk(0), () => hotDesk(1), () => hotDesk(2)),
    'standing-desk': trio(() => standingDesk(0), () => standingDesk(1), () => standingDesk(2)),
    'beanbag-a': trio(
      () => beanbag(0, BEAN_A[0], BEAN_A[1]),
      () => beanbag(1, BEAN_A[0], BEAN_A[1]),
      () => beanbag(2, BEAN_A[0], BEAN_A[1]),
    ),
    'beanbag-b': trio(
      () => beanbag(0, BEAN_B[0], BEAN_B[1]),
      () => beanbag(1, BEAN_B[0], BEAN_B[1]),
      () => beanbag(2, BEAN_B[0], BEAN_B[1]),
    ),
    'meeting-table': trio(() => meetingTable(0), () => meetingTable(1), () => meetingTable(2)),
    sofa: trio(() => sofa(0), () => sofa(1), () => sofa(2)),
    'coffee-table': trio(() => coffeeTable(0), () => coffeeTable(1), () => coffeeTable(2)),
    'phone-booth': trio(() => phoneBooth(0), () => phoneBooth(1), () => phoneBooth(2)),
    'coffee-bar': trio(() => coffeeBar(0), () => coffeeBar(1), () => coffeeBar(2)),
    'printer-station': trio(() => printerStation(0), () => printerStation(1), () => printerStation(2)),
    lockers: trio(() => lockers(0), () => lockers(1), () => lockers(2)),
    'tall-plant': trio(() => tallPlant(0), () => tallPlant(1), () => tallPlant(2)),
    bookshelf: trio(
      () => bookshelf(21, 'cool', 5, 0),
      () => bookshelf(21, 'green', 9, 1),
      () => bookshelf(21, 'warm', 15, 2),
    ),
    'bike-rack': trio(() => bikeRack(0), () => bikeRack(1), () => bikeRack(2)),
    fridge: trio(() => fridge(0), () => fridge(1), () => fridge(2)),
    whiteboard: trio(() => whiteboard(0), () => whiteboard(1), () => whiteboard(2)),
    'neon-sign': trio(() => neonSign(0), () => neonSign(1), () => neonSign(2)),
    screen: trio(() => screenProp(0), () => screenProp(1), () => screenProp(2)),
    'wall-shelf': trio(() => wallShelf(0), () => wallShelf(1), () => wallShelf(2)),
    clock: clockTrio(),
  };
}

export const coworkingGroup = {
  name: 'coworking',
  draw() {
    return propSprites('coworking', coworkingProps(), [[24, 12]]);
  },
};
