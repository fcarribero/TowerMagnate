import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';

// People on the 12 by 24 frame in the flat style: round shapes, two tones per material, light from
// the upper left, no outline. The head takes rows 1 to 8, the neck row 9, the torso rows 10 to 16,
// the legs rows 17 to 21 and the shoes rows 22 and 23.
//
// Two views. stand, idle_01 and idle_02 face the front: the body is 8 pixels wide, columns 2 to 9,
// and the arms are columns 2 and 9. walk_01 and walk_02 are in profile facing right (the client
// mirrors them for a person walking left): the torso is columns 4 to 7, one arm swings beside it
// and the legs stride. There is no front walk and no profile idle.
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

// Whether a pose is drawn in profile.
function isSide(pose) {
  return pose.startsWith('walk');
}

// The near arm in profile, shoulder to hand, as [x, y]. In walk_01 the legs are apart and the arm
// swings back; in walk_02 the legs pass and the arm hangs. The last point is the hand.
const SIDE_ARMS = {
  walk_01: [[5, 11], [5, 12], [4, 13], [4, 14], [3, 15], [3, 16]],
  walk_02: [[5, 11], [5, 12], [5, 13], [5, 14], [5, 15], [5, 16]],
};
// Points of the arm a sleeve covers: two for a tee, all but the hand for long sleeves.
const SHORT_SLEEVE = 2;
const LONG_SLEEVE = 5;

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
// The profile head, facing right: the ear is the shade dot, the nose the pixel past the face. The
// back of the head is left to the hair, so skin and hair never share a pixel.
const SIDE_FACES = {
  man: {
    top: 2,
    rows: [
      '....wwww....',
      '....wwwww...',
      '....wwwww...',
      '....wcwww...',
      '....wwwwww..',
      '....wwwww...',
      '.....www....',
    ],
  },
  woman: {
    top: 4,
    rows: ['......ww....', '.....www....', '.....wwww...', '.....www....', '......w.....'],
  },
};

