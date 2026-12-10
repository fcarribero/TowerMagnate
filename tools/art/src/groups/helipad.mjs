import { TONES, solid } from '../units/fittings.mjs';
import { propSprites } from './office.mjs';
import { idle, rect, sprite, stroke } from './pool.mjs';

// Helipad props, placed by the client on top of the bare pad (units/helipad/empty_day). The pad
// is a raised concrete slab with lamp stripes, so the props on it are small and the middle stays
// clear for the helicopter, which arrives as its own event and is never drawn here. The edges of
// the deck hold the taller gear. There are no walls, so every prop stands on the floor. Each has
// one look, `idle`, and three variants, in flat tones with a dark lower edge so they read against
// the concrete. Lamps are drawn lit. No prop draws a person. The sizes here must match
// InteriorSpecs.Helipad in apps/unity/Assets/TowerMagnate/Core/Plans/Interior/InteriorSpecs.cs.

const three = (a, b, c) => [idle(a()), idle(b()), idle(c())];

// On the pad.

function lightDome() {
  const c = sprite(8, 5);
  c.fillRoundRect(0, 3, 8, 2, 1, 'charcoal');
  c.fillEllipse(1, 0, 6, 5, 'lamp');
  c.fillEllipse(2, 1, 3, 2, 'lamp-glow');
  return c;
}

function lightBox() {
  const c = sprite(8, 5);
  solid(c, 0, 2, 8, 3, TONES.dark, 1);
  rect(c, 1, 0, 6, 3, 'lamp-glow');
  rect(c, 2, 1, 4, 1, 'lamp');
  rect(c, 1, 0, 6, 1, 'lamp-glow');
  return c;
}

function lightBar() {
  const c = sprite(8, 5);
  rect(c, 0, 3, 8, 2, 'slate');
  for (const x of [1, 3, 5]) rect(c, x, 1, 2, 3, 'lamp');
  rect(c, 1, 1, 1, 1, 'lamp-glow');
  rect(c, 3, 1, 1, 1, 'lamp-glow');
  rect(c, 5, 1, 1, 1, 'lamp-glow');
  rect(c, 0, 4, 8, 1, 'charcoal');
  return c;
}

function tieRing() {
  const c = sprite(6, 5);
  c.fillRoundRect(0, 3, 6, 2, 1, 'slate');
  c.fillEllipse(1, 0, 4, 4, 'silver');
  c.fillEllipse(2, 1, 2, 2, 'clear');
  return c;
}

function tieHook() {
  const c = sprite(6, 5);
  rect(c, 0, 4, 6, 1, 'charcoal');
  rect(c, 2, 1, 2, 3, 'gray');
  rect(c, 1, 0, 3, 1, 'silver');
  rect(c, 1, 1, 1, 2, 'silver');
  rect(c, 1, 3, 4, 1, 'slate');
  return c;
}

function tiePlate() {
  const c = sprite(6, 5);
  solid(c, 0, 2, 6, 3, TONES.steel, 1);
  rect(c, 2, 0, 2, 3, 'silver');
  rect(c, 2, 0, 2, 1, 'white');
  rect(c, 1, 3, 1, 1, 'slate');
  rect(c, 4, 3, 1, 1, 'slate');
  return c;
}

function chockYellow() {
  const c = sprite(9, 6);
  c.fillPolygon([[0, 6], [8, 0], [9, 6]], 'mustard');
  c.fillPolygon([[0, 6], [8, 0], [8, 3], [4, 6]], 'mustard-light');
  rect(c, 0, 5, 9, 1, 'mustard-dark');
  rect(c, 6, 3, 2, 1, 'charcoal');
  return c;
}

function chockRubber() {
  const c = sprite(9, 6);
  c.fillPolygon([[0, 6], [9, 1], [9, 6]], 'charcoal');
  c.fillPolygon([[0, 6], [9, 1], [9, 2], [3, 6]], 'slate');
  for (const x of [3, 5, 7]) rect(c, x, 4, 1, 2, 'ink');
  return c;
}

