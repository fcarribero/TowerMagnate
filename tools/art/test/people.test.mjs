import { describe, expect, it } from 'vitest';
import { drawGroups } from '../src/build.mjs';
import {
  HAIR_STYLES,
  PERSON_LOWERS,
  PERSON_MODELS,
  PERSON_POSES,
  PERSON_TYPES,
  SHIRT_STYLES,
  drawCalmPerson,
  drawStyledPerson,
  modelsOfType,
  peopleGroup,
} from '../src/groups/people.mjs';
import { metrics } from '../src/metrics.mjs';
import { colorIndex } from '../src/palette.mjs';

const [{ sprites }] = drawGroups([peopleGroup]);
const byId = Object.fromEntries(sprites.map((sprite) => [sprite.id, sprite.canvas]));
const POSE_IDS = ['walk_01', 'walk_02', 'stand', 'idle_01', 'idle_02'];
const { frameWidth, frameHeight } = metrics.person;
// Recolorable layers use only white and its cloud shade, so a runtime tint reads as the tint color.
const LAYER_COLORS = [colorIndex('white'), colorIndex('cloud')];

function countColor(canvas, index) {
  return canvas.pixels.filter((pixel) => pixel === index).length;
}

function filled(canvas) {
  return canvas.pixels.filter((pixel) => pixel !== 0).length;
}

function differentPixels(first, second) {
  return first.pixels.filter((pixel, index) => pixel !== second.pixels[index]).length;
}

function topRow(canvas) {
  const first = canvas.pixels.findIndex((pixel) => pixel !== 0);
  return first < 0 ? frameHeight : Math.floor(first / canvas.width);
}

function rowFilled(canvas, row) {
  return canvas.pixels.subarray(row * canvas.width, (row + 1) * canvas.width).some((p) => p !== 0);
}

function hairIds() {
  return PERSON_MODELS.flatMap((model) =>
    HAIR_STYLES[model].map((style) => `people/hair-${model}-${style}`),
  );
}

function shirtIds() {
  return PERSON_MODELS.flatMap((model) =>
    SHIRT_STYLES.map((style) => `people/shirt-${model}-${style}`),
  );
}

