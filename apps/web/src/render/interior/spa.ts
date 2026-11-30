import type { InteriorKind, InteriorSpec } from './types';

/**
 * Spa: a calm day spa, an 80 px room with stone tiles, treatment furniture, plants and candles.
 * Props are drawn by tools/art/src/groups/spa.mjs. The room is always open and lit, so it has one
 * state and props only have their idle look. Each unit stores its own seed. Visitors walk in as
 * people; no prop draws one.
 */

export type SpaState = 'empty';

const kind = (
  entry: Omit<InteriorKind, 'weight' | 'max'> & Partial<InteriorKind>,
): InteriorKind => ({ weight: 2, max: 1, ...entry });

const CATALOG: readonly InteriorKind[] = [
  // Layer 1: the middle of the room.
  kind({
    kind: 'massage-table',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 22,
    height: 9,
    flip: true,
    weight: 3,
  }),
  kind({ kind: 'hot-tub', layer: 1, mount: 'floor', role: 'functional', width: 20, height: 9 }),
  kind({
    kind: 'lounge-chair',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 16,
    height: 8,
    flip: true,
    weight: 3,
  }),
  kind({
    kind: 'pedicure-chair',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 12,
    height: 11,
    flip: true,
  }),
  kind({ kind: 'foot-bath', layer: 1, mount: 'floor', role: 'decor', width: 10, height: 6, max: 2 }),

  // Layer 0: against the wall, on the floor.
  kind({
    kind: 'towel-shelf',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 12,
    height: 16,
    weight: 3,
    max: 2,
  }),
  kind({ kind: 'bamboo', layer: 0, mount: 'floor', role: 'decor', width: 8, height: 16, max: 2 }),
  kind({
    kind: 'candle-stand',
    layer: 0,
    mount: 'floor',
    role: 'decor',
    width: 5,
    height: 12,
    max: 2,
  }),
  kind({
    kind: 'oil-cabinet',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 10,
    height: 14,
  }),
  kind({
    kind: 'sauna-door',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 12,
    height: 20,
    weight: 1,
  }),
  kind({ kind: 'fountain', layer: 0, mount: 'floor', role: 'decor', width: 10, height: 12 }),
  kind({ kind: 'robe-rack', layer: 0, mount: 'floor', role: 'functional', width: 8, height: 18 }),

  // Layer 0: hung on the wall.
  kind({ kind: 'lantern', layer: 0, mount: 'wall', role: 'decor', width: 5, height: 9, max: 2 }),
  kind({ kind: 'zen-art', layer: 0, mount: 'wall', role: 'decor', width: 8, height: 10 }),
  kind({
    kind: 'candle-shelf',
    layer: 0,
    mount: 'wall',
    role: 'decor',
    width: 12,
    height: 5,
    max: 2,
  }),
  kind({ kind: 'clock', layer: 0, mount: 'wall', role: 'decor', width: 6, height: 6, weight: 1 }),
];

export const SPA_INTERIOR: InteriorSpec<SpaState> = {
  unitType: 'spa',
  group: 'spa',
  baseSprite: 'units/spa/empty_day',
  room: { width: 80, height: 32, backFloorRow: 26, frontFloorRow: 28, eyeLine: 9, wallTop: 3 },
  windows: [{ left: 34, top: 4, width: 12, height: 7 }],
  zones: [{ id: 'room', left: 2, right: 77 }],
  catalog: CATALOG,
  templates: [
    {
      id: 'random',
      name: 'Random',
      fixed: [],
      rolls: [
        { kinds: ['massage-table', 'hot-tub', 'lounge-chair', 'pedicure-chair'], count: [1, 2] },
        { kinds: ['foot-bath'], count: [0, 1] },
        { kinds: ['towel-shelf', 'oil-cabinet', 'robe-rack', 'sauna-door'], count: [1, 2] },
        { kinds: ['bamboo', 'candle-stand', 'fountain'], count: [1, 3] },
        { kinds: ['lantern', 'zen-art', 'candle-shelf', 'clock'], count: [1, 3] },
      ],
    },
  ],
  states: ['empty'],
  propLook: { empty: 'idle' },
  curtains: { empty: 'open' },
  shade: { empty: { day: 0, night: 0 } },
};
