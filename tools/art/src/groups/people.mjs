import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';

// People on the 12 by 24 frame in the flat style: round shapes, two tones per material, light from
// the upper left, no outline, facing the front. The head takes rows 1 to 8, the neck row 9, the
// torso rows 10 to 16, the legs rows 17 to 21 and the shoes rows 22 and 23. The body is 8 pixels
// wide, columns 2 to 9; the arms are columns 2 and 9.
const { frameWidth, frameHeight } = metrics.person;
const HEAD_TOP = 1;
const TORSO_TOP = 10;
const HAND_ROW = 16;
const LEGS_TOP = 17;
const SHOES_TOP = 21;
const EYE_ROW = 5;
const CHEEK_ROW = 7;
const EYE_COLUMNS = [4, 7];

// There is one body per model. The client stretches it for height and build.
const MODELS = ['man', 'woman'];

// idle_01 and idle_02 loop while a person stands: the second frame lowers the head and shoulders by
// one pixel, a slow breath.
const POSES = ['walk_01', 'walk_02', 'stand', 'idle_01', 'idle_02'];

// Recolorable layers are drawn in white with cloud as the one shade, so the client multiplies each
// layer by a runtime color. The client stacks them in this order: skin, pants, shirt, hair, then the
// fixed layer. Skin is at the bottom so the clothes cover the arms and legs; bare arms and legs show
// where the clothes leave them. Shoes, eyes, cheeks, uniform parts and props are drawn in their own
// colors in the fixed layer.
const BASE = 'white';
const SHADE = 'cloud';
const LAYER_LEGEND = { w: BASE, c: SHADE };

function layout(dip = 0) {
  return { headTop: HEAD_TOP + dip, torsoTop: TORSO_TOP + dip, dip };
}

function partsOf(pose) {
  return layout(pose === 'idle_02' ? 1 : 0);
}

function lowerPose(pose) {
  return pose.startsWith('idle') ? 'stand' : pose;
}

// Faces from row 2 (man) or row 4 (woman). The man's face is six pixels wide with the shade on its
// right edge; every man hair style sits around it. The woman's face is four pixels wide; every
// woman hair style covers the forehead and the columns beside the face.
const FACES = {
  man: {
    top: 2,
    rows: [
      '....wwww....',
      '...wwwwwc...',
      '...wwwwwc...',
      '...wwwwwc...',
      '...wwwwwc...',
      '...wwwwwc...',
      '....wwww....',
    ],
  },
  woman: {
    top: 4,
    rows: ['....wwww....', '....wwww....', '....wwww....', '....wwww....', '.....ww.....'],
  },
};

// Hair from row 1, by model and style.
const HAIR = {
  man: {
    short: ['...wwwwwc...', '..ww....cc..', '..w......c..', '..w......c..'],
    curly: ['..wcwcwcwc..', '.wwc....cwc.', '.wc......cw.', '..w......c..', '..c......c..'],
    // Only the hair over the ears is left.
    bald: ['............', '............', '............', '..w......c..', '..w......c..'],
  },
  woman: {
    bob: [
      '....wwww....',
      '...wwwwwc...',
      '..wwwwwwcc..',
      '..ww....cc..',
      '..ww....cc..',
      '..ww....cc..',
      '..ww....cc..',
      '..wc....cc..',
    ],
    long: [
      '....wwww....',
      '...wwwwwc...',
      '..wwwwwwcc..',
      '..ww....cc..',
      '..ww....cc..',
      '..ww....cc..',
      '..ww....cc..',
      '..ww....cc..',
      '..ww....cc..',
      '..wc....cc..',
      '...w....c...',
      '...c....c...',
    ],
    // Hair pulled back into a small bun on top, tight to the face.
    bun: [
      '.....wc.....',
      '...wwwwwc...',
      '...cccccc...',
      '...w....c...',
      '...w....c...',
      '...w....c...',
    ],
  },
};
const HAIR_STYLE_NAMES = {
  man: Object.keys(HAIR.man),
  woman: Object.keys(HAIR.woman),
};

const SHIRT_STYLE_NAMES = ['tee', 'jacket', 'sweater'];

