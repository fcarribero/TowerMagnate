# C# engine library implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Port `packages/engine` and the parts of `packages/shared` it imports to a standalone C# library that gives the same results as the TypeScript engine, checked day by day against traces.

**Architecture:** One .NET Standard 2.1 class library (`TowerMagnate.Engine`) with no Unity references, a small JavaScript compatibility layer that reproduces the JS behaviors the engine relies on (property order, rounding, stable sort, number formatting), a hand-ported state model that serializes to the same JSON shape as `TowerState`, and module by module ports of the engine with their tests. A Node script writes reference traces from the TypeScript engine; a C# test compares against them.

**Tech Stack:** C# 9 (the highest Unity accepts), .NET Standard 2.1 for the library, .NET 10 SDK and xUnit for tests, Newtonsoft.Json 13.0.3 (the same major as Unity's `com.unity.nuget.newtonsoft-json`), Node 22 and tsx for the trace script.

**Spec:** `docs/superpowers/specs/2026-12-02-unity-port-design.md`

## Global Constraints

- Library target `netstandard2.1`, `LangVersion` 9.0, `Nullable` enabled. No reference to UnityEngine or any Unity package.
- No `float`, `decimal`, `DateTime`, `System.Random`, `Environment.TickCount`, `Stopwatch`, threads or tasks inside the library. `Stopwatch` is allowed in the benchmark program only.
- TS `number` fields and values become C# `double`. Locals used only as array indexes or loop counters may be `int`. RNG words are `uint`.
- `Math.sin`, `Math.cos`, `Math.exp`, `Math.log`, `Math.pow` are never called directly; `DetMath` (Task 2) is used instead, in both TypeScript and C#.
- Every TS `Record<string, T>` iterated by the engine becomes `JsRecord<T>` (Task 1). `Dictionary` is never enumerated in simulation code.
- Every TS `Array.prototype.sort` becomes `JsArray.StableSort` (Task 1). String comparison is always `StringComparer.Ordinal`.
- Save: gzip JSON with `schemaVersion: 1`. The C# engine does not port `migrations/`.
- One C# file per TS module, same name in PascalCase (`trip-ledger.ts` becomes `TripLedger.cs`), inside namespace `TowerMagnate.Engine` (shared code in `TowerMagnate.Engine.Shared`). Exported functions become `public static` members of a static class named after the module, same names in PascalCase.
- Tests mirror TS test files (`trip-ledger.test.ts` becomes `TripLedgerTests.cs`); each `it(...)` becomes a `[Fact(DisplayName = "<the it text>")]` with the same assertions and values.
- Engine freeze: no new game features in `packages/engine` or `packages/shared` while this plan runs. A rule-changing bug fix is mirrored in C# and the traces are regenerated (Task 4 script).
- Commit straight to `develop` after each task. Commit messages in English, no tool attribution, no Co-Authored-By trailer.
- After a commit that changes TypeScript (Tasks 2 and 4), restart the docker stack (`pnpm stack`).

## Review Focus

- A `Record` keyed by person numbers or other integer-like strings: JS iterates integer-like keys in ascending numeric order before the other keys in insertion order. C# must iterate the same way (test in Task 1).
- Rounding halves: JS `Math.round(2.5)` is `3` and `Math.round(-2.5)` is `-2`; C# `Math.Round` rounds halves to even and gives `2` and `-2`. Every rounding goes through `JsMath.Round` (test in Task 1).
- A sort with equal keys: JS sort is stable, `List<T>.Sort` is not. Ties must keep input order (test in Task 1).
- Numbers in canonical JSON: `1e21`, `1e-7`, `-0`, `0.1 + 0.2` must print exactly as `JSON.stringify` prints them, or hashes differ (test in Task 1).
- Fields that are optional in TS (`heat?`) versus nullable (`vipVisit: VipVisit | null`): missing must stay missing and `null` must stay `null` through a load and save, or hashes differ (test in Task 3).

---

### Task 1: Solution scaffold and JavaScript compatibility layer

