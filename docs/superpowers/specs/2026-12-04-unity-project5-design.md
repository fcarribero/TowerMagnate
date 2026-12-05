# Unity port, project 5: audio, parity and removal of the web client

Date: 4 December 2026. Project 5 of `2026-12-02-unity-port-design.md`, which is the binding frame. It builds on project 3 (`2026-12-02-unity-client-design.md`) and project 4 (`2026-12-03-unity-ui-design.md`), and changes the server of project 2 (`2026-12-02-unity-server-design.md`).

## Intent

After this project the Unity client is the only client. It plays the music and the sound effects the web client plays, with the same settings and the same Música window, the parity checklist of project 4 has no open rows, and the web client, the TypeScript engine and everything that only existed for them are gone from the repository and from the server.

Why now: project 4 left audio as the last gap between the clients (the Música button is drawn but disabled, the Menú has no sound rows). The port design planned the removal for this project, and every day both clients live, every engine change has to be made twice (the construction speed change of 4 December touched both engines and regenerated the C# traces from the TypeScript engine).

## Decisions taken by the user (4 December 2026)

- Audio copies the web client: the same twelve tracks, the same effects and triggers, the same settings and the same Música window. Nothing positional.
- Polish is one item: the locked build tools are hidden, as the web client has hidden them since 6a1e2363. The project 4 budget misses, the scrim and glow, the map ruins and IL2CPP stay out of this project.
- The web client, the TypeScript engine, the old server routes and their tables are deleted as part of the project, without asking again.

## Goals

- Music: the twelve tracks of `assets/music/manifest.json` play in shuffled rounds, with the Música window (previous, play, stop, next, volume, title, status, spectrum) and the Música toolbar button enabled.
- Effects: the nine effects the web client fires (below) fire on the same events in Unity, with the same volumes, loops, minimum intervals and ducking.
- Settings: the Menú has "Sonido: sí/no", "Efectos" and "Música" as in the web client, saved in `settings.json`.
- The locked tools are not shown in the build bar.
- Every row of the project 4 parity checklist is either done or deleted with a reason; the three "Project 5" rows are done.
- The repository holds no web client, no TypeScript engine, no `packages/shared` and no `packages/host`. The server runs without them and keeps every route Unity uses. The tables `towers` and `tower_snapshots` are dropped by a migration.
- The C# engine keeps checking itself against the traces and fixtures the TypeScript engine wrote; they stay committed.

## Non-goals

- New sounds, new tracks, positional audio, the three effects the web client never fires (`elevator-move`, `lobby-ambience`, `hotel-newspaper`).
- Ducking the music (the web client does not).
- A replacement for the TypeScript trace and fixture generators. After removal the fixtures are frozen; a later engine change that changes behavior updates the C# tests by hand or regenerates from the C# engine (a later project).
- The project 4 performance misses, IL2CPP, the scrim, the glow and the map ruins colors.
- Moving web saves to the Unity format. Web towers are lost with their tables.

## Anti-goals

- Audio work on the simulation thread or reads of the live state for sound. Sounds come from render frames, engine events and UI actions on the main thread.
- Allocations in a steady frame from the audio code (the project 4 rule for the HUD applies: no managed allocation per frame when nothing plays or changes).
- Deleting anything Unity needs at build time: `tools/art` and its atlases, `tools/sfx`, `assets/`, the committed C# fixtures, `scripts/unity/*`, the v2 routes, the auth routes.

## Audio

### Files

`assets/music/*.mp3` and `manifest.json` (12 tracks, about 68 MB) and `assets/sfx/*.ogg` and `manifest.json` (12 effects) stay where they are, committed. `scripts/unity/sync.ps1` copies the twelve tracks, the twelve `.ogg` effects and both manifests into `apps/unity/Assets/TowerMagnate/Audio/Resources/` (gitignored, as the art is). An `AssetPostprocessor` sets the import settings: music tracks `Streaming`, Vorbis, not preloaded; effects `DecompressOnLoad`. The manifests are read at runtime as `TextAsset`s, so the track list, titles, effect volumes, loops, minimum intervals and duck levels come from the same files the web client reads. The parsers keep the web rules: a bad entry is skipped, a manifest without a list fails loudly.

### Music

As `musicPlaylist.ts` and `musicPlayer.ts`:

- One round plays each track once in a shuffled order (Fisher-Yates). A new round never starts with the track that ended the last one. "Previous" on the first track of a round stays on it.
- A track that ends goes to the next one with a plain cut, no crossfade, no gap.
- Stop pauses and rewinds the current track; play resumes from the start of the current track. Next and previous change the track and play only if music was playing.
- Music starts when the client starts if the saved `playing` is true, including on the start screens. There is no gesture unlock in a desktop client.
- Music is not paused by the game pause or by the window losing focus, as in the web client.
- Volume is `volume / 100`, 0 when sound is off. Music default volume 40, playing true (the web defaults; the project 4 spec table said 70 for music and is corrected here). The Efectos default stays 70.

The Música window copies `music/MusicWindow.tsx`: title "Música", width 300, top right corner; a green display with the track title ("Sin música" with no tracks), scrolling while it plays, and the status "Sonando" or "Detenido"; four buttons "Pista anterior", "Reproducir", "Detener", "Pista siguiente" (play pressed while playing, stop pressed while stopped, all disabled with no tracks); a volume bar 0 to 100 labeled "Volumen", not disabled when sound is off; and the spectrum: 24 bars, 4 px wide, 1 px gap, 32 px high, log bins with the web's treble tilt, colors from #2fbf4a through #d8e83a to #ff4b2b with peaks #c8ffd2, moving only while music plays. The spectrum reads `AudioSource.GetSpectrumData` (256 bins, Blackman-Harris) into a reused buffer, with the web analyser's smoothing 0.7 and range -95 to -20 dB. The toolbar Música button opens and closes it like the other window buttons.

### Effects

| Effect | Fires when | Web source |
| --- | --- | --- |
| `elevator-ding` | a car's doors go from closed to open between two published frames (not on the first frame after a load) | `sfxTriggers.ts:184, 303-313` |
| `construction` | a command the player sent succeeds and is one of buildFloor, buildLobby, buildUnit, buildTransport, buildShaft, addCar, resizeShaft | `sfxTriggers.ts:36-42, 201-215` |
| `demolition` | a successful demolish or removeCar | `sfxTriggers.ts:43-44` |
| `cash-register` | a `UnitMoneyEvent` with amount above 0 (the web's `moneyChanged` with a unit comes from the same engine event) | `sfxTriggers.ts:118-119` |
| `notification` | a news event, unless an alarm starts in the same batch | `sfxTriggers.ts:115, 134-136` |
| `bomb-alarm` (loop) | a bomb decision opens or `news.bombThreat`; stops on `news.bombPaid`, `news.bombFound`, `news.bombExploded`, the decision closing, or a load with no bomb event open | `sfxTriggers.ts:74-89, 113, 233-234, 279-288` |
| `fire-alarm` (loop) | a fire decision opens or `news.fire`; stops on `news.fireOut`, `news.fireHelicopter` | same |
| `wedding-bells` | a wedding completed event | `sfxTriggers.ts:116-117` |
| `ui-click` | any button click in the game UI, except tabs and window close buttons | `App.tsx:228-237` |

Rules, from `sfxCues.ts` and `sfxPlayer.ts`: each trigger sounds once per batch of events (one engine step batch, one command batch); one-shots respect the manifest's `minIntervalMs` on the real clock; loops start once per alarm kind and are not throttled; an effect with a duck level (the alarms, 0.5) lowers every other effect, loops included, to that level with a 100 ms ramp down and a 300 ms ramp up, the lowest duck level wins, the music is not ducked. Effect gain is the manifest volume times the Efectos volume over 100, 0 when sound is off; a one-shot with gain 0 is skipped, a loop still starts at gain 0 so it is heard when the volume comes back.

The C# engine already has every event the table needs: `NewsEvent` (with the `news.*` key), `UnitMoneyEvent`, `DecisionOpenedEvent`, `DecisionClosedEvent`, `WeddingCompletedEvent`. The car doors are in the client's frames (`CarView.DoorsOpen`, `CarFrameBuilder`). No engine change is needed; if a piece turns out to be missing on the main thread, it is added in the client's view builders, not in `packages/engine-cs`.

Implementation: one `AudioDirector` MonoBehaviour on the bootstrap, a small pool of `AudioSource`s for one-shots (8, the oldest stolen) and one source per loop. Triggers arrive through the same event paths the UI uses (`UiRoot` engine events, the command results the UI already reads, frame updates for the car doors). The trigger mapping and the cue rules are plain C# classes in `Core` with EditMode tests, as the web keeps them pure in `sfxTriggers.ts` and `sfxCues.ts`.

### Settings

`ClientSettings` gains `sound: { muted, volume }` (default not muted, 70) and `music: { volume, playing }` (default 40, true), saved in `settings.json` with the rest. The Menú gets, first, as in `GameMenu.tsx`: a toggle "Sonido: sí" / "Sonido: no", a slider "Efectos" 0 to 100 and a slider "Música" 0 to 100, both disabled while sound is off. The Música window's volume bar and the Menú's Música slider are the same value. The strings exist in `es.json` already.

## Locked tools

`ToolbarModel` leaves out tools the player has not unlocked, as `Toolbar.tsx` does since 6a1e2363: locked tools are not drawn, a category with no unlocked tool has no tab, and the open tab falls back to the first visible category. The project 4 shot `u4-buildbar-locked` and its tests change to show that locked tools are absent.

## Parity check

Walk the project 4 checklist (`2026-12-03-unity-ui-design.md`, "Parity checklist") row by row: run the named tests and shots, compare each shot against the web client's screen while the web client still exists, and record the result in `docs/superpowers/specs/2026-12-04-unity-parity-report.md`. A row whose Unity side is missing or wrong is fixed in this project if it is a small fix (one or two files); a larger gap is written in the report as an open item for the user. The three "Project 5" rows (Música button and window, sound settings, UI click and event sounds) are done by the audio work above. The parity check, including every web comparison, finishes before removal step 1 starts, so the web client can be looked at. Open items in the report do not stop the removal; the user decided the removal goes ahead.

## Removal

Order, each step a commit that leaves the build and the tests green:

1. Freeze the fixtures. Everything under `packages/engine-cs/fixtures/` stays committed. Delete the TypeScript generators `scripts/engine-cs/traces.ts`, `state-fixtures.ts`, `js-fixtures.ts`, `client-fixtures.ts` and `scripts/unity/strings.ts` (its output `es.json` is edited by hand now), the root script `engine-cs:traces`, and any C# test comment that tells the reader to rerun them gets a note that the fixtures are frozen.
2. Server: move `credentialsSchema` and the `AuthUser`, `AuthErrorBody` and `Credentials` types into `apps/server` (with zod as a direct dependency). Remove `getServerInfo` and the other `index.ts` exports of shared constants if nothing uses them. Unregister and delete the old tower routes (`/api/account`, `/api/tower`, `/api/tower/play`, `/api/tower/state`, `/api/tower/reset`), `src/towers/`, `snapshots.ts`, the web statics (`webStatics.ts`, `webDir`, `WEB_DIR`), the testing helpers and the bench that used the engine. Rewrite the v2 route tests that used the old helpers or called old routes. Remove the engine and shared dependencies from `apps/server/package.json`. The `towers-v2/imports.test.ts` guard stays.
3. Database: add `apps/server/migrations/0007_drop_web_towers.sql` (drop `tower_snapshots`, then `towers`) and update `migrations.test.ts`. Applied migrations are never edited. The v2 tables reference only `users`, so nothing else depends on the dropped tables. Before the migration runs on the local stack, the builder dumps both tables to a file outside the repository (`pg_dump`), so the data is not lost by accident. A production deploy is out of scope; the report tells the user the migration drops these tables wherever it runs (`MIGRATE_ON_START` in the prod compose).
4. Delete `apps/web`, `packages/engine`, `packages/host`, `packages/shared`, `e2e/` and the Playwright setup, `tests/engine-*.test.ts`, and the root scripts in `scripts/` that import the engine (the benches, balance and count scripts, `perf-stress.ts`).
5. Repository config: root `package.json` scripts and dev dependencies, `tsconfig.json` references, `vitest.config.ts`, `eslint.config.js` blocks, `.gitignore` web entries, the CI workflows (keep lint, typecheck and tests of what remains, the server tests against Postgres, the C# tests; drop web, engine, bench and e2e jobs), `docker-compose.yml` (drop the `web` service and the engine, shared, host and web volumes), `docker/prod/Dockerfile` (server only), `pnpm install` to refresh the lockfile.
6. `tools/art`: stop writing `apps/web/src/render/atlasManifest.ts` and `stressPalette.ts`; keep the atlases in `assets/atlases/` that the Unity sync copies. Check whether the Unity side reads anything the stress palette carried (it has its own port); if not, delete those two writers.
7. Docs: `README.md` and `docs/ARCHITECTURE.md` describe the Unity client, the C# engine and the server as they are. Historical specs and plans stay as they are.

After the last step: `pnpm stack restart server` (the web container is gone), the server tests pass, Unity logs in, plays, saves and loads against the restarted server, and the C# tests pass on the frozen fixtures.

## Testing

- EditMode: manifest parsing for music and effects, playlist order rules, cue rules (batch dedupe, intervals, ducking levels, gain), trigger mapping from engine events and commands, the car door edge from two frames, settings load and save with the new fields and old files without them, the toolbar without locked tools.
- PlayMode: the Música window opens from the toolbar, its buttons change the playlist state, the spectrum moves only while playing; the Menú sound rows; a UI click plays `ui-click`; a scripted bomb starts and stops `bomb-alarm` and ducks a one-shot; the HUD steady-frame allocation test still passes with audio running.
- Shots: `p5-music`, `p5-menu-sound`, and the changed `u4-buildbar-locked`.
- Server: the remaining suite after removal, plus a test that the old routes return 404.
- C#: `dotnet test packages/engine-cs` on the frozen fixtures.

## Left to the builder

- How the audio code finds the batches (which existing event hook in `UiRoot` or `SimHost` carries engine events, command results and frames to the main thread).
- The exact USS of the Música window, within the Obra tokens and the web layout above.
- Whether the parity report needs a shot of the web client per row or a written comparison is enough where the shot exists from project 4.
