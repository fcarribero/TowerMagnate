import { TOWER_LAYOUT, type Level } from '@tower-magnate/shared';
import { LOWEST_LEVEL, WORLD_WIDTH } from './levels';
import { FLOOR_HEIGHT, TILE_WIDTH, TOWER_WIDTH_TILES } from './metrics';
import {
  LOBBY_KINDS,
  MAIN_LOBBY_END_MARGIN_TILES,
  planLobbyPictures,
  planLobbyProps,
} from './lobbyPlan';
import { planRooftopProps } from './rooftopPlan';

export type TimeOfDay = 'day' | 'night';

/** A structure sprite id without its time, such as `floor` or `lobby-2-wall`. */
export type StructureSubject = string;

/**
 * One thing to draw in a level row, in zoom 1 pixels from the row's top-left
 * corner. A piece with `width` repeats its sprite sideways to fill it.
 */
export interface StructurePiece {
  subject: StructureSubject;
  x: number;
  y: number;
  width?: number;
  /** The sprite stands on `y` instead of hanging from it. */
  anchorBottom?: boolean;
}

/** Subjects with this prefix are sprites of the rooftop atlas, not the structure atlas. */
export const ROOFTOP_SUBJECT_PREFIX = 'rooftop/';

/** Subjects with this prefix are sprites of the lobby atlas, not the structure atlas. */
export const LOBBY_SUBJECT_PREFIX = 'lobby/';

export type LobbyHeight = 1 | 2 | 3;

export interface StructureSource {
  row(level: Level): string | undefined;
  mainLobbyHeight: LobbyHeight | null;
  /** Cells under a placed unit; floor and basement are not drawn there. */
  covered?(level: Level): string | undefined;
}

const EDGE_WIDTH = 3;
const SLAB_HEIGHT = 3;
/** Height of the bottom edge of a wall picture over the lobby floor, above the wainscot. */
const PICTURE_BOTTOM_ABOVE_FLOOR = 10;
/** Width in tiles of the door sprite at each end of the main lobby. */
const DOOR_TILES = 2;
const ROOF_HEIGHT = 4;
/** How far the exterior wall rises above the roof, about the waist of a person. */
const PARAPET_HEIGHT = 8;
const COLUMN_EVERY_TILES = 4;
const MAX_LOBBY_HEIGHT = 3;
const SUBWAY_LEVEL = -TOWER_LAYOUT.subwayTunnelBasement;
const MAIN_LOBBY_LEVEL = TOWER_LAYOUT.mainLobbyFloor;
const SKY_LOBBY_LEVELS: readonly number[] = TOWER_LAYOUT.skyLobbyFloors;

interface Run {
  cell: string;
  from: number;
  to: number;
}

/** Unbuilt soil subject for a basement level: one picture per level, S1 to S9, that blends into the next. */
export function soilSubject(level: Level): StructureSubject {
  return `soil-${Math.min(Math.max(-level, 1), 9)}`;
}

/** Everything drawn in one level row. Level 0 does not exist and gets nothing. */
export function planStructureRow(level: Level, source: StructureSource): StructurePiece[] {
  if (level === 0 || level < LOWEST_LEVEL) {
    return [];
  }
  if (level === SUBWAY_LEVEL) {
    return planSubwayTunnel();
  }
  if (level < 0) {
    return planBasement(level, source.row(level), source.covered?.(level));
  }
  return planAboveGround(level, source);
}

/** The levels whose drawing depends on `level`'s row: itself, the roof below it and the lobby under it. */
export function levelsAffectedBy(level: Level): Level[] {
  const affected = [level];
  const below = level === 1 ? -1 : level - 1;
  if (below >= LOWEST_LEVEL && below > 0) {
    affected.push(below);
  }
  if (level > MAIN_LOBBY_LEVEL && level <= MAIN_LOBBY_LEVEL + MAX_LOBBY_HEIGHT) {
    affected.push(MAIN_LOBBY_LEVEL);
  }
  if (level === MAIN_LOBBY_LEVEL) {
    affected.push(MAIN_LOBBY_LEVEL + 1, MAIN_LOBBY_LEVEL + 2);
  }
  return [...new Set(affected)];
}

function planSubwayTunnel(): StructurePiece[] {
  const pieces: StructurePiece[] = [{ subject: 'subway-tunnel', x: 0, y: 0, width: WORLD_WIDTH }];
  for (
    let column = COLUMN_EVERY_TILES;
    column < TOWER_WIDTH_TILES - 1;
    column += COLUMN_EVERY_TILES
  ) {
    pieces.push({ subject: 'subway-tunnel-lamp', x: column * TILE_WIDTH, y: 0 });
  }
  pieces.push({ subject: 'subway-tunnel-edge-left', x: 0, y: 0 });
  pieces.push({
    subject: 'subway-tunnel-edge-right',
    x: (TOWER_WIDTH_TILES - 1) * TILE_WIDTH,
    y: 0,
  });
  return pieces;
}