// One row of a shirt. `row` counts from the shoulders, `y` is the frame row.
const SHIRT_ROWS = {
  tee(model, row, y) {
    if (row === 0) return '...ww..wc...';
    if (row <= 2) return '..wwwwwwcc..';
    if (model === 'woman' && (y === 14 || y === 15)) return '....wwwc....';
    return '...wwwwwc...';
  },
  jacket(model, row, y) {
    if (row === 0) return '...wwccwc...';
    if (row === 1) return '..wwwccwcc..';
    if (y === HAND_ROW) return '...wwwwwc...';
    if (y > HAND_ROW) return model === 'man' ? '...wwwwwc...' : '';
    if (model === 'woman' && (y === 14 || y === 15)) return '..w.wwwc.c..';
    return '..wwwwwwcc..';
  },
  sweater(model, row, y) {
    if (row === 0) return '...wccccc...';
    if (y === HAND_ROW) return '...cccccc...';
    return '..wwwwwwcc..';
  },
};

// The legs, the trousers or skirt over them and the shoes, by pose. Legs and lower bodies start on
// row 17, shoes on row 21. In walk_01 the legs are apart; in walk_02 the right foot is lifted.
const LEGS = {
  stand: Array(5).fill('....w..c....'),
  walk_01: ['....w..c....', '....w..c....', '...w....c...', '...w....c...', '...w....c...'],
  walk_02: ['....w..c....', '....w..c....', '....w..c....', '....w..c....', '....w.......'],
};

const SHOES = {
  stand: ['............', '...kk..kk...', '..kkk..kkk..'],
  walk_01: ['............', '..kk....kk..', '.kkk....kkk.'],
  walk_02: ['.......kk...', '...kk..kkk..', '..kkk.......'],
};

const HIPS = ['...wwwccc...', '...wwwccc...'];
const LOWER_BODIES = {
  trousers: {
    stand: [...HIPS, '...ww..cc...', '...ww..cc...', '...ww..cc...'],
    walk_01: [...HIPS, '..ww....cc..', '..ww....cc..', '..ww....cc..'],
    walk_02: [...HIPS, '...ww..cc...', '...ww..cc...', '...ww.......'],
  },
  skirt: {
    stand: [...HIPS, '..wwwwcccc..'],
    walk_01: [...HIPS, '.wwwwwcccc..'],
    walk_02: [...HIPS, '..wwwwccccc.'],
  },
  // A long trapeze dress down to the shoes, with a shaded hem.
  gown: {
    stand: [...HIPS, '..wwwwcccc..', '..wwwwcccc..', '.cccccccccc.'],
    walk_01: [...HIPS, '..wwwwcccc..', '.wwwwwccccc.', '.cccccccccc.'],
    walk_02: [...HIPS, '..wwwwcccc..', '..wwwwccccc.', '..cccccccccc'],
  },
  shorts: {
    stand: [...HIPS, '...ww..cc...'],
    walk_01: [...HIPS, '..ww....cc..'],
    walk_02: [...HIPS, '...ww..cc...'],
  },
};
const LOWERS = Object.keys(LOWER_BODIES);

function drawHair(model, style, { headTop }) {
  const layer = new PixelCanvas(frameWidth, frameHeight);
  layer.drawMap(0, headTop, HAIR[model][style], LAYER_LEGEND);
  return layer;
}

// The face, neck, arms, hands and legs. Clothes and hair cover what they cover.
function drawSkin(model, pose, { torsoTop, dip }) {
  const layer = new PixelCanvas(frameWidth, frameHeight);
  const face = FACES[model];
  layer.drawMap(0, face.top + dip, face.rows, LAYER_LEGEND);
  layer.fillRect(5, torsoTop - 1, 2, 2, SHADE);
  const armRows = HAND_ROW - torsoTop;
  layer.vline(2, torsoTop + 1, armRows, BASE);
  layer.vline(9, torsoTop + 1, armRows, SHADE);
  layer.drawMap(0, LEGS_TOP, LEGS[lowerPose(pose)], LAYER_LEGEND);
  return layer;
}

