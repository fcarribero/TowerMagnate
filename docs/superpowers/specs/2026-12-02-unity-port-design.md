# Unity port

Date: 2 December 2026. Replaces the web client of `docs/ARCHITECTURE.md` with a Unity client for PC. This document has two parts: the frame for the whole port, and the design of the first project, the C# engine library. Projects 2 to 5 get their own design documents when their turn comes.

## Intent

The whole game is rewritten as a Unity application for Windows PC. The simulation runs entirely in the client. The backend keeps running on a server and for now only stores saved games.

The game will get online features later. When it does, the server will act as an arbiter that can check what a client says happened, to prevent cheating. That is out of scope now, but the port must leave the door open: the simulation code has to be something a .NET server can run later without a rewrite.

The view changes from the flat 2D cut to a 3D scene seen from the side. The existing 2D art is kept.

## Goals

- A Unity client for Windows PC that plays the full game the web client plays today.
- The simulation lives in a standalone C# library with no Unity references, so a future .NET arbiter can run the same code.
- The rules and balance of the game stay the same as the TypeScript engine. A tower built the same way with the same seed behaves the same.
- The backend stores and serves saves for the Unity client.

## Non-goals

- Anti-cheat and the arbiter. The server does not run any simulation in this work.
- Other platforms: no WebGL, mobile or console.
- Loading saves made by the web client. Players start new towers. The C# engine defines its own save format.
- Rebalancing or redesigning game rules during the port.
- Rewriting the server in .NET.

## Anti-goals

