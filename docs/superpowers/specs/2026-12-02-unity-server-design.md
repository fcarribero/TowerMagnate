# Unity port, project 2: server changes

Date: 2 December 2026. Project 2 of `2026-12-02-unity-port-design.md`. That document picked approach A: keep the Node and Fastify server in `apps/server` and store the C# save as an opaque blob. This document says what changes in the server so the Unity client can log in and store saves, while the web client keeps working until project 5.

## Intent

The Unity client logs in as a user, gets the latest save of its tower, plays it locally with the C# engine, and uploads a new save from time to time. The server keeps these saves apart from the web saves, never opens them, and checks only who sends them, how big they are, that they are whole gzip, their schema version, and the play token.

## Goals

- A desktop HTTP client can register, log in, log out and stay logged in with the existing auth routes.
- New routes to start a play session, download the latest save, upload a save and reset the tower, for C# saves only.
- C# saves live in their own tables. Web towers and snapshots are not touched.
- The same play token guard the web client has today: opening the tower on a second machine makes the first one stale.
- The new routes do not import `@tower-magnate/engine` or `@tower-magnate/shared`, so project 5 can delete both packages without touching them.

## Non-goals

- Running or validating the simulation. The arbiter is a later .NET service.
- Loading web saves in Unity or moving a web tower to Unity.
- Session expiry, refresh tokens, password reset or account management.
- A tower summary (money, date, unit count) for the C# save. The server cannot read it.
- Rate limits on saves. The web save route has none today either.
- Changes to the web client or to the web save routes.

## Anti-goals

- The server parsing the C# save JSON. Once it does, it starts to depend on the C# state shape, which is the arbiter's job.
- Handing the session token to JavaScript in the browser. The web session stays an `HttpOnly` cookie.
- A Unity save landing in `tower_snapshots`, or a web save landing in the new tables.

## How the server works today

- Auth (`auth/routes.ts`): `POST /api/auth/register`, `POST /api/auth/login`, `POST /api/auth/logout`, `GET /api/auth/me`. A session is a random 32 byte base64url token in the `sessions` table, sent as the `tm_session` cookie (`HttpOnly`, `SameSite=Lax`, 400 days). Sessions never expire. Login and register are limited to 10 attempts per IP per minute (`security/auth-rate-limit.ts`).
- `sessionUserOf` (`auth/session-user.ts`) reads the cookie and is the only way routes find the user.
- `security/origin-check.ts` rejects non-GET `/api/` requests whose `Origin` header is a foreign site. Requests with no `Origin` pass, so a desktop client is not blocked.
- Towers (`towers/routes.ts`, `play.ts`, `repository.ts`): one row in `towers` per user, with `seed` and `play_token`. `POST /api/tower/play` issues a new play token, which makes older tokens stale, and returns `{ token, state }` built with the TypeScript engine. `PUT /api/tower/state` takes raw gzip (`application/octet-stream`, at most 4 MB), the token in `x-play-token`, unzips with a 32 MB cap, opens it with `deserializeState`, and stores it in `tower_snapshots.state_gz` under a `for update` lock on the tower row. Each tower keeps 3 snapshots, newest by `saved_at`. Answers are 204, 400, 401, 404, 409 and 413.
- The web client (`apps/web/src/api/authApi.ts`, `towerApi.ts`, `worker/stateUploader.ts`) calls these with `credentials: 'same-origin'` and relies on the cookie.

## Auth for the Unity client

The Unity client uses the same four auth routes. It cannot rely on a cookie jar, so it asks for the token in the body and sends it back as a bearer token.

- `POST /api/auth/login` and `POST /api/auth/register` accept a request header `x-session-mode: token`. With it, the server creates the session as today, sets no cookie, and adds the token to the answer: `{ "user": { "id": 7, "username": "ana" }, "token": "<43 chars>" }`. The `developer` flag is set as today. Without the header nothing changes.
- `sessionUserOf` reads `Authorization: Bearer <token>` first. When an `Authorization` header is present, the cookie is ignored, and a header that is not `Bearer <token>`, or a token with no session, gives 401. Without the header it reads the cookie as today. Every route that uses `sessionUserOf` (`/api/auth/me`, `/api/account`, the web tower routes and the new routes) accepts both.
- `POST /api/auth/logout` deletes the session named by the bearer token, or by the cookie when there is no `Authorization` header, and still clears the cookie. Answer 204.
- The rate limit on login and register applies the same way.
- The Unity client sends no `Origin`, so the origin check lets it through. A bearer token is never attached by a browser on its own, so it adds no cross-site risk.

## Save routes for the Unity client

All under `/api/v2/tower`. All need a session (cookie or bearer). Errors are JSON `{ "error": "<Spanish text>", "code": "<code>" }`; the web routes keep their `{ "error" }` body.

`POST /api/v2/tower/play`

Creates the user's v2 tower on first use with a random seed in `[0, 2^32)`, then issues a new play token, which makes any earlier token for that tower stale. Answer 200:

