# Tower Magnate

Tower building and management sim for Windows PC. The game is a Unity client that runs the whole simulation on the player's machine. A small Node server keeps accounts and the saved towers.

Design: [docs/GDD.md](docs/GDD.md). Architecture: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md). Running and deploying the server: [docs/tech/deploy.md](docs/tech/deploy.md).

## Layout

| Path                 | Contents                                                                                                |
| -------------------- | ------------------------------------------------------------------------------------------------------- |
| `apps/unity`         | The Unity 6 project (6000.6.3f1): the game client, its UI, audio and tests.                             |
| `packages/engine-cs` | The simulation engine in C# (`netstandard2.1`), with its xUnit tests, frozen fixtures and benchmark.    |
| `apps/server`        | Node 22 with Fastify and PostgreSQL: accounts and saved towers. It does not simulate anything.          |
| `tools/art`          | Draws the sprites and atlases into `assets/` (`pnpm art:build`).                                        |
| `tools/sfx`          | Generates the sound effects and music in `assets/sfx` and `assets/music` with ElevenLabs.               |
| `scripts/unity`      | PowerShell scripts that run Unity in batch mode: sync, tests, screenshots, builds and performance runs. |
| `scripts/engine-cs`  | `unity-check.ps1`, which checks the C# engine inside a bare Unity project.                              |
| `scripts/stack.ts`   | `pnpm stack`, a wrapper around `docker compose` for the dev and production stacks.                      |

The engine must stay deterministic. See [packages/engine-cs/README.md](packages/engine-cs/README.md) for its rules and its tests.

## Requirements

- Windows with Unity 6000.6.3f1 and its Windows Mono build support. The scripts look for the editor in `-Editor`, then the `UNITY_EDITOR` environment variable, then `Z:\Apps\6000.6.3f1\Editor\Unity.exe`.
- .NET SDK 10 for the engine tests and the engine DLL that Unity loads.
- Node 22 and pnpm 10 for the server and the art tools. With Corepack, `corepack enable` picks the pnpm version pinned in `package.json`.
- Docker with the compose plugin for the server stack.

## Quick start

```bash
corepack enable
pnpm install
pnpm stack up -d     # postgres on 4100, the server on 4101
```

Then build and start a development player from PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/unity/build.ps1 -Development
& apps/unity/Build/Dev/TowerMagnate.exe
```

A development build talks to `http://localhost:4101` unless `TM_SERVER_URL` or `StreamingAssets/server.json` (`{ "url": "..." }`) says otherwise. A release build needs one of the two.

## Server stack

`pnpm stack` wraps `docker compose`, reads `.env` and derives the ports from `PORT_BASE` (default 4100): postgres on `PORT_BASE` and the server on `PORT_BASE + 1`. Copy `.env.example` to `.env` to change the project name, ports or database credentials. Give each extra stack its own `PORT_BASE` and `COMPOSE_PROJECT_NAME`.

```bash
pnpm stack up -d                        # dev profile: postgres and the watched server
curl http://localhost:4101/health       # {"status":"ok","version":"1.3.0","database":"ok"}
pnpm stack restart server               # after a server change the watcher missed
pnpm stack logs -f server
pnpm stack down                         # add -v to delete the database volume
```

The `dev` profile runs `pnpm dev` in `apps/server` inside a container that mounts the repository and keeps its own `node_modules` in named volumes. If edits do not reload, which can happen on Docker Desktop for Windows when the repository is on a Windows drive, set `CHOKIDAR_USEPOLLING=true` in `.env`.

The `prod` profile runs postgres and `app`, the image built from `docker/prod/Dockerfile`, which bundles the server with esbuild and installs only its production dependencies:

```bash
pnpm stack --profile prod up -d --build
pnpm stack --profile prod down
```

The server routes are `/health`, `/api/health`, `/api/auth/register`, `/api/auth/login`, `/api/auth/logout`, `/api/auth/me`, `POST /api/v2/tower/play`, `GET` and `PUT /api/v2/tower/save`, and `POST /api/v2/tower/reset`. [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) describes each one.

## Unity scripts

Unity runs only in batch mode through these scripts, one instance per project at a time. Call them from PowerShell as `powershell -ExecutionPolicy Bypass -File scripts/unity/<script>.ps1`.

| Script                                      | What it does                                                                                                                                                                                            |
| ------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `sync.ps1`                                  | Builds the engine DLL and copies it into `apps/unity`, with the art atlases, the music and sound effects, the dev towers and the trace fixtures. The other scripts run it first unless given `-NoSync`. |
| `test.ps1 -Platform EditMode` or `PlayMode` | Runs the tests. `-Filter "A\|B"` runs part of them. Results go to `apps/unity/Logs/<platform>-results.xml`. A full PlayMode run takes up to 10 minutes.                                                 |
| `shots.ps1`                                 | Renders every screenshot of `apps/unity/Assets/TowerMagnate/Dev/shots.json` into `apps/unity/Shots/`. `-Only <prefix>` renders some.                                                                    |
| `build.ps1`                                 | Builds the Windows Mono player into `apps/unity/Build/Release`, or into `apps/unity/Build/Dev` with `-Development`.                                                                                     |
| `perf.ps1`                                  | Builds the development player, runs measured sessions and checks the frame, allocation and GPU budgets. Reports go to `apps/unity/Perf/`.                                                               |
| `ui-setup.ps1`                              | Remakes the UI font assets.                                                                                                                                                                             |

The PlayMode tests in the `Server` category (`LoginRoundTripTests`, `SaveRoundTripTests`) need the stack on port 4101 and are ignored when nothing answers there.

A development player has a console on the key left of 1 (`º` on a Spanish keyboard) and takes `-tm` launch arguments, listed in `apps/unity/Assets/TowerMagnate/Dev/LaunchArguments.cs`. For example, `-tmTower full-15k -tmSpeed 5` starts a dev tower offline, and `-tmConsole "login <user> <password>; hash"` runs console lines once the start flow settles. The game always opens in a bordered window that the player can resize, and the window size is the resolution.

## Checks

```bash
pnpm lint                 # ESLint, then a Prettier check
pnpm typecheck            # runs art:build, then tsc -b
pnpm test                 # runs art:build, then Vitest for the server, the tools and the scripts
pnpm engine-cs:test       # dotnet test packages/engine-cs, about 3 minutes
pnpm engine-cs:bench      # the engine benchmark on a 15,000-person tower
```

Server tests start a postgres container through testcontainers. To use a running postgres instead, set `TEST_DATABASE_URL`; each test file then makes its own scratch database there and drops it afterwards.

`.github/workflows/ci.yml` runs two jobs on every pull request and push to `develop`, `master` and `release/**`: `check` (`pnpm art:build`, `pnpm lint`, `pnpm typecheck`, `pnpm test`) and `engine-cs` (`dotnet test packages/engine-cs`). The Unity tests run only on a machine with Unity, through `scripts/unity/test.ps1`.

## Database

Migrations are plain SQL files in `apps/server/migrations`, applied in name order. Each file runs in its own transaction and is recorded in `schema_migrations` with a checksum, so an applied file must never be edited. Add a new file instead.

The server applies pending migrations on start unless `NODE_ENV=production` (override with `MIGRATE_ON_START`). To run them by hand:

```bash
DATABASE_URL=postgres://tower:tower@localhost:4100/tower_magnate pnpm --filter @tower-magnate/server migrate
```
