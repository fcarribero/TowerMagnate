# Unity port project 5 implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Music, sound effects and their settings in the Unity client as the web client has them, locked tools hidden, the parity checklist closed, and the web client, the TypeScript engine and the old server routes and tables removed.

**Architecture:** Pure audio rules (manifests, playlist, cue rules, trigger mapping) live in `Core/Audio` with EditMode tests. One `AudioDirector` MonoBehaviour in the Ui assembly owns the `AudioSource`s and is fed from `SimHost.EventRaised`, a new `SimHost.CommandResolved` event, the frames and UI clicks. The removal runs last, in commits that each leave the build and the tests green.

**Tech stack:** Unity 6000.6.3f1, UI Toolkit, C# (Core, Ui, Scene, Dev assemblies under `apps/unity/Assets/TowerMagnate`), Node and Fastify server in `apps/server` with Postgres and vitest, pnpm workspace.

**Spec:** `docs/superpowers/specs/2026-12-04-unity-project5-design.md`. Project 4 spec (parity checklist): `docs/superpowers/specs/2026-12-03-unity-ui-design.md`.

## Global constraints

- Commit directly to `develop`. Never add a `Co-Authored-By` trailer. Commit messages, comments and docs in plain, specific English: no "enhance", "leverage", "robust", no em dashes, no closing summaries.
- Before each Unity commit: `git checkout -- 'apps/unity/Assets/TowerMagnate/Ui/Fonts/*.asset'` and delete untracked `apps/unity/Assets/Resources/PerformanceTestRun*`.
- Unity only through the batch scripts: `scripts/unity/test.ps1 -Platform EditMode|PlayMode [-Filter "A|B"] [-NoSync]`, `scripts/unity/shots.ps1`, `scripts/unity/build.ps1 -Development`. One Unity instance per project at a time. Results: `apps/unity/Logs/EditMode-results.xml`, `PlayMode-results.xml`.
- Do not change `packages/engine-cs/src`. Client-side views go in `apps/unity/Assets/TowerMagnate/Core`.
- UI strings come from `apps/unity/Assets/TowerMagnate/Ui/Resources/Strings/es.json`; the keys below already exist there: `ui.windowMusic` "Música", `ui.soundOn` "Sonido: sí", `ui.soundOff` "Sonido: no", `ui.volume` "Efectos", `ui.musicVolume` "Música", `window.music.title` "Música", `window.music.noTracks` "Sin música", `window.music.playing` "Sonando", `window.music.stopped` "Detenido", `window.music.previous` "Pista anterior", `window.music.play` "Reproducir", `window.music.stop` "Detener", `window.music.next` "Pista siguiente", `window.music.volume` "Volumen".
- Component USS takes colors and sizes from tokens (`UiAssetsTests.ComponentUssHasNoLiteralColorsOrSizes`); add tokens to `Ui/Resources/Uss/tokens.uss` for new colors.
- The HUD steady-frame allocation test (`AllocationTests.HudAllocatesNothingInSteadyFrames`) stays green: no managed allocation per frame from audio code while nothing changes.
- After a server commit: `pnpm stack restart server` (and `web` while it still exists).

## Review focus

1. A `settings.json` written before this project (no sound keys) loads as sound on, Efectos 70, Música 40, music playing. Test in Task 3.
2. Audio files missing from `Resources` (sync not run, a clip missing): the client runs silent, logs one warning per missing file, throws nothing. Test in Task 5.
3. A tower replaced (new tower, load, epoch change) while an alarm loops: the alarm stops, and the first frame of the new tower fires no `elevator-ding`. Tests in Tasks 4 and 5.
4. Sound turned off while an alarm loops: the loop keeps running at gain 0 and is heard again when sound comes back; one-shots are skipped while off. Test in Task 4.
5. The Música volume changed in the Menú shows in an open Música window and the other way round, and both save. Test in Task 6.

---

### Task 1: Audio files in Unity

**Files:**
- Modify: `scripts/unity/sync.ps1` (new step after the art copy)
- Modify: `apps/unity/.gitignore`
- Create: `apps/unity/Assets/TowerMagnate/Editor/AudioImport.cs`
- Create: `apps/unity/Assets/TowerMagnate/Core/Audio/MusicManifest.cs`, `SfxManifest.cs`
- Test: `apps/unity/Assets/TowerMagnate/Tests/EditMode/AudioManifestTests.cs`