```json
{ "token": "<43 chars>", "seed": 123456789, "save": { "schemaVersion": 1, "savedAt": "2026-12-03T10:00:00.000Z", "bytes": 81234 } }
```

`save` is `null` when the tower has never been saved; the client then starts with `EngineApi.NewTower(seed)`. There is no separate "create tower" call.

`GET /api/v2/tower/save`

Answer 200 with the latest save, byte for byte as uploaded, `Content-Type: application/octet-stream`, and headers `x-save-schema-version` and `x-saved-at`. No `Content-Encoding` header, so HTTP clients hand the gzip bytes over untouched and the client opens them with `EngineApi.FromGzip`. 404 `noSave` when there is none, 404 `noTower` before the first play. No play token needed to read.

`PUT /api/v2/tower/save`

Body: the bytes of `EngineApi.ToGzip(state)`, `Content-Type: application/octet-stream`. Headers: `x-play-token` (the same header name as the web route) and `x-save-schema-version`. Fastify's body limit runs before the handler: a body over 4 MB (`MAX_SAVE_BYTES`) is 413 `saveTooLarge`, through a scoped error handler as the web route has. Then, in this order:

1. Session, else 401 `notLoggedIn`.
2. Token header present and body is a buffer, else 400 `invalidSave`.
3. Token equals the tower's current one, else 409 `staleToken`, before the body is unzipped. No tower is 404 `noTower`.
4. `x-save-schema-version` is a supported version, else 400 `unsupportedSchema`. Supported is `[1]`, a constant in the v2 module.
5. Body starts with the gzip magic bytes and unzips completely with a 32 MB output cap, else 400 `invalidSave`, or 413 `saveTooLarge` past the cap. The unzipped bytes are thrown away; the JSON is not parsed.
6. In one transaction, lock the `towers_v2` row `for update`, check the token again, insert the save, delete all but the 3 newest. A token that changed meanwhile is 409 and nothing is written.

Answer 204.

`POST /api/v2/tower/reset`

Body `{ "confirm": true }`, else 400 `resetNotConfirmed`. Deletes every save of the v2 tower, picks a new seed different from the old one, clears the play token. Answer 200 `{ "seed": 987654321 }`. 404 `noTower` before the first play.

## Storage and migration

One new migration, `apps/server/migrations/0005_v2_tower_saves.sql`:

```sql
create table towers_v2 (
  user_id bigint primary key references users (id) on delete cascade,
  seed bigint not null check (seed >= 0 and seed < 4294967296),
  play_token text,
  created_at timestamptz not null default now()
);

create table tower_saves_v2 (
  id bigint generated always as identity primary key,
  user_id bigint not null references towers_v2 (user_id) on delete cascade,
  schema_version integer not null check (schema_version >= 1),
  save_gz bytea not null,
  saved_at timestamptz not null default clock_timestamp()
);

alter table tower_saves_v2 alter column save_gz set storage external;

create index tower_saves_v2_latest_idx on tower_saves_v2 (user_id, saved_at desc, id desc);
```

`storage external` skips Postgres compression, which does nothing for bytes that are already gzip. Latest means `saved_at desc, id desc`, as `LATEST_FIRST` does for snapshots. No existing table changes.

The code goes in a new folder `apps/server/src/towers-v2/` (routes, repository, gzip check) registered in `app.ts` next to `towerRoutes`. It shares only `sessionUserOf` and the pool with the rest of the server.

## What stays for the web client

Everything it uses today: the cookie session, `/api/account`, `POST /api/tower`, `POST /api/tower/play`, `PUT /api/tower/state`, `POST /api/tower/reset`, the `towers` and `tower_snapshots` tables, and their use of the TypeScript engine. A user can have a web tower and a v2 tower at the same time; they are unrelated. Project 5 deletes the web routes, the old tables and the engine dependency.

## Tests

Vitest against the test Postgres, with `app.inject`, as the current server tests do.

- Auth (`auth/routes.test.ts`): login and register with `x-session-mode: token` return a token and set no cookie; the token works as a bearer on `/api/auth/me`, `/api/account` and the v2 routes; logout with a bearer deletes the session and the token then gets 401; a wrong scheme or an unknown token is 401 even with a valid cookie next to it; the existing cookie tests pass unchanged.
- Play (`towers-v2/routes.test.ts`): the first play creates the tower and returns `save: null`; the seed is the same on later plays; each play returns a new token and the old one gets 409.
- Save: an upload with the current token is stored and `GET` returns the same bytes and headers; 3 saves are kept and the oldest is dropped; missing token is 400; missing or unsupported schema version is 400; plain text and truncated gzip are 400; a body over 4 MB is 413; a small gzip that unzips past 32 MB is 413; a stale token is 409 and writes nothing; a play that holds the row lock makes a waiting save stale, as `play.test.ts` checks for the web route.
- Reset: needs `confirm`, deletes the saves, changes the seed, makes the old token stale.
- Isolation: a v2 save leaves `tower_snapshots` alone and a web save leaves `tower_saves_v2` alone; web play still returns the web state for a user who has both.
- Migrations (`migrations.test.ts`): the new tables and columns exist, and deleting a user deletes the v2 tower and its saves.
- Origin: a v2 `PUT` with no `Origin` passes and one with a foreign `Origin` gets 403.
- A static check that nothing under `src/towers-v2/` imports `@tower-magnate/engine` or `@tower-magnate/shared` (a test that reads the import lines is enough).