**Files:**
- Create: `packages/engine-cs/TowerMagnate.Engine.sln`, `packages/engine-cs/Directory.Build.props`, `packages/engine-cs/.gitignore` (`bin/`, `obj/`)
- Create: `packages/engine-cs/src/TowerMagnate.Engine/TowerMagnate.Engine.csproj`
- Create: `packages/engine-cs/src/TowerMagnate.Engine/Js/JsRecord.cs`, `JsMath.cs`, `JsArray.cs`, `JsNumber.cs`, `CanonicalJson.cs`
- Create: `packages/engine-cs/tests/TowerMagnate.Engine.Tests/TowerMagnate.Engine.Tests.csproj` (net10.0, xUnit)
- Create: `packages/engine-cs/tests/TowerMagnate.Engine.Tests/Js/*Tests.cs`
- Create: `scripts/engine-cs/js-fixtures.ts`, output `packages/engine-cs/fixtures/js-numbers.json`
- Modify: `package.json` (script `"engine-cs:test": "dotnet test packages/engine-cs"`)

**Interfaces:**
- Produces:
  - `JsRecord<T>`: ordered string-keyed map with JS property order. `T this[string key]`, `bool TryGetValue`, `void Set(string key, T value)`, `bool Remove(string key)`, `bool ContainsKey`, `int Count`, `IEnumerable<string> Keys`, `IEnumerable<T> Values`, `IEnumerable<KeyValuePair<string,T>> Entries` (all in JS order). Has a Newtonsoft converter that reads and writes it as a JSON object in that order.
  - `JsMath.Round(double)`, `JsMath.Sign(double)`, `JsMath.Max(params double[])`, `JsMath.Min(params double[])` (NaN and `-0` as JS), `JsMath.Imul(int,int)`, `JsMath.ToUint32(double)`, `JsMath.ToInt32(double)`.
  - `JsArray.StableSort<T>(List<T> list, Comparison<T> compare)`; `JsArray.SortStrings(List<string>)` (ordinal, as JS default sort on strings).
  - `JsNumber.ToJsString(double)`: same text as JS `String(n)`.
  - `CanonicalJson.Write(JToken)`: sorted keys, JS number text, same as `canonicalJson` in `hash.ts`.

- [ ] **Step 1: Write `scripts/engine-cs/js-fixtures.ts`**

Writes `fixtures/js-numbers.json`: an array of `{ bits: string, text: string, round: string }` where `bits` is the IEEE 754 hex of the double, `text` is `String(n)` and `round` the hex of `Math.round(n)`. Inputs: `0, -0, 1, -1, 0.1+0.2, 1e21, 1e-7, 123456789.125, 2.5, -2.5, 0.5, -0.5, 1/3, 2**53, 5e-324, 1.7976931348623157e308, NaN, Infinity, -Infinity`, plus 500 doubles from a fixed-seed splitmix stream spread over exponents -30 to 30. Run: `pnpm tsx scripts/engine-cs/js-fixtures.ts`.

- [ ] **Step 2: Write the failing tests**

`JsNumberTests`: for every fixture entry, `JsNumber.ToJsString(BitsToDouble(bits)) == text` and `BitConverter.DoubleToInt64Bits(JsMath.Round(x)) == round bits`.
`JsRecordTests`: after `Set("b")`, `Set("10")`, `Set("a")`, `Set("2")`, `Keys` is `["2","10","b","a"]`; removing and re-adding `"b"` moves it after `"a"`; `"01"` and `"-1"` and `"4294967295"` count as string keys (not array indexes), `"4294967294"` counts as an index.
`JsArrayTests`: sorting 1,000 pairs `(key = i % 7, order = i)` by key keeps `order` ascending within each key; `SortStrings(["b","B","a","é","Z"])` gives `["B","Z","a","b","é"]`.
`CanonicalJsonTests`: `{"b":1,"a":[0.1,-0,1e21]}` writes `{"a":[0.1,0,1e+21],"b":1}`.

- [ ] **Step 3: Run tests to verify they fail**

Run: `dotnet test packages/engine-cs`
Expected: FAIL, types not defined.

- [ ] **Step 4: Implement the types listed under Interfaces**

`JsNumber.ToJsString`: get the shortest round-trip digits with `d.ToString("R", CultureInfo.InvariantCulture)` (check round trip; fall back to `"G17"` when it does not), then lay them out with the ECMAScript Number::toString rules (exponent form when the decimal exponent is >= 21 or <= -7, `e+`/`e-`, no leading zeros in the exponent, `-0` prints `0`).

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test packages/engine-cs`
Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add packages/engine-cs scripts/engine-cs package.json
git commit -m "Add the C# engine solution and the JavaScript compatibility layer"
```

### Task 2: Deterministic math in TypeScript and C#

