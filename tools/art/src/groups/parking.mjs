import { PixelCanvas } from '../canvas.mjs';
import { parkingDisconnectedOverlay } from '../units/services.mjs';
import { propSprites } from './office.mjs';

// The vehicles a parking space can hold, seen from the front (the nose toward the camera),
// placed by the client on the bare space (units/parking-space/empty_day). Each one is a prop
// kind `car-00` to `car-99` with one look and three variants (`-v2`, `-v3`: other body, paint and lights); the space rolls one when someone takes it. The
// vehicles' own lights are off. Every sprite is VEHICLE_WIDTH by VEHICLE_HEIGHT with the
// vehicle centered at the bottom, so the client puts all of them at the same spot.
// The sizes here must match InteriorSpecs.ParkingSpace in
// apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

export const VEHICLE_COUNT = 100;
export const VEHICLE_WIDTH = 33;
export const VEHICLE_HEIGHT = 24;

/** Paint jobs: body, shade (edges) and light (the hood highlight). */
const PAINTS = [
  ['cloth-red', 'wood-dark', 'dusk'],
  ['cloth-blue', 'night', 'sky-deep'],
  ['sky-deep', 'cloth-blue', 'sky'],
  ['sky', 'sky-deep', 'sky-light'],
  ['white', 'cloud', 'white'],
  ['cloud', 'silver', 'white'],
  ['silver', 'gray', 'cloud'],
  ['gray', 'slate', 'silver'],
  ['slate', 'charcoal', 'gray'],
  ['charcoal', 'ink', 'slate'],
  ['leaf', 'leaf-dark', 'leaf'],
  ['leaf-dark', 'ink', 'leaf'],
  ['lamp', 'wood-light', 'lamp-glow'],
  ['dusk', 'wood', 'lamp'],
  ['wood', 'wood-dark', 'wood-light'],
  ['concrete-light', 'concrete', 'cloud'],
  ['night', 'night-deep', 'cloth-blue'],
  ['wood-dark', 'ink', 'wood'],
];

/**
 * Body shapes, rows from the top: roof, windshield, hood, face (lights and grille), bumper
 * and wheels. `cabinInset` narrows the cabin against the body. Widths are odd so the vehicle
 * is centered on the sprite.
 */
const CARS = {
  compact: { width: 21, roof: 2, glass: 5, hood: 2, face: 5, bumper: 2, wheels: 3, cabinInset: 2 },
  hatchback: { width: 21, roof: 2, glass: 6, hood: 2, face: 5, bumper: 2, wheels: 3, cabinInset: 2 },
  sedan: { width: 25, roof: 2, glass: 5, hood: 2, face: 5, bumper: 2, wheels: 3, cabinInset: 3 },
  coupe: { width: 25, roof: 2, glass: 3, hood: 2, face: 5, bumper: 2, wheels: 3, cabinInset: 5 },
  suv: { width: 27, roof: 2, glass: 6, hood: 2, face: 6, bumper: 2, wheels: 3, cabinInset: 2 },
  jeep: { width: 27, roof: 2, glass: 5, hood: 2, face: 6, bumper: 2, wheels: 4, cabinInset: 2 },
  pickup: { width: 27, roof: 2, glass: 5, hood: 2, face: 6, bumper: 3, wheels: 3, cabinInset: 3 },
  van: { width: 27, roof: 3, glass: 8, hood: 2, face: 5, bumper: 2, wheels: 3, cabinInset: 0 },
  truck: { width: 31, roof: 2, glass: 5, hood: 0, face: 6, bumper: 2, wheels: 3, cabinInset: 0, box: 6 },
  taxi: { width: 25, roof: 2, glass: 5, hood: 2, face: 5, bumper: 2, wheels: 3, cabinInset: 3, sign: true },
};
const TYPES = [...Object.keys(CARS), 'motorbike', 'scooter'];
const LIGHTS = ['round', 'rect', 'slim', 'twin'];
const GRILLES = ['bars', 'mesh', 'slot', 'split'];
const BUMPERS = ['charcoal', 'silver', 'body'];
const EXTRAS = ['none', 'none', 'rack', 'antenna'];

