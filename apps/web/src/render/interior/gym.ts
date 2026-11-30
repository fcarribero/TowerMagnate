import type { InteriorKind, InteriorSpec } from './types';

/**
 * Gym: a fitness room with machines and benches in the middle, racks and shelves against the
 * wall, and a mirror, a TV and posters on it. Always open and lit. Props are drawn by
 * tools/art/src/groups/gym.mjs. Each unit stores its own seed, like offices. Members walk in as
 * people; no prop draws one.
 */

export type GymState = 'empty';

const kind = (
  entry: Omit<InteriorKind, 'weight' | 'max'> & Partial<InteriorKind>,
): InteriorKind => ({ weight: 2, max: 1, ...entry });

const CATALOG: readonly InteriorKind[] = [
  // Layer 1: the middle of the room.
  kind({
    kind: 'treadmill',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 20,
    height: 13,
    flip: true,
    weight: 3,
    max: 2,
  }),
  kind({
    kind: 'exercise-bike',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 12,
    height: 12,
    flip: true,
    weight: 3,
    max: 2,
  }),
  kind({
    kind: 'weight-bench',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 18,
    height: 10,
    flip: true,
  }),
  kind({
    kind: 'rowing-machine',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 22,
    height: 6,
    flip: true,
  }),
  kind({
    kind: 'elliptical',
    layer: 1,
    mount: 'floor',
    role: 'functional',
    width: 16,
    height: 14,
    flip: true,
    max: 2,
  }),
  kind({ kind: 'yoga-mat', layer: 1, mount: 'floor', role: 'decor', width: 16, height: 3, max: 2 }),
  kind({
    kind: 'kettlebells',
    layer: 1,
    mount: 'floor',
    role: 'decor',
    width: 10,
    height: 5,
    max: 2,
  }),
  kind({ kind: 'plyo-box', layer: 1, mount: 'floor', role: 'decor', width: 8, height: 6, max: 2 }),

  // Layer 0: against the wall, on the floor.
  kind({
    kind: 'squat-rack',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 14,
    height: 22,
  }),
  kind({
    kind: 'cable-machine',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 12,
    height: 20,
  }),
  kind({ kind: 'wall-bars', layer: 0, mount: 'floor', role: 'decor', width: 10, height: 20 }),
  kind({
    kind: 'lockers',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 15,
    height: 20,
  }),
  kind({
    kind: 'dumbbell-rack',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 18,
    height: 10,
    weight: 3,
    max: 2,
  }),
  kind({
    kind: 'water-cooler',
    layer: 0,
    mount: 'floor',
    role: 'functional',
    width: 5,
    height: 12,
  }),
  kind({ kind: 'plate-tree', layer: 0, mount: 'floor', role: 'decor', width: 8, height: 11 }),
  kind({ kind: 'ball-rack', layer: 0, mount: 'floor', role: 'decor', width: 12, height: 8 }),

  // Layer 0: hung on the wall.
  kind({
    kind: 'mirror',
    layer: 0,
    mount: 'wall',
    role: 'decor',
    width: 20,
    height: 10,
    weight: 3,
    max: 2,
  }),
  kind({ kind: 'tv', layer: 0, mount: 'wall', role: 'decor', width: 12, height: 7 }),
  kind({ kind: 'poster', layer: 0, mount: 'wall', role: 'decor', width: 8, height: 10, max: 2 }),
  kind({
    kind: 'workout-board',
    layer: 0,
    mount: 'wall',
    role: 'functional',
    width: 14,
    height: 9,
  }),
  kind({ kind: 'clock', layer: 0, mount: 'wall', role: 'decor', width: 6, height: 6 }),
];

export const GYM_INTERIOR: InteriorSpec<GymState> = {
  unitType: 'gym',
  group: 'gym',
  baseSprite: 'units/gym/empty_day',
  room: { width: 120, height: 32, backFloorRow: 26, frontFloorRow: 28, eyeLine: 9, wallTop: 3 },
  windows: [
    { left: 18, top: 4, width: 24, height: 8 },
    { left: 78, top: 4, width: 24, height: 8 },
  ],
  zones: [{ id: 'room', left: 2, right: 117 }],
  catalog: CATALOG,
  templates: [
    {
      id: 'random',
      name: 'Random',
      fixed: [],
      rolls: [
        { kinds: ['squat-rack', 'cable-machine', 'wall-bars', 'lockers'], count: [1, 3] },
        { kinds: ['dumbbell-rack', 'water-cooler', 'plate-tree', 'ball-rack'], count: [1, 3] },
        { kinds: ['treadmill', 'exercise-bike', 'elliptical', 'rowing-machine'], count: [2, 4] },
        { kinds: ['weight-bench', 'yoga-mat', 'kettlebells', 'plyo-box'], count: [1, 3] },
        { kinds: ['mirror', 'tv', 'poster', 'workout-board', 'clock'], count: [2, 3] },
      ],
    },
  ],
  states: ['empty'],
  propLook: { empty: 'idle' },
  curtains: { empty: 'open' },
  shade: { empty: { day: 0, night: 0 } },
};