// Profile hair from row 1, by model and style, around the profile face.
const SIDE_HAIR = {
  man: {
    short: ['...wwwwc....', '..ww........', '..ww........', '..wc........', '...c........'],
    curly: ['..wcwcwc....', '.wcw........', '.wcw........', '.cwc........', '..c.........'],
    bald: ['............', '............', '............', '...w........', '...c........'],
  },
  woman: {
    bob: [
      '....wwww....',
      '...wwwwwc...',
      '..wwwwwwwc..',
      '..wwwc......',
      '..wwc.......',
      '..wwc.......',
      '..wwc.......',
      '..wc........',
    ],
    long: [
      '....wwww....',
      '...wwwwwc...',
      '..wwwwwwwc..',
      '..wwwc......',
      '..wwc.......',
      '..wwc.......',
      '..wwc.......',
      '..wwc.......',
      '..wwc.......',
      '..wc........',
      '..wc........',
      '..c.........',
    ],
    // The bun sits at the back of the head.
    bun: [
      '..wcwwwc....',
      '..cwwwwwc...',
      '...wwwwwwc..',
      '...wwc......',
      '...wc.......',
      '....c.......',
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

// One row of a shirt in profile, before the sleeve goes on.
const SIDE_SHIRT_ROWS = {
  tee(model, row, y) {
    if (model === 'woman' && y === 12) return '....wwwcc...';
    if (model === 'woman' && (y === 14 || y === 15)) return '....wwc.....';
    return '....wwwc....';
  },
  jacket(model, row, y) {
    if (row === 0) return '....wwcc....';
    if (y > HAND_ROW) return model === 'man' ? '...wwwwc....' : '';
    if (model === 'woman' && y === 12) return '...wwwwcc...';
    if (model === 'woman' && (y === 14 || y === 15)) return '...wwwc.....';
    return '...wwwwc....';
  },
  sweater(model, row, y) {
    if (row === 0) return '....wccc....';
    if (y === HAND_ROW) return '....cccc....';
    if (model === 'woman' && y === 12) return '....wwwcc...';
    return '....wwwc....';
  },
};
const SIDE_SLEEVES = { tee: SHORT_SLEEVE, jacket: LONG_SLEEVE, sweater: LONG_SLEEVE };

// The legs, the trousers or skirt over them and the shoes, by pose. Legs and lower bodies start on
// row 17, shoes on row 21. In walk_01 the legs are apart; in walk_02 the right foot is lifted.
const LEGS = {
  stand: Array(5).fill('....w..c....'),
  // Profile: the near leg in the base color, the far leg in the shade.
  walk_01: ['....ccww....', '....ccww....', '...cc..ww...', '...cc..ww...', '..cc....ww..'],
  walk_02: ['....ccww....', '....ccww....', '....ccww....', '...cc.ww....', '..cc..ww....'],
};

const SHOES = {
  stand: ['............', '...kk..kk...', '..kkk..kkk..'],
  // Profile shoes point right; in walk_02 the far foot is lifted behind.
  walk_01: ['............', '..kk....kk..', '..kkk...kkk.'],
  walk_02: ['............', '.kk...kk....', '......kkk...'],
};

const HIPS = ['...wwwccc...', '...wwwccc...'];
// Profile hips reach one pixel behind the torso.
const SIDE_HIPS = ['...wwwwc....', '...wwwwc....'];
const LOWER_BODIES = {
  trousers: {
    stand: [...HIPS, '...ww..cc...', '...ww..cc...', '...ww..cc...'],
    walk_01: [...SIDE_HIPS, '...cc..ww...', '...cc..ww...', '..cc....ww..'],
    walk_02: [...SIDE_HIPS, '....ccww....', '...cc.ww....', '..cc..ww....'],
  },
  skirt: {
    stand: [...HIPS, '..wwwwcccc..'],
    walk_01: [...SIDE_HIPS, '..wwwwwwc...'],
    walk_02: [...SIDE_HIPS, '...wwwwwc...'],
  },
  // A long trapeze dress down to the shoes, with a shaded hem.
  gown: {
    stand: [...HIPS, '..wwwwcccc..', '..wwwwcccc..', '.cccccccccc.'],
    walk_01: [...SIDE_HIPS, '...wwwwwc...', '..wwwwwwcc..', '.cccccccccc.'],
    walk_02: [...SIDE_HIPS, '...wwwwc....', '..wwwwwwc...', '..cccccccc..'],
  },
  shorts: {
    stand: [...HIPS, '...ww..cc...'],
    walk_01: [...SIDE_HIPS, '...cc..ww...'],
    walk_02: [...SIDE_HIPS, '....ccww....'],
  },
};
const LOWERS = Object.keys(LOWER_BODIES);

function drawHair(model, style, pose, { headTop }) {
  const layer = new PixelCanvas(frameWidth, frameHeight);
  layer.drawMap(0, headTop, (isSide(pose) ? SIDE_HAIR : HAIR)[model][style], LAYER_LEGEND);
  return layer;
}

// The face, neck, arms, hands and legs. Clothes and hair cover what they cover.
function drawSkin(model, pose, { torsoTop, dip }) {
  const layer = new PixelCanvas(frameWidth, frameHeight);
  const face = (isSide(pose) ? SIDE_FACES : FACES)[model];
  layer.drawMap(0, face.top + dip, face.rows, LAYER_LEGEND);
  layer.fillRect(5, torsoTop - 1, 2, 2, SHADE);
  if (isSide(pose)) {
    for (const [x, y] of SIDE_ARMS[pose]) layer.set(x, y, BASE);
  } else {
    const armRows = HAND_ROW - torsoTop;
    layer.vline(2, torsoTop + 1, armRows, BASE);
    layer.vline(9, torsoTop + 1, armRows, SHADE);
  }
  layer.drawMap(0, LEGS_TOP, LEGS[lowerPose(pose)], LAYER_LEGEND);
  return layer;
}

// In profile the sleeve is drawn in the shade over the arm, and the shirt is cut away where the
// bare forearm and the hand lie over the torso, so the skin below shows.
function drawShirt(model, style, pose, { torsoTop }) {
  const layer = new PixelCanvas(frameWidth, frameHeight);
  const rows = isSide(pose) ? SIDE_SHIRT_ROWS : SHIRT_ROWS;
  for (let y = torsoTop; y <= LEGS_TOP; y++) {
    layer.drawMap(0, y, [rows[style](model, y - torsoTop, y)], LAYER_LEGEND);
  }
  if (isSide(pose)) {
    SIDE_ARMS[pose].forEach(([x, y], index) => {
      layer.set(x, y, index < SIDE_SLEEVES[style] ? SHADE : 0);
    });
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

// Where a prop held in the hand goes in profile: PROPS are drawn for the front hand at column 10,
// row 16, and moved to the profile hand. The bouquet is held in front of the chest instead.
const FRONT_HAND = [10, 16];
const SIDE_PROP_SHIFT = { bouquet: () => [-1, 0] };

function sidePropShift(prop, pose) {
  if (SIDE_PROP_SHIFT[prop]) return SIDE_PROP_SHIFT[prop](pose);
  const [x, y] = SIDE_ARMS[pose].at(-1);
  return [x - FRONT_HAND[0], y - FRONT_HAND[1]];
}

// Uniform parts and accessories in profile, facing right, at the same rows as the front ones.
const SIDE_DETAILS = {
  collarAndTie(person, { torsoTop }, accent) {
    person.set(6, torsoTop, 'white');
    person.set(7, torsoTop, accent);
    person.vline(7, torsoTop + 1, 3, accent);
  },
  shirtFront(person, { torsoTop }, accent) {
    person.vline(7, torsoTop, 3, accent);
  },
  apron(person, { torsoTop }, accent) {
    person.set(6, torsoTop + 1, accent);
    person.fillRect(6, torsoTop + 2, 2, LEGS_TOP - torsoTop - 1, accent);
  },
  maidCap(person, { headTop }) {
    person.hline(3, headTop, 4, 'white');
    person.hline(4, headTop - 1, 2, 'white');
    person.set(6, headTop, 'cloud');
  },
  guardCap(person, { headTop }) {
    person.hline(3, headTop - 1, 4, 'navy');
    person.hline(3, headTop, 5, 'navy');
    person.set(3, headTop - 1, 'navy-light');
    person.hline(4, headTop + 1, 6, 'navy-light');
    person.set(7, headTop, 'lamp');
  },
  hardHat(person, { headTop }) {
    person.hline(3, headTop - 1, 4, 'lamp');
    person.hline(3, headTop, 6, 'lamp');
    person.set(3, headTop - 1, 'lamp-glow');
    person.hline(2, headTop + 1, 9, 'mustard');
  },
  vestStripe(person, { torsoTop }) {
    person.hline(4, torsoTop + 3, 4, 'lamp');
    person.hline(4, torsoTop + 5, 4, 'lamp');
  },
  badgeAndBelt(person, { torsoTop }) {
    person.set(6, torsoTop + 2, 'lamp');
    person.hline(4, HAND_ROW, 4, 'charcoal');
  },
  sunglasses(person, { headTop }) {
    const y = headTop + EYE_ROW - HEAD_TOP;
    person.hline(5, y, 4, 'charcoal');
    person.set(7, y, 'ink');
  },
  lapelPin(person, { torsoTop }) {
    person.set(6, torsoTop + 2, 'lamp');
  },
  // The veil hangs down the back.
  veil(person, { headTop }) {
    person.hline(4, headTop - 1, 3, 'white');
    person.hline(2, headTop, 5, 'white');
    person.vline(1, headTop + 1, 10, 'cloud');
    person.vline(2, headTop + 1, 3, 'white');
  },
  boutonniere(person, { torsoTop }) {
    person.set(6, torsoTop + 2, 'white');
  },
  serviceCap(person, { headTop }) {
    person.hline(3, headTop - 1, 4, 'cloth-red');
    person.hline(3, headTop, 5, 'cloth-red');
    person.set(3, headTop - 1, 'cloth-red-light');
    person.hline(4, headTop + 1, 6, 'cloth-red-dark');
  },
};

// The eye and cheek in profile, one of each.
const SIDE_EYES = { man: { eye: [7, 5], cheek: [7, 7] }, woman: { eye: [7, 5], cheek: [6, 7] } };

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
  const side = isSide(pose);
  // Two dot eyes in soft brown and two cheek dots, inside the face every hair style leaves open.
  // In profile there is one of each.
  if (side) {
    const { eye, cheek } = SIDE_EYES[model];
    layer.set(eye[0], eye[1] + parts.dip, 'eye');
    layer.set(cheek[0], cheek[1] + parts.dip, 'cheek');
  } else {
    for (const x of EYE_COLUMNS) {
      layer.set(x, EYE_ROW + parts.dip, 'eye');
      layer.set(x, CHEEK_ROW + parts.dip, 'cheek');
    }
  }
  const details = type.modelDetails?.[model] ?? type.details ?? [];
  for (const detail of details) {
    (side ? SIDE_DETAILS : DETAILS)[detail](layer, parts, type.accent ?? 'ink');
  }
  if (type.prop) {
    if (side) {
      const prop = new PixelCanvas(frameWidth, frameHeight);
      PROPS[type.prop](prop, parts);
      const [dx, dy] = sidePropShift(type.prop, pose);
      layer.stamp(prop, dx, dy);
    } else {
      PROPS[type.prop](layer, parts);
    }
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
    shirt: drawShirt(model, styles.shirt ?? type.shirt ?? 'tee', pose, parts),
    hair: drawHair(model, styles.hair ?? HAIR_STYLE_NAMES[model][0], pose, parts),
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
          canvas: drawShirt(model, style, pose, parts),
        })),
        { id: `people/skin-${model}/${pose}`, canvas: drawSkin(model, pose, parts) },
        ...HAIR_STYLE_NAMES[model].map((style) => ({
          id: `people/hair-${model}-${style}/${pose}`,
          canvas: drawHair(model, style, pose, parts),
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