function seeded(seed) {
  let state = seed >>> 0;
  return () => {
    state = (state + 0x6d2b79f5) >>> 0;
    let t = state;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const pick = (random, list) => list[Math.floor(random() * list.length)];

/** The headlight on one side, unlit, `x` its outer column and `y` the top of the face. */
function headlight(canvas, x, y, style, side) {
  const left = side === 'left' ? x + 1 : x - 5;
  if (style === 'round') {
    canvas.fillEllipse(left, y + 1, 4, 4, 'cloud');
    canvas.fillEllipse(left, y + 1, 2, 2, 'white');
  } else if (style === 'rect') {
    canvas.fillRoundRect(left - 1, y + 1, 6, 3, 1, 'cloud');
    canvas.hline(left, y + 1, 4, 'white');
  } else if (style === 'slim') {
    canvas.fillRoundRect(left - 1, y + 1, 7, 2, 1, 'cloud');
    canvas.hline(left, y + 1, 3, 'white');
  } else {
    canvas.fillRect(left, y + 1, 2, 2, 'white');
    canvas.fillRect(left + 3, y + 1, 2, 2, 'cloud');
    canvas.hline(left, y + 3, 5, 'dusk');
  }
}

function grille(canvas, left, top, width, height, style) {
  canvas.fillRoundRect(left, top, width, height, 1, 'charcoal');
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      if (style === 'bars' && y % 2 === 1) canvas.set(left + x, top + y, 'slate');
      if (style === 'mesh' && (x + y) % 2 === 0) canvas.set(left + x, top + y, 'gray-dark');
      if (style === 'split' && (x === Math.floor(width / 2) || x === Math.floor(width / 2) - 1)) {
        canvas.set(left + x, top + y, 'silver');
      }
    }
  }
  if (style === 'slot') canvas.hline(left + 1, top + Math.floor(height / 2), width - 2, 'gray');
  canvas.hline(left + 1, top, width - 2, 'slate');
}

