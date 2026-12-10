import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { scalePx } from '../scale.mjs';
import { TONES, screen, solid } from '../units/fittings.mjs';
import { bedFrame, condoDrawers } from './condo.mjs';
import { propSprites, sharedProps, sofaDrawer, three } from './office.mjs';

// Hotel room props, shared by the single room, the double room and the suite, placed by the
// client on top of the bare room (units/<room>/empty_day). Looks: `idle` is the clean room
// waiting for a guest, lights off; `busy` is a guest awake inside (lamps lit, TV on); `sleep`
// is the bed slept in (the guest walks in as a person, never as part of a prop); `dirty` is the
// room after checkout (bed unmade, tray left out). Every kind has three variants of one size.
// Overlays `hotel/overlay/<room>-grime` and `-roaches` go over a dirty and an infested room.
// The sizes match packages/engine-cs/fixtures/client/interior.json.

const { wood: WOOD, metal: METAL, steel: STEEL, paper: PAPER, blue: BLUE, red: RED, mustard: MUSTARD, navy: NAVY, dark: DARK } = TONES;
const FLOOR_ROW = metrics.floorHeight - metrics.slabHeight - 1;

function blank(width, height) {
  return new PixelCanvas(width, height);
}

// A crumpled towel left on a piece of furniture: `left`, `top` is its top-left corner.
function towel(c, left, top) {
  c.fillRoundRect(left, top, 4, 2, 1, 'white');
  c.hline(left + 1, top + 1, 3, 'cloud');
}

// A bed in the hotel's colors. `dirty` is the slept-in bed with a towel at the foot.
function hotelBed(style, tones, blanket) {
  const draw = bedFrame(style, tones, blanket);
  return (c, w, h, look) => {
    draw(c, w, h, look === 'dirty' ? 'sleep' : look);
    if (look === 'dirty') {
      towel(c, 1, 3);
      c.fillRect(Math.floor(w / 2), 8, 2, 1, 'wood-dark');
    }
  };
}

function suitcase(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      c.fillRect(3, 0, 3, 3, 'slate');
      c.fillRect(4, 1, 1, 2, 'sky-light');
      solid(c, 0, 2, w, 8, STEEL, 2);
      c.vline(3, 3, 6, 'gray-dark');
      c.vline(6, 3, 6, 'gray-dark');
    } else if (style === 1) {
      c.hline(3, 0, 3, 'charcoal');
      c.vline(3, 0, 3, 'charcoal');
      c.vline(5, 0, 3, 'charcoal');
      solid(c, 0, 2, w, 8, BLUE, 2);
      c.hline(1, 6, w - 2, 'cloth-blue-dark');
      c.fillRect(4, 5, 2, 3, 'mustard');
    } else {
      solid(c, 0, 2, w, 8, WOOD, 1);
      c.fillRect(0, 5, w, 1, 'mustard');
      c.fillRect(4, 4, 1, 3, 'mustard-light');
      c.hline(0, 2, 2, 'mustard');
      c.hline(w - 2, 2, 2, 'mustard');
    }
    c.fillRect(1, base, 2, 1, 'ink');
    c.fillRect(w - 3, base, 2, 1, 'ink');
  };
}

function towels(style) {
  return (c, w, h) => {
    if (style === 0) {
      solid(c, 0, 0, w, 3, PAPER, 1);
      c.hline(1, 1, w - 2, 'cloud');
    } else if (style === 1) {
      solid(c, 0, 1, w, 2, BLUE, 1);
      solid(c, 1, 0, w - 2, 2, PAPER, 1);
    } else {
      c.fillRoundRect(0, 0, 4, 3, 1, 'white');
      c.fillRoundRect(4, 0, 4, 3, 1, 'cloud');
      c.set(1, 1, 'silver');
      c.set(5, 1, 'silver');
    }
  };
}

function minibar(style) {
  return (c, w, h) => {
    if (style === 0) {
      solid(c, 0, 0, w, h, STEEL, 1);
      c.fillRect(1, 1, 7, 4, 'glass');
      c.fillRect(2, 2, 2, 2, 'cloth-red');
      c.fillRect(5, 2, 2, 2, 'leaf');
      c.set(7, 7, 'lamp');
    } else if (style === 1) {
      solid(c, 0, 0, w, 2, WOOD, 0);
      solid(c, 0, 2, w, h - 2, PAPER, 1);
      c.vline(7, 4, 3, 'silver');
      c.fillRect(2, 4, 2, 3, 'cloud');
    } else {
      solid(c, 0, 0, w, h, DARK, 2);
      c.fillRect(1, 1, 7, 2, 'charcoal');
      c.set(6, 2, 'lamp');
      c.hline(2, 5, 5, 'gray');
    }
  };
}