**Files:**
- Create: `packages/shared/src/det-math.ts`, `packages/shared/src/det-math.test.ts`
- Modify: `packages/engine/src/weather.ts:142,148,190`, `packages/engine/src/energy.ts:28`, `packages/shared/src/stress-score.ts:10`, and their tests where they assert exact values
- Modify: `packages/shared/src/index.ts` (export `detCos`, `detLog`, `detExp`)
- Create: `packages/engine-cs/src/TowerMagnate.Engine/Js/DetMath.cs`, test `DetMathTests.cs`
- Modify: `scripts/engine-cs/js-fixtures.ts` (adds `fixtures/det-math.json`)

**Interfaces:**
- Produces: TS `detCos(x: number): number`, `detLog(x: number): number`, `detExp(x: number): number`; C# `DetMath.Cos(double)`, `DetMath.Log(double)`, `DetMath.Exp(double)`, `DetMath.PI` (= `Math.PI`).

- [ ] **Step 1: Write the failing TS test**

`det-math.test.ts`: `detCos(0) === 1`; `|detCos(x) - Math.cos(x)| < 1e-12` for 1,000 x in [-50, 50]; same for `detLog` on (1e-9, 1e9) and `detExp` on [-50, 50]; `detLog(1) === 0`; `detExp(0) === 1`.

- [ ] **Step 2: Implement `det-math.ts`**

Only `+ - * /`, `Math.floor` and comparisons. Cos: reduce by `2*PI` and to [0, PI/4] with fixed constants, Taylor or minimax polynomial evaluated in a fixed Horner order. Log: split mantissa and exponent with repeated halving or doubling (no bit tricks), `log(m)` by the atanh series `2*(s + s^3/3 + ...)` with `s = (m-1)/(m+1)` to a fixed term count, plus `e * LN2`. Exp: `x = k*LN2 + r`, polynomial for `exp(r)`, multiply by `2^k` built by repeated multiplication. Write the operation order so the C# port can copy it line for line.

- [ ] **Step 3: Replace the calls in weather, energy and stress score; update their exact-value assertions; run `pnpm test`**

Expected: PASS.

- [ ] **Step 4: Add `det-math.json` to the fixture script**

2,000 inputs per function with input and output as hex bits.

- [ ] **Step 5: Write `DetMathTests` asserting bit equality with every fixture entry; port `DetMath.cs` line for line; run `dotnet test packages/engine-cs`**

Expected: PASS.

- [ ] **Step 6: Commit and restart the stack**

```bash
git add packages/shared packages/engine scripts/engine-cs packages/engine-cs
git commit -m "Use deterministic cos, log and exp in the engine so the C# port can match it"
pnpm stack
```

### Task 3: State model and save format

**Files:**
- Create: `packages/engine-cs/src/TowerMagnate.Engine/Shared/State/*.cs` (one file per group of types in `packages/shared/src/engine.ts`, `people.ts`, `ledger.ts`, `progress.ts`, `flight.ts`, `levels.ts`)
- Create: `.../Shared/Commands.cs`, `.../Shared/EngineEvents.cs` (the `Command`, `QueuedCommand` and `EngineEvent` unions)
- Create: `.../Serialization.cs` (port of `serialization.ts` without migrations), `.../Hash.cs`
- Create: `scripts/engine-cs/state-fixtures.ts`, output `packages/engine-cs/fixtures/states/*.json`
- Test: `SerializationTests.cs`, `HashTests.cs`

**Interfaces:**
- Produces: `TowerState` and every type it references, with JSON property names equal to the TS names (camelCase). TS `x?: T` maps to a property with `[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]`; TS `x: T | null` maps to a nullable property always written. Unions with a `type` or `kind` tag map to an abstract base class plus one subclass per case and a converter keyed on the tag.
  - `Serialization.SerializeState(TowerState) -> string`, `Serialization.DeserializeState(string) -> TowerState` (throws `SaveFormatException` on a `schemaVersion` other than 1), `Serialization.ToGzip(TowerState) -> byte[]`, `Serialization.FromGzip(byte[]) -> TowerState`.
  - `Hash.HashState(TowerState) -> string` (8 hex digits, FNV-1a over `CanonicalJson`), same result as `hashState` in `hash.ts`.
  - `TowerState.Clone()` deep copy (used by tests and the Unity host later).

- [ ] **Step 1: Write `state-fixtures.ts`**

