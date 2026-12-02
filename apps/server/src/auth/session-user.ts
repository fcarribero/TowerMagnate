import type { AuthUser } from '@tower-magnate/shared';
import type { FastifyRequest } from 'fastify';
import type pg from 'pg';
import { findSessionUser } from './sessions';

export const SESSION_COOKIE = 'tm_session';

const BEARER = /^Bearer +(\S+)$/i;

/**
 * The session token a request names. An `Authorization` header wins over the cookie: when it is
 * present it must be `Bearer <token>`, and anything else names no session, even with a valid
 * cookie next to it. Without the header the token comes from the cookie.
 */
export function sessionTokenOf(request: FastifyRequest): string | undefined {
  const authorization = request.headers.authorization;
  if (authorization !== undefined) {
    return BEARER.exec(authorization)?.[1];
  }
  return request.cookies[SESSION_COOKIE] || undefined;
}

export async function sessionUserOf(
  pool: pg.Pool,
  request: FastifyRequest,
): Promise<AuthUser | undefined> {
  const token = sessionTokenOf(request);
  return token ? findSessionUser(pool, token) : undefined;
}
