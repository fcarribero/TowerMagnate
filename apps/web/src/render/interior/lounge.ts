import type { InteriorKind, InteriorSpec } from './types';

/**
 * Lounge: a residents' lounge with sofas, a fireplace, bookcases and a piano or a pool table.
 * The unit is always open and lit, so it has one state and every prop has only the idle look.
 * Props are drawn by tools/art/src/groups/lounge.mjs; the windows match the bare room in
 * tools/art/src/units/amenities.mjs. Residents walk in as people; no prop draws one.
 */

export type LoungeState = 'empty';

const kind = (
  entry: Omit<InteriorKind, 'weight' | 'max'> & Partial<InteriorKind>,
): InteriorKind => ({ weight: 2, max: 1, ...entry });

const CATALOG: readonly InteriorKind[] = [
  // Layer 1: the middle of the room.
  kind({ kind: 'sofa-red', layer: 1, mount: 'floor', role: 'functional', width: 20, height: 10, flip: true }),
  kind({ kind: 'sofa-blue', layer: 1, mount: 'floor', role: 'functional', width: 20, height: 10, flip: true }),
  kind({ kind: 'sofa-green', layer: 1, mount: 'floor', role: 'functional', width: 20, height: 10, flip: true }),
  kind({
    kind: 'armchair',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 11,
    height: 10,
    flip: true,
    max: 2,
  }),
  kind({ kind: 'coffee-table', layer: 1, mount: 'floor', role: 'decor', width: 14, height: 7, flip: true }),
  kind({ kind: 'ottoman', layer: 1, mount: 'floor', role: 'functional', width: 9, height: 5, max: 2 }),
  kind({ kind: 'side-table', layer: 1, mount: 'floor', role: 'decor', width: 7, height: 11, max: 2 }),
  kind({ kind: 'pool-table', layer: 1, mount: 'floor', role: 'functional', width: 22, height: 10, flip: true }),
  kind({ kind: 'game-table', layer: 1, mount: 'floor', role: 'functional', width: 12, height: 9, flip: true }),

  // Layer 0: against the wall, on the floor.
  kind({
    kind: 'bookcase',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 12,
    height: 20,
    weight: 3,
    max: 2,
  }),
  kind({ kind: 'fireplace', layer: 0, mount: 'floor', role: 'decor', width: 16, height: 18, flip: true }),
  kind({ kind: 'floor-lamp', layer: 0, mount: 'floor', role: 'decor', width: 5, height: 20, max: 2 }),
  kind({ kind: 'plant', layer: 0, mount: 'floor', role: 'decor', width: 9, height: 16, max: 2 }),
  kind({ kind: 'piano', layer: 0, mount: 'floor', role: 'functional', width: 18, height: 17, flip: true }),
  kind({ kind: 'tv-cabinet', layer: 0, mount: 'floor', role: 'functional', width: 16, height: 16 }),
  kind({ kind: 'record-cabinet', layer: 0, mount: 'floor', role: 'functional', width: 12, height: 12, flip: true }),
  kind({ kind: 'bar-cart', layer: 0, mount: 'floor', role: 'functional', width: 12, height: 13, flip: true }),

  // Layer 0: hung on the wall.
  kind({ kind: 'painting', layer: 0, mount: 'wall', role: 'decor', width: 12, height: 9, max: 2 }),
  kind({ kind: 'mirror', layer: 0, mount: 'wall', role: 'decor', width: 8, height: 12 }),
  kind({ kind: 'clock', layer: 0, mount: 'wall', role: 'decor', width: 6, height: 6 }),
  kind({ kind: 'sconce', layer: 0, mount: 'wall', role: 'decor', width: 5, height: 6, max: 2 }),
  kind({ kind: 'shelf', layer: 0, mount: 'wall', role: 'decor', width: 12, height: 8 }),
];

export const LOUNGE_INTERIOR: InteriorSpec<LoungeState> = {
  unitType: 'lounge',
  group: 'lounge',
  baseSprite: 'units/lounge/empty_day',
  room: { width: 80, height: 32, backFloorRow: 26, frontFloorRow: 28, eyeLine: 9, wallTop: 3 },
  windows: [
    { left: 14, top: 4, width: 12, height: 7 },
    { left: 54, top: 4, width: 12, height: 7 },
  ],
  zones: [{ id: 'room', left: 2, right: 77 }],
  catalog: CATALOG,
  templates: [
    {
      id: 'random',
      name: 'Random',
      fixed: [],
      rolls: [
        { kinds: ['bookcase', 'fireplace', 'piano', 'tv-cabinet'], count: [1, 2] },
        { kinds: ['floor-lamp', 'plant', 'record-cabinet', 'bar-cart'], count: [1, 3] },
        { kinds: ['sofa-red', 'sofa-blue', 'sofa-green', 'armchair'], count: [1, 2] },
        { kinds: ['coffee-table', 'ottoman', 'side-table', 'pool-table', 'game-table'], count: [1, 2] },
        { kinds: ['painting', 'mirror', 'clock', 'sconce', 'shelf'], count: [1, 3] },
      ],
    },
  ],
  states: ['empty'],
  propLook: { empty: 'idle' },
  curtains: { empty: 'open' },
  shade: { empty: { day: 0, night: 0 } },
};
