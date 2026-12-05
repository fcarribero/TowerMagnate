# Run and deploy the server

This guide takes a clean machine to a running server, in development and in production. It covers the local tools, the docker compose stack, every environment variable, the CI workflow, port blocks, and database backup and restore. The game client is the Unity project in `apps/unity`; the README covers building it.

## What you need

- Node 22 (the version in `.nvmrc`) and pnpm 10. With Corepack, `corepack enable` picks the pnpm version pinned in `package.json`.
- Docker with the compose plugin, for the local stack and the production image.
- Git.

```bash
git clone https://github.com/fcarribero/TowerMagnate.git
cd TowerMagnate
corepack enable
pnpm install
```

## Run in development

### With the compose stack

The `dev` profile starts postgres and the server, which runs `tsx watch` and restarts on change. The containers mount the repository and keep their own `node_modules` in named volumes, so nothing is installed on the host for them.

```bash
cp .env.example .env        # optional; the defaults work
pnpm stack up -d
curl http://localhost:4101/health       # {"status":"ok","version":"1.3.0","database":"ok"}
```

The version is the `version` field in `apps/server/package.json`, read when the server starts. The first start takes a minute or two while the container installs dependencies. Follow the progress with `pnpm stack logs -f server`.

`pnpm stack` wraps `docker compose`, reads `.env` and derives the ports from `PORT_BASE`. It runs the `dev` profile unless `COMPOSE_PROFILES` says otherwise. Restart the server with `pnpm stack restart server`. Stop with `pnpm stack down`, and add `-v` to delete the database volume as well.

A development build of the Unity client talks to `http://localhost:4101`. Set `TM_SERVER_URL` before starting the player, or write `apps/unity/Assets/StreamingAssets/server.json` (`{ "url": "..." }`) before the build, to point it at another server.

### Without the compose stack

Start only postgres in a container and run the server on the host:

```bash
pnpm stack up -d postgres
export DATABASE_URL=postgres://tower:tower@localhost:4100/tower_magnate
pnpm --filter @tower-magnate/server dev     # server on http://localhost:3000
```

If your `.env` sets another password or `PORT_BASE`, change `DATABASE_URL` to match. A Unity player then needs `TM_SERVER_URL=http://localhost:3000`.

### Checks

```bash
pnpm lint        # ESLint, then a Prettier check
pnpm typecheck   # runs art:build, then tsc -b
pnpm test        # runs art:build, then Vitest for the server, the tools and the scripts
```

Server tests start one postgres container through testcontainers and give each test file its own database. To use a running postgres instead, set `TEST_DATABASE_URL`.

## Port blocks

Every stack uses two consecutive ports starting at `PORT_BASE`: postgres on `PORT_BASE` and the server on `PORT_BASE + 1`. The default `PORT_BASE` is 4100. To run several stacks at the same time, give each one its own `PORT_BASE` and its own `COMPOSE_PROJECT_NAME`:

```bash
COMPOSE_PROJECT_NAME=tm-two PORT_BASE=4110 pnpm stack up -d
```

## Run in production

`docker/prod/Dockerfile` bundles the server with esbuild and installs only the server's production dependencies. The image runs `node build/main.js` as the `node` user on port 3000.

The `prod` profile runs `postgres` and `app`. The app applies pending migrations on start.

```bash
cp .env.example .env
# set POSTGRES_PASSWORD in .env
pnpm stack --profile prod up -d --build
curl http://localhost:4101/health
```

`pnpm stack` sets `COMPOSE_PROFILES=dev` unless the variable is set, and compose merges it with `--profile prod`, so set `COMPOSE_PROFILES=prod` in `.env` to run only the production services. Stop with `pnpm stack --profile prod down`.

Migration 0007 (`apps/server/migrations/0007_drop_web_towers.sql`) drops the tables `towers` and `tower_snapshots` of the old web client. With `MIGRATE_ON_START` on, the first start of this version runs it, and the data is gone. If you want to keep those tables, back them up first:

```bash
pnpm -s stack --profile prod exec -T postgres pg_dump -U tower -d tower_magnate -t towers -t tower_snapshots > backups/web-towers.sql
```

Use the values of `POSTGRES_USER` and `POSTGRES_DB` from your `.env` in place of `tower` and `tower_magnate`.

A release build of the Unity client has no default server: build it with `StreamingAssets/server.json` holding the public address, or set `TM_SERVER_URL` on the player's machine. The client sends its session as `Authorization: Bearer`, so the cookie settings below only matter for clients that use the cookie session.

## Environment variables

### Read by the server

| Variable | Default | Meaning |
| --- | --- | --- |
| `DATABASE_URL` | none, required | Postgres connection string. The server and the `migrate` script stop with an error when it is missing. |
| `HOST` | `0.0.0.0` | Address the server binds to. |
| `PORT` | `3000` | Port the server listens on, 0 to 65535. |
| `LOG_LEVEL` | `info` | One of `fatal`, `error`, `warn`, `info`, `debug`, `trace`, `silent`. |
| `MIGRATE_ON_START` | `true`; `false` when `NODE_ENV=production` | `true` or `false`. Applies pending migrations before the server starts listening. |
| `SECURE_COOKIES` | `false`; `true` when `NODE_ENV=production` | `true` or `false`. Adds the `Secure` flag to the session cookie. |
| `ALLOWED_ORIGINS` | empty | Comma separated browser origins allowed to send state-changing requests to `/api/` besides the server's own host. Requests without an `Origin` header, such as the Unity client's, always pass. |
| `AUTH_ATTEMPTS_PER_MINUTE` | `10` | Login and register attempts allowed per client IP and route per minute. |
| `DEVELOPER_USERNAMES` | empty | Comma separated usernames whose `/api/auth/me` answer has `developer: true`, which turns on the client's developer menu. Ignored when `NODE_ENV=production`. The dev compose service sets `tester1`. |
| `NODE_ENV` | unset | `production` changes the defaults of `MIGRATE_ON_START` and `SECURE_COOKIES` and turns off `DEVELOPER_USERNAMES`. The production image sets it. |

