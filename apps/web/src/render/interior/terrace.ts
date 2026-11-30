import type { InteriorKind, InteriorSpec } from './types';

/**
 * Terrace: the rooftop cafe and bar deck. There are no walls and no windows, so every prop
 * stands on the floor; the sky shows through above the railing. Props are drawn by
 * tools/art/src/groups/terrace.mjs. Each unit stores its own seed, like offices. Guests walk in
 * as people; no prop draws one.
 */

export type TerraceState = 'empty';

const kind = (
  entry: Omit<InteriorKind, 'weight' | 'max'> & Partial<InteriorKind>,
): InteriorKind => ({ weight: 2, max: 1, ...entry });

const CATALOG: readonly InteriorKind[] = [
  // Layer 1: the front of the deck.
  kind({
    kind: 'bistro-set',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 17,
    height: 7,
    flip: true,
    weight: 3,
    max: 2,
  }),
  kind({
    kind: 'outdoor-sofa',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 20,
    height: 9,
    flip: true,
  }),
  kind({
    kind: 'lounge-chair',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 14,
    height: 8,
    flip: true,
    max: 2,
  }),
  kind({ kind: 'planter-box', layer: 1, mount: 'floor', role: 'decor', width: 14, height: 7, max: 2 }),
  kind({ kind: 'ice-bucket', layer: 1, mount: 'floor', role: 'functional', width: 7, height: 12 }),
  kind({ kind: 'cushions', layer: 1, mount: 'floor', role: 'decor', width: 10, height: 6, max: 2 }),
  kind({ kind: 'lantern', layer: 1, mount: 'floor', role: 'decor', width: 5, height: 6, max: 2 }),

  // Layer 0: the back of the deck, in front of the railing.
  kind({
    kind: 'parasol-table',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 18,
    height: 20,
    weight: 3,
  }),
  kind({
    kind: 'bar-counter',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 26,
    height: 13,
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
  kind({
    kind: 'olive-tree',
    layer: 0,
    mount: 'floor',
    role: 'decor',
    width: 14,
    height: 24,
    weight: 3,
    max: 2,
  }),
  kind({
    kind: 'patio-heater',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 8,
    height: 24,
    max: 2,
  }),
  kind({ kind: 'chalkboard', layer: 0, mount: 'floor', role: 'functional', width: 10, height: 16 }),
];

export const TERRACE_INTERIOR: InteriorSpec<TerraceState> = {
  unitType: 'terrace',
  group: 'terrace',
  baseSprite: 'units/terrace/empty_day',
  room: { width: 96, height: 32, backFloorRow: 26, frontFloorRow: 28, eyeLine: 9, wallTop: 3 },
  windows: [],
  zones: [{ id: 'room', left: 2, right: 93 }],
  catalog: CATALOG,
  templates: [
    {
      id: 'random',
      name: 'Random',
      fixed: [],
      rolls: [
        {
          kinds: [
            'parasol-table',
            'bar-counter',
            'string-light-post',
            'olive-tree',
            'patio-heater',
            'chalkboard',
          ],
          count: [3, 4],
        },
        { kinds: ['bistro-set', 'outdoor-sofa', 'lounge-chair'], count: [2, 3] },
        { kinds: ['planter-box', 'ice-bucket', 'cushions', 'lantern'], count: [2, 3] },
      ],
    },
  ],
  states: ['empty'],
  propLook: { empty: 'idle' },
  curtains: { empty: null },
  shade: { empty: { day: 0, night: 0 } },
};
