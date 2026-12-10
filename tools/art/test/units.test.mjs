import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { drawGroups } from '../src/build.mjs';
import { unitsGroup } from '../src/groups/units.mjs';
import { metrics } from '../src/metrics.mjs';
import { colorIndex } from '../src/palette.mjs';

const interior = JSON.parse(
  readFileSync(
    new URL('../../../packages/engine-cs/fixtures/client/interior.json', import.meta.url),
    'utf8',
  ),
);
const windowsOf = (subject) => interior.specs[subject].spec.windows;
// A glass pixel in the left pane, below the reflection streak and clear of the gathered curtains.
const glassPoint = ({ left, top, width, height }) => [
  left + Math.floor(width / 2) - 3,
  top + height - 2,
];

const [{ sprites }] = drawGroups([unitsGroup]);
const byId = Object.fromEntries(sprites.map((sprite) => [sprite.id, sprite.canvas]));
const DEPTH_LAYER = /\/(back-|front-|side_|ceiling_|floor_)/;
const rentableIds = Object.keys(byId).filter(
  (id) =>
    /^units\/(office|condo|.*room|suite|housekeeping)\//.test(id) &&
    !DEPTH_LAYER.test(id) &&
    !id.includes('-underground_'),
);
const cathedralVariants = ['empty_day', 'empty_night', 'wedding_day', 'wedding_night'];
const catalogWidthTiles = {
  office: 9,
  condo: 16,
  'single-room': 4,
  'double-room': 6,
  suite: 10,
  housekeeping: 15,
};
const hotelRooms = ['single-room', 'double-room', 'suite'];
const rentals = ['office', 'condo'];
const states = (subject) => {
  if (hotelRooms.includes(subject)) {
    return ['empty', 'vacant', 'closed', 'occupied', 'sleeping', 'dirty', 'infested'];
  }
  if (subject === 'condo') return ['empty', 'closed', 'occupied', 'sleeping'];
  // Housekeeping has a bare `empty` room too, as the base for its seeded furniture.
  return rentals.includes(subject) || subject === 'housekeeping'
    ? ['empty', 'closed', 'occupied']
    : ['closed', 'occupied'];
};
const variantsOf = (subject) =>
  states(subject).flatMap((state) => [`${state}_day`, `${state}_night`]);
const windowCentre = Object.fromEntries(
  Object.keys(catalogWidthTiles).map((subject) => [subject, glassPoint(windowsOf(subject)[0])]),
);
const countColor = (canvas, color) =>
  canvas.pixels.filter((index) => index === colorIndex(color)).length;