**Interfaces:**
- Produces: Resources paths `Music/manifest` (TextAsset), `Music/<file name without extension>` (AudioClip), `Sfx/manifest`, `Sfx/<id>` (AudioClip from the `.ogg`).
- Produces: `sealed class MusicTrack { string Id; string Title; string File; double DurationSeconds; }`, `static IReadOnlyList<MusicTrack> MusicManifest.Parse(string json)`; `sealed class SfxEffect { string Id; float Volume; bool Loop; string Trigger; string? StopTrigger; int MinIntervalMs; float? DuckOthers; }`, `static IReadOnlyList<SfxEffect> SfxManifest.Parse(string json)`. Both throw `FormatException` when the list is missing or not an array, and skip bad entries (the rules of `apps/web/src/audio/musicManifest.ts:23-44` and `sfxManifest.ts:44-100`).

- [ ] Step 1: Write `AudioManifestTests`: `ParsesTheRepositoryMusicManifest` (reads `assets/music/manifest.json` from the repository root, found from `Application.dataPath`; 12 tracks, first `track-01` "Planta baja", last `track-12` "Rascacielos"), `ParsesTheRepositorySfxManifest` (12 effects; `bomb-alarm` volume 0.8, loop, trigger `event.bomb`, stop `event.bomb.end`, duck 0.5; `ui-click` volume 0.5; `elevator-ding` minIntervalMs 500), `SkipsBadEntries`, `ThrowsWithoutAList`.
- [ ] Step 2: Run `test.ps1 -Platform EditMode -Filter AudioManifestTests -NoSync`; expect compile failure.
- [ ] Step 3: Implement both parsers with Newtonsoft (already used by `ClientSettings`).
- [ ] Step 4: `sync.ps1`: copy `assets/music/*.mp3` and `manifest.json` to `apps/unity/Assets/TowerMagnate/Audio/Resources/Music/`, `assets/sfx/*.ogg` and `manifest.json` to `.../Audio/Resources/Sfx/`, with `Copy-IfChanged`. Add `Assets/TowerMagnate/Audio/` and `Assets/TowerMagnate/Audio.meta` to `apps/unity/.gitignore`.
- [ ] Step 5: `AudioImport : AssetPostprocessor` with `OnPreprocessAudio`: under `Audio/Resources/Music/` set `loadType = Streaming`, `compressionFormat = Vorbis`, `preloadAudioData = false`; under `Audio/Resources/Sfx/` set `loadType = DecompressOnLoad`. Default sample settings only.
- [ ] Step 6: Run `test.ps1 -Platform EditMode -Filter AudioManifestTests` (without `-NoSync`, so the copy runs); expect pass. Check `apps/unity/Assets/TowerMagnate/Audio/Resources/Music` holds 12 `.mp3` and the manifest.
- [ ] Step 7: Commit "Copy the music and sound effects into the Unity project and read their manifests".

### Task 2: Music playlist

**Files:**
- Create: `apps/unity/Assets/TowerMagnate/Core/Audio/MusicPlaylist.cs`
- Test: `apps/unity/Assets/TowerMagnate/Tests/EditMode/MusicPlaylistTests.cs`

**Interfaces:**
- Produces: `sealed class MusicPlaylist { MusicPlaylist(int count, System.Random random); int Current { get; } int Count { get; } int Next(); int Previous(); }`. `Current` is a track index, -1 when `Count` is 0. Port of `apps/web/src/audio/musicPlaylist.ts`.

- [ ] Step 1: Tests: `ARoundPlaysEveryTrackOnce` (12 tracks, 12 `Next` calls from a fresh playlist give each index once counting the starting `Current`), `ANewRoundNeverStartsWithTheLastTrack` (1000 rounds with seeded randoms), `PreviousOnTheFirstTrackOfARoundStays`, `PreviousGoesBackInsideARound`, `EmptyPlaylistHasNoCurrent`, `OneTrackRepeats`.
- [ ] Step 2: Run, expect failure. Step 3: implement (Fisher-Yates per round; swap the first entry away when it equals the last track of the previous round). Step 4: run, expect pass.
- [ ] Step 5: Commit "Add the music playlist rules of the web client".