function drawShirt(model, style, { torsoTop }) {
  const layer = new PixelCanvas(frameWidth, frameHeight);
  for (let y = torsoTop; y <= LEGS_TOP; y++) {
    layer.drawMap(0, y, [SHIRT_ROWS[style](model, y - torsoTop, y)], LAYER_LEGEND);
  }
  return layer;
}

function drawPants(lower, pose) {
  const layer = new PixelCanvas(frameWidth, frameHeight);
  layer.drawMap(0, LEGS_TOP, LOWER_BODIES[lower][lowerPose(pose)], LAYER_LEGEND);
  return layer;
}

// Small things carried in the right hand, beside the body.
const PROPS = {
  briefcase(person) {
    person.hline(10, 17, 1, 'wood-dark');
    person.fillRoundRect(9, 18, 3, 3, 0.5, 'wood');
    person.hline(9, 18, 3, 'wood-light');
    person.hline(9, 20, 3, 'wood-dark');
  },
  suitcase(person) {
    person.vline(10, 16, 2, 'gray');
    person.fillRect(9, 18, 3, 4, 'silver');
    person.vline(11, 18, 4, 'gray');
    person.hline(9, 21, 3, 'gray-dark');
  },
  shoppingBag(person) {
    person.set(10, 16, 'wood');
    person.fillRect(9, 17, 3, 3, 'wood-light');
    person.vline(11, 17, 3, 'wood');
  },
  bouquet(person) {
    person.set(9, 14, 'white');
    person.set(10, 14, 'cheek');
    person.set(10, 13, 'lamp-glow');
    person.set(11, 14, 'white');
    person.set(10, 15, 'leaf');
    person.set(10, 16, 'leaf-dark');
  },
  // A black garbage bag hanging from the hand: tied neck, round body with a gray shine so it
  // still reads against dark interiors.
  trashBag(person) {
    person.set(10, 16, 'slate');
    person.fillRoundRect(9, 17, 3, 4, 1, 'ink');
    person.set(9, 18, 'slate');
    person.set(11, 20, 'charcoal');
  },
};

// Uniform parts and accessories over the body. `accent` is the type's own color for them.
const DETAILS = {
  collarAndTie(person, { torsoTop }, accent) {
    person.set(4, torsoTop, 'white');
    person.set(7, torsoTop, 'white');
    person.hline(5, torsoTop, 2, accent);
    person.fillRect(5, torsoTop + 1, 2, 3, accent);
  },
  shirtFront(person, { torsoTop }, accent) {
    person.fillRect(5, torsoTop, 2, 3, accent);
  },
  apron(person, { torsoTop }, accent) {
    person.set(4, torsoTop + 1, accent);
    person.set(7, torsoTop + 1, accent);
    person.fillRect(4, torsoTop + 2, 4, LEGS_TOP - torsoTop - 1, accent);
  },
  maidCap(person, { headTop }) {
    person.hline(4, headTop, 4, 'white');
    person.hline(5, headTop - 1, 2, 'white');
    person.set(7, headTop, 'cloud');
  },
  guardCap(person, { headTop }) {
    person.hline(4, headTop - 1, 4, 'navy');
    person.hline(3, headTop, 6, 'navy');
    person.set(4, headTop - 1, 'navy-light');
    person.hline(2, headTop + 1, 8, 'navy-light');
    person.set(5, headTop, 'lamp');
  },
  hardHat(person, { headTop }) {
    person.hline(4, headTop - 1, 4, 'lamp');
    person.hline(3, headTop, 6, 'lamp');
    person.set(4, headTop - 1, 'lamp-glow');
    person.hline(2, headTop + 1, 8, 'mustard');
  },
  vestStripe(person, { torsoTop }) {
    person.hline(3, torsoTop + 3, 6, 'lamp');
    person.hline(3, torsoTop + 5, 6, 'lamp');
  },
  badgeAndBelt(person, { torsoTop }) {
    person.set(4, torsoTop + 2, 'lamp');
    person.hline(3, HAND_ROW, 6, 'charcoal');
  },
  sunglasses(person, { headTop }) {
    person.hline(3, headTop + EYE_ROW - HEAD_TOP, 6, 'charcoal');
    person.set(4, headTop + EYE_ROW - HEAD_TOP, 'ink');
    person.set(7, headTop + EYE_ROW - HEAD_TOP, 'ink');
  },
  lapelPin(person, { torsoTop }) {
    person.set(4, torsoTop + 2, 'lamp');
  },
  veil(person, { headTop }) {
    person.hline(4, headTop - 1, 4, 'white');
    person.hline(3, headTop, 6, 'white');
    person.vline(1, headTop + 2, 9, 'cloud');
    person.vline(10, headTop + 2, 9, 'cloud');
  },
  boutonniere(person, { torsoTop }) {
    person.set(4, torsoTop + 2, 'white');
  },
  serviceCap(person, { headTop }) {
    person.hline(4, headTop - 1, 4, 'cloth-red');
    person.hline(3, headTop, 6, 'cloth-red');
    person.set(4, headTop - 1, 'cloth-red-light');
    person.hline(3, headTop + 1, 6, 'cloth-red-dark');
  },
};

