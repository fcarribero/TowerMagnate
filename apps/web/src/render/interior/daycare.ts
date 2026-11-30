import type { InteriorKind, InteriorSpec } from './types';

/**
 * Daycare: a bright room for small children with tables, mats, toys and cubbies. Props are drawn
 * by tools/art/src/groups/daycare.mjs. Each unit stores its own seed, like offices. The room is
 * always open and lit; the children walk in as people and no prop draws one.
 */

export type DaycareState = 'empty';

const kind = (
  entry: Omit<InteriorKind, 'weight' | 'max'> & Partial<InteriorKind>,
): InteriorKind => ({ weight: 2, max: 1, ...entry });

const CATALOG: readonly InteriorKind[] = [
  // Layer 1: the middle of the room.
  kind({
    kind: 'kids-table',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 18,
    height: 9,
    weight: 3,
  }),
  kind({ kind: 'play-mat', layer: 1, mount: 'floor', role: 'functional', width: 20, height: 4 }),
  kind({
    kind: 'rocking-horse',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 12,
    height: 10,
    flip: true,
  }),
  kind({
    kind: 'slide',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 18,
    height: 12,
    flip: true,
  }),
  kind({
    kind: 'cot',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 16,
    height: 6,
    max: 2,
  }),
  kind({ kind: 'toy-box', layer: 1, mount: 'floor', role: 'decor', width: 10, height: 7, max: 2 }),
  kind({
    kind: 'block-stack',
    layer: 1,
    mount: 'floor',
    role: 'decor',
    width: 6,
    height: 6,
    max: 2,
  }),
  kind({ kind: 'teddy', layer: 1, mount: 'floor', role: 'decor', width: 6, height: 7, max: 2 }),

  // Layer 0: against the wall, on the floor.
  kind({
    kind: 'cubby-shelf',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 16,
    height: 16,
    weight: 3,
    max: 2,
  }),
  kind({
    kind: 'picture-books',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 12,
    height: 16,
    max: 2,
  }),
  kind({
    kind: 'toy-kitchen',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 14,
    height: 14,
  }),
  kind({ kind: 'easel', layer: 0, mount: 'floor', role: 'functional', width: 10, height: 15 }),
  kind({
    kind: 'coat-bench',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 16,
    height: 16,
  }),

  // Layer 0: hung on the wall.
  kind({
    kind: 'kids-drawings',
    layer: 0,
    mount: 'wall',
    role: 'decor',
    width: 14,
    height: 8,
    weight: 3,
    max: 2,
  }),
  kind({ kind: 'alphabet-banner', layer: 0, mount: 'wall', role: 'decor', width: 19, height: 5 }),
  kind({ kind: 'bunting', layer: 0, mount: 'wall', role: 'decor', width: 17, height: 4 }),
  kind({ kind: 'rainbow', layer: 0, mount: 'wall', role: 'decor', width: 14, height: 7 }),
  kind({ kind: 'clock', layer: 0, mount: 'wall', role: 'decor', width: 6, height: 6 }),
];

export const DAYCARE_INTERIOR: InteriorSpec<DaycareState> = {
  unitType: 'daycare',
  group: 'daycare',
  baseSprite: 'units/daycare/empty_day',
  room: { width: 128, height: 32, backFloorRow: 26, frontFloorRow: 28, eyeLine: 9, wallTop: 3 },
  windows: [
    { left: 26, top: 5, width: 12, height: 7 },
    { left: 90, top: 5, width: 12, height: 7 },
  ],
  zones: [{ id: 'room', left: 2, right: 125 }],
  catalog: CATALOG,
  templates: [
    {
      id: 'random',
      name: 'Random',
      fixed: [],
      rolls: [
        {
          kinds: ['cubby-shelf', 'picture-books', 'toy-kitchen', 'easel', 'coat-bench'],
          count: [2, 4],
        },
        { kinds: ['kids-table', 'play-mat', 'cot', 'slide', 'rocking-horse'], count: [2, 4] },
        { kinds: ['toy-box', 'block-stack', 'teddy'], count: [1, 3] },
        { kinds: ['kids-drawings', 'alphabet-banner', 'bunting', 'rainbow', 'clock'], count: [2, 4] },
      ],
    },
  ],
  states: ['empty'],
  propLook: { empty: 'idle' },
  curtains: { empty: 'open' },
  shade: { empty: { day: 0, night: 0 } },
};
