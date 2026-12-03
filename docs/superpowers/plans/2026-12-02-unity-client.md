# Unity client implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Unity 6000.6.3f1 application in `apps/unity` that loads a tower, runs the C# engine on its own simulation thread at the five game speeds, draws the tower as a 3D diorama seen from the side with the web client's art, and saves through `/api/v2/tower`, with the project 1 carryover (M0) closed first.

**Architecture:** Four runtime assemblies. `TowerMagnate.Client.Core` (no `UnityEngine`) holds the host: one simulation thread that owns the `TowerState` and is the only caller of the engine, a `Stopwatch` clock, a command queue, render frames handed to the main thread through a lock-free triple buffer, C# ports of the web view and plan code, and the save client. `TowerMagnate.Client.Scene` draws the frames with GPU instancing (`Graphics.RenderMeshIndirect`, per chunk of 8 levels) and hand-written URP shaders, under a narrow-angle perspective camera that zooms by dolly. `TowerMagnate.Client.Dev` holds the console, overlay, screenshot and performance runners. An editor-only `TowerMagnate.Client.Editor` assembly holds project setup, the engine stamp check and the player build.

**Tech Stack:** Unity 6000.6.3f1, URP 17.6.0 (the version bound to the editor), Input System 1.20.0, Test Framework 1.8.0, `com.unity.nuget.newtonsoft-json` 3.2.1, Mono scripting backend, .NET Standard 2.1 API level, Direct3D 11, C# 9 with nullable annotations on (a `csc.rsp` per assembly). The engine DLL comes from `packages/engine-cs` (.NET 10 SDK to build it). PowerShell 5.1 scripts. Node 22 and tsx for the TypeScript fixture script.

**Spec:** `docs/superpowers/specs/2026-12-02-unity-client-design.md` (binding), with the frame `docs/superpowers/specs/2026-12-02-unity-port-design.md` and the server API `docs/superpowers/specs/2026-12-02-unity-server-design.md`.

## Global Constraints

