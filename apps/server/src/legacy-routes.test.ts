import type { FastifyInstance } from 'fastify';
import { afterAll, beforeAll, describe, expect, it } from 'vitest';
import { buildApp } from './app';
import { startTestDatabase, type TestDatabase } from './testing/database';

describe('routes of the removed web client', () => {
  let database: TestDatabase;
  let app: FastifyInstance;
  let authorization: string;

  beforeAll(async () => {
    database = await startTestDatabase({ migrate: true });
    app = buildApp({ version: 'test', databaseUrl: database.url, authAttemptsPerMinute: 1000 });
    const response = await app.inject({
      method: 'POST',
      url: '/api/auth/register',
      payload: { username: 'legacy1', password: 'torre-alta-1' },
      headers: { 'x-session-mode': 'token' },
    });
    authorization = `Bearer ${response.json<{ token: string }>().token}`;
  });

  afterAll(async () => {
    await app?.close();
    await database?.stop();
  });

  it.each([
    ['GET', '/api/account'],
    ['POST', '/api/tower'],
    ['POST', '/api/tower/play'],
    ['PUT', '/api/tower/state'],
    ['POST', '/api/tower/reset'],
  ] as const)('%s %s answers 404 for a logged-in user', async (method, url) => {
    const response = await app.inject({ method, url, headers: { authorization } });
    expect(response.statusCode).toBe(404);
  });
});
