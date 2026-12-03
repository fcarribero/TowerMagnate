# Tower Magnate engine (C#)

A port of the TypeScript engine (`packages/engine`) and the shared data and rules (`packages/shared`) to a standalone C# library. It has no reference to UnityEngine. Unity loads it as a plain assembly. The port gives the same results as the TypeScript engine, bit for bit, for the same state and commands. The design is in `docs/superpowers/specs/2026-12-02-unity-port-design.md`.

## Layout

- `src/TowerMagnate.Engine`: the library. Target `netstandard2.1`, `LangVersion` 9, one dependency (Newtonsoft.Json 13.0.3). One C# file per TypeScript module, same name in PascalCase.
- `tests/TowerMagnate.Engine.Tests`: xUnit on `net10.0`. Each TypeScript test file has a C# counterpart, and each `it(...)` is a `[Fact]` with the same text.
- `bench/TowerMagnate.Engine.Bench`: the performance benchmark.
- `unity-check/`: a minimal Unity project that replays fixtures inside the Unity editor.
- `fixtures/`: reference data produced by the TypeScript engine: `js-numbers.json`, `det-math.json`, `rng-draws.json`, `catalog.json`, `states/` (saved states) and `traces/`.

## Build and test

| Command | What it does |
|---|---|
| `dotnet build packages/engine-cs` | Builds the library, the tests and the bench. |
| `dotnet test packages/engine-cs --filter "Category!=Slow"` | The fast suite, about 21 s. |
| `dotnet test packages/engine-cs` or `pnpm engine-cs:test` | The full suite, about 2 to 3 min. |

Tests marked `Category=Slow` are mainly the trace replays, the scenario tests and the progression bot, plus some engine tests that step a tower for days.

## Fixtures and traces

The fixtures are generated from the TypeScript engine, never edited by hand.

| Command | Writes |
|---|---|
| `pnpm exec tsx scripts/engine-cs/js-fixtures.ts` | `js-numbers.json`, `det-math.json`, `rng-draws.json` |
| `pnpm exec tsx scripts/engine-cs/state-fixtures.ts` | `states/` and `catalog.json` |
| `pnpm engine-cs:traces` | `traces/` |

The traces are the oracle. For each of 9 scenarios and the progression bot, a trace file holds the starting state, every command queued, and for each day an FNV hash of the canonical JSON of the state plus the events of that day. The C# tests replay the commands and compare every daily hash and every event list. `pnpm engine-cs:traces -- --dump <case> <day>` also writes the canonical state of one day, to find which field differs, and `-- --only <case>` writes one case alone. The `command-tour` case queues every command the other cases never queue and forces a fire, a bomb, a wedding, an infestation and a condo sale; `HistoryIndependenceTests` also replays it one step per call and with a save and load every day.

A TypeScript bug fix that changes rules must be mirrored in C#, and the traces must be regenerated in the same change.

## Bench

`pnpm engine-cs:bench` runs the engine on a generated tower of 15,000 people. Results on a Ryzen 7 5800X:

- A step costs 2.656 ms median. At speed 5 (120 steps per second) that is 31.9% of one core. The spec target is at most 50% of one core of a Ryzen 5 3600.
- Allocation is about 115.7 KB per step.
- A player command costs about 4.6 ms, because it runs on a clone of the state made by the hand-written `StateClone`.
- A daily step (the once-a-day work) spikes to roughly 140-220 ms. Project 3 runs the simulation on its own thread for this reason.

## Unity check

```
powershell -ExecutionPolicy Bypass -File scripts/engine-cs/unity-check.ps1
```

It takes about 45 s. It opens `unity-check/` with Unity 6000.6.3f1 on the Mono scripting backend. It checks det-math and js-numbers, reads every js-numbers text and 20,000 random numbers back to their bits, and replays ten-floor-office, vertical-slice and command-tour, with a gzip save and load after day 3 of ten-floor-office and day 7 of vertical-slice. The editor path comes from the `-Editor` parameter, then the `UNITY_EDITOR` environment variable, then `Z:\Apps\6000.6.3f1\Editor\Unity.exe`, then the newest Unity 6 editor that the `unity` CLI lists. The checks live in `unity-check/Assets/Runtime/` so a player runs the same code as the editor. Every Unity run is batch mode.

## Mono timing

`unity-check.ps1 -Timing` writes the 15,000-person tower after its warm-up day with `dotnet run -c Release --project bench/TowerMagnate.Engine.Bench -- --write-full-tower <path>` (`unity-check/Fixtures/full-15k.tmsave`, not in git) and times it in the editor with `MonoTiming.Run`. `unity-check.ps1 -Player` builds `Check.unity` as a Windows x64 Mono development player into `unity-check/Build/Mono/`, runs the trace checks and the same timing in it, and exits 0 only when every check passed.

The save line uses a clone taken on the stepping thread, five `ToGzip` calls on a worker thread, and the main thread stepping meanwhile (see Threads). The pause is the longest gap between 1 ms ticks of a spinning thread.

Measured on 2026-12-02, AMD Ryzen 7 5800X, Windows 10, Unity 6000.6.3f1, Mono 6.13.0:

| Value | Editor | Development player |
| --- | --- | --- |
| `fromGzip` (median of 5) | 632.5 ms | 711.1 ms |
| `toGzip` (median of 5) | 633.6 ms | 594.6 ms |
| Step median over 600 steps | 2.45 ms | 2.46 ms |
| Step p95 | 4.26 ms | 4.30 ms |
| Step max | 79.75 ms | 7.15 ms |
| Gen 0 collections during 5 saves | 282 | 381 |
| Largest pause during 5 saves | 18.4 ms | 4.9 ms |

The player's median step of 2.46 ms is under the 5.8 ms budget, with 3.3 ms to spare. The 600 steps are the first of the day after the warm-up. The editor's 79.75 ms max and 18.4 ms save pause vary from run to run (an earlier editor run gave 81.27 ms and 16.9 ms), and the player did not show them.

## JavaScript compatibility

The TypeScript engine relies on JavaScript behavior that .NET does not share. The `Js/` folder holds the replacements:

- `JsRecord<T>`: a string-keyed map that iterates in JavaScript property order (integer-like keys ascending first, then the rest in insertion order).
- `JsMath`: `Round` (halves go up, `Math.round(-2.5)` is `-2`), `Sign`, `Min`, `Max`, `Imul`, `ToInt32`, `ToUint32`.
- `JsArray.StableSort`: JavaScript sort is stable and `List<T>.Sort` is not. `SortStrings` sorts by ordinal code unit.
- `JsNumber.ToJsString`: the text of `String(n)`. On CoreCLR it uses the "R" format and checks that the text round-trips, and falls back to the exact path when it does not (this happens next to some powers of two). On Mono, IL2CPP or any unknown runtime it uses an exact shortest-digits path built on `BigInteger`, which costs about 15 us per fractional double.
- `CanonicalJson`: sorted keys and JavaScript number text, the same as `canonicalJson` in `hash.ts`. The state hash is computed over it.
- `ExactJson`: the JSON reader saves are loaded with. It reads each number to the nearest double, ties to even, without the runtime's `double.Parse`, which is one bit off for some texts on Mono and .NET Framework. Every runtime also truncates an integer too big for a long when Newtonsoft reads it, which `ExactJson` rounds.
- `DetMath`: `cos`, `log` and `exp`, bit-identical to `packages/shared/src/det-math.ts`.

Rules for code in the library:

- Never call `Math.Round`, `Math.Pow`, `Math.Sin`, `Math.Cos`, `Math.Exp` or `Math.Log`. Use `JsMath.Round` and `DetMath`.
- Never enumerate a `Dictionary` in simulation code. Use `JsRecord<T>` for any TypeScript `Record<string, T>` that is iterated.
- Compare and sort strings with `StringComparer.Ordinal`. Sort with `JsArray.StableSort`.
- Use `double` for TypeScript `number`. `int` is fine for loop counters and array indexes, and RNG words are `uint`. Use `float` only where the TypeScript code uses `Float32Array`.
- No `DateTime`, `System.Random`, `Stopwatch` (outside the bench), threads or tasks.
- An optional TypeScript field that is missing must stay missing through a load and save, and `null` must stay `null`, or the hashes differ.

## Threads

The engine is not thread-safe for one `TowerState`: one thread at a time may step, clone, hash or load a given state, and the static memos (`Heat`, `Police` and others) are either `[ThreadStatic]` or `ConditionalWeakTable`s keyed by the state's own records, so two states on two threads do not share memo entries.

Serializing a clone is safe on a worker thread while the live state steps. `SerializerThreadTests` runs 20 rounds of this and compares the bytes with a sequential save. The shared statics on the `ToGzip` path were read one by one:

- `Serialization`: `Resolver`, `Settings`, `TextSerializer` and `TreeSerializer` are created once and never changed. Newtonsoft documents `JsonSerializer` and `DefaultContractResolver` as safe for concurrent serialization once created. `JsDoubleConverter` has no fields.
- `JsNumber`: `CachedIntegers` is filled lazily from any thread. Every slot is written with an equal immutable string, so a race computes a string twice at worst.
- `ExactJson`: `ExactPowersOfTen` is read-only, and each `Parse` call has its own `Reader`.
- `CanonicalJson`: no static state.
- `JsRecord` converter: no static state.

The clone itself must be taken on the thread that owns the live state. `ExactJson.Parse` reads at most 64 levels of nesting (`ExactJson.MaxDepth`) and throws `SaveFormatException` for deeper text, so a hostile save cannot overflow the stack.

## Step model

The state is mutated in place by the systems. Each player command runs on a clone (a draft) of the state and is copied back only if it succeeds. No rule depends on the TypeScript copy-on-write identity (`writableUnit`), so the C# step has no counterpart of `step-copy.ts`. A step that adds or removes a unit puts a new units record in the state, so the memos kept by units record start again.

## Known differences from the TypeScript engine

- The Housekeeping distance memo is kept per tower in C#.
- There are no migrations. Saves are gzip JSON with `schemaVersion` 1.
- The tests for malformed command payloads were dropped, because commands are typed in C#.