### Task 3: Sound settings

**Files:**
- Modify: `apps/unity/Assets/TowerMagnate/Core/Ui/ClientSettings.cs`
- Test: `apps/unity/Assets/TowerMagnate/Tests/EditMode/ClientSettingsTests.cs`

**Interfaces:**
- Produces on `ClientSettings`: `bool SoundMuted` (default false), `int SoundVolume` (default 70, 0 to 100), `int MusicVolume` (default 40, 0 to 100), `bool MusicPlaying` (default true). JSON: `"sound": { "muted": bool, "volume": int }`, `"music": { "volume": int, "playing": bool }`. Values out of range are clamped, non-integers rounded, wrong types fall back to the default (as `soundSettings.ts:16-46`).

- [ ] Step 1: Tests: extend `AssertDefaults` with the four defaults; `OldFileWithoutSoundKeysGivesSoundDefaults` (review focus 1); `SoundValuesRoundTrip`; `SoundVolumesAreClampedAndRounded` (150 → 100, -3 → 0, 41.6 → 42); `BadSoundTypesFallBack`.
- [ ] Step 2: Run `-Filter ClientSettingsTests`, expect failure. Step 3: implement. Step 4: pass.
- [ ] Step 5: Commit "Keep the sound and music settings in settings.json".

### Task 4: Cue rules and trigger mapping

**Files:**
- Create: `apps/unity/Assets/TowerMagnate/Core/Audio/SfxTriggers.cs`, `SfxCues.cs`, `CarDoorWatch.cs`
- Modify: `apps/unity/Assets/TowerMagnate/Core/Host/SimHost.cs` (new event)
- Test: `apps/unity/Assets/TowerMagnate/Tests/EditMode/SfxTriggersTests.cs`, `SfxCuesTests.cs`, `CarDoorWatchTests.cs`

**Interfaces:**
- Produces on `SimHost`: `public event Action<Command, CommandResult>? CommandResolved`, raised on the main thread in `DrainResults` for every command submitted through `Submit`/`SubmitJson`, right before its own `onResult` callback.
- Produces: `static class SfxTriggers` with trigger names as constants (`ElevatorArrive = "elevator.arrive"`, `BuildPlace = "build.place"`, `BuildDemolish = "build.demolish"`, `MoneyIncome = "money.income"`, `NoticeShow = "notice.show"`, `EventBomb = "event.bomb"`, `EventBombEnd = "event.bomb.end"`, `EventFire = "event.fire"`, `EventFireEnd = "event.fire.end"`, `EventWedding = "event.wedding"`, `UiClick = "ui.click"`); `static string? ForCommand(Command command, CommandResult result)`; `static void ForEvent(EngineEvent e, List<string> into)`. The mapping is the spec's effect table and `apps/web/src/audio/sfxTriggers.ts:36-138`.
- Produces: `sealed class SfxCues { SfxCues(IReadOnlyList<SfxEffect> effects); void Add(string trigger); void Flush(double nowMs, SfxSink sink); void ClearLoops(SfxSink sink); }` where `interface SfxSink { void PlayOnce(SfxEffect e); void StartLoop(SfxEffect e); void StopLoop(SfxEffect e); }`. `Add` collects one batch; `Flush` dedupes the batch (each trigger once), drops `notice.show` when a bomb or fire start is in the batch, applies `MinIntervalMs` to one-shots on `nowMs`, starts a loop only if not already running, stops on its stop trigger. `ClearLoops` stops every running loop (tower replaced).
- Produces: `static class SfxGain { static float Master(bool muted, int volume); static float Duck(IEnumerable<float> activeDuckLevels); }` (master = muted ? 0 : volume/100; duck = lowest active level, 1 when none).
- Produces: `sealed class CarDoorWatch { bool Opened(RenderFrame frame); }` true when any car key whose doors were closed in the previous frame of the same `TowerEpoch` has `CarRecord.OpenAtTo` or `OpenAtFrom` set now; false on the first frame and on the first frame after an epoch change. No allocation per call after the first (reuse a key set sized by `CarCount`).