function drawCar(look) {
  const shape = CARS[look.type];
  const [body, shade, light] = look.paint;
  const canvas = new PixelCanvas(VEHICLE_WIDTH, VEHICLE_HEIGHT);
  const left = (VEHICLE_WIDTH - shape.width) / 2;
  const right = left + shape.width - 1;
  const mid = left + (shape.width - 1) / 2;
  let y = VEHICLE_HEIGHT - 1;

  // Wheels and the dark underbody between them.
  canvas.hline(left + 4, y - shape.wheels + 1, shape.width - 8, 'charcoal');
  for (const x of [left, right - 4]) {
    canvas.fillRoundRect(x, y - shape.wheels + 1, 5, shape.wheels, 1, 'ink');
    canvas.hline(x + 1, y - shape.wheels + 1, 2, 'slate');
  }
  y -= shape.wheels;
  // Bumper: a lighter top row over a darker one.
  const bumper = {
    charcoal: ['slate', 'charcoal'],
    silver: ['white', 'silver'],
    body: [body, shade],
  }[look.bumper];
  canvas.fillRoundRect(left, y - shape.bumper + 1, shape.width, shape.bumper, 1, bumper[1]);
  canvas.hline(left + 1, y - shape.bumper + 1, shape.width - 2, bumper[0]);
  y -= shape.bumper;
  // Face: lights at the top, grille in the middle, the plate below it.
  const faceTop = y - shape.face + 1;
  canvas.fillRoundRect(left, faceTop, shape.width, shape.face, 2, body);
  canvas.vline(right, faceTop + 1, shape.face - 2, shade);
  canvas.hline(left + 2, faceTop, shape.width - 4, light);
  headlight(canvas, left, faceTop, look.lights, 'left');
  headlight(canvas, right + 1, faceTop, look.lights, 'right');
  const grilleWidth = Math.max(7, shape.width - 14);
  const grilleLeft = Math.floor(mid - grilleWidth / 2) + 1;
  grille(canvas, grilleLeft, faceTop + 1, grilleWidth, Math.max(2, shape.face - 3), look.grille);
  canvas.fillRect(Math.floor(mid) - 2, y - 1, 5, 2, 'white');
  canvas.set(Math.floor(mid) - 1, y, 'ink');
  canvas.set(Math.floor(mid) + 1, y, 'ink');
  y = faceTop - 1;
  // Hood.
  for (let row = 0; row < shape.hood; row++, y--) {
    canvas.hline(left + 1, y, shape.width - 2, row === shape.hood - 1 ? light : body);
    canvas.set(right - 1, y, shade);
  }
  // Cabin: body pillars around the glass, mirrors at its foot.
  const cabinLeft = left + shape.cabinInset;
  const cabinRight = right - shape.cabinInset;
  const glassTop = y - shape.glass + 1;
  const squeeze = shape.cabinInset > 0 ? 1 : 0;
  canvas.fillPolygon(
    [
      [cabinLeft + squeeze + 1, glassTop - shape.roof],
      [cabinRight - squeeze, glassTop - shape.roof],
      [cabinRight + 1, y + 1],
      [cabinLeft, y + 1],
    ],
    body,
  );
  canvas.fillPolygon(
    [
      [cabinLeft + squeeze + 2, glassTop],
      [cabinRight - squeeze - 1, glassTop],
      [cabinRight - 1, y + 1],
      [cabinLeft + 2, y + 1],
    ],
    'glass',
  );
  canvas.hline(cabinLeft + squeeze + 2, glassTop, cabinRight - cabinLeft - squeeze * 2 - 3, 'sky-light');
  canvas.fillPolygon(
    [
      [cabinLeft + 4, glassTop + 1],
      [cabinLeft + 6, glassTop + 1],
      [cabinLeft + 4, y + 1],
      [cabinLeft + 3, y + 1],
    ],
    'sky-light',
  );
  canvas.hline(cabinLeft + squeeze + 1, glassTop - shape.roof, cabinRight - cabinLeft - squeeze * 2, light);
  canvas.fillRect(cabinLeft - 1, y - 1, 2, 2, shade);
  canvas.fillRect(cabinRight, y - 1, 2, 2, shade);
  y = glassTop - shape.roof - 1;
  if (shape.box) {
    // A cargo box over the cab, as wide as the truck.
    const top = y - shape.box + 1;
    canvas.fillRoundRect(left, top, shape.width, shape.box + 1, 1, 'cloud');
    canvas.fillRect(left + 1, top + 1, shape.width - 2, shape.box - 1, 'white');
    canvas.vline(right, top + 1, shape.box, 'silver');
    canvas.hline(left + 3, top + 3, shape.width - 6, body);
    y = top - 1;
  }
  if (shape.sign) {
    canvas.fillRoundRect(Math.floor(mid) - 3, y - 2, 7, 3, 1, 'lamp-glow');
    canvas.hline(Math.floor(mid) - 2, y - 2, 5, 'lamp');
    canvas.hline(Math.floor(mid) - 3, y, 7, 'charcoal');
  } else if (look.extra === 'rack' && !shape.box) {
    canvas.hline(cabinLeft + 1, y, cabinRight - cabinLeft - 1, 'charcoal');
    canvas.hline(cabinLeft + 2, y - 1, cabinRight - cabinLeft - 3, 'slate');
  } else if (look.extra === 'antenna' && !shape.box) {
    canvas.vline(cabinRight - 2, y - 4, 5, 'slate');
    canvas.set(cabinRight - 2, y - 5, 'cloth-red');
  }
  return canvas;
}

