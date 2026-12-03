import { createHash, randomBytes } from 'node:crypto';
import type { AuthUser } from '@tower-magnate/shared';
import type pg from 'pg';
import { toAuthUser } from './users';

const TOKEN_BYTES = 32;

/** Sessions are stored by the sha256 of the token, so the table never holds a usable token. */
export function hashSessionToken(token: string): string {
  return createHash('sha256').update(token).digest('hex');
}

export async function createSession(pool: pg.Pool, userId: number): Promise<string> {
  const token = randomBytes(TOKEN_BYTES).toString('base64url');
  await pool.query('insert into sessions (token_hash, user_id) values ($1, $2)', [
    hashSessionToken(token),
    userId,
  ]);
  return token;
}

export async function findSessionUser(pool: pg.Pool, token: string): Promise<AuthUser | undefined> {
  const result = await pool.query<{ id: string; username: string }>(
    `select users.id, users.username
     from sessions join users on users.id = sessions.user_id
     where sessions.token_hash = $1`,
    [hashSessionToken(token)],
  );
  const row = result.rows[0];
  return row ? toAuthUser(row) : undefined;
}

export async function deleteSession(pool: pg.Pool, token: string): Promise<void> {
  await pool.query('delete from sessions where token_hash = $1', [
    hashSessionToken(token),
  ]);
}
