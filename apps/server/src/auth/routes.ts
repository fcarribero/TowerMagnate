import {
  credentialsSchema,
  type AuthErrorBody,
  type AuthUser,
  type Credentials,
} from '@tower-magnate/shared';
import type { FastifyPluginAsync, FastifyReply, FastifyRequest } from 'fastify';
import type pg from 'pg';
import { hashPassword, verifyAgainstUnknownUser, verifyPassword } from './passwords';
import { SESSION_COOKIE, sessionTokenOf, sessionUserOf } from './session-user';
import { createSession, deleteSession } from './sessions';
import { findUserByUsername, insertUser, UsernameTakenError } from './users';

export { SESSION_COOKIE };
// Browsers cap cookie lifetime at 400 days. The session row itself never expires.
const SESSION_COOKIE_MAX_AGE_SECONDS = 400 * 24 * 60 * 60;
/** Sent by clients without a cookie jar (the Unity client) to get the session token in the body. */
export const SESSION_MODE_HEADER = 'x-session-mode';

const MESSAGES = {
  usernameTaken: 'Ese usuario ya existe. Probá con otro.',
  wrongCredentials: 'Usuario o contraseña incorrectos.',
  notLoggedIn: 'La sesión se cerró. Entrá de nuevo.',
};

export interface AuthRoutesOptions {
  pool: pg.Pool;
  secureCookies: boolean;
  /** Usernames that are flagged as developers in the answers of login and me. */
  developerUsernames?: string[];
}

// Expects @fastify/cookie to be registered on the parent instance.
export const authRoutes: FastifyPluginAsync<AuthRoutesOptions> = async (app, options) => {
  const { pool, secureCookies } = options;
  const developers = options.developerUsernames ?? [];
  const withDeveloperFlag = (user: AuthUser): AuthUser =>
    developers.includes(user.username) ? { ...user, developer: true } : user;

  /**
   * Opens a session. In token mode the token is returned for the answer body and no cookie is
   * set; otherwise it goes in the cookie and nothing is returned.
   */
  async function startSession(
    request: FastifyRequest,
    reply: FastifyReply,
    userId: number,
  ): Promise<{ token: string } | undefined> {
    const token = await createSession(pool, userId);
    if (wantsTokenSession(request)) {
      return { token };
    }
    reply.setCookie(SESSION_COOKIE, token, {
      path: '/',
      httpOnly: true,
      sameSite: 'lax',
      secure: secureCookies,
      maxAge: SESSION_COOKIE_MAX_AGE_SECONDS,
    });
    return undefined;
  }

  app.post('/api/auth/register', async (request, reply) => {
    const credentials = parseCredentials(request, reply);
    if (!credentials) {
      return reply;
    }
    const passwordHash = await hashPassword(credentials.password);
    try {
      const user = await insertUser(pool, credentials.username, passwordHash);
      const session = await startSession(request, reply, user.id);
      return reply.code(201).send({ user, ...session });
    } catch (error) {
      if (error instanceof UsernameTakenError) {
        return sendError(reply, 409, MESSAGES.usernameTaken);
      }
      throw error;
    }
  });

  app.post('/api/auth/login', async (request, reply) => {
    const credentials = parseCredentials(request, reply);
    if (!credentials) {
      return reply;
    }
    const stored = await findUserByUsername(pool, credentials.username);
    const passwordMatches = stored
      ? await verifyPassword(stored.passwordHash, credentials.password)
      : await verifyAgainstUnknownUser(credentials.password);
    if (!stored || !passwordMatches) {
      return sendError(reply, 401, MESSAGES.wrongCredentials);
    }
    const session = await startSession(request, reply, stored.id);
    return reply.send({
      user: withDeveloperFlag({ id: stored.id, username: stored.username }),
      ...session,
    });
  });

  app.post('/api/auth/logout', async (request, reply) => {
    const token = sessionTokenOf(request);
    if (token) {
      await deleteSession(pool, token);
    }
    reply.clearCookie(SESSION_COOKIE, { path: '/' });
    return reply.code(204).send();
  });

  app.get('/api/auth/me', async (request, reply) => {
    const user = await sessionUserOf(pool, request);
    if (!user) {
      return sendError(reply, 401, MESSAGES.notLoggedIn);
    }
    return reply.send({ user: withDeveloperFlag(user) });
  });
};

function wantsTokenSession(request: FastifyRequest): boolean {
  return request.headers[SESSION_MODE_HEADER] === 'token';
}

function parseCredentials(request: FastifyRequest, reply: FastifyReply): Credentials | undefined {
  const result = credentialsSchema.safeParse(request.body);
  if (result.success) {
    return result.data;
  }
  sendError(reply, 400, result.error.issues[0]?.message ?? MESSAGES.wrongCredentials);
  return undefined;
}

function sendError(reply: FastifyReply, statusCode: number, message: string): FastifyReply {
  const body: AuthErrorBody = { error: message };
  return reply.code(statusCode).send(body);
}