Builds with the TS testing helpers: `tenFloorOfficeTowerPlan` after 2 days, the vertical slice after 3 days, `hundredFloorTower` after 1 day, and `eventShowcaseTower` with an active event. Writes each state's `serializeState` JSON and its `hashState`, with `schemaVersion` set to 1. Run it.

- [ ] **Step 2: Write the failing tests**

For each fixture: deserializing then serializing gives JSON whose `CanonicalJson` equals the fixture's; `Hash.HashState` equals the fixture hash. A state with `heat` missing and `vipVisit: null` round-trips with `heat` still missing and `vipVisit` still `null`. A state with `schemaVersion: 2` throws `SaveFormatException`. Gzip round trip keeps the hash.

- [ ] **Step 3: Run tests to verify they fail, port the types, run tests to verify they pass**

Run: `dotnet test packages/engine-cs --filter Serialization|Hash`
Expected after the port: PASS.

- [ ] **Step 4: Commit**

### Task 4: Reference traces from the TypeScript engine

**Files:**
- Create: `scripts/engine-cs/traces.ts`, output `packages/engine-cs/fixtures/traces/<case>.json`
- Modify: `package.json` (script `"engine-cs:traces"`)

**Interfaces:**
- Produces: trace file `{ case, seed, days, initialState, commands: [{ step, command }], days: [{ day, hash, events: EngineEvent[] }] }`. `initialState` is the serialized state at day 0, so the C# side does not need the tower builder to start a case. `commands` are the scripted commands the case queues, with the step they go in.
- Produces the case list, used by Task 15: `ten-floor-office` (7 days, events off), `vertical-slice` (its `VERTICAL_SLICE_DAYS`, seed `VERTICAL_SLICE_SEED`), `economy-two-weeks` (14), `hotel-housekeeping-two-weeks` (14), `trip-replan` (its days), `long-run` (the `long-run` testing helper), `hundred-floor` (2), `event-showcase` (7), `progression-bot` (60).

- [ ] **Step 1: Write the script**

For each case, build the tower with the same helpers and engine the scenario test uses, record day 0, run one game day at a time, record `hashState` and that day's events. With `--dump <case> <day>` it also writes the full canonical JSON of that day to `fixtures/traces/dumps/` (gitignored), for finding the field that differs.

- [ ] **Step 2: Run `pnpm engine-cs:traces` twice and check the files are identical**

Expected: `git diff --stat` empty after the second run.

- [ ] **Step 3: Commit**

### Task 5: Shared catalog, balance and helpers

**Files:**
- Create in `.../Shared/`: `Balance.cs`, `Units.cs` (`UNIT_CATALOG`), `People.cs` (`PERSON_KINDS`, `VENUE_STAFF`), `PeopleSchedules.cs`, `Levels.cs`, `Names.cs`, `Pricing.cs`, `StressScore.cs`, `Cadence.cs`, `StairsSpacing.cs`, `Flight.cs`, `NewsRules.cs`
- Test: port of `balance.test.ts`, `units.test.ts`, `levels.test.ts`, `names.test.ts`, `people.test.ts`, `stress-score.test.ts`

**Interfaces:**
- Produces: constants with the TS names in PascalCase (`STARTING_MONEY` becomes `Balance.StartingMoney`), catalog as `IReadOnlyDictionary<UnitType, UnitSpec>` built in a static constructor. Not ported: `messages.ts`, `money-text.ts`, `auth.ts`, `account.ts`, `errors.ts`, `protocol/` (UI and transport).

- [ ] **Step 1: Port the tests, run, see them fail**
- [ ] **Step 2: Port the modules; also add a test that serializes the whole catalog to canonical JSON and compares with `fixtures/catalog.json` written by a new section in `state-fixtures.ts`**
- [ ] **Step 3: Run `dotnet test packages/engine-cs`, expect PASS, commit**

### Tasks 6 to 14: Engine modules

Each of these tasks follows the same steps, so they are listed once:

- [ ] Port the listed TS test files to C#, run them, see them fail.
- [ ] Port the listed modules.
- [ ] If a module's tests need a module from a later task, port that module now and remove it from the later task's list.
- [ ] Run `dotnet test packages/engine-cs`, expect PASS for everything ported so far.
- [ ] Commit with a message naming the area ported.

The test files for each task are the `.test.ts` files with the same names as the modules listed, plus those listed explicitly.