describe('units group', () => {
  it('draws the windows at the rects of the interior specs', () => {
    const specs = Object.values(interior.specs)
      .map(({ spec }) => spec)
      .filter((spec) => spec.windows.length > 0);
    expect(specs.length).toBeGreaterThan(10);
    for (const spec of specs) {
      const sprite = byId[spec.baseSprite];
      expect(sprite, spec.baseSprite).toBeDefined();
      expect(sprite.width).toBe(spec.room.width);
      expect(sprite.height).toBe(spec.room.height);
      for (const window of spec.windows) {
        const [x, y] = glassPoint(window);
        expect(sprite.get(x, y), `${spec.baseSprite} glass`).toBe(0);
        expect(sprite.get(window.left - 1, window.top - 1), `${spec.baseSprite} frame`).toBe(
          colorIndex('silver'),
        );
        expect(sprite.get(window.left + window.width, window.top + window.height)).toBe(
          colorIndex('gray'),
        );
      }
    }
  });

  it('draws no person in any unit sprite', () => {
    const skin = ['skin-light', 'skin-mid', 'skin-dark'].map(colorIndex);
    for (const [id, canvas] of Object.entries(byId)) {
      expect(
        canvas.pixels.some((index) => skin.includes(index)),
        id,
      ).toBe(false);
    }
  });

  it('draws every state at day and night, hotel rooms also dirty and infested', () => {
    const expected = Object.keys(catalogWidthTiles).flatMap((subject) =>
      variantsOf(subject).map((variant) => `units/${subject}/${variant}`),
    );
    expect(rentableIds).toEqual(expected);
  });

  it('sizes every sprite from the catalog width and one floor', () => {
    for (const [subject, widthTiles] of Object.entries(catalogWidthTiles)) {
      for (const variant of variantsOf(subject)) {
        const sprite = byId[`units/${subject}/${variant}`];
        expect(sprite.width).toBe(widthTiles * metrics.tileWidth);
        expect(sprite.height).toBe(metrics.floorHeight);
      }
    }
  });

  it('frames the room in ink and keeps the floor slab of a bare tile', () => {
    const slabTop = metrics.floorHeight - metrics.slabHeight;
    for (const subject of Object.keys(catalogWidthTiles)) {
      const day = byId[`units/${subject}/occupied_day`];
      const night = byId[`units/${subject}/closed_night`];
      expect(day.get(0, 0)).toBe(colorIndex('ink'));
      expect(day.get(day.width - 1, slabTop - 1)).toBe(colorIndex('ink'));
      expect(day.get(0, slabTop)).toBe(colorIndex('concrete-light'));
      expect(night.get(0, slabTop)).toBe(colorIndex('concrete-dark'));
    }
  });

  it('keeps window glass clear and lights it at night only when the unit is occupied', () => {
    for (const [subject, [x, y]] of Object.entries(windowCentre)) {
      expect(byId[`units/${subject}/occupied_day`].get(x, y)).toBe(0);
      expect(byId[`units/${subject}/occupied_night`].get(x, y)).toBe(0);
      expect(byId[`units/${subject}/closed_day`].get(x, y)).not.toBe(0);
      expect(byId[`units/${subject}/closed_night`].get(x, y)).not.toBe(0);
      if (states(subject).includes('empty')) {
        expect(byId[`units/${subject}/empty_day`].get(x, y)).toBe(0);
        expect(byId[`units/${subject}/empty_night`].get(x, y)).toBe(0);
      }
    }
  });

  it('leaves grime on the floor of dirty and infested hotel rooms', () => {
    for (const room of hotelRooms) {
      const clean = countColor(byId[`units/${room}/occupied_day`], 'leaf-dark');
      expect(countColor(byId[`units/${room}/dirty_day`], 'leaf-dark')).toBeGreaterThan(clean);
      expect(byId[`units/${room}/dirty_day`].pixels).not.toEqual(
        byId[`units/${room}/occupied_day`].pixels,
      );
    }
  });

  it('adds 4 to 8 roaches of 3 pixels each to the dirty room when infested', () => {
    for (const room of hotelRooms) {
      const roachPixels =
        countColor(byId[`units/${room}/infested_day`], 'wood-dark') -
        countColor(byId[`units/${room}/dirty_day`], 'wood-dark');
      expect(roachPixels).toBeGreaterThanOrEqual(12);
      expect(roachPixels).toBeLessThanOrEqual(24);
    }
  });

  it('lights the washers in housekeeping only while occupied', () => {
    const lit = (variant) => countColor(byId[`units/housekeeping/${variant}`], 'cloth-blue');
    expect(lit('occupied_day')).toBeGreaterThan(lit('closed_day'));
  });
});

describe('cathedral', () => {
  const lancetPane = [99, 112];

  it('draws empty and wedding, day and night, 28 tiles by 4 floors', () => {
    for (const variant of cathedralVariants) {
      const sprite = byId[`units/cathedral/${variant}`];
      expect(sprite, variant).toBeDefined();
      expect(sprite.width).toBe(28 * metrics.tileWidth);
      expect(sprite.height).toBe(4 * metrics.floorHeight);
    }
  });

  it('keeps the floor slab of a bare tile under the whole nave', () => {
    const day = byId['units/cathedral/empty_day'];
    const slabTop = day.height - metrics.slabHeight;
    expect(day.get(day.width - 1, slabTop)).toBe(colorIndex('concrete-light'));
    expect(byId['units/cathedral/empty_night'].get(day.width - 1, slabTop)).toBe(
      colorIndex('concrete'),
    );
  });

  it('lays a red carpet and flowers only for the wedding', () => {
    const empty = byId['units/cathedral/empty_day'];
    const wedding = byId['units/cathedral/wedding_day'];
    expect(countColor(wedding, 'cloth-red')).toBeGreaterThan(countColor(empty, 'cloth-red') + 200);
    expect(countColor(wedding, 'leaf')).toBeGreaterThan(countColor(empty, 'leaf'));
  });

  it('lights the stained glass at night only during a wedding', () => {
    const [x, y] = lancetPane;
    expect(byId['units/cathedral/empty_day'].get(x, y)).not.toBe(colorIndex('night-deep'));
    expect(byId['units/cathedral/empty_night'].get(x, y)).toBe(colorIndex('night-deep'));
    expect(byId['units/cathedral/wedding_night'].get(x, y)).not.toBe(colorIndex('night-deep'));
  });
});