// Types with a uniform or props. The client picks the clothes colors: a free palette for civilians
// and fixed colors for uniforms. Only the parts that never change color are drawn here.
// `models` limits who can wear the type. `lower` and `shirt` are the styles a uniform always wears,
// `shoes` the shoe color.
const TYPES = {
  worker: { details: ['collarAndTie'], accent: 'navy' },
  resident: {},
  guest: { prop: 'suitcase' },
  customer: { prop: 'shoppingBag' },
  maid: {
    models: ['woman'],
    details: ['apron', 'maidCap'],
    accent: 'white',
    shirt: 'tee',
    lower: 'skirt',
    shoes: 'charcoal',
  },
  security: {
    details: ['badgeAndBelt', 'guardCap'],
    shirt: 'jacket',
    lower: 'trousers',
    shoes: 'charcoal',
  },
  vip: { details: ['shirtFront', 'sunglasses', 'lapelPin'], accent: 'white', shoes: 'charcoal' },
  bride: {
    models: ['woman'],
    lower: 'gown',
    shirt: 'tee',
    details: ['veil'],
    prop: 'bouquet',
    shoes: 'white',
  },
  'wedding-guest': {
    modelDetails: { man: ['shirtFront', 'lapelPin'], woman: ['boutonniere'] },
    accent: 'white',
  },
  groom: {
    models: ['man'],
    details: ['shirtFront', 'boutonniere'],
    accent: 'white',
    shirt: 'jacket',
    lower: 'trousers',
    shoes: 'charcoal',
  },
  builder: { details: ['hardHat', 'vestStripe'], shirt: 'tee', lower: 'trousers', shoes: 'wood' },
  staff: {
    details: ['apron', 'serviceCap'],
    accent: 'wood',
    shirt: 'tee',
    lower: 'trousers',
    shoes: 'charcoal',
  },
  // The same crew carrying a garbage bag out of the building.
  staffbag: {
    details: ['apron', 'serviceCap'],
    accent: 'wood',
    shirt: 'tee',
    lower: 'trousers',
    shoes: 'charcoal',
    prop: 'trashBag',
  },
};

// Round shoes for people out of uniform: brown for men, red for women.
const SHOES_OF_MODEL = { man: 'wood-dark', woman: 'cloth-red' };

export const PERSON_TYPES = Object.keys(TYPES);
export const PERSON_MODELS = MODELS;
export const PERSON_POSES = POSES;
export const PERSON_LOWERS = LOWERS;
export const HAIR_STYLES = HAIR_STYLE_NAMES;
export const SHIRT_STYLES = SHIRT_STYLE_NAMES;

function modelsOf(type) {
  return type.models ?? MODELS;
}

// The models that can wear a person type, by type name.
export function modelsOfType(typeName) {
  return modelsOf(TYPES[typeName]);
}

function lowerOf(type, model) {
  return type.lower ?? (model === 'man' ? 'trousers' : 'skirt');
}