- Two engines (TypeScript and C#) maintained side by side once the port is done.
- Simulation code that depends on Unity time, Unity random, frames or scene objects.
- Simulation work making camera movement or animation stutter.

## Decisions made with the user

- Platform: Windows PC only.
- All simulation runs in the Unity client. The server runs none.
- The server only stores saves for now (approach A below).
- The engine is a central C# library outside the Unity project.
- Saves start from zero; no compatibility with current saves.
- View: side perspective in a 3D scene, with a camera close to orthographic (perspective with a narrow field of view). Each unit is a 3D box. People and props are flat quads that use the existing 2D sprites and are placed at a depth set by the layer they occupy. Elevators are 3D objects.
- Rendering: URP with HDR on, bloom, and depth of field (focus blur) as post-processing. Details go in the project 3 design: focus distance follows the plane of the tower front so the tower stays sharp and the background city blurs, and which depth of field mode (Gaussian or Bokeh) is picked after measuring cost.
- Order of projects: as listed under "Projects".
- Engine freeze: from 2 December 2026, `packages/engine` and `packages/shared` get bug fixes only, no new game features, until the C# engine is done. New features resume in C#. A bug fix that changes rules is mirrored in C# and the traces are regenerated.

## Approaches

For the server:

- A. Keep the current Node and Fastify server and store the save as an opaque blob. Today `PUT /api/tower/state` validates by opening the state with the TypeScript `deserializeState`; that cannot read C# saves, so the server checks only size, schema version and the play token. When the arbiter arrives, it is a separate .NET service that uses the C# engine library, and the Node server hands it saves.
- B. Rewrite the server in ASP.NET Core now, so one language covers everything and the server can validate saves with the C# engine from day one. This rewrites auth, sessions, migrations and tests that work today, for an arbiter that does not exist yet.

Picked: A. It is the smallest change that gives Unity a place to store saves.

For where the simulation code lives:

- Central library. The engine is its own C# project (.NET Standard 2.1) with no Unity references. Unity consumes it as a compiled assembly. Tests run with `dotnet test` in seconds, determinism is protected because Unity time and random are not reachable, and a .NET arbiter can reference the same assembly later.
- Inside the Unity project. Simulation scripts in `Assets/` next to rendering. Faster to start, but logic tends to mix with scene code, tests need the Unity Test Runner, and the arbiter would need the code pulled apart first.

Picked: central library.

For the engine port itself: a module by module port that keeps the TypeScript structure and rules, rather than a redesign. A redesign during the port would mix two risks and make it impossible to compare results against the current engine.

## Projects

1. C# engine library and its tests, with no Unity. Designed below.
2. Server changes for the Unity client.
3. Unity client: host (clock, saving), 3D scene, camera, units, sprites, elevators.
4. In-game UI in Unity: toolbar, status bar, windows, panels, notices, login.
5. Audio, polish, feature parity check, and removal of the web client and the TypeScript engine.

The web client stays frozen (bug fixes only) until project 5 removes it.

## Repository layout

The Unity port lives in the same repository, on `develop`.

- `packages/engine-cs/` holds the C# solution: `TowerMagnate.Engine` (the engine plus what it needs from `packages/shared`: types, unit catalog, balance constants, commands, events), and `TowerMagnate.Engine.Tests`.
- `apps/unity/` holds the Unity project (project 3).
- The Node packages stay where they are until project 5.

## Project 1: C# engine library

### What gets ported

From `packages/engine/src` (about 28,400 lines, 137 test files, 26,000 lines of tests) and the parts of `packages/shared/src` the engine imports (types, `UNIT_CATALOG`, `PERSON_KINDS`, balance constants, `NEWS_RULES`, pricing, stress score, levels, names, people schedules).

Everything in the engine is ported except:

- `migrations/` (1,321 lines). Saves start from zero, so there is nothing to migrate. The C# save carries a `schemaVersion` starting at 1 so future migrations have a place to go.
- The protocol and zod schemas in `packages/shared/src/protocol`. Those belong to the host and the web transport; the Unity host is project 3.

`packages/host` (runner, snapshots, deltas, inspect) is not part of project 1. The Unity host in project 3 decides what it needs from it.

### Public surface

The same shape as the TypeScript engine: a pure function from (state, queued commands, step count) to (new state, events). No network, no disk, no system clock, no threads. Commands are validated inside the engine and rejected with an error code. Rules and catalog are passed in, as `createEngine(rules)` does today.

Plus: create a new tower from a seed, serialize and deserialize state, and hash state.

### Determinism

The engine must give the same result for the same state and commands on any machine and on both Mono/IL2CPP (Unity) and CoreCLR (a future server). This is what makes the arbiter possible later.

- The random generator is the same sfc32 with splitmix32 seeding as `rng.ts`, using `uint` arithmetic. Same seed, same draws as TypeScript.
- Iteration order must be stable. Where TypeScript relies on `Map` and `Set` insertion order, the C# code uses collections with a defined order (lists, or dictionaries never iterated without sorting). `Dictionary` enumeration order is not relied on.
- Arithmetic stays in `double`, like JavaScript, so results match the TypeScript engine. Basic operations and `Math.Sqrt` are exact under IEEE 754. `Math.Sin`, `Math.Cos`, `Math.Pow`, `Math.Exp` and `Math.Log` can differ between runtimes; they are used in `weather.ts` and `energy.ts`. These are replaced with deterministic versions (lookup tables or polynomial approximations written in the engine) in both the C# engine and, temporarily, the reference run below, so outputs still match.
- No `float`, no `decimal`, no `DateTime`. The game calendar stays the custom one from `calendar.ts`.
- Integer behavior that JavaScript gets from `>>> 0`, `| 0` and `Math.imul` is written with explicit `uint`/`int` casts and `unchecked`.

### Checking the port against the TypeScript engine

The TypeScript engine is the reference until the port is done. A small Node script runs a fixed set of scenarios (the ones in `packages/engine/src/scenarios`, plus the progression bot from `testing/progression-bot.ts`) and writes a trace: for each game day, a canonical JSON dump of the state and the list of events. The C# tests run the same scenarios and compare their own canonical dump day by day. The first day that differs points at the module to fix.

The canonical dump is a format for comparison only (sorted keys, fixed number formatting). It is not the save format.

When project 5 removes the TypeScript engine, the traces are kept as fixtures in `packages/engine-cs` so the C# engine keeps checking itself against them.

### Tests

The TypeScript unit tests are ported with their modules. The scenario tests from `packages/engine/src/scenarios` are ported in full, including `long-run-determinism`. A test runs a long scenario twice and compares hashes, as today.

### Save format

JSON compressed with gzip, as today, with `schemaVersion: 1`. The server stores it without reading it.

### Performance

A full tower (15,000 people) must step at least at the top game speed on a mid-range PC without using more than one core. The existing benchmarks (`bench:people`, `bench:routes`, `bench:transport`) are ported as console programs to measure it. Allocations in the step loop are kept low, because Unity's garbage collector pauses would show as stutter.

### Done when

- All ported unit and scenario tests pass with `dotnet test`.
- The C# traces match the TypeScript traces for every reference scenario.
- The library builds as .NET Standard 2.1 and loads in a Unity project.
- The benchmarks meet the performance target above.

### Calls made during review

These were settled by the author, not the user, and can be changed.

- State model. The C# state mirrors the TypeScript `TowerState` shape field by field, with the same names in the JSON. This keeps the port mechanical and the trace comparison a plain text diff. Inside a step, the C# engine mutates the state in place; the copy-on-write in `step-copy.ts` exists for the web host's diffing and is not ported. The Unity host (project 3) takes whatever copies it needs for rendering.
- Hash. The C# `hashState` uses the same canonical JSON and FNV-1a as `hash.ts`, so a C# hash equals the TypeScript hash for the same state. Doubles are written in the shortest round-trip form, as JavaScript does.
- Catalog and balance data. `UNIT_CATALOG`, balance constants, `NEWS_RULES`, names and schedules are hand-ported to C# code. They are data a builder reads once; a code generator would cost more than it saves for one port.
- Trig and power. The deterministic replacements go into the TypeScript engine on `develop` as well, in `weather.ts` and `energy.ts`, with their TypeScript tests updated. The web game changes in tiny ways in weather and energy numbers, which is acceptable because it is frozen and saves start from zero anyway.
- Performance target. Top speed is speed 5. The target: a generated tower with 15,000 people steps at speed 5 using at most half of one core of a 2020 mid-range desktop CPU (for example a Ryzen 5 3600), measured with the ported `bench:people` setup. The benchmark tower is the generated one the TypeScript benchmarks use today.
- Traces. Reference scenarios are the eight files in `packages/engine/src/scenarios` and a 60 game day progression bot run, all with fixed seeds. The trace stores one state hash per game day plus the event list; the full canonical dump is written only when hashes differ, to find the field that differs. Hash traces go into git under `packages/engine-cs/fixtures/`.
- Tests. All TypeScript unit tests are ported with their modules. Trace comparison does not replace them, because unit tests point at the broken rule and traces only at the broken day.

## Left to the builder

- How to split the port into tasks and in which order to port modules (bottom-up from `rng`, `calendar`, `grid` and the shared catalog is the obvious start).
- C# naming and project layout inside `packages/engine-cs`, the JSON library, and the test framework.
- The exact deterministic replacement for the trig and power functions, as long as TypeScript and C# use the same one.
- How Unity picks up the compiled assembly (copy step, local package, or source folder with an assembly definition).
- The Unity version, to be picked in project 3.