The tower runs in the player's client, so the server has no runner and no per-tower memory. Server load is the save route: one `PUT /api/v2/tower/save` per player every 30 seconds at most, about 200 KB of gzip for a full tower of 15,000 people, with one gunzip to check the body and one row write each. The save limit is 4 MB compressed and 32 MB uncompressed, so a reverse proxy in front of the server needs a body limit of at least 4 MB on `PUT /api/v2/tower/save`.

The developer menu (infinite money, game speed) runs in the client. Since the player owns the saved state, it is a convenience and not a security boundary.

The production image sets `NODE_ENV=production`, `HOST=0.0.0.0` and `PORT=3000`. Compose sets `DATABASE_URL` for both server services and `MIGRATE_ON_START=true` for `app`.

### Read by compose, `pnpm stack` and the tools

Set these in `.env` or in the shell.

| Variable | Default | Meaning |
| --- | --- | --- |
| `COMPOSE_PROJECT_NAME` | `tower-magnate` | Prefix for containers, networks and volumes. |
| `COMPOSE_PROFILES` | `dev` in `pnpm stack` | `dev` or `prod`. Plain `docker compose` starts only postgres when it is unset. |
| `PORT_BASE` | `4100` | First port of the block, 1 to 65533. |
| `POSTGRES_PORT`, `SERVER_PORT` | `PORT_BASE`, `+1` | Override one port of the block. Plain `docker compose` falls back to 4100 and 4101. |
| `POSTGRES_USER` | `tower` | Database user created on the first start. |
| `POSTGRES_PASSWORD` | `tower` | Password for that user. `.env.example` sets `change-me`. |
| `POSTGRES_DB` | `tower_magnate` | Database name. |
| `CHOKIDAR_USEPOLLING` | `false` | The dev server watcher uses file events. Set `true` if edits do not reload, for example when the repo is on a Windows bind mount. |
| `TEST_DATABASE_URL` | unset | Postgres for the server tests. Without it the tests start a container. |

## Continuous integration

`.github/workflows/ci.yml` runs on every pull request to `develop`, `master` or a `release/**` branch and on every push to those branches. A newer run on the same ref cancels the older one.

- `check` runs on Ubuntu with the Node version from `.nvmrc`: `pnpm install --frozen-lockfile`, `pnpm art:build`, `pnpm lint`, `pnpm typecheck` and `pnpm test`. It times out after 10 minutes.
- `engine-cs` runs `dotnet test packages/engine-cs` with .NET 10. It times out after 20 minutes.

The Unity tests need a Unity editor and run on a developer machine through `scripts/unity/test.ps1`.

## Database

Migrations are plain SQL files in `apps/server/migrations`, applied in name order. Each file runs in its own transaction and is recorded in `schema_migrations` with a checksum, so an applied file must never be edited. Add a new file instead.

The server applies pending migrations on start unless `NODE_ENV=production`. Run them by hand with:

```bash
DATABASE_URL=postgres://tower:tower@localhost:4100/tower_magnate pnpm --filter @tower-magnate/server migrate
```

### Backup

Run `pg_dump` inside the postgres container, so no client tools are needed on the host. The custom format is compressed and works with `pg_restore`. The commands below use `pnpm -s stack exec`, which reads `.env` and the same project and ports as the stack you started. The `-s` flag keeps pnpm from printing its banner into the dump file. For the production stack, write `pnpm -s stack --profile prod exec`.

```bash
mkdir -p backups
pnpm -s stack exec -T postgres pg_dump -U tower -d tower_magnate --format=custom > backups/tower.dump
```

Use the values of `POSTGRES_USER` and `POSTGRES_DB` from your `.env` in place of `tower` and `tower_magnate`. For a postgres outside compose, run `pg_dump "$DATABASE_URL" --format=custom --file backups/tower.dump` instead.

### Restore

Stop the app so nothing writes during the restore, restore, then start it again. In production the service is `app` and the commands take `--profile prod`.

```bash
pnpm stack stop server
pnpm -s stack exec -T postgres pg_restore -U tower -d tower_magnate --clean --if-exists --no-owner < backups/tower.dump
pnpm stack start server
```

`--clean --if-exists` drops each object before it is recreated, so the restore also works on a database that already has the tables. To restore into a new, empty postgres, start the stack once so the database exists, then run the same command.

To check a backup without touching the live data, restore it into a scratch database and count rows:

```bash
pnpm -s stack exec -T postgres createdb -U tower tower_check
pnpm -s stack exec -T postgres pg_restore -U tower -d tower_check --no-owner < backups/tower.dump
pnpm -s stack exec -T postgres psql -U tower -d tower_check -c "select count(*) from users"
pnpm -s stack exec -T postgres dropdb -U tower tower_check
```