// A motorbike or a scooter from the front, with nobody on it.
function drawBike(look) {
  const [body, shade, light] = look.paint;
  const canvas = new PixelCanvas(VEHICLE_WIDTH, VEHICLE_HEIGHT);
  const mid = (VEHICLE_WIDTH - 1) / 2;
  const lamp = look.lights === 'slim' ? 'silver' : 'cloud';
  if (look.type === 'motorbike') {
    canvas.fillRoundRect(mid - 1, 14, 3, 10, 1, 'ink');
    canvas.hline(mid - 1, 14, 2, 'slate');
    canvas.fillRect(mid - 3, 12, 7, 2, shade);
    canvas.vline(mid - 3, 6, 6, 'silver');
    canvas.vline(mid + 3, 6, 6, 'gray');
    canvas.fillRoundRect(mid - 4, 4, 9, 7, 2, body);
    canvas.hline(mid - 3, 4, 7, light);
    canvas.vline(mid + 4, 5, 5, shade);
    canvas.fillEllipse(mid - 2, 6, 5, 5, lamp);
    canvas.fillEllipse(mid - 1, 7, 2, 2, 'white');
    canvas.fillRoundRect(mid - 3, 0, 7, 4, 1, 'glass');
    canvas.hline(mid - 2, 0, 5, 'sky-light');
    canvas.hline(mid - 8, 3, 17, 'charcoal');
    canvas.fillRect(mid - 9, 1, 2, 3, 'ink');
    canvas.fillRect(mid + 8, 1, 2, 3, 'ink');
    canvas.hline(mid - 7, 3, 3, 'slate');
  } else {
    canvas.fillRoundRect(mid - 1, 18, 3, 6, 1, 'ink');
    canvas.hline(mid - 1, 18, 2, 'slate');
    canvas.fillRoundRect(mid - 5, 9, 11, 11, 4, body);
    canvas.fillRoundRect(mid - 5, 9, 11, 3, 2, light);
    canvas.vline(mid + 5, 12, 6, shade);
    canvas.hline(mid - 3, 19, 7, shade);
    canvas.fillRect(mid - 2, 15, 5, 2, 'white');
    canvas.hline(mid - 6, 6, 13, 'charcoal');
    canvas.fillEllipse(mid - 2, 3, 5, 5, lamp);
    canvas.fillEllipse(mid - 1, 4, 2, 2, 'white');
    canvas.fillRect(mid - 7, 3, 2, 4, 'ink');
    canvas.fillRect(mid + 6, 3, 2, 4, 'ink');
    canvas.vline(mid, 7, 2, 'gray');
  }
  return canvas;
}

/** The hundred vehicles, every one different, the types taken in turn. */
export function vehicleLooks(variant = 0) {
  const random = seeded(20261119 + variant * 7919);
  const looks = [];
  const keys = new Set();
  for (let index = 0; looks.length < VEHICLE_COUNT; index++) {
    const type = TYPES[(index + variant * 4) % TYPES.length];
    const look = {
      type,
      paint: type === 'taxi' ? PAINTS[12] : pick(random, PAINTS),
      lights: pick(random, LIGHTS),
      grille: pick(random, GRILLES),
      bumper: pick(random, BUMPERS),
      extra: pick(random, EXTRAS),
    };
    const bike = type === 'motorbike' || type === 'scooter';
    const key = bike
      ? `${type}|${look.paint[0]}|${look.lights === 'slim'}`
      : `${type}|${look.paint[0]}|${look.lights}|${look.grille}|${look.bumper}|${look.extra}`;
    if (keys.has(key)) continue;
    keys.add(key);
    looks.push(look);
  }
  return looks;
}

export function vehicleKind(index) {
  return `car-${String(index).padStart(2, '0')}`;
}

export function parkingProps() {
  const variants = [0, 1, 2].map((variant) => vehicleLooks(variant));
  return Object.fromEntries(
    Array.from({ length: VEHICLE_COUNT }, (_, index) => [
      vehicleKind(index),
      variants.map((looks) => {
        const look = looks[index];
        const bike = look.type === 'motorbike' || look.type === 'scooter';
        return { idle: bike ? drawBike(look) : drawCar(look) };
      }),
    ]),
  );
}

export const parkingGroup = {
  name: 'parking',
  draw() {
    return propSprites(
      'parking',
      parkingProps(),
      [],
      [{ id: 'parking/overlay/disconnected', canvas: parkingDisconnectedOverlay() }],
    );
  },
};
