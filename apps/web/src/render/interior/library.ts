import type { InteriorKind, InteriorSpec } from './types';

/**
 * Library: a quiet public library with bookshelves, a reading corner and a circulation desk.
 * The unit is always open and lit, so it has one state and every prop has only the idle look.
 * Props are drawn by tools/art/src/groups/library.mjs; the windows match the bare room in
 * tools/art/src/units/amenities.mjs. Visitors walk in as people; no prop draws one.
 */

export type LibraryState = 'empty';

const kind = (
  entry: Omit<InteriorKind, 'weight' | 'max'> & Partial<InteriorKind>,
): InteriorKind => ({ weight: 2, max: 1, ...entry });

const CATALOG: readonly InteriorKind[] = [
  // Layer 1: the middle of the room.
  kind({
    kind: 'reading-table',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 22,
    height: 11,
    flip: true,
    weight: 3,
    max: 2,
  }),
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
  kind({ kind: 'carrel', layer: 1, mount: 'floor', role: 'functional', width: 12, height: 11, flip: true, max: 2 }),
  kind({
    kind: 'circulation-desk',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 24,
    height: 11,
    flip: true,
  }),
  kind({ kind: 'book-cart', layer: 1, mount: 'floor', role: 'functional', width: 14, height: 10, flip: true }),
  kind({ kind: 'bench', layer: 1, mount: 'floor', role: 'decor', width: 16, height: 7 }),

  // Layer 0: against the wall, on the floor.
  kind({
    kind: 'bookshelf-a',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 14,
    height: 20,
    weight: 3,
    max: 2,
  }),
  kind({
    kind: 'bookshelf-b',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 16,
    height: 20,
    weight: 3,
    max: 2,
  }),
  kind({
    kind: 'bookshelf-c',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 14,
    height: 20,
    weight: 3,
    max: 2,
  }),
  kind({ kind: 'low-shelf', layer: 0, mount: 'floor', role: 'functional', width: 16, height: 10 }),
  kind({ kind: 'library-ladder', layer: 0, mount: 'floor', role: 'functional', width: 8, height: 20 }),
  kind({ kind: 'card-catalog', layer: 0, mount: 'floor', role: 'functional', width: 14, height: 12 }),
  kind({ kind: 'globe', layer: 0, mount: 'floor', role: 'decor', width: 8, height: 12 }),
  kind({ kind: 'floor-lamp', layer: 0, mount: 'floor', role: 'decor', width: 5, height: 20 }),
  kind({ kind: 'plant', layer: 0, mount: 'floor', role: 'decor', width: 8, height: 12, max: 2 }),
  kind({ kind: 'magazine-rack', layer: 0, mount: 'floor', role: 'functional', width: 8, height: 10 }),

  // Layer 0: hung on the wall.
  kind({ kind: 'painting', layer: 0, mount: 'wall', role: 'decor', width: 10, height: 8, max: 2 }),
  kind({ kind: 'clock', layer: 0, mount: 'wall', role: 'decor', width: 6, height: 6 }),
  kind({ kind: 'quiet-sign', layer: 0, mount: 'wall', role: 'decor', width: 9, height: 5 }),
  kind({ kind: 'map', layer: 0, mount: 'wall', role: 'decor', width: 12, height: 8 }),
  kind({ kind: 'wall-shelf', layer: 0, mount: 'wall', role: 'functional', width: 12, height: 5, max: 2 }),
];

export const LIBRARY_INTERIOR: InteriorSpec<LibraryState> = {
  unitType: 'library',
  group: 'library',
  baseSprite: 'units/library/empty_day',
  room: { width: 120, height: 32, backFloorRow: 26, frontFloorRow: 28, eyeLine: 9, wallTop: 3 },
  windows: [
    { left: 34, top: 4, width: 12, height: 7 },
    { left: 74, top: 4, width: 12, height: 7 },
  ],
  zones: [{ id: 'room', left: 2, right: 117 }],
  catalog: CATALOG,
  templates: [
    {
      id: 'random',
      name: 'Random',
      fixed: [],
      rolls: [
        { kinds: ['bookshelf-a', 'bookshelf-b', 'bookshelf-c'], count: [2, 4] },
        {
          kinds: ['low-shelf', 'card-catalog', 'magazine-rack', 'library-ladder', 'globe', 'floor-lamp', 'plant'],
          count: [2, 4],
        },
        { kinds: ['reading-table'], count: [1, 1] },
        { kinds: ['armchair', 'carrel', 'circulation-desk', 'book-cart', 'bench'], count: [1, 3] },
        { kinds: ['painting', 'map', 'quiet-sign', 'wall-shelf', 'clock'], count: [1, 3] },
      ],
    },
  ],
  states: ['empty'],
  propLook: { empty: 'idle' },
  curtains: { empty: 'open' },
  shade: { empty: { day: 0, night: 0 } },
};
