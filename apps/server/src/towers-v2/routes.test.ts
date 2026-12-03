import { randomBytes } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import { gzipSync } from 'node:zlib';
import type { FastifyInstance, LightMyRequestResponse } from 'fastify';
import pg from 'pg';
import { afterAll, beforeAll, describe, expect, it } from 'vitest';
import { buildApp } from '../app';
import { startTestDatabase, type TestDatabase } from '../testing/database';
import { createPlayer } from '../testing/tower-rows';
import { MAX_SAVE_BYTES } from './routes';

const PASSWORD = 'torre-alta-1';
const FIXTURE_URL = new URL('./fixtures/engine-cs-new-tower.save.gz', import.meta.url);

/** Any JSON text will do: the server never reads the save. */
function saveOf(step: number): Buffer {
  return gzipSync(JSON.stringify({ schemaVersion: 1, step, units: {} }));
}

interface PlayBody {
  token: string;
  seed: number;
  save: { schemaVersion: number; savedAt: string; bytes: number } | null;
}

describe('v2 tower routes', () => {
  let database: TestDatabase;
  let pool: pg.Pool;
  let app: FastifyInstance;
  let userCount = 0;

  beforeAll(async () => {
    database = await startTestDatabase({ migrate: true });
    pool = new pg.Pool({ connectionString: database.url });
    app = buildApp({ version: 'test', databaseUrl: database.url, authAttemptsPerMinute: 1000 });
  });

  afterAll(async () => {
    await app?.close();
    await pool?.end();
    await database?.stop();
  });

  /** Registers a user in token mode and returns its `Authorization` header value. */
  async function newPlayer(): Promise<string> {
    userCount += 1;
    const response = await app.inject({
      method: 'POST',
      url: '/api/auth/register',
      payload: { username: `unity${userCount}`, password: PASSWORD },
      headers: { 'x-session-mode': 'token' },
    });
    const token = response.json<{ token?: string }>().token;
    if (!token) {
      throw new Error('Register in token mode did not return a token');
    }
    return `Bearer ${token}`;
  }

  function auth(authorization?: string): Record<string, string> {
    return authorization ? { authorization } : {};
  }

  function play(authorization?: string) {
    return app.inject({ method: 'POST', url: '/api/v2/tower/play', headers: auth(authorization) });
  }

  async function playBody(authorization: string): Promise<PlayBody> {
    const response = await play(authorization);
    expect(response.statusCode).toBe(200);
    return response.json<PlayBody>();
  }

  function getSave(authorization?: string) {
    return app.inject({ method: 'GET', url: '/api/v2/tower/save', headers: auth(authorization) });
  }

  function putSave(
    authorization: string | undefined,
    payload: Buffer | undefined,
    headers: Record<string, string | undefined>,
  ) {
    const defined = Object.fromEntries(
      Object.entries(headers).filter((entry): entry is [string, string] => entry[1] !== undefined),
    );
    return app.inject({
      method: 'PUT',
      url: '/api/v2/tower/save',
      payload,
      headers: { 'content-type': 'application/octet-stream', ...auth(authorization), ...defined },
    });
  }

  function put(authorization: string, token: string, payload: Buffer) {
    return putSave(authorization, payload, {
      'x-play-token': token,
      'x-save-schema-version': '1',
    });
  }

  function reset(authorization?: string, payload?: object) {
    return app.inject({
      method: 'POST',
      url: '/api/v2/tower/reset',
      payload,
      headers: auth(authorization),
    });
  }

  async function userIdOf(authorization: string): Promise<number> {
    const response = await app.inject({
      method: 'GET',
      url: '/api/auth/me',
      headers: { authorization },
    });
    return response.json<{ user: { id: number } }>().user.id;
  }

  async function savesOf(userId: number): Promise<Buffer[]> {
    const result = await pool.query<{ save_gz: Buffer }>(
      'select save_gz from tower_saves_v2 where user_id = $1 order by saved_at, id',
      [userId],
    );
    return result.rows.map((row) => row.save_gz);
  }

  function expectError(response: LightMyRequestResponse, status: number, code: string): void {
    expect(response.statusCode).toBe(status);
    const body = response.json<{ error: unknown; code: unknown }>();
    expect(body).toEqual({ error: expect.any(String), code });
    expect(body.error).not.toBe('');
  }

  describe('without a session', () => {
    it.each([
      ['POST play', () => play()],
      ['GET save', () => getSave()],
      ['PUT save', () => putSave(undefined, saveOf(1), { 'x-play-token': 'x' })],
      ['POST reset', () => reset(undefined, { confirm: true })],
      ['POST play with an unknown bearer', () => play('Bearer not-a-real-token')],
    ])('%s answers 401 notLoggedIn', async (_name, call) => {
      expectError(await call(), 401, 'notLoggedIn');
    });

    it('a bad bearer is 401 even with a valid cookie next to it', async () => {
      const player = await createPlayer(pool);
      const response = await app.inject({
        method: 'POST',
        url: '/api/v2/tower/play',
        headers: { cookie: player.cookie, authorization: 'Basic abc' },
      });
      expectError(response, 401, 'notLoggedIn');
    });
  });

  describe('play', () => {
    it('creates the tower on first use and returns save null', async () => {
      const player = await newPlayer();

      const body = await playBody(player);

      expect(body).toEqual({
        token: expect.stringMatching(/^[A-Za-z0-9_-]{43}$/),
        seed: expect.any(Number),
        save: null,
      });
      expect(Number.isInteger(body.seed)).toBe(true);
      expect(body.seed).toBeGreaterThanOrEqual(0);
      expect(body.seed).toBeLessThan(2 ** 32);
      const rows = await pool.query('select seed from towers_v2 where user_id = $1', [
        await userIdOf(player),
      ]);
      expect(rows.rows.map((row) => Number(row.seed))).toEqual([body.seed]);
    });

    it('keeps the seed on later plays and returns a new token each time', async () => {
      const player = await newPlayer();

      const first = await playBody(player);
      const second = await playBody(player);

      expect(second.seed).toBe(first.seed);
      expect(second.token).not.toBe(first.token);
      expectError(await put(player, first.token, saveOf(1)), 409, 'staleToken');
      expect((await put(player, second.token, saveOf(1))).statusCode).toBe(204);
    });

    it('describes the latest save', async () => {
      const player = await newPlayer();
      const { token } = await playBody(player);
      const bytes = saveOf(700);
      await put(player, token, bytes);

      const body = await playBody(player);

      expect(body.save).toEqual({
        schemaVersion: 1,
        savedAt: expect.any(String),
        bytes: bytes.length,
      });
      expect(new Date(body.save?.savedAt ?? '').toISOString()).toBe(body.save?.savedAt);
    });

    it('works with the cookie session too', async () => {
      const player = await createPlayer(pool);
      const response = await app.inject({
        method: 'POST',
        url: '/api/v2/tower/play',
        headers: { cookie: player.cookie },
      });
      expect(response.statusCode).toBe(200);
    });
  });

  describe('save', () => {
    it('stores an upload and GET returns the same bytes and headers', async () => {
      const player = await newPlayer();
      const { token } = await playBody(player);
      const bytes = saveOf(1_234);

      expect((await put(player, token, bytes)).statusCode).toBe(204);
      const response = await getSave(player);

      expect(response.statusCode).toBe(200);
      expect(response.headers['content-type']).toBe('application/octet-stream');
      expect(response.headers['content-encoding']).toBeUndefined();
      expect(response.headers['x-save-schema-version']).toBe('1');
      const savedAt = String(response.headers['x-saved-at']);
      expect(new Date(savedAt).toISOString()).toBe(savedAt);
      expect(Buffer.compare(response.rawPayload, bytes)).toBe(0);
    });

    it('answers the upload with x-saved-at, the savedAt that GET and play report for it', async () => {
      const player = await newPlayer();
      const { token } = await playBody(player);

      const response = await put(player, token, saveOf(42));

      expect(response.statusCode).toBe(204);
      const savedAt = String(response.headers['x-saved-at']);
      expect(new Date(savedAt).toISOString()).toBe(savedAt);
      expect((await getSave(player)).headers['x-saved-at']).toBe(savedAt);
      expect((await playBody(player)).save?.savedAt).toBe(savedAt);
    });

    it('accepts a save made by the C# EngineApi and returns it byte for byte', async () => {
      const fixture = await readFile(FIXTURE_URL);
      expect(fixture.subarray(0, 2)).toEqual(Buffer.from([0x1f, 0x8b]));
      expect(fixture.length).toBeLessThanOrEqual(MAX_SAVE_BYTES);
      const player = await newPlayer();
      const { token } = await playBody(player);

      expect((await put(player, token, fixture)).statusCode).toBe(204);
      const response = await getSave(player);

      expect(Buffer.compare(response.rawPayload, fixture)).toBe(0);
    });

    it('keeps the 3 newest saves and drops the oldest', async () => {
      const player = await newPlayer();
      const { token } = await playBody(player);
      const saves = [1, 2, 3, 4].map(saveOf);
      for (const save of saves) {
        expect((await put(player, token, save)).statusCode).toBe(204);
      }

      const kept = await savesOf(await userIdOf(player));

      expect(kept).toEqual(saves.slice(1));
      expect(Buffer.compare((await getSave(player)).rawPayload, saves[3] ?? Buffer.alloc(0))).toBe(
        0,
      );
    });

    it('answers 404 noSave before the first save and 404 noTower before the first play', async () => {
      const player = await newPlayer();
      expectError(await getSave(player), 404, 'noTower');
      await playBody(player);
      expectError(await getSave(player), 404, 'noSave');
    });

    it('keeps one user from reading or writing the tower of another', async () => {
      const ana = await newPlayer();
      const beto = await newPlayer();
      const anaPlay = await playBody(ana);
      await put(ana, anaPlay.token, saveOf(7));

      expectError(await getSave(beto), 404, 'noTower');
      expectError(await put(beto, anaPlay.token, saveOf(8)), 404, 'noTower');

      await playBody(beto);
      expectError(await put(beto, anaPlay.token, saveOf(9)), 409, 'staleToken');
      expect(await savesOf(await userIdOf(ana))).toEqual([saveOf(7)]);
      expect(await savesOf(await userIdOf(beto))).toEqual([]);
      expectError(await getSave(beto), 404, 'noSave');
    });

    it('answers 404 noTower for an upload before the first play', async () => {
      const player = await newPlayer();
      const response = await put(player, 'any-token', saveOf(1));
      expectError(response, 404, 'noTower');
      expect(response.headers['x-saved-at']).toBeUndefined();
    });

    it('answers 400 invalidSave without a token or a body', async () => {
      const player = await newPlayer();
      await playBody(player);
      expectError(
        await putSave(player, saveOf(1), { 'x-save-schema-version': '1' }),
        400,
        'invalidSave',
      );
      const { token } = await playBody(player);
      expectError(
        await putSave(player, undefined, { 'x-play-token': token, 'x-save-schema-version': '1' }),
        400,
        'invalidSave',
      );
    });

    it.each([
      ['missing', undefined],
      ['unsupported', '2'],
      ['zero', '0'],
      ['not a number', 'one'],
      ['a decimal', '1.0'],
    ])('answers 400 unsupportedSchema for a %s schema version', async (_name, version) => {
      const player = await newPlayer();
      const { token } = await playBody(player);
      const response = await putSave(player, saveOf(1), {
        'x-play-token': token,
        'x-save-schema-version': version,
      });
      expectError(response, 400, 'unsupportedSchema');
      expect(await savesOf(await userIdOf(player))).toEqual([]);
    });

    it('answers 400 invalidSave for plain text and truncated gzip', async () => {
      const player = await newPlayer();
      const { token } = await playBody(player);
      const whole = gzipSync('x'.repeat(50_000));

      expectError(await put(player, token, Buffer.from('{"step":1}')), 400, 'invalidSave');
      expectError(
        await put(player, token, whole.subarray(0, whole.length - 10)),
        400,
        'invalidSave',
      );
      expect(await savesOf(await userIdOf(player))).toEqual([]);
    });

    it('answers 413 saveTooLarge for a body over 4 MB', async () => {
      const player = await newPlayer();
      const { token } = await playBody(player);
      const response = await put(player, token, randomBytes(MAX_SAVE_BYTES + 1024));
      expectError(response, 413, 'saveTooLarge');
    });

    it('answers 413 saveTooLarge for a small gzip that unzips past 32 MB', async () => {
      const player = await newPlayer();
      const { token } = await playBody(player);
      const bomb = gzipSync(Buffer.alloc(33 * 1024 * 1024, 'a'));
      expect(bomb.length).toBeLessThan(MAX_SAVE_BYTES);

      expectError(await put(player, token, bomb), 413, 'saveTooLarge');
      expect(await savesOf(await userIdOf(player))).toEqual([]);
    });

    it('answers 409 staleToken for a stale token before reading the body and writes nothing', async () => {
      const player = await newPlayer();
      const first = await playBody(player);
      await put(player, first.token, saveOf(1));
      await playBody(player);

      const stale = await put(player, first.token, saveOf(2));
      expectError(stale, 409, 'staleToken');
      expect(stale.headers['x-saved-at']).toBeUndefined();
      expectError(await put(player, first.token, Buffer.from('not gzip')), 409, 'staleToken');
      expect(await savesOf(await userIdOf(player))).toEqual([saveOf(1)]);
    });

    async function waitForLockWaiter(): Promise<void> {
      for (let attempt = 0; attempt < 100; attempt++) {
        const waiting = await pool.query(
          `select 1 from pg_stat_activity
           where wait_event_type = 'Lock' and query ilike '%towers_v2%for update%'`,
        );
        if (waiting.rowCount) {
          return;
        }
        await new Promise((resolve) => setTimeout(resolve, 20));
      }
      throw new Error('The save never waited on the row lock');
    }

    it('a play that holds the row lock makes a waiting save stale', async () => {
      const player = await newPlayer();
      const userId = await userIdOf(player);
      const { token } = await playBody(player);
      const taker = await pool.connect();
      try {
        await taker.query('begin');
        await taker.query(`update towers_v2 set play_token = 'taken' where user_id = $1`, [userId]);
        const save = put(player, token, saveOf(5));
        await waitForLockWaiter();
        await taker.query('commit');

        expectError(await save, 409, 'staleToken');
        expect(await savesOf(userId)).toEqual([]);
      } finally {
        taker.release();
      }
    });
  });

  describe('reset', () => {
    it('needs confirm: true', async () => {
      const player = await newPlayer();
      await playBody(player);
      for (const payload of [undefined, {}, { confirm: false }, { confirm: 'true' }]) {
        expectError(await reset(player, payload), 400, 'resetNotConfirmed');
      }
    });

    it('answers 404 noTower before the first play', async () => {
      const player = await newPlayer();
      expectError(await reset(player, { confirm: true }), 404, 'noTower');
    });

    it('deletes the saves, changes the seed and makes the old token stale', async () => {
      const player = await newPlayer();
      const before = await playBody(player);
      await put(player, before.token, saveOf(1));
      await put(player, before.token, saveOf(2));

      const response = await reset(player, { confirm: true });

      expect(response.statusCode).toBe(200);
      const { seed } = response.json<{ seed: number }>();
      expect(response.json()).toEqual({ seed: expect.any(Number) });
      expect(seed).not.toBe(before.seed);
      expect(await savesOf(await userIdOf(player))).toEqual([]);
      expectError(await getSave(player), 404, 'noSave');
      expectError(await put(player, before.token, saveOf(3)), 409, 'staleToken');
      const after = await playBody(player);
      expect(after.seed).toBe(seed);
      expect(after.save).toBeNull();
    });
  });

  describe('isolation from the web tower', () => {
    it('a v2 save leaves tower_snapshots alone and a web save leaves tower_saves_v2 alone', async () => {
      const player = await createPlayer(pool);
      const userId = Number(player.userId);
      const headers = { cookie: player.cookie };
      const snapshotCount = async () =>
        Number(
          (
            await pool.query<{ count: string }>(
              'select count(*) from tower_snapshots where tower_id = $1',
              [player.towerId],
            )
          ).rows[0]?.count,
        );

      const webPlay = await app.inject({ method: 'POST', url: '/api/tower/play', headers });
      const webToken = webPlay.json<{ token: string }>().token;
      const v2Play = await app.inject({ method: 'POST', url: '/api/v2/tower/play', headers });
      const v2Token = v2Play.json<PlayBody>().token;

      const v2Save = await app.inject({
        method: 'PUT',
        url: '/api/v2/tower/save',
        payload: saveOf(9),
        headers: {
          ...headers,
          'content-type': 'application/octet-stream',
          'x-play-token': v2Token,
          'x-save-schema-version': '1',
        },
      });
      expect(v2Save.statusCode).toBe(204);
      expect(await snapshotCount()).toBe(0);

      const webState = webPlay.json<{ state: unknown }>().state;
      const webSave = await app.inject({
        method: 'PUT',
        url: '/api/tower/state',
        payload: gzipSync(JSON.stringify(webState)),
        headers: {
          ...headers,
          'content-type': 'application/octet-stream',
          'x-play-token': webToken,
        },
      });
      expect(webSave.statusCode).toBe(204);
      expect(await snapshotCount()).toBe(1);
      expect(await savesOf(userId)).toEqual([saveOf(9)]);

      const webAgain = await app.inject({ method: 'POST', url: '/api/tower/play', headers });
      expect(webAgain.statusCode).toBe(200);
      expect(webAgain.json<{ state: unknown }>().state).toEqual(webState);
    });
  });

  describe('origin check', () => {
    it('a PUT with no Origin passes and one with a foreign Origin gets 403', async () => {
      const player = await newPlayer();
      const { token } = await playBody(player);
      const headers = {
        'x-play-token': token,
        'x-save-schema-version': '1',
      };

      expect((await putSave(player, saveOf(1), headers)).statusCode).toBe(204);
      const foreign = await putSave(player, saveOf(2), {
        ...headers,
        origin: 'https://evil.example',
      });
      expect(foreign.statusCode).toBe(403);
      expect(await savesOf(await userIdOf(player))).toEqual([saveOf(1)]);
    });
  });
});
