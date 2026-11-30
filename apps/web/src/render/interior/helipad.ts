import type { InteriorKind, InteriorSpec } from './types';

/**
 * Helipad: a raised concrete pad on the roof deck. There are no walls and no windows, so every
 * prop stands on the floor. Only small things sit on the pad and the middle stays clear, since
 * the helicopter arrives as its own event and no prop draws one. The two narrow ends of the deck
 * hold the taller gear. Props are drawn by tools/art/src/groups/helipad.mjs. Each unit stores its
 * own seed, like offices.
 */

export type HelipadState = 'empty';

const kind = (
  entry: Omit<InteriorKind, 'weight' | 'max'> & Partial<InteriorKind>,
): InteriorKind => ({ weight: 2, max: 1, ...entry });

const PAD = ['pad'] as const;
const ENDS = ['left', 'right'] as const;

const CATALOG: readonly InteriorKind[] = [
  // Layer 1: small things on the pad.
  kind({
    kind: 'landing-light',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 5,
    height: 3,
    max: 3,
    zones: PAD,
  }),
  kind({
    kind: 'tie-down',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 4,
    height: 3,
    max: 3,
    zones: PAD,
  }),
  kind({
    kind: 'chock',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 6,
    height: 4,
    flip: true,
    max: 3,
    zones: PAD,
  }),
  kind({
    kind: 'cone',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 4,
    height: 4,
    max: 3,
    zones: PAD,
  }),
  kind({
    kind: 'marker-light',
    layer: 1,
    mount: 'floor',
    role: 'decor',
    width: 3,
    height: 2,
    max: 3,
    zones: PAD,
  }),
  kind({
    kind: 'drain',
    layer: 1,
    mount: 'floor',
    role: 'decor',
    width: 6,
    height: 3,
    max: 2,
    zones: PAD,
  }),

  // Layer 0: gear at the two ends of the deck.
  kind({
    kind: 'windsock-pole',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 7,
    height: 24,
    flip: true,
    max: 2,
    zones: ENDS,
  }),
  kind({
    kind: 'floodlight-mast',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 7,
    height: 22,
    flip: true,
    max: 2,
    zones: ENDS,
  }),
  kind({
    kind: 'fire-extinguisher',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 6,
    height: 10,
    max: 2,
    zones: ENDS,
  }),
  kind({
    kind: 'fuel-pump',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 6,
    height: 12,
    max: 2,
    zones: ENDS,
  }),
];

const END_KINDS = ['windsock-pole', 'floodlight-mast', 'fire-extinguisher', 'fuel-pump'];

export const HELIPAD_INTERIOR: InteriorSpec<HelipadState> = {
  unitType: 'helipad',
  group: 'helipad',
  baseSprite: 'units/helipad/empty_day',
  room: { width: 128, height: 32, backFloorRow: 26, frontFloorRow: 28, eyeLine: 9, wallTop: 3 },
  windows: [],
  zones: [
    { id: 'left', left: 1, right: 7 },
    { id: 'pad', left: 8, right: 119 },
    { id: 'right', left: 120, right: 126 },
  ],
  catalog: CATALOG,
  templates: [
    {
      id: 'random',
      name: 'Random',
      fixed: [],
      rolls: [
        { kinds: END_KINDS, count: [1, 1], zone: 'left' },
        { kinds: END_KINDS, count: [1, 1], zone: 'right' },
        {
          kinds: ['landing-light', 'tie-down', 'chock', 'cone', 'marker-light', 'drain'],
          count: [2, 6],
          zone: 'pad',
        },
      ],
    },
  ],
  states: ['empty'],
  propLook: { empty: 'idle' },
  curtains: { empty: null },
  shade: { empty: { day: 0, night: 0 } },
};