describe('entertainment units', () => {
  const variants = {
    cinema: ['empty_day', 'empty_night', 'show_day', 'show_night'],
    'party-hall': ['empty_day', 'empty_night', 'party_day', 'party_night'],
  };
  const widthTiles = { cinema: 31, 'party-hall': 24 };

  it('draws every variant two floors tall at the catalog width', () => {
    for (const [subject, names] of Object.entries(variants)) {
      for (const name of names) {
        const sprite = byId[`units/${subject}/${name}`];
        expect(sprite, `${subject}/${name}`).toBeDefined();
        expect(sprite.width).toBe(widthTiles[subject] * metrics.tileWidth);
        expect(sprite.height).toBe(2 * metrics.floorHeight);
      }
    }
  });

  it('keeps a bare-tile slab along the bottom of both units', () => {
    for (const subject of Object.keys(variants)) {
      const day = byId[`units/${subject}/empty_day`];
      const slabTop = day.height - metrics.slabHeight;
      expect(day.get(day.width - 2, slabTop)).toBe(colorIndex('concrete-light'));
    }
  });

  it('shows the film and the beam only during a show', () => {
    const empty = byId['units/cinema/empty_day'];
    const show = byId['units/cinema/show_day'];
    expect(countColor(show, 'lamp-glow')).toBeGreaterThan(countColor(empty, 'lamp-glow') + 20);
    expect(countColor(byId['units/cinema/show_night'], 'sky')).toBe(countColor(show, 'sky'));
  });

  it('adds streamers and confetti only during a party, and lights the windows at night', () => {
    const empty = byId['units/party-hall/empty_day'];
    const party = byId['units/party-hall/party_day'];
    expect(countColor(party, 'lamp')).toBeGreaterThan(countColor(empty, 'lamp'));
    const [x, y] = [28, 40];
    expect(byId['units/party-hall/empty_night'].get(x, y)).toBe(0);
    expect(byId['units/party-hall/party_night'].get(x, y)).toBe(0);
  });

  it('has no middle slab inside the tall room', () => {
    for (const subject of Object.keys(variants)) {
      const day = byId[`units/${subject}/empty_day`];
      const middleSlabRow = metrics.floorHeight - 1;
      expect(day.get(day.width - 3, middleSlabRow)).not.toBe(colorIndex('concrete-dark'));
    }
  });
});

describe('rental units', () => {
  it('shows the bare room when empty and furniture when closed or occupied', () => {
    for (const subject of rentals) {
      const count = (state) => byId[`units/${subject}/${state}_day`].pixels.filter(Boolean).length;
      const shape = (state) => [...byId[`units/${subject}/${state}_day`].pixels].join();
      expect(shape('closed')).not.toBe(shape('empty'));
      expect(shape('occupied')).not.toBe(shape('closed'));
      expect(count('empty')).toBeGreaterThan(0);
    }
  });

  it('lights the room at night only when occupied and keeps the glass clear', () => {
    for (const subject of rentals) {
      const [x, y] = windowCentre[subject];
      for (const state of ['empty', 'occupied']) {
        expect(byId[`units/${subject}/${state}_night`].get(x, y), `${subject} ${state}`).toBe(0);
      }
      expect(byId[`units/${subject}/closed_night`].get(x, y)).not.toBe(0);
      expect(byId[`units/${subject}/closed_day`].get(x, y)).not.toBe(0);
      const [left, top] = [windowCentre[subject][0] - 6, 4];
      for (const time of ['day', 'night']) {
        const open = byId[`units/${subject}/occupied_${time}`];
        expect(open.get(left, top + 3), `${subject} ${time} curtain`).toBe(colorIndex('cloud'));
      }
      const lit = byId[`units/${subject}/occupied_night`];
      const dark = byId[`units/${subject}/closed_night`];
      const day = byId[`units/${subject}/occupied_day`];
      expect(lit.get(3, 20)).toBe(day.get(3, 20));
      expect(dark.get(3, 20)).not.toBe(day.get(3, 20));
      expect(countColor(dark, 'lamp')).toBe(0);
      expect(countColor(dark, 'lamp-glow')).toBe(0);
    }
  });
});

describe('sleeping units', () => {
  const sleepers = ['condo', ...hotelRooms];

  it('draws a bed with someone in it, dark and curtained like a closed unit', () => {
    for (const subject of sleepers) {
      const shape = (state, time = 'day') =>
        [...byId[`units/${subject}/${state}_${time}`].pixels].join();
      expect(shape('sleeping')).not.toBe(shape('closed'));
      expect(shape('sleeping')).not.toBe(shape('occupied'));
      const night = byId[`units/${subject}/sleeping_night`];
      expect(countColor(night, 'lamp')).toBe(0);
      expect(countColor(night, 'lamp-glow')).toBe(0);
    }
  });
});