function chockWood() {
  const c = sprite(9, 6);
  c.fillPolygon([[1, 6], [4, 0], [9, 0], [9, 6]], 'wood');
  c.fillPolygon([[4, 0], [9, 0], [9, 1], [3, 1]], 'wood-light');
  rect(c, 5, 2, 4, 1, 'wood-dark');
  rect(c, 1, 5, 8, 1, 'wood-dark');
  rect(c, 6, 3, 1, 2, 'slate');
  return c;
}

function coneOrange() {
  const c = sprite(6, 6);
  c.fillPolygon([[3, 0], [5, 5], [1, 5]], 'dusk');
  rect(c, 2, 2, 2, 1, 'white');
  rect(c, 2, 2, 1, 1, 'white');
  rect(c, 0, 5, 6, 1, 'charcoal');
  rect(c, 1, 5, 4, 1, 'slate');
  return c;
}

function coneRed() {
  const c = sprite(6, 6);
  c.fillPolygon([[3, 0], [5, 5], [1, 5]], 'cloth-red');
  rect(c, 2, 2, 3, 1, 'white');
  rect(c, 1, 3, 4, 1, 'cloth-red-light');
  rect(c, 0, 5, 6, 1, 'cloth-red-dark');
  return c;
}

function coneDrum() {
  const c = sprite(6, 6);
  c.fillRoundRect(1, 0, 4, 6, 1, 'dusk');
  rect(c, 1, 1, 4, 1, 'white');
  rect(c, 1, 3, 4, 1, 'white');
  rect(c, 1, 5, 4, 1, 'wood-dark');
  rect(c, 1, 0, 1, 5, 'mustard-light');
  return c;
}

function markerRound() {
  const c = sprite(5, 3);
  c.fillEllipse(0, 0, 5, 3, 'lamp');
  rect(c, 1, 0, 2, 1, 'lamp-glow');
  rect(c, 0, 2, 5, 1, 'mustard-dark');
  return c;
}

function markerFlat() {
  const c = sprite(5, 3);
  rect(c, 0, 1, 5, 2, 'slate');
  rect(c, 1, 0, 3, 2, 'lamp-glow');
  rect(c, 2, 1, 1, 1, 'lamp');
  return c;
}

function markerStud() {
  const c = sprite(5, 3);
  rect(c, 1, 0, 3, 3, 'cloth-blue');
  rect(c, 1, 0, 3, 1, 'sky-light');
  rect(c, 2, 1, 1, 1, 'white');
  rect(c, 0, 2, 5, 1, 'cloth-blue-dark');
  return c;
}

function drainGrate() {
  const c = sprite(9, 5);
  c.fillRoundRect(0, 0, 9, 5, 1, 'charcoal');
  for (let x = 1; x < 8; x += 2) rect(c, x, 1, 1, 3, 'gray');
  rect(c, 0, 4, 9, 1, 'ink');
  return c;
}

function drainRound() {
  const c = sprite(9, 5);
  c.fillEllipse(0, 0, 9, 5, 'slate');
  c.fillEllipse(1, 1, 7, 3, 'charcoal');
  for (const x of [2, 4, 6]) rect(c, x, 2, 1, 1, 'gray');
  rect(c, 3, 1, 3, 1, 'gray');
  return c;
}

function drainSlot() {
  const c = sprite(9, 5);
  rect(c, 0, 2, 9, 3, 'concrete-dark');
  rect(c, 1, 2, 7, 2, 'ink');
  rect(c, 1, 2, 7, 1, 'charcoal');
  rect(c, 0, 1, 9, 1, 'gray');
  return c;
}

// On the edges of the deck.

function windsockPole() {
  const c = sprite(11, 36);
  rect(c, 1, 3, 2, 31, 'silver');
  rect(c, 1, 3, 1, 31, 'white');
  c.fillEllipse(0, 0, 4, 3, 'slate');
  stroke(c, 3, 3, 4, 5, 1, 'silver');
  c.fillPolygon([[4, 3], [11, 5], [11, 9], [4, 11]], 'dusk');
  rect(c, 6, 4, 2, 7, 'white');
  rect(c, 9, 5, 2, 5, 'white');
  rect(c, 4, 3, 7, 1, 'cloth-red-light');
  solid(c, 0, 33, 6, 3, TONES.dark, 1);
  return c;
}

