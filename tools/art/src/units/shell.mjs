import { PixelCanvas } from '../canvas.mjs';
import { metrics } from '../metrics.mjs';
import { lightsOff, toNight } from '../night.mjs';

export const FLOOR_ROW = metrics.floorHeight - metrics.slabHeight - 1;

// The floor is a four-row band. A look gives two, three or four colors and the band
// repeats the middle ones to fill it.
export const FLOOR_BAND = 4;

export function floorRows(floor) {
  if (floor.length >= FLOOR_BAND) return floor.slice(0, FLOOR_BAND);
  if (floor.length === 3) return [floor[0], floor[1], floor[1], floor[2]];
  return [floor[0], floor[0], floor[1], floor[1]];
}

// The slab is five rows: two light, two mid and one dark, lit from the upper left.
export const SLAB_COLORS = ['concrete-light', 'concrete-light', 'concrete', 'concrete', 'concrete-dark'];

// An empty room of `floors` floors: a 1 px ink frame on the top and sides, a back wall lit from
// the upper left with a darker baseboard, a four-row floor with a lit front edge and the concrete
// slab shared with bare floor tiles. `floorSeam` adds a plank joint every 22 px.
export function roomShell(widthTiles, { wall, wallLight, wallDark, floor, floorSeam }, floors = 1) {
  const width = widthTiles * metrics.tileWidth;
  const height = floors * metrics.floorHeight;
  const room = new PixelCanvas(width, height);
  const band = floorRows(floor);

  room.fillRect(0, 0, width, height, wall);
  room.hline(1, 1, width - 2, wallLight);
  room.hline(1, 2, width - 2, wallLight);
  for (let level = 0; level < floors; level++) {
    const offset = level * metrics.floorHeight;
    const floorTop = offset + FLOOR_ROW - band.length + 1;
    room.vline(1, offset + 1, floorTop - offset - 1, wallLight);
    room.vline(width - 2, offset + 2, floorTop - offset - 2, wallDark);
    room.fillRect(2, floorTop - 3, width - 4, 3, wallDark);
    room.hline(2, floorTop - 3, width - 4, wall);
    band.forEach((color, row) => room.hline(0, floorTop + row, width, color));
    if (floorSeam) {
      for (let x = 11; x < width - 2; x += 22) {
        room.vline(x, floorTop + 1, band.length - 1, floorSeam);
      }
    }
    SLAB_COLORS.forEach((color, row) => room.hline(0, offset + FLOOR_ROW + 1 + row, width, color));
  }

  room.hline(0, 0, width, 'ink');
  room.vline(0, 0, height - metrics.slabHeight, 'ink');
  room.vline(width - 1, 0, height - metrics.slabHeight, 'ink');
  room.shellLook = { wall, wallLight, wallDark, floor, floorSeam };
  return room;
}

// A window in the back wall: a silver frame lit from the upper left around the glass, one
// centre mullion and a slanted reflection streak in the left pane. The glass is transparent so
// the sky behind the unit shows through; only the frame, mullion and streak are drawn.
export function drawWindow(room, { left, top, width, height }) {
  room.fillRect(left, top, width, height, 0);
  room.hline(left - 1, top - 1, width + 2, 'silver');
  room.vline(left - 1, top, height + 1, 'silver');
  room.hline(left, top + height, width + 1, 'gray');
  room.vline(left + width, top - 1, height + 1, 'gray');
  room.vline(left + Math.floor(width / 2), top, height, 'silver');
  const streakHeight = Math.min(height - 3, 7);
  room.fillPolygon(
    [
      [left + 3, top + 1],
      [left + 5, top + 1],
      [left + 3, top + 1 + streakHeight],
      [left + 1, top + 1 + streakHeight],
    ],
    'sky-light',
  );
}

// Night keeps the layout. A unit with someone inside is lit: its room keeps the day
// colors and lamps. Any other unit is dark: walls and furniture step down their ramp
// twice and the lamps go out. Window glass is transparent in both, so the sky shows through.
export function nightVersion(daySprite, windows, occupied) {
  const night = occupied ? daySprite.clone() : lightsOff(toNight(toNight(daySprite)));
  for (const { left, top, width, height } of windows) {
    night.fillRect(left, top, width, height, 0);
    night.vline(left + Math.floor(width / 2), top, height, occupied ? 'silver' : 'gray');
  }
  return night;
}

export const TIMES = ['day', 'night'];

// Closed curtains over a window: a rod on top, cloth in soft vertical folds and a hem.
export function drawCurtains(room, { left, top, width, height }) {
  room.fillRect(left, top, width, height, 'cloud');
  for (let x = left; x < left + width; x++) {
    const phase = (x - left) % 4;
    if (phase === 2) room.vline(x, top + 2, height - 2, 'silver');
    if (phase === 3) room.vline(x, top + 2, height - 3, 'white');
  }
  room.hline(left, top, width, 'gray');
  room.hline(left, top + 1, width, 'silver');
  room.hline(left, top + height - 1, width, 'silver');
}

// Open curtains: the same rod and cloth gathered at both sides with a tie, the glass left clear.
export function drawOpenCurtains(room, { left, top, width, height }) {
  const side = Math.max(4, Math.round(width / 5));
  for (const x of [left, left + width - side]) {
    room.fillRect(x, top + 1, side, height - 1, 'cloud');
    room.vline(x + 1, top + 2, height - 3, 'silver');
    room.vline(x + side - 2, top + 2, height - 3, 'white');
    room.hline(x, top + height - 1, side, 'silver');
    room.hline(x, top + Math.round(height * 0.6), side, 'gray');
  }
  room.hline(left, top, width, 'gray');
}

export const RENTAL_STATES = ['empty', 'closed', 'occupied'];

// Condos and hotel rooms add `sleeping`: dark and curtained like `closed`, with someone in bed.
export const SLEEPING_STATES = [...RENTAL_STATES, 'sleeping'];

// Returns the day and night sprites of a unit with several looks: `empty` is the bare
// room nobody has taken; `closed` is furnished, dark and curtained with nobody inside; `occupied` is
// lit with open curtains and someone inside. Any other state in `states` is drawn as
// `drawDay` makes it and is dark at night. `drawDay(state)` draws the lit day room.
export function rentalSprites(subject, { windows, drawDay, states = RENTAL_STATES }) {
  const sprites = [];
  for (const state of states) {
    const lit = drawDay(state);
    const closed = state === 'closed' || state === 'sleeping';
    const occupied = state === 'occupied';
    if (closed) {
      windows.forEach((window) => drawCurtains(lit, window));
    }
    if (occupied) {
      windows.forEach((window) => drawOpenCurtains(lit, window));
    }
    // A closed unit has its lights off even by day, so a room with windows is one step darker.
    const day = closed && windows.length > 0 ? lightsOff(toNight(lit)) : lit;
    for (const time of TIMES) {
      const canvas = time === 'day' ? day : nightVersion(lit, closed ? [] : windows, occupied);
      if (occupied && time === 'night') {
        // Clearing the glass at night also cleared the curtains, so draw them again.
        windows.forEach((window) => drawOpenCurtains(canvas, window));
      }
      sprites.push({ id: `units/${subject}/${state}_${time}`, canvas });
    }
  }
  return sprites;
}