The test saves are made with Node's `zlib.gzipSync` over any JSON text. The server never reads the JSON, so a real C# save adds nothing here. Project 3 checks the round trip with the real client.

## Limits and errors

| Case | Status | `code` |
| --- | --- | --- |
| No session or bad bearer | 401 | `notLoggedIn` |
| No v2 tower yet (save, reset) | 404 | `noTower` |
| Tower never saved (`GET` save) | 404 | `noSave` |
| Missing token or body | 400 | `invalidSave` |
| Token not current | 409 | `staleToken` |
| Schema version missing or not supported | 400 | `unsupportedSchema` |
| Not gzip or truncated | 400 | `invalidSave` |
| Over 4 MB compressed or 32 MB unzipped | 413 | `saveTooLarge` |
| Reset without `confirm: true` | 400 | `resetNotConfirmed` |

Limits: 4 MB per upload, 32 MB unzipped, 3 saves per tower, the auth rate limit of 10 per IP per minute on login and register. Sessions do not expire, so a token stored by the Unity client is valid until logout, the same as the web cookie.

## Calls made by the author (user away)

These were settled by the author, not the user, and can be changed.

- Bearer token next to the cookie. The Unity client asks for the token with `x-session-mode: token` on the existing login and register routes and sends `Authorization: Bearer`. Reading `Set-Cookie` and replaying it by hand from `UnityWebRequest` is fragile, and new login routes would duplicate the argon2 and rate limit code. The opt-in header keeps the token out of browser JavaScript.
- The `Authorization` header wins over the cookie, and a bad one is 401 without falling back. Two sources of identity on one request should not be merged silently.
- Same `sessions` table and same lifetime as the web. A Unity session and a web session of the same user can exist together. Expiry is a separate change for both clients.
- Routes under `/api/v2/tower` instead of `/api/unity`. They are named after the save format, and they stay correct after project 5 when Unity is the only client.
- Own tables `towers_v2` and `tower_saves_v2` instead of new columns on `towers` and `tower_snapshots`. The old tables are tied to the TypeScript state (`step` from the state, `state json`, `findTowerSummary` opens the newest snapshot with `deserializeState`). Mixing C# blobs in would break `/api/account` and make project 5 a data migration instead of a `drop table`.
- The server picks and keeps the seed. It costs one column, and a future arbiter can then replay a tower from its real start.
- The tower is created on the first `play`. A new Unity player has nothing to choose, so a separate create call would only add a round trip and a 409 case.
- Schema version from a request header, checked against `[1]`. Reading it from the JSON means parsing up to 32 MB of text the server otherwise ignores. The engine writes `schemaVersion` inside the save too, so the arbiter can cross-check later.
- The server still unzips each upload with the 32 MB cap and throws the result away. This catches truncated uploads and gzip bombs, and keeps the unzipped limit the web route has. Cost is a few tens of milliseconds per save.
- Same limits as the web route: 4 MB compressed, 32 MB unzipped, 3 saves kept. The C# save uses the same JSON field names as the TypeScript one, so its size is about the same. The 3 kept saves are there for manual recovery from a bad upload; no route exposes the older ones.
- Download as raw `application/octet-stream` with no `Content-Encoding`. Setting `Content-Encoding: gzip` would make some HTTP clients unzip the bytes before Unity sees them, and the C# engine expects the gzip.
- Separate `GET` for the save instead of returning it inside the play JSON. Base64 in JSON would add a third to the size and a decode step.
- Errors carry a stable `code` next to the Spanish `error` text, so the Unity UI (project 4) can pick its own wording. The web routes keep their current body.
- No reset of the web tower from Unity and no tower summary in `/api/account` for v2. Unity gets the user from `/api/auth/me` and the save details from `play`.
- No new environment variables. The origin check, security headers and secure cookies stay as they are; in production the Unity client must use the HTTPS address, since the bearer token travels in a header.

## Left to the builder

- How to split the work into commits, as long as each one keeps the web tests passing.
- Exact Spanish texts for the new errors, in the style of the current `MESSAGES` objects.
- Whether the gzip check streams through `zlib` or uses `gunzip` with `maxOutputLength` as `play.ts` does.
- Whether the v2 repository shares the transaction helper with `towers/repository.ts` or keeps its own copy.
- Updating `docs/ARCHITECTURE.md` (persistence and auth paragraphs) and the server README for the new routes and the bearer token.
- Where the Unity client keeps the token on disk is project 3 and 4 work, not this one.
