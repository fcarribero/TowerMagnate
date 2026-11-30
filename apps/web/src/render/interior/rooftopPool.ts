import type { InteriorKind, InteriorSpec } from './types';

/**
 * Rooftop pool: an open deck with a pool basin in the middle. There are no walls, so every prop
 * stands on the floor: deck furniture on the two decks beside the basin, floats and the ladder
 * in the pool zone. Props are drawn by tools/art/src/groups/pool.mjs. Each unit stores its own
 * seed, like offices. The swimmers walk in as people; no prop draws one.
 */

export type RooftopPoolState = 'empty';

const DECKS = ['deck-left', 'deck-right'] as const;
const POOL = ['pool'] as const;

const kind = (
  entry: Omit<InteriorKind, 'weight' | 'max'> & Partial<InteriorKind>,
): InteriorKind => ({ weight: 2, max: 1, ...entry });

const CATALOG: readonly InteriorKind[] = [
  // Layer 1 on the decks: in front.
  kind({
    kind: 'lounger',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 16,
    height: 6,
    flip: true,
    weight: 4,
    max: 2,
    zones: DECKS,
  }),
  kind({
    kind: 'deck-chair',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 9,
    height: 9,
    flip: true,
    weight: 3,
    max: 2,
    zones: DECKS,
  }),
  kind({
    kind: 'side-table',
    layer: 1,
    mount: 'floor',
    role: 'decor',
    width: 5,
    height: 7,
    weight: 3,
    max: 3,
    zones: DECKS,
  }),
  kind({
    kind: 'cooler',
    layer: 1,
    mount: 'floor',
    role: 'decor',
    width: 8,
    height: 6,
    flip: true,
    zones: DECKS,
  }),
  kind({
    kind: 'bar-cart',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 10,
    height: 9,
    zones: DECKS,
  }),

  // Layer 0 on the decks: at the back, by the railing.
  kind({
    kind: 'parasol',
    layer: 0,
    mount: 'floor',
    role: 'decor',
    width: 14,
    height: 22,
    weight: 3,
    max: 2,
    zones: DECKS,
  }),
  kind({
    kind: 'lifeguard-chair',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 12,
    height: 22,
    weight: 1,
    zones: DECKS,
  }),
  kind({
    kind: 'potted-palm',
    layer: 0,
    mount: 'floor',
    role: 'decor',
    width: 12,
    height: 18,
    weight: 3,
    max: 2,
    zones: DECKS,
  }),
  kind({
    kind: 'shower-post',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 5,
    height: 16,
    weight: 1,
    zones: DECKS,
  }),
  kind({
    kind: 'towel-stand',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 7,
    height: 10,
    max: 2,
    zones: DECKS,
  }),
  kind({
    kind: 'planter',
    layer: 0,
    mount: 'floor',
    role: 'decor',
    width: 10,
    height: 5,
    max: 2,
    zones: DECKS,
  }),

  // In the pool: short, so the water stays visible.
  kind({
    kind: 'pool-ring',
    layer: 1,
    mount: 'floor',
    role: 'decor',
    width: 8,
    height: 4,
    max: 2,
    zones: POOL,
  }),
  kind({
    kind: 'flamingo-float',
    layer: 1,
    mount: 'floor',
    role: 'decor',
    width: 12,
    height: 6,
    flip: true,
    zones: POOL,
  }),
  kind({
    kind: 'duck-float',
    layer: 1,
    mount: 'floor',
    role: 'decor',
    width: 8,
    height: 5,
    flip: true,
    max: 2,
    zones: POOL,
  }),
  kind({
    kind: 'pool-ladder',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 7,
    height: 6,
    max: 2,
    zones: POOL,
  }),
];

export const ROOFTOP_POOL_INTERIOR: InteriorSpec<RooftopPoolState> = {
  unitType: 'rooftop-pool',
  group: 'pool',
  baseSprite: 'units/rooftop-pool/empty_day',
  room: { width: 128, height: 32, backFloorRow: 26, frontFloorRow: 28, eyeLine: 9, wallTop: 3 },
  windows: [],
  zones: [
    { id: 'deck-left', left: 2, right: 27 },
    { id: 'pool', left: 30, right: 97 },
    { id: 'deck-right', left: 100, right: 125 },
  ],
  catalog: CATALOG,
  templates: [
    {
      id: 'random',
      name: 'Random',
      fixed: [],
      rolls: [
        {
          kinds: ['parasol', 'lifeguard-chair', 'potted-palm', 'shower-post', 'towel-stand', 'planter'],
          count: [2, 4],
        },
        { kinds: ['lounger', 'deck-chair'], count: [2, 3] },
        { kinds: ['side-table', 'cooler', 'bar-cart'], count: [1, 3] },
        { kinds: ['pool-ring', 'flamingo-float', 'duck-float'], count: [1, 3], zone: 'pool' },
        { kinds: ['pool-ladder'], count: [0, 2], zone: 'pool' },
      ],
    },
  ],
  states: ['empty'],
  propLook: { empty: 'idle' },
  curtains: { empty: null },
  shade: { empty: { day: 0, night: 0 } },
};
