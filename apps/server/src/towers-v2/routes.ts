import type { FastifyPluginAsync, FastifyReply } from 'fastify';
import type pg from 'pg';
import { sessionUserOf } from '../auth/session-user';
import { checkGzip } from './gzip-check';
import { currentPlayToken, loadLatestSave, resetTower, startPlay, storeSave } from './repository';

// Routes for the C# save of the Unity client. The server stores the save as an opaque blob:
// it checks who sends it, its size, that it is whole gzip, its schema version and the play
// token, and never opens the JSON inside. Nothing here may import the TypeScript engine or
// @tower-magnate/shared (see imports.test.ts), so project 5 can delete both.

export const V2_TOWER_PATH = '/api/v2/tower';
/** Largest upload accepted, compressed. */
export const MAX_SAVE_BYTES = 4 * 1024 * 1024;
/** Save schema versions the server accepts. */
export const SUPPORTED_SCHEMA_VERSIONS: readonly number[] = [1];

export const PLAY_TOKEN_HEADER = 'x-play-token';
export const SCHEMA_VERSION_HEADER = 'x-save-schema-version';
export const SAVED_AT_HEADER = 'x-saved-at';

const MESSAGES = {
  notLoggedIn: 'No has iniciado sesión.',
  noTower: 'Todavía no tienes una torre.',
  noSave: 'Tu torre todavía no tiene una partida guardada.',
  invalidSave: 'La partida guardada no es válida.',
  staleToken: 'Esta torre se abrió en otra ventana o en otro equipo. Abrila de nuevo para seguir.',
  unsupportedSchema: 'El servidor no acepta partidas de esta versión del juego.',
  saveTooLarge: 'La partida guardada es demasiado grande.',
  resetNotConfirmed: 'Confirma que quieres demoler la torre y empezar de nuevo.',
} as const;

export type V2ErrorCode = keyof typeof MESSAGES;

export interface V2ErrorBody {
  error: string;
  code: V2ErrorCode;
}

export interface V2TowerRoutesOptions {
  pool: pg.Pool;
}

export const v2TowerRoutes: FastifyPluginAsync<V2TowerRoutesOptions> = async (app, options) => {
  const { pool } = options;

  app.post(`${V2_TOWER_PATH}/play`, async (request, reply) => {
    const user = await sessionUserOf(pool, request);
    if (!user) {
      return sendError(reply, 401, 'notLoggedIn');
    }
    return reply.send(await startPlay(pool, user.id));
  });

  app.get(`${V2_TOWER_PATH}/save`, async (request, reply) => {
    const user = await sessionUserOf(pool, request);
    if (!user) {
      return sendError(reply, 401, 'notLoggedIn');
    }
    const latest = await loadLatestSave(pool, user.id);
    if (latest === 'noTower' || latest === 'noSave') {
      return sendError(reply, 404, latest);
    }
    // No Content-Encoding: HTTP clients must hand the gzip bytes over untouched.
    return reply
      .header(SCHEMA_VERSION_HEADER, String(latest.schemaVersion))
      .header(SAVED_AT_HEADER, latest.savedAt)
      .type('application/octet-stream')
      .send(latest.bytes);
  });

  // The upload is raw gzip, so it needs its own body parser, limit and error handler.
  app.register(async (saveScope) => {
    saveScope.addContentTypeParser(
      'application/octet-stream',
      { parseAs: 'buffer', bodyLimit: MAX_SAVE_BYTES },
      (_request, body, done) => done(null, body),
    );
    saveScope.setErrorHandler((error, _request, reply) => {
      if (isBodyTooLarge(error)) {
        return sendError(reply, 413, 'saveTooLarge');
      }
      return reply.send(error);
    });
    saveScope.put(
      `${V2_TOWER_PATH}/save`,
      { bodyLimit: MAX_SAVE_BYTES },
      async (request, reply) => {
        const user = await sessionUserOf(pool, request);
        if (!user) {
          return sendError(reply, 401, 'notLoggedIn');
        }
        const token = request.headers[PLAY_TOKEN_HEADER];
        const body = request.body;
        if (typeof token !== 'string' || !Buffer.isBuffer(body)) {
          return sendError(reply, 400, 'invalidSave');
        }
        const current = await currentPlayToken(pool, user.id);
        if (current === undefined) {
          return sendError(reply, 404, 'noTower');
        }
        if (current === null || current !== token) {
          return sendError(reply, 409, 'staleToken');
        }
        const schemaVersion = supportedSchemaVersion(request.headers[SCHEMA_VERSION_HEADER]);
        if (schemaVersion === undefined) {
          return sendError(reply, 400, 'unsupportedSchema');
        }
        const gzip = await checkGzip(body);
        if (gzip === 'tooLarge') {
          return sendError(reply, 413, 'saveTooLarge');
        }
        if (gzip === 'invalid') {
          return sendError(reply, 400, 'invalidSave');
        }
        const outcome = await storeSave(pool, user.id, token, schemaVersion, body);
        if (outcome === 'noTower') {
          return sendError(reply, 404, 'noTower');
        }
        if (outcome === 'stale') {
          return sendError(reply, 409, 'staleToken');
        }
        // The time stored for this save, as GET reports it, so the client needs no second request.
        return reply.code(204).header(SAVED_AT_HEADER, outcome.savedAt).send();
      },
    );
  });

  app.post(`${V2_TOWER_PATH}/reset`, async (request, reply) => {
    const user = await sessionUserOf(pool, request);
    if (!user) {
      return sendError(reply, 401, 'notLoggedIn');
    }
    if (!isResetConfirmed(request.body)) {
      return sendError(reply, 400, 'resetNotConfirmed');
    }
    const seed = await resetTower(pool, user.id);
    if (seed === undefined) {
      return sendError(reply, 404, 'noTower');
    }
    return reply.send({ seed });
  });
};

/** The schema version header as a supported version number, or undefined. */
function supportedSchemaVersion(header: string | string[] | undefined): number | undefined {
  if (typeof header !== 'string' || !/^\d{1,9}$/.test(header)) {
    return undefined;
  }
  const version = Number(header);
  return SUPPORTED_SCHEMA_VERSIONS.includes(version) ? version : undefined;
}

function isBodyTooLarge(error: unknown): boolean {
  return (
    typeof error === 'object' &&
    error !== null &&
    'code' in error &&
    error.code === 'FST_ERR_CTP_BODY_TOO_LARGE'
  );
}

function isResetConfirmed(body: unknown): boolean {
  return typeof body === 'object' && body !== null && 'confirm' in body && body.confirm === true;
}

function sendError(reply: FastifyReply, statusCode: number, code: V2ErrorCode): FastifyReply {
  const body: V2ErrorBody = { error: MESSAGES[code], code };
  return reply.code(statusCode).send(body);
}
