import type { InteriorKind, InteriorSpec } from './types';

/**
 * Coworking: a modern shared workspace with desks, a coffee bar, a phone booth and a few
 * things on the wall. The unit is always open and lit, so it has one state and every prop has
 * only the idle look. Props are drawn by tools/art/src/groups/coworking.mjs; the windows match
 * the bare room in tools/art/src/units/amenities.mjs. Members walk in as people; no prop draws one.
 */

export type CoworkingState = 'empty';

const kind = (
  entry: Omit<InteriorKind, 'weight' | 'max'> & Partial<InteriorKind>,
): InteriorKind => ({ weight: 2, max: 1, ...entry });

const CATALOG: readonly InteriorKind[] = [
  // Layer 1: the middle of the room.
  kind({ kind: 'shared-desk', layer: 1, mount: 'floor', role: 'functional', width: 28, height: 11, flip: true, weight: 3 }),
  kind({ kind: 'hot-desk', layer: 1, mount: 'floor', role: 'functional', width: 14, height: 11, flip: true, max: 2 }),
  kind({ kind: 'standing-desk', layer: 1, mount: 'floor', role: 'functional', width: 12, height: 12, flip: true }),
  kind({ kind: 'beanbag-a', layer: 1, mount: 'floor', role: 'decor', width: 10, height: 7 }),
  kind({ kind: 'beanbag-b', layer: 1, mount: 'floor', role: 'decor', width: 10, height: 7 }),
  kind({ kind: 'meeting-table', layer: 1, mount: 'floor', role: 'functional', width: 18, height: 11 }),
  kind({ kind: 'sofa', layer: 1, mount: 'floor', role: 'decor', width: 20, height: 10, flip: true }),
  kind({ kind: 'coffee-table', layer: 1, mount: 'floor', role: 'decor', width: 12, height: 6 }),

  // Layer 0: against the wall, on the floor.
  kind({ kind: 'phone-booth', layer: 0, mount: 'floor', role: 'functional', width: 12, height: 22 }),
  kind({ kind: 'coffee-bar', layer: 0, mount: 'floor', role: 'functional', width: 20, height: 14, weight: 3 }),
  kind({ kind: 'printer-station', layer: 0, mount: 'floor', role: 'functional', width: 12, height: 12 }),
  kind({ kind: 'lockers', layer: 0, mount: 'floor', role: 'functional', width: 14, height: 20 }),
  kind({ kind: 'tall-plant', layer: 0, mount: 'floor', role: 'decor', width: 8, height: 20, max: 2 }),
  kind({ kind: 'bookshelf', layer: 0, mount: 'floor', role: 'functional', width: 14, height: 20 }),
  kind({ kind: 'bike-rack', layer: 0, mount: 'floor', role: 'decor', width: 16, height: 12 }),
  kind({ kind: 'fridge', layer: 0, mount: 'floor', role: 'functional', width: 8, height: 18 }),

  // Layer 0: hung on the wall.
  kind({ kind: 'whiteboard', layer: 0, mount: 'wall', role: 'functional', width: 16, height: 10 }),
  kind({ kind: 'neon-sign', layer: 0, mount: 'wall', role: 'decor', width: 12, height: 6 }),
  kind({ kind: 'screen', layer: 0, mount: 'wall', role: 'functional', width: 14, height: 8 }),
  kind({ kind: 'wall-shelf', layer: 0, mount: 'wall', role: 'decor', width: 12, height: 6, max: 2 }),
  kind({ kind: 'clock', layer: 0, mount: 'wall', role: 'decor', width: 6, height: 6 }),
];

export const COWORKING_INTERIOR: InteriorSpec<CoworkingState> = {
  unitType: 'coworking',
  group: 'coworking',
  baseSprite: 'units/coworking/empty_day',
  room: { width: 96, height: 32, backFloorRow: 26, frontFloorRow: 28, eyeLine: 9, wallTop: 3 },
  windows: [
    { left: 14, top: 4, width: 16, height: 8 },
    { left: 66, top: 4, width: 16, height: 8 },
  ],
  zones: [{ id: 'room', left: 2, right: 93 }],
  catalog: CATALOG,
  templates: [
    {
      id: 'random',
      name: 'Random',
      fixed: [],
      rolls: [
        { kinds: ['shared-desk', 'meeting-table', 'sofa'], count: [1, 2] },
        { kinds: ['hot-desk', 'standing-desk', 'beanbag-a', 'beanbag-b', 'coffee-table'], count: [1, 3] },
        {
          kinds: [
            'phone-booth',
            'coffee-bar',
            'printer-station',
            'lockers',
            'tall-plant',
            'bookshelf',
            'bike-rack',
            'fridge',
          ],
          count: [2, 4],
        },
        { kinds: ['whiteboard', 'neon-sign', 'screen', 'wall-shelf', 'clock'], count: [2, 3] },
      ],
    },
  ],
  states: ['empty'],
  propLook: { empty: 'idle' },
  curtains: { empty: 'open' },
  shade: { empty: { day: 0, night: 0 } },
};