function planBasement(
  level: Level,
  row: string | undefined,
  covered: string | undefined,
): StructurePiece[] {
  const pieces: StructurePiece[] = [
    { subject: soilSubject(level), x: 0, y: 0, width: WORLD_WIDTH },
  ];
  for (const run of builtRuns(row)) {
    pieces.push(
      ...bareRun(
        run.cell === 'r' ? 'ruins' : 'basement',
        run,
        run.cell === 'r' ? undefined : covered,
      ),
    );
    pieces.push({ subject: 'basement-edge-left', x: run.from * TILE_WIDTH - EDGE_WIDTH, y: 0 });
    pieces.push({ subject: 'basement-edge-right', x: (run.to + 1) * TILE_WIDTH, y: 0 });
  }
  return pieces;
}

function planAboveGround(level: Level, source: StructureSource): StructurePiece[] {
  const row = drawnRow(level, source);
  if (row === undefined) {
    return [];
  }
  const pieces: StructurePiece[] = [];
  for (const run of builtRuns(row)) {
    pieces.push(
      ...(run.cell === 'l'
        ? lobbyRun(level, run, source)
        : bareRun(
            floorSubject(run.cell),
            run,
            run.cell === 'r' ? undefined : source.covered?.(level),
          )),
    );
  }
  for (const run of runsWhere([...row].map(isBuilt))) {
    pieces.push({ subject: 'edge-left', x: run.from * TILE_WIDTH - EDGE_WIDTH, y: 0 });
    pieces.push({ subject: 'edge-right', x: (run.to + 1) * TILE_WIDTH, y: 0 });
  }
  pieces.push(...roofs(level, row, source));
  return pieces;
}

/**
 * The row as this level draws it. The upper rows of a tall main lobby are
 * drawn by the level 1 sprite, so their lobby cells count as empty here. So do
 * the cells under a rooftop unit: it is an open deck on the roof, with no walls,
 * roof or roof props of the floor around it.
 */
function drawnRow(level: Level, source: StructureSource): string | undefined {
  const built = source.row(level);
  const covered = source.covered?.(level);
  const row =
    built === undefined || covered === undefined || !covered.includes('o')
      ? built
      : [...built].map((cell, column) => (covered[column] === 'o' ? '.' : cell)).join('');
  const height = source.mainLobbyHeight ?? 1;
  if (row === undefined || level <= MAIN_LOBBY_LEVEL || level >= MAIN_LOBBY_LEVEL + height) {
    return row;
  }
  const lobbyRow = source.row(MAIN_LOBBY_LEVEL) ?? '';
  return [...row]
    .map((cell, column) => (cell === 'l' && lobbyRow[column] === 'l' ? '.' : cell))
    .join('');
}

function lobbyRun(level: Level, run: Run, source: StructureSource): StructurePiece[] {
  if (level === MAIN_LOBBY_LEVEL) {
    const height = source.mainLobbyHeight ?? 1;
    return [
      ...wallRun(`lobby-${height}`, run, FLOOR_HEIGHT - height * FLOOR_HEIGHT),
      ...lobbyDoors(run),
      ...lobbyProps(level, run, MAIN_LOBBY_END_MARGIN_TILES),
      ...lobbyPictures(level, run, MAIN_LOBBY_END_MARGIN_TILES),
    ];
  }
  if (SKY_LOBBY_LEVELS.includes(level)) {
    return [
      tiledRun('sky-lobby', run),
      ...lobbyProps(level, run, undefined, LOBBY_KINDS.filter((kind) => kind.sky === true)),
    ];
  }
  return [
    ...wallRun('lobby-1', run, 0),
    ...lobbyProps(level, run),
    ...lobbyPictures(level, run),
  ];
}

/** Props stand on the floor line of the bottom row, where the doors stand. */
function lobbyProps(
  level: Level,
  run: Run,
  endMargin?: number,
  kinds?: typeof LOBBY_KINDS,
): StructurePiece[] {
  return planLobbyProps(level, run, { endMargin, kinds }).map((prop) => ({
    subject: `${LOBBY_SUBJECT_PREFIX}${prop.kind}`,
    x: prop.column * TILE_WIDTH,
    y: FLOOR_HEIGHT - SLAB_HEIGHT,
    anchorBottom: true,
  }));
}

/** Pictures hang on the wall with their bottom edge above the wainscot. */
function lobbyPictures(level: Level, run: Run, endMargin?: number): StructurePiece[] {
  return planLobbyPictures(level, run, { endMargin }).map((picture) => ({
    subject: `${LOBBY_SUBJECT_PREFIX}${picture.kind}`,
    x: picture.column * TILE_WIDTH,
    y: FLOOR_HEIGHT - SLAB_HEIGHT - PICTURE_BOTTOM_ABOVE_FLOOR,
    anchorBottom: true,
  }));
}