**Task 6: Foundations.** `rng`, `clock`, `calendar`, `weather`, `energy`, `grid`, `hash` (already done in Task 3, tests only), `time-windows`, `street`, `units`, `pricing`, `person-stress`, `trip-stress`, `ambient-stress`, `synergies`, `noise`, `children`, `comfort-units`, `elevator-queues`, `security-upgrades`, `layout-changes`, `notices`, `news-limit`, `news`, `police-phase`, `sleep`. RNG test must also check the first 1,000 draws of `createRng(12345)` against a fixture added to `js-fixtures.ts` in this task.

**Task 7: Step core.** `state`, `step` (`createEngine(EngineRules)`, with `towerSystems` left as an empty list until Task 15), `scheduler`, `money`, `milestones`, `reputation`, `commands/index` (dispatch only). Tests: `step.test.ts`, `step-isolation.test.ts`, `scheduler.test.ts`, `money.test.ts`, `state.test.ts`. The C# step mutates the state passed in and returns it; `step-copy.ts` is not ported, and tests from `step-graph.test.ts` that check copy sharing are dropped with a comment naming the spec section "Calls made during review".
- Produces: `Engine Step.CreateEngine(EngineRules rules)`; `Engine.Step(TowerState state, IReadOnlyList<QueuedCommand> commands, int steps) -> StepResult { TowerState State; List<EngineEvent> Events; List<CommandResult> Results }`; `EngineRules { IReadOnlyDictionary<string, CommandHandler> CommandHandlers; IReadOnlyList<TowerSystem> Systems }`; `delegate void TowerSystem(StepContext ctx)`; `StepContext { TowerState Tower; List<EngineEvent> Events; }`.

**Task 8: People and evaluation.** `people`, `trip-ledger`, `unit-evaluation`, `unit-value`, `appraisal`, `neighbors`, `unit-parking`, `evaluation`, `evaluation-reasons`, `heat`, `population`. Extra tests: `people-snapshot.test.ts`, `unit-evaluation.test.ts`, `evaluation-effects.test.ts`, `appraisal-listing.test.ts`.

**Task 9: Routing.** `routing/transport-graph`, `routing/route-planner`, `routing/walkable-runs`, `unit-connections`, `lobbies`, `planned-path` tests. Extra tests: `transport-graph-updates.test.ts`.

**Task 10: Trips and elevators.** `trek`, `elevators`, `hotel-guest-trip`, `unit-use`, `outside-tower`, `outside-entrances`. Extra tests: `trek-ride.test.ts`, `street-walk.test.ts`, `walk-stress.test.ts`, `driving.test.ts`, `elevator-queues.test.ts`.

**Task 11: Commands and construction.** Every file in `commands/` except `index` (done), plus `construction`, `outfit`. Extra tests: `construction.test.ts` and every test in `commands/`.

**Task 12: Daily routines and venues.** `office-routine`, `resident-routine`, `venue-visitors`, `venue-staff`, `venues`, `venue-people`, `films`, `show-visitors`, `customers`, `parking`. Extra tests: `worker-stress.test.ts`, `stress-causes.test.ts`.

**Task 13: Hotel and housing.** `hotel`, `hotel-guests`, `housekeeping`, `cleaning`, `infestation`, `condos`, `leases`, `prospects`.

**Task 14: Services, economy and events.** `doctors` (and `medical-visits` tests), `police`, `couriers`, `wedding`, `data-centers`, `rooftop`, `contracts`, `loans`, `upkeep`, `stars`, `awards`, `stories`, `requests`, `morning-report`, every file in `events/`. Extra tests: `obrador-crews.test.ts`, `balance-news.test.ts`, `news-limit.test.ts`, `security-upgrades.test.ts`.

### Task 15: Full engine, testing helpers, scenarios and trace comparison

**Files:**
- Modify: `.../Step.cs` (fill `TowerSystems` in the same order as `towerSystems` in `step.ts`), `.../Index.cs` (public surface of `index.ts`: `NewTower(uint seed)`, `CreateEngine`, `TowerCommandHandlers`, `TowerSystems`, serialization, hash)
- Create: `.../Testing/` in the test project: ports of `testing/scenario.ts`, `summary.ts`, `tower-builder.ts`, `ten-floor-office-tower.ts`, `vertical-slice.ts`, `economy-scenario.ts`, `hundred-floor-tower.ts`, `event-showcase-tower.ts`, `long-run.ts`, `finish-sites.ts`, `accept-stars.ts`, `customer-day.ts`, `listing.ts`, `evaluation-scenario.ts`, `progress-news.ts`
- Create: `tests/.../Scenarios/*Tests.cs` (ports of the eight files in `packages/engine/src/scenarios`), `tests/.../TraceTests.cs`