function windsockFlag() {
  const c = sprite(11, 36);
  rect(c, 1, 2, 2, 32, 'wood');
  rect(c, 1, 2, 1, 32, 'wood-light');
  c.fillEllipse(0, 0, 4, 3, 'mustard');
  c.fillPolygon([[3, 4], [11, 6], [11, 11], [3, 13]], 'white');
  for (const x of [5, 8]) rect(c, x, 5, 2, 7, 'cloth-red');
  solid(c, 0, 33, 6, 3, TONES.stone, 1);
  return c;
}

function windsockTube() {
  const c = sprite(11, 36);
  rect(c, 1, 3, 2, 31, 'gray');
  rect(c, 1, 3, 1, 31, 'silver');
  rect(c, 0, 1, 11, 2, 'silver');
  c.fillEllipse(0, 0, 3, 2, 'slate');
  c.fillPolygon([[3, 3], [11, 4], [11, 7], [3, 8]], 'lamp');
  rect(c, 5, 4, 1, 4, 'cloth-red');
  rect(c, 8, 4, 1, 3, 'cloth-red');
  rect(c, 3, 3, 8, 1, 'lamp-glow');
  solid(c, 0, 33, 6, 3, TONES.steel, 1);
  return c;
}

function mastFlood() {
  const c = sprite(11, 33);
  solid(c, 0, 0, 11, 5, TONES.dark, 1);
  rect(c, 1, 1, 9, 3, 'lamp-glow');
  rect(c, 2, 2, 7, 1, 'lamp');
  rect(c, 4, 5, 3, 2, 'gray');
  rect(c, 4, 7, 3, 20, 'silver');
  rect(c, 4, 7, 1, 20, 'white');
  rect(c, 3, 14, 5, 1, 'gray');
  rect(c, 3, 21, 5, 1, 'gray');
  solid(c, 1, 27, 9, 6, TONES.steel, 1);
  rect(c, 3, 29, 5, 1, 'slate');
  return c;
}

function mastTwin() {
  const c = sprite(11, 33);
  for (const x of [0, 6]) {
    solid(c, x, 1, 5, 4, TONES.dark, 1);
    rect(c, x + 1, 2, 3, 2, 'lamp-glow');
  }
  rect(c, 1, 5, 9, 1, 'slate');
  rect(c, 4, 5, 3, 3, 'gray');
  rect(c, 5, 8, 1, 19, 'silver');
  rect(c, 4, 8, 1, 19, 'gray');
  rect(c, 6, 8, 1, 19, 'gray');
  for (const y of [11, 16, 21]) rect(c, 4, y, 3, 1, 'slate');
  solid(c, 1, 27, 9, 6, TONES.stone, 1);
  return c;
}

function mastRound() {
  const c = sprite(11, 33);
  c.fillEllipse(0, 0, 11, 7, 'lamp');
  c.fillEllipse(2, 1, 6, 4, 'lamp-glow');
  rect(c, 0, 4, 11, 1, 'mustard-dark');
  rect(c, 2, 6, 7, 1, 'charcoal');
  rect(c, 4, 7, 3, 20, 'wood');
  rect(c, 4, 7, 1, 20, 'wood-light');
  rect(c, 6, 7, 1, 20, 'wood-dark');
  rect(c, 3, 22, 5, 1, 'slate');
  solid(c, 1, 27, 9, 6, TONES.dark, 1);
  return c;
}

function extinguisherPost() {
  const c = sprite(9, 15);
  rect(c, 1, 0, 7, 11, 'cloth-red-dark');
  rect(c, 1, 0, 7, 10, 'cloth-red');
  rect(c, 1, 0, 7, 1, 'cloth-red-light');
  c.fillRoundRect(2, 2, 5, 9, 2, 'cloth-red-dark');
  rect(c, 3, 3, 3, 3, 'white');
  rect(c, 4, 1, 1, 1, 'silver');
  rect(c, 6, 0, 2, 1, 'charcoal');
  rect(c, 3, 11, 3, 3, 'gray');
  rect(c, 0, 14, 9, 1, 'slate');
  return c;
}