/** A building door at each end of a main lobby run wide enough for two. */
function lobbyDoors(run: Run): StructurePiece[] {
  if (run.to - run.from + 1 < 2 * DOOR_TILES + 2) {
    return [];
  }
  const y = FLOOR_HEIGHT - SLAB_HEIGHT;
  return [
    { subject: 'lobby-door-left', x: run.from * TILE_WIDTH, y, anchorBottom: true },
    { subject: 'lobby-door-right', x: (run.to + 1 - DOOR_TILES) * TILE_WIDTH, y, anchorBottom: true },
  ];
}

/** The solid lobby wall along a run; lobbies have no windows. */
function wallRun(subject: StructureSubject, run: Run, y: number): StructurePiece[] {
  return [tiledRun(`${subject}-wall`, run, y)];
}

/** A run without the cells that a unit covers; its sprite brings its own floor. */
function bareRun(
  subject: StructureSubject,
  run: { from: number; to: number },
  covered: string | undefined,
): StructurePiece[] {
  if (covered === undefined) {
    return [tiledRun(subject, run)];
  }
  const open: boolean[] = [];
  for (let column = run.from; column <= run.to; column += 1) {
    open.push(covered[column] !== 'u');
  }
  return runsWhere(open).map((piece) =>
    tiledRun(subject, { from: run.from + piece.from, to: run.from + piece.to }),
  );
}

function tiledRun(
  subject: StructureSubject,
  run: { from: number; to: number },
  y = 0,
): StructurePiece {
  return { subject, x: run.from * TILE_WIDTH, y, width: (run.to - run.from + 1) * TILE_WIDTH };
}

/** A parapet sits on every drawn column whose cell above is empty. */
function roofs(level: Level, row: string, source: StructureSource): StructurePiece[] {
  const topLevel = roofLevelAbove(level, row, source);
  const above = source.row(topLevel) ?? '';
  const exposed = [...row].map((cell, column) => isBuilt(cell) && !isBuilt(above[column] ?? '.'));
  const y = (level + 1 - topLevel) * FLOOR_HEIGHT - ROOF_HEIGHT;
  const pieces: StructurePiece[] = [];
  for (const run of runsWhere(exposed)) {
    pieces.push(tiledRun('roof', run, y));
    pieces.push({ subject: 'roof-left', x: run.from * TILE_WIDTH - EDGE_WIDTH, y });
    pieces.push({ subject: 'roof-right', x: (run.to + 1) * TILE_WIDTH, y });
    // Only an outer wall rises: where the row goes on past the run, a taller part stands there.
    if (!isBuilt(row[run.from - 1] ?? '.')) {
      pieces.push({
        subject: 'parapet-left',
        x: run.from * TILE_WIDTH - EDGE_WIDTH,
        y: y - PARAPET_HEIGHT,
      });
    }
    if (!isBuilt(row[run.to + 1] ?? '.')) {
      pieces.push({
        subject: 'parapet-right',
        x: (run.to + 1) * TILE_WIDTH,
        y: y - PARAPET_HEIGHT,
      });
    }
  }
  pieces.push(...rooftopProps(level, row, above, y));
  return pieces;
}

/** Props stand on the parapet of every free roof span; ruins get none. */
function rooftopProps(level: Level, row: string, above: string, roofY: number): StructurePiece[] {
  const free = [...row].map(
    (cell, column) => isBuilt(cell) && cell !== 'r' && !isBuilt(above[column] ?? '.'),
  );
  const pieces: StructurePiece[] = [];
  for (const run of runsWhere(free)) {
    for (const prop of planRooftopProps(level, run)) {
      pieces.push({
        subject: `${ROOFTOP_SUBJECT_PREFIX}${prop.kind}`,
        x: prop.column * TILE_WIDTH,
        y: roofY,
        anchorBottom: true,
      });
    }
  }
  return pieces;
}

/** The level just above the drawn top of this row; a tall main lobby reaches higher. */
function roofLevelAbove(level: Level, row: string, source: StructureSource): Level {
  if (level === MAIN_LOBBY_LEVEL && row.includes('l')) {
    return MAIN_LOBBY_LEVEL + (source.mainLobbyHeight ?? 1);
  }
  return level + 1;
}

function floorSubject(cell: string): StructureSubject {
  return cell === 'r' ? 'ruins' : 'floor';
}

function isBuilt(cell: string): boolean {
  return cell !== '.';
}

function builtRuns(row: string | undefined): Run[] {
  if (row === undefined) {
    return [];
  }
  const runs: Run[] = [];
  let column = 0;
  while (column < row.length) {
    const cell = row[column] as string;
    let end = column;
    while (row[end + 1] === cell) {
      end += 1;
    }
    if (isBuilt(cell)) {
      runs.push({ cell, from: column, to: end });
    }
    column = end + 1;
  }
  return runs;
}

function runsWhere(flags: readonly boolean[]): { from: number; to: number }[] {
  const runs: { from: number; to: number }[] = [];
  let start = -1;
  for (let column = 0; column <= flags.length; column += 1) {
    const on = flags[column] === true;
    if (on && start < 0) {
      start = column;
    } else if (!on && start >= 0) {
      runs.push({ from: start, to: column - 1 });
      start = -1;
    }
  }
  return runs;
}