- Unity editor: `Z:\Apps\6000.6.3f1\Editor\Unity.exe`. Scripts take `-Editor <path>`, then `$env:UNITY_EDITOR`, then that path. `UNITY_EDITOR` is not set on this machine; `unity-check.ps1` gets the same fallback in Task 3 (today it falls back to `unity editors list`).
- This machine has the Mono Windows player module and WebGL only: no IL2CPP variation and no Visual C++ tools. Nothing in this plan installs them (Task 4).
- Never open `apps/unity` in a GUI editor. The user's open editor may hold another project. Every Unity run is batch mode.
- Only one batch instance may open `apps/unity` at a time. Tasks run one after another, never in parallel. `scripts/unity/test.ps1`, `shots.ps1` and `perf.ps1` stop with an error when `apps/unity/Temp/UnityLockfile` is held.
- Batch method runs: `Unity.exe -batchmode -nographics -projectPath apps/unity -executeMethod <Class.Method> -logFile <log> -quit`. The one exception is `TowerMagnate.Client.Editor.BatchPlay.Run` (Task 10), which enters play mode and ends the editor itself with `EditorApplication.Exit`, so it runs without `-quit`. Test runs: `-batchmode [-nographics] -projectPath apps/unity -runTests -testPlatform EditMode|PlayMode -testResults <xml> -logFile <log> [-testFilter <regex>]`, without `-quit` (it makes the editor exit before the tests run). `test.ps1` passes `-nographics` for EditMode only. PlayMode tests, `BatchPlay` runs and screenshot runs omit it, because chunk and people renderers, compute probes and texture loads need the GPU (an RTX 3060 Ti on this machine).
- Project: `apps/unity`, build target Windows x86-64 (`StandaloneWindows64`), Direct3D 11 only, linear color space, Mono backend, API compatibility .NET Standard 2.1, incremental GC on, Input System as the only input handler, frame timing stats on, MSAA off, HDR on.
- Packages pinned in `apps/unity/Packages/manifest.json`: `com.unity.render-pipelines.universal` 17.6.0, `com.unity.inputsystem` 1.20.0, `com.unity.test-framework` 1.8.0, `com.unity.nuget.newtonsoft-json` 3.2.1. Burst, Collections and Mathematics are not added unless a task's measurement asks for them.
- Code under `apps/unity/Assets/TowerMagnate/`: `Core/` (`TowerMagnate.Client.Core`, `noEngineReferences: true`), `Scene/` (`TowerMagnate.Client.Scene`), `Dev/` (`TowerMagnate.Client.Dev`, `defineConstraints: ["UNITY_EDITOR || DEVELOPMENT_BUILD"]`), `Editor/` (`TowerMagnate.Client.Editor`, Editor platform only), `Tests/EditMode/` (`TowerMagnate.Client.Tests.EditMode`), `Tests/PlayMode/` (`TowerMagnate.Client.Tests.PlayMode`), `Shaders/` (`.shader`, `.hlsl` and `.compute`, no Shader Graph), `Scenes/Tower.unity` (one bootstrap object; everything else is made from code).
- Every asmdef folder has a `csc.rsp` with `-nullable:enable`, so `?` on reference types compiles without CS8632 under Unity's C# 9.
- Scene never references Dev. Dev code attaches itself to `TowerBootstrap` at startup (Task 10), so a release player without the Dev assembly builds and runs. Any task that adds a renderer or a scene component lists `Scene/TowerBootstrap.cs`, which creates it and feeds it from `FrameTaken`.
- Namespaces match the assembly names. C# file per class, PascalCase. Test classes end in `Tests`; NUnit test names are PascalCase sentences (`GapOverTwoMinutesCountsAsPause`).
- Engine DLL: `apps/unity/Assets/Plugins/TowerMagnate.Engine/TowerMagnate.Engine.dll` and `.pdb`, copied by `scripts/unity/sync.ps1`, ignored by git. The folder `.meta` and the DLL `.meta` are committed with fixed GUIDs: folder `5e0c2a77d1a94f0b8f3b6c1d2e4a9b10`, DLL `9b1f4c3e2a7d4e6f8a0b1c2d3e4f5a61`, PDB `0d2e3f4a5b6c4d7e8f9a0b1c2d3e4f72`. Their parents are committed too, so Unity never writes random GUIDs for them: `Assets/Plugins.meta` `3a7c1e5b9d2f4a60b8c4d1e2f3a4b5c6`, `Assets/StreamingAssets.meta` `6b8d2f4a1c3e4b5d9e0f1a2b3c4d5e6f`. Plugin settings: Editor and Standalone Win64 only, `validateReferences: 0`. Unity deletes an orphan `.meta` when it starts without the DLL, so `test.ps1 -NoSync`, `shots.ps1 -NoSync` and `perf.ps1 -NoSync` refuse to run when the DLL is missing.
- Art: atlases copied by `sync.ps1` to `apps/unity/Assets/StreamingAssets/Art/` and loaded at runtime with `Texture2D.LoadImage`: sRGB, clamp, no mipmaps (Task 28 may allow them for the sky atlases only, if the pan shots shimmer), made non-readable. Filter mode is `Bilinear` with texel snapping in the shader, as the amended spec says (see Task 11). No Unity `Sprite` objects.
- Dev towers in `apps/unity/Assets/StreamingAssets/DevTowers/`: `state-<name>.json` for `hundred-floor`, `vertical-slice`, `ten-floor-office`, `every-unit`, `event-showcase`, `vip-wedding`, `bomb-search`, and `full-15k.tmsave`. Ignored by git.
- `apps/unity/.gitignore`: `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Build/`, `Shots/`, `Perf/`, `obj/`, `*.csproj`, `*.sln`, `Assets/Plugins/TowerMagnate.Engine/*.dll`, `Assets/Plugins/TowerMagnate.Engine/*.pdb`, `Assets/Plugins/TowerMagnate.Engine/engine.stamp`, `Assets/StreamingAssets/Art/`, `Assets/StreamingAssets/Art.meta`, `Assets/StreamingAssets/DevTowers/`, `Assets/StreamingAssets/DevTowers.meta`, `Assets/TowerMagnate/Tests/EditMode/Generated/`, `Assets/TowerMagnate/Tests/EditMode/Generated.meta`.
- Threads: the main thread does input, camera, takes frames, uploads GPU buffers and draws. The simulation thread (`TowerMagnate.Sim`, background, normal priority) owns the `TowerState` and is the only code that calls the engine: `Engine.Step`, `EngineApi.*`, `HashState`, `TowerState.Clone`, `DeserializeState`, `FromGzip`, `CommandConverter` JSON parsing, and every static module (`People`, `Trek`, `Grid`, `Weather`, `Population`, `Events.View`, ...). The save worker (`Task`) runs `EngineApi.ToGzip` on a clone (if Task 2 allows it) and HTTP, and never sees the live state.
- No engine call on the main thread. Code in `Scene/` and `Dev/` may use `TowerMagnate.Engine.Shared` data types (`Command` subclasses, `CommandResult`, `EngineEvent`) and nothing else from the engine. `MainThreadRulesTests` (Task 8) scans the sources and fails on `EngineApi`, `using TowerMagnate.Engine;` or `TowerMagnate.Engine.` not followed by `Shared.`.
- No waiting between threads: the main thread never blocks on the simulation thread and the reverse, except `SimHost.Shutdown` on quit.
- No managed allocation on the main thread in a steady frame (overlay and console hidden). Arrays inside render frames grow by doubling on the simulation thread only.
- No GameObject per person, prop, unit, car or shaft. Instances live in `GraphicsBuffer`s.
- No people in prop or unit art. Beds, desks and seats stay empty.
- No game rules in the client. Anything that decides an outcome stays in the engine.
- Coordinates: 1 world unit = 1 column = 8 art pixels; 1 art pixel = 0.125 units; a floor is 4 units; `y = (levelIndex - 10) * 4`; `z` grows away from the camera; the tower front is `z = 0`.
- Clock: 6 steps per real second at speed 1; multipliers `{0, 1, 2, 5, 10, 20}` for speeds 0 (pause) to 5; 8,640 steps a day; a gap over 120 real seconds counts as a pause; the clock holds while `starsPending`. A host starts at speed 1 unless `SimHostOptions.InitialSpeed` (or `-tmSpeed`) says otherwise. Any test or script that compares hashes sets speed 0 before the first hash and before the save it compares against.
- Saves: every 30 s of real time while running, 5 s after an accepted command, retries at 5, 15, 30, 60 s (60 repeats), "saving is failing" after 120 s, one last save on quit with a 5 s limit, headers `x-play-token` and `x-save-schema-version: 1`.
- Budgets (dev PC, Ryzen 7 5800X and RTX 3060 Ti, 15k tower, speed 5, 1920x1080, zoom 2): frame p99 under 12 ms over 5 minutes at 60 fps with VSync; main thread under 4 ms steady and under 8 ms in a chunk rebuild frame; GPU under 6 ms with post under 1.5 ms; under 300 draw calls at zoom 1; median Mono step at most 5.8 ms; publish under 0.5 ms; 0 bytes of `GC Allocated In Frame` on the main thread in steady frames; no GC frame over 25 ms; at most one GC-attributed frame over 16.7 ms a minute; clone under 10 ms; serialize and gzip under 3 s; load under 5 s.
- Fixtures written by TypeScript live in `packages/engine-cs/fixtures/client/`, are generated by `scripts/engine-cs/client-fixtures.ts`, are committed, and are never edited by hand. EditMode tests read them from `Path.GetFullPath("../../packages/engine-cs/fixtures/client")` (the editor's working directory is `apps/unity`) through `FixturePaths.Client`.
- Every test, screenshot and performance script runs `scripts/unity/sync.ps1` first (`-NoSync` skips it for repeat runs inside one task).
- Commits: straight to `develop`, one per task (Task 1 may need two; Task 30 commits each engine allocation fix on its own), plain English messages in the style of the repository log ("Add the simulation host"), no tool attribution and no `Co-Authored-By` trailer. Commit only the files the task names. After a commit that touches `packages/engine` or `packages/shared` (Task 1), run `pnpm stack restart web server`. Commits that touch only `apps/unity`, `scripts/unity`, `scripts/engine-cs` or `packages/engine-cs` change nothing the stack serves and skip the restart.
- Do not touch `apps/server`. Another agent owns it.

## Review Focus

1. Lost play after a crash, a dropped connection or a second machine. A save must never leave a half-written local file, a stale token must stop the clock and saving, and an offline session must not overwrite a newer server save. Tests: `LocalSaveStoreTests.WriteThatFailsBeforeRenameKeepsThePreviousCopy` and `LocalSaveStoreTests.CrashBetweenTheTwoRenamesKeepsAUsableSave` (Task 18) and `StartFlowTests.NewerServerSaveWinsAndLocalCopyBecomesConflictFile` (Task 19).
2. Time jumps after the PC sleeps or a debugger break, and the clock running while the stars dialog is pending. Test: `GameClockTests.GapOverTwoMinutesCountsAsPause` and `GameClockTests.StarsPendingHoldsAndReanchorsOnRelease` (Task 6).
3. People jumping backwards or sliding between floors. The render step must never go backwards within a tower and must reset when the tower is replaced, the "from" position must be the drawn one, and a person who changed level (not riding) must snap. Tests: `RenderClockTests.RenderStepNeverGoesBackwards` and `RenderClockTests.ReplaceResetsTheRenderStep` (Task 22) and `PeopleMergeTests.LevelChangeWithoutRideSnaps` (Task 21).
4. Off-by-one floors around the missing level 0 and the basement: level -1 directly under level 1, picking at cell edges. Test: `WorldMapTests.LevelMinusOneSitsDirectlyUnderLevelOne` and `WorldMapTests.PickAtCellEdgesRoundTrips` (Task 12), and `StructurePlanTests.RowLookupUsesTheDenseIndex` (Task 14).
5. Torn or raced data between threads: a frame read while it is written, or an engine static memo used from two threads. Tests: `TripleBufferTests.TwoThreadsNeverSeeATornOrSkippedFrame` (Task 7), `SerializerThreadTests.GzipOfACloneWhileSteppingMatchesSequentialGzip` (Task 2) and `MainThreadRulesTests.SceneAndDevNeverCallTheEngine` (Task 8).

## Commands used by every task

- Sync: `powershell -ExecutionPolicy Bypass -File scripts/unity/sync.ps1`
- EditMode tests: `powershell -ExecutionPolicy Bypass -File scripts/unity/test.ps1 -Platform EditMode [-Filter <regex>] [-NoSync]`. Prints `EditMode: <n> passed, <m> failed, <k> skipped` and each failure's name and message; exit code 0 only when nothing failed.
- PlayMode tests: the same with `-Platform PlayMode`.
- Screenshots: `powershell -ExecutionPolicy Bypass -File scripts/unity/shots.ps1 [-Only <name prefix>] [-NoSync]`. Writes `apps/unity/Shots/<name>.png` and prints one line per shot.
- Engine tests: `dotnet test packages/engine-cs --filter "Category!=Slow"` (fast) and `dotnet test packages/engine-cs` (full).
- Unity check: `powershell -ExecutionPolicy Bypass -File scripts/engine-cs/unity-check.ps1 -Editor Z:\Apps\6000.6.3f1\Editor\Unity.exe`.

Every visual verification step: run the shots command, open each named PNG with the image-reading tool, and describe in the task report what it shows (what is drawn, where, colors, anything wrong). A PNG that shows a problem is a failed step.

---

## M0: project 1 carryover

### Task 1: Heat built-cell memo independent of save timing

**Files:**
- Modify: `packages/engine/src/heat.ts` (`builtOf`, lines 62-80), `packages/engine-cs/src/TowerMagnate.Engine/Heat.cs` (`BuiltRefreshMinutes` at line 21; `BuiltMemo`, `BuiltCache`, `BuiltOf`, lines 32-74)
- Modify: `packages/engine-cs/fixtures/traces/*.json`, `packages/engine-cs/fixtures/states/*.json` (regenerated, never by hand)
- Test: `packages/engine/src/heat.test.ts`, `packages/engine-cs/tests/TowerMagnate.Engine.Tests/Engine/HeatTests.cs`, `packages/engine-cs/tests/TowerMagnate.Engine.Tests/Engine/HistoryIndependenceTests.cs`

**Interfaces:**
- Consumes: `state.grid.levels` (TS) and `TowerState.Grid.Levels` (`JsRecord<LevelRow?>`, each with `Structure` spans `X0`, `X1`).
- Produces (same names, private): TS `function builtOf(state: TowerState): Built`; C# `private static Dictionary<double, byte[]> BuiltOf(TowerState state)`. New private helper in both: TS `structureSignature(levels): number`, C# `private static uint StructureSignature(JsRecord<LevelRow?> levels)`.

The fix: the memo is keyed by what the built cells are made of, not by the grid object or the minute. `StructureSignature` is FNV-1a (offset `2166136261`, prime `16777619`, `Math.imul` in TS, `unchecked` `uint` in C#) over, for each level entry in record order with a non-empty structure, the level number and then `x0`, `x1` of every span, each folded in as a 32-bit integer (`level | 0`, `x0 | 0`, `x1 | 0`). The memo holds one entry `{ signature, spans, built }`, where `spans` is a copy of the flat list of `level, x0, x1` values the signature was folded from; it is reused only when the signature matches and the current flat list equals `spans` element by element, so a hash collision can never reuse another layout. `BUILT_REFRESH_MINUTES`/`BuiltRefreshMinutes` and the `WeakMap`/`ConditionalWeakTable` go away.

- [ ] **Step 1: Failing tests.** In `heat.test.ts` add `it('sees a floor added to the same grid record at once')`: build a floor, run one heat pass, push a span into the same `grid.levels[level].structure` array in place, add noise at a column of the new span, and expect the cell to hold the noise. Port it to `HeatTests.cs` as `[Fact(DisplayName = "sees a floor added to the same grid record at once")]`. In `HistoryIndependenceTests.cs` add `[Fact(DisplayName = "gives the same days when saved and loaded off the ten-minute grid after a fire on a two-floor unit")]`: from `MixedTower()`, build a `cinema` (catalog height 2) at a free spot, force a fire on it with `Fire.OpenRandomFire` from a test system at day 1 08:00 (`At(1, 8)`), run to `At(1, 9, 7) + 3` (minute 7 plus 3 steps, not a multiple of 60 steps), then compare two runs over 2 more days: one straight, one with `EngineApi.FromGzip(EngineApi.ToGzip(state))` at that step. Same daily hash and events.
- [ ] **Step 2: Run.** `pnpm --filter @tower-magnate/engine exec vitest run src/heat.test.ts` fails on the new case; `dotnet test packages/engine-cs --filter "FullyQualifiedName~HeatTests|FullyQualifiedName~HistoryIndependenceTests"` fails on both new facts.
- [ ] **Step 3: Implement** the signature memo in TS and C# as described.
- [ ] **Step 4: Regenerate.** `pnpm engine-cs:traces` then `pnpm exec tsx scripts/engine-cs/state-fixtures.ts`.
- [ ] **Step 5: Run.** `pnpm --filter @tower-magnate/engine test` passes; `dotnet test packages/engine-cs` (full) passes, including every trace; `unity-check.ps1` exits 0.
- [ ] **Step 6: Commit** "Key the heat built-cell memo by the floor layout instead of the grid record". Run `pnpm stack restart web server`.

### Task 2: ExactJson depth cap and serializer thread check

**Files:**
- Modify: `packages/engine-cs/src/TowerMagnate.Engine/Js/ExactJson.cs` (`Reader`)
- Test: `packages/engine-cs/tests/TowerMagnate.Engine.Tests/Js/ExactJsonTests.cs`, Create `packages/engine-cs/tests/TowerMagnate.Engine.Tests/Engine/SerializerThreadTests.cs`
- Modify: `packages/engine-cs/README.md` (a "Threads" section)

**Interfaces:**
- Consumes: `ExactJson.Parse(string)`, `Serialization.ToGzip(TowerState)`, `Serialization.FromGzip(byte[])`, `TowerState.Clone()`, `EngineApi.Step`, `EngineApi.HashState`.
- Produces: `public const int ExactJson.MaxDepth = 64;` `ExactJson.Parse(string)` throws `SaveFormatException("JSON nesting deeper than 64")` when an object or array opens at depth 65. `Serialization.DeserializeState` and `FromGzip` let it through unchanged.

- [ ] **Step 1: Failing tests.** `ExactJsonTests`: `[Fact(DisplayName = "reads 64 nested arrays")]` (`new string('[', 64) + new string(']', 64)` parses); `[Fact(DisplayName = "rejects 65 nested arrays with a save format error")]`; `[Fact(DisplayName = "rejects 100000 nested objects without a stack overflow")]` (`{"a":` repeated). `SerializerThreadTests` (`[Trait("Category", "Slow")]`): `[Fact(DisplayName = "gzip of a clone while another thread steps the live state matches sequential gzip")]`: take the `hundred-floor` state fixture, run 1 day, then 20 rounds of: `clone = state.Clone()`, start `Task.Run(() => EngineApi.ToGzip(clone))` while the test thread runs `EngineApi.Step(state, [], 360)`; after both finish, compare the bytes with `EngineApi.ToGzip(clone)` run again alone. Also assert `EngineApi.HashState(EngineApi.FromGzip(bytes)) == EngineApi.HashState(clone)`.
- [ ] **Step 2: Run** `dotnet test packages/engine-cs --filter "FullyQualifiedName~ExactJsonTests|FullyQualifiedName~SerializerThreadTests"`: the depth cases fail (the 100000 case may crash the test host, which counts as failing).
- [ ] **Step 3: Implement** a `depth` counter in `Reader` incremented on `{` and `[`, decremented on close, checked against `MaxDepth`.
- [ ] **Step 4: Read the serializer paths** for shared mutable statics: `Serialization` (`Resolver`, `Settings`, `TextSerializer`, `TreeSerializer`, `JsDoubleConverter`), `JsNumber` (`CachedIntegers` is filled lazily from any thread; each slot is written with an equal immutable string, so a race only computes a string twice) and `ExactJson` (`ExactPowersOfTen` is read-only), `CanonicalJson`, and the `JsRecord` converter. Newtonsoft `JsonSerializer` and `DefaultContractResolver` are documented thread-safe for concurrent serialization once created. Write the outcome in the README "Threads" section: either "serializing a clone is safe on a worker thread while the live state steps" with the list above, or the static that is not safe. When one is not safe, the client moves serialization to the simulation thread (Task 18 reads this section and picks the branch).
- [ ] **Step 5: Run** the filter again: all pass. Run the full engine suite: passes.
- [ ] **Step 6: Commit** "Cap ExactJson nesting at 64 and check saving from a second thread".

### Task 3: 15,000-person tower file and Mono timing in unity-check

**Files:**
- Modify: `packages/engine-cs/bench/TowerMagnate.Engine.Bench/Program.cs` (argument `--write-full-tower <path>`)
- Create: `packages/engine-cs/unity-check/Assets/Editor/MonoTiming.cs`, `packages/engine-cs/unity-check/Assets/Editor/PlayerCheck.cs`, `packages/engine-cs/unity-check/Assets/Scenes/Check.unity` (made by `PlayerCheck.MakeScene`), `packages/engine-cs/unity-check/Assets/Runtime/MonoTimingPlayer.cs`, `packages/engine-cs/unity-check/Assets/Runtime/Runtime.asmdef`, `packages/engine-cs/unity-check/Assets/Runtime/TraceChecks.cs`, `packages/engine-cs/unity-check/Assets/Runtime/TraceEngines.cs`, `packages/engine-cs/unity-check/Assets/Runtime/MonoTimingCore.cs`
- Modify: `packages/engine-cs/unity-check/Assets/Editor/TraceCheck.cs` (becomes a thin editor wrapper), `packages/engine-cs/unity-check/.gitignore` (adds `Build/`), `scripts/engine-cs/unity-check.ps1` (switches `-Timing` and `-Player`, and the `Z:` editor fallback), `packages/engine-cs/README.md`

**Interfaces:**
- Consumes: `FullTowerBench.FullTower()` (bench), `EngineApi.ToGzip`, `EngineApi.FromGzip`, `EngineApi.Step`, `TowerState.Clone()`, `TraceCheck` (existing `unity-check` editor script), the README "Threads" result of Task 2.
- Produces, the runtime split: `TraceCheck.cs` uses `UnityEditor` only for `EditorApplication.Exit`, so its checks move to `Runtime/TraceChecks.cs` (`public static class TraceChecks { public static int RunAll(string fixtureDir, Action<string> log, Action<string> logError); }`, no `UnityEditor`), and `EngineFor` moves to `Runtime/TraceEngines.cs` (`public static class TraceEngines { public static Engine For(string variant, List<ForcedEvent> forced); }`). The editor `TraceCheck.Run` keeps its name and output, calls `TraceChecks.RunAll` with `Fixtures/`, and exits. The timing measurement lives in `Runtime/MonoTimingCore.cs` and is called by both `MonoTiming.Run` (editor) and `MonoTimingPlayer` (player). `TraceEngines.cs` is the one home of the trace engine variants; Task 8's client test copies it through `sync.ps1` instead of keeping a third copy.
- `Runtime/Runtime.asmdef`: name `UnityCheck.Runtime`, `autoReferenced: true` (the `Editor` folder scripts see it), `overrideReferences: true`, `precompiledReferences: ["TowerMagnate.Engine.dll", "Newtonsoft.Json.dll"]` (the DLL `unity-check.ps1` copies to `Assets/Engine/`, and the Newtonsoft package DLL), no platform limits.
- Produces: `dotnet run -c Release --project packages/engine-cs/bench/TowerMagnate.Engine.Bench -- --write-full-tower <path>` writes `EngineApi.ToGzip(FullTowerBench.FullTower())` after `FullTowerBench`'s warm-up day (the state the bench times), and exits 0 without running a bench.
- Produces: `public static class MonoTiming { public static void Run(); }` (editor, `-executeMethod MonoTiming.Run`) and `MonoTimingPlayer` (a `MonoBehaviour` in `Check.unity` that runs the same measurement at startup in a Mono development player and quits). Both log lines that start with `timing:`:
  - `timing: runtime <FrameworkDescription>`
  - `timing: fromGzip <ms>` and `timing: toGzip <ms>` (median of 5 each)
  - `timing: step median <ms> p95 <ms> max <ms> over 600 steps`
  - `timing: save gc collections <n> largest pause <ms>` (during 5 `ToGzip` calls on a clone while the main thread steps; pause from `GC.CollectionCount(0)` deltas and the longest gap between 1 ms ticks of a spinning thread). When the Task 2 README says serializing off the stepping thread is not safe, the 5 `ToGzip` calls run on the stepping thread between steps instead, and the line says `(sequential)`.

- [ ] **Step 1: Failing check.** Move the checks into `Runtime/TraceChecks.cs` and `Runtime/TraceEngines.cs` and make `TraceCheck.Run` the wrapper; run the plain `unity-check.ps1`: still exit 0 with the same output. Add the editor fallback to `unity-check.ps1` (`-Editor`, then `$env:UNITY_EDITOR`, then `Z:\Apps\6000.6.3f1\Editor\Unity.exe`, then the CLI list). Add `-Timing` to `unity-check.ps1`: it runs the bench with `--write-full-tower packages/engine-cs/unity-check/Fixtures/full-15k.tmsave`, then the editor with `-executeMethod MonoTiming.Run`, and fails when the log lacks any of the five `timing:` keys. Run `unity-check.ps1 -Timing`: fails (the bench flag and `MonoTiming` do not exist).
- [ ] **Step 2: Implement** the bench flag, `MonoTimingCore` and `MonoTiming`. `full-15k.tmsave` stays out of git (the existing `Fixtures/` ignore line covers it); add `Build/` to `packages/engine-cs/unity-check/.gitignore`.
- [ ] **Step 3: Run** `unity-check.ps1 -Timing`: exit 0 and the five lines printed.
- [ ] **Step 4: Player.** `-Player` builds `Check.unity` as a Windows x64 Mono development player into `packages/engine-cs/unity-check/Build/Mono/` (`PlayerCheck.Build`, `-executeMethod`, `-quit`), runs it with `-batchmode -nographics -logFile <log> -checkFixtures <absolute path of unity-check/Fixtures>`; `MonoTimingPlayer` runs `TraceChecks.RunAll` on that folder, then the timing, logs both, and quits with exit code 0 only when every check passed. The script checks for `TraceCheck: all checks passed` and the five `timing:` keys. Run `unity-check.ps1 -Player`: exit 0.
- [ ] **Step 5: README.** Add a "Mono timing" table: editor and player columns for each `timing:` value, the date, and the machine. Compare the player's median step with the 5.8 ms budget and say which side it falls on.
- [ ] **Step 6: Run** the plain `unity-check.ps1` (no switches): still exit 0.
- [ ] **Step 7: Commit** "Time the engine under Mono in the editor and a development player".

### Task 4: IL2CPP readiness under Mono

This machine has no Windows IL2CPP player variation (`PlaybackEngines/windowsstandalonesupport` lists Mono variations only) and `vswhere` finds no Visual C++ tools. The user is away, so nothing is installed. The task checks what can be checked without IL2CPP, records "IL2CPP not available on this machine; Mono stays" in the README and the spec, and leaves the spec's switch rule open for the user.

**Files:**
- Modify: `scripts/engine-cs/unity-check.ps1` (switch `-Stripping`), `packages/engine-cs/unity-check/Assets/Editor/PlayerCheck.cs` (`BuildStripped`), `packages/engine-cs/unity-check/Assets/Runtime/TraceChecks.cs` (a `bigint` check), `packages/engine-cs/README.md` ("IL2CPP" section), `docs/superpowers/specs/2026-12-02-unity-client-design.md` (the scripting backend call and the M0 IL2CPP bullet)
- Create: `packages/engine-cs/unity-check/Assets/link.xml`

**Interfaces:**
- Consumes: `TraceChecks.RunAll`, `MonoTimingPlayer` and `PlayerCheck.Build` (Task 3), `JsRecord.cs` (`MakeGenericMethod` at lines 193 and 200), `JsNumber.NativeIsShortest` (`FrameworkDescription` at line 41), the Mono player median step in the README (Task 3).
- Produces: `PlayerCheck.BuildStripped()` builds `Check.unity` as a Mono development player with `ManagedStrippingLevel.High` into `Build/MonoStripped/`. Unity runs the same UnityLinker for Mono and IL2CPP, so this is the nearest check of stripping this machine can make. `TraceChecks.RunAll` gains a `bigint` check that goes through the engine's `BigInteger` paths (`ExactJson` and `JsNumber` parsing of a number text above 2^64 and of a 400-digit exponent case from `js-numbers.json`) and logs `bigint ok` or the failure.
- Produces: `unity-check.ps1 -Stripping` builds and runs that player twice, without and with `Assets/link.xml` (`<assembly fullname="System.Numerics" preserve="all"/>` and `<assembly fullname="TowerMagnate.Engine" preserve="all"/>`, moved aside for the first run), and checks for `TraceCheck: all checks passed` and `bigint ok` in the second run.

- [ ] **Step 1: Record the environment.** List `Z:\Apps\6000.6.3f1\Editor\Data\PlaybackEngines\windowsstandalonesupport\Variations` and run `"C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe" -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64`. Expected: no `il2cpp` variation and no VC tools. Do not install either. If both are present after all, stop and report, because the rest of this task assumes they are not.
- [ ] **Step 2: Failing check.** Add the `bigint` check and `-Stripping`. Run `unity-check.ps1 -Stripping`: fails until `BuildStripped` exists.
- [ ] **Step 3: Implement** `BuildStripped` and `link.xml`. Run `unity-check.ps1 -Stripping`: the run with `link.xml` passes. Record whether the run without it passed, and if not, which check failed (a stripped `BigInteger` member or an engine type removed by the linker).
- [ ] **Step 4: List the `MakeGenericMethod` sites.** `JsRecord.cs` line 193 (`write.MakeGenericMethod(...)`) and line 200 (`read.MakeGenericMethod(...)`) close a generic method over the value type of each `JsRecord<T>` the state holds. List every closed `T` used in `TowerState` and its records (`double`, `string`, `Unit`, `CategoryTotals`, `StopQueues`, `LobbyUpgrades`, `Transport`, `Shaft`, `ConstructionSite`, `LevelRow` and the rest; take the list from the sources with a search for `JsRecord<`, not from this plan). Under IL2CPP each closed method over a value type needs an AOT hint, which would have to live in the engine because the methods are private; write that down and change nothing in the engine.
- [ ] **Step 5: `FrameworkDescription`.** Read the `timing: runtime` line of the Task 3 Mono player log and say which number text path `JsNumber.NativeIsShortest` picks for that text (native shortest only for `.NET <n>` that is not Framework, Native or Core).
- [ ] **Step 6: README "IL2CPP" section:** "IL2CPP not available on this machine; Mono stays", with the Step 1 output; the stripping result and the `link.xml`; the `MakeGenericMethod` sites and the closed types; the `FrameworkDescription` text and the path it picks; det-math under a C++ compiler "not checked: needs IL2CPP". Then the spec's switch rule: give the Mono player median step from Task 3 next to 5.8 ms and write "open for the user: the IL2CPP side cannot be measured here". Whatever the median, the plan carries on with Mono.
- [ ] **Step 7: Spec.** In the client spec, add to the M0 IL2CPP bullet and to the "Scripting backend for the player" call: "IL2CPP not available on this machine (no IL2CPP player module, no Visual C++ tools); Mono stays. The switch rule is open for the user; the README IL2CPP section has the Mono-side results."
- [ ] **Step 8: Run** `unity-check.ps1` (plain), `unity-check.ps1 -Player` and `dotnet test packages/engine-cs --filter "Category!=Slow"`: all pass.
- [ ] **Step 9: Commit** "Record the IL2CPP readiness of the engine under Mono".

---

## M1: the host runs

### Task 5: Unity project, sync script and test runner

**Files:**
- Create: `apps/unity/Packages/manifest.json`, `apps/unity/ProjectSettings/*` (written by Unity, then by `ProjectSetup.Apply`), `apps/unity/.gitignore`
- Create: `apps/unity/Assets/TowerMagnate/Core/TowerMagnate.Client.Core.asmdef`, `Scene/TowerMagnate.Client.Scene.asmdef`, `Dev/TowerMagnate.Client.Dev.asmdef`, `Editor/TowerMagnate.Client.Editor.asmdef`, `Tests/EditMode/TowerMagnate.Client.Tests.EditMode.asmdef`, `Tests/PlayMode/TowerMagnate.Client.Tests.PlayMode.asmdef`
- Create: a `csc.rsp` (`-nullable:enable`) beside each of the six asmdefs, `Core/AssemblyInfo.cs`
- Create: `apps/unity/Assets/TowerMagnate/Editor/ProjectSetup.cs`, `Editor/EngineStampCheck.cs`
- Create: `apps/unity/Assets/Plugins.meta`, `apps/unity/Assets/StreamingAssets.meta`, `apps/unity/Assets/Plugins/TowerMagnate.Engine.meta`, `apps/unity/Assets/Plugins/TowerMagnate.Engine/TowerMagnate.Engine.dll.meta`, `TowerMagnate.Engine.pdb.meta` (fixed GUIDs from the Global Constraints)
- Create: `scripts/unity/sync.ps1`, `scripts/unity/test.ps1`, `scripts/unity/UnityCommon.ps1`
- Test: `apps/unity/Assets/TowerMagnate/Tests/EditMode/EngineLoadsTests.cs`, `Tests/EditMode/FixturePaths.cs` (`Root` is `packages/engine-cs/fixtures`, `Client` is `Root/client`)

**Interfaces:**
- Consumes: `packages/engine-cs/src/TowerMagnate.Engine/TowerMagnate.Engine.csproj` (Release build output `bin/Release/netstandard2.1/`), `pnpm art:build`, the bench flag `--write-full-tower` (Task 3), `EngineApi.NewTower(uint)`, `EngineApi.HashState(TowerState)`.
- Produces: `scripts/unity/UnityCommon.ps1` with `Get-UnityEditor([string]$Editor)`, `Assert-ProjectFree([string]$Project)` (throws when `Temp/UnityLockfile` exists and a `Unity.exe` process has it open), `Invoke-Unity([string[]]$Arguments, [string]$Log)` (Start-Process, `-Wait`, returns the exit code).
- Produces: `sync.ps1 [-SkipArt] [-SkipTowers]`: (1) `dotnet build packages/engine-cs/src/TowerMagnate.Engine/TowerMagnate.Engine.csproj -c Release`, copy the DLL and PDB; (2) write `engine.stamp` as two lines, `commit=<git rev-parse HEAD>` and `sources=<SHA-256 of the sorted relative paths and contents of packages/engine-cs/src/**/*.cs, excluding bin/ and obj/>`; (3) `pnpm art:build`, copy `assets/atlases/*.png` and `*.json` to `StreamingAssets/Art/`; (4) copy the seven `packages/engine-cs/fixtures/states/state-*.json` dev towers (not `state-hashes.json`) to `StreamingAssets/DevTowers/`, and write `full-15k.tmsave` with the Task 3 bench flag when it is missing or older than the engine DLL; (5) from Task 8 on, copy `packages/engine-cs/unity-check/Assets/Runtime/TraceEngines.cs` to `Assets/TowerMagnate/Tests/EditMode/Generated/TraceEngines.cs` (ignored by git with its folder `.meta`).
- Produces: `test.ps1 -Platform EditMode|PlayMode [-Filter <regex>] [-NoSync] [-Editor <path>]`: passes `-nographics` for EditMode only; results in `apps/unity/Logs/<platform>-results.xml`, log in `apps/unity/Logs/<platform>.log`; prints the summary line and failures; exit 1 on any failure or when the XML is missing. With `-NoSync` it stops with an error when `TowerMagnate.Engine.dll` is missing, before Unity can delete the orphan `.meta`.
- Produces: `ProjectSetup.Apply()` (idempotent, `-executeMethod TowerMagnate.Client.Editor.ProjectSetup.Apply`): creates `Assets/TowerMagnate/Settings/URP.asset` and `URP_Renderer.asset` (`UniversalRendererData`, forward), assigns them in Graphics and every Quality level, HDR on, MSAA 1, linear color space, `StandaloneWindows64` target, `GraphicsDeviceType.Direct3D11` only, Mono, `ApiCompatibilityLevel.NET_Standard`, `gcIncremental = true`, `enableFrameTimingStats = true`, `activeInputHandler` = Input System, `insecureHttpOption = DevelopmentOnly`, `runInBackground = true`, VSync count 1, company `TowerMagnate`, product `Tower Magnate`.
- Produces: `EngineStampCheck` (`[InitializeOnLoad]`): recomputes the `sources=` hash the same way and calls `Debug.LogError("Engine DLL is stale: run scripts/unity/sync.ps1")` when it differs or the stamp is missing.
- asmdef settings: Core `noEngineReferences: true`, `overrideReferences: true`, `precompiledReferences: ["TowerMagnate.Engine.dll", "Newtonsoft.Json.dll"]`, `InternalsVisibleTo` through `Core/AssemblyInfo.cs` for `TowerMagnate.Client.Tests.EditMode` and `TowerMagnate.Client.Tests.PlayMode`. Scene references Core, `Unity.RenderPipelines.Universal.Runtime`, `Unity.RenderPipelines.Core.Runtime`, `Unity.InputSystem`, and the engine DLL (for `Shared` types only). Dev references Core, Scene, `Unity.InputSystem`, engine DLL. Editor references Core, Scene, Dev, `Unity.RenderPipelines.Universal.Runtime`, `Unity.RenderPipelines.Core.Runtime` and the engine DLL (`BatchPlay` in Task 10 and `PlayerBuild` in Task 23 need them). Nothing references Dev except Editor and the test assemblies. Tests reference everything plus `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, `nunit.framework.dll`, `defineConstraints: ["UNITY_INCLUDE_TESTS"]`; EditMode tests are Editor-only.

Deviation settled here: the spec says "created from the URP template and trimmed". The only URP template installed is `com.unity.template.urp-blank-17.2.1.tgz`, which pins an older URP and brings sample assets. This task creates an empty project (`Unity.exe -batchmode -createProject apps/unity -quit`), writes the manifest, and runs `ProjectSetup.Apply`, which gives the same end state with nothing to trim. The spec's "Calls made by the author" list records this.

- [ ] **Step 1: Failing test.** `EngineLoadsTests.NewTowerHashMatchesTheEngineTests`: `EngineApi.HashState(EngineApi.NewTower(1))` equals the hash the engine tests expect for seed 1 (`state-hashes.json` holds the seven fixtures only, so run the engine once and hard-code the printed value). `EngineLoadsTests.FixturePathsPointAtTheEngineFixtures`: `Directory.Exists(FixturePaths.Root)` and `FixturePaths.Client == Path.Combine(FixturePaths.Root, "client")` (the `client` folder appears in Task 14).
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode`: fails, because the project and scripts do not exist (the script errors with "apps/unity has no ProjectSettings").
- [ ] **Step 3: Implement**: create the project, manifest, asmdefs, metas, scripts, `ProjectSetup`, `EngineStampCheck`. Run `Unity.exe -batchmode -nographics -projectPath apps/unity -executeMethod TowerMagnate.Client.Editor.ProjectSetup.Apply -logFile apps/unity/Logs/setup.log -quit`, exit 0.
- [ ] **Step 4: Run** `test.ps1 -Platform EditMode`: `EditMode: 2 passed, 0 failed`. Then overwrite the `sources=` line of `engine.stamp` with a wrong hash, run `test.ps1 -Platform EditMode -NoSync`, and check that `apps/unity/Logs/EditMode.log` holds "Engine DLL is stale". Run `sync.ps1` to restore the stamp.
- [ ] **Step 5: Run** `git status`: no `Library/`, DLL, art or dev tower appears as untracked, and no `.meta` other than the committed ones appears under `Assets/` outside `Assets/TowerMagnate/`. Move the DLL aside and run `test.ps1 -Platform EditMode -NoSync`: it refuses with the missing-DLL error; run `sync.ps1` to restore it.
- [ ] **Step 6: Commit** "Add the Unity project, its sync script and test runner".

### Task 6: Game clock

**Files:**
- Create: `apps/unity/Assets/TowerMagnate/Core/Host/GameClock.cs`, `Core/Host/ITickSource.cs`
- Test: `Tests/EditMode/GameClockTests.cs`, `Tests/EditMode/FakeTicks.cs`

**Interfaces:**
- Consumes: `System.Diagnostics.Stopwatch` (through `ITickSource`).
- Produces:
  - `public interface ITickSource { long Now { get; } long TicksPerSecond { get; } }`; `public sealed class StopwatchTicks : ITickSource` (wraps `Stopwatch.GetTimestamp()` and `Stopwatch.Frequency`); tests use `FakeTicks` with `Advance(double seconds)`.
  - `public sealed class GameClock` with `public GameClock(ITickSource ticks, int initialSpeed = 1)`, `public static readonly int[] Multipliers = { 0, 1, 2, 5, 10, 20 };`, `public const double StepsPerRealSecond = 6;`, `public const double MaxGapSeconds = 120;`, `public int Speed { get; }`, `public void SetSpeed(int speed, double currentStep)` (0 to 5, else `ArgumentOutOfRangeException`), `public void Hold(bool held, double currentStep)` (stars pending), `public double TargetStep(double currentStep)` (simulation thread), `public ClockAnchor Anchor { get; }` (immutable, published with `Volatile.Write`), `public double NominalStep(long nowTicks)` (main thread, from `Anchor`, unfloored), `public double StepsPerSecond { get; }` (`6 * Anchor.Multiplier`).
  - `public sealed class ClockAnchor { public readonly long Ticks; public readonly double Step; public readonly int Multiplier; }`. `Multiplier` is the effective one: 0 while paused or held, so `NominalStep` stands still while held instead of running on until the next poll.
  - `SetSpeed`, `Hold` and `TargetStep` run on the simulation thread only. The main thread reads `Anchor`, `NominalStep` and `StepsPerSecond` (Task 22 reaches them through `SimHost.Clock`).

Catch-up algorithm (simulation thread only; `Anchor` is replaced, never mutated, so the main thread reads a consistent one):

```
TargetStep(current):
  now = ticks.Now
  gap = (now - lastPoll) / tps; lastPoll = now
  if gap > MaxGapSeconds: Reanchor(now, current)            // sleep or debugger break: counts as a pause
  if held or multiplier == 0: Reanchor(now, current); return current
  target = anchor.Step + floor((now - anchor.Ticks) / tps * 6 * multiplier)
  maxDue = MaxGapSeconds * 6 * multiplier
  if target - current > maxDue:                               // the simulation fell more than 120 s behind
      Reanchor(now, current + maxDue); target = current + maxDue
  return target
Reanchor(now, step): Anchor = new ClockAnchor(now, step, held ? 0 : multiplier)   // SetSpeed and Hold call it too
```

- [ ] **Step 1: Failing tests** (all with `FakeTicks`, which this task creates: `ITickSource` with `Advance(double seconds)`): `StartsAtSpeedOne`; `SpeedOneGivesSixStepsASecond` (10 s at speed 1 from step 0: target 60); `EachSpeedUsesItsMultiplier` (1 s at speeds 1 to 5: 6, 12, 30, 60, 120); `PauseStopsTarget`; `SpeedChangeReanchorsWithoutJump` (5 s at speed 1, switch to 5 at step 30, 1 s later: 150); `GapOverTwoMinutesCountsAsPause` (poll, advance 121 s, poll: target equals current); `GapUnderTwoMinutesCatchesUp` (advance 119 s at speed 1: target 714); `FallingBehindCapsDebtAtTwoMinutes` (polls every 1 s for 300 s at speed 5 while current stays 0: target never above 14,400); `StarsPendingHoldsAndReanchorsOnRelease` (hold at step 100, advance 50 s, release, advance 1 s at speed 1: 106); `NominalStepIsUnflooredAndMatchesTarget` (`NominalStep` at 0.5 s and speed 1 is 3.0, and `floor` of it equals `TargetStep`); `NominalStepStandsStillWhileHeld` (hold at step 100, advance 0.5 s without a poll: `NominalStep` is 100 and `StepsPerSecond` 0).
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode -Filter GameClockTests`: fails (types missing).
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the same: `11 passed, 0 failed`.
- [ ] **Step 5: Commit** "Add the game clock of the Unity host".

### Task 7: Triple buffer and render frame header

**Files:**
- Create: `Core/Frames/TripleBuffer.cs`, `Core/Frames/RenderFrame.cs`, `Core/Frames/HostPhase.cs`, `Core/Frames/SaveStatus.cs`
- Test: `Tests/EditMode/TripleBufferTests.cs`

**Interfaces:**
- Consumes: nothing beyond `System.Threading` (`Interlocked`, `Volatile`).
- Produces: `public sealed class TripleBuffer<T> where T : class` with `public TripleBuffer(T a, T b, T c)`; simulation side `public T Back { get; }`, `public bool CanPublish { get; }`, `public void Publish()`; main side `public bool TryTake(out T front)`, `public T Front { get; }`.
- Produces: `public sealed class RenderFrame` (fields are public, written only by the simulation thread while the frame is `Back`): `long Sequence; int TowerEpoch` (bumped by every `SimHost.Replace`, so the render clock and the people and car merges know the tower changed); `double Step; double FromStep; double HourOfDay; byte Weather` (0 sunny, 1 cloudy, 2 rain); `bool StarsPending; double Money; int Population; int Speed; HostPhase Phase; SaveStatus Save; double LagSteps; float StepMsLast, StepMsMedian, StepMsMax, PublishMs;` plus the arrays later tasks add (`People`, `Cars`, `Effects`, `Layout`, `Chunks`, `Looks`, `Heat`). `Save` is defined here and only filled by Task 18; no later task adds it again. `public enum HostPhase { Empty, Loading, Running, Stale, Failed }`; `public enum SaveStatus { LocalOnly, Idle, Saving, Saved, Failing, Offline, Stopped, LoggedOut }`.

Protocol (the main thread only reads frames; the simulation thread only writes `Back`):

```
fields: T back (sim), T ready (shared), T front (main), int fresh (0 or 1)
CanPublish  => Volatile.Read(ref fresh) == 0                 // main took the last one
Publish()   : back = Interlocked.Exchange(ref ready, back)    // hand over the filled frame
              Volatile.Write(ref fresh, 1)
TryTake(out f): if Volatile.Read(ref fresh) == 0 { f = front; return false }
              front = Interlocked.Exchange(ref ready, front)
              Volatile.Write(ref fresh, 0); f = front; return true
```

The simulation thread publishes only when `CanPublish`, so publishes and takes alternate and every published frame is taken. The frame published before the current `Back` is always either `ready` or `front`, never `Back`, so the simulation thread may read it (for the people merge) while the main thread reads it too.

- [ ] **Step 1: Failing tests:** `TakeWithoutPublishReturnsFalse`; `PublishThenTakeGivesTheFilledFrame`; `CannotPublishUntilTaken`; `TwoThreadsNeverSeeATornOrSkippedFrame`: a writer thread fills `Back` with `Sequence = n` and an `int[1024]` all equal to `n`, publishes when it can, for n = 1..200,000; the reader thread spins on `TryTake` and checks that each frame's array is uniform and equal to `Sequence`, and that sequences arrive as 1, 2, 3, ... with no gap. 10 s timeout. `PreviousFrameIsNeverBack`: after each publish, the reference the writer kept as "last published" is not `Back`.
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode -Filter TripleBufferTests`: fails.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run**: `5 passed`.
- [ ] **Step 5: Commit** "Add the triple buffer that carries render frames".

### Task 8: Simulation host

**Files:**
- Create: `Core/Host/SimHost.cs`, `Core/Host/SimHostOptions.cs`, `Core/Host/TowerSource.cs`, `Core/Host/SimQuery.cs`, `Core/Host/Queries.cs`, `Core/Host/AppliedCommand.cs`, `Core/Host/StepStats.cs`, `Core/Host/ILog.cs`, `Core/Host/DevRequest.cs`
- Modify: `scripts/unity/sync.ps1` (step 5, the `TraceEngines.cs` copy)
- Test: `Tests/EditMode/SimHostTests.cs`, `Tests/EditMode/MainThreadRulesTests.cs`, `Tests/EditMode/HostDeterminismTests.cs` (uses `FakeTicks` from Task 6 and the generated `Tests/EditMode/Generated/TraceEngines.cs`)

**Interfaces:**
- Consumes: `GameClock`, `TripleBuffer<RenderFrame>`, `Engine.Step(TowerState, IReadOnlyList<QueuedCommand>, int, TransportGraph?)`, `EngineApi.CreateEngine(new EngineRules(EngineApi.TowerCommandHandlers, EngineApi.TowerSystems))`, `CommandConverter`, `Balance.MoneyCap` (99,999,999).
- Produces:
  - `public abstract class TowerSource` with `public static TowerSource New(uint seed)`, `FromGzip(byte[] bytes)`, `FromJson(string text)`; `public bool LocalOnly { get; set; }`; `public string Label { get; set; }` (no `init` accessors: Unity's .NET Standard 2.1 profile lacks `IsExternalInit`).
  - `public sealed class SimHostOptions { public Engine? Engine; public ITickSource Ticks = new StopwatchTicks(); public ILog Log; public int MaxIdleWaitMs = 100; public int InitialSpeed = 1; }` (Task 14 adds `AtlasCatalog? Catalog`, Task 18 adds `SaveCoordinator? Saves`)
  - `public sealed class SimHost : IDisposable`:
    - `public void Start(TowerSource source)` (starts the thread; loading happens on it; frames carry `Phase = Loading` until the state is ready; the clock starts at `InitialSpeed`)
    - `public void Replace(TowerSource source)` (stops the clock, loads on the simulation thread, bumps `TowerEpoch`, starts again at the speed it had; used by F-keys and `load`)
    - `public void SetSpeed(int speed)`, `public int Speed { get; }`. `SetSpeed` goes through the inbound queue, so a query or dev request submitted after it sees no step in between.
    - `public GameClock Clock { get; }` and `public ITickSource Ticks { get; }` (the main thread reads only `Clock.Anchor`, `Clock.NominalStep` and `Clock.StepsPerSecond`, for Task 22)
    - `public string Submit(Command command, Action<CommandResult> onResult)` (returns the id `c1`, `c2`, ...)
    - `public string SubmitJson(string json, Action<CommandResult> onResult)` (parsed with `CommandConverter` on the simulation thread; a parse error gives `CommandResult.Rejected(id, step, ErrorCodes.InvalidCommand)`, the engine's own code for a malformed command)
    - `public void Ask<T>(SimQuery<T> query, Action<T> onAnswer)`
    - `public void Dev(DevRequest request)`
    - `public bool TryTakeFrame(out RenderFrame frame)`
    - `public void DrainResults()` (main thread, once a frame: runs `onResult` and `onAnswer` callbacks in the order the simulation thread produced them, and raises `EventRaised`)
    - `public event Action<EngineEvent>? EventRaised`
    - `public void Shutdown(TimeSpan saveTimeout)` (idempotent: the first call runs the quit save, which Task 18 adds, within `saveTimeout` and stops the loop; later calls return at once), `public void Dispose()` (calls `Shutdown` if needed, joins the thread with a 2 s timeout, then logs an error if it is still alive)
    - `internal void SubmitAt(double step, QueuedCommand queued)` and `internal Action<TowerState>? AfterStep` (test hooks, simulation thread)
  - `public abstract class SimQuery<T> { internal abstract T Run(TowerState state); }`; `public sealed class PopulationAndMoneyQuery : SimQuery<(int Population, double Money)>`; `public sealed class HashQuery : SimQuery<string>`; `public sealed class CommandLogQuery : SimQuery<AppliedCommand[]>`.
  - `public readonly struct AppliedCommand { public readonly string Id; public readonly double Step; public readonly string Json; }` (kept in memory, never saved)
  - `public abstract class DevRequest { internal abstract void Apply(DevContext context); }` with static factories `DevRequest.RunSteps(int steps)`, `DevRequest.RunToHour(double hour)` (dev towers only; rejected with a log line otherwise), `DevRequest.InfiniteMoney(bool on)`, each returning a sealed subclass. `internal sealed class DevContext` gives a request the state, the step budget, the infinite-money switch and `Answer(Action callback)`, which queues a callback on the outbound queue so `DrainResults` runs it on the main thread in order (Task 18 adds `SaveToBytes(Action<byte[]>)` and Task 23 `ProbeSave(Action<SaveTimings>)` this way).
  - `public sealed class StepStats` (ring of the last 600 step times; `Last`, `Median`, `Max`, computed on the simulation thread into the frame)

Loop (simulation thread):

```
load source (FromGzip / DeserializeState / NewTower), publish a Loading frame first
loop until stopping:
  drain inbound queue in order: commands -> pending list; speed changes -> clock.SetSpeed; queries -> run, push answer; dev requests -> apply
  if pending commands or a test command is due at state.Step:
      result = engine.Step(state, pending, 0, graph); graph = result.Graph
      log each as AppliedCommand(id, state.Step, json); push results and events outbound
      if any result Ok: layoutDirty = true, saves.Changed()      (saves added in Task 18)
  clock.Hold(state.StarsPending == true, state.Step)
  target = clock.TargetStep(state.Step)
  if state.Step < target or a RunSteps budget remains:
      time one engine.Step(state, empty, 1, graph); stats.Add(ms); push events outbound
      top up money to Balance.MoneyCap if infinite money is on (realMoney kept aside)
  if buffer.CanPublish: fill buffer.Back, buffer.Publish()
  else if state.Step >= target: wake.Wait(min(time to next step, MaxIdleWaitMs))
```

`wake` is a `ManualResetEventSlim` set by `Submit`, `SubmitJson`, `Ask`, `Dev`, `SetSpeed`, `Replace` and `Shutdown`. Inbound and outbound queues are `ConcurrentQueue<T>`. Infinite money follows `tower-runner.ts`: turning it on stores `realMoney = state.Money`; each step sets `state.Money = MoneyCap` when it differs; turning it off restores `realMoney`; a save clone carries `realMoney` (Task 18).

- [ ] **Step 1: Failing tests** (the host runs with `FakeTicks` and a frame reader thread in the test that calls `TryTakeFrame` and `DrainResults` in a loop):
  - `StartsAndPublishesAtSpeedOne`: `TowerSource.New(1)`, advance fake time 10 s at speed 1, wait for a frame with `Step == 60`.
  - `ResultsArriveInSubmitOrder`: submit `buildFloor` (level 2, x0 10, x1 40), then an invalid `buildFloor` (x1 < x0), then a valid one; callbacks fire in that order with ids `c1`, `c2`, `c3`, the second with `Ok == false`.
  - `CommandsApplyBeforeTheNextStep`: paused; submit `buildFloor`; the answer's `Step` equals the step before any step ran.
  - `SubmitJsonRejectsBadJsonWithInvalidCommand` (the result's error is `ErrorCodes.InvalidCommand`).
  - `SetSpeedZeroBeforeAQueryStopsTheStep` (speed 5 on fake time, `SetSpeed(0)`, `HashQuery`, advance 10 s, `HashQuery`: equal hashes and equal steps).
  - `QueryAnswersOnTheMainSide`: `PopulationAndMoneyQuery` on `New(1)` answers through `DrainResults` with population 0 and the money of `EngineApi.NewTower(1)` (read in the test).
  - `InfiniteMoneyKeepsTheCapAndRestoresRealMoney`.
  - `CommandLogHasEveryAppliedCommandWithItsStep`.
  - `DisposeStopsTheThreadWithinTwoSeconds`.
  - `MainThreadRulesTests.SceneAndDevNeverCallTheEngine`: scans `Assets/TowerMagnate/Scene/**/*.cs` and `Assets/TowerMagnate/Dev/**/*.cs` with the regex `\bEngineApi\b|using\s+TowerMagnate\.Engine\s*;|TowerMagnate\.Engine\.(?!Shared\b)` and expects no match.
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode -Filter "SimHostTests|MainThreadRulesTests"`: fails.
- [ ] **Step 3: Implement.** The test thread stands in for the main thread; no test calls the engine from the reader thread.
- [ ] **Step 4: Host determinism test.** Add `HostDeterminismTests` (`[Category("Slow")]` and `[Timeout(1200000)]` on both cases: 60,480 and 120,960 steps at 3 to 6 ms in the Mono editor take 6 to 12 minutes, over the default 180 s). Add step 5 to `sync.ps1` so `TraceEngines.cs` from `unity-check/Assets/Runtime/` (Task 3) is copied into `Tests/EditMode/Generated/`; the test uses that copy, so the variants have one home. For `ten-floor-office` (7 days) and `vertical-slice` (14 days): read the trace, start a host with `Engine = TraceEngines.For(variant, forced)`, `TowerSource.FromJson(initialState)`, speed 5 on a `FakeTicks` that moves 100 s ahead on each poll (under the 120 s pause gap, and enough for the 14,400-step cap at speed 5, so the host runs flat out), each trace command passed to `SubmitAt(step, queued)`; `AfterStep` records `EngineApi.HashState(state)` whenever `state.Step % 8640 == 0`. Assert every daily hash equals the trace's `days[i].hash`. Test names: `TenFloorOfficeTraceMatchesThroughTheThreadedHost`, `VerticalSliceTraceMatchesThroughTheThreadedHost`.
- [ ] **Step 5: Run** `test.ps1 -Platform EditMode -Filter "SimHostTests|MainThreadRulesTests|HostDeterminismTests"`: all pass (the two Slow cases included).
- [ ] **Step 6: Commit** "Add the simulation host with its command queue and queries".

### Task 9: Console command parser

**Files:**
- Create: `Core/Console/ConsoleParser.cs`, `Core/Console/ConsoleAction.cs`
- Test: `Tests/EditMode/ConsoleParserTests.cs`

**Interfaces:**
- Consumes: `CommandConverter` (tests only, to check the JSON round trip).
- Produces: `public static class ConsoleParser { public static ConsoleAction Parse(string line); }`. `ConsoleAction` is an abstract class with one sealed subclass per command and `ConsoleAction.Error(string message)`:
  - `Load(string tower)`, `NewTower(uint? seed)`, `Play`, `Login(string user, string password)`, `Logout`, `Save`, `ResetLocal`
  - `Speed(int speed)` (0 to 5), `Step(int steps)`, `Days(int days)`, `Goto(int level, int? column)`, `Zoom(int zoom)` (1 to 4), `Hour(double hour)` (0 to 24, exclusive of 24)
  - `Money(bool infinite)` (`inf` or `off`)
  - `Cmd(string json)`; the shortcuts expand to `Cmd` with this exact JSON: `floor <level> <x0> <x1>` gives `{"type":"buildFloor","level":L,"x0":A,"x1":B}`; `unit <type> <column> <level>` gives `{"type":"buildUnit","unitType":"T","x":C,"level":L}`; `shaft <type> <column> <bottom> <top>` gives `{"type":"buildShaft","shaftType":"T","x":C,"bottom":B,"top":T}`; `car <shaft>` gives `{"type":"addCar","shaftId":"S"}`; `stairs <column> <level>` gives `{"type":"buildTransport","transportType":"stairs","x":C,"level":L}`; `demolish <id>` gives `{"type":"demolish","target":{"kind":"unit","id":"I"}}` for `u` ids, `transport` for `t`, `shaft` for `s` (check the prefixes and the `addCar` property name against `Shared/Commands.cs` and `DemolishTarget` subclasses before writing the tests).
  - `Weather(string kind)` (`sunny`, `cloudy`, `rain`), `Shot(string? name)`, `Hash`
- Dev tower names accepted by `load`: `hundred-floor`, `vertical-slice`, `ten-floor-office`, `every-unit`, `event-showcase`, `vip-wedding`, `bomb-search`, `full-15k`. Number parsing uses `CultureInfo.InvariantCulture`.

- [ ] **Step 1: Failing tests:** one test per command with its happy path; `UnknownCommandIsAnError`; `MissingArgumentIsAnError`; `SpeedOutOfRangeIsAnError`; `CmdKeepsTheJsonAsTyped` (`cmd {"type":"buildFloor","level":2,"x0":10,"x1":40}`); `FloorShortcutExpandsToBuildFloorJson`; `UnitShortcutExpandsToBuildUnitJson`; `DemolishPicksTheTargetKindFromTheIdPrefix`; `HourAcceptsDecimals`; `UnknownDevTowerIsAnError`. Each shortcut's JSON also round-trips through `JsonConvert.DeserializeObject<Command>` (the test may call the engine converter; it is not runtime main-thread code).
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode -Filter ConsoleParserTests`: fails.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run**: all pass.
- [ ] **Step 5: Commit** "Add the developer console parser".

### Task 10: Bootstrap scene, overlay, console window, dev keys and arguments

**Files:**
- Create: `Scenes/Tower.unity` (one GameObject `Bootstrap` with `TowerBootstrap`), `Scene/TowerBootstrap.cs`, `Scene/UnityLog.cs`, `Scene/DevTowers.cs`
- Create: `Dev/DevAttach.cs`, `Dev/DevConsole.cs`, `Dev/DebugOverlay.cs`, `Dev/DevKeys.cs`, `Dev/LaunchArguments.cs`, `Dev/ConsoleRunner.cs`, `Editor/BatchPlay.cs`
- Modify: `Editor/ProjectSetup.cs` (adds `Tower.unity` as the only scene in Build Settings)
- Test: `Tests/PlayMode/BootTests.cs`, `Tests/EditMode/LaunchArgumentsTests.cs`

**Interfaces:**
- Consumes: `SimHost`, `ConsoleParser`, `TowerSource`.
- Produces:
  - `public sealed class TowerBootstrap : MonoBehaviour` with `public SimHost Host { get; }`, `public RenderFrame? Frame { get; }` (the newest taken frame), `public event Action<RenderFrame>? FrameTaken`, `public TowerSource? StartSource { get; set; }`, `public int InitialSpeed { get; set; } = 1`, and `public static Action<TowerBootstrap>? StartupHook`. `Start()` invokes `StartupHook` (if set), then starts the host with `StartSource`, or with the default start when the hook left it null (`TowerSource.New(1)` as a local-only session until Task 19 puts `StartFlow` there). `Update()` calls `Host.TryTakeFrame` and `Host.DrainResults`. `OnDestroy` and `Application.quitting` call `Host.Shutdown(TimeSpan.FromSeconds(5))`, which is idempotent. Scene code never names a Dev type.
  - `DevAttach` (Dev): `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]` sets `TowerBootstrap.StartupHook`. The hook parses `LaunchArguments` from `Environment.GetCommandLineArgs()`, sets `StartSource` from `-tmTower` (through `DevTowers.Load`) and `InitialSpeed` from `-tmSpeed`, and adds `DebugOverlay`, `DevKeys`, `DevConsole` and `ConsoleRunner` to the bootstrap object. A release player has no Dev assembly, so the hook stays null.
  - `public static class DevTowers { public static readonly string[] Names; public static TowerSource Load(string name); }` (reads `StreamingAssets/DevTowers/state-<name>.json` or `full-15k.tmsave` as text or bytes on the calling thread; parsing happens on the simulation thread; `LocalOnly = true`).
  - `public sealed class LaunchArguments` with `public static LaunchArguments Parse(string[] args)` and properties `Tower`, `Speed`, `Hour`, `ShotsPlan`, `PerfSeconds`, `PerfOut`, `Quit`, `ConsoleScript`, `OverlayLog` from `-tmTower <name>`, `-tmSpeed <n>`, `-tmHour <h>`, `-tmShots <plan.json>`, `-tmPerf <seconds>`, `-tmPerfOut <path>`, `-tmQuit`, `-tmConsole "<commands separated by ;>"` (run in order through `ConsoleRunner` once the tower is running, each waiting for its result) and `-tmOverlayLog` (the overlay also writes its lines to the log every second with the prefix `overlay:`). `-tmPerfOut`, `-tmConsole` and `-tmOverlayLog` are additions to the spec's list, needed for unattended runs.
  - `public static class BatchPlay` (Editor assembly, `[InitializeOnLoad]`): `public static void Run()` opens `Tower.unity`, stores `tm.batchplay.active`, the run length and the start time in `SessionState`, and enters play mode. Entering play mode reloads the domain and drops the `-executeMethod` continuation, so the static constructor (run again after the reload) reads `SessionState`, hooks `Application.logMessageReceived` to note errors and `EditorApplication.update` for the timer, and calls `EditorApplication.Exit(0)` after `-tmPerf` seconds of play (before Task 23 adds the recorder, `-tmPerf` only sets the length of the run), or `Exit(1)` when an error was logged. The launch arguments reach play mode through `Environment.GetCommandLineArgs()` and `DevAttach`, as in a player. `BatchPlay` runs without `-nographics` and without `-quit`.
  - Keys (`DevKeys`, Input System): `1` to `5` set speeds 1 to 5, `Space` toggles pause (remembers the last speed), `F1` to `F8` load `hundred-floor`, `vertical-slice`, `ten-floor-office`, `every-unit`, `event-showcase`, `vip-wedding`, `bomb-search`, `full-15k`, `F9` toggles the overlay, backquote toggles the console. Keys are ignored while the console has focus.
  - Overlay lines (IMGUI, top left): `step <n>  day <d> <hh:mm>`, `speed x<m>  lag <steps>`, `sim step ms last <a> median <b> max <c>  publish <p>`, `frame ms <f>  gc alloc <bytes>`, `people <n>  money <m>`, `save <status>`. Population and money come from `PopulationAndMoneyQuery` once a second.
  - `ConsoleRunner` maps each `ConsoleAction` to host calls; `Login`, `Logout`, `Play`, `Save`, `ResetLocal` print "not available until saves land" until Task 19 wires them.

Spec gap settled: the spec gave F1 to F8 to the dev towers and F3 to the overlay. The 8 towers keep F1 to F8 and the overlay moves to F9; the spec now says F9 and lists this in its "Calls made by the author".

- [ ] **Step 1: Failing tests.** `LaunchArgumentsTests`: `ParsesEveryArgument`, `IgnoresUnknownArguments`, `MissingValueIsIgnoredWithAWarning`. PlayMode `BootTests`: `SceneBootsAndPublishesFrames` (load `Tower.unity`, with a test `StartupHook` that sets `StartSource = TowerSource.New(1)` as a local-only session, so the test still holds after Task 19 changes the default start; wait up to 10 s for `Frame.Phase == Running` and `Frame.Step` rising at the default speed 1); `EachDevTowerLoadsAndRuns600StepsAtSpeedFiveWithoutErrors` (`[TestCaseSource]` over the 8 names, `Replace(DevTowers.Load(name))`, `SetSpeed(5)`, wait until `Frame.Step >= start + 600`, `LogAssert.NoUnexpectedReceived()`; time limit 120 s for `full-15k`, 30 s for the rest); `CmdBuildFloorThroughTheConsoleIsAccepted` (submits a `buildFloor` through `ConsoleRunner` and waits for the result `Ok`).
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode -Filter LaunchArgumentsTests` and `test.ps1 -Platform PlayMode -NoSync`: fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** both: all pass.
- [ ] **Step 5: Overlay check (text, since the overlay is IMGUI and not in camera renders).** Run `Unity.exe -batchmode -projectPath apps/unity -executeMethod TowerMagnate.Client.Editor.BatchPlay.Run -logFile apps/unity/Logs/m1.log -tmTower full-15k -tmSpeed 5 -tmOverlayLog -tmPerf 20` (no `-quit`). Check `m1.log`: the `step` value rises at about 120 steps a second (less while the simulation lags, which the `lag` value shows), and the `sim step ms` line shows the 15k tower's times. Then run it five times with `-tmTower ten-floor-office -tmPerf 10` and `-tmSpeed 1` to `5` (logs `m1-speed<n>.log`): the step rises by about 6, 12, 30, 60 and 120 a second, and the date and hour advance with it. Put the overlay lines of all six runs in the report.
- [ ] **Step 6: Commit** "Add the bootstrap scene, debug overlay and developer console".

---

## M2: boxes

### Task 11: Atlas catalog and runtime loading

**Files:**
- Create: `Core/Art/AtlasCatalog.cs`, `Core/Art/SpriteRef.cs`, `Core/Art/AtlasFrames.cs`
- Create: `Scene/Art/AtlasLibrary.cs`
- Modify: `Scene/TowerBootstrap.cs` (loads the `AtlasLibrary` in `Awake`, before the host starts, and disposes it in `OnDestroy`)
- Test: `Tests/EditMode/AtlasCatalogTests.cs`, `Tests/PlayMode/AtlasLibraryTests.cs`

**Interfaces:**
- Consumes: `StreamingAssets/Art/*.png` and `*.json` (TexturePacker hash format: `frames.<id>.frame {x, y, w, h}`), `Texture2D.LoadImage`.
- Produces (Core):
  - `public readonly struct SpriteRef { public readonly ushort Atlas; public readonly ushort Index; public static readonly SpriteRef None; public bool IsNone { get; } }`
  - `public readonly struct PixelRect { public readonly int X, Y, W, H; }` and `public sealed class AtlasFrames { public string Name; public int Width, Height; public string[] Ids; public PixelRect[] Pixels; }`
  - `public sealed class AtlasCatalog` with `public static AtlasCatalog Parse(IReadOnlyList<(string name, string json, int width, int height)> atlases)`, `public bool TryFind(string spriteId, out SpriteRef sprite)`, `public SpriteRef Find(string spriteId)` (returns `None` when missing), `public PixelRect PixelsOf(SpriteRef sprite)`, `public string IdOf(SpriteRef sprite)`, `public int AtlasCount`, `public string AtlasName(int atlas)`, `public (float U0, float V0, float U1, float V1) UvRect(SpriteRef sprite)` (v flipped for Unity's bottom-left origin, inset by half a texel). Immutable after `Parse`, so the simulation thread may read it.
  - `public static string AtlasOf(string spriteId)` (the part before the first `/`).
  - People frame order, fixed here and only here: the `people` JSON lists each subject's frames as `idle_01, idle_02, stand, walk_01, walk_02`. `Parse` gives the `people` atlas its indices subject-major in the order `stand, walk_01, walk_02, idle_01, idle_02`, not in JSON order, so `Index` of a subject's `stand` frame plus 0 to 4 reaches the five frames. Other atlases keep JSON order. `public SpriteRef PeopleFrames(string subject)` returns the `stand` frame of a people subject (`None` when missing). Task 20's `PersonLookGpu` and Task 22's shader rely on this order.
- Produces (Scene): `public sealed class AtlasLibrary : IDisposable` with `public static AtlasLibrary LoadFromStreamingAssets()` (all `*.png` with a `.json` beside it in `StreamingAssets/Art/`), `public AtlasCatalog Catalog`, `public Texture2D Texture(int atlas)`, `public GraphicsBuffer UvRects(int atlas)` (`StructuredBuffer<float4>` per atlas, index = `SpriteRef.Index`, so the people buffer follows the order above).

Spec gap settled: the spec said the atlases load with a point filter and that sprite shaders use pixel-art sampling with a one-pixel smooth step from `fwidth`. That technique needs bilinear hardware filtering to make the smooth edge, and the spec now says "bilinear with texel snapping". Textures load with `FilterMode.Bilinear`; the shader snaps UVs to texel centers except within one screen pixel of a texel edge, which gives the point-sampled look without shimmer. UV rects are clamped half a texel inside each frame so bilinear taps never reach a neighbor frame.

- [ ] **Step 1: Failing tests.** EditMode (parsing JSON text read from `StreamingAssets/Art` after sync): `ParsesEveryAtlasFrame` (32 atlases, `people` has 160 frames), `FindsAPeopleFrame` (`people/shirt-man/walk_01`), `MissingIdGivesNone`, `UvRectIsInsetHalfATexelAndFlipped` (hand-computed for one frame of `units.json`), `PeopleFramesAreConsecutiveAndOrdered` (for every people subject, `PeopleFrames(subject).Index + n` is the `stand`, `walk_01`, `walk_02`, `idle_01`, `idle_02` frame for n = 0 to 4, checked by `IdOf`). PlayMode: `LoadsAll32AtlasesAsNonReadableBilinearTextures`, `LoadingTakesUnderTwoSeconds`.
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode -Filter AtlasCatalogTests`, then `test.ps1 -Platform PlayMode -Filter AtlasLibraryTests -NoSync`: fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** both: pass.
- [ ] **Step 5: Commit** "Load the art atlases at runtime".

### Task 12: World mapping, picking and the camera

**Files:**
- Create: `Core/Map/WorldMap.cs`, `Core/Map/CameraMath.cs`, `Core/Map/Vec.cs` (Core `Vec2`, `Vec3` structs; Core cannot use `UnityEngine.Vector3`)
- Create: `Scene/Camera/TowerCamera.cs`, `Scene/Camera/CameraInput.cs`
- Modify: `Scene/TowerBootstrap.cs` (creates the camera object with `TowerCamera` and `CameraInput`)
- Test: `Tests/EditMode/WorldMapTests.cs`, `Tests/EditMode/CameraMathTests.cs`, `Tests/PlayMode/TowerCameraTests.cs`

**Interfaces:**
- Consumes: `Levels.LevelToIndex` (tests only), `UnityEngine.Camera`, Input System `Mouse`, `Keyboard`.
- Produces:
  - `public static class WorldMap`: `public const int Columns = 375; public const int LowestLevel = -10; public const int HighestLevel = 104; public const float FloorHeight = 4f; public const float ArtPixel = 0.125f; public const float BedrockY = -44f;`, `public static int LevelIndex(int level)`, `public static int LevelOfIndex(int index)`, `public static float FloorY(int level)`, `public static float FloorYOfIndex(float index)`, `public static bool TryCellAt(Vec3 rayOrigin, Vec3 rayDirection, out int column, out int level)`, `public static Vec3 PointOnFront(Vec3 rayOrigin, Vec3 rayDirection)`.
  - `public static class CameraMath`: `public const float DefaultFovDegrees = 10f; public static readonly int[] ZoomStops = { 1, 2, 3, 4 }; public const float ZoomEaseSeconds = 0.15f; public const float SideMarginColumns = 40f; public const float TopMarginUnits = 40f;`, `public static float DistanceForZoom(float screenHeightPixels, float zoom, float fovDegrees)`, `public static Vec2 VisibleSize(float screenWidth, float screenHeight, float distance, float fovDegrees)`, `public static Vec2 ClampCenter(Vec2 center, Vec2 visible, float bottomInsetUnits)`, `public static Vec2 ZoomAround(Vec2 center, Vec2 anchorWorld, float fromDistance, float toDistance)`, `public static Vec2 StartCenter(Vec2 visible)` (tower centered horizontally, ground plus two basement floors in view: bottom edge at `FloorY(-2) - 0.5`), `public static (float near, float far) ClipPlanes(float distance)` (`distance - 60`, `distance + 4000`, near at least 0.3).
  - `public sealed class TowerCamera : MonoBehaviour`: `public float Zoom { get; }`, `public Vec2 Center { get; }`, `public void SetZoom(int stop, Vector2? screenAnchor)`, `public void CenterOn(float x, float y)`, `public float BottomInsetPixels { get; set; }` (0 until project 4), `public float FovDegrees` (serialized, 10, allowed 6 to 15), `public float FocusDistance` (camera distance to `z = 0`).
  - `CameraInput` bindings (as `cameraInput.ts`): middle-button drag pans so the point under the pointer follows it exactly on `z = 0`; wheel scrolls vertically, Shift+wheel horizontally (16 pixels per wheel line); arrows and WASD move one floor up or down or 8 columns sideways per press and repeat smoothly while held (8 columns or one floor every 0.1 s after a 0.3 s hold); Ctrl+wheel and `+`/`=`/`-`/`_` step zoom (wheel zoom after 100 pixels of accumulated delta). Left and right click do nothing.

Mapping:

```
LevelIndex(level)   = level < 0 ? level + 10 : level + 9          // -10 -> 0, -1 -> 9, 1 -> 10, 104 -> 113
LevelOfIndex(index) = index < 10 ? index - 10 : index - 9
FloorY(level)       = (LevelIndex(level) - 10) * 4                // level 1 -> 0, 104 -> 412, -1 -> -4, -10 -> -40
x of column c       = c                                           // left edge; centre at c + 0.5
Pick: t = -origin.z / dir.z (no hit when dir.z >= 0 or t < 0); p = origin + t * dir
      column = floor(p.x); index = floor(p.y / 4) + 10
      hit only when 0 <= column < 375 and 0 <= index <= 113; level = LevelOfIndex(index)
Distance for zoom   = (screenHeight / (8 * zoom)) / 2 / tan(fov / 2)   // 771.52 at zoom 1, 385.76 at zoom 2, 1080 px, 10 degrees
Limits: visible rect at z = 0 inside x in [-40, 415], y in [-44, 452] (412 + 40); an axis wider than that range is centred on the tower
```

- [ ] **Step 1: Failing tests.** `WorldMapTests`: `LevelIndexMatchesTheEngineForEveryLevel` (compares with `Levels.LevelToIndex` for -10..104 skipping 0; the test may call the engine), `LevelMinusOneSitsDirectlyUnderLevelOne` (`FloorY(-1) == -4`, `FloorY(1) == 0`), `TopAndBottomFloors` (412 and -40), `PickAtCellEdgesRoundTrips` (rays aimed at `(c + 0.001, FloorY(l) + 0.001)` and `(c + 0.999, FloorY(l) + 3.999)` for every 7th column and every level give back `(c, l)`), `PickOutsideTheTowerMisses`, `PickWithARayAwayFromTheFrontMisses`. `CameraMathTests`: `DistanceAtZoomOneIs771Point5On1080` (771.5 within 0.1), `ZoomTwoHalvesTheDistance`, `ClampKeepsTheViewInsideTheMargins`, `WideViewCentresTheTower`, `ZoomAroundKeepsTheAnchorFixed`, `StartShowsTwoBasementFloors`, `ClipPlanes`. PlayMode `TowerCameraTests`: `DefaultZoomIsTwo`, `ZoomStepEasesOver150Ms` (after 0.075 s the distance is strictly between the two stops; after 0.2 s it equals the target).
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode -Filter "WorldMapTests|CameraMathTests"` and PlayMode `-Filter TowerCameraTests -NoSync`: fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** both: pass.
- [ ] **Step 5: Commit** "Add the world mapping, picking and tower camera".

### Task 13: Screenshot harness

**Files:**
- Create: `scripts/unity/shots.ps1`, `Dev/Shots/ShotPlan.cs`, `Dev/Shots/ShotRunner.cs`, `Dev/shots.json`
- Create: `Tests/PlayMode/ShotsTests.cs`
- Create: `Scene/Lighting/SceneLighting.cs` (flat directional light from the front left, white at intensity 1.0, no ambient, flat sky clear color `#87b5e0` until M7)
- Modify: `Scene/TowerBootstrap.cs` (creates `SceneLighting`)

**Interfaces:**
- Consumes: `TowerBootstrap.Host`, `DevRequest.RunToHour`, `TowerCamera.CenterOn`, `TowerCamera.SetZoom`, `RenderPipeline.SubmitRenderRequest`, `UniversalRenderPipeline.SingleCameraRequest`.
- Produces: `shots.json` is `{ "shots": [ { "name": "m2-empty", "tower": "new:1", "hour": 12, "weather": "sunny", "center": [187.5, 20], "zoom": 2, "width": 1920, "height": 1080, "speed": 0, "waitSteps": 0, "commands": [], "sequence": null } ] }`. `tower` is a dev tower name or `new:<seed>`. `commands` are console lines run after the hour is reached and before `waitSteps`. `sequence` is `null` or `{ "count": 8, "intervalMs": 100 }`; a sequence writes `<name>-01.png` to `<name>-08.png`.
- Produces: `public sealed class ShotRunner` with `public IEnumerator Run(ShotPlan plan, string outputDirectory, string? onlyPrefix)`: for each shot it calls `Host.Replace`, steps to `hour` with `DevRequest.RunToHour`, forces the weather look (`Weather` console path), sets the camera center and zoom, runs `waitSteps` at `speed`, waits two frames, renders the main camera into a `RenderTexture` (`width` by `height`, `RenderTextureFormat.ARGB32` with `RenderTextureReadWrite.sRGB`, so the output is clipped and encoded like the screen) with `RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt })`, reads it back with `Texture2D.ReadPixels` into a `TextureFormat.RGBA32` texture, and writes `EncodeToPNG()` to `<outputDirectory>/<name>.png`. (A half-float target holds linear values and `EncodeToPNG` does not take it.)
- Produces: `ShotsTests` (`[UnityTest, Category("Shots"), Explicit] public IEnumerator RendersTheShotPlan()` in the PlayMode assembly; `-testFilter Shots` matches it): reads `Assets/TowerMagnate/Dev/shots.json`, the prefix from `$env:TM_SHOTS_ONLY`, output `apps/unity/Shots/`.
- Produces: the console's `shot [name]` renders the current view through the same `RenderRequest` path to `apps/unity/Shots/<name or yyyyMMdd-HHmmss>.png`.
- Produces: `shots.ps1 [-Only <prefix>] [-NoSync]`: sets `TM_SHOTS_ONLY`, runs `-batchmode -projectPath apps/unity -runTests -testPlatform PlayMode -testFilter Shots -testResults apps/unity/Logs/shots-results.xml -logFile apps/unity/Logs/shots.log` (no `-nographics`), checks each expected PNG exists and is newer than the start, prints `shot <name>: <width>x<height> <bytes>`.

- [ ] **Step 1: Failing check.** Write `shots.json` with `m2-empty` only. Run `shots.ps1 -Only m2-empty`: fails (no harness).
- [ ] **Step 2: Implement.**
- [ ] **Step 3: Run** `shots.ps1 -Only m2-empty`: prints one line, `apps/unity/Shots/m2-empty.png` exists at 1920x1080.
- [ ] **Step 4: Verify.** Open `apps/unity/Shots/m2-empty.png` with the image-reading tool and describe it: a flat sky-blue image (no tower yet, no geometry). Anything else (black, magenta, transparent) fails the step.
- [ ] **Step 5: Commit** "Add the batch-mode screenshot harness".

### Task 14: Layout snapshot and structure plan ports

**Files:**
- Create: `scripts/engine-cs/client-fixtures.ts` (sections added by later tasks), `packages/engine-cs/fixtures/client/layout-*.json`, `packages/engine-cs/fixtures/client/structure-plan.json`
- Create: `Core/Views/LayoutSnapshot.cs`, `Core/Views/LayoutBuilder.cs`, `Core/Views/UnitVisual.cs`, `Core/Views/SiteVisual.cs`, `Core/Views/TransportVisual.cs`, `Core/Views/ShaftVisual.cs`, `Core/Views/UnitStateTracker.cs`, `Core/Plans/StructurePlan.cs`, `Core/Plans/StructurePiece.cs`, `Core/Plans/Metrics.cs`
- Modify: `Core/Host/SimHost.cs` (layout version, unit state once a game minute), `Core/Host/SimHostOptions.cs` (`AtlasCatalog? Catalog`), `Scene/TowerBootstrap.cs` (passes the library's catalog in `SimHostOptions.Catalog`), `Core/Frames/RenderFrame.cs` (`Layout`, `LayoutVersion`, `UnitStateVersion`, `ChangedUnitIds`, `ChangedUnitCount`)
- Test: `Tests/EditMode/LayoutBuilderTests.cs`, `Tests/EditMode/StructurePlanTests.cs`

**Interfaces:**
- Consumes (simulation thread only): `TowerState.Units`, `Sites`, `Transports`, `Shafts`, `Grid.Levels`, `Grid.MainLobbyHeight`, `Grid.SkyLobbyHeights`, `UnitConnections.DisconnectedUnits`, `People.ListPeople`, `OutsideTower.IsAsleep`, `OutsideTower.IsOutsideTower`, `Trek.TrekPhaseAt`, `Grid.OccupantAt`, `AtlasCatalog`.
- Produces:
  - `public sealed class LayoutSnapshot` (immutable): `int Version; StructureRow[] Rows` (per level index 0..113, `null` when unbuilt; `StructureRow { string Cells }` with the `snapshot.ts` `structureString` marks `.`, `f`, `l`, `r`); `int MainLobbyHeight; byte[] SkyLobbyHeights` (per level index, 0 when none); `UnitVisual[] Units`; `SiteVisual[] Sites`; `TransportVisual[] Transports`; `ShaftVisual[] Shafts`.
  - `public enum UnitVariant : byte { Empty, Occupied, Sleeping, Dirty, Infested, Disconnected }` (the `variant` enum of `UnitViewSchema`).
  - `public struct UnitVisual { string Id; string Type; int X; int Level; int Width; int Height; UnitVariant Variant; bool Occupied; bool Inside; int InteriorSeed; byte Category; bool Sleeping => Variant == UnitVariant.Sleeping; bool Disconnected => Variant == UnitVariant.Disconnected; }`. `Occupied` and `Inside` mirror the TS `occupied` and `inside` fields, which can differ from `Variant` (a dirty unit can be occupied); sleeping and disconnected have one source, `Variant`. Task 26 adds the mark fields.
  - `public struct SiteVisual { string Id; string Type; int X; int Level; int Width; int Height; UnitVariant Variant; int Percent; }` (from the site entries `buildSnapshot` puts in `units`, those with `construction`).
  - `public struct TransportVisual { string Id; byte Type /* 0 stairs, 1 escalator */; int X; int Level; }` and `public struct ShaftVisual { string Id; byte Type /* 0 standard, 1 service, 2 express */; int X; int Bottom; int Top; int[] Stops; }` (the `TransportViewSchema` and `ShaftViewSchema` fields).
  - `public static class LayoutBuilder { public static LayoutSnapshot Build(TowerState state, int version, AtlasCatalog catalog); }`; `public sealed class UnitStateTracker` with `public int Refresh(TowerState state, LayoutSnapshot layout, List<string> changedIds)` (rebuilds unit visual state at most once per 6 steps and on layout change; returns the new `UnitStateVersion`).
  - `public static class StructurePlan { public static List<StructurePiece> PlanRow(int level, StructureSource source); public static int[] LevelsAffectedBy(int level); public static string SoilSubject(int level); }` (port of `structurePlan.ts`, with its constants `EDGE_WIDTH = 3`, `SLAB_HEIGHT = 3`, `PICTURE_BOTTOM_ABOVE_FLOOR = 10`, `DOOR_TILES = 2`, `ROOF_HEIGHT = 4`, `PARAPET_HEIGHT = 8`, `COLUMN_EVERY_TILES = 4`, `MAX_LOBBY_HEIGHT = 3`); `public readonly struct StructurePiece { public readonly string Subject; public readonly int X; public readonly int Y; public readonly int? Width; public readonly bool AnchorBottom; }` in zoom-1 art pixels from the row's top-left corner, as the TS type; `public sealed class StructureSource { public Func<int, string?> Row; public int? MainLobbyHeight; public Func<int, string?>? Covered; }`. `Row` and `Covered` take the dense level index (0 to 113), as `LayoutSnapshot.Rows` is stored; `PlanRow` takes a level number and converts it once with `WorldMap.LevelIndex` (Task 12) before any lookup. No other code converts.
  - Layout version rule (as `tower-runner.ts`): bump when a command result is `Ok` for a build, resize, demolish or stop command, and when an event is a layout event (`LayoutChanges.cs`), which covers a site that appears or finishes. A site's percent is unit state, refreshed with the rest at most once per game minute; it does not bump the layout version (Task 26 bumps it only when a site crosses a construction stage boundary).
- Produces: `client-fixtures.ts [--only <section>[,<section>...]]` imports the TS modules and writes one JSON per section. Section `layout`: for each of the seven state fixtures, `buildSnapshot(state, null)` reduced to `grid.levels`, `units` (id, type, x, level, variant, inside and the fields above), `sites`, `transports`, `shafts`. Section `structure-plan`: `planStructureRow(level, source)` for every built level of `hundred-floor`, `every-unit` and `vertical-slice`.

- [ ] **Step 1: Write the fixture script** sections `layout` and `structure-plan`; run `pnpm exec tsx scripts/engine-cs/client-fixtures.ts --only layout,structure-plan`; JSON files appear under `packages/engine-cs/fixtures/client/`.
- [ ] **Step 2: Failing tests:** `LayoutBuilderTests.MatchesTheTypeScriptSnapshotFor` each of the seven fixtures (`[TestCaseSource]`), `LayoutVersionBumpsOnBuildAndNotOnStep`, `UnitStateRefreshesAtMostOncePerGameMinute`, `ChangedUnitsListsOnlyUnitsWhoseStateChanged`; `StructurePlanTests.MatchesTheTypeScriptPlanFor` each fixture level, `LevelsAffectedByMatchesTypeScript`, `RowLookupUsesTheDenseIndex` (a `StructureSource` whose `Row` records the indices it was asked for: `PlanRow` for levels -1, 1 and 104 asks for its own row at indices 9, 10 and 113, and any neighbor lookup lands on the adjacent dense index, so level -1's upper neighbor is index 10, level 1).
- [ ] **Step 3: Run** `test.ps1 -Platform EditMode -Filter "LayoutBuilderTests|StructurePlanTests"`: fails.
- [ ] **Step 4: Implement** the ports and the host wiring.
- [ ] **Step 5: Run** the filter: pass. Run `-Filter "SimHostTests|HostDeterminismTests"`: still pass.
- [ ] **Step 6: Commit** "Port the layout snapshot and structure plan to the Unity host".

### Task 15: Instanced chunk renderer and structure geometry

**Files:**
- Create: `Core/Render/InstanceData.cs` (`BoxInstance`, `QuadInstance`), `Core/Render/Bounds3.cs`, `Core/Render/ChunkBuilder.cs`, `Core/Render/ChunkSet.cs`, `Core/Render/StructureGeometry.cs`
- Create: `Scene/Rendering/InstanceBatch.cs`, `Scene/Rendering/ChunkRenderer.cs`, `Scene/Rendering/Meshes.cs` (unit cube with per-face ids, unit quad), `Scene/Rendering/GroundRenderer.cs`
- Create: `Shaders/TowerBox.shader`, `Shaders/TowerQuad.shader`, `Shaders/PixelArt.hlsl`, `Shaders/TowerCommon.hlsl`
- Modify: `Core/Host/SimHost.cs` (builds the `ChunkSet` when the layout or unit state changes), `Core/Frames/RenderFrame.cs` (`Chunks`), `Scene/TowerBootstrap.cs` (creates `ChunkRenderer` and `GroundRenderer` with the atlas library and calls `ChunkRenderer.Apply` from `FrameTaken`), `Dev/shots.json`
- Test: `Tests/EditMode/ChunkBuilderTests.cs`, `Tests/EditMode/StructureGeometryTests.cs`, `Tests/PlayMode/ChunkRendererTests.cs`

**Interfaces:**
- Consumes: `LayoutSnapshot` and `StructurePlan` (Task 14), `AtlasCatalog` and `AtlasLibrary.UvRects` (Task 11), `WorldMap` (Task 12), `TowerBootstrap.FrameTaken` (Task 10).
- Produces:
  - `public const int ChunkSet.LevelsPerChunk = 8;` `public const int ChunkSet.ChunkCount = 15;` (`ceil(114 / 8)`); `public static int ChunkSet.ChunkOfLevelIndex(int index) => index / 8;`
  - `public sealed class ChunkData` (immutable): `int Version; ChunkBatch[] Batches` where `ChunkBatch { MeshKind Kind /* Box, Quad */; int Atlas; int Layer /* material: Box, Quad, Emissive later */; BoxInstance[] Boxes; QuadInstance[] Quads; int Count; }`, `Bounds3 Bounds` (`public readonly struct Bounds3 { public readonly Vec3 Min, Max; }`, Core, converted to `UnityEngine.Bounds` in `ChunkRenderer`).
  - `public sealed class ChunkSet { public readonly ChunkData[] Chunks; }` (a new `ChunkSet` per change, chunks that did not change are shared by reference).
  - `public static class ChunkBuilder { public static ChunkSet Build(LayoutSnapshot layout, ChunkSet? previous, ReadOnlySpan<int> dirtyChunks, AtlasCatalog catalog); }`
  - `public sealed class ChunkAccumulator` (simulation thread, reused between builds): `public void Clear(int chunk)`, `public void AddBox(int levelIndex, int atlas, int layer, in BoxInstance box)`, `public void AddQuad(int levelIndex, int atlas, int layer, in QuadInstance quad)`, `public ChunkData Finish(int chunk, int version)`. A box taller than one chunk (shafts, tall lobbies) is added to every chunk it overlaps, cut at the chunk's bottom and top `y`.
  - `public static class StructureGeometry { public static void AddRow(int level, IReadOnlyList<StructurePiece> pieces, ChunkAccumulator into); }`: a slab box under each built run (the bottom 3 art pixels of the row, as `structurePlan.ts` draws it at `FLOOR_HEIGHT - SLAB_HEIGHT`: `y` from `FloorY(level)` to `FloorY(level) + 0.375`, `z` 0 to 3), the floor wall sprite on the back wall (`z = 3`) where no unit covers it, edge wall boxes at both ends, the roof slab and parapet at the top, basement walls and bedrock below ground, lobby back walls and door quads at `z = 0` (no props yet).
  - `public sealed class ChunkRenderer : MonoBehaviour` with `public void Apply(ChunkSet set)` (uploads chunks whose `Version` changed; `GraphicsBuffer` replaced only when the count outgrows it, with capacity doubled) and `LateUpdate` drawing every visible batch with `Graphics.RenderMeshIndirect(in RenderParams, Mesh, GraphicsBuffer args, 1)`; culling per chunk with `GeometryUtility.TestPlanesAABB` against planes computed once per frame into a preallocated `Plane[6]`.
  - `GroundRenderer`: a ground plane at `y = 0` from `z = -8` (sidewalk) to `z = 600` under the city, with holes over basement runs so they show as a cross-section; a single mesh rebuilt only when the basement layout changes.

Instance layouts (std430-compatible, `[StructLayout(LayoutKind.Sequential)]`, matched by `StructuredBuffer` structs in `TowerCommon.hlsl`):

```
BoxInstance (48 bytes)
  float3 min          // world units; z from 0 (front) to 3 (back) for rooms
  float3 max
  uint   backSprite   // index in this batch's atlas rect buffer; 0xFFFFFFFF = flat back (SpriteRef.None maps to it)
  uint   nightSprite  // same atlas; equals backSprite when there is no night variant
  uint   sideColor    // RGBA8: side walls, floor and ceiling
  uint   flags        // bit0 open front, bit1 night emissive, bit2 flat back (use sideColor),
                      // bit3 closed solid (slabs, edges: every face sideColor), bits 8-15 sprite face mask
  uint2  pad

QuadInstance (36 bytes)
  float3 origin       // bottom-left corner, world units
  float2 size         // world units (art pixels * 0.125)
  uint   sprite       // index in this batch's atlas rect buffer
  uint   tint         // RGBA8 multiply
  uint   flags        // bit0 flip X, bits 8-15 frame count, bits 16-31 frame length in 10 ms units (animated quads, Task 27)
  float  startMs      // animation start on the _AnimMs clock (site reveal in Task 26, effects in Task 27); 0 for static quads
```

`startMs` is part of the layout from the start, so Tasks 26 and 27 add no field and the size test stays valid. The HLSL struct in `TowerCommon.hlsl` has the same nine 4-byte fields.

The vertex shader reads `_Instances[instanceID]`, places the unit cube or quad, and passes the face id (front, back, left, right, top, bottom) so the fragment shader picks sprite or side color. `PixelArt.hlsl`:

```
float2 PixelArtUv(float2 uv, float2 texelSize /* 1 / atlas size */):
  float2 px = uv / texelSize
  float2 w  = fwidth(px)
  float2 f  = frac(px)
  px = floor(px) + 0.5 + clamp((f - 0.5) / max(w, 1e-5), -0.5, 0.5)   // smooth only within one screen pixel of an edge
  return px * texelSize
```

Alpha clip at 0.5, depth write on, culling off for quads and back for boxes. Light: `TowerCommon.hlsl` uses URP's main light (`GetMainLight()`) and `SampleSH` ambient with no shadows. A plain `N·L` gives about 0.74 on the back wall for a light at `Euler(25, 35, 0)`, so the diffuse term is normalized to the back wall: `diffuse = light.color * saturate(dot(N, L)) / dot(float3(0, 0, -1), L)`, and the lit color is `albedo * min(1, diffuse + ambient) + emission`. The back wall then gets exactly `light.color` (1.0 at noon) before the clamp, so with white light at intensity 1 it shows the art's exact colors whatever the ambient; side walls, floor and ceiling come out darker. Task 28 keeps this formula when it replaces the light.

- [ ] **Step 1: Failing tests.** `ChunkBuilderTests`: `InstanceStructSizesAre48And36` (`Marshal.SizeOf`), `ABuildTouchesOnlyItsChunk` (in a copy of `hundred-floor`, build an `office` at column 150, level 5, which is free; assert the engine result is `Ok` first, since a floor that already exists gives `NothingToBuild` and changes nothing; level 5 is index 14, inside chunk 1 and not on its edge, so only chunk 1 gets a new `ChunkData` and the others are the same references), `LevelsOnAChunkEdgeDirtyBothChunks` (a floor at level index 7, level -3, dirties chunks 0 and 1 when `LevelsAffectedBy` crosses). `StructureGeometryTests`: `SlabIsThreeArtPixelsThick`, `FloorWallSpriteIsSkippedUnderUnits`, `BasementRowsGetBasementWalls`, `LobbyGetsDoorsAtBothEnds`. PlayMode `ChunkRendererTests`: `CmdBuildChangesTheLayoutAndTheScene` (`unit office 150 5` through the console on `hundred-floor` gives `Ok`, bumps `LayoutVersion` and the version of exactly chunk 1, and `ChunkRenderer` uploads that chunk in the next taken frame), `BackWallMatchesTheAtlasAtNoon` (one floor-wall back-wall pixel rendered at 12:00 head-on at zoom 4 equals the atlas texel within 2/255 per channel), `DrawsWithoutErrorsAndCullsOffscreenChunks` (with `hundred-floor`, camera at level 1, zoom 4: at most 4 chunks submitted, counted by a test hook `ChunkRenderer.LastDrawnChunks`).
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode -Filter "ChunkBuilderTests|StructureGeometryTests"` and PlayMode `-Filter ChunkRendererTests -NoSync`: fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** both: pass.
- [ ] **Step 5: Verify.** Add four `hundred-floor` shots to `shots.json`: `m2-structure-hundred-floor` (center `[187.5, 200]`, zoom 1: middle floors, y 132 to 268), `m2-structure-lobby` (center `[187.5, 8]`, zoom 3: the main lobby and the ground), `m2-structure-basement` (center `[187.5, -10]`, zoom 3: the basement cut-away) and `m2-structure-bedrock` (center `[187.5, -30]`, zoom 2: the view clamps at `y = -44`, so bedrock is at the bottom). Run `shots.ps1 -Only m2-structure`. Open the four PNGs and describe them: floor slabs with visible thickness, back walls with the floor wall art, edge walls, the lobby with doors, the basement cut-away below the ground, bedrock at the bottom, side faces visible near the screen edges.
- [ ] **Step 6: Commit** "Draw the tower structure with instanced boxes".

### Task 16: Unit boxes with day sprites and plain shafts

**Files:**
- Create: `Core/Plans/UnitPlan.cs` (port of the parts of `apps/web/src/render/unitPlan.ts` that pick the sprite: `planUnit` sprite subject, `spriteState`, `UNDERGROUND_ART`, `isPlacedUnit`), `Core/Render/UnitGeometry.cs`, `Core/Render/ShaftGeometry.cs`
- Modify: `scripts/engine-cs/client-fixtures.ts` (section `unit-plan`), `Core/Render/ChunkBuilder.cs`, `Core/Art/AtlasCatalog.cs` (`WithEdgeColors`, `EdgeColor`), `Scene/Art/AtlasLibrary.cs` (reads edge colors before making textures non-readable), `Dev/shots.json`
- Test: `Tests/EditMode/UnitPlanTests.cs`, `Tests/EditMode/UnitGeometryTests.cs`

**Interfaces:**
- Consumes: `LayoutSnapshot.Units` and `Shafts` (Task 14), `ChunkAccumulator` and `BoxInstance` (Task 15), `AtlasLibrary` (Task 11).
- Produces:
  - `public static class UnitPlan { public static UnitSprites SpritesOf(UnitVisual unit, AtlasCatalog catalog); public static bool IsPlacedUnit(string type); public static string SpriteState(string type, bool occupied); }`; `public readonly struct UnitSprites { SpriteRef Day; SpriteRef Night; bool Buried; bool BareRoom /* seeded interior */; uint FlatColor; }`. Underground units use the `-underground` subject as `UNDERGROUND_ART` lists. A unit with no sprite gets `FlatColor` by category: `residential #c9a27a`, `commerce-and-entertainment #d07a5a`, `offices #8aa0b8`, `services #9bb58a`, `hotel #b48ab4`, `transport #a0a0a0`, any other `#b0b0b0`.
  - `public static class UnitGeometry { public static void Add(UnitVisual unit, UnitSprites sprites, ChunkAccumulator into); }`: one open-front box per unit, `x` from `unit.X` to `unit.X + unit.Width`, `y` from `FloorY(level)` to `FloorY(level) + 4 * Height`, `z` 0 to 3; back face uses `Day`/`Night`; side walls, floor and ceiling use a side color taken from the average of the back sprite's leftmost and rightmost columns of opaque pixels, worked out once per sprite at atlas load: `AtlasLibrary` reads the pixels before it makes each texture non-readable and builds `AtlasCatalog.WithEdgeColors(uint[][] perAtlas)` (a new immutable catalog, made before the host starts); `public uint AtlasCatalog.EdgeColor(SpriteRef sprite)`.
  - `public static class ShaftGeometry { public static void AddPlain(ShaftVisual shaft, ChunkAccumulator into); }`: a closed box 4 columns wide (6 for express) from the bottom level's floor to the top level's ceiling, `z` 0 to 3, flat gray `#6f7480`, split across the chunks it spans.
  - Day and night blend: the box shader reads the global `_NightWeight`. Nothing sets it until Task 22's `FrameGlobals`, which owns it from then on; the shader default is 0.
- Section `unit-plan` of the fixture script: for every unit of the seven state fixtures, the sprite subject and state `planUnit` picks.

- [ ] **Step 1: Fixtures.** Add the `unit-plan` section and run it.
- [ ] **Step 2: Failing tests:** `UnitPlanTests.MatchesTheTypeScriptSpriteFor` each fixture (`[TestCaseSource]`), `UndergroundUnitsUseTheUndergroundArt`, `MissingSpriteGivesTheCategoryColor`; `UnitGeometryTests.BoxSpansFootprintAndFloors`, `TwoFloorUnitIsEightUnitsTall`, `SideColorComesFromTheSpriteEdges`.
- [ ] **Step 3: Run** `test.ps1 -Platform EditMode -Filter "UnitPlanTests|UnitGeometryTests"`: fails.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Run**: pass.
- [ ] **Step 6: Verify.** Shots, all at hour 12, zoom 2: `m2-every-unit-a`, `m2-every-unit-b` and `m2-every-unit-c` (`every-unit` has units in columns 0 to 338 on levels -3 to 8 and shafts at 360 and 366; centers `[60, 10]`, `[180, 10]` and `[300, 10]`), and `m2-vertical-slice` (units in columns 104 to 185 on levels 2 to 10, shaft at 100; center `[145, 18]`). `hundred-floor` has no units, only floors, stairs and 12 shafts, so the Task 15 `m2-structure-hundred-floor` shot (now showing its shafts) replaces a separate `m2-hundred-floor`. Run `shots.ps1 -Only m2-`. Open the new PNGs and the re-rendered `m2-structure-*` PNGs and describe them: unit boxes with their day art on the back walls, darker side walls and ceilings, the open fronts, gray shaft boxes, flat-colored boxes for units with no art. Compare the `m2-every-unit-*` shots by eye with the web client's screenshot of the same tower if one exists in `docs/art/`, and say which units look different.
- [ ] **Step 7: Commit** "Draw units as open boxes with their day art, and shafts as plain boxes".

---

## M3: saves

### Task 17: Server address, session and tower API client

**Files:**
- Create: `Core/Saves/ServerAddress.cs`, `Core/Saves/SessionStore.cs`, `Core/Saves/TowerApi.cs`, `Core/Saves/ApiResults.cs`
- Test: `Tests/EditMode/TowerApiTests.cs`, `Tests/EditMode/FakeHttpHandler.cs`, `Tests/EditMode/ServerAddressTests.cs`, `Tests/EditMode/SessionStoreTests.cs`

**Interfaces:**
- Consumes: `System.Net.Http.HttpClient`, the routes and error codes of the server spec, `Newtonsoft.Json`.
- Produces:
  - `public static class ServerAddress { public static Uri? Resolve(Func<string, string?> env, string streamingAssetsPath, bool developmentBuild); }`: `TM_SERVER_URL`, then `StreamingAssets/server.json` (`{ "url": "..." }`), then `http://localhost:4101` when `developmentBuild` (editor and development players), else `null`. 4101 is where `pnpm stack` maps the server (`PORT_BASE + 1`; 3000 is the container port), and the spec now says so.
  - `public sealed class Session { public string Token; public long UserId; public string Username; }`; `public sealed class SessionStore { public SessionStore(string persistentDataPath, Func<string, string?> env); public Session? Load(); public void Save(Session session); public void Clear(); }`. `Load` is synchronous and makes no request: `TM_SESSION_TOKEN` gives a session with that token, `UserId = 0` and `Username = null`, which `StartFlow` resolves with `MeAsync` before it needs the user (Task 19). The file is `<persistentDataPath>/session.json`, written through a temporary file and a rename.
  - `public sealed class TowerApi`: `public TowerApi(HttpClient http, Uri server)`, `public string? Token { get; set; }`, and
    - `Task<ApiResult<Session>> LoginAsync(string user, string password, CancellationToken ct)` (`POST /api/auth/login`, header `x-session-mode: token`, body `{"username","password"}`)
    - `Task<ApiResult<Session>> RegisterAsync(string user, string password, CancellationToken ct)` (same, `/api/auth/register`)
    - `Task<ApiResult<Session>> MeAsync(CancellationToken ct)` (`GET /api/auth/me`)
    - `Task<ApiResult> LogoutAsync(CancellationToken ct)` (`POST /api/auth/logout`)
    - `Task<ApiResult<PlayInfo>> PlayAsync(CancellationToken ct)` (`POST /api/v2/tower/play`; `PlayInfo { string Token; uint Seed; SaveInfo? Save }`, `SaveInfo { int SchemaVersion; DateTimeOffset SavedAt; long Bytes }`)
    - `Task<ApiResult<SaveDownload>> GetSaveAsync(CancellationToken ct)` (`SaveDownload { byte[] Gzip; int SchemaVersion; DateTimeOffset SavedAt }` from the body and the `x-save-schema-version` and `x-saved-at` headers)
    - `Task<ApiResult<DateTimeOffset?>> LatestSavedAtAsync(CancellationToken ct)` (`GET /api/v2/tower/save` with `HttpCompletionOption.ResponseHeadersRead`, reads `x-saved-at`, disposes the body unread; 404 `noSave` gives `null`)
    - `Task<UploadOutcome> PutSaveAsync(byte[] gzip, string playToken, CancellationToken ct)` (`PUT /api/v2/tower/save`, `Content-Type: application/octet-stream`, `x-play-token`, `x-save-schema-version: 1`)
    - `Task<ApiResult<uint>> ResetAsync(CancellationToken ct)` (`POST /api/v2/tower/reset`, `{"confirm":true}`)
  - Every request sends `Authorization: Bearer <Token>` when `Token` is set and never sends `Origin`. `public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);` and `public TimeSpan Timeout { get; set; } = DefaultTimeout;` per request (a linked `CancellationTokenSource`).
  - `public enum ApiStatus { Ok, NotLoggedIn, NoTower, NoSave, Invalid, Stale, Unsupported, TooLarge, ResetNotConfirmed, RateLimited, Unreachable, ServerError }`; `ApiResult` and `ApiResult<T>` carry `Status`, `Code` (the server's `code` string), `HttpStatus`, `Value`. Mapping: 2xx `Ok`; 401 `NotLoggedIn`; 404 with `noTower` or `noSave`; 400 with `invalidSave` `Invalid`, `unsupportedSchema` `Unsupported`, `resetNotConfirmed` `ResetNotConfirmed`; 409 `Stale`; 413 `TooLarge`; 429 `RateLimited`; other 5xx `ServerError`; `HttpRequestException`, `TaskCanceledException` from the timeout, and socket errors `Unreachable`.
  - `public enum UploadOutcome { Saved, Failed, Stale, Unauthenticated, Rejected }` (`Rejected` for 400 and 413: logged as an error, not retried until the next scheduled save).

- [ ] **Step 1: Failing tests** with `FakeHttpHandler` (records requests, returns queued responses): `LoginSendsTokenModeAndReadsTheToken`; `BearerHeaderOnEveryCallAndNoOrigin`; `PlayParsesTokenSeedAndNullSave`; `PlayParsesSaveDetails`; `GetSaveReadsBytesAndHeaders`; `LatestSavedAtReadsTheHeaderWithoutTheBody`; `PutSaveSendsTokenSchemaAndOctetStream`; one test per row of the server spec's error table (`Put401IsUnauthenticated`, `Put409IsStale`, `Put413IsRejected`, `Put400InvalidSaveIsRejected`, `Put400UnsupportedSchemaIsRejected`, `Get404NoSave`, `Get404NoTower`, `Reset400ResetNotConfirmed`, `Login429IsRateLimited`); `ConnectionRefusedIsUnreachable`; `DefaultTimeoutIsTenSeconds` (`new TowerApi(...).Timeout == TimeSpan.FromSeconds(10)`); `TimeoutIsUnreachable` (handler delays 11 s; the test sets `Timeout` to 100 ms). `ServerAddressTests`: env first, then file, then the dev default, then `null` in a non-development build. `SessionStoreTests`: save and load round trip, `Clear` removes the file, env token wins.
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode -Filter "TowerApiTests|ServerAddressTests|SessionStoreTests"`: fails.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run**: pass.
- [ ] **Step 5: Commit** "Add the tower save API client".

### Task 18: Save scheduler, upload pipeline and local copy

**Files:**
- Create: `Core/Saves/SaveScheduler.cs`, `Core/Saves/SaveCoordinator.cs`, `Core/Saves/SavePipeline.cs`, `Core/Saves/LocalSaveStore.cs`, `Core/Saves/LocalSaveMeta.cs`, `Core/Saves/IMillisClock.cs`
- Modify: `Core/Host/SimHost.cs` (calls `SaveCoordinator.Tick` in its loop, `Changed()` after accepted commands, writes `Status` into the frame's existing `Save` field, runs the quit save in `Shutdown`), `Core/Host/SimHostOptions.cs` (`SaveCoordinator? Saves`), `Core/Host/DevRequest.cs` (`SaveToBytes`)
- Test: `Tests/EditMode/SaveSchedulerTests.cs`, `Tests/EditMode/SaveCoordinatorTests.cs`, `Tests/EditMode/LocalSaveStoreTests.cs`, `Tests/PlayMode/DevTowerSaveReloadTests.cs`

**Interfaces:**
- Consumes: `TowerApi.PutSaveAsync`, `TowerApi.LatestSavedAtAsync`, `TowerState.Clone()`, `EngineApi.ToGzip`, the README "Threads" result of Task 2, `SimHost` loop hooks (Task 8).
- Produces:
  - `public interface IMillisClock { double NowMs { get; } }` and `public sealed class TickMillisClock : IMillisClock` over the host's `ITickSource` (Task 6), so the host has one time source; tests use a fake `IMillisClock`.
  - `public sealed class SaveScheduler` (port of `apps/web/src/worker/saveScheduler.ts`, with the injected clock in place of timers): `public const double AutosaveIntervalMs = 30000, ChangeSaveDelayMs = 5000, SaveFailingAfterMs = 120000; public static readonly double[] RetryDelaysMs = { 5000, 15000, 30000, 60000 };`, `public SaveScheduler(IMillisClock clock)`, `public void Start()`, `public void Changed()`, `public void SaveNow()`, `public bool Tick()` (true when a save should start now), `public void Finished(UploadOutcome outcome)`, `public bool Failing { get; }`, `public bool Dead { get; }`, `public event Action? Stale`, `public event Action? Unauthenticated`. Same rules as the TS class: the soonest of autosave, change and retry due times; one save in flight; a save due meanwhile sets `pending` and runs right after with the newest state; `Stale` and `Unauthenticated` stop it for good.
  - `public sealed class LocalSaveStore`: `public LocalSaveStore(string directory)` (`<persistentDataPath>/towers/<userId>/`), `public void Write(byte[] gzip, LocalSaveMeta meta)` (writes `latest.tmsave.tmp` and `latest.json.tmp`, then `File.Replace` or `File.Move` onto `latest.tmsave` and `latest.json`, save file first and meta second), `public bool TryRead(out byte[] gzip, out LocalSaveMeta meta)` (the save is usable when it starts with the gzip magic `1f 8b` and decompresses to the end with `GZipStream` without an error; a meta that is missing or whose `Bytes` differs from the file length is replaced by a conservative one, `Uploaded = false`, `BasedOnServerSavedAt = null`, `Step = -1`, so a crash between the two renames never discards a complete save; the engine's `FromGzip` on the simulation thread is the last check when the save loads), `public void UpdateMeta(LocalSaveMeta meta)`, `public string KeepAsConflict(DateTimeOffset now)` (renames to `conflict-<yyyyMMdd-HHmmss>.tmsave`, returns the path), `public void Delete()`.
  - `public sealed class LocalSaveMeta { public double Step; public DateTimeOffset SavedLocalAt; public DateTimeOffset? BasedOnServerSavedAt; public bool Uploaded; public long Bytes; }`
  - `public static class SavePipeline` (the one save path): `public static TowerState CloneForSave(TowerState state, double? realMoney)` (simulation thread, timed) and `public static Task<byte[]> SerializeAsync(TowerState clone, bool onWorker)` (`ToGzip` in `Task.Run` when `onWorker`, else inline on the calling simulation thread). `SaveCoordinator`, `DevRequest.SaveToBytes` and Task 23's `SaveProbe` all go through it.
  - `public sealed class SaveCoordinator`: `public SaveCoordinator(SaveScheduler scheduler, TowerApi api, LocalSaveStore local, bool serializeOnWorker, ILog log)`; simulation-thread methods `public void Tick(TowerState state, double? realMoney)`, `public void Changed()`, `public void SaveNowAndWait(TowerState state, TimeSpan limit)` (quit, called by `SimHost.Shutdown`), `public SaveStatus Status { get; }`, `public string? PlayToken { get; set; }`, `public bool LocalOnly { get; }`. `serializeOnWorker` comes from the Task 2 README; the tests run both values.
  - `DevRequest.SaveToBytes(Action<byte[]> onBytes)`: `CloneForSave` and `SerializeAsync(clone, onWorker: false)` on the simulation thread, the bytes answered through `DrainResults`.

Upload pipeline (one in flight):

```
Tick (simulation thread, between steps):
  drain finished outcomes from the worker queue -> scheduler.Finished(outcome)
  if scheduler.Tick() and nothing in flight:
      clone = SavePipeline.CloneForSave(state, realMoney)                  (ms timed, budget 10)
      SavePipeline.SerializeAsync(clone, serializeOnWorker), then upload(bytes) on the worker
upload(bytes): local.Write(bytes, meta(step, now, basedOn, uploaded: false))
               outcome = api.PutSaveAsync(bytes, token)
               if Saved: savedAt = api.LatestSavedAtAsync(); local.UpdateMeta(uploaded: true, basedOn: savedAt)
               enqueue outcome
```

Local-only sessions (dev towers) have no coordinator: `Status = LocalOnly`, nothing is written.

Known gap, accepted for now: `PUT` answers 204 with no `savedAt`, so the `GET` that follows reads the latest save of any device. The play token makes a race unlikely; the task report asks the server owner for `x-saved-at` on the 204 (`apps/server` is not ours).

- [ ] **Step 1: Failing tests.** `SaveSchedulerTests` port every case of `apps/web/src/worker/saveScheduler.test.ts` (same names in PascalCase) with a fake millisecond clock, plus `RetriesAt5_15_30_60ThenEvery60`, `FailingAfter120Seconds`, `PendingSaveRunsAfterTheOneInFlight`. `LocalSaveStoreTests`: `WriteThenReadRoundTrips`, `WriteThatFailsBeforeRenameKeepsThePreviousCopy` (a test hook throws after the temporary files are written; `TryRead` still returns the previous pair), `CrashBetweenTheTwoRenamesKeepsAUsableSave` (the hook throws after the save rename and before the meta rename; `TryRead` returns the new save with the conservative meta), `MetaWithWrongLengthIsRebuiltConservatively`, `TruncatedSaveIsUnusable`, `KeepAsConflictRenamesWithTheTime`. `SaveCoordinatorTests` (fake API, fake clock, a real small tower; every case runs with `serializeOnWorker` true and false through `[Values]`): `AutosaveUploadsAfter30Seconds`, `CommandSavesAfter5Seconds`, `OneUploadInFlightAndTheNewestStateNext`, `InfiniteMoneySavesRealMoney`, `StaleStopsSavingAndRaisesStale`, `UnauthorizedStopsSavingAndRaisesUnauthenticated`, `RejectedIsLoggedAndKeptLocally`, `EverySaveWritesTheLocalCopyFirst`, `SavedUpdatesMetaWithServerSavedAt`, `QuitSaveGivesUpAfterFiveSeconds`.
  PlayMode `DevTowerSaveReloadTests.SaveAndReloadOfADevTowerKeepsTheHash`: `vertical-slice`, 600 steps at speed 5, `SetSpeed(0)`, `HashQuery`, then `DevRequest.SaveToBytes`, `Replace(TowerSource.FromGzip(bytes))` (which keeps speed 0), `HashQuery` again: equal hashes at the same step.
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode -Filter "SaveSchedulerTests|LocalSaveStoreTests|SaveCoordinatorTests"` and `test.ps1 -Platform PlayMode -Filter DevTowerSaveReloadTests -NoSync`: fail.
- [ ] **Step 3: Implement**, choosing the serialization branch from the Task 2 README section.
- [ ] **Step 4: Run** both filters of Step 2: pass. Run `-Filter "SimHostTests|HostDeterminismTests"`: still pass.
- [ ] **Step 5: Commit** "Add autosave, the save upload pipeline and the local save copy".

### Task 19: Start, offline, conflict, stale and quit flows

**Files:**
- Create: `Core/Saves/StartFlow.cs`, `Core/Saves/StartOutcome.cs`
- Modify: `Scene/TowerBootstrap.cs` (the default start, used when the startup hook left `StartSource` null, becomes `StartFlow`; shows a loading or blocking message through an `OnGUI` label, which project 4 replaces; wires `SaveCoordinator.Reconnect` and `ServerWon`), `Core/Saves/SaveCoordinator.cs` (offline state and reconnect), `Core/Host/SimHost.cs` (`Frozen`), `Dev/DevKeys.cs` (speed keys do nothing while `Host.Frozen`), `Dev/ConsoleRunner.cs` (`login`, `logout`, `play`, `save`, `reset-local`, `new`), `Dev/DebugOverlay.cs` (save status line)
- Test: `Tests/EditMode/StartFlowTests.cs`, `Tests/EditMode/SaveCoordinatorTests.cs` (offline cases), `Tests/EditMode/SimHostSaveTests.cs`, `Tests/PlayMode/SaveRoundTripTests.cs`

**Interfaces:**
- Consumes: `TowerApi` (Task 17), `SessionStore`, `LocalSaveStore`, `SaveCoordinator` (Task 18), `SimHost.Replace`, `SimHost.SetSpeed`, `ConsoleParser` actions (Task 9).
- Produces: `public sealed class StartFlow` with `public StartFlow(TowerApi? api, SessionStore sessions, Func<long, LocalSaveStore> localFor, IMillisClock clock, ILog log)` (`api` is null when `ServerAddress.Resolve` gave null, as in a release player with no `server.json`), `public Task<StartOutcome> StartAsync(CancellationToken ct)`, `public Task<ReconnectOutcome> ReconnectAsync(LocalSaveMeta local, CancellationToken ct)`.
- Produces: `SaveCoordinator` gains `public Func<LocalSaveMeta, CancellationToken, Task<ReconnectOutcome>>? Reconnect` (set by `TowerBootstrap` to `StartFlow.ReconnectAsync`), `public void GoOffline(LocalSaveMeta meta)`, and `public event Action<TowerSource, string>? ServerWon` (source and conflict path; the bootstrap replaces the state and shows the message). While offline, `Status = Offline` and each `Tick` whose retry delay (5, 15, 30, 60 s) has passed starts one `Reconnect` call on the worker; nothing uploads until it answers.
- Produces: `SimHost.Frozen` (`public bool Frozen { get; }`, set through the inbound queue by `Freeze()`): `SetSpeed` is ignored while it is set.
  - `StartOutcome` cases: `Online(TowerSource source, string playToken, DateTimeOffset? serverSavedAt)`, `Offline(TowerSource fromLocal, LocalSaveMeta meta)`, `NeedsLogin`, `CannotPlay(string reason)` (no server and no local copy).
  - `ReconnectOutcome` cases: `UploadLocal(string playToken)` (server `save.savedAt` equals `meta.BasedOnServerSavedAt`, or both null), `ServerWins(TowerSource fromServer, string playToken, string conflictPath)`.
- Rules:
  - No server configured (`api` null): `NeedsLogin`, and the screen says a login is needed. A session from `TM_SESSION_TOKEN` (`UserId = 0`) is first resolved with `MeAsync`, which fills `UserId` and `Username` and saves the session; a 401 there gives `NeedsLogin`; `Unreachable` with no stored user id gives `CannotPlay`.
  - Online start: `PlayAsync`; with `save`, `GetSaveAsync` and `TowerSource.FromGzip`; without, `TowerSource.New(seed)`. Loading happens on the simulation thread before the clock starts; the frame's `Phase = Loading` shows "Loading tower...".
  - `Unreachable` at start and a usable local copy for the user in `session.json`: `Offline` with the local copy; the bootstrap calls `GoOffline(meta)`, and the coordinator calls `Reconnect` at the retry delays; on `UploadLocal` it sets `PlayToken`, leaves the offline state and saves the live state at once; on `ServerWins` it raises `ServerWon`, the host `Replace`s the state with the server save, and the screen shows "The server had a newer save. Your local copy was kept as <file>." for 10 s.
  - `Stale` (409): `SetSpeed(0)` then `Freeze()`, so speed keys and console speed changes do nothing; saving stops; the screen says "This tower was opened on another computer. Restart to play here." `Unauthenticated` (401): saving stops, the console opens with "Session ended: type login <user> <password>".
  - Quit: `Application.quitting` calls `Host.Shutdown(5 s)` (Task 10), and `Shutdown` runs the one last save through `SaveNowAndWait` with that limit before the loop stops. A second `Shutdown` (from `OnDestroy`) returns at once. There is no `wantsToQuit` handler: the save runs while the window closes, which the spec allows.
  - Console: `login` stores the session and runs `StartAsync`; `logout` calls `LogoutAsync`, clears the session and stops saving; `play` re-runs `StartAsync`; `save` calls `SaveNow`; `reset-local` deletes the local copy of the current user; `new [seed]` starts a local-only `TowerSource.New`.

- [ ] **Step 1: Failing tests.** `StartFlowTests` (fake handler): `FirstPlayWithoutSaveStartsANewTowerFromTheSeed`, `PlayWithSaveLoadsIt`, `NoSessionNeedsLogin`, `UnreachableWithLocalCopyPlaysOffline`, `UnreachableWithoutLocalCopyCannotPlay`, `ReconnectWithMatchingSavedAtUploadsLocal`, `NewerServerSaveWinsAndLocalCopyBecomesConflictFile`, `ReconnectWithNoServerSaveAndNoBaseUploadsLocal`, `NoServerConfiguredNeedsLogin`, `EnvTokenIsResolvedWithMe`. `SaveCoordinatorTests.OfflineReconnectsAndGoesOnline` (offline, `Reconnect` fails twice and then answers `UploadLocal`: the calls fall at the 5 and 15 s retry delays, `Status` goes from `Offline` to `Saving`, and the upload carries the new token) and `OfflineServerWinsRaisesServerWon`. `SimHostSaveTests.ShutdownRunsTheQuitSaveOnce` (fake handler: `Shutdown(5 s)` twice gives one `PUT`) and `FrozenHostIgnoresSetSpeed`. PlayMode `SaveRoundTripTests` (category `Server`; `Assert.Ignore` when `GET <server>/api/auth/me` does not answer within 2 s): register `unity_rt_<last 11 digits of UTC ticks>` (20 characters; usernames are 3 to 20 lowercase letters, digits or `_`, from `packages/shared/src/auth.ts`) with password `round-trip-1`, play (new tower), submit `floor 2 10 40`, `SetSpeed(0)`, `save` and wait for `Saved`, read `HashQuery`, shut the host down, start a new host through `StartFlow` with `InitialSpeed = 0`, wait for `Running`, compare `HashQuery` with the first hash.
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode -Filter "StartFlowTests|SaveCoordinatorTests|SimHostSaveTests"`: fails.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** EditMode filter: pass. Start the stack (`pnpm stack up -d`), then `test.ps1 -Platform PlayMode -Filter SaveRoundTripTests -NoSync`: pass (not ignored). Record in the report whether it ran against the stack.
- [ ] **Step 5: Check by hand in batch mode.** With the stack up, run `BatchPlay.Run` (as in Task 10, no `-tmTower`, `-tmSpeed 0`, `-tmPerf 30`) with `-tmConsole "login <test user> <password>; floor 3 10 40; speed 0; save; hash"`, let it quit (the quit save runs on the same state), then run it again with `-tmSpeed 0` and `-tmConsole "speed 0; hash"` and compare the two printed hashes. Use a user registered by `SaveRoundTripTests`, or register one with `curl.exe -X POST http://localhost:4101/api/auth/register -H "content-type: application/json" -d '{"username":"unity_manual_1","password":"round-trip-1"}'` (a rerun answers that the name is taken, which is fine). Put both log lines in the report.
- [ ] **Step 6: Commit** "Start, resume and keep towers through the save server".

---

## M4: people

### Task 20: Person look port and look table

**Files:**
- Create: `Core/Looks/PersonLook.cs`, `Core/Looks/LookTable.cs`, `Core/Looks/PersonLookGpu.cs`
- Modify: `scripts/engine-cs/client-fixtures.ts` (section `person-look`)
- Test: `Tests/EditMode/PersonLookTests.cs`, `Tests/EditMode/LookTableTests.cs`

**Interfaces:**
- Consumes: `AtlasCatalog` (people atlas subjects and `PeopleFrames(subject)`, Task 11), `PersonPool.Kind` through `PERSON_KINDS` names (simulation thread).
- Produces:
  - `public static class PersonLook` (port of `apps/web/src/render/personLook.ts`): `public static uint HashId(string id)`, `public static LookData Compute(string id, string kind, bool carrying, bool uniform)`, the constants `FrameWidth = 8`, `FrameHeight = 16`, `SkinTones`, `HairColors`, `ShirtColors`, `TrouserColors`, `SkirtColors` and the kind-specific colors with the same values, `public static uint MultiplyColors(uint a, uint b)`. Integer math with `unchecked` `uint` for `Math.imul` and `>>> 0`; `Math.Round` replaced by JS rounding (`Math.Floor(x + 0.5)`), since Core cannot call the engine's `JsMath`.
  - `public struct LookData { string Model; uint Skin, Hair, Shirt, Pants; float ScaleX, ScaleY; string PantsSubject, ShirtSubject, SkinSubject, HairSubject, FixedSubject; }`
  - `[StructLayout(Sequential)] public struct PersonLookGpu` (48 bytes): `uint skin, hair, shirt, pants` (RGB8), `float scaleX, scaleY`, `uint pantsFrame, shirtFrame, skinFrame, hairFrame, fixedFrame` (the index of the subject's `stand` frame in the people rect buffer; the five frames `stand`, `walk_01`, `walk_02`, `idle_01`, `idle_02` follow at +0 to +4), `uint pad`.
  - `public sealed class LookTable` (simulation thread): `public int IndexOf(double personId, string kind, bool carrying, bool uniform)` (a `Dictionary<long, int>` keyed by `personId * 4 + (carrying ? 2 : 0) + (uniform ? 1 : 0)`; a new key appends an entry), `public PersonLookGpu[] Entries`, `public int Count`, `public int Version` (bumps on append). The render frame carries the array reference, count and version; the main thread uploads only when the version changed, and only the appended range.
  - People atlas frame order: each `*Frame` field is `AtlasCatalog.PeopleFrames(subject).Index`. Task 11 fixed the order (`stand`, `walk_01`, `walk_02`, `idle_01`, `idle_02`, subject-major) in `AtlasCatalog.Parse`, which is also the order of the people rect buffer, so `frame + n` works. This task does not touch `AtlasCatalog`.

Spec gap settled: the spec says a person's look is computed "once per person, the first time a person id is seen". `personLook.ts` takes `carrying` and `outfit` too, and both change during play (a staff member picking up a bag, a maid changing into uniform). The table keys on id plus those two flags, so each person has at most four entries, each computed once.

- [ ] **Step 1: Fixtures.** Section `person-look`: `computeLook` for ids `p1` to `p2000` across every `PersonKind`, with `carrying` and `outfit` varied, and `multiplyColors` for 50 pairs. Run it.
- [ ] **Step 2: Failing tests:** `PersonLookTests.MatchesTheTypeScriptLookFor2000Ids`, `HashIdMatchesTypeScript`, `MultiplyColorsMatchesTypeScript`, `MaidsAndCleanersAreAlwaysWomen`; `LookTableTests.SameKeyGivesTheSameIndex`, `CarryingGivesANewEntry`, `VersionBumpsOnlyOnAppend`, `GpuStructIs48Bytes`.
- [ ] **Step 3: Run** `test.ps1 -Platform EditMode -Filter "PersonLookTests|LookTableTests"`: fails.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Run**: pass.
- [ ] **Step 6: Commit** "Port the person look to the Unity host".

### Task 21: People records: view port, flights, merge and publish

**Files:**
- Create: `Core/Views/PeopleViews.cs` (ports of `peopleViews`, `standsStill`, `modeOfPhase`, `flightOf`, `stressLevel` from `packages/host/src/views/snapshot.ts`), `Core/Views/FlightInfo.cs`, `Core/Plans/FlightMotion.cs` (port of `apps/web/src/render/flightMotion.ts`, with `FlightSpan` and `FlightPose`), `Core/Frames/PersonRecord.cs`, `Core/Frames/PeopleFrameBuilder.cs`
- Modify: `scripts/engine-cs/client-fixtures.ts` (sections `people-views`, `flight-motion`), `Core/Host/SimHost.cs` (fills people on publish, times `PublishMs`), `Core/Frames/RenderFrame.cs` (`People`, `PeopleCount`, `Looks`, `LookCount`, `LookVersion`)
- Test: `Tests/EditMode/PeopleViewsTests.cs`, `Tests/EditMode/FlightMotionTests.cs`, `Tests/EditMode/PeopleMergeTests.cs`

**Interfaces:**
- Consumes (simulation thread): `PersonPool` arrays (`Id`, `Kind`, `HomeUnit`, `Level`, `Column`, `Trip`, `Stress`, `Facing`, `LegStep`, `LegLevel`), `Trek.TrekPhaseAt`, `OutsideTower.IsOutsideTower`, `OutsideTower.IsAsleep`, `VenueStaff.IsCarryingBag`, `Outfit.OutfitOf`, `OfficeRoutine.RoutineAt`, `Grid.OccupantAt`, `StressScore`, `Balance.StairFlightSteps` (12), `Balance.EscalatorFlightSteps` (6), shaft cars and riders, `LookTable`.
- Produces:
  - `public static class PeopleViews { public static string ModeOfPhase(string phase, bool atHome); public static bool StandsStill(TowerState state, int slot, int level, int column); public static byte StressLevel(double steps); public static FlightInfo? FlightOf(TowerState state, int slot, string phase); }`
  - `public static class FlightMotion { public static FlightPose Pose(FlightSpan span, bool up, double progress); public static FlightSpan? FindSpan(IReadOnlyDictionary<int, FlightSpan[]> spansByLowerIndex, int levelIndex, bool up, double x); }` (same math as TS: escalator landings of 2 columns, rise of one floor over the middle). `public readonly struct FlightSpan { public readonly int X, Width, LowerIndex; public readonly bool Escalator; }` and `public readonly struct FlightPose { public readonly double X; public readonly double Position /* dense level index as a float */; public readonly bool FacingLeft; }`, as the TS interfaces. `public readonly struct FlightInfo { public readonly int Done, Steps; public readonly bool Up; }` (the `FlightProgressSchema` fields `flightOf` returns).
  - `PersonRecord` (32 bytes):

```
PersonRecord
  float fromX, fromY     // world units: feet centre x, floor y; equals to* when the person snaps
  float toX, toY
  uint  id               // person number (p12 -> 12)
  uint  look             // LookTable index
  uint  bits             // bits 0-2 mode (0 walk, 1 wait, 2 stairs, 3 ride, 4 inside), bit 3 facing left,
                         // bits 4-5 stress (0 normal, 1 stressed, 2 very stressed), bit 6 carrying,
                         // bit 7 uniform, bit 8 wedding guest tint, bit 9 flight up,
                         // bits 16-23 flight progress 0..255 (done / steps)
  uint  span             // inside: bits 0-15 unit first column, bits 16-23 unit width in columns;
                         // ride: bits 24-31 rider slot in the car
```

  - `public static class PeopleFrameBuilder { public static void Fill(TowerState state, RenderFrame back, RenderFrame? lastPublished, LookTable looks, LayoutSnapshot layout); }` (the host passes `lastPublished = null` when its `TowerEpoch` differs from `back.TowerEpoch`, so after a `Replace` nobody lerps from a person of the old tower): one record per person drawn by `peopleViews` with no viewport (outside the tower, asleep and idle people in a sleeping unit left out). Position: `toX = column + 0.5`, `toY = FloorY(level) + 0.5` (the feet stand at row 28 of the 32-pixel floor, `FEET_ROW` in `peopleLayer.ts`); riders take the car's position and the shaft's x plus the `riderPlace` offset (Task 24 fills the offset; until then 0); people on a flight take `FlightMotion.Pose` at `done / steps`.
  - Merge with the last published frame, linear because both lists are in id order:

```
j = 0
for each new record r (ascending id):
  while j < last.PeopleCount and last.People[j].id < r.id: j++
  if j < last.PeopleCount and last.People[j].id == r.id:
      p = last.People[j]
      sameFloor = mode(p) != ride and mode(r) != ride and p.toY == r.toY
      riding    = mode(p) == ride and mode(r) == ride
      boarding  = mode(p) != ride and mode(r) == ride
      flight    = mode(r) == stairs
      if sameFloor or riding or flight: r.from = p.to      // lerp from where it was drawn
      else if boarding: r.from = car.from + riderOffset     // rides with the car from the start (Task 24)
      else: r.from = r.to                                   // changed level outside a car: snap
  else: r.from = r.to                                       // new person: appears in place
```

- [ ] **Step 1: Fixtures.** Section `people-views`: for `vertical-slice` and `event-showcase`, each stepped by the TypeScript engine from its state fixture to day 1 08:30 (the C# test steps the same fixture with the C# engine to the same step, which the traces show gives the same state), `peopleViews(state, listPeople(state.people), everything)` reduced to `id, x, level, mode, facing, stress, carrying, outfit, flight`. Section `flight-motion`: `flightPose` for stairs and escalators, up and down, progress 0 to 1 in steps of 1/16. Run it.
- [ ] **Step 2: Failing tests:** `PeopleViewsTests.MatchesTheTypeScriptPeopleFor` both fixtures, `ModeOfPhaseCoversEveryPhase`, `StressLevelThresholds`; `FlightMotionTests.MatchesTheTypeScriptPoses`; `PeopleMergeTests.SameFloorWalkerLerpsFromItsLastPosition`, `LevelChangeWithoutRideSnaps`, `NewPersonAppearsInPlace`, `RemovedPersonIsDropped`, `RiderLerpsWithTheCar`, `RecordIs32Bytes`, `NoLastFrameMeansEveryoneSnaps` (`lastPublished = null`, as after a `Replace`: every record has `from == to`). The publish budget (under 0.5 ms) is checked in the player by `perf.ps1 -Budgets people` (Task 23), not by an editor test.
- [ ] **Step 3: Run** `test.ps1 -Platform EditMode -Filter "PeopleViewsTests|FlightMotionTests|PeopleMergeTests"`: fails.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Run**: pass.
- [ ] **Step 6: Commit** "Build people records on the simulation thread".

### Task 22: People draw, interpolation, frames, inside motion and front transports

**Files:**
- Create: `Core/Render/RenderClock.cs`, `Core/Render/AnimationClock.cs`, `Core/Plans/InsideMotion.cs` (C# reference port of `insideMotion.ts`), `Core/Plans/TimeOfDay.cs` (port of `timeOfDay.ts`), `Core/Render/TransportGeometry.cs`
- Create: `Scene/Rendering/PeopleRenderer.cs`, `Scene/Rendering/FrameGlobals.cs`, `Shaders/People.shader`, `Shaders/InsideMotion.hlsl`, `Shaders/InsideMotionProbe.compute`
- Modify: `scripts/engine-cs/client-fixtures.ts` (sections `inside-motion`, `time-of-day`), `Core/Render/ChunkBuilder.cs` (stairs and escalators as quads at `z = -0.2`), `Scene/TowerBootstrap.cs` (creates `PeopleRenderer` and `FrameGlobals`, feeds them from `FrameTaken`, and updates `RenderClock` every frame from `Host.Clock` and `Host.Ticks`), `Dev/shots.json`
- Test: `Tests/EditMode/RenderClockTests.cs`, `Tests/EditMode/AnimationClockTests.cs`, `Tests/EditMode/InsideMotionTests.cs`, `Tests/EditMode/TimeOfDayTests.cs`, `Tests/PlayMode/InsideMotionShaderTests.cs`, `Tests/PlayMode/PeopleRendererTests.cs`

**Interfaces:**
- Consumes: `RenderFrame.People`, `Looks`, `FromStep`, `Step`, `TowerEpoch` (Tasks 7, 20, 21), `SimHost.Clock` (`NominalStep(Host.Ticks.Now)`, `StepsPerSecond`) and `SimHost.Ticks` (Tasks 6, 8), `AtlasLibrary.UvRects(people atlas)` in the Task 11 frame order, `LayoutSnapshot.Transports` (Task 14).
- Produces:
  - `public sealed class RenderClock` (main thread): `public const double SnapGapSteps = 6;` (`CAR_SNAP_GAP_STEPS`), `public double RenderStep { get; }`, `public float T { get; }`, `public void Update(int towerEpoch, double nominalStep, double stepsPerSecond, double fromStep, double step, double dtSeconds, int speed)`.
  - `public sealed class AnimationClock` (port of `animationClock.ts` over `ITickSource`): `public double NowMs { get; }`, `public void SetPaused(bool paused)`, `public void SetSpeed(double multiplier)`, `public float WrappedMs` (`NowMs % 4194304` as float, so the shader keeps 0.5 ms precision).
  - `public static class InsideMotion { public static InsideLook Look(uint personId, int unitFrom, int unitWidth, double timeMs, double personWidthColumns); }` and `float3 InsideLook(uint id, uint from, uint width, float timeMs, float personWidth)` in `InsideMotion.hlsl` returning `(x, facingLeft, walking)`. The id hash runs over the characters of `"p" + id` as the TS does, digits generated in the shader.
  - `public enum SkyTime : byte { Day, Dusk, Night }`; `public readonly struct SkyPhase { public readonly SkyTime From, To; public readonly double Mix; }` (the `timeOfDay.ts` types); `public static class TimeOfDay { public static bool IsNight(double step); public static SkyTime TimeAt(double step); public static SkyPhase PhaseAt(double step); public static double PhaseWeight(SkyPhase phase, SkyTime time); }` with the TS key table (0 night, 4 night, 6 dusk, 8 day, 17 day, 19 dusk, 21 night, 24 night) and mix in steps of 1/32. `PhaseWeight` is the port of `phaseWeight` from `skyRows.ts` and its only C# home; Task 28 uses it from here.
  - Shader globals set once per rendered frame by `FrameGlobals`: `_LerpT`, `_AnimMs`, `_NightWeight` (`PhaseWeight(PhaseAt(renderStep), Night)`), `_GameSpeed`. `FrameGlobals` is the only writer of `_NightWeight`.
  - `PeopleRenderer`: one `GraphicsBuffer` of `PersonRecord` (structured, stride 32), one of `PersonLookGpu` (stride 48), one quad mesh, one `RenderMeshIndirect` call with instance count `PeopleCount`. Uploads people once per taken frame (`SetData(array, 0, 0, count)`), looks only on a version change and only the appended range. Grows buffers by doubling.
  - People shader: vertex lerps `from` to `to` by `_LerpT`; depth from mode (corridor modes `-0.4`, inside `1.0`, ride `1.5`); inside mode takes x from `InsideLook` with `_AnimMs`; scales the 8x16 frame by `scaleX`, `scaleY` with the feet as anchor; frame: walking uses `walk_01`/`walk_02` alternating every 200 ms of `_AnimMs`, idle uses `idle_01`/`idle_02` every 500 ms (`IDLE_FRAME_MS`) with a per-person phase from the id, otherwise `stand`. Fragment samples the five layers, tints pants, shirt, skin and hair with the look colors, stacks them (fixed layer last), multiplies by the wedding guest tint `GUEST_TINT` `#ffe9a8` (`peopleLayer.ts`), or for stressed people moves the stacked color 35% toward `STRESS_PINK` `#f07aa8` (stressed) or `STRESS_RED` `#d81e2a` (very stressed) from the generated `stressPalette.ts`, and alpha clips at 0.5. See the spec gap note below.
  - `TransportGeometry.Add(TransportVisual t, ChunkAccumulator into)`: stairs and escalators as quads with their `transport` atlas sprites at `z = -0.2`, from `planTransport` in `unitPlan.ts`.

Spec gap settled: the spec says stressed people get "the stress tint, as `peopleLayer.ts` does", but the web's people layer draws no stress tint today (only the person window uses `STRESS_PINK` and `STRESS_RED`). The spec's instruction is kept: the tint above is applied, and the shots of this task show it so the user can judge it. Removing it is a one-line shader change. The spec's "Calls made by the author" list flags it for the user.

Render step (main thread, once per rendered frame):

```
if towerEpoch != lastEpoch:                                // Replace: F-keys, load, new, server wins
    lastEpoch = towerEpoch; renderStep = step; T = 1; return
span    = max(1, step - fromStep)
if stepsPerSecond == 0:                                    // paused or held: finish the current publish
    renderStep = step; T = 1; return
if step - fromStep > SnapGapSteps * max(speed, 1):        // long stall or a catch-up jump
    renderStep = step; T = 1; return
wanted  = nominalStep - span                               // one publish behind the simulation
limit   = renderStep + 2 * stepsPerSecond * dt             // ease: at most twice the nominal rate
next    = min(max(wanted, renderStep), limit, step)
renderStep = max(renderStep, next)                         // never backwards
T = clamp01((renderStep - fromStep) / span)
```

- [ ] **Step 1: Fixtures.** Sections `inside-motion` (`insideLook` for 500 ids, 5 unit spans, 40 times from 0 to 600,000 ms, person width 0.625 and 1.25 columns) and `time-of-day` (`timeOfDayAt`, `skyTimeAt`, `skyPhaseAt` every 30 steps of a day). Run it.
- [ ] **Step 2: Failing tests:** `RenderClockTests.RenderStepNeverGoesBackwards` (random nominal and frame sequences, 10,000 frames), `TRunsZeroToOneBetweenPublishes`, `StallSnapsPastSixStepsTimesSpeed`, `EaseLimitsTheCatchUpRate`, `PausedFinishesTheCurrentPublish` (pause mid-publish: within a frame `RenderStep == step` and `T == 1`, and it stays there while paused), `ReplaceResetsTheRenderStep` (a new epoch with a lower `step`: `RenderStep` equals the new `step` at once, and later frames ease from there); `AnimationClockTests` (pause, resume, speed change keep continuity; `WrappedMs` wraps at 4,194,304); `InsideMotionTests.MatchesTheTypeScriptLooks`; `TimeOfDayTests.MatchesTypeScript`. PlayMode `InsideMotionShaderTests.ShaderMatchesTheReferenceWithinASixteenthColumn` (dispatches `InsideMotionProbe.compute` for the fixture inputs with times below 4,194,304 ms, reads back, compares x within 0.0625 columns and the facing and walking flags exactly); `PeopleRendererTests.Draws15kPeopleInOneCall` (`full-15k`, draw call count from a test hook is 1, no errors).
- [ ] **Step 3: Run** `test.ps1 -Platform EditMode -Filter "RenderClockTests|AnimationClockTests|InsideMotionTests|TimeOfDayTests"` and PlayMode `-Filter "InsideMotionShaderTests|PeopleRendererTests" -NoSync`: fail.
- [ ] **Step 4: Implement.** If the HLSL port cannot meet the tolerance, the spec's fallback is a Burst job; that needs Burst, Collections and Mathematics, and the task report must say so with the measured error.
- [ ] **Step 5: Run** both: pass.
- [ ] **Step 6: Verify.** Shots: `m4-corridor` (`vertical-slice`, hour 8.5, lobby and first floors, zoom 4), `m4-rooms` (`every-unit`, hour 14, zoom 4, a residential row), `m4-stairs` (`hundred-floor`, hour 8, zoom 4, center `[10, 12]`: its stairs are at column 4 on levels 2, 5 and 8, and the view cannot center further left than column -10 at zoom 4), `m4-15k` (`full-15k`, speed 5, 600 `waitSteps`, hour 12, zoom 2, center `[250, 20]`: the offices start at column 130 on level 2). Run `shots.ps1 -Only m4-`. Open the four PNGs and describe them: people standing on floors (feet on the slab, not floating or sunk), walkers and waiters in front of rooms, people inside rooms behind the open fronts, people on the stairs on the steps, different skin, hair and clothes, the 15k tower crowded but with no stretched or flickering quads.
- [ ] **Step 7: Commit** "Draw people with instancing, interpolation and inside-room motion".

### Task 23: First performance report

**Files:**
- Create: `scripts/unity/perf.ps1`, `Editor/PlayerBuild.cs`, `Dev/Perf/PerfRecorder.cs`, `Dev/Perf/PerfReport.cs`, `Dev/Perf/SaveProbe.cs`, `Core/Saves/SaveTimings.cs`
- Modify: `Dev/DevAttach.cs` (adds `PerfRecorder` when `-tmPerf` is given), `Core/Host/DevRequest.cs` (`ProbeSave`), `Scene/Rendering/ChunkRenderer.cs` (`public bool UploadedThisFrame`, set when `Apply` uploaded a changed chunk)
- Test: `Tests/PlayMode/AllocationTests.cs`

**Interfaces:**
- Consumes: `RenderFrame.StepMsLast`, `PublishMs`, `LagSteps` (Tasks 8, 21), `FrameTimingManager`, `Unity.Profiling.ProfilerRecorder`, `SavePipeline` (Task 18).
- Produces:
  - `PlayerBuild.BuildDevelopment()` (`-executeMethod TowerMagnate.Client.Editor.PlayerBuild.BuildDevelopment -quit`): `BuildOptions.Development`, Mono, `StandaloneWindows64`, scene `Tower.unity`, output `apps/unity/Build/Dev/TowerMagnate.exe`; exits non-zero on a failed build.
  - `PerfRecorder` (Dev, active with `-tmPerf <seconds>`): skips the first 10 s, then each frame records frame time (`Time.unscaledDeltaTime`), `FrameTimingManager` CPU main thread and GPU times, `ProfilerRecorder` values for `GC Allocated In Frame` (Memory), `Draw Calls Count` (Render) and the `GC.Collect` marker time, `GC.CollectionCount(0)`, and from the frame `StepMsLast`, `PublishMs`, `LagSteps`. A frame in which `ChunkRenderer.UploadedThisFrame` is set is a rebuild frame: its main-thread time goes to `rebuildFrameMainMs`, and the steady statistics (`mainMs`, `gcAllocBytesPerFrame`) leave it out. It also records `loadSeconds`, from the scene start to the first frame with `Phase == Running`. At the end it writes `PerfReport` JSON to `-tmPerfOut` and quits.
  - `PerfReport` JSON: `{ "date", "machine", "tower", "speed", "seconds", "frames", "frameMs": { "p50","p95","p99","max" }, "mainMs": {...}, "rebuildFrameMainMs": { "p99","max","frames" }, "gpuMs": {...}, "postMs": null, "loadSeconds", "drawCalls": { "max" }, "gcAllocBytesPerFrame": { "max", "framesNonZero" }, "gcCollections", "gcFramesOver25Ms", "gcFramesOver16_7MsPerMinute", "stepMs": { "p50","p95","max" }, "publishMs": { "p50","max" }, "lagSteps": { "max" }, "save": { "cloneMs", "gzipMs", "maxFrameMsDuringSave" } | null }`
  - `SaveProbe`: at 60 s into a perf run on a local-only tower, sends `DevRequest.ProbeSave(Action<SaveTimings> done)`. On the simulation thread it runs `SavePipeline.CloneForSave` (timed) and then `SavePipeline.SerializeAsync(clone, serializeOnWorker)` with the same flag the coordinator uses, so gzip runs on the save worker when Task 2 allows it, and answers `SaveTimings { CloneMs, GzipMs }` through `DrainResults` without uploading or writing a file. `SaveProbe` records main-thread frame times from the request to the answer, and the worst one goes to `maxFrameMsDuringSave`.
  - `perf.ps1 [-Seconds 300] [-Tower full-15k] [-Speed 5] [-Hour 12] [-Budgets people|full] [-PlayerArgs <string>] [-NoBuild] [-NoSync]`: builds, runs `Build/Dev/TowerMagnate.exe -tmTower <tower> -tmSpeed <speed> -tmPerf <seconds> -tmPerfOut apps/unity/Perf/<yyyy-MM-dd-HHmm>.json -tmHour <hour> -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile apps/unity/Logs/perf-player.log <PlayerArgs>`, prints the report and checks budgets. `people`: frame p99 under 12 ms, GC alloc max 0 bytes per steady frame, no GC frame over 25 ms, publish p50 under 0.5 ms. `full` (Task 30) adds every other budget from the Global Constraints, with the GPU budget read as `gpuMs.p99` under 6 ms, the post budget as `postMs` under 1.5 ms, the rebuild budget as `rebuildFrameMainMs.p99` under 8 ms, and load as `loadSeconds` under 5. Exit 1 on any miss, with one line per miss. The zero-byte allocation budget is held here, in the player, because the editor's counter also sees the editor, test runner and profiler.

- [ ] **Step 1: Failing test.** `AllocationTests.MainThreadAllocationStaysUnderTwoKilobytesIn300SteadyFrames`: `full-15k`, speed 5, overlay and console hidden, wait 120 frames, then for 300 frames read `ProfilerRecorder` `GC Allocated In Frame` and assert each is under 2,048 bytes. In the editor the counter covers the whole editor loop, so this is a smoke test with a tolerance; the zero-byte budget is checked in the player by `perf.ps1`. Frames in which a chunk rebuild or look append happened are excluded through a test hook and must be fewer than 10. Run `test.ps1 -Platform PlayMode -Filter AllocationTests`: fails or shows the allocating frames (record which call allocates).
- [ ] **Step 2: Implement** the perf tools and fix every main-thread allocation the test finds (common ones: `foreach` over `List<T>` through an interface, boxing in `string.Format`, `Camera.main`, closures in `Update`, `GetComponent` per frame).
- [ ] **Step 3: Run** the PlayMode filter: pass.
- [ ] **Step 4: Run** `perf.ps1 -Seconds 300 -Budgets people`. Expected: exit 0. If it fails, fix within this task when the cause is in people drawing or the publish; otherwise record the miss in the report for Task 30.
- [ ] **Step 5: Commit** "Add the performance report and a main-thread allocation test".

---

## M5: elevators

### Task 24: Shaft details, cars, doors and riders

**Files:**
- Create: `Core/Plans/ElevatorPlan.cs` (port of `elevatorPlan.ts`: `IsBackedLevel`, `BackdropKey`, `ShaftWidthPixels`, `PlanShaft`, `CarSize`, `CarOrigin`, `CarInRange`, `DoorOpeningOf`, `DoorLeafWidth`, `StepOpenness`, `RiderSlotCount`, `RiderPlace`), `Core/Views/CarViews.cs` (port of `shaftView` and `carViews`), `Core/Frames/CarRecord.cs`
- Modify: `Core/Render/ShaftGeometry.cs` (replaces `AddPlain` with `AddDetailed`), `Core/Render/ChunkBuilder.cs` (the `AddPlain` call becomes `AddDetailed(shaft, layout, into)`)
- Create: `Scene/Rendering/CarRenderer.cs`, `Shaders/Car.shader`
- Modify: `scripts/engine-cs/client-fixtures.ts` (sections `elevator-plan`, `car-views`), `Core/Frames/PeopleFrameBuilder.cs` (rider slot and offset, boarding riders), `Core/Frames/RenderFrame.cs` (`Cars`, `CarCount`), `Core/Host/SimHost.cs` (fills cars on publish), `Scene/TowerBootstrap.cs` (creates `CarRenderer` and feeds it from `FrameTaken`), `Dev/shots.json`
- Test: `Tests/EditMode/ElevatorPlanTests.cs`, `Tests/EditMode/CarViewsTests.cs`, `Tests/EditMode/CarMergeTests.cs`, `Tests/EditMode/ShaftGeometryTests.cs`

**Interfaces:**
- Consumes: `TowerState.Shafts` cars and riders (simulation thread), `PeopleFrameBuilder` and the merge (Task 21), `ChunkAccumulator` (Task 15), `_LerpT` (Task 22).
- Produces:
  - `CarRecord` (32 bytes): `float x` (shaft left column), `float fromY, toY` (car floor, world units), `uint shaftType` (0 standard, 1 service, 2 express), `uint doorBits` (bit 0 open at the "to" position, bit 1 open at the "from" position), `uint load` (riders), `uint carKey` (shaft number times 16 plus car index), `uint pad`. Merge by `carKey` against the last published frame; a car new to the frame snaps, and so does every car after a `Replace` (the host passes no last frame when `TowerEpoch` changed, as for people).
  - `ShaftGeometry.AddDetailed(ShaftVisual shaft, LayoutSnapshot layout, ChunkAccumulator into)`: back wall pieces from `PlanShaft` (brick where nothing is built behind, open at a stop with structure behind), hall door frames at stops at `z = 0`, machine room above the top, pit below the bottom; width 4 columns (6 for express); `z` 0 to 3.
  - `CarRenderer`: one instanced draw of car boxes (32x32 art pixels, 48x32 for express, `z` 0.5 to 2.5) with the car sprite on back and side faces, and one of door leaf quads at `z = 0.5` whose width comes from `DoorLeafWidth` with an openness eased by `StepOpenness` per rendered frame on the main thread (a preallocated `float[]` per car key). Cars lerp with `_LerpT`. Riders: `PeopleFrameBuilder` sets rider `from`/`to` to the car's `from`/`to` plus `RiderPlace(type, slot)` converted to world units, depth 1.5, so riders and the car share the lerp. A person who was not riding in the last frame and rides now (boarding while the car departs) also takes the car's `from` plus the offset, never its own last position, so it never drifts off the car floor.

- [ ] **Step 1: Fixtures.** `shaftView` and `carViews` are private to `packages/host/src/views/snapshot.ts`, and `packages/host` is not changed for this. The `car-views` section calls the exported `buildSnapshot(state, null)` and writes its `shafts` and `cars` arrays. Sections `elevator-plan` (every exported function of `elevatorPlan.ts` over the shafts of `hundred-floor` and `vertical-slice`, each stepped to day 1 08:30 as in Task 21) and `car-views` (the same states and steps). Run it.
- [ ] **Step 2: Failing tests:** `ElevatorPlanTests.MatchesTypeScript` per function, `CarViewsTests.MatchesTypeScriptFor` each state, `CarMergeTests.CarLerpsFromItsLastPosition`, `NewCarSnaps`, `RidersShareTheCarLerp` (for t in 0, 0.25, 0.5, 1 the rider's y minus the car's y is constant), `BoardingWhileDepartingRidesFromTheCarFrom` (a person waiting in the last frame and riding in the new one, with the car's `from` below its `to`: the rider's `from` is the car's `from` plus the offset), `CarRecordIs32Bytes`; `ShaftGeometryTests.ExpressShaftIsSixColumnsWide`, `ShaftSpanningTwoChunksIsCutAtTheChunkEdge`.
- [ ] **Step 3: Run** `test.ps1 -Platform EditMode -Filter "ElevatorPlanTests|CarViewsTests|CarMergeTests|ShaftGeometryTests"`: fails.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Run**: pass.
- [ ] **Step 6: Verify.** Shots: `m5-shafts` (`full-15k`, hour 8.5, speed 5, 300 `waitSteps`, zoom 3, center `[16, 12]`: the first zone's 6 standard shafts stand at columns 4 to 24 from level 1 to 25) and `m5-arrival` (`vertical-slice`, hour 8.5, zoom 4, center `[102, 4]`: its standard shaft at column 100 at the lobby, speed 1, `sequence: { "count": 8, "intervalMs": 100 }`). Run `shots.ps1 -Only m5-`. Open `m5-shafts.png` and the 8 `m5-arrival-0N.png` and describe them: shaft back walls with brick and open sections, hall door frames at stops, machine room and pit, 3D car boxes inside shafts with riders standing on the car floor, and across the sequence a car arriving and its doors sliding open.
- [ ] **Step 7: Commit** "Draw elevator shafts, cars, doors and riders in 3D".

---

## M6: interiors and props

### Task 25: Interiors, lobby props and rooftop props

**Files:**
- Create: `Core/Plans/Interior/` (`InteriorTypes.cs`, `InteriorLayout.cs`, `InteriorView.cs` (the placement logic of `view.ts` without Pixi), `InteriorSpecs.cs` (every spec in one file, although the TS has one file per spec: office, condo, hotel rooms, housekeeping, cleaning, fast food, medical, restaurant, retail, security, parking, obrador, library, lounge, coworking, gym, spa, daycare, viewpoint, terrace, helipad, rooftop pool)), `Core/Plans/LobbyPlan.cs`, `Core/Plans/RooftopPlan.cs`, `Core/Render/PropGeometry.cs`
- Modify: `scripts/engine-cs/client-fixtures.ts` (sections `interior`, `lobby-plan`, `rooftop-plan`), `Core/Render/ChunkBuilder.cs`, `Core/Render/UnitGeometry.cs` (bare room back wall and room shade tint), `Dev/shots.json`
- Test: `Tests/EditMode/InteriorTests.cs` (port of `interior.test.ts` plus fixtures), `Tests/EditMode/LobbyPlanTests.cs`, `Tests/EditMode/RooftopPlanTests.cs`, `Tests/EditMode/PropGeometryTests.cs`

**Interfaces:**
- Consumes: `UnitVisual.InteriorSeed` and `Type` (Task 14), `AtlasCatalog` (Task 11), `ChunkAccumulator` (Task 15), `UnitGeometry` (Task 16).
- Produces:
  - `public static class Interior { public static InteriorSpec? SpecOf(string unitType, int seed); public static InteriorLayout LayoutFor(InteriorSpec spec, int seed); public static List<PropPlacement> Place(InteriorSpec spec, InteriorLayout layout, UnitVisual unit, AtlasCatalog catalog); }`; `public struct PropPlacement { SpriteRef Sprite; float X, Y /* art pixels from the room's bottom-left */; float Width, Height; PropDepth DepthClass; bool FlipX; }` with `public enum PropDepth : byte { FloorFurniture, TallFurniture, FrontFurniture, WallProp, Curtain }` (front furniture is counters and beds). `seededRandom`, `interiorTemplate`, `generateInteriorLayout` and `undergroundSpec` keep the TS seeds and arithmetic.
  - `public static class LobbyPlan { public static List<LobbyProp> Props(int level, int from, int to, int endMargin = 1); public static List<LobbyProp> Pictures(int level, int from, int to, int endMargin = 1); public const int MainLobbyEndMarginTiles = 3; }` with `public readonly struct LobbyProp { public readonly string Kind; public readonly int Column; public readonly int WidthTiles; }` (ports of `planLobbyProps` and `planLobbyPictures` with the default `LOBBY_KINDS` and `LOBBY_PICTURES`), and `public static class RooftopPlan { public static double Noise(int level, int column, int salt); public static List<RooftopProp> Props(int level, int from, int to); }` with `RooftopProp` of the same shape (port of `planRooftopProps` with `ROOFTOP_KINDS`).
  - `PropGeometry.Add(...)`: each prop a `QuadInstance` at a depth by class: floor furniture `2.2`, tall furniture `1.8`, front furniture (counters, beds) `1.5`, wall props `2.9`, curtains `2.9`; rooftop props `1.5` to `2.5` by kind; room shade as a back wall tint `INTERIOR_SHADE_COLOR` (`#10183a`) at the TS alpha. No prop sprite contains a person (check every sprite id the specs reference against `docs/art` or the atlas images; a sprite with a person is drawn as its empty variant or left out, and listed in the report).
- If importing `interior/view.ts` under tsx fails because it imports `pixi.js` at runtime, the fixture section uses `interior/layout.ts` and `index.ts` (Pixi-free) for layouts and the C# tests port the placement assertions of `interior.test.ts`; the report says which way was used.

- [ ] **Step 1: Fixtures.** Sections `interior` (spec, layout and placements for every unit type with an interior, seeds 1 to 20, above and below ground), `lobby-plan` (main lobby and sky lobbies of `hundred-floor` and `every-unit`), `rooftop-plan` (roofs of the same). Run it.
- [ ] **Step 2: Failing tests:** `InteriorTests.MatchesTheTypeScriptLayoutFor` each type and seed, every `it` of `interior.test.ts` as a test, `NoPropSpriteShowsAPerson` (the list of sprites with people comes from a scan of the atlas catalog, not from a hand list: every sprite id in a prop, lobby or rooftop atlas whose subject or state names a person or a person's state, `occupied`, `sleep`, `maid`, `guest`, `worker`, `person` or `people`; no spec may reference one; the report names any sprite the m6 shots show with a person that the scan missed); `LobbyPlanTests.MatchesTypeScript`; `RooftopPlanTests.MatchesTypeScript`; `PropGeometryTests.PropsSitInsideTheirRoom`, `DepthComesFromThePropClass`.
- [ ] **Step 3: Run** `test.ps1 -Platform EditMode -Filter "InteriorTests|LobbyPlanTests|RooftopPlanTests|PropGeometryTests"`: fails.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Run**: pass.
- [ ] **Step 6: Verify.** Shots `m6-interiors-1` to `m6-interiors-4` (`every-unit`, hour 14, zoom 4, one per row of the tower so every interior type appears once), `m6-lobby` (`hundred-floor` main lobby, zoom 4), `m6-rooftop` (`hundred-floor` roof, zoom 3). Run `shots.ps1 -Only m6-`. Open each PNG and describe: furniture inside each room at its depth (parallax between floor furniture and back wall visible near the screen edges), pictures and curtains on the back wall, lobby furniture and pictures, rooftop props, no prop showing a person. Name any room that looks empty or wrong.
- [ ] **Step 7: Commit** "Furnish rooms, lobbies and rooftops".

### Task 26: Construction, signs, tapes, garbage, overlay checker and heat overlay

**Files:**
- Create: `Core/Plans/ConstructionStages.cs` (port of `constructionStages.ts`: `BuildStageFor`, `SiteRects`), `Core/Plans/ConstructionReveal.cs` (port of `constructionReveal.ts`: `BuildMs = 700`, `BuildStaggerMs = 24`, `MaxStaggerMs = 500`, `RevealStep = 2`, `BuildEdgeColor = 0xffd400`, `BuildEdgeHeight = 2`, `BuildProgress`, `StaggerFor`, `RunDurationMs`, `RevealedHeight`, `ColumnRuns`), `Core/Render/SiteGeometry.cs`, `Core/Render/FrontMarks.cs`, `Core/Views/HeatOverlay.cs`
- Create: `Scene/Rendering/HeatOverlayRenderer.cs`, `Shaders/HeatOverlay.shader`
- Modify: `scripts/engine-cs/client-fixtures.ts` (sections `construction`, `site-views`), `Core/Views/LayoutBuilder.cs` (site percent, no access, for rent, for sale, garbage), `Core/Views/UnitVisual.cs` (`bool Listed; bool ForRent; bool ForSale; byte Garbage`; no access stays `Variant == Disconnected`), `Core/Render/ChunkBuilder.cs`, `Core/Host/SimHost.cs` (layout bump at a stage boundary, the heat copy once per game minute while an overlay is on), `Core/Host/DevRequest.cs` (`HeatOverlay(byte kind)`), `Core/Frames/RenderFrame.cs` (`byte[] Heat`, `byte HeatKind`, `int HeatVersion`), `Core/Console/ConsoleParser.cs` and `Core/Console/ConsoleAction.cs` (`Overlay(string kind)`: `heat`, `dirt`, `checker` or `off`), `Dev/ConsoleRunner.cs` (runs `Overlay`, a dev-only toggle), `Scene/TowerBootstrap.cs` (creates `HeatOverlayRenderer` and feeds it from `FrameTaken`), `Dev/shots.json`
- Test: `Tests/EditMode/ConstructionStagesTests.cs`, `Tests/EditMode/ConstructionRevealTests.cs`, `Tests/EditMode/FrontMarksTests.cs`, `Tests/EditMode/HeatOverlayTests.cs`, `Tests/EditMode/LayoutBuilderTests.cs`, `Tests/EditMode/ConsoleParserTests.cs` (`OverlayTakesHeatDirtCheckerOrOff`, `UnknownOverlayIsAnError`)

**Interfaces:**
- Consumes: `TowerState.Sites` (percent), `UnitVisual` (Task 14), the engine's heat maps (`TowerState.Heat`), `ChunkAccumulator` (Task 15), `AnimationClock` (Task 22).
- Produces:
  - Sites: construction stage sprite on the back wall (`z = 3`) and a scaffold quad at `z = 0`, revealed by `RevealedHeight` over `BuildMs` per run with the stagger, using the animation clock on the main thread through the `QuadInstance.startMs` field (Task 15) of the site's quads, written when the chunk is built (the shader reads `_AnimMs` and `startMs`; no per-frame CPU work). A site's percent is unit state (at most once per game minute); the layout version, and with it the chunk, changes only when `BuildStageFor(percent)` crosses to a new stage, so a tower with many sites does not rebuild chunks every step.
  - `FrontMarks.Add(UnitVisual unit, ...)`: no-access sign, for-rent and for-sale tapes, garbage bags, overlay checker, each a `QuadInstance` at `z = 0` (checker at `z = -1.0`), sprites as the web picks them (read `unitPlan.ts` for the subjects).
  - `HeatOverlay`: the simulation thread copies the heat grid of the overlay picked by the console (`Heat` noise or dirt rows, through the engine's heat view the web uses in `packages/host/src/views/heat-view.ts`, ported as `HeatOverlay.Build`) into a `byte[114 * 375]` once per game minute while the overlay is on; the frame carries it; the main thread uploads it into an `R8` texture; `HeatOverlay.shader` draws one quad over the tower at `z = -1.0` with the web's color ramp.
- Section `construction`: `buildStageFor` for percent 0 to 100, `siteRects` for each site of `every-unit` after building a row of units in it. Section `site-views`: for the same states, the site entries of the exported `buildSnapshot(state, null).units` (those with `construction` set). `siteView` itself is private to `packages/host/src/views/snapshot.ts`, and `packages/host` is not changed for this.

- [ ] **Step 1: Fixtures.** Run the two sections.
- [ ] **Step 2: Failing tests:** `ConstructionStagesTests.MatchesTypeScript`, `ConstructionRevealTests` (one per TS function, values from `constructionReveal.test.ts` if it exists, else from the fixture), `FrontMarksTests.ForRentTapeOnListedEmptyOffice`, `ForSaleTapeOnListedCondo`, `GarbageBagsWhenDirty`, `NoAccessSignWhenDisconnected`; `HeatOverlayTests.MatchesTheHeatViewOfTheHostForThe` `every-unit` fixture; `LayoutBuilderTests.SitePercentBumpsTheLayoutOnlyAtAStageBoundary`; the two `ConsoleParserTests` above.
- [ ] **Step 3: Run** `test.ps1 -Platform EditMode -Filter "ConstructionStagesTests|ConstructionRevealTests|FrontMarksTests|HeatOverlayTests|LayoutBuilderTests|ConsoleParserTests"`: fails.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Run**: pass.
- [ ] **Step 6: Verify.** Shots `m6-site-10`, `m6-site-40`, `m6-site-70`, `m6-site-95` (`hundred-floor` with `"commands": ["unit cinema 150 5"]` and `waitSteps` chosen so the site's percent is near the number; add a `untilSitePercent` field to the shot schema if the steps per percent are not constant, zoom 4), `m6-tapes` (`every-unit` with listed empty units, zoom 3), `m6-heat` (`event-showcase`, `overlay heat`, zoom 1). Run `shots.ps1 -Only m6-site` and `-Only m6-tapes` and `-Only m6-heat`. Open each and describe: the site at four stages with the scaffold in front, tapes and signs on the tower front, the heat overlay colors over the tower.
- [ ] **Step 7: Commit** "Draw construction sites, unit marks and the heat overlay".

### Task 27: Event effects

**Files:**
- Create: `Core/Plans/EventPlan.cs` (port of `eventPlan.ts`: `BlastMs = 600`, `HelicopterCrossingMs = 6000`, `WaterDropMs = 900`, `SantaCrossingMs = 20000`, `FireSpansOf`, `PlanFire`, `PlanRoaches`, `WeddingOf`, `PlanCathedral`, `FrameAt`, `TransientEffects`, `PlanBlast`, `WaterTargetOf`, `WaterDropStartMs`, `PlanHelicopter`, `PlanSanta`), `Core/Frames/EffectRecord.cs`, `Core/Views/EventViews.cs` (reads `Events.View.BuildEventViews` on the simulation thread into plain records)
- Create: `Scene/Rendering/EffectRenderer.cs`, `Core/Plans/CityLayout.cs` (`public static float PlaneScale(float z, float cameraDistance) => (cameraDistance + z) / cameraDistance`, used here and by Task 28)
- Modify: `scripts/engine-cs/client-fixtures.ts` (section `event-plan`), `Core/Frames/RenderFrame.cs` (`Effects`, `EffectCount`), `Core/Frames/PeopleFrameBuilder.cs` (bit 8, the wedding guest tint), `Core/Host/SimHost.cs` (fills effects on publish), `Scene/TowerBootstrap.cs` (creates `EffectRenderer`, feeds it from `FrameTaken` and from `Host.EventRaised`), `Dev/shots.json`
- Test: `Tests/EditMode/EventPlanTests.cs` (port of `eventPlan.test.ts` plus fixtures)

**Interfaces:**
- Consumes: `Events.View.BuildEventViews(TowerState)` (simulation thread), `SimHost.EventRaised` (Task 8), `AnimationClock` (Task 22), `QuadInstance` flags (Task 15).
- Produces:
  - `EffectRecord` is a `QuadInstance` (Task 15) with the animated-quad flags (frame count, frame length) and its `startMs`; no field is added. Fire, smoke, roaches and cathedral loops at `z = -0.6`; bomb blasts and water drops as transient effects started on the main thread from events drained in `DrainResults` (the `TransientEffects` port keeps a preallocated pool of 64; when it is full, a new effect overwrites the oldest entry); the helicopter and Santa on the sky layer at `z = 1500` above the tower top, scaled by `CityLayout.PlaneScale(z, d)` with `d = TowerCamera.FocusDistance`, so they keep their art size on screen (the same rule as the city in Task 28).
  - The wedding guest tint for people comes from `WeddingOf` and sets bit 8 of their `PersonRecord`.
- Section `event-plan`: every exported function for the `event-showcase`, `vip-wedding` and `bomb-search` states stepped until their events are active (fire, wedding, bomb), at elapsed times 0, 100, 500, 1000 ms.

- [ ] **Step 1: Fixtures.** Run the section.
- [ ] **Step 2: Failing tests:** every `it` of `eventPlan.test.ts` as a test; `EventPlanTests.MatchesTypeScriptFor` each state and time; `TransientEffectsPoolDoesNotAllocate` (start 100 blasts; the pool reuses entries; `GC.GetAllocatedBytesForCurrentThread` delta is 0 after warm-up), `FullPoolOverwritesTheOldestEffect` (65 blasts: the first one is gone and the 65th is drawn).
- [ ] **Step 3: Run** `test.ps1 -Platform EditMode -Filter EventPlanTests`: fails.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Run**: pass.
- [ ] **Step 6: Verify.** Shots `m6-fire` (`event-showcase` stepped to an active fire, zoom 3 on it), `m6-wedding` (`vip-wedding` during the wedding, zoom 3 on the cathedral), `m6-bomb` (`bomb-search` during the search, zoom 2), `m6-helicopter` (`event-showcase` with the helicopter crossing, zoom 1, top of the tower). Run `shots.ps1 -Only m6-fire`, then the other three prefixes. Open each and describe: fire and smoke at the front of the burning floors, wedding guests tinted warm and the cathedral effects, the bomb search, the helicopter above the tower.
- [ ] **Step 7: Commit** "Draw event effects".

---

## M7: sky, city, light, weather and post

### Task 28: Sky, city, light by phase and night emission

**Files:**
- Create: `Core/Plans/SkyColors.cs` (`SKY_STOPS`, `SKY_BACKGROUND`, `STAR_FLOOR`, `CLOUD_TINT`, `skyColorAt`, `makeStars` with count 700 and its fixed seed, `makeClouds` from `skyRows.ts`; `phaseWeight` is not ported again, it is `TimeOfDay.PhaseWeight` from Task 22), `Core/Plans/SkyTypes.cs` (`Rgb`, `Star`, `Cloud`), `Core/Plans/LightKeys.cs`
- Modify: `Scene/Lighting/SceneLighting.cs` (replaces the flat light of Task 13), `Scene/TowerBootstrap.cs` (creates `SkyRenderer` and `CityRenderer`), `Dev/Shots/ShotPlan.cs` and `Dev/Shots/ShotRunner.cs` (an optional `panPerFrame` for sequences)
- Create: `Scene/Sky/SkyRenderer.cs`, `Scene/Sky/CityRenderer.cs`, `Shaders/Sky.shader`, `Shaders/SkyObjects.shader`, `Shaders/City.shader`
- Modify: `scripts/engine-cs/client-fixtures.ts` (section `sky`), `Shaders/TowerBox.shader` (night emission), `Dev/shots.json`
- Test: `Tests/EditMode/SkyColorsTests.cs`, `Tests/EditMode/LightKeysTests.cs`, `Tests/PlayMode/CityRendererTests.cs`

**Interfaces:**
- Consumes: `TimeOfDay.PhaseAt`, `TimeOfDay.PhaseWeight`, `SkyTime` and `SkyPhase` (Task 22), `CityLayout.PlaneScale` (Task 27), `AtlasCatalog` sky atlas (`sky/day|dusk|night/top|middle|horizon`, `sky/cloud-a|cloud-b/<time>`, `sky/hills/<time>`, `sky/skyline/<time>`, `sky/sun/day`, `sky/moon/night`), `TowerCamera.FocusDistance` (Task 12).
- Produces:
  - `public readonly struct Rgb { public readonly double R, G, B; }` (0 to 255, as the TS tuple); `public readonly struct Star { public readonly double X, Y, Altitude; public readonly int Size; }`; `public readonly struct Cloud { public readonly double X, Y, Altitude, Scale, Alpha; public readonly bool Flip; }` (the `skyRows.ts` interfaces).
  - `public static class SkyColors { public static Rgb ColorAt(double altitude, SkyTime time); public static Rgb Blend(SkyPhase phase, double altitude); public static Star[] MakeStars(int count = 700); public static Cloud[] MakeClouds(); public static double AltitudeAtWorldY(float y); }`; the sky shader receives the stops of the from and to looks as a 2 x 16 `float4` array, the mix, and computes each pixel's color at the altitude where its view ray crosses `z = 0`.
  - Stars: 700 quads at `z = 2500` with `STAR_FLOOR` alpha by phase. Sun and moon at `z = 2000`, positioned by hour as the web does. Clouds: `cloud-a` and `cloud-b` at `z = 1500` to `2000`, drifting with `_AnimMs`, tinted by `CLOUD_TINT` of the phase.
  - City: hills at `z = 900`; three skyline planes at `z = 120`, `250` and `450`, each tiled from `sky/skyline/<time>` with offsets 0, 97 and 211 columns, tinted toward the sky horizon color by 0.25, 0.45 and 0.65. Each plane, and every far sprite (sun, moon, clouds, stars, and Task 27's helicopter and Santa), is scaled by `CityLayout.PlaneScale(z, d) = (d + z) / d`, where `d = TowerCamera.FocusDistance` is the camera's distance to `z = 0`: a plane `z` units behind the front is `d + z` from the camera, so this keeps the strip's art size on screen (at zoom 1, `d` is about 772 and the nearest plane scales by about 1.155). The scale follows `d` every frame as the camera zooms.
  - `public static class LightKeys { public static LightState At(SkyPhase phase); }` with `LightState { Rgb Color; float Intensity; Rgb Ambient; }`: day `#ffffff` 1.0, dusk `#ffb070` 0.8, night `#5a6fa8` 0.35; ambient is the sky horizon color times 0.35. The directional light points from the front left (`Euler(25, 35, 0)` toward `+z`); `SceneLighting` sets it once per rendered frame from `TimeOfDay.PhaseAt(renderStep)`. The box and quad shaders keep the Task 15 formula (diffuse normalized to the back wall, `min(1, diffuse + ambient)`), so at noon the back wall still shows the art's exact colors with the sky ambient added.
  - Night emission: `TowerBox.shader` adds `night texel * _NightWeight * 2.5` to emission when the night texel's luminance is above 0.6 and the day texel's at the same UV is lower by 0.2 (a lit window), so bloom (Task 29) picks it up. Lobby back walls get the same rule.
  - The box shader blends day and night sprites by `_NightWeight`, which Task 22's `FrameGlobals` already sets; this task does not set it again.
- Section `sky`: `skyColorAt` for altitudes 0 to 1 in 1/64 steps for each `SkyTime`, `makeStars()`, `makeClouds()`, `phaseWeight` for every phase of `skyPhaseAt` across a day (checked against `TimeOfDay.PhaseWeight`). If importing `skyRows.ts` under tsx fails because of `pixi.js`, the section is written by a vitest file `scripts/engine-cs/client-fixtures.sky.test.ts` run with the web package's vitest config (Pixi loads there); the report says which way was used.

- [ ] **Step 1: Fixtures.** Run the section.
- [ ] **Step 2: Failing tests:** `SkyColorsTests.MatchesTypeScriptColors`, `StarsMatchTypeScript`, `CloudsMatchTypeScript`, `PhaseWeightMatchesTypeScript` (on `TimeOfDay.PhaseWeight`); `LightKeysTests.NoonIsWhiteAtFullIntensity`, `NightIsLowBlue`. PlayMode `CityRendererTests.StripKeepsItsArtHeightOnScreenAtEveryPlane` (at zoom 1 and zoom 3, project the bottom and top of each skyline plane and the hills with `Camera.WorldToScreenPoint`: the strip's height in screen pixels equals its art height times the zoom within 1 pixel at every plane).
- [ ] **Step 3: Run** `test.ps1 -Platform EditMode -Filter "SkyColorsTests|LightKeysTests"` and PlayMode `-Filter CityRendererTests -NoSync`: fail.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Run** both, and PlayMode `-Filter ChunkRendererTests -NoSync` again: `BackWallMatchesTheAtlasAtNoon` still passes with the new light and ambient.
- [ ] **Step 6: Verify.** Shots `m7a-0300`, `m7a-0630`, `m7a-1200`, `m7a-1930`, `m7a-2200`: `hundred-floor`, hours 3, 6.5, 12, 19.5, 22, sunny, zoom 1, center `[187.5, 150]`. Run `shots.ps1 -Only m7a-`. Open the five PNGs and describe: the sky gradient by altitude matching the time, stars at night, sun or moon placed by hour, clouds, hills and three skyline planes with visible parallax and color fade, the tower lit warm at dusk and blue at night, lit windows at night, back walls showing the art's own colors at noon. Then add `m7a-pan` (the `m7a-1200` view as a sequence of 8 frames 100 ms apart with `"panPerFrame": [0.37, 0]`, a sub-pixel pan in world units per frame), run `shots.ps1 -Only m7a-pan`, and compare the skyline and hills across the 8 PNGs. The spec wants no shimmer on pan: if the far strips shimmer (texel edges flickering between frames), give the sky atlases mipmaps (the only exception to the Global Constraints' no-mipmap rule), re-run, and say which was needed.
- [ ] **Step 7: Commit** "Draw the sky, city and day-night light".

### Task 29: Weather, bloom, depth of field and the depth of field measurement

**Files:**
- Create: `Core/Plans/WeatherLook.cs` (port of the weather part of `skyRows.ts`: `skyWeatherOf`, `setSkyWeather`, `updateWeather` with transitions over 6 and 14 seconds of game time, overcast tint and alpha, rain slant and fade times)
- Create: `Scene/Sky/RainRenderer.cs`, `Shaders/Rain.shader`, `Scene/Post/PostSetup.cs`
- Modify: `Scene/Sky/SkyRenderer.cs`, `Scene/Lighting/SceneLighting.cs`, `Scene/TowerBootstrap.cs` (creates `RainRenderer` and `PostSetup`, and holds the one `WeatherLook`), `Core/Console/ConsoleParser.cs` and `Core/Console/ConsoleAction.cs` (`Dof(string mode)`: `gaussian`, `bokeh` or `off`; `Post(bool on)`: `on` or `off`), `Dev/ConsoleRunner.cs` (runs `Dof` and `Post`), `Dev/shots.json`, `docs/superpowers/specs/2026-12-02-unity-client-design.md` (the measured Gaussian and Bokeh numbers and the pick, in the Post-processing section)
- Test: `Tests/EditMode/WeatherLookTests.cs`, `Tests/EditMode/ConsoleParserTests.cs` (`DofTakesGaussianBokehOrOff`, `PostTakesOnOrOff`), `Tests/PlayMode/PostSetupTests.cs`, `Tests/PlayMode/WeatherConsoleTests.cs`

**Interfaces:**
- Consumes: `RenderFrame.Weather` (Task 7), `TowerCamera.FocusDistance` (Task 12), URP `Volume`, `Bloom`, `Tonemapping`, `DepthOfField`.
- Produces:
  - `public sealed class WeatherLook { public void SetCondition(byte weather); public void Update(double gameSeconds); public float Overcast; public float Rain; public float CloudDensity; }` driven by the frame's `Weather` (or the console's forced look). Values from `skyRows.ts`: `RAIN_FADE_SECONDS = 6`, `COVER_FADE_SECONDS = 14`, `RAIN_SPEED = 900` (art pixels a second), `RAIN_SLANT = 0.18`, `OVERCAST_TINT = #8d96a8`, `OVERCAST_COLOR = #4a5268`, `OVERCAST_ALPHA = 0.5`, `STORM_TINT = #6b7388`.
  - Rain: two scrolling sheets, at `z = -20` and `z = 60`, with that slant and fade.
  - `PostSetup`: a global `Volume` made from code with `Bloom` (threshold 1.0, intensity 0.6, scatter 0.65; tuned on the shots), `Tonemapping` mode `None`, `DepthOfField` mode `Gaussian` with `gaussianStart = 12`, `gaussianEnd = 400`, `gaussianMaxRadius = 1.5`; each frame it sets the start and end relative to the camera distance (`FocusDistance + 12` and `FocusDistance + 400`). Camera: `UniversalAdditionalCameraData.renderPostProcessing = true`, HDR on, MSAA off.
  - Measurement: `PostSetup.Mode` switchable by the console (`dof gaussian|bokeh|off`), and `post off` turns the whole volume off (`renderPostProcessing = false`) for Task 30's `postMs` pass. Bokeh focus distance = `FocusDistance`, aperture and focal length tuned on shots.

- [ ] **Step 1: Failing tests:** `WeatherLookTests.RainFadesOverSixGameSeconds`, `CloudCoverFadesOverFourteenGameSeconds`, `OvercastUsesTheWebTintAndAlpha`; the two `ConsoleParserTests` above; `PostSetupTests.VolumeHasBloomNoTonemappingAndGaussianDof`, `DofTracksTheCameraDistance`; PlayMode `WeatherConsoleTests.ForcedLookNeverTouchesTheEngine` (`vertical-slice` at speed 0: `HashQuery`, then `weather rain` through `ConsoleRunner`, wait 60 frames, `HashQuery` again: the two hashes are equal and `WeatherLook.Rain` is above 0).
- [ ] **Step 2: Run** `test.ps1 -Platform EditMode -Filter "WeatherLookTests|ConsoleParserTests"` and PlayMode `-Filter "PostSetupTests|WeatherConsoleTests" -NoSync`: fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** both: pass.
- [ ] **Step 5: Verify.** Shots: the same view as Task 28 at 03:00, 06:30, 12:00, 19:30 and 22:00, each in `sunny`, `cloudy` and `rain`, named `m7b-<hhmm>-<weather>` (15 shots, now with post). Run `shots.ps1 -Only m7b-`. Open all fifteen PNGs and describe: lit windows and fire bloom at night and nothing blooming at noon; the tower sharp and the city blurred, stronger with distance; noon colors unchanged from Task 28 (no tonemapping shift); cloudy grayer and darker; rain sheets in front of and behind the tower.
- [ ] **Step 6: Measure.** Build the development player (`PlayerBuild.BuildDevelopment`), run `perf.ps1 -Seconds 60 -Hour 22 -NoBuild` three times with `-PlayerArgs '-tmConsole "weather rain; dof gaussian"'`, `'... dof bokeh'` and `'... dof off'`. Post cost = GPU p50 minus the `off` run's. Bokeh replaces Gaussian only if it costs at most 1.5 ms more and the shots (`m7b-2200-rain` taken with each mode, named `m7c-dof-gaussian` and `m7c-dof-bokeh`, run with `-Only m7c-`) show a visible gain. Write the three GPU numbers, the post cost and the pick into the spec's Post-processing section, replacing "In M7 the builder measures ...".
- [ ] **Step 7: Commit** "Add weather, bloom and depth of field, and record the depth of field measurement".

---

## M8: performance sign-off

### Task 30: Performance sign-off and final shots

**Files:**
- Modify: `scripts/unity/perf.ps1` (`-Budgets full`, two passes: noon sunny and night rain), `Editor/PlayerBuild.cs` (`BuildRelease()`: non-development Mono player to `apps/unity/Build/Release/`), `docs/superpowers/specs/2026-12-02-unity-client-design.md` (a "Measured" subsection under Performance budgets), `Dev/shots.json`
- Modify as the measurement requires: `Core/Render/ChunkBuilder.cs`, `Scene/Rendering/*.cs`, and, only with traces proving no result change, `packages/engine-cs/src/TowerMagnate.Engine/*.cs` allocation fixes
- Create: `scripts/unity/build.ps1`
- Test: the full suites and the perf report

**Interfaces:**
- Consumes: `perf.ps1` and `PerfReport` (Task 23), `PlayerBuild` (Task 23), every earlier task.
- Produces: `build.ps1 [-Development]` runs `sync.ps1` and `PlayerBuild.BuildRelease` (or `BuildDevelopment`), prints the output path and size.
- Produces: `perf.ps1 -Budgets full` checks every budget of the Global Constraints over a 300 s run per pass and writes one JSON per pass (`<date>-noon.json`, `<date>-night-rain.json`); the night pass uses `-Hour 22 -PlayerArgs '-tmConsole "weather rain"'`; draw calls are checked in a third 30 s pass with `-PlayerArgs '-tmConsole "zoom 1"'`; a fourth 60 s pass repeats the night pass with `post off` added to the console line, and the script writes `postMs` (night `gpuMs.p50` minus this pass's `gpuMs.p50`) into the night JSON. Budget mapping: frame `frameMs.p99` under 12 ms; main thread `mainMs.p99` under 4 ms on steady frames and `rebuildFrameMainMs.p99` under 8 ms on rebuild frames; GPU `gpuMs.p99` under 6 ms and `postMs` under 1.5 ms; draw calls `drawCalls.max` under 300 at zoom 1; step `stepMs.p50` at most 5.8 ms; publish `publishMs.p50` under 0.5 ms; `gcAllocBytesPerFrame.max` 0; `gcFramesOver25Ms` 0; `gcFramesOver16_7MsPerMinute` at most 1; save `cloneMs` under 10, `gzipMs` under 3,000, `maxFrameMsDuringSave` under 25; `loadSeconds` under 5.

- [ ] **Step 1: Run** `perf.ps1 -Budgets full`. Expected on the first run: the report and a list of misses (or none).
- [ ] **Step 2: Fix each miss**, one cause at a time, re-running only the affected pass after each fix. Allowed fixes: chunk size, upload sizes and frequency, culling, shader cost, post settings, and engine allocation cuts. An engine change must keep `dotnet test packages/engine-cs` (full, traces included) and `unity-check.ps1` passing; commit each engine change separately with its own message ("Cut allocations in <module> step"), as the Global Constraints allow for this task. Engine changes touch `packages/engine-cs` only, so no stack restart follows.
- [ ] **Step 3: Run** `perf.ps1 -Budgets full` until exit 0. If a budget cannot be met on the dev PC after the allowed fixes, stop and write the numbers and causes in the report; do not change a budget.
- [ ] **Step 4: Run** every suite: `test.ps1 -Platform EditMode`, `test.ps1 -Platform PlayMode -NoSync` (with the stack up so `SaveRoundTripTests` runs), `dotnet test packages/engine-cs`, `unity-check.ps1`. All pass.
- [ ] **Step 5: Build.** `build.ps1`: the release player builds; start it with `-logFile apps/unity/Logs/release.log`, stop the process from the script after 20 s (the `-tm` arguments live in the Dev assembly and do nothing in a release player), and check the log for exceptions and errors. A release player has no Dev assembly, so the startup hook stays null and the default start runs `StartFlow` with a null `TowerApi` (no `TM_SERVER_URL`, no `server.json`): `NeedsLogin`, and the login-needed message is on screen; that is the expected result, and the log shows no `NullReferenceException`.
- [ ] **Step 6: Spec.** Add "Measured" under Performance budgets in the client spec: the date, machine, and each budget with its measured value from both passes, and the Mono step median from the player.
- [ ] **Step 7: Final shots.** Add `m8-final-*` shots: the five hours of `m7a-` with `full-15k` (sunny), `m8-final-every-unit` (zoom 2, noon), `m8-final-events` (`event-showcase` fire at night, rain). Run `shots.ps1 -Only m8-final`. Open each PNG and describe it.
- [ ] **Step 8: Commit** "Sign off the Unity client's performance and record the measurements".