function drawFixed(type, model, pose) {
  const parts = partsOf(pose);
  const layer = new PixelCanvas(frameWidth, frameHeight);
  layer.drawMap(0, SHOES_TOP, SHOES[lowerPose(pose)], {
    k: type.shoes ?? SHOES_OF_MODEL[model],
  });
  // Two dot eyes in soft brown and two cheek dots, inside the face every hair style leaves open.
  for (const x of EYE_COLUMNS) {
    layer.set(x, EYE_ROW + parts.dip, 'eye');
    layer.set(x, CHEEK_ROW + parts.dip, 'cheek');
  }
  const details = type.modelDetails?.[model] ?? type.details ?? [];
  for (const detail of details) {
    DETAILS[detail](layer, parts, type.accent ?? 'ink');
  }
  if (type.prop) {
    PROPS[type.prop](layer, parts);
  }
  return layer;
}

// A person with every layer in palette colors: `colors` has the base and shade palette ids of
// pants, shirt, skin and hair. `styles` picks the hair, shirt and lower styles; a uniform's own
// shirt and lower are the default. For sprites that combine people and for preview sheets.
export function drawStyledPerson(typeName, model, pose, colors, styles = {}) {
  const type = TYPES[typeName];
  const parts = partsOf(pose);
  const layers = {
    skin: drawSkin(model, pose, parts),
    pants: drawPants(styles.lower ?? lowerOf(type, model), pose),
    shirt: drawShirt(model, styles.shirt ?? type.shirt ?? 'tee', parts),
    hair: drawHair(model, styles.hair ?? HAIR_STYLE_NAMES[model][0], parts),
  };
  const person = new PixelCanvas(frameWidth, frameHeight);
  for (const name of Object.keys(layers)) {
    const [base, shade] = colors[name];
    person.stamp(layers[name].recolor({ [BASE]: base, [SHADE]: shade }), 0, 0);
  }
  person.stamp(drawFixed(type, model, pose), 0, 0);
  return person;
}

const CALM_LOOKS = {
  bride: {
    model: 'woman',
    styles: { hair: 'bun' },
    colors: {
      pants: ['white', 'cloud'],
      shirt: ['white', 'cloud'],
      skin: ['skin-light', 'skin-mid'],
      hair: ['wood-dark', 'wood-dark'],
    },
  },
  groom: {
    model: 'man',
    styles: { hair: 'short' },
    colors: {
      pants: ['navy', 'navy'],
      shirt: ['navy-light', 'navy'],
      skin: ['skin-mid', 'skin-dark'],
      hair: ['charcoal', 'charcoal'],
    },
  },
};

// The bride or groom in one pose, for sprites that combine people.
export function drawCalmPerson(typeName, pose) {
  const { model, colors, styles } = CALM_LOOKS[typeName];
  return drawStyledPerson(typeName, model, pose, colors, styles);
}

function bodySprites() {
  return POSES.flatMap((pose) => {
    const parts = partsOf(pose);
    return [
      ...LOWERS.map((lower) => ({
        id: `people/pants-${lower}/${pose}`,
        canvas: drawPants(lower, pose),
      })),
      ...MODELS.flatMap((model) => [
        ...SHIRT_STYLE_NAMES.map((style) => ({
          id: `people/shirt-${model}-${style}/${pose}`,
          canvas: drawShirt(model, style, parts),
        })),
        { id: `people/skin-${model}/${pose}`, canvas: drawSkin(model, pose, parts) },
        ...HAIR_STYLE_NAMES[model].map((style) => ({
          id: `people/hair-${model}-${style}/${pose}`,
          canvas: drawHair(model, style, parts),
        })),
      ]),
    ];
  });
}

function fixedSprites() {
  return Object.entries(TYPES).flatMap(([typeName, type]) =>
    modelsOf(type).flatMap((model) =>
      POSES.map((pose) => ({
        id: `people/fixed-${typeName}-${model}/${pose}`,
        canvas: drawFixed(type, model, pose),
      })),
    ),
  );
}

export const peopleGroup = {
  name: 'people',
  draw() {
    return [...bodySprites(), ...fixedSprites()];
  },
};
