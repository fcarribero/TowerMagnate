import type { InteriorKind, InteriorSpec } from './types';

/**
 * Viewpoint: the open-air deck on the roof. There are no walls and no windows, so every prop
 * stands on the floor; the sky shows through above the railing. Props are drawn by
 * tools/art/src/groups/viewpoint.mjs. Each unit stores its own seed, like offices. Visitors walk
 * in as people; no prop draws one.
 */

export type ViewpointState = 'empty';

const kind = (
  entry: Omit<InteriorKind, 'weight' | 'max'> & Partial<InteriorKind>,
): InteriorKind => ({ weight: 2, max: 1, ...entry });

const CATALOG: readonly InteriorKind[] = [
  // Layer 1: the front of the deck.
  kind({
    kind: 'bench',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 18,
    height: 9,
    flip: true,
    weight: 3,
    max: 2,
  }),
  kind({
    kind: 'deck-chair',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 12,
    height: 9,
    flip: true,
    max: 2,
  }),
  kind({
    kind: 'parasol-table',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 16,
    height: 14,
  }),
  kind({
    kind: 'binoculars',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 9,
    height: 14,
    flip: true,
    weight: 3,
  }),
  kind({ kind: 'planter', layer: 1, mount: 'floor', role: 'decor', width: 16, height: 8, max: 2 }),
  kind({
    kind: 'flower-pots',
    layer: 1,
    mount: 'floor',
    role: 'decor',
    width: 9,
    height: 6,
    max: 2,
  }),
  kind({ kind: 'bird-bath', layer: 1, mount: 'floor', role: 'decor', width: 8, height: 10 }),
  kind({ kind: 'trash-bin', layer: 1, mount: 'floor', role: 'functional', width: 5, height: 8 }),

  // Layer 0: the back of the deck, in front of the railing.
  kind({
    kind: 'telescope',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 14,
    height: 20,
    flip: true,
    weight: 3,
  }),
  kind({
    kind: 'potted-palm',
    layer: 0,
    mount: 'floor',
    role: 'decor',
    width: 14,
    height: 22,
    weight: 3,
    max: 2,
  }),
  kind({ kind: 'lamp-post', layer: 0, mount: 'floor', role: 'decor', width: 5, height: 24, max: 2 }),
  kind({
    kind: 'flag-pole',
    layer: 0,
    mount: 'floor',
    role: 'decor',
    width: 10,
    height: 24,
    flip: true,
  }),
  kind({
    kind: 'string-light-post',
    layer: 0,
    mount: 'floor',
    role: 'decor',
    width: 12,
    height: 20,
    flip: true,
    max: 2,
  }),
  kind({ kind: 'info-sign', layer: 0, mount: 'floor', role: 'functional', width: 14, height: 16 }),
  kind({
    kind: 'kiosk',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 18,
    height: 20,
    flip: true,
  }),
];

export const VIEWPOINT_INTERIOR: InteriorSpec<ViewpointState> = {
  unitType: 'viewpoint',
  group: 'viewpoint',
  baseSprite: 'units/viewpoint/empty_day',
  room: { width: 80, height: 32, backFloorRow: 26, frontFloorRow: 28, eyeLine: 9, wallTop: 3 },
  windows: [],
  zones: [{ id: 'room', left: 2, right: 77 }],
  catalog: CATALOG,
  templates: [
    {
      id: 'random',
      name: 'Random',
      fixed: [],
      rolls: [
        {
          kinds: ['potted-palm', 'lamp-post', 'flag-pole', 'string-light-post', 'telescope'],
          count: [2, 3],
        },
        { kinds: ['kiosk', 'info-sign'], count: [0, 1] },
        { kinds: ['bench', 'deck-chair', 'parasol-table'], count: [1, 3] },
        {
          kinds: ['planter', 'flower-pots', 'bird-bath', 'trash-bin', 'binoculars'],
          count: [2, 3],
        },
      ],
    },
  ],
  states: ['empty'],
  propLook: { empty: 'idle' },
  curtains: { empty: null },
  shade: { empty: { day: 0, night: 0 } },
};