- [ ] Step 1: Tests. `SfxTriggersTests`: one case per row of the spec's effect table (a `BuildUnitCommand` accepted gives `build.place`, rejected gives null; `RemoveCar` gives `build.demolish`; `UnitMoneyEvent` amount 5 gives `money.income`, amount -5 nothing; `NewsEvent` key `news.bombThreat` gives `event.bomb` and not `notice.show`; `news.bombFound` gives `event.bomb.end`; `news.fireHelicopter` gives `event.fire.end`; `DecisionOpenedEvent` kind bomb gives `event.bomb`; `DecisionClosedEvent` bomb gives `event.bomb.end`; `WeddingCompletedEvent` gives `event.wedding`; any other `NewsEvent` gives `notice.show`). `SfxCuesTests`: `EachTriggerSoundsOncePerBatch`, `AlarmReplacesTheNoticeInItsBatch`, `MinIntervalHoldsOneShots` (two batches 400 ms apart, `elevator-ding` 500 ms, second skipped; at 600 ms plays), `LoopsStartOnceAndStopOnTheirEndTrigger`, `ClearLoopsStopsEveryLoop` (review focus 3). `SfxGainTests` inside `SfxCuesTests`: master 0 when muted, 0.7 at 70; duck lowest wins, 1 with none. `CarDoorWatchTests`: `FirstFrameNeverDings`, `ClosedToOpenDings`, `OpenStaysOpenDoesNotDing`, `NewEpochDoesNotDing` (review focus 3).
- [ ] Step 2: Run the three filters, expect failure. Step 3: implement, and `CommandResolved` in `SimHost`. Step 4: run plus `SimHost` tests (`-Filter "Sfx|CarDoor|SimHost"`), expect pass.
- [ ] Step 5: Commit "Map engine events and command results to sound cues".

### Task 5: Audio director