function luggageRack(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      c.hline(0, 0, w, 'wood-light');
      c.hline(0, 1, w, 'wood');
      c.fillPolygon([[1, 2], [3, 2], [9, base + 1], [7, base + 1]], 'wood-dark');
      c.fillPolygon([[8, 2], [10, 2], [4, base + 1], [2, base + 1]], 'wood');
    } else if (style === 1) {
      c.hline(0, 0, w, 'silver');
      c.hline(0, 1, w, 'gray');
      c.fillRect(2, 2, 1, h - 2, 'slate');
      c.fillRect(w - 3, 2, 1, h - 2, 'slate');
      c.hline(2, 4, w - 4, 'cloth-red');
      c.hline(1, base, 3, 'charcoal');
      c.hline(w - 4, base, 3, 'charcoal');
    } else {
      solid(c, 0, 0, w, 3, WOOD, 1);
      for (const x of [2, 5, 8]) c.vline(x, 1, 1, 'wood-dark');
      c.fillRect(1, 3, 2, h - 3, 'wood-dark');
      c.fillRect(w - 3, 3, 2, h - 3, 'wood-dark');
      c.hline(3, 5, w - 6, 'wood-dark');
    }
  };
}

function wallLamp(style) {
  return (c, w, h, look) => {
    const lit = look === 'busy';
    if (style === 0) {
      c.fillPolygon([[1, 0], [6, 0], [7, 4], [0, 4]], lit ? 'lamp-glow' : 'cloud');
      c.hline(0, 4, 8, lit ? 'lamp' : 'silver');
      c.fillRect(3, 5, 2, 2, 'charcoal');
      c.hline(2, 7, 4, 'charcoal');
    } else if (style === 1) {
      c.fillPolygon([[0, 0], [7, 0], [5, 4], [2, 4]], lit ? 'lamp-glow' : 'silver');
      c.hline(1, 0, 6, lit ? 'lamp' : 'white');
      c.fillRect(3, 4, 2, 3, 'slate');
      c.hline(1, 7, 6, 'slate');
    } else {
      c.fillRoundRect(3, 0, 5, 4, 2, lit ? 'lamp-glow' : 'cloud');
      c.set(4, 1, lit ? 'white' : 'silver');
      c.hline(0, 4, 5, 'gray');
      c.vline(0, 4, 4, 'gray');
      c.fillRect(0, 7, 2, 1, 'charcoal');
    }
  };
}

function writingDesk(style) {
  return (c, w, h, look) => {
    const busy = look === 'busy';
    const base = h - 1;
    if (style === 0) {
      solid(c, 0, 5, w, 3, WOOD, 1);
      c.fillRect(1, 8, 2, 9, 'wood-dark');
      c.fillRect(w - 3, 8, 2, 9, 'wood-dark');
      c.fillPolygon([[2, 2], [6, 2], [7, 5], [1, 5]], busy ? 'lamp-glow' : 'cloud');
      c.vline(4, 5, 0, 'charcoal');
      if (!busy) c.fillRect(12, 3, 5, 2, 'white');
      else c.fillRect(12, 3, 5, 2, 'cloud');
    } else if (style === 1) {
      solid(c, 0, 5, w, 3, WOOD, 1);
      solid(c, w - 8, 8, 7, 9, WOOD, 1);
      c.hline(w - 7, 12, 5, 'wood-dark');
      pull(c, w - 5, 10, 2);
      pull(c, w - 5, 14, 2);
      c.fillRect(1, 8, 2, 9, 'wood-dark');
      screen(c, 4, 0, 9, 5, busy);
      c.hline(3, 5, 11, 'gray');
    } else {
      solid(c, 0, 0, w, 8, WOOD, 1);
      c.fillRect(2, 1, w - 4, 3, 'wood-dark');
      c.fillRect(3, 2, 4, 2, 'cloth-red');
      c.fillRect(9, 2, 4, 2, 'cloth-blue');
      c.fillRect(15, 2, 3, 2, 'cloud');
      c.hline(1, 4, w - 2, 'wood-light');
      c.hline(1, 5, w - 2, 'wood-light');
      c.fillRect(1, 8, 2, 9, 'wood-dark');
      c.fillRect(w - 3, 8, 2, 9, 'wood-dark');
      if (busy) c.fillRect(7, 6, 6, 1, 'white');
    }
    const chairX = style === 1 ? 9 : 11;
    if (style !== 2) {
      solid(c, chairX - 3, base - 7, 6, 5, [DARK, NAVY][style], 2);
      c.fillRect(chairX - 3, base - 2, 6, 1, 'charcoal');
      c.vline(chairX - 3, base - 1, 2, 'charcoal');
      c.vline(chairX + 2, base - 1, 2, 'charcoal');
    }
  };
}