**Interfaces:**
- Consumes: trace format from Task 4.
- Produces: `TraceRunner.Run(TraceFile trace) -> TraceResult { int? FirstBadDay; string? Expected; string? Actual; }`.

- [ ] **Step 1: Write `TraceTests`, a `[Theory]` over every file in `fixtures/traces` except `progression-bot`: load `initialState`, queue `commands` at their steps, run day by day, assert each day's hash and event list (as canonical JSON) equal the trace. On a mismatch the message names the case, the day, and the command to dump that day from TS (`pnpm engine-cs:traces --dump <case> <day>`).**
- [ ] **Step 2: Port the scenario tests and testing helpers; run, see failures**
- [ ] **Step 3: Wire `TowerSystems`; fix mismatches until every trace case and scenario test passes. Each fix goes in the module it belongs to, with a unit test that pins the difference.**
- [ ] **Step 4: Run `dotnet test packages/engine-cs`, expect PASS, commit**

### Task 16: Progression bot

**Files:**
- Create: test project `Testing/ProgressionBot.cs`, `ProgressionLayout.cs`, `ProgressionReport.cs`; `ProgressionBotTests.cs`

- [ ] **Step 1: Port `progression-bot.test.ts`, run, see it fail**
- [ ] **Step 2: Port the bot. It queues commands from state, so its trace checks that the C# bot picks the same commands: compare each day's hash with the `progression-bot` trace.**
- [ ] **Step 3: Run tests, expect PASS, commit**

### Task 17: Benchmarks and performance target

**Files:**
- Create: `packages/engine-cs/bench/TowerMagnate.Engine.Bench/` (console, net10.0, Release), ports of `scripts/bench-person-pool.ts`, `scripts/bench-route-planner.ts`, `scripts/bench-transport.ts`, and `testing/full-tower.ts` for the 15,000 person tower
- Modify: `package.json` (`"engine-cs:bench"`)

**Interfaces:**
- Produces: a run that prints, for the full tower, median and p99 milliseconds per step over one game day after one day of warm-up, and the share of one core used at speed 5.

- [ ] **Step 1: Find the steps per real second at speed 5 in `packages/host/src/runner/real-time.ts` and put it in the bench as `Speed5StepsPerSecond`.**
- [ ] **Step 2: Port the bench tower and runs. Pass condition printed by the program: `median_ms * Speed5StepsPerSecond <= 500` (half a core). Also print allocated bytes per step from `GC.GetAllocatedBytesForCurrentThread`.**
- [ ] **Step 3: Run `pnpm engine-cs:bench` on the dev machine and record the numbers and the CPU in `packages/engine-cs/README.md`. If it misses the target, profile and fix the hot spots in this task, keeping all traces green.**
- [ ] **Step 4: Commit**

### Task 18: Load and run in Unity (Mono)

**Files:**
- Create: `packages/engine-cs/unity-check/` (a minimal Unity project kept in the repo for CI later: `Packages/manifest.json` with `com.unity.nuget.newtonsoft-json`, `Assets/Engine/` with a copy step, `Assets/Editor/TraceCheck.cs`)
- Create: `scripts/engine-cs/unity-check.ps1`

- [ ] **Step 1: Find the newest installed Unity 6 editor with `unity` CLI or Unity Hub; if none is installed, stop and ask the user which to install.**
- [ ] **Step 2: The script builds the library in Release, copies `TowerMagnate.Engine.dll` and the trace fixtures into the project, and runs Unity in batch mode with `-executeMethod TraceCheck.Run`, which runs the `ten-floor-office` and `vertical-slice` traces on Mono and exits 0 when every daily hash matches.**
- [ ] **Step 3: Run it; expect exit code 0 and a log line `trace ok: ten-floor-office`, `trace ok: vertical-slice`.**
- [ ] **Step 4: Commit**

### Task 19: Documentation

**Files:**
- Create: `packages/engine-cs/README.md` (how to build, test, regenerate fixtures, run the bench and the Unity check; the JS compatibility rules from Global Constraints)
- Modify: `docs/ARCHITECTURE.md` (a short section saying the C# engine exists, where it lives, and that the TS engine is frozen until project 5)

- [ ] **Step 1: Write both, in Spanish for `ARCHITECTURE.md` as the rest of that file, English for the README.**
- [ ] **Step 2: Commit**