function extinguisherCabinet() {
  const c = sprite(9, 15);
  solid(c, 0, 0, 9, 12, TONES.red, 1);
  rect(c, 1, 1, 7, 8, 'glass');
  rect(c, 1, 1, 1, 8, 'sky-light');
  rect(c, 3, 2, 3, 7, 'cloth-red-dark');
  rect(c, 3, 2, 3, 1, 'charcoal');
  rect(c, 2, 10, 5, 1, 'white');
  rect(c, 4, 12, 1, 2, 'slate');
  rect(c, 2, 14, 5, 1, 'slate');
  return c;
}

function extinguisherWheeled() {
  const c = sprite(9, 15);
  c.fillRoundRect(1, 0, 5, 3, 1, 'charcoal');
  c.fillRoundRect(2, 3, 4, 8, 2, 'cloth-red');
  rect(c, 2, 3, 1, 7, 'cloth-red-light');
  rect(c, 3, 6, 2, 2, 'white');
  rect(c, 6, 2, 2, 1, 'charcoal');
  rect(c, 7, 3, 1, 5, 'charcoal');
  rect(c, 1, 11, 7, 1, 'slate');
  c.fillEllipse(0, 12, 4, 3, 'charcoal');
  c.fillEllipse(5, 12, 4, 3, 'charcoal');
  return c;
}

function pumpRed() {
  const c = sprite(9, 18);
  c.fillRoundRect(0, 0, 9, 4, 1, 'charcoal');
  rect(c, 1, 1, 7, 2, 'lamp-glow');
  solid(c, 0, 4, 9, 13, TONES.red, 1);
  rect(c, 2, 6, 5, 3, 'white');
  rect(c, 3, 7, 3, 1, 'charcoal');
  rect(c, 7, 9, 2, 5, 'charcoal');
  rect(c, 8, 12, 1, 5, 'ink');
  rect(c, 0, 17, 9, 1, 'slate');
  return c;
}

function pumpYellow() {
  const c = sprite(9, 18);
  solid(c, 1, 0, 7, 4, TONES.dark, 1);
  rect(c, 2, 1, 5, 2, 'sky-light');
  solid(c, 0, 4, 9, 13, TONES.mustard, 1);
  rect(c, 2, 6, 5, 4, 'charcoal');
  rect(c, 3, 7, 3, 1, 'lamp-glow');
  rect(c, 0, 12, 9, 1, 'mustard-dark');
  rect(c, 7, 13, 2, 3, 'charcoal');
  rect(c, 0, 17, 9, 1, 'slate');
  return c;
}

function pumpDrum() {
  const c = sprite(9, 18);
  c.fillEllipse(0, 5, 9, 12, 'cloth-blue');
  c.fillEllipse(1, 6, 3, 8, 'cloth-blue-light');
  rect(c, 1, 9, 7, 1, 'white');
  rect(c, 4, 0, 1, 5, 'silver');
  rect(c, 4, 0, 4, 1, 'silver');
  rect(c, 7, 1, 1, 3, 'charcoal');
  rect(c, 0, 16, 9, 2, 'slate');
  return c;
}

export function helipadProps() {
  return {
    'landing-light': three(lightDome, lightBox, lightBar),
    'tie-down': three(tieRing, tieHook, tiePlate),
    chock: three(chockYellow, chockRubber, chockWood),
    cone: three(coneOrange, coneRed, coneDrum),
    'marker-light': three(markerRound, markerFlat, markerStud),
    drain: three(drainGrate, drainRound, drainSlot),
    'windsock-pole': three(windsockPole, windsockFlag, windsockTube),
    'floodlight-mast': three(mastFlood, mastTwin, mastRound),
    'fire-extinguisher': three(extinguisherPost, extinguisherCabinet, extinguisherWheeled),
    'fuel-pump': three(pumpRed, pumpYellow, pumpDrum),
  };
}

export const helipadGroup = {
  name: 'helipad',
  draw() {
    return propSprites('helipad', helipadProps(), []);
  },
};