function pull(c, x, y, w = 2) {
  c.hline(x, y, w, 'silver');
}

function coffeeTable(style) {
  return (c, w, h, look) => {
    const base = h - 1;
    if (style === 0) {
      solid(c, 0, 6, w, 2, WOOD, 1);
      c.fillRect(1, 8, 2, 3, 'wood-dark');
      c.fillRect(w - 3, 8, 2, 3, 'wood-dark');
    } else if (style === 1) {
      c.fillEllipse(0, 6, w, 3, 'sky');
      c.fillEllipse(0, 6, w, 2, 'sky-light');
      c.fillRect(5, 9, 2, 2, 'gray');
      c.hline(3, base, 6, 'slate');
    } else {
      solid(c, 0, 5, w, 6, MUSTARD, 3);
      c.hline(2, 5, w - 4, 'mustard-light');
      c.fillRect(2, base, 2, 1, 'wood-dark');
      c.fillRect(w - 4, base, 2, 1, 'wood-dark');
    }
    if (look === 'busy') {
      c.fillRect(2, 4, 4, 2, 'cloth-red');
      c.fillRect(7, 4, 3, 2, 'white');
    }
    if (look === 'dirty') {
      c.fillRect(1, 5, 7, 1, 'silver');
      c.fillRect(2, 3, 3, 2, 'white');
      c.set(3, 3, 'cloth-red');
      c.fillRect(8, 3, 2, 2, 'cloud');
      c.set(9, 3, 'wood-dark');
    }
  };
}

function tvCabinet(style) {
  return (c, w, h, look) => {
    const lit = look === 'busy';
    const base = h - 1;
    if (style === 0) {
      screen(c, 0, 0, w, 10, lit);
      c.fillRect(6, 10, 3, 1, 'charcoal');
      solid(c, 0, 11, w, 6, WOOD, 1);
      c.hline(1, 13, w - 2, 'wood-dark');
      pull(c, 6, 14, 3);
    } else if (style === 1) {
      solid(c, 0, 0, w, 11, DARK, 3);
      c.fillRect(2, 2, w - 4, 7, lit ? 'sky-light' : 'charcoal');
      if (lit) c.hline(2, 5, w - 4, 'white');
      solid(c, 1, 11, w - 2, 6, METAL, 1);
      c.fillRect(3, 13, 4, 3, 'slate');
      c.fillRect(8, 13, 4, 3, 'slate');
    } else {
      screen(c, 1, 0, w - 2, 9, lit);
      c.fillRect(1, 9, w - 2, 1, 'wood-light');
      solid(c, 0, 10, w, 2, WOOD, 0);
      c.fillRect(2, 12, 2, 5, 'wood-dark');
      c.fillRect(w - 4, 12, 2, 5, 'wood-dark');
      c.fillRect(5, 13, 5, 2, 'cloth-blue');
    }
    c.hline(1, base, 2, 'wood-dark');
    c.hline(w - 3, base, 2, 'wood-dark');
  };
}

function partition(style) {
  return (c, w, h) => {
    const base = h - 1;
    if (style === 0) {
      c.fillRect(0, 0, w, h, 'concrete-light');
      c.vline(0, 0, h, 'white');
      c.vline(w - 1, 0, h, 'concrete');
      c.hline(0, base, w, 'wood-dark');
      c.hline(0, base - 1, w, 'wood');
    } else if (style === 1) {
      c.fillRect(0, 0, w, h, 'gray');
      c.fillRect(1, 1, w - 2, h - 4, 'sky-light');
      c.vline(1, 2, 12, 'white');
      c.fillRect(0, base - 1, w, 2, 'slate');
    } else {
      c.fillRect(0, 0, w, h, 'wood');
      for (let y = 2; y < h; y += 3) c.hline(0, y, w, 'wood-dark');
      c.vline(0, 0, h, 'wood-light');
    }
  };
}

const set = (draw) => [draw(0), draw(1), draw(2)];

