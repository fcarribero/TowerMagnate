import { PixelCanvas } from '../canvas.mjs';
import { toNight } from '../night.mjs';
import { FLOOR_ROW, roomShell } from './shell.mjs';

export const SHOP_STATES = ['empty', 'closed', 'open', 'busy'];
const TIMES = ['day', 'night'];

const SIGN_TOP = 3;
const SIGN_HEIGHT = 9;
const AWNING_TOP = SIGN_TOP + SIGN_HEIGHT;
const AWNING_HEIGHT = 4;
const FRONT_TOP = AWNING_TOP + AWNING_HEIGHT + 3;
const SIDE_MARGIN = 3;

// The sign panel with a row of lettering. The letters are lit while the shop is open.
function drawSign(room, { signColor, textWidth }, lit) {
  const signText = lit ? 'lamp-glow' : 'gray';
  const width = room.width;
  const panelLeft = SIDE_MARGIN + 3;
  const panelWidth = width - 2 * panelLeft;
  room.fillRoundRect(panelLeft, SIGN_TOP, panelWidth, SIGN_HEIGHT, 2, 'ink');
  room.fillRoundRect(panelLeft + 1, SIGN_TOP + 1, panelWidth - 2, SIGN_HEIGHT - 2, 2, signColor);
  const textLeft = panelLeft + Math.floor((panelWidth - textWidth) / 2);
  const widths = [3, 2, 3, 2, 4, 2, 3];
  let x = textLeft;
  let index = 0;
  while (x + widths[index % widths.length] <= textLeft + textWidth) {
    const letter = widths[index % widths.length];
    room.fillRect(x, SIGN_TOP + 3, letter, 3, signText);
    x += letter + 2;
    index++;
  }
}

// A striped awning under the sign with a scalloped edge.
function drawAwning(room, [stripeA, stripeB]) {
  const width = room.width - 2 * SIDE_MARGIN;
  const stripeWidth = 6;
  for (let x = 0; x < width; x += stripeWidth) {
    const stripe = Math.floor(x / stripeWidth) % 2 === 0 ? stripeA : stripeB;
    const span = Math.min(stripeWidth, width - x);
    room.fillRect(SIDE_MARGIN + x, AWNING_TOP, span, AWNING_HEIGHT - 1, stripe);
    room.fillEllipse(SIDE_MARGIN + x, AWNING_TOP + AWNING_HEIGHT - 3, span, 6, stripe);
  }
  room.hline(SIDE_MARGIN, AWNING_TOP, width, 'ink');
}

// Rolling shutter over the whole front: slats in groups of three rows.
function drawShutter(room) {
  const width = room.width - 2 * SIDE_MARGIN;
  const top = FRONT_TOP + 1;
  const height = FLOOR_ROW + 1 - top;
  room.fillRect(SIDE_MARGIN, top, width, height, 'gray');
  for (let y = top + 2; y < top + height; y += 3) {
    room.hline(SIDE_MARGIN, y, width, 'slate');
  }
  room.fillRect(SIDE_MARGIN, top, width, 2, 'silver');
  room.fillRoundRect(room.width / 2 - 3, top + height - 5, 6, 3, 1, 'charcoal');
}

function drawCeilingLamps(room, lamps, lit) {
  lamps.forEach((x) => {
    room.vline(x, FRONT_TOP + 1, 3, 'gray');
    room.fillRoundRect(x - 3, FRONT_TOP + 4, 7, 2, 1, lit ? 'lamp' : 'gray');
  });
}

// One shop front: sign, striped awning, then either the shutter (closed) or the
// interior with its lamps (open, busy). `look.drawInterior` places the furniture.
// `lampsOn` is false for an empty shop at night. There are no people in a shop sprite.
function drawShop(widthTiles, look, state, lampsOn = true) {
  const room = roomShell(widthTiles, look.shell);
  drawSign(room, look, state !== 'closed');
  drawAwning(room, look.awning);
  if (state === 'empty') {
    // A shop nobody has rented is bare.
    return room;
  }
  if (state === 'closed') {
    drawShutter(room);
    return room;
  }
  look.drawInterior(room);
  drawCeilingLamps(room, look.lamps, lampsOn);
  return room;
}

// The front of a closed shop, to lay over the bare shop and its seeded furniture: the sign with
// its lights off and the rolled-down shutter. Everything else is transparent.
export function closedShopOverlay(widthTiles, look) {
  const room = roomShell(widthTiles, look.shell);
  const overlay = new PixelCanvas(room.width, room.height);
  drawSign(overlay, look, false);
  drawShutter(overlay);
  return overlay;
}

// Six sprites per shop: closed, open and busy, each by day and by night, plus the bare shop.
export function shopSprites(subject, widthTiles, look) {
  const sprites = [];
  for (const state of SHOP_STATES) {
    const day = drawShop(widthTiles, look, state);
    for (const time of TIMES) {
      const canvas =
        time === 'day' ? day : toNight(drawShop(widthTiles, look, state, state === 'busy'));
      sprites.push({ id: `units/${subject}/${state}_${time}`, canvas });
    }
  }
  return sprites;
}