**Files:**
- Create: `apps/unity/Assets/TowerMagnate/Ui/Audio/AudioDirector.cs`, `MusicPlayer.cs`
- Modify: `apps/unity/Assets/TowerMagnate/Ui/UiRoot.cs` (create the director, wire settings, events, frames, clicks)
- Modify: `apps/unity/Assets/TowerMagnate/Scene/TowerBootstrap.cs` (add one `AudioListener` on the tower camera's GameObject if there is none)
- Test: `apps/unity/Assets/TowerMagnate/Tests/PlayMode/AudioPlayTests.cs`

**Interfaces:**
- Consumes: Tasks 1 to 4.
- Produces: `sealed class MusicPlayer : MonoBehaviour { IReadOnlyList<MusicTrack> Tracks; int Current; bool Playing; void Play(); void Stop(); void Next(); void Previous(); void SetVolume(float gain); bool SpectrumInto(float[] bins256); event Action? Changed; }`. Stop pauses and rewinds (`time = 0`). A clip that ends calls `Next` (check `!source.isPlaying && Playing` in `Update` with the clip loaded, no coroutine). `SpectrumInto` returns false when not playing; otherwise `GetSpectrumData(bins, 0, FFTWindow.BlackmanHarris)`.
- Produces: `sealed class AudioDirector : MonoBehaviour { MusicPlayer Music; void Configure(ClientSettings settings); void ApplySettings(ClientSettings settings); void Trigger(string trigger); internal int PlayedCount(string id); internal bool LoopRunning(string id); internal float GainOf(string id); }` with 8 pooled one-shot `AudioSource`s (oldest stolen) and one source per loop. Ducking ramps: 100 ms down, 300 ms up, linear, applied in `Update` to every non-ducking effect source; music not ducked. The test hooks count plays per effect id.
- Wiring in `UiRoot`: create the director on the bootstrap GameObject when the UI attaches, so it plays on the start screens; music starts in `Configure` when `Settings.MusicPlaying` is true. `SimHost.EventRaised` → `SfxTriggers.ForEvent` → `cues.Add`; `SimHost.CommandResolved` → `SfxTriggers.ForCommand`; `FrameUpdate` → `CarDoorWatch.Opened` → `elevator.arrive`; epoch change (`UiEpoch`) → `cues.ClearLoops`, and a loaded tower with no bomb decision open stops `bomb-alarm` (same for fire); one `Flush` per frame in `LateUpdate` with `Time.realtimeSinceStartupAsDouble * 1000`. UI click: `RegisterCallback<ClickEvent>` on `Document.rootVisualElement` in the trickle-down phase; play `ui.click` when the target or an ancestor up to the root is a `Button` or has a `Clickable` manipulator row (`tm-menu__row`, `tm-topbar__window`, `tm-buildbar__tile`), and not when it is inside `tm-buildbar__tab` or is `tm-window-close`.
- Missing clips (review focus 2): `Resources.Load` returning null logs one warning per path and the effect or track is skipped; an empty music manifest gives `Tracks.Count == 0` and the window shows "Sin música".

- [ ] Step 1: Tests in `AudioPlayTests` (load the Tower scene with `StartSource = DevTowers.Load("every-unit")` and a temp `UiRoot.SettingsDirectoryOverride`, as `SettingsPlayTests`): `MusicStartsWhenSavedAsPlaying`, `StoppedMusicStaysStoppedAfterRestart` (save `MusicPlaying=false`, reload the scene), `ButtonClickPlaysUiClick`, `TabClickIsSilent`, `ScriptedBombStartsAndStopsTheAlarmAndDucks` (submit the dev console `cmd` that opens a bomb threat or call the existing event dialog test helper from `EventDialogsPlayTests`; assert `LoopRunning("bomb-alarm")`, then a `ui.click` played while it runs has `GainOf("ui-click")` near 0.5 × 0.5 × 0.7; answer pay, assert the loop stops), `MutedLoopKeepsRunningAtZeroGain` (review focus 4), `ReplacingTheTowerStopsTheAlarm` (review focus 3), `MissingClipLogsOnceAndPlaysNothing` (a manifest entry pointing at a file that is not there, through an internal test constructor on the director).
- [ ] Step 2: Run `test.ps1 -Platform PlayMode -Filter AudioPlayTests`, expect failure. Step 3: implement. Step 4: pass; then `-Filter "AllocationTests|AudioPlayTests|BootTests"`, expect pass.
- [ ] Step 5: Commit "Play the music and the sound effects in the Unity client".

### Task 6: Menú sound rows and the Música window

**Files:**
- Modify: `apps/unity/Assets/TowerMagnate/Ui/UiRoot.cs` (`BuildMenuRows`, window registration), `Ui/Presenters/MenuPresenter.cs` (a slider row helper), `Ui/Presenters/TopBarPresenter.cs` (`WindowKinds` last entry `WindowKind.Music`), `Core/Ui/WindowKind.cs` (add `Music`)
- Create: `apps/unity/Assets/TowerMagnate/Ui/Presenters/Windows/MusicWindowPresenter.cs`, `Ui/Elements/SpectrumBars.cs`, `Ui/Resources/Uss/music.uss` (and its entry where window USS files are loaded)
- Modify: `apps/unity/Assets/TowerMagnate/Dev/shots.json` (shots `p5-music`, `p5-menu-sound`)
- Test: `apps/unity/Assets/TowerMagnate/Tests/PlayMode/MusicWindowPlayTests.cs`, `Tests/EditMode/SpectrumBarsTests.cs`

**Interfaces:**
- Consumes: `AudioDirector`, `MusicPlayer`, `ClientSettings` sound fields.
- Produces: `static Slider MenuPresenter.SliderRow(string name, string label, int value, Action<int> changed)` (class `tm-slider`, 0 to 100, step 1); Menú element names `tm-menu-sound` (toggle row), `tm-menu-effects`, `tm-menu-music`; these three are the first rows of the Menú, as `GameMenu.tsx:81`. Both sliders are disabled while sound is off.
- Produces: `static void SpectrumBars.Levels(float[] bins256, float[] smoothed256, float[] levels24)` porting `MusicWindow.tsx:101-117` (log bins, treble tilt) with smoothing 0.7 on magnitudes and the dB range -95 to -20 mapped to 0..1; and `SpectrumBars : VisualElement` drawing 24 bars 4 px wide, 1 px gap, 32 px high with `generateVisualContent`, colors from tokens `--music-low` #2fbf4a, `--music-mid` #d8e83a, `--music-high` #ff4b2b, `--music-peak` #c8ffd2. It repaints only while music plays.
- Produces: `MusicWindowPresenter : WindowPresenter` (width 300, top right corner like the web's `topRight`): title "Música"; green display with the track title (or "Sin música") scrolling while playing, and the status "Sonando"/"Detenido"; buttons "Pista anterior", "Reproducir", "Detener", "Pista siguiente" with the web's pressed states and disabled with no tracks; a "Volumen" slider bound to `Settings.MusicVolume` (not disabled when sound is off). Driver token `music` opens it; the top bar Música button and its Menú row are enabled and toggle it.

- [ ] Step 1: Tests: `SpectrumBarsTests` (`SilenceGivesZeroBars`, `FullScaleGivesFullBars`, `SmoothingKeepsSeventyPercent`); `MusicWindowPlayTests`: `TopBarButtonTogglesTheWindow`, `ButtonsDriveThePlayer` (next changes `Current`, stop sets `Playing` false and the status "Detenido", play "Sonando"), `VolumeSyncsBetweenMenuAndWindow` (review focus 5: set the Menú slider to 25, the window slider reads 25, the saved file has music volume 25; and back), `SoundOffDisablesMenuSlidersOnly`, `SoundRowsAreFirstInTheMenu`.
- [ ] Step 2: Run, expect failure. Step 3: implement. Step 4: run the two filters plus `SettingsPlayTests|UiLayoutTests|AllocationTests`, expect pass.
- [ ] Step 5: Shots: add `p5-music` (tower `every-unit`, ui `open: ["music"]`, 1920 x 1080) and `p5-menu-sound` (ui `open: ["menu"]`). Run `scripts/unity/shots.ps1 -Only p5-music,p5-menu-sound` (or the script's filter flag) and look at both images: layout as the spec describes, text readable.
- [ ] Step 6: Commit "Add the Música window and the sound rows of the Menú".

### Task 7: Hide locked tools

**Files:**
- Modify: `apps/unity/Assets/TowerMagnate/Core/Ui/ToolbarModel.cs`, `Ui/Presenters/BuildBarPresenter.cs`, `Ui/Resources/Uss/buildbar.uss` (drop unused lock rules), `Dev/shots.json` (`u4-buildbar-locked`)
- Test: `Tests/EditMode/ToolbarModelTests.cs`, `Tests/PlayMode/UiLayoutTests.cs:360`

**Interfaces:**
- Produces: `static IReadOnlyList<ToolInfo> ToolbarModel.Unlocked(Category category, int stars)` and `static IReadOnlyList<Category> ToolbarModel.VisibleCategories(int stars)` (categories with at least one unlocked tool). As web commit 6a1e2363: locked tools are not drawn, a category with none unlocked has no tab, the open tab falls back to the first visible category when its category disappears. The lobby height choice keeps its own lock rule unless the web hides it too (check `Toolbar.tsx`).

- [ ] Step 1: Tests: `ToolbarModelTests.UnlockedLeavesOutLockedTools`, `VisibleCategoriesDropEmptyOnes` (0 stars), `AllCategoriesVisibleAtSixStars`; replace `UiLayoutTests.FreshBuildBarDrawsLockedToolsLockedAndIgnoresThem` with `FreshBuildBarShowsOnlyUnlockedTools` (no tile with the locked class, every tile's `UnlockStars` ≤ stars) and `GainingAStarAddsItsTools`.
- [ ] Step 2: Run, expect failure. Step 3: implement; remove the lock stripe and star tag code that nothing uses any more, and their USS. Step 4: run `ToolbarModelTests|UiLayoutTests|BuildInputTests|ToolInputPlayTests`, expect pass.
- [ ] Step 5: Rename the shot to `u4-buildbar-unlocked` (same setup) and run it; look at it.
- [ ] Step 6: Commit "Hide the build tools the player has not unlocked, as the web client does".

### Task 8: Parity check

**Files:**
- Create: `docs/superpowers/specs/2026-12-04-unity-parity-report.md`
- Modify: whatever small fixes the check finds (one or two files each)

- [ ] Step 1: Run the full suites: `test.ps1 -Platform EditMode`, `test.ps1 -Platform PlayMode`, and every shot in `Dev/shots.json` (`scripts/unity/shots.ps1`). Record counts.
- [ ] Step 2: For each row of the project 4 parity checklist (`2026-12-03-unity-ui-design.md`, "Parity checklist") and the three project 5 rows: read the web source the row names under `apps/web/src`, look at the Unity shot or test named, and compare texts, rules and layout. Write one line per row in the report: row, result (same / fixed / open), and for open rows what differs.
- [ ] Step 3: Fix each difference that takes one or two files, with a test where the row names one, one commit per fix ("Match the web client: <what>"). Larger differences stay open in the report for the user.
- [ ] Step 4: Commit the report "Record the Unity and web parity check".

### Task 9: Freeze the C# fixtures

**Files:**
- Delete: `scripts/engine-cs/traces.ts`, `state-fixtures.ts`, `js-fixtures.ts`, `client-fixtures.ts`, `scripts/unity/strings.ts`
- Modify: root `package.json` (drop `engine-cs:traces`), C# test files whose comments tell the reader to rerun a deleted script (`packages/engine-cs/tests/TowerMagnate.Engine.Tests/Engine/StepTests.cs:319-331` and any other hit of `grep -rn "traces.ts\|state-fixtures\|client-fixtures\|js-fixtures" packages/engine-cs apps/unity/Assets`), `packages/engine-cs/fixtures/` README or header if one names the generators

- [ ] Step 1: Check every file under `packages/engine-cs/fixtures/` is tracked (`git ls-files packages/engine-cs/fixtures | wc -l` equals the file count on disk, except `traces/dumps/`).
- [ ] Step 2: Delete the generators; change the comments to say the fixtures were written by the TypeScript engine, which project 5 removed, and are frozen.
- [ ] Step 3: Run `dotnet test packages/engine-cs` (expect all pass, 7 skipped as before) and `test.ps1 -Platform EditMode -NoSync`.
- [ ] Step 4: Commit "Freeze the engine fixtures the TypeScript engine wrote".

### Task 10: Server without the engine and the old routes

**Files:**
- Create: `apps/server/src/auth/credentials.ts` (zod `credentialsSchema`, `AuthUser`, `AuthErrorBody`, `Credentials`, copied from `packages/shared/src/protocol`)
- Modify: `apps/server/src/auth/routes.ts`, `session-user.ts`, `sessions.ts`, `users.ts`, `app.ts`, `config.ts`, `main.ts`, `index.ts`, `package.json` (add `zod` at the version `packages/shared` uses, remove `@tower-magnate/engine` and `@tower-magnate/shared`), `towers-v2/routes.test.ts`, `auth/routes.test.ts`, `security/security.test.ts`, `testing/*`
- Delete: `apps/server/src/towers/`, `snapshots.ts`, `snapshots.test.ts`, `webStatics.ts`, `webStatics.test.ts`, `testing/towers.ts`, `bench/save-snapshot.ts`, and `testing/tower-rows.ts` once nothing imports it
- Test: `apps/server/src/legacy-routes.test.ts`

- [ ] Step 1: Write `legacy-routes.test.ts`: `GET /api/account`, `POST /api/tower`, `POST /api/tower/play`, `PUT /api/tower/state`, `POST /api/tower/reset` each answer 404 for a logged-in user. Run `npx vitest run` in `apps/server`; expect these to fail.
- [ ] Step 2: Move the auth types, remove the old routes and the web statics, rewrite the v2 tests that used `createPlayer` from `tower-rows.ts` or called old routes (create users through `/api/auth/register` or the users repository instead). The origin-check test uses a v2 write route.
- [ ] Step 3: `grep -rn "@tower-magnate" apps/server` returns nothing. Run `npx vitest run` and `npx tsc --noEmit -p apps/server`; expect pass.
- [ ] Step 4: Commit "Serve only the Unity routes and drop the server's engine dependency"; then `pnpm stack restart server`, register a user and run `test.ps1 -Platform PlayMode -Filter LoginRoundTripTests -NoSync` against it if that test talks to the local server, else log in with the Dev player.

### Task 11: Drop the web tower tables

**Files:**
- Create: `apps/server/migrations/0007_drop_web_towers.sql`
- Modify: `apps/server/src/migrations.test.ts`

- [ ] Step 1: Back up: find the Postgres service in `docker-compose.yml` and run `docker compose exec -T <service> pg_dump -U <user> -d <db> -t towers -t tower_snapshots > %USERPROFILE%/tower-magnate-web-towers-2026-12-04.sql` (outside the repository). Check the file is not empty.
- [ ] Step 2: Update `migrations.test.ts` for the new file and the missing tables; run, expect failure. Write the migration: `drop table tower_snapshots; drop table towers;`. Run `npx vitest run` in `apps/server`; expect pass.
- [ ] Step 3: Commit "Drop the web client's tower tables"; run the migration on the local stack (`pnpm migrate` or restart with migrate on start) and check `\dt` no longer lists them.

### Task 12: Delete the web client and the TypeScript packages

**Files:**
- Delete: `apps/web`, `packages/engine`, `packages/host`, `packages/shared`, `e2e/`, `playwright.config.*`, `tests/engine-purity.test.ts`, `tests/engine-news-emitter.test.ts`, the engine scripts in `scripts/` (`balance-progression.ts`, `bench-*.ts`, `count-full-queue.ts`, `perf-stress.ts`)
- Modify: root `package.json` (scripts `dev`, `build`, `bench:*`, `e2e`, `ui:sweep`, `perf:*`; dev dependencies), `tsconfig.json`, `vitest.config.ts`, `eslint.config.js`, `.gitignore` (web entries), `.github/workflows/ci.yml` and `perf-acceptance.yml` (remove web, engine, bench and e2e steps; keep lint, typecheck, server tests with Postgres, `dotnet test packages/engine-cs`, art build; delete `perf-acceptance.yml` if nothing is left in it), `docker-compose.yml` (drop the `web` service and the engine, shared, host and web volumes), `docker/prod/Dockerfile` (server only, no `WEB_DIR`), `scripts/stack.ts` (no web service), `pnpm-lock.yaml` (`pnpm install`)

- [ ] Step 1: Delete and rewire. `grep -rn "@tower-magnate/\(engine\|shared\|host\)\|apps/web" --exclude-dir=node_modules --exclude-dir=docs .` returns nothing outside `docs/`.
- [ ] Step 2: `pnpm install`, `pnpm lint`, `pnpm typecheck`, `pnpm test` (whatever remains), `dotnet test packages/engine-cs`; expect pass. `docker compose config` parses.
- [ ] Step 3: `pnpm stack restart server` (or the stack's equivalent now that web is gone) and `/api/health` answers.
- [ ] Step 4: Commit "Remove the web client and the TypeScript engine".

### Task 13: Art tooling without web outputs

**Files:**
- Modify: `tools/art/scripts/build.mjs`, delete `tools/art/src/manifest.mjs` and `stressPalette.mjs` writers if nothing else needs them (check `apps/unity` for a stress palette port first)

- [ ] Step 1: Drop the two writes into `apps/web/src/render/`. Run `pnpm art:build` and `test.ps1 -Platform EditMode` (sync copies the atlases); expect pass and unchanged atlases (`git status` clean for tracked files).
- [ ] Step 2: Commit "Build the art for the Unity client only".

### Task 14: Docs and final check

**Files:**
- Modify: `README.md`, `docs/ARCHITECTURE.md`; memory note in the plan workspace ledger only
- Modify: `docs/superpowers/specs/2026-12-03-unity-ui-design.md` parity rows for project 5 (mark done, point at project 5 tests and shots)

- [ ] Step 1: README and ARCHITECTURE describe the Unity client, the C# engine, the server with its v2 and auth routes, the batch scripts, and how to run the stack. Remove mentions of the web client and the TypeScript engine there (historical specs and plans stay).
- [ ] Step 2: Final run: `dotnet test packages/engine-cs`, server tests, `test.ps1 -Platform EditMode`, `test.ps1 -Platform PlayMode`, `scripts/unity/build.ps1 -Development`, launch the Dev player, log in with a fresh user against the restarted server, place a unit, hear nothing break (the log has no audio errors), save, restart, load.
- [ ] Step 3: Commit "Describe the repository as the Unity client, the C# engine and the server".