export function hotelProps() {
  const bedLooks = ['idle', 'sleep', 'dirty'];
  const beds = () => [hotelBed(0, WOOD, BLUE), hotelBed(1, DARK, RED), hotelBed(2, METAL, NAVY)];
  return {
    'bed-single': three(23, 12, beds(), bedLooks),
    'bed-double': three(33, 12, beds(), bedLooks),
    nightstand: three(9, 18, set(condoDrawers.nightstand), ['idle', 'busy']),
    'wall-lamp': three(8, 8, set(wallLamp), ['idle', 'busy']),
    suitcase: three(9, 11, set(suitcase)),
    towels: three(8, 3, set(towels)),
    armchair: three(
      12,
      12,
      [sofaDrawer(0, TONES.mustard, null), sofaDrawer(1, TONES.red, null), sofaDrawer(2, TONES.navy, null)].map(
        (draw) => (c, w, h, look) => {
          draw(c, w, h);
          if (look === 'dirty') towel(c, 4, 4);
        },
      ),
      ['idle', 'dirty'],
    ),
    'coffee-table': three(12, 11, set(coffeeTable), ['idle', 'busy', 'dirty']),
    'tv-cabinet': three(15, 17, set(tvCabinet), ['idle', 'busy']),
    'writing-desk': three(21, 17, set(writingDesk), ['idle', 'busy']),
    'luggage-rack': three(12, 8, set(luggageRack)),
    minibar: three(9, 9, set(minibar)),
    partition: three(5, 39, set(partition)),
    'plant-small': sharedProps['plant-small'](),
    'plant-medium': sharedProps['plant-medium'](),
    'floor-lamp': three(8, 20, set(condoDrawers.floorLamp), ['idle', 'busy']),
    dresser: three(21, 15, set(condoDrawers.dresser)),
    mirror: sharedProps.mirror(),
    clock: sharedProps.clock(),
    'picture-small': sharedProps['picture-small'](),
    'picture-wide': sharedProps['picture-wide'](),
  };
}

// Grime and roaches over a whole room, at the spots the fixed sprites had them. The spots and
// widths below are in the old 8 px tile art and are scaled to 12 px when drawn.
const ROOMS = {
  'single-room': {
    width: 32,
    grime: [
      [11, 27],
      [14, 26],
      [25, 27],
      [29, 26],
      [12, 24],
      [29, 23],
    ],
    roaches: [
      [12, 6],
      [20, 14],
      [27, 3],
      [16, 20],
      [24, 26],
      [10, 27],
      [22, 22],
      [28, 17],
    ],
  },
  'double-room': {
    width: 48,
    grime: [
      [11, 27],
      [15, 26],
      [26, 27],
      [33, 26],
      [40, 27],
      [45, 26],
      [12, 24],
      [44, 23],
    ],
    roaches: [
      [12, 6],
      [36, 4],
      [41, 13],
      [22, 15],
      [16, 23],
      [30, 26],
      [44, 27],
      [27, 20],
    ],
  },
  suite: {
    width: 80,
    grime: [
      [11, 27],
      [19, 26],
      [29, 27],
      [43, 26],
      [53, 27],
      [66, 26],
      [75, 27],
      [44, 23],
    ],
    roaches: [
      [12, 6],
      [33, 3],
      [38, 13],
      [43, 15],
      [52, 14],
      [61, 22],
      [70, 26],
      [25, 26],
    ],
  },
};

function overlays() {
  return Object.entries(ROOMS).flatMap(([room, { width, grime, roaches }]) => {
    const dirt = blank(scalePx(width), FLOOR_ROW + 1);
    grime.forEach(([x, y], index) => {
      const color = index % 2 === 0 ? 'leaf-dark' : 'concrete-dark';
      dirt.hline(scalePx(x), scalePx(y), 2, color);
      dirt.set(scalePx(x) + 1, scalePx(y) + 1, color);
    });
    const bugs = blank(scalePx(width), FLOOR_ROW + 1);
    roaches.forEach(([x, y]) => {
      bugs.hline(scalePx(x), scalePx(y), 3, 'wood-dark');
      bugs.set(scalePx(x) + 1, scalePx(y) - 1, 'wood-dark');
    });
    return [
      { id: `hotel/overlay/${room}-grime`, canvas: dirt },
      { id: `hotel/overlay/${room}-roaches`, canvas: bugs },
    ];
  });
}

export const hotelGroup = {
  name: 'hotel',
  draw() {
    return propSprites(
      'hotel',
      hotelProps(),
      [
        [14, 11],
        [21, 11],
      ],
      overlays(),
    );
  },
};