describe('people group', () => {
  it('covers every person type, model, pose and style from the brief', () => {
    expect(PERSON_TYPES).toEqual([
      'worker',
      'resident',
      'guest',
      'customer',
      'maid',
      'security',
      'vip',
      'bride',
      'wedding-guest',
      'groom',
      'builder',
      'staff',
      'staffbag',
    ]);
    expect(PERSON_MODELS).toEqual(['man', 'woman']);
    expect(PERSON_POSES).toEqual(POSE_IDS);
    expect(HAIR_STYLES).toEqual({ man: ['short', 'curly', 'bald'], woman: ['bob', 'long', 'bun'] });
    expect(SHIRT_STYLES).toEqual(['tee', 'jacket', 'sweater']);
    expect(PERSON_LOWERS).toEqual(['trousers', 'skirt', 'gown', 'shorts']);
  });

  it('draws every hair, shirt, pants and skin subject in every pose', () => {
    const subjects = [
      ...hairIds(),
      ...shirtIds(),
      ...PERSON_LOWERS.map((lower) => `people/pants-${lower}`),
      ...PERSON_MODELS.map((model) => `people/skin-${model}`),
    ];
    for (const subject of subjects) {
      for (const pose of POSE_IDS) {
        expect(byId[`${subject}/${pose}`], `${subject} ${pose}`).toBeDefined();
      }
    }
  });

  it('draws the fixed layer of each type for the models that can wear it', () => {
    for (const type of PERSON_TYPES) {
      for (const model of PERSON_MODELS) {
        const allowed = modelsOfType(type).includes(model);
        for (const pose of POSE_IDS) {
          const id = `people/fixed-${type}-${model}/${pose}`;
          expect(byId[id] !== undefined, id).toBe(allowed);
        }
      }
    }
    expect(modelsOfType('maid')).toEqual(['woman']);
    expect(modelsOfType('bride')).toEqual(['woman']);
    expect(modelsOfType('groom')).toEqual(['man']);
  });

  it('draws nothing else', () => {
    const fixed = PERSON_TYPES.reduce((sum, type) => sum + modelsOfType(type).length, 0);
    const layers =
      hairIds().length + shirtIds().length + PERSON_LOWERS.length + PERSON_MODELS.length;
    expect(sprites).toHaveLength((layers + fixed) * POSE_IDS.length);
  });

  it('uses the 12 by 24 person frame and paints every layer', () => {
    expect([frameWidth, frameHeight]).toEqual([12, 24]);
    for (const { id, canvas } of sprites) {
      expect([canvas.width, canvas.height], id).toEqual([frameWidth, frameHeight]);
      expect(filled(canvas), id).toBeGreaterThan(0);
    }
  });

  it('draws recolorable layers with white and cloud only', () => {
    for (const { id, canvas } of sprites.filter(({ id }) => !id.startsWith('people/fixed-'))) {
      for (const pixel of canvas.pixels) {
        if (pixel !== 0) {
          expect(LAYER_COLORS, id).toContain(pixel);
        }
      }
    }
  });

  it('keeps skin and every hair style of the model in separate regions', () => {
    for (const model of PERSON_MODELS) {
      for (const style of HAIR_STYLES[model]) {
        for (const pose of POSE_IDS) {
          const skin = byId[`people/skin-${model}/${pose}`];
          const hair = byId[`people/hair-${model}-${style}/${pose}`];
          const overlap = skin.pixels.filter(
            (pixel, index) => pixel !== 0 && hair.pixels[index] !== 0,
          );
          expect(overlap.length, `${model} ${style} ${pose}`).toBe(0);
        }
      }
    }
  });

  it('puts the top of the head on row 1 or 2, one row lower in the second idle frame', () => {
    for (const model of PERSON_MODELS) {
      for (const style of HAIR_STYLES[model]) {
        for (const pose of POSE_IDS) {
          const skin = byId[`people/skin-${model}/${pose}`];
          const hair = byId[`people/hair-${model}-${style}/${pose}`];
          const top = Math.min(topRow(skin), topRow(hair));
          const dip = pose === 'idle_02' ? 1 : 0;
          expect([1 + dip, 2 + dip], `${model} ${style} ${pose}`).toContain(top);
        }
      }
    }
  });

  it('puts the feet on rows 22 and 23 and keeps the shoes in the fixed layer', () => {
    for (const pose of POSE_IDS) {
      const fixed = byId[`people/fixed-resident-man/${pose}`];
      expect(rowFilled(fixed, 22), pose).toBe(true);
      expect(rowFilled(fixed, 23), pose).toBe(true);
      for (const lower of PERSON_LOWERS) {
        const pants = byId[`people/pants-${lower}/${pose}`];
        expect(rowFilled(pants, 22) || rowFilled(pants, 23), `${lower} ${pose}`).toBe(false);
      }
    }
  });

  it('covers the bare legs with trousers and the bare arms with long sleeves', () => {
    for (const model of PERSON_MODELS) {
      for (const pose of POSE_IDS) {
        const skin = byId[`people/skin-${model}/${pose}`];
        const trousers = byId[`people/pants-trousers/${pose}`];
        for (let y = 17; y < frameHeight; y++) {
          for (let x = 0; x < frameWidth; x++) {
            if (skin.get(x, y) !== 0) {
              expect(trousers.get(x, y), `${model} ${pose} leg ${x},${y}`).not.toBe(0);
            }
          }
        }
        for (const style of ['jacket', 'sweater']) {
          const shirt = byId[`people/shirt-${model}-${style}/${pose}`];
          // Rows 11 to 15 hold only arm skin, in front or in profile.
          for (let y = 11; y < 16; y++) {
            for (let x = 0; x < frameWidth; x++) {
              if (skin.get(x, y) !== 0) {
                expect(shirt.get(x, y), `${model} ${style} ${pose} arm ${x},${y}`).not.toBe(0);
              }
            }
          }
        }
      }
    }
  });

  it('shows bare legs under a skirt and shorts', () => {
    for (const model of PERSON_MODELS) {
      const skin = byId[`people/skin-${model}/stand`];
      for (const lower of ['skirt', 'shorts']) {
        const pants = byId[`people/pants-${lower}/stand`];
        const bare = skin.pixels.filter(
          (pixel, index) => pixel !== 0 && pants.pixels[index] === 0 && index >= 17 * frameWidth,
        );
        expect(bare.length, `${model} ${lower}`).toBeGreaterThanOrEqual(4);
      }
    }
  });

  it('gives each hair style of a model its own shape', () => {
    for (const model of PERSON_MODELS) {
      const [first, ...rest] = HAIR_STYLES[model].map(
        (style) => byId[`people/hair-${model}-${style}/stand`],
      );
      for (const other of rest) {
        expect(differentPixels(first, other)).toBeGreaterThan(3);
      }
    }
    expect(filled(byId['people/hair-woman-long/stand'])).toBeGreaterThan(
      filled(byId['people/hair-woman-bob/stand']),
    );
    expect(filled(byId['people/hair-man-bald/stand'])).toBeLessThan(
      filled(byId['people/hair-man-short/stand']),
    );
  });

  it('draws soft brown dot eyes and cheek dots, two in front and one in profile', () => {
    const eye = colorIndex('eye');
    const cheek = colorIndex('cheek');
    for (const model of PERSON_MODELS) {
      for (const pose of POSE_IDS) {
        const fixed = byId[`people/fixed-resident-${model}/${pose}`];
        const count = pose.startsWith('walk') ? 1 : 2;
        expect(countColor(fixed, eye), `${model} ${pose}`).toBe(count);
        expect(countColor(fixed, cheek), `${model} ${pose}`).toBe(count);
      }
    }
  });

  it('draws the walk frames in profile and the stand and idle frames from the front', () => {
    for (const model of PERSON_MODELS) {
      const front = byId[`people/skin-${model}/stand`];
      for (const pose of ['walk_01', 'walk_02']) {
        const side = byId[`people/skin-${model}/${pose}`];
        // The front arms are columns 2 and 9; the profile arm is never on column 9.
        expect(front.get(9, 12), `${model} front arm`).not.toBe(0);
        expect(side.get(9, 12), `${model} ${pose} arm`).toBe(0);
        // The profile face reaches past column 8 with the nose, or past column 7 for the woman.
        const faceRows = [4, 5, 6, 7];
        const reach = Math.max(
          ...faceRows.flatMap((y) => [...Array(frameWidth).keys()].filter((x) => side.get(x, y) !== 0)),
        );
        expect(reach, `${model} ${pose} nose`).toBeGreaterThanOrEqual(8);
      }
    }
  });

  it('makes the two walk frames differ', () => {
    expect(
      differentPixels(byId['people/pants-trousers/walk_01'], byId['people/pants-trousers/walk_02']),
    ).toBeGreaterThan(3);
    expect(
      differentPixels(
        byId['people/fixed-resident-man/walk_01'],
        byId['people/fixed-resident-man/walk_02'],
      ),
    ).toBeGreaterThan(0);
  });

  it('lowers the head by one pixel in the second idle frame', () => {
    expect(
      differentPixels(byId['people/skin-man/idle_01'], byId['people/skin-man/idle_02']),
    ).toBeGreaterThan(0);
    expect(differentPixels(byId['people/skin-man/idle_01'], byId['people/skin-man/stand'])).toBe(0);
  });

  it('gives the bag carrier a black bag the plain crew does not have', () => {
    const ink = colorIndex('ink');
    for (const model of PERSON_MODELS) {
      for (const pose of ['walk_01', 'walk_02', 'stand']) {
        const plain = byId[`people/fixed-staff-${model}/${pose}`];
        const carrier = byId[`people/fixed-staffbag-${model}/${pose}`];
        expect(
          countColor(carrier, ink) - countColor(plain, ink),
          `${model} ${pose}`,
        ).toBeGreaterThanOrEqual(4);
      }
    }
  });

  it('keeps stress colors out of every people sprite', () => {
    const stress = [colorIndex('stress-pink'), colorIndex('stress-red')];
    for (const { id, canvas } of sprites) {
      for (const color of stress) {
        expect(countColor(canvas, color), id).toBe(0);
      }
    }
  });

  it('stacks a styled person from chosen hair, shirt and lower styles', () => {
    const colors = {
      pants: ['navy', 'navy-light'],
      shirt: ['mustard-light', 'mustard'],
      skin: ['skin-light', 'skin-mid'],
      hair: ['wood-dark', 'wood'],
    };
    const bob = drawStyledPerson('resident', 'woman', 'stand', colors, {
      hair: 'bob',
      shirt: 'tee',
      lower: 'skirt',
    });
    const bun = drawStyledPerson('resident', 'woman', 'stand', colors, {
      hair: 'bun',
      shirt: 'sweater',
      lower: 'trousers',
    });
    expect(differentPixels(bob, bun)).toBeGreaterThan(10);
  });

  it('draws the bride and groom with every layer stacked', () => {
    for (const type of ['bride', 'groom']) {
      for (const pose of ['walk_01', 'walk_02', 'stand']) {
        const person = drawCalmPerson(type, pose);
        expect([person.width, person.height]).toEqual([frameWidth, frameHeight]);
        expect(filled(person), `${type} ${pose}`).toBeGreaterThan(70);
        expect(rowFilled(person, frameHeight - 1), `${type} ${pose}`).toBe(true);
      }
    }
  });
});
