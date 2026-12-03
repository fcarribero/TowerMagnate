import { randomBytes, randomInt } from 'node:crypto';
import type pg from 'pg';

/** Saves kept per v2 tower. The older ones are only there for manual recovery. */
export const KEPT_SAVES = 3;

const SEED_LIMIT = 2 ** 32;
const LATEST_FIRST = 'saved_at desc, id desc';

export interface SaveInfo {
  schemaVersion: number;
  savedAt: string;
  bytes: number;
}

export interface PlayStart {
  token: string;
  seed: number;
  save: SaveInfo | null;
}

export interface StoredSave {
  schemaVersion: number;
  savedAt: string;
  bytes: Buffer;
}

export type LatestSave = StoredSave | 'noTower' | 'noSave';

/** A stored save gives the savedAt it was stored with, in the format GET and play report. */
export type StoreOutcome = { savedAt: string } | 'stale' | 'noTower';

/**
 * Creates the user's v2 tower with a random seed on first use, then issues a new play token,
 * which makes every earlier token stale. Returns the token, the seed and the latest save.
 */
export async function startPlay(pool: pg.Pool, userId: number): Promise<PlayStart> {
  const token = randomBytes(32).toString('base64url');
  const upserted = await pool.query<{ seed: string }>(
    `insert into towers_v2 (user_id, seed, play_token) values ($1, $2, $3)
     on conflict (user_id) do update set play_token = excluded.play_token
     returning seed`,
    [userId, randomSeed(), token],
  );
  const seed = Number(firstRow(upserted, 'Starting a v2 play').seed);
  const latest = await pool.query<{ schema_version: number; saved_at: Date; bytes: number }>(
    `select schema_version, saved_at, octet_length(save_gz) as bytes
     from tower_saves_v2 where user_id = $1 order by ${LATEST_FIRST} limit 1`,
    [userId],
  );
  const row = latest.rows[0];
  const save = row
    ? { schemaVersion: row.schema_version, savedAt: row.saved_at.toISOString(), bytes: row.bytes }
    : null;
  return { token, seed, save };
}

/** The latest save of the user's v2 tower, byte for byte as uploaded. */
export async function loadLatestSave(pool: pg.Pool, userId: number): Promise<LatestSave> {
  const result = await pool.query<{
    schema_version: number | null;
    saved_at: Date | null;
    save_gz: Buffer | null;
  }>(
    `select latest.schema_version, latest.saved_at, latest.save_gz
     from towers_v2
     left join lateral (
       select schema_version, saved_at, save_gz from tower_saves_v2
       where tower_saves_v2.user_id = towers_v2.user_id
       order by ${LATEST_FIRST} limit 1
     ) as latest on true
     where towers_v2.user_id = $1`,
    [userId],
  );
  const row = result.rows[0];
  if (!row) {
    return 'noTower';
  }
  if (row.save_gz === null || row.schema_version === null || row.saved_at === null) {
    return 'noSave';
  }
  return {
    schemaVersion: row.schema_version,
    savedAt: row.saved_at.toISOString(),
    bytes: row.save_gz,
  };
}

/**
 * The tower's current play token: null when none is issued, undefined when the user has no
 * v2 tower. Read without a lock, so a stale upload is turned away before its body is unzipped.
 */
export async function currentPlayToken(
  pool: pg.Pool,
  userId: number,
): Promise<string | null | undefined> {
  const result = await pool.query<{ play_token: string | null }>(
    'select play_token from towers_v2 where user_id = $1',
    [userId],
  );
  return result.rows[0]?.play_token;
}

/**
 * Stores a save when the token is still the tower's current one, checked under a row lock,
 * and drops all but the KEPT_SAVES newest saves.
 */
export async function storeSave(
  pool: pg.Pool,
  userId: number,
  token: string,
  schemaVersion: number,
  gzipped: Buffer,
): Promise<StoreOutcome> {
  return inTransaction(pool, async (client) => {
    const locked = await client.query<{ play_token: string | null }>(
      'select play_token from towers_v2 where user_id = $1 for update',
      [userId],
    );
    const tower = locked.rows[0];
    if (!tower) {
      return 'noTower';
    }
    if (tower.play_token === null || tower.play_token !== token) {
      return 'stale';
    }
    const inserted = await client.query<{ saved_at: Date }>(
      'insert into tower_saves_v2 (user_id, schema_version, save_gz) values ($1, $2, $3) returning saved_at',
      [userId, schemaVersion, gzipped],
    );
    await client.query(
      `delete from tower_saves_v2 where user_id = $1 and id not in (
         select id from tower_saves_v2 where user_id = $1 order by ${LATEST_FIRST} limit $2
       )`,
      [userId, KEPT_SAVES],
    );
    return { savedAt: firstRow(inserted, 'Storing a v2 save').saved_at.toISOString() };
  });
}

/**
 * Deletes every save of the v2 tower, picks a new seed and clears the play token.
 * Returns the new seed, or undefined when the user has no v2 tower.
 */
export async function resetTower(pool: pg.Pool, userId: number): Promise<number | undefined> {
  return inTransaction(pool, async (client) => {
    const locked = await client.query<{ seed: string }>(
      'select seed from towers_v2 where user_id = $1 for update',
      [userId],
    );
    const tower = locked.rows[0];
    if (!tower) {
      return undefined;
    }
    const seed = randomSeedOtherThan(Number(tower.seed));
    await client.query('delete from tower_saves_v2 where user_id = $1', [userId]);
    await client.query(
      'update towers_v2 set seed = $2, play_token = null, created_at = now() where user_id = $1',
      [userId, seed],
    );
    return seed;
  });
}

function firstRow<T>(result: pg.QueryResult<T & pg.QueryResultRow>, action: string): T {
  const row = result.rows[0];
  if (!row) {
    throw new Error(`${action} returned no row`);
  }
  return row;
}

function randomSeed(): number {
  return randomInt(SEED_LIMIT);
}

function randomSeedOtherThan(previous: number): number {
  let seed = randomSeed();
  while (seed === previous) {
    seed = randomSeed();
  }
  return seed;
}

async function inTransaction<T>(
  pool: pg.Pool,
  work: (client: pg.PoolClient) => Promise<T>,
): Promise<T> {
  const client = await pool.connect();
  try {
    await client.query('begin');
    const result = await work(client);
    await client.query('commit');
    return result;
  } catch (error) {
    await client.query('rollback');
    throw error;
  } finally {
    client.release();
  }
}
