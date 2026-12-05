# Unity port, project 4: in-game UI

Date: 3 December 2026. Project 4 of `2026-12-02-unity-port-design.md`, which is the binding frame: Windows PC only, all simulation in the client, the server stores saves only. It builds on project 3 (`2026-12-02-unity-client-design.md`: the host, `SimHost`, render frames, the camera, the dev console, `StartFlow` and `SaveCoordinator`) and talks to the server of project 2 (`2026-12-02-unity-server-design.md`). Audio and the final parity sign-off are project 5.

## Intent

A player who opens the Unity client logs in, plays and manages a tower with the same screens and tools the web client has today, laid out as the "Obra" reference: a row of blocks along the top, a build bar along the bottom with fixed tools, category tabs, tool tiles, a detail box and zoom buttons, and an LED news line on the bottom edge. Until now the Unity client is driven through a developer console; after this project nobody needs the console to play.

Why now and why this way: project 3 left the game playable only for someone who types `cmd {"type":"buildUnit",...}`. The web client is frozen and project 5 deletes it, so every screen it has must exist in Unity before then, and the user has already picked the look (concept C, "Obra") and the layout (the reference's, version 3 of `docs/design/ui.md`).

## Goals

- Every UI element the web client shows a player exists in the Unity client, with the same texts, the same rules and the Obra look. The parity checklist at the end maps each one to its Unity screen.
- Login, registration, logout, the start states (connecting, loading, offline, stale, failed, cannot play) and the session-lost path are screens, not console messages. The login carryover items N2 to N6 of project 3 are closed.
- The UI reads the simulation only through render frames, engine events and host queries, and changes it only through `SimHost.Submit` and the host's player calls. No engine call on the main thread.
- The heads-up display (top bar, build bar, news line, level ruler) allocates no managed memory in a steady frame.
- The UI is laid out correctly from 1280 x 720 to 3840 x 2160, with text and borders sharp at each size.
- An agent can check the UI without the Unity editor GUI: tests in batch mode, and screenshots that include the UI through the existing shots tooling.

## Non-goals

- Audio, music, the Música window and the sound and volume entries of the Menú. Project 5 adds them; this project leaves their slots (see the parity checklist).
- Changes to game rules, balance or the engine, apart from what the UI needs to read (inspection views, overlay values), which go in the client's view builders, not in `packages/engine-cs`.
- New art. The UI uses the existing atlases for people and vehicles, vector line icons ported from the web client, and fonts.
- Other platforms, gamepad input, touch input, and a second language (see "Strings and language").
- Account management beyond what the web client has: no password change, no password reset, no account deletion.

## Anti-goals

- Engine calls or reads of the live `TowerState` from the main thread, for any UI reason.
- A UI that allocates every frame while nothing on screen changes.
- Scene YAML, prefabs or `.asset` files that only the editor GUI can make or change. Everything the UI needs is a text file (UXML, USS, TSS, JSON, C#) or is made by an editor script in batch mode.
- Game rules written in the UI. The placement check mirrors the engine and is tested against it; anything that decides an outcome stays in the engine.
- English text on a player screen while the rest is Spanish, or the reverse.

## Decisions already made

These were settled by the user and are recorded here as given.

- Unity 6000.6.3f1, URP, Windows PC only, Mono scripting backend for now.
- The simulation runs in the client.
- Visual direction: concept C, "Obra", of `docs/design/ui-obra-reference.html`, style and layout. The camera and the tower view keep behaving as in project 3.
- UI text follows the web client's language unless the web client has localization. The brief assumed that language is English; it is Spanish (see "Strings and language" and the first question for the user).
- Recommended, confirmed below as the author's call: UI Toolkit (UXML and USS) over uGUI.
- Standing user rules that apply here: no people drawn into prop or unit art; commit straight to `develop`; never open `apps/unity` in the Unity editor GUI.

## Constraints

- Threads, from project 3. The main thread draws and handles input; one simulation thread owns the `TowerState` and is the only caller of the engine; a save worker serializes clones and talks HTTP. The main thread never waits on the simulation thread.
- Main thread budget, from project 3: under 4 ms a frame on the dev PC (Ryzen 7 5800X, RTX 3060 Ti) in a steady frame, measured at 1.53 ms p99 before any UI. The UI's share is set under "Performance budget".
- Allocation gate, from project 3: no main-thread frame over the allocation baseline in a 5 minute run of the 15k tower at speed 5 (`scripts/unity/perf.ps1`). The gate must keep passing with the UI attached.
- Assemblies, from project 3: `TowerMagnate.Client.Core` has `noEngineReferences: true` (no `UnityEngine`), so its tests are plain C#. `TowerMagnate.Client.Scene` holds MonoBehaviours. `TowerMagnate.Client.Dev` is compiled only in the editor and development builds. `TowerBootstrap` never names a Dev type.
- The scene `Tower.unity` has one bootstrap object; everything else is created from code.
- Agent workflow: tests and screenshots run in batch mode through `scripts/unity/test.ps1` and `scripts/unity/shots.ps1`. Nothing may require opening the editor.
- Server: the auth routes return a 43-character token with `x-session-mode: token`; errors carry a stable `code` next to Spanish `error` text; sessions do not expire; login and register are limited to 10 attempts per IP per minute.
- Input: the Input System package 1.20.0 is the active input handler. The camera already owns middle drag, the wheel, Shift and Ctrl with the wheel, arrows, WASD and +/- (`CameraInput`). Left and right click were left for this project.

## Starting point

### The web client today

The web client (`apps/web/src/ui`, about 14,400 lines without tests) is the feature reference. `docs/design/ui.md` version 3.0 describes it, but the code has moved past that document in several places, and where the two disagree the code is what players use, so the code wins. The known differences:

| Topic | `ui.md` says | The web code does |
| --- | --- | --- |
| Third fixed tool | Cabina (`car`), key C | Manito (`hand`), key H, which grabs a shaft end and drags it to resize the shaft. Cars are added in the elevator window. |
| Overlay keys | 1 to 4 | Shift+1 to Shift+6; the plain keys 1 to 5 pick the game speed. |
| Overlays | 4 | 6: Normal, Evaluación, Precios, Hotel, Ruido, Suciedad. |
| Window buttons | Mapa, Finanzas, Seguidos, Avisos | Mapa, Objetivos, Seguidos, Avisos, Música; Finanzas opens from the money block. |
| UI scale | a formula from the viewport | fixed at 1.5 CSS pixels per UI pixel. |
| Borders and shadows | 1, 2, 3 and 1, 3, 5 | 2, 2, 3 and 2, 3, 5, plus 8 for dialogs (`tokens.css`). |
| Unit window width | 200 | 280. |
| Speed | not described | Pause and x1, x2, x5, x10, x20 buttons under the date block, keys Space and 1 to 5, remembered between sessions. |
| Skip ahead | not described | "Avanzar hasta..." button next to the speed buttons: tomorrow 07:00, next Monday, next event. Runs at x20, ends on an event. |
| Auto pause | not described | Menú section "Pausa automática" with three checkboxes (bomb, fire, VIP), all on by default, pausing when one happens above x1. |
| Other windows | not described | Objetivos (contracts, requests, visits, awards), Pronóstico (weather), Música, the developer "Debug" entry with infinite money. |
| Finance | table only | Table plus a bank loan section (take and repay). |
| Unit window | ui.md 6.2 | Also: listed toggle, site priority for construction sites, venue open and hours, upgrades, condo buyback, people row with portraits, customers-per-hour chart, a fixed panel next to the unit. |
| Level ruler | left edge | Left and right edges. |

The full inventory is in the parity checklist at the end of this document.

### The Unity client today

From `apps/unity/Assets/TowerMagnate`:

- `TowerBootstrap` (Scene) makes the camera and renderers, runs `StartFlow` on start (`PlayAsync`), keeps the save session and the live `SaveCoordinator`, takes render frames in `Update` and raises `FrameTaken`, raises `LoginNeeded`, and shows one English message through `StatusLabel` (IMGUI): "Loading tower...", "A login is needed.", the stale, offline and conflict texts. It exposes `Host`, `Frame`, `Api`, `SessionApi`, `Sessions`, `UserId`, `Starting`, `Blocked`, `EndSession()` and `PlayAsync()`.
- `SimHost` (Core) has `Submit(Command, Action<CommandResult>)`, `SubmitJson`, `Ask<T>(SimQuery<T>, ...)`, `Dev(DevRequest)`, `SetSpeed`, `Freeze`, `SaveNow`, `StopSaving`, `PauseSaves`, `ResumeSaves`, `CancelReconnect`, `Start`, `Replace`, `TryTakeFrame`, `DrainResults`, `Shutdown`, and the event `EventRaised(EngineEvent, int epoch)` raised on the main thread. Queries today: population and money, the state hash and the command log.
- `RenderFrame` (Core) carries step, hour, weather, `StarsPending`, money, population, speed, `HostPhase` (Empty, Loading, Running, Stale, Failed), `SaveStatus` (LocalOnly, Idle, Saving, Saved, Failing, Offline, Stopped, LoggedOut), the immutable `LayoutSnapshot` (structure rows, main and sky lobby heights, units, sites, transports, shafts, the checker flag), chunks, the heat map, people, cars, effects and timing.
- `StartFlow` (Core) returns `StartOutcome.Online`, `Offline`, `NeedsLogin` or `CannotPlay(reason)` with English reasons. `SessionStore` keeps `persistentDataPath/session.json` with token, user id and username. `TowerApi` wraps login, register, me, logout, play, get save, put save and reset.
- The Dev assembly: `DevKeys` (keys 1 to 5 speed, Space pause, F1 to F8 dev towers, the key left of 1 (backquote, º on Spanish keyboards) opens and closes the console; the debug overlay shows only while the console is open), `DevConsole` and `ConsoleRunner` (IMGUI console with `login`, `logout`, `play`, `cmd` and the rest), `DebugOverlay`, the shots and perf runners. The console's login, logout and play logic lives in `ConsoleRunner`.
- Overlays: the heat overlay (noise, dirt) and the unit checker exist only as `DevRequest.HeatOverlay` and `DevRequest.UnitChecker`.
- `TowerCamera.BottomInsetPixels` exists for this project's bottom bar. `CameraInput.KeysBlocked` is a hook the console uses to stop camera keys while it has focus.
- The manifest has `com.unity.modules.uielements` and `com.unity.modules.vectorgraphics`. No UI Toolkit assets exist yet.

## Approaches considered

### UI framework

- A. UI Toolkit, runtime panels with UXML for structure and USS for style. USS is close to the CSS of `tokens.css` and the reference (flex layout, borders, colors, `letter-spacing`, `text-shadow`, `text-overflow`, transitions on `translate`), and the files are text an agent can edit. It is the runtime UI Unity develops now. One panel draws all elements in few batches, with retained layout, so a frame where nothing changed costs little. Gaps against CSS: no `box-shadow`, no `text-transform`, no `line-height`, no gradients. Each has a workaround below (shadow elements, uppercase strings from the table, fixed element heights, Painter2D stripes).
- B. uGUI with TextMeshPro. Mature, and has a component per need, but every element is a GameObject with a `RectTransform`, layouts are prefabs or scene YAML that agents cannot edit well without the editor, and the CSS of the reference has to be translated by hand into component settings. Layout groups rebuild in ways that allocate.
- C. IMGUI or a custom immediate-mode layer drawn with meshes. IMGUI is what the dev console uses; it allocates every frame, has no styling model close to CSS, and text input and focus are weak. A custom mesh UI would be the most control and the most work, with no text layout to start from.

Picked: A, UI Toolkit. It is the recommendation in the brief, and nothing found while reading the code overturns it: the reference is CSS, the project's rule is text files over editor assets, and the zero-allocation HUD is reachable with the patterns under "Reading frames without allocating".

### How windows get their data

- A. A watch list. The main thread tells the host which targets have a window open (units, people, shafts, a lobby). The simulation thread refreshes their views about once a real second into preallocated objects inside the render frames, as the web host's `inspections.ts` pushes `inspect` messages for watched targets. Windows read their view from the newest frame.
- B. Queries. Each open window calls `SimHost.Ask` once a second and gets a fresh result object.

Picked: A for anything refreshed while a window stays open; B for one-off lookups (the tower's stored notices when a tower loads, see "On a new tower"). A reuses its objects, so an open window costs no allocation per refresh, its data arrives with the frame it belongs to, and the simulation does the work once per second for all windows together. B allocates a closure and a result per call, which is fine for a click but not for four windows refreshed every second for an hour.

### Placement check (green or red ghost)

- A. Port the web's `placementCheck.ts` (797 lines) to `Client.Core`, reading the `LayoutSnapshot` and the UI state of the frame, with the web's parity test ported: a sweep of tools, columns and levels over engine-built towers that fails on any difference from the engine's answer.
- B. Ask the engine on the simulation thread for each hovered cell. The engine has no dry-run entry; a player command runs on a clone that costs 30 ms in the Mono player, so the ghost would lag the pointer by frames.
- C. Add a validate-only entry to every engine command handler. Correct by construction, but it splits each handler into check and apply, touches the engine, regenerates traces, and the ghost would still wait for the simulation thread.

Picked: A. It answers in the same frame as the pointer moves, it is the design the web proved, and the parity test catches drift.

## Design

### Assemblies and files

A new assembly `TowerMagnate.Client.Ui` (`Assets/TowerMagnate/Ui/`), referencing `Client.Core`, `Client.Scene`, `TowerMagnate.Engine` (for command and event types only, never called), Unity's UI Toolkit and the Input System. It attaches itself to `TowerBootstrap` through a new static hook, `TowerBootstrap.UiHook`, set by a `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]` method in the Ui assembly, the same way the Dev assembly attaches through `StartupHook`. `TowerBootstrap` keeps not naming types of the assemblies that reference it.

UI logic that does not need Unity goes in `Client.Core` under `Core/Ui/` (namespace `TowerMagnate.Client.Core.Ui`), so EditMode tests run it as plain C#: the string table, number and date formats, the UI scale math, the toolbar model, the placement check, the build and demolish plans, the window stack rules, the notice queue, the elevator draft, the finance table, the stars and goals models, skip ahead and auto pause, the account flow, and the inspection view builders.

Files:

```
Assets/TowerMagnate/Ui/
  TowerMagnate.Client.Ui.asmdef
  UiRoot.cs                      UIDocument host, PanelSettings, scale, the frame loop
  Presenters/                    one class per screen region and window
  Elements/                      custom VisualElements: ObraIcon, Shadowed, StripeFill, DigitText,
                                 PortraitImage, TowerMapImage, Sparkline
  Input/                         ToolInput (world clicks and drags), ShortcutMap, PointerGate
  Resources/
    TowerMagnateTheme.tss        @import url("unity-theme://default"); then the USS files
    Uss/tokens.uss, layout.uss, controls.uss, windows.uss, dialogs.uss, auth.uss
    Uxml/TopBar.uxml, BuildBar.uxml, NewsLine.uxml, Window.uxml, Dialog.uxml, Login.uxml,
         and one per window body (UnitWindow.uxml and so on)
    Strings/es.json              every visible text, keyed as the web's strings
  Fonts/                         TTF files, their OFL licenses, and the SDF font assets
Assets/TowerMagnate/Core/Ui/     the Unity-free logic listed above
Assets/TowerMagnate/Scene/Markers/  world-space marker renderers (ghost, frames, arrow, path, person marks)
Assets/TowerMagnate/Editor/UiSetup.cs  batch-mode setup: font assets, import settings
```

`PanelSettings` is created at runtime with `ScriptableObject.CreateInstance<PanelSettings>()` (theme from `Resources.Load<ThemeStyleSheet>("TowerMagnateTheme")`, scale mode constant pixel size, sort order above the scene, `clearColor` off), so no `.asset` is needed for it. UXML and USS are loaded through `Resources`, which is the only runtime path that loads assets by name without a serialized reference in the scene.

### Screen layout

Sizes are in UI pixels; one UI pixel is `uiScale` screen pixels (see "Scaling"). `W` and `H` are the screen size in UI pixels. At 1280 x 720 and scale 1.5, `W` is 853 and `H` is 480.

```
+-------------------------------------------------------------------------------+ y = 0
| [TOWER ] [14:35        ] [$1.234.567] [POBLACIÓN] [★★★☆☆] [☀ 18°] ... [NORMAL|EVAL|...] [map][goal][eye][bell(3)][music] |
| [MAGNATE] [MIÉ 11 NOV..]               [2.345    ]                                                                        |  top bar, y 8, 38 tall
|          [II][1x][2x][5x][10x][20x][>>]                                       |  speed row, 6 below the date block
| [S12]                                                                  [S12] |
| [11 ]                 tower view (3D scene, camera of project 3)        [11 ] |  level ruler, both edges
| [10 ]            windows float here, between the top bar and the build bar    |
|                                                                               |
| [legend]                     [toast]                                          |  8 above the build bar
|             [ESTRUCTURA][TRANSPORTE][OFICINAS Y VIVIENDA][HOTEL][...]          |
| +--------+ +-------------------------------------------+ +--------------+ [+] |
| | L  T  H | | [tile] [tile] [tile] [tile] [tile] ...    | | detail box   | [-] |  build bar, 100 tall
| +--------+ +-------------------------------------------+ +--------------+     |
+-------------------------------------------------------------------------------+ y = H - 27
| NOTICIAS ■ MIÉ 14:32  Se alquiló la oficina del piso 12.                      |  news line, 27 tall
+-------------------------------------------------------------------------------+ y = H
```

| Region | Position | Size |
| --- | --- | --- |
| Top bar | x 8, y 8 | (W - 16) x 38; blocks 6 apart |
| Speed row | under the date block, 6 below its bottom | buttons 22 x 18, 4 apart |
| Tower view | x 0, y 0 | W x (H - 135); the camera renders the full screen and `TowerCamera.BottomInsetPixels` is set to 135 x uiScale, so the camera limits and the start view treat the strip under the bar as off view |
| Soil strip | x 0, y H - 135 | W x 108, color `tm-soil` `#5a3a26`, opaque, behind the build bar |
| Build bar | x 8, bottom edge 8 above the news line | (W - 16) x 100 including the tabs |
| News line | x 0, y H - 27 | W x 27 |
| Overlay legend | bottom left of the tower view, 8 above the build bar | 96 wide |
| Toast | centered, 8 above the build bar | up to 480 wide |
| Level ruler | 8 in from the left and right edges of the tower view | 20 wide each |
| Window area | between y 54 (below the top bar) and y H - 143 (above the build bar) | where windows are clamped |

Author's call: the camera keeps rendering the full screen and the bar area is covered by an opaque soil strip, instead of narrowing the camera viewport with `Camera.rect`. Project 3 built the bottom inset for exactly this, and a viewport change would touch the zoom math (which uses the screen height), the post-processing targets and the shots. The cost is the GPU drawing about 22 percent of the screen that the strip hides; project 3 measured the whole GPU frame at 0.57 ms p50.

The top bar has no background: the tower shows between its blocks, as in the reference. When the blocks do not fit, the window buttons move into the Menú list (the web's `statusFits` rule), then the overlay selector shows its buttons as the digits 1 to 6 with the name in the tooltip (the web's FU-3 answer). At 1280 x 720 the window buttons move into the Menú; from 1600 wide they fit.

Sizes of each block follow `ui.md` section 4 and the web's `statusPanel.css`: logo block (ink background, "TOWER" over "MAGNATE" in Archivo Black 10, yellow), date block (time in Archivo Black 14, date in Space Grotesk 700 at 7, uppercase, weekend weekday in a red tag), money block (yellow, Archivo Black 14, at least 80 wide, red with paper text when negative, "∞" with infinite money), population block, stars block (5 stars of 12, "TORRE" tag at the top rank, and a thin progress bar under the stars for the next-star checklist), weather block (icon 14 and temperature in Archivo Black 12), a "save failing" block in red when saves fail (`game.saveFailing`), an "offline" block when the session is offline (new key `status.offline`), the spacer, the overlay selector, and the window buttons (32 wide, icon 14, the open one yellow, the Avisos unread badge 16 tall on its top right corner, "9+" above 9).

### Scaling

Author's call: the scale follows the screen height, with the web's 1.5 at 1080 lines as the anchor, in steps of 0.5, times a player setting.

```
autoScale = max(1.5, round(1.5 × screenHeight / 1080 / 0.5) × 0.5)
uiScale   = clamp(round(autoScale × sizeSetting / 0.5) × 0.5, 1.5, 4.5)
```

`sizeSetting` is 0.85, 1.0 (default), 1.15 or 1.3 ("Tamaño de la interfaz" in Configuración). Results:

| Screen | autoScale | UI pixels | Tower view height in screen pixels |
| --- | --- | --- | --- |
| 1280 x 720 | 1.5 | 853 x 480 | 517 |
| 1366 x 768 | 1.5 | 911 x 512 | 565 |
| 1920 x 1080 | 1.5 | 1280 x 720 | 877 |
| 2560 x 1440 | 2.0 | 1280 x 720 | 1170 |
| 3440 x 1440 | 2.0 | 1720 x 720 | 1170 |
| 3840 x 2160 | 3.0 | 1280 x 720 | 1755 |

Reasons: 1.5 at 1080 matches what a player of the web client sees on a 1080 screen at 100 percent Windows scaling. Below 1080 lines the scale stays at 1.5 because the web never went lower (its minimum viewport was 1024 x 640 at 1.5) and text style sizes of 7 and 8 UI pixels would fall to 7 and 8 screen pixels at scale 1. Steps of 0.5 put every even border and shadow (2, 8) on whole screen pixels at every scale; odd sizes (3 and 5) land on half pixels only at 1.5 and 2.5. The builder checks dialog borders and shadows on the 1080 and 1440 shots; if they look soft, a `tm-half-scale` class on the root, set when `uiScale` mod 1 is 0.5, overrides `border.dialog` to 4 and `shadow.window` to 4 and `shadow.control` to 2.

Below 1280 x 720 (a windowed player made smaller) the UI hides everything and shows `ui.windowTooSmall` centered, as the web does below 1024 x 640. The game keeps running.

The scale is recomputed when `Screen.width` or `Screen.height` changes (checked each frame, two integer compares) and when the setting changes. On a change: `PanelSettings.scale` is set, `TowerCamera.BottomInsetPixels` is set to 135 x uiScale, the root's `tm-half-scale` class is toggled, open windows are clamped back into the window area, and the portrait and stripe caches are cleared.

### Fonts

The three web fonts, from TTF files (the web ships WOFF2, which Unity cannot import): Archivo Black 400, Space Grotesk 500 and 700, IBM Plex Mono 600, all under the SIL Open Font License, committed under `Ui/Fonts/` with their license files. Archivo Black and IBM Plex Mono SemiBold come from the google/fonts repository at a pinned commit. google/fonts ships Space Grotesk only as a variable font, so its static Medium and Bold TTFs come from the upstream `floriankarsten/space-grotesk` release at a pinned tag, under the same license. `UiSetup.CreateFontAssets` (an editor method run with `-batchmode -executeMethod`) creates one dynamic SDF `FontAsset` per face (sampling size 64, padding 8, atlas 1024 x 1024, render mode SDFAA, multi-atlas on), and the `.asset` files and their `.meta` files are committed. USS refers to them with `-unity-font-definition: url("project://database/Assets/TowerMagnate/Ui/Fonts/<name>.asset")`.

Author's call: font assets made once by a batch editor script and committed, not built at runtime. The TTFs are in git, so their GUIDs do not drift the way the generated atlases would, and USS can only refer to assets. Dynamic mode adds glyphs the first time a text needs them, so no character set is fixed in advance; `UiSetup` clears the dynamic data before committing so the assets stay small.

Text styles are the web's (`ui.md` 1, table "Text styles"), in UI pixels: status values 11, status labels 8, news 10 (9.5 for the notice text), window title 12, window subtitle 8, dialog title 16, body 9, body strong 9, button 9, tile label 8, price 8, large number 14. USS has no `line-height`, so every text element that sits in a fixed bar has a fixed `height` equal to the web's line height and `-unity-text-align: middle-left` (or center), with `overflow: hidden`, which gives the same result as the web's fixed line heights. USS has no `text-transform`, so uppercase styles take their text from `StringTable.Upper(key)`, which upper-cases each string once with the `es-AR` culture and caches it.

### Icons and pixel art

Icons are the web's line icons (`ObraIcon.tsx`, 24 x 24 grid, stroke 1.8, round caps and joins). Author's call: they are drawn by an `ObraIcon` element with `Painter2D` in `generateVisualContent`, from the same path strings, parsed once at startup by a small SVG path parser in `Client.Core` (`IconPaths`: commands M, L, H, V, C, S, A, Z in both cases, plus `circle` and `rect` with `rx`). The stroke color is the element's resolved `color`, so the selected tile's yellow icon is a USS rule. Reasons: the icons stay sharp at every scale, there is no SVG import setting to get right without the editor, and the parser is plain C# with EditMode tests (each path's bounding box against the 24 x 24 grid). The paths are copied into `IconPaths.cs` once; the web is frozen.

The hazard stripe of dialogs and the lock stripe of locked tiles are drawn by a `StripeFill` element with `Painter2D`: parallelograms at 45 degrees clipped to the element (`overflow: hidden`), stripe widths 6 and 4 UI pixels.

Hard shadows: USS has no `box-shadow`. A `Shadowed` element is a container with two children, an ink rectangle offset right and down by the shadow size (absolute, `left` and `top` equal to the offset, same size as the face) and the face. Blocks, tiles, windows, dialogs and toasts are `Shadowed`. Hovered tiles move their face up and left with a `translate` transition of 0.08 s and the shadow grows by the same amount, as the web does.

Pixel art in the UI (person portraits, the vehicle in the person window, the people rows in unit windows) is drawn at a whole number of screen pixels per art pixel, never at a fractional size:

- Person window portrait: `floor(3 × uiScale + 0.5)` screen pixels per art pixel (5 at 1.5, 6 at 2.0, 9 at 3.0).
- People rows in unit windows: `max(2, floor(4/3 × uiScale + 0.5))` (2 at 1.5, 3 at 2.0, 4 at 3.0), the web's fixed 2 CSS pixels scaled with the UI.

Portraits are baked on the GPU: a `PortraitBaker` (Scene) renders a person's five tinted layers from the people atlas with the same look table entry the people shader uses (`PersonLookGpu`), into a small point-filtered `RenderTexture` (frame size times the pixel factor), using a blit material with the people shader's tint code. Baked portraits are cached by person id and look, 64 entries, least recently used out, and cleared when the scale changes. Author's call: a GPU bake, because the atlases are made non-readable after loading (project 3), the shader already knows how to tint the layers, and a bake happens only when a window opens or a row gets a new person, not per frame.

The tower map (375 x 228 UI pixels, one column per pixel and two per level) is a point-filtered `Texture2D` written on the main thread from the `LayoutSnapshot` when the layout version changes, at most once a real second, and drawn at the window's UI size. Its cells are flat colors, so the uneven pixel widths at scale 1.5 do not show; author's call to accept them rather than make the window a different size from the web's.

### Style tokens in USS

`tokens.uss` defines the web's tokens as USS custom properties on `:root`, with the same names (`--obra-ink`, `--obra-paper`, `--obra-yellow` and the rest of `tokens.css`, the tower palette `--tm-*`, `--space-1` to `--space-6`, chrome heights). Every control uses `var(...)`; no component USS writes a color, border width or spacing as a literal, the web's rule UI-49. Values are the ones in the web's `tokens.css`, which win over `ui.md` 1.1 where they differ (borders 2, 2, 3; shadows 2, 3, 5, 8). Shadow sizes are read by `Shadowed` from custom properties through `customStyle`.

### Reading frames without allocating

The UI reads three things: the render frame, engine events, and the answers to its one-off queries.

`RenderFrame` gains a `UiState` object, one per frame of the triple buffer, filled by the simulation thread. It holds blocks, each with a version number; the simulation thread keeps a master copy of each block, refreshes it on its schedule, and copies it into the back frame's block only when the back frame's version is behind, so a steady publish copies nothing. Blocks and refresh schedules:

| Block | Content | Refreshed |
| --- | --- | --- |
| Status | game minute index, day index, weekday, day of month, month, year, stars, tower rank flag, next-star checklist (done, total, the ids of the missing requirements), weather condition, night flag, temperature, main lobby height, active decisions (kind, id, deadline step, amount, level), loan owed and limit, infinite money flag | each game minute, and at once on a command result or event that changes one of them |
| Forecast | today plus 7 days: condition, minimum, maximum, season | each game day |
| Finance | this week and last week: amount per ledger category, totals, the Monday date of the week | each game minute |
| Followed | up to 20: person id, name, kind, stress score | each game minute |
| Goals | contracts, requests, visits, awards, the counts done | each game minute |
| Inspections | one slot per watched target: 4 units, 4 people, 2 shafts, 1 lobby | about once a real second (1,000 ms on the simulation thread's `Stopwatch`), and on any command result for that target |
| Requesters | person ids that carry a request balloon | each game minute |

The inspection slot views are ports of the shapes of `packages/host/src/views/inspect.ts` (`inspectUnit`, `inspectSite`, `inspectLobby`, `inspectShaft`, `inspectPerson`, with `unitDetails`, `serviceDetails`, `parkingDetails`, `cinemaDetails`, `venueDetails`, `leaseDetails`, `condoDetails`, `hotelDetails`, `housekeepingDetails`), `progress-view.ts` (stars progress), `client-events.ts` and `notice-params.ts`, written as C# classes in `Client.Core` with lists that are cleared and refilled, never replaced. Strings in them are the state's own string instances (names, ids), so copying a view copies references. A slot whose target is gone has `Status = Gone`, and the window shows `ui.goneFromTower`.

The main thread changes the watch list with `SimHost.Watch(InspectTarget)` and `SimHost.Unwatch(InspectTarget)`, new calls that go through the inbound queue like `SetSpeed`. They run when a window opens or closes, not per frame. A watch past a kind's slot count is refused with an error in the log; the `WindowStack` limits make that a bug, not a player path.

Files: `UiState` and its blocks in `Core/Frames/UiState.cs`; the view classes and their builders in `Core/Ui/Inspect/` (`UnitInspection`, `PersonInspection`, `ShaftInspection`, `LobbyInspection` and the builders that fill them from a `TowerState`); the refresh in a `UiStateRefresher` that `SimHost` calls from its publish, the way it calls `ChunkRefresher` today.

Engine events reach the UI through `SimHost.EventRaised` on the main thread, already drained per frame. The UI turns them into notices, dialogs, floating amounts, skip-ahead ends and auto-pause, in the same order the web does from its `events` messages. Events are engine objects the simulation already allocated; turning a news event into a notice string allocates on that frame, which is allowed (see "Performance budget").

On a new tower. A frame with a new `TowerEpoch` (a load, a dev tower, a server-won replace, a new tower) resets the UI's tower-bound state: inspection windows, the fixed panel, the selection, open dialogs, the toast, floating amounts, the notice queue and the Avisos store close or empty, and every watch is dropped. Windows about the tower as a whole (Finanzas, Mapa, Objetivos and the like) stay open and show the new tower's blocks. The tool goes back to the Lupa. The UI then calls `SimHost.Ask(new NoticesQuery())` once, which returns the tower's stored notices (the state's notice list, oldest first, as the web's snapshot carries them), and seeds Avisos with the newest 50 without putting them on the news line or counting them as unread. The welcome dialog shows when the first frame of the epoch has step 0 and no units; the stars dialog shows when it has `StarsPending`.

Text without allocation in the HUD. UI Toolkit labels take a `string`, so changing a number would make a new string each time. The HUD avoids that:

- `DigitText` is an element made of up to 16 child labels, one per character, each set to a cached one-character string ("0" to "9", ".", "$", "-", "∞", "°", ":"). Writing a number fills a `char` buffer on the stack and sets only the children whose character changed. Money, population, temperature and the time use it. Archivo Black has no kerning between digits, so per-character labels look the same as one text run; the builder confirms this on the shots.
- The date line is three labels: the weekday (7 cached strings, normal and tag form), "11 de noviembre" (366 strings built once at startup from the calendar's month lengths), and ", año " plus a `DigitText` year.
- The level ruler uses a pool of 70 tags per side (zoom 1 at 2160 lines shows 68 levels), each set to cached strings ("1" to "100", "S1" to "S10", "Catedral" for 101 to 104), and moves them with `style.translate`, which allocates nothing.
- Presenters write a value only when it changed since the last frame (an `int` or `double` compare), so a frame where nothing changed does not touch the panel at all.

Windows may allocate when they refresh (once a second each) and when the player acts. The finance table, unit rows and the like are built with `string.Format`-style formatting from the string table on refresh.

### Sending commands

Every player action that changes the tower is an engine command sent with `SimHost.Submit(command, onResult)`, the command classes of `TowerMagnate.Engine` (`Shared/Commands.cs`). The ones the UI sends: build floor, build lobby, build unit, build transport, build shaft, resize shaft, demolish, add car, remove car, configure shaft, set shaft enabled, set price, rename unit, rename person, follow person, unfollow person, change film, set listed, set site priority, set venue enabled, set venue hours, buy upgrade, buy back condo, answer event, accept stars, take loan, repay loan. The result callback runs on the main thread in `DrainResults`; a rejection shows a toast with `error.<CODE>` (unknown codes show `error.unknown`), an acceptance shows a floating amount from `CommandResult.Cost` and `Refund`.

Host calls that are not engine commands: `SetSpeed(0..5)`, the new `SetOverlay(OverlayKind)` (Normal, Evaluation, Price, Hotel, Noise, Dirt; it replaces the player's use of `DevRequest.HeatOverlay` and `DevRequest.UnitChecker`, which stay for the console), `Watch`/`Unwatch`, `SetInfiniteMoney(bool)` for developer accounts (a public wrapper of `DevRequest.InfiniteMoney`), `SaveNow`, and the account calls under "Login, account and start".

Overlays need per-unit values the layout does not carry today. `UnitVisual` gains `Grade` (none, good, fair, poor), `PriceLevel` (high, normal, low, minimum, none) and `RoomState` (clean, occupied, dirty, infested, none), filled by `LayoutBuilder` from the same engine reads the web's `unitView` uses, and `FrontMarks.CheckerColor` takes the overlay kind and picks the colors of `ui.md` section 7 (good `sky-deep`, fair `lamp`, poor `cloth-red`, and so on; units the overlay does not cover get the `charcoal` checker). The overlay kind is part of the chunk build input, so switching overlays rebuilds the chunks once.

### World markers

Things drawn in the tower's space go in the 3D scene at the overlay layer (`z = -1`), in a new `MarkerRenderer` (Scene), not in the UI panel, so they move with the camera exactly and get the same depth of field:

- Hover cell frame: a 1 art pixel white frame around the cell under the pointer while a building tool is active.
- Ghost: the footprint of what would be built, a translucent fill and a 1 art pixel outline, `leaf` when the placement check passes and `cloth-red` when it fails. Stairs span two levels in the ghost, as the web's preview does.
- Demolish outline: `cloth-red` around what the Topadora would remove, the run while dragging on floor or sky lobby.
- Inspect hover frame: a frame around the unit under the pointer while the Lupa is active.
- Selection marker: the green bobbing arrow over the selected person (2 art pixels over the head, 2 pixel bob, 900 ms period) and the yellow path of the person's trip, as `selectionMarker.ts` draws them. The path is the `path` field of the person's inspection slot (the host's `plannedPath`, at most 128 cells, as `inspectPerson` cuts it), so it refreshes with the slot once a real second. The selected person is the one whose person window or fixed panel is in front.

Marker quads are written into a preallocated buffer of 512 instances and uploaded only when the pointer cell, the tool, the plan or the selection changed; one draw call.

Markers that follow people (the 3 x 2 `lamp` mark over followed people, the request balloon with its exclamation mark over people who asked for something) are drawn by a `PersonMarkRenderer` that draws the same people buffer a second time with a marker shader. The simulation thread sets bit 14 (followed) and bit 15 (requester) of `PersonRecord.bits`, which are free today; the vertex shader collapses every instance without those bits to a degenerate quad. Author's call: this keeps the markers on the people's interpolated positions for free, at the cost of one extra instanced draw of 15,000 mostly empty quads, which the builder measures (expected well under 0.1 ms of GPU).

Screen-space items tied to the tower are UI elements positioned each frame from `Camera.WorldToScreenPoint` and converted with `RuntimePanelUtils.ScreenToPanel`: the ghost cost label next to the pointer, floating amounts (a pool of 16 labels, rising 16 UI pixels over 1 real second), the fixed unit panel next to its unit, and the Lupa hover tooltip.

`MarkerRenderer`, `PersonMarkRenderer` and `PortraitBaker` live in `Client.Scene`, which cannot reference `Client.Ui`. The Ui assembly drives them through plain calls with `Client.Core` types (a list of marker quads, a person id and look index), so the dependency stays one way. `TowerBootstrap` creates them in `Awake` with the other renderers and exposes them as properties, as it does for `ChunkRenderer`.

### Toolbar and tools

The build bar follows `ui.md` 5.1 and the web's `toolbar.css`:

- Fixed tools: an ink block with 4 padding and three 35 x 35 buttons 4 apart: Lupa (`inspect`, key L), Topadora (`bulldozer`, key T), Manito (`hand`, key H). Icon 15, the key letter at the bottom right in Space Grotesk 700 at 6, the selected one yellow. The Lupa is selected at start.
- Category tabs: Estructura, Transporte, Oficinas y vivienda, Hotel, Comercio y entretenimiento, Servicios, uppercase, overlapping by one border, starting 10 from the left of the tool row; the open tab yellow, 2 lower, 4 more padding at the bottom. Short labels from `category.short.*` when the full ones do not fit.
- Tool row: yellow, `border.control`, shadow 3, padding 6, tiles 6 apart, scrolling sideways with the wheel (a `ScrollView` with horizontal mode; the wheel over the row scrolls it instead of the camera). Services has 21 tools and always scrolls.
- Tool tile: 75 wide, icon 14, the name (two lines at most, `tool.short.*` when one exists) and the price of one unit, one cell, or a shaft with its first car. Hover moves 2 up and left with the control shadow; press moves 1 down and right; the current tool is ink with yellow text; a tool locked by stars has the lock stripes, muted text and a star tag on its top right corner, cannot be selected and does not move on hover.
- Detail box: 147 wide, the current tool or the hovered one, its name in Archivo Black 11, rows `Tamaño` and `Precio`, and for a locked tool "Se desbloquea con {n} estrellas" in red. For the lobby it adds the height choice ("Alto:" and three 14 x 14 buttons 1, 2, 3) and the note above the bar (160 wide) with `ui.lobbyHeightLocked` or `ui.mainLobbyWarning` when they apply.
- Zoom: "+" over "−", 29 x 25 each, calling `TowerCamera.StepZoom` around the view center.
- Tooltips after 0.5 s above the tile (there is no room below): name and price, size, and the unlock line when locked, at most 160 wide.

Tool names, sizes, prices, categories and unlock stars come from the C# catalog (`Shared/Units.cs` and `Balance.cs`), never typed into the UI; tools inside a category are sorted by unlock stars, then catalog order (`toolbarModel.ts`).

Tool behavior is the web's (`bindBuildInput.ts`, `bindDemolishInput.ts`, `buildPlan.ts`, `demolishPlan.ts`), ported to `Client.Core` as plain state machines fed by `ToolInput` with pointer events in cell coordinates (`TowerCamera.TryPick`):

| Tool | Input | Command |
| --- | --- | --- |
| Piso | press, drag along the level, release; cost counts only new cells | build floor |
| Lobby | same drag; height from the detail box, locked to the existing height on a level with lobby | build lobby |
| Unit tools | click builds one; holding and dragging along the level builds more units exactly adjacent on the unit-width grid from the first, skipped slots built in order, stopping at the first red slot or refusal; all commands of one drag share a batch id | build unit |
| Escalera, Escalera mecánica | click on the lower level | build transport |
| Elevators | press on the bottom level, drag to the top level; the label shows `{n} pisos` and the cost; standard and service turn red past 30 levels; express ends snap to allowed stops | build shaft |
| Manito | press near a shaft end (the closer end), drag up or down, release | resize shaft |
| Topadora | hover outlines in `cloth-red`; click removes; on floor and sky lobby, drag on one level removes a run, one command per cell in one batch | demolish, remove car |
| Lupa | click opens the matching window; hover shows the name after 0.5 s | none |

The Topadora and the Lupa pick under the pointer in the web's order: person (Lupa only), elevator car, unit or ruins or stairs or escalator or shaft (ruins before a transport; a shaft only on its base or top level), lobby, floor. People and cars are picked from the newest frame's records at their interpolated positions (the same lerp as the shader, on the CPU, only for the click), within the person's 8 x 16 art pixel frame.

Demolition asks first (dialog `demolishSoldCondo`, `demolishExpensive`, `demolishRented` with its "keep contract" choice, as `demolishPlan.ts` decides) for a sold condo, a target whose build price is $500.000 or more, any elevator shaft, and a rented unit. Every other demolition is immediate.

A building tool stays selected after a placement. Right click or Esc cancels a drag in progress; Esc with no drag returns to the Lupa.

The placement check (`PlacementCheck` in `Client.Core`) is a port of `placementCheck.ts`: the same rules in the same order (balance, stars, bomb, limits, bounds, zone, free cells, support, escalator level types, parking and recycling rules, funds), returning the engine's own error code, reading the `LayoutSnapshot` and the frame's `UiState` (money, stars, active events, lobby heights). Fields it needs that the snapshot lacks are added to `LayoutSnapshot` by `LayoutBuilder`. The engine still decides; an engine rejection always shows its toast.

### Windows

Every window has the frame of `ui.md` 6.1: paper background, `border.window`, shadow 5, a 20 tall blue title bar (green for Finanzas; 28 tall when it has a subtitle line), the title in Archivo Black 12 cut with "..." when too wide, the close button on the right (red on hover), and a body with padding 6, rows 4 apart, groups 8 apart. Dragging the title bar moves the window; at least 24 x 12 of the title bar stays inside the window area, also after a resize or a scale change. Clicking a window brings it to the front. Esc closes the front window when no drag or text field is active. A window opened again during the session comes back where the player left it. A window taller than the window area limits its body to the area minus 24 and scrolls.

The `WindowStack` (Core) holds open windows, their order, their last positions and the limits: 4 unit windows, 4 person windows, 2 elevator windows, 1 of every other kind; opening one more of a kind closes the oldest of that kind; inspecting something whose window is open brings it to the front.

Controls inside windows are the web kit's (`ui/kit`), as USS classes on UI Toolkit controls: button (16 tall, primary yellow, danger red, disabled muted), text field and number field (16 tall, white, number field 40 wide), dropdown (field with a 12 wide arrow cell, list rows 14 tall, hovered row yellow), checkbox (10 x 10, checked ink with a yellow check), tab (16 tall, selected yellow without bottom border), two-way switch, price tiles (44 x 24, radio group), scroll bar (6 wide, track `paper-shade`, thumb ink), range slider, progress bar, focus outline (1 px blue outside the border).

| Window | Width | Opened by | Shows and binds to | Sends |
| --- | --- | --- | --- | --- |
| Unit | 280 | Lupa click on a unit (as the fixed panel), Avisos "Ver", notices tied to a unit | inspection slot of the unit: title (custom name, or type and level), subtitle, pencil to rename, location, the type's rows of `ui.md` 6.2 and `unitWindowModel.ts`, evaluation tile with the reasons tooltip, price tiles with the fair price mark, people row with portraits, listed toggle, site priority (construction sites), venue open and hours, upgrades, condo buyback, film change, finance table for venues, customers-per-hour chart for fast food and restaurant | rename unit, set price, set listed, set site priority, set venue enabled, set venue hours, buy upgrade, buy back condo, change film (after the confirm) |
| Fixed unit panel | 280 | Lupa click on a unit | the same body, no close button, not draggable, at the unit's top right corner on screen (top left when there is no room), following the camera, clamped into the view; closes on a click elsewhere, Esc or leaving the Lupa | as the unit window |
| Rename | 200 | pencil in the unit or person window | "Nombre" field, 24 characters at most, placeholder the type or kind; Aceptar or Enter sends, empty removes the name | rename unit or rename person |
| Person | 200 | Lupa click on a person, a row of Personas seguidas | inspection slot: name or kind, pencil, portrait and the parked vehicle, stress bar (0 to 10, color from `#141218` to `#d81e2a`, "4,2 / 10"), "Disconforme por" and "Contento con" (3 each), home unit row; Seguir or Dejar de seguir (disabled without a name or at 20 followed), Centrar | follow person, unfollow person, rename person |
| Personas seguidas | 240 | Seguidos button | followed block: "Personas seguidas ({n} de 20)", rows of stress square, name, kind and an "x"; click centers on the person and opens the person window; the empty-list text | unfollow person |
| Elevator | 310 | Lupa click on a shaft or car | inspection slot of the shaft: title with an asterisk while there are changes; tabs Recorrido (Desde and Hasta dropdowns, Cambiar recorrido, stop checkboxes, Todas, Ninguna), Cabinas (one row per car with Base dropdown, load, Quitar; Agregar cabina), Horarios (Días hábiles or Fin de semana switch, 6 bands with mode, wait and response fields, copy button); footer Aplicar and Descartar, Deshabilitar or Habilitar, Eliminar ascensor (after a confirm); the draft logic of `elevatorDraft.ts` and `scheduleDraft.ts` | configure shaft, resize shaft, add car, remove car, set shaft enabled, demolish |
| Lobby | 200 | Lupa click on a lobby cell with nothing in front | inspection slot of the lobby: "Mejoras" rows with level `n/max` and "Comprar {price}" or "Máximo" | buy upgrade |
| Finanzas | 280 | money block, key F | finance block: week header, balance block, the table of `ui.md` 6.6 with this week and last week, totals and Resultado; loan section (owed, limit, Monday interest, Pedir and Devolver) | take loan, repay loan |
| Mapa de la torre | 389 | Mapa button, key M | the map texture and a white frame for the visible area; press or drag centers the camera there | none (camera) |
| Objetivos | 260 | Objetivos button | goals block: contracts with progress, reward and days left; requests; visits; awards and last awards | none |
| Estrellas | 220 | stars block | status block: current rank, the next step's requirements from `stars.req.*`, population progress bar, or "La torre llegó al rango máximo." | none |
| Pronóstico | 240 | weather block | forecast block: today with icon, season, 7 rows of weekday, icon, minimum and maximum | none |
| Avisos | 280 | Avisos button, a click on the news line | the notice store: last 50 notices and news, newest first, stamp tag (red for alerts) and text, "Ver" on notices tied to a unit; opening it clears the unread count | none |
| Configuración | 280 | Menú | see "Settings" | none (settings) |
| Menú | 120 | logo block | a list under the logo: window buttons that moved out of the bar, Configuración, Pausa automática (three checkboxes and the note), Debug (developer accounts only, with "Dinero infinito"), then after a rule "Empezar una torre nueva" and "Cerrar sesión"; closes on any click outside or Esc | see the rows |

Default positions: Mapa and Finanzas at the top right of the window area, 8 from each edge (Finanzas below the map when both are open); inspection windows next to the clicked object on the side with more room, 16 away, clamped; Personas seguidas, Avisos, Estrellas, Objetivos, Pronóstico at the top left, 8 from each edge; dialogs centered in the tower view; the Menú under the logo block.

### Overlays, legend and level ruler

The overlay selector in the top bar has 6 buttons (Normal, Evaluación, Precios, Hotel, Ruido, Suciedad), exactly one on, the current one ink with yellow text; Shift+1 to Shift+6 pick them. It calls `SimHost.SetOverlay`. The legend (96 wide, bottom left of the tower view, hidden in Normal) shows the overlay name and its 4 labels with color squares in the tower palette; for Ruido and Suciedad it shows Mucho, Medio and Poco.

The level ruler shows the label of every visible level on both edges ("12", "S3", "Catedral"), as paper tags with `border.control`; the level under the pointer is yellow. Positions come from the camera each frame (`TowerCamera` world to screen for each visible floor's y), moving pooled tags.

### News line, notices, toasts, dialogs

The news line is the LED ticker of `ui.md` 8.1: ink, 27 tall, a red "NOTICIAS" tag (Space Grotesk 700 at 8, uppercase, letter-spaced, 12 padding), then one notice at a time: a small red square, the stamp (`{weekday abbr} {HH:MM}`, IBM Plex Mono, yellow), and the text (IBM Plex Mono 600 at 9.5, yellow, `text-shadow` of 0 0 6 px yellow at 60 percent alpha, one line cut with "..."). Alerts (bomb, fire, negative balance, cockroaches, a blocked star check) get the alarm icon and red text. After 20 real seconds without a new notice the text turns muted. A new notice slides in from the right edge over 0.25 s (a `translate` transition), off when "Animar las noticias" is off. Clicking the line opens Avisos; clicking a notice tied to a unit also centers on it.

The `NoticeQueue` (Core, port of `noticeModel.ts`, `noticeText.ts` and `useNotices.ts`): each notice stays at least 4 real seconds; with more than 5 waiting, the line jumps to the newest and the skipped ones go only to Avisos. The Avisos store keeps 50. The unread count counts notices since Avisos was last open.

Toasts are only for rejected player commands: red, paper text, `border.window`, shadow 5, padding 6, as wide as the text up to 480, wrapping after that, 3 real seconds, one at a time, mouse passes through.

Dialogs are 280 wide with `border.dialog`, shadow 8, the hazard stripe on top, the title (red for decision and confirm, ink for information), the body, the deadline line for decisions, and a button row sharing the width, 28 tall, the default on the right in red.

- Decision dialogs (bomb, fire) open from the status block's active decisions, so a loaded tower with an open decision shows it; no scrim, no close button, the game keeps running; the button sends answer event; at the deadline the dialog closes and the `news.decisionDefault` notice says what was applied; `EVENT_EXPIRED` closes it with a toast.
- Information dialogs: new stars 2 to 5 (`dialog.starsUp`), Rango Torre (`dialog.towerRank`), Bienvenida (step 0 and no units). The stars dialog's Aceptar sends accept stars, which releases the clock; a tower loaded with `StarsPending` set shows the stars dialog at once, since the clock holds until the player accepts. The start-flow information dialogs below use the same frame.
- Confirm dialogs: `demolishSoldCondo`, `demolishExpensive`, `demolishRented`, `changeFilm`, `buyBackCondo`, `newTower` and `newTowerSure`, with the scrim over the tower view; the safe button is on the right and focused; Esc picks it.

Floating amounts: an accepted construction shows `-$X` in `cloth-red` with a 1 px ink outline, rising from the top center of the new object; a refund shows `+$X` in `leaf`; money events tied to a unit (`moneyChanged` with a unit id) show over that unit when it is on screen.

### Speed, skip ahead and auto pause

The speed row under the date block has Pausa and x1, x2, x5, x10, x20 (22 x 18 each, the active one ink with yellow), and the skip-ahead button with its list (Mañana a las 7:00, El próximo lunes, El próximo evento). Space pauses and resumes at the last speed; 1 to 5 pick speeds. The speed is kept in `settings.json` and restored at start. The UI owns these keys from now on; `DevKeys` drops its speed keys and keeps F1 to F8 and the console key left of 1.

Skip ahead and auto pause are ports of `skipAhead.ts`, `useSkipAhead.ts` and `autoPause.ts`: a skip runs at x20 until its end step (the next 07:00 or the next Monday 00:00) or the first event that ends a skip (a decision, new stars, a disaster, the wedding, an alert notice, an auto-pause trigger), then returns to the previous speed; picking a speed or pausing ends it. Auto pause pauses on the bomb decision, the fire decision and the VIP's arrival when the speed is above x1, each with its checkbox, all on by default, kept in `settings.json`.

While the host is frozen (stale) or the start flow runs, the speed controls and every tool are disabled.

### Login, account and start

The UI has full-screen states over the 3D scene and the in-game screen. The `StartScreen` presenter reads them from `TowerBootstrap` (now a typed state, below) and from the frame's `HostPhase` and `SaveStatus`.

| State | Comes from | Screen | Actions |
| --- | --- | --- | --- |
| Connecting | `TowerBootstrap.Starting` | centered box "Conectando..." over the night backdrop | none |
| Login | `StartOutcome.NeedsLogin`, a logout | login window | Entrar; link to Crear cuenta |
| Register | link from login | register window | Crear cuenta; link to Entrar |
| Loading | `HostPhase.Loading` | box "Cargando la torre…" over the scene | none |
| Playing | `HostPhase.Running` | the game | everything |
| Offline | `StartOutcome.Offline`, `SaveStatus.Offline` | the game, an "Sin conexión" block in the top bar, an information dialog once with `start.offline` | play on; the coordinator reconnects by itself |
| Conflict kept | `StartOutcome.Online` with a conflict path | information dialog `start.conflictKept` with the file path | Aceptar |
| Server won | `SaveCoordinator.ServerWon` | information dialog `start.serverWon` with the file path | Aceptar |
| Stale | `SaveCoordinator.Stale`, `HostPhase.Stale` | blocker over the frozen game: `game.takenOver`, adapted as `start.stale` | Jugar acá (runs the start again), Salir del juego |
| Session lost | `SaveCoordinator.Unauthenticated` | the speed goes to 0, the login window with `auth.sessionClosed` above the form | Entrar (same or other user) |
| Cannot play | `StartOutcome.CannotPlay` | blocker with the reason's text and the server code in small muted text | Reintentar, Cerrar sesión, Salir del juego |
| Failed | `HostPhase.Failed` | blocker `game.fatal` | Reintentar, Salir del juego |
| Too small | window below 1280 x 720 | `ui.windowTooSmall` centered | none |

The login and register windows are the web's (`ui.md` 10, `AuthScreen.tsx`, `authValidation.ts`): 240 wide, the window frame, over a night skyline backdrop, the game name above in an ink block with yellow text. Login has Usuario and Contraseña, button Entrar ("Entrando..." while running), the link "¿No tenés cuenta? Creá una"; Enter submits. Register has Usuario (hint "De 3 a 20 caracteres: a-z, 0-9 y _"), Contraseña (hint "Al menos 8 caracteres"), Repetir contraseña, button Crear cuenta ("Creando..."), link "¿Ya tenés cuenta? Entrá". Validation on submit, messages under the field with a 2 px red border, server messages without a field above the button: wrong credentials, username taken, rate limited, network error, password too long (128), from `auth.*`. The backdrop is drawn by an element with `Painter2D` from the web's `auth.css` colors (`--auth-sky-top`, `--auth-sky-mid`, `--auth-sky-bottom`, `--auth-ground`, `--auth-tower-near`, `--auth-tower-far`), opaque, so the scene behind it is hidden. Author's call: a drawn backdrop rather than the live scene, because before login there is no tower to show and after a logout the old tower should not be on screen for the next user.

`AccountFlow` (Core) moves the login, register and logout logic out of `ConsoleRunner` so the UI and the console share it. The console's `login`, `logout` and `play` commands keep their syntax and English output, and call `AccountFlow`. While the console has focus the UI's shortcuts are off, and while a UI text field has focus the backquote goes to the field and does not open the console. The console stays IMGUI and draws over the UI panel; the builder checks the order on the first shot with both and, if the panel covers the console, raises the console's `GUI.depth` or lowers the panel's sort order.

- `LoginAsync(user, password)` and `RegisterAsync(user, password)`: `TowerApi` with `x-session-mode: token`; on success the session (token, user id, username, developer flag) is saved with `SessionStore.Save`, then `TowerBootstrap.PlayAsync` runs. `TowerApi` and `Session` gain the `developer` flag from the login and me answers; `session.json` stores it.
- `LogoutAsync()`: sets speed 0, calls `SaveNow` and waits for it with the 5 second quit-save limit ("Guardando..." on the Menú row), then `TowerApi.LogoutAsync` with the session's token, `SessionStore.Clear`, and `TowerBootstrap.EndSession`. The login screen shows when the logout call ends, whether or not the server answered, as the web does.
- New tower (Menú "Empezar una torre nueva", two confirms as the web's `RestartTowerDialogs`): `StopSaving`, `TowerApi.ResetAsync` with `{ "confirm": true }`, then on success delete the user's local copy (`LocalSaveStore.Delete`) before `PlayAsync`, so an unuploaded local copy based on no server save cannot come back as the new tower. On failure the old session resumes and an information dialog says so (`dialog.newTowerFailed`, the web's "failed" step).

Session token storage stays the plain `session.json` of project 3. Author's call: no DPAPI. The token has the same lifetime and the same at-rest protection as the web's cookie in a browser profile, `persistentDataPath` is under the user's own profile folder, and `System.Security.Cryptography.ProtectedData` is not part of .NET Standard 2.1 and its presence in Unity's Mono on Windows is unverified.

`TowerBootstrap` stops producing English text. Its messages become a typed `ClientState` with a `ClientNotice` (kind plus fields: conflict path, server-won path, `CannotPlayReason` with the API status), and `StartOutcome.CannotPlay` carries a `CannotPlayReason` enum (`NoUserForLocalCopy`, `PlayRefused`, `DownloadFailed`, `NoServerNoLocalCopy`, `ConflictNotKept`, `StartFailed`, `Quitting`) plus the `ApiStatus`, instead of a sentence. The UI maps each to a string key; the console maps each to its current English sentence; `StatusLabel` is disabled when the UI is attached.

The project 3 carryover (`.superpowers/sdd/project4-carryover-login.md`) is closed as follows. Each fix gets an EditMode test that reproduces the race with the existing fake clock and fake HTTP handler and the test hooks of `SimHost`.

- N2, the check and the act of the Stale, ServerWon and Unauthenticated handlers are not atomic. The handlers run on the simulation thread inside `SaveCoordinator.Tick`. Instead of comparing with the main thread's `liveSaves` and then queueing `Freeze` or `Replace`, the handlers call new simulation-thread methods `SimHost.FreezeFor(SaveCoordinator owner)` and `SimHost.ReplaceFor(SaveCoordinator owner, TowerSource source)`, which act at once only when `owner` is the coordinator the simulation thread has installed. A `Replace` queued by the main thread is processed later and installs its own coordinator, so it can no longer be frozen by the old one's handler. `liveSaves` stays only for the main thread's own decisions.
- N3, a `CannotPlay` after `play` issued a new token puts the old session back with a stale token. `StartFlow` marks outcomes that come after a successful `play` with `TokenIssued = true` and the user id. When the start fails with `TokenIssued` for the same user as the running session, `TowerBootstrap` does not call `ResumeSaves`; it calls `GoOffline` on the running coordinator with its current local meta, so the session keeps writing the local copy and its reconnect asks `play` for a new token and uploads when the server's latest save matches, which is the offline path project 3 already tests. For another user the old session resumes as today. The blocker's text for a failed download suggests Reintentar.
- N4, the start reads the folder while the old session's upload is in flight and renames a copy that did reach the server. `SaveCoordinator.NetworkBusy` also counts an upload in flight until its `MarkUploaded` (or the failure path) has run, so `PauseSaves` waits for it. The pause limit stays 15 seconds; an upload is bounded by `TowerApi`'s 10 second timeout.
- N5, a held ServerWon is raised after a logout. `FinishServerWon` and the held branch of `Tick` drop the won source when `ended` is set: the tower on screen stays, the conflict file written for it stays on disk, and the log says the server's newer save was not loaded because the session ended.
- N6, the old reconnect may still rename `latest.tmsave` after the pause timeout. The code already cancels it (`Host.CancelReconnect()` in `PauseSavesAsync`). It is now also awaited: after the cancel, `PauseSavesAsync` waits up to 2 more seconds for `NetworkBusy` to clear and logs a warning if it does not, before the start reads the folder.

### Settings

`settings.json` in `persistentDataPath`, written to a temporary file and renamed like the local save copy, read at start, with defaults for missing or unknown fields. Author's call: a JSON file in `Client.Core` (`ClientSettings`), not `PlayerPrefs`, because plain C# can test it and an agent can read it, and `PlayerPrefs` lives in the registry on Windows.

| Setting | Values | Default | Where |
| --- | --- | --- | --- |
| Sincronización vertical | sí, no | sí | Configuración |
| Tamaño de la interfaz | 85, 100, 115, 130 percent | 100 | Configuración |
| Animar las noticias | sí, no | sí | Configuración |
| Velocidad | 1 to 5 | 1 | speed row |
| Pausa automática | bomb, fire, VIP | all on | Menú |
| Dinero infinito | sí, no | no | Menú, Debug, developer accounts only |
| Sonido, Efectos, Música | on, 0 to 100, 0 to 100 | on, 70, 70 | Menú (project 5) |

The game always runs in a normal window with borders that the player can resize, and the window's size is the resolution. There is no full screen, no borderless mode and no resolution setting. The Player settings start the window at 1920 x 1080 (Unity makes it smaller on a smaller monitor), make it resizable and turn off Unity's Alt+Enter full screen switch, and the code never calls `Screen.SetResolution` or sets `Screen.fullScreenMode`. When the player resizes the window, the camera, the UI scale and the window clamp follow the new size on the next frame; below 1280 x 720 the too-small message covers the game. A `settings.json` written before this change may still have `displayMode`, `width` and `height`; they are ignored and dropped at the next save.

Sincronización vertical applies through `QualitySettings.vSyncCount` (1 or 0), at start and when Aceptar is pressed in Configuración. A run with `-tmShots`, `-tmPerf` or `-runTests` neither reads nor writes `settings.json`, so screenshots and measurements always use the defaults (VSync on, size 100 percent, speed from the launch arguments).

### Input and shortcuts

| Key or button | Action | Owner |
| --- | --- | --- |
| Left click and drag in the tower view | the current tool | `ToolInput` |
| Right click | cancel a drag in progress | `ToolInput` |
| Esc | cancel a drag; else close the front dialog (safe option) or window; else close the fixed unit panel; else return to the Lupa | `ShortcutMap` |
| L, T, H | Lupa, Topadora, Manito | `ShortcutMap` |
| 1 to 5 | speed x1, x2, x5, x10, x20 | `ShortcutMap` |
| Space | pause and resume | `ShortcutMap` |
| Shift+1 to Shift+6 | overlays | `ShortcutMap` |
| M | Mapa de la torre | `ShortcutMap` |
| F | Finanzas | `ShortcutMap` |
| Enter | submit the focused form; activate the focused dialog button | UI Toolkit |
| Tab | move focus between controls | UI Toolkit |
| Wheel, Shift+wheel, Ctrl+wheel, middle drag, arrows, WASD, + and - | camera, unchanged | `CameraInput` |
| F1 to F8, key left of 1 (backquote, º) | dev towers, console with the debug overlay | `DevKeys`, editor and development builds only |

Keys are read by key code, so any keyboard layout works (the web's `speedForKeyCode`). Shortcuts are ignored while a text field has focus, while the dev console has focus, and with Ctrl, Alt or Win held (except Ctrl+wheel for the camera).

`PointerGate` decides once per frame whether the pointer is over the UI: `panel.Pick` at the pointer's panel position, ignoring elements with `picking-mode: ignore` (the toast, the floating amounts, the soil strip is pickable so clicks under the bar never reach the tower). `CameraInput` gets a second hook, `PointerBlocked`, next to `KeysBlocked`; while the pointer is over the UI the wheel and middle drag go to the UI (the tool row and window bodies scroll with the wheel). A drag that started in the tower view keeps going when the pointer passes over the UI, as in the web.

UI Toolkit runs its own event handling from the Input System without an `EventSystem` object; the scene has none, and adding one would route UI Toolkit through it. The builder confirms on the first PlayMode test that clicks and text input reach the panel with the active input handler set to the Input System.

### Strings and language

The web client's UI text is Spanish (Rioplatense, with voseo), through a keyed string table (`ui/strings.ts` over `ui/spanishStrings.ts`, 909 lines). It has no second language; `ui.md` says all UI text is Spanish. The brief's rule ("English as in the web client unless the web client has localization") rests on the web being English, which it is not. Author's call: the Unity client ships the web's Spanish texts with the same keys, so the game a player knows stays the same. The table structure allows an English table later (a second JSON file and a setting) without touching presenters. This is the first question for the user.

`Ui/Resources/Strings/es.json` is generated once from `spanishStrings.ts` by `scripts/unity/strings.ts` (run with `pnpm exec tsx scripts/unity/strings.ts`; it imports `SPANISH_STRINGS` and writes the object as JSON with the keys sorted and two-space indent) and committed. After that the JSON is the source; the web is frozen and project 5 deletes it. `StringTable` (Core) loads it, fills `{name}` placeholders, caches uppercase forms, and returns `error.unknown` for an unknown error code. Keys that code names directly are `const string` fields of `Core/Ui/StringKeys.cs`, so a test can check each against the JSON; keys built from data (`unit.<id>`, `error.<CODE>`, `news.<key>`, `calendar.*`) are checked by the completeness tests under "Testing". New keys this project adds, with their text (the builder adds them to `es.json`):

| Key | Text |
| --- | --- |
| `ui.windowTooSmall` | Agrandá la ventana para jugar. |
| `ui.quit` | Salir del juego |
| `ui.saving` | Guardando... |
| `ui.windowSettings` | Configuración |
| `status.offline` | Sin conexión |
| `start.offline` | No hay conexión con el servidor. Jugás con la copia guardada en esta computadora y se sube cuando vuelva la conexión. |
| `start.conflictKept` | Tu copia en esta computadora no se había subido y el servidor tenía otra partida. Seguís con la del servidor; la tuya quedó guardada en {path}. |
| `start.serverWon` | El servidor tenía una partida más nueva y reemplazó a esta. Esta torre quedó guardada en {path}. |
| `start.stale` | La torre se abrió en otra computadora. |
| `start.noUser` | No se pudo comprobar la sesión con el servidor y no hay una torre guardada en esta computadora. |
| `start.playRefused` | El servidor no pudo abrir la torre. |
| `start.downloadFailed` | No se pudo bajar la torre. Probá de nuevo. |
| `start.noServerNoCopy` | No se pudo conectar con el servidor y no hay una copia de esta torre en esta computadora. |
| `start.conflictNotKept` | Tu copia en esta computadora no se había subido y no se pudo apartar. La torre no se abrió para no perderla. |
| `start.failed` | No se pudo empezar la partida. |
| `start.code` | Código: {code} |
| `auth.noServer` | No hay un servidor configurado. |
| `dialog.newTowerFailed.title`, `.body` | Torre nueva / No se pudo empezar una torre nueva. Seguís con la que tenías. |
| `settings.vsync`, `settings.uiSize`, `settings.newsMotion`, `settings.yes`, `settings.no` | Sincronización vertical, Tamaño de la interfaz, Animar las noticias, Sí, No |

Keys of the web that only make sense in a browser are dropped: `ui.viewportTooSmall`, `game.outdated`, `game.reload`, `ui.stage.*`.

### Performance budget

Measured on the dev PC with the existing `perf.ps1` run (15k tower, speed 5, 1920 x 1080, zoom 2), now with the UI attached in its default state (HUD on, Lupa, no window open):

- Main thread: UI work (presenters, panel update, layout and repaint) under 1.0 ms at p99 in a steady frame, under 2.0 ms at p99 in a frame where a window opens or the tool changes. The project 3 limits stay: main thread under 4 ms p99 steady.
- Allocation: the project 3 gate stays at zero main-thread frames over the baseline in the 5 minute noon and night passes with the HUD on. Event frames (news, money events) are the same exception project 3 already measured; the UI's notice text is built on those frames.
- A new 60 second pass, "windows", at noon with a unit window, a person window, an elevator window and Finanzas open: main thread p99 under 4 ms; no GC frame over 25 ms; at most one frame over 16.7 ms a minute attributed to GC; UI allocation under 16 KB a second (the four windows refresh once a second each).
- GPU: the UI panel under 0.3 ms at 1080 and under 0.6 ms at 2160, measured as the GPU frame time with the UI on minus off (`-tmNoUi`, a new launch argument).
- Draw calls: the UI adds at most 12 at 1080 with the HUD only (UI Toolkit batches by texture and font atlas). The marker renderers add 2.
- Simulation thread: the UI state blocks and the inspection refresh add under 0.3 ms to a publish at p95, and the per-game-minute refresh under 1.5 ms (it runs at most 20 times a real second at x20).

`perf.ps1` records the UI's main-thread time with a `ProfilerRecorder` on the `PlayerLoop` markers of UI Toolkit (the builder names the exact markers in the report) and adds the windows pass and the UI-off GPU pass to the JSON. Budgets are checked by the script, which exits non-zero on a miss, as today.

#### Measured

Measured on 2026-12-04 on the dev PC: AMD Ryzen 7 5800X, NVIDIA GeForce RTX 3060 Ti, Windows 10, a 3840 x 2160 display at 150% scaling. Development player, `full-15k` tower, speed 5, 1920 x 1080 windowed, zoom 2. Nothing else ran during the passes. The reports are `apps/unity/Perf/2026-12-04-1656-*.json` (the full run) and `2026-12-04-1723-noon.json` and `2026-12-04-1726-night-rain.json` (60 second re-runs of the two passes that missed).

The UI's main-thread time is the sum of five markers read with `ProfilerRecorder` on the main thread: `TowerMagnate.Ui` (a marker around `UiRoot.LateUpdate`), `PreUpdate.InputForUIUpdate`, `PreLateUpdate.UIElementsUpdatePanels`, `PostLateUpdate.UIElementsRepaintPanels` and `UIR.DrawChain`. `Render Panels` and `DrawScreenSpaceUI` read 0 on the main thread, so they are left out. The UI's allocation comes from a 20 second binary profiler log at the end of the windows pass, read in the editor: the main thread's `GC.Alloc` bytes under those markers. Mono's GC does not count bytes per thread, and `GC Allocated In Frame` counts the simulation thread too.

| Budget | Measured | Result |
| --- | --- | --- |
| UI main thread, steady frames, p99 under 1.0 ms | 0.58 ms noon, 0.58 ms night | met |
| UI main thread, tool change or window open, p99 under 2.0 ms | 3.61 ms noon, 3.55 ms night (3.71 and 3.58 on re-run) | missed |
| Main thread p99 under 4 ms | 1.82 ms noon, 1.79 ms night, 2.14 ms windows | met |
| Main-thread allocation frames over the baseline: 0 | noon 33 (24 with an engine event), night 29 (21 with an event); re-runs noon 12, night 0; UI off 3 | missed |
| Windows pass: main thread p99 under 4 ms | 2.14 ms | met |
| Windows pass: no GC frame over 25 ms | 0 | met |
| Windows pass: at most 1 GC frame over 16.7 ms a minute | 0 | met |
| Windows pass: UI allocation under 16 KB a second | 12.1 KB a second (main thread in all 15.1 KB) | met |
| UI GPU time at 1080 under 0.3 ms | 0.03 ms (p50 0.649 on, 0.618 off) | met |
| UI GPU time at 2160 under 0.6 ms | 0.15 ms (p50 2.361 on, 2.216 off) | met |
| UI draw calls at 1080, HUD only, at most 12 | noon 13, night 16, noon re-run 10, night re-run 13, zoom 10, 2160 10 | missed |
| Marker draw calls at most 2 | 2 | met |
| UI blocks in a publish, p95 under 0.3 ms | 0.014 ms noon, 0.020 ms windows | met |
| Per-minute refresh under 1.5 ms | p99 1.31 ms noon, 1.09 ms windows | met |

The window-open miss is Finanzas: the warm open's frame and the two after it reach 3.6 to 3.7 ms, while a tool change reaches 1.5 ms and a close 0.7 ms. The window is built from its UXML on every open (template clone, weeks table, first layout and text). The first open of a run costs about 20 ms and the first tool change about 17 ms; the recorder makes both before the measured frames and reports them as `uiColdActionMs`. Keeping a closed window's tree for the next open is the likely fix.

The allocation frames over the baseline are nearly all frames with a new frame from the simulation and most carry an engine event; the night re-run had none, the noon re-run 12, the UI-off pass 3. The draw calls are read once, after the measured frames: 10 with the HUD alone, 13 to 16 when a notice is on the news line, which is normal play.

The publish refresh meets its budget after two changes: the minute blocks are spread over the publishes that follow a new minute, one block per publish, and the next-star checklist and goals block refresh at most every two real seconds (a command or event still refreshes all of it at once).

### Testing

EditMode (`TowerMagnate.Client.Tests.EditMode`, plain C# for everything in `Core/Ui`):

- String table: every `ErrorCodes.All` code has `error.<CODE>`; every catalog unit has `unit.<id>`; every `NewsRules.NewsIds` id is a key of the table (the ids already start with `news.`); every key the presenters use exists (a test reads the `StringKeys` constants class); placeholders in each text match the parameters the code passes.
- Formats: money (`$2.000.000`, `-$12.500`, `+$3.000`), counts, time (truncated to the game minute), the date line and weekend flag, stress (`3,4 / 10`), level labels, temperatures; the `DigitText` character buffer.
- UI scale for every row of the scaling table and the size setting; window clamping after a resize.
- Toolbar model: categories and order against the C# catalog, locks by stars, size and price texts (port of the web's tests).
- Placement check parity: a sweep of every tool over columns and levels of the fixture towers (`hundred-floor`, `every-unit`, `vertical-slice`, `ten-floor-office`) comparing the check's code with the engine's answer to the command on a clone, as `placementParity.test.ts` does. It runs on the test thread, which owns its own states.
- Build and demolish plans, the hand grab, the drag batching, the confirm rules (ports of `buildPlan.test.ts`, `demolishPlan.test.ts`, `bindBuildInput.test.ts`, `bindDemolishInput.test.ts`).
- Window stack limits and ordering; notice queue timing (4 s, the jump past 5); unread count; Avisos store of 50.
- Elevator and schedule drafts, finance table, stars, goals, weather, skip ahead, auto pause (ports of the web tests).
- Inspection view builders against JSON fixtures written by the TypeScript host's `inspect.ts` and `progress-view.ts` on the fixture towers, field by field: a new section `inspect` in `scripts/engine-cs/client-fixtures.ts` (run with `pnpm exec tsx scripts/engine-cs/client-fixtures.ts --only inspect`), writing to `packages/engine-cs/fixtures/client/`, as project 3's view ports were checked. The section inspects every unit, a sample of 50 people, every shaft and every lobby of `every-unit` and `vertical-slice` at their fixture step.
- Notice text: `client-events.ts`, `notice-params.ts` and `noticeText.ts` ported, checked against a fixture section `notices` that runs each news rule with sample parameters through the TypeScript code.
- `AccountFlow` with the fake HTTP handler: login, register, each error code to its string key, logout with and without a server, the developer flag, new tower with the local copy deleted.
- N2 to N6, one test each, as listed above.
- `IconPaths`: every path parses and stays inside the 24 x 24 grid.

PlayMode (`TowerMagnate.Client.Tests.PlayMode`):

The Ui assembly is loaded in every PlayMode run, so its hook attaches the UI to every bootstrap. Project 3's tests that measure the scene alone set `TowerBootstrap.UiHook = null` in their setup; the player and batch editor take a new launch argument `-tmNoUi` (in `LaunchArguments`) for the same, and `-tmUiGallery` opens the UI gallery screen. Both arguments are read by the Dev assembly, so a release build always has the UI.

- The UI attaches and the first frame has no errors in the log, with a dev tower and with no tower (login state).
- Layout at 1280 x 720, 1920 x 1080, 2560 x 1440 and 3840 x 2160, with the panel rendering into a `RenderTexture` of that size (`PanelSettings.targetTexture`), so no window of that size is needed in batch mode: the top bar is 38 UI pixels tall, the build bar 100, the news line 27, nothing in the bars overlaps, the window buttons are in the Menú at 1280 and in the bar at 1920, a dragged window cannot leave the window area.
- Input through the Input System's test devices (`InputTestFixture`): pick a tool by click and by key, build an office by clicking a cell of the `vertical-slice` tower and see the layout version change, drag a floor, Esc cancels, the Lupa opens a unit window, shortcuts do nothing while a text field has focus.
- The HUD allocates nothing in 300 steady frames (the existing `AllocationTests` pattern, now with the UI on).
- A login round trip against the local stack (`pnpm stack`), marked to run only when the server answers, through the login screen's fields and button.

Screenshots: `ShotPlan.Shot` gains a `ui` object, and `ShotRunner` composites the UI over the camera image. Example:

```json
"ui": {
  "screen": "game",
  "tool": "office",
  "category": "offices-and-housing",
  "pointer": [120.5, 12],
  "drag": [[100, 12], [140, 12]],
  "open": ["finance", "map", "unit:u12", "person:p77", "shaft:s3", "avisos", "menu", "settings"],
  "overlay": "evaluation",
  "dialog": "fire",
  "notices": ["unitRented"],
  "size": 1.0
}
```

| Field | Meaning | Default |
| --- | --- | --- |
| `screen` | `game`, `login`, `register`, `connecting`, `loading`, `stale`, `cannotPlay`, `failed`, `tooSmall`, `gallery` | `game` |
| `tool` | a tool id (`inspect`, `bulldozer`, `hand` or a unit type) | `inspect` |
| `category` | the open category tab | the tool's category, else `structure` |
| `pointer` | the world point (x, y) under the pointer, for the ghost, hover frames and tooltips | none |
| `drag` | a press at the first world point held at the second, for drag ghosts | none |
| `open` | windows to open, in order; inspection windows name their target id | none |
| `overlay` | an overlay id | `normal` |
| `dialog` | a dialog id to show (`bomb`, `fire`, `starsUp`, `towerRank`, `welcome`, a confirm id, a start-state id) | none |
| `notices` | news keys to push through the notice queue with sample parameters, the last one on the line | none |
| `size` | the "Tamaño de la interfaz" setting | 1.0 |

`ShotPlan.Parse` checks the fields as it checks the others and names the shot in its error.

For a shot with `ui`, the panel renders into a second `RenderTexture` of the shot size, the runner waits one player loop for the panel to repaint, and a blit with a premultiplied-alpha "over" material puts it on the camera image before the PNG is written. A shot without `ui` stays as today. The fixed UI shots cover: each start screen, the HUD at the four resolutions, every window, each dialog kind, each overlay with its legend, a ghost green and red, a drag of floor and of a shaft, the Topadora outline, the fixed unit panel, the news line with an alert, and a UI gallery shot (`-tmUiGallery`, a dev screen with every control in every state, the Unity counterpart of the web's `kit.html`). An agent looks at the PNGs after each milestone, next to the reference file opened in a browser at 1280 x 800.

### Milestones

Each ends in something an agent can run and look at.

- U0, carryover and plumbing. N2 to N6 with tests; `AccountFlow`; typed `ClientState` and `CannotPlayReason`; `developer` in `Session`; `SimHost.Watch`, `Unwatch`, `SetOverlay`, `SetInfiniteMoney`; `UiState` blocks and their refresh; the inspection view ports with fixtures. Testable: EditMode.
- U1, the shell. `Client.Ui` assembly and hook, runtime `PanelSettings`, theme, tokens, fonts, scale, `StringTable` and `es.json`, `ObraIcon`, `Shadowed`, `StripeFill`, `DigitText`, the UI gallery, the shot compositing. Visible: gallery shots at four resolutions.
- U2, start and account. Login, register, the night backdrop, every start state, logout, new tower. Visible: a shot per start screen; the login round trip test.
- U3, the HUD. Top bar, speed row, skip ahead, auto pause, news line, notice queue, Avisos, toasts, dialogs, floating amounts, level ruler, soil strip and camera inset, `PointerGate`. Visible: HUD shots; the allocation test with the HUD.
- U4, building. Build bar, tools, `ToolInput`, placement check with its parity sweep, markers, demolish confirms. Visible: ghost and drag shots; building through clicks in a PlayMode test.
- U5, inspection. Unit window and fixed panel, rename, person window with portraits, Personas seguidas, elevator window, lobby window, selection arrow and path, person marks. Visible: a shot per window type on `every-unit`.
- U6, tower windows. Finanzas with loans, Mapa, Estrellas, Pronóstico, Objetivos, overlays and legend. Visible: shots of each and of each overlay.
- U7, settings and menu. Configuración, Menú, developer Debug, the keyboard map complete. Visible: menu and settings shots; settings round trip test.
- U8, sign-off. The perf passes within budget, the parity checklist walked item by item with a shot or a test for each, this document updated with measured numbers.

## Calls made by the author (user away)

These were settled by the author, not the user, and can be changed.

- UI Toolkit over uGUI (the brief's recommendation, confirmed): USS is close to the reference's CSS, layouts are text files, and it is Unity's current runtime UI; uGUI needs GameObjects and prefab or scene YAML per element.
- Spanish texts from the web's string table, same keys, instead of English: the web client has no English text, and the brief ties the language to the web client's.
- Where `ui.md` and the web code disagree, the code wins: it is what players use today, and the user asked for parity with the web client.
- Window data through a watch list filled into the render frames, not per-window queries: no allocation per refresh and one pass on the simulation thread for all windows.
- Placement check ported from the web and tested against the engine, not an engine dry run: same-frame answers, no engine change, and the web proved the parity test.
- New assembly `TowerMagnate.Client.Ui` with Unity-free logic in `Client.Core/Ui`: keeps the plain C# tests of project 3's pattern and keeps `TowerBootstrap` from naming UI types.
- Camera keeps rendering full screen with `BottomInsetPixels`, and an opaque soil strip covers the area behind the build bar: project 3 built the inset for this, and narrowing the viewport would touch zoom math, post-processing and shots.
- Scale anchored at 1.5 for 1080 lines, following the screen height in steps of 0.5, never below 1.5, times a size setting: matches the web on a 1080 screen, keeps even borders on whole pixels, keeps 7 and 8 pixel text readable.
- Fonts from committed TTF files with SDF font assets made by a batch editor script: Unity cannot import WOFF2, and USS can only refer to assets.
- Icons drawn with `Painter2D` from the web's path strings: sharp at every scale and no SVG import settings to manage without the editor.
- Hard shadows as a separate ink element behind each face: USS has no `box-shadow`.
- Pixel art in the UI at whole screen pixels per art pixel, with GPU-baked portraits: the atlases are not readable on the CPU and the people shader already tints the layers.
- The tower map drawn at the web's UI size with point filtering, accepting uneven pixel widths at scale 1.5: its cells are flat colors.
- HUD text from cached strings and per-character labels: keeps the zero-allocation gate with numbers that change many times a second at x20.
- World markers in the 3D scene, person marks as a second instanced draw of the people buffer with two free bits: they follow the camera and the interpolated people exactly, at one draw each.
- A drawn night backdrop for the login screens instead of a live scene: there is no tower before login, and the last user's tower should not show after a logout.
- Session token kept in the plain `session.json`, no DPAPI: same protection as the web cookie, and `ProtectedData` is not in .NET Standard 2.1.
- New tower deletes the local copy after the server reset and before the new start: an unuploaded local copy based on no server save would otherwise come back as the new tower.
- N3 handled by sending the running session offline instead of resuming it with a dead token: it reuses the reconnect path project 3 already tests.
- Settings in `settings.json` rather than `PlayerPrefs`: testable in plain C#, readable by agents, not in the registry.
- Always a normal window with borders that the player can resize, whose size is the resolution (the user's answer of 2026-12-04 to question 2).
- Speed keys move from `DevKeys` to the UI; the dev keys keep F1 to F8 and the console key: speed is a player control now.
- Shots composite the UI from a panel `RenderTexture`: the existing shots render the camera through `SubmitRenderRequest`, which does not include screen-space UI.
- Música window and sound settings left to project 5: they have nothing to control until audio exists.
- New Spanish texts for the desktop-only start states written in the web's voice (voseo, short sentences): the web has no equivalent for offline play, conflict files or a second computer.

## Questions only the user can answer

1. Language. The web client is Spanish only, and the brief expected English. Default chosen: ship Spanish with the web's texts; the string table can take an English file later. Should the shipped game be English instead, or offer both?
2. Display default. Default chosen: borderless window at the monitor's resolution. Would you rather start in a normal window? Answered 2026-12-04: always windowed, resolution follows the window size.
3. UI size at 4K. Default chosen: 3.0 (the same proportion of the screen as 1080 at 1.5). Some players prefer more tower and smaller UI on large monitors; the size setting goes down to 85 percent. Is that range enough?
4. Developer accounts. The web shows a "Debug" menu with infinite money to users the server flags as developers, in production. Default chosen: the same in the Unity client, in every build. Should it be limited to development builds?
5. New Spanish texts. The start-state texts in the strings table above are new. Default chosen: use them as written. Do you want to change any wording?

## Left to the builder

- The split of each milestone into tasks and commits, and test names.
- Exact USS selectors and file split, as long as tokens are defined once and used through `var(...)`.
- UXML versus C# for each piece, as long as static structure is UXML and repeated rows are pooled.
- The exact profiler markers for the UI's main-thread time, and the exact fields `LayoutSnapshot` gains for the placement check.
- Whether `DigitText` per-character labels look the same as one text run; if a font shows kerning between digits, the builder may set `letter-spacing` per child to match.
- The `tm-half-scale` overrides, if the 1080 and 1440 shots show soft odd-width borders.
- The marker shader details and the 512 instance cap if a long drag needs more.
- The google/fonts commit and the `floriankarsten/space-grotesk` tag to pin.
- Whether the decision, information and confirm dialog queue shows more than one dialog at a time (the web shows one decision at a time over others; follow `DecisionDialogs.tsx` and `InfoDialogs.tsx`).

## Parity checklist

Every feature of the web client a player uses, with where it lives in Unity and the milestone that brings it. "Project 5, done" marks the rows project 5 finished with audio. Project 5 walked every row against the web client before deleting it; the results are in `2026-12-04-unity-parity-report.md`.

| Web feature (source) | Unity screen or part | Milestone | Unity check (shot or test) |
| --- | --- | --- | --- |
| Login screen (`auth/AuthScreen.tsx`) | Login window over the night backdrop | U2 | Shot `u2-login`; `StartScreensPlayTests`, `LoginRoundTripTests` |
| Register screen and validation (`authValidation.ts`) | Register window | U2 | Shots `u2-register`, `u2-register-errors`; `AuthValidationTests` |
| Connecting message (`SessionGate`, `ConnectionOverlay`) | Connecting state | U2 | Shot `u2-connecting`; `StartFlowTests` |
| Tower loading and load failure with retry (`TowerLoader`) | Loading state; Cannot play and Failed blockers | U2 | Shots `u2-loading`, `u2-cannot-play`, `u2-failed`; `StartFlowTests` |
| Session lost on 401 (`auth.sessionClosed`) | Session lost state | U2 | Shot `u8-parity-session-lost`; `StartFlowTests`, `AccountFlowTests` |
| Tower taken over in another tab, "Jugar acá" (`PlayBlocker` takenOver) | Stale blocker | U2 | Shot `u2-stale`; `StartScreensPlayTests` |
| New game version, reload (`PlayBlocker` outdated) | Dropped: no version check on desktop | none | None (dropped) |
| Fatal error, reload (`PlayBlocker` error) | Failed blocker with Reintentar | U2 | Shot `u2-failed`; `StartFlowTests` |
| Save failing warning (`game.saveFailing`) | Red block in the top bar | U3 | Shot `u8-parity-save-failing`; `SaveCoordinatorTests` |
| Logout after the last save (`App.logout`) | Menú "Cerrar sesión" through `AccountFlow.LogoutAsync` | U2 | `AccountFlowTests`, `LoginRoundTripTests` |
| New tower with two confirms and failure dialog (`RestartTowerDialogs`) | Menú "Empezar una torre nueva" | U2 | Shot `u2-new-tower`; `AccountFlowTests`, `StartFlowTests` |
| Viewport too small (`ui.viewportTooSmall`) | Window too small state (`ui.windowTooSmall`) | U3 | Shot `u1-too-small`; `UiScaleTests` |
| Logo block and Menú (`menu/GameMenu.tsx`) | Top bar logo, Menú list | U3, U7 | Shots `u3-topbar-menu`, `u7-menu` |
| Date and time block with weekend tag (`StatusPanel`) | Date block with `DigitText` | U3 | Shots `u3-topbar-720` to `u3-topbar-2160`; `DigitTextTests` |
| Money block, negative and infinite (`StatusPanel`) | Money block | U3 | Shots `u3-topbar-1080`, `u6-finance`; `UiFormatTests` |
| Population block | Population block | U3 | Shot `u3-topbar-1080`; `UiStateTests` |
| Stars block with next-star bar and tooltip | Stars block | U3 | Shots `u3-topbar-1080`, `u6-stars`; `StarsModelTests` |
| Weather block | Weather block | U3 | Shot `u3-topbar-1080`; `WeatherModelTests` |
| Overlay selector, 6 overlays, Shift+1 to 6 (`OverlaySelector`) | Overlay selector | U6 | Shots `u6-overlay-evaluation` to `u6-overlay-dirt`; `OverlaySelectorTests`, `ShortcutKeysTests` |
| Overlay legend (`OverlayLegend`) | Legend | U6 | Shots `u6-overlay-*`; `OverlayModelTests` |
| Evaluation, price and hotel checkers (`overlayChecker.ts`, `overlayColors.ts`) | `SetOverlay` and chunk checker colors | U6 | Shots `u6-overlay-evaluation`, `u6-overlay-price`, `u6-overlay-hotel`; `OverlayPlayTests` |
| Noise and dirt heat maps (`heatLayer.ts`) | Existing heat overlay, now from `SetOverlay` | U6 | Shots `u6-overlay-noise`, `u6-overlay-dirt`; `HeatOverlayTests` |
| Window buttons Mapa, Objetivos, Seguidos, Avisos with unread badge | Window buttons | U3 | Shots `u3-topbar-1080`, `u3-avisos`; `NoticeQueueTests` |
| Música button and window (`music/MusicWindow.tsx`) | Música button in the top bar, the Música window and `Ui/Audio/MusicPlayer` | Project 5, done | Shot `p5-music`; `MusicWindowPlayTests`, `MusicPlaylistTests` |
| Window buttons moving into the Menú when narrow (`statusLayout.ts`) | Same rule | U3 | Shot `u3-topbar-720`; `StatusLayoutTests` |
| Speed controls, keys 1 to 5 and Space, remembered (`speed/*`) | Speed row, `settings.json` | U3 | Shot `u3-speed`; `SpeedRowTests`, `GameSpeedsTests`, `ClientSettingsTests` |
| Skip ahead (`SkipAheadButton`, `useSkipAhead`) | Skip-ahead button and list | U3 | Shot `u3-speed-skip`; `SkipAheadTests` |
| Auto pause settings (`AutoPausePanel`, `useAutoPause`) | Menú "Pausa automática" | U3, U7 | Shot `u7-menu`; `AutoPauseTests` |
| Fixed tools Lupa, Topadora, Manito, keys L, T, H (`Toolbar`) | Build bar fixed tools | U4 | Shot `u4-buildbar-structure`; `ShortcutKeysTests`, `ToolbarModelTests` |
| Category tabs, tool tiles, locks, tooltips, detail box (`Toolbar`, `toolbarModel.ts`) | Build bar | U4 | Shots `u4-buildbar-structure`, `u4-buildbar-services`, `u4-buildbar-unlocked`, `u4-buildbar-720`; `ToolbarModelTests`. Project 5 hides the locked tools (`ToolbarModelTests.UnlockedLeavesOutLockedTools`) |
| Lobby height choice and notes | Detail box and note | U4 | Shot `u4-buildbar-structure`; `ToolbarModelTests`, `BuildPlanTests` |
| Zoom buttons | Build bar zoom | U4 | Shot `u4-buildbar-structure`; `TowerCameraTests` |
| Ghost, cost label, green and red pre-check (`placementCheck.ts`, `placementPreview.ts`, `ghostLayer.ts`) | `PlacementCheck`, `MarkerRenderer`, cost label | U4 | Shots `u4-ghost-green`, `u4-ghost-red`, `u4-ghost-rain`, `u4-ghost-heat`; `PlacementCheckTests`, `PlacementParityTests` |
| Floor and lobby drags, unit drag building, shaft drag, transports (`bindBuildInput.ts`) | `ToolInput` and build plans | U4 | Shots `u4-drag-floor`, `u4-drag-shaft`, `u4-drag-shaft-refused`; `BuildInputTests`, `BuildPlanTests`, `ToolInputPlayTests` |
| Manito shaft resize (`grabShaft`) | Manito tool | U4 | `BuildPlanTests`, `ToolInputPlayTests` |
| Topadora outline, runs, confirms (`bindDemolishInput.ts`, `DemolishConfirm`) | Topadora tool and confirm dialogs | U4 | Shots `u4-bulldozer`, `u4-confirm-shaft`; `DemolishInputTests`, `DemolishPlanTests` (dialogs buyBackCondo, buyBackCondos, demolishExpensive, demolishShaft, demolishUnits, demolishRented, demolishRentedUnits, demolishLastCar) |
| Hover cell frame and inspect hover frame | `MarkerRenderer` | U4 | `MarkerBuilderTests`, `MarkerRendererTests` |
| Build feedback: floating cost and refund (`BuildFeedback`) | Floating amounts | U3, U4 | `ToolInputPlayTests`, `UiEpochPlayTests` |
| Income floaters over units (`IncomeFloaters`) | Floating amounts | U3 | `IncomeEventsTests`, `ToolInputPlayTests` |
| Rejection toasts (`Toasts`) | Toasts | U3 | Shot `u4-toast`; `ToolInputPlayTests` |
| Level ruler, both edges (`LevelRuler`) | Level ruler | U3 | Shot `u3-hud-1080`; `UiLayoutTests` |
| Lupa name tooltip after 0.5 s | Hover tooltip | U5 | `UiLayoutTests`, `BuildInputTests` |
| Unit window and fixed panel with every row and control (`unit/*`) | Unit window, fixed panel | U5 | Shots `u5-unit-office`, `u5-unit-condo`, `u5-unit-hotel`, `u5-unit-restaurant`, `u5-unit-cinema`, `u5-unit-site`, `u5-unit-fixed`; `UnitWindowModelTests`, `UnitWindowPlayTests` |
| Rename window | Rename window | U5 | Shot `u5-rename`; `UnitWindowPlayTests` |
| Evaluation reasons tooltip | Unit window tooltip | U5 | `UnitWindowModelTests`, `UnitWindowPlayTests` |
| Price tiles with fair price | Unit window | U5 | Shots `u5-unit-condo`, `u5-unit-hotel`; `UnitWindowModelTests` |
| People row with portraits (`PeopleRow`) | Unit window with baked portraits | U5 | Shots `u5-unit-people`, `u5-unit-people-2160`; `PortraitBakerTests` |
| Customers-per-hour chart (`VenueChartView`) | `Sparkline` element in the unit window | U5 | Shot `u5-unit-restaurant`; `UnitWindowModelTests` |
| Listed toggle, site priority, venue hours, upgrades, buyback, film change | Unit window | U5 | Shots `u5-unit-office`, `u5-unit-cinema`, `u5-unit-site`; `UnitWindowModelTests`, `UnitWindowPlayTests` |
| Person window with stress, reasons, home, vehicle, Seguir, Centrar (`person/*`) | Person window | U5 | Shots `u5-person`, `u5-person-2160`; `PersonWindowModelTests`, `PersonWindowPlayTests` |
| Selection arrow and trip path (`selectionMarker.ts`) | `MarkerRenderer` | U5 | Shot `u5-selection`; `SelectionMarkerPresenterTests` |
| Followed marker (`followedMarker.ts`) | `PersonMarkRenderer` bit 14 | U5 | Shot `u5-marks`; `PersonMarkRendererTests` |
| Request balloons (`requestBalloons.ts`) | `PersonMarkRenderer` bit 15 | U5 | Shot `u5-marks`; `PersonMarkRendererTests` |
| Personas seguidas window (`FollowedWindow`) | Personas seguidas window | U5 | Shots `u5-followed`, `u5-followed-2160`; `InspectionWatchTests` |
| Elevator window: tabs, draft, apply, enable, delete (`elevator/*`) | Elevator window | U5 | Shots `u5-elevator-route`, `u5-elevator-cars`, `u5-elevator-schedule`; `ElevatorDraftTests`, `ScheduleDraftTests`, `ElevatorWindowPlayTests` |
| Lobby window with upgrades (`LobbyWindows`) | Lobby window | U5 | Shot `u5-lobby`; `TowerWindowsPlayTests` |
| Finance window with weeks table and loans (`finance/*`) | Finanzas window | U6 | Shots `u6-finance`, `u6-finance-map`; `FinanceTableTests` |
| Tower map window (`TowerMapWindow`) | Mapa de la torre | U6 | Shots `u6-map`, `u6-finance-map`; `TowerMapPixelsTests` |
| Stars window (`stars/*`) | Estrellas window | U6 | Shots `u6-stars`, `u6-stars-top`; `StarsModelTests` |
| Weather forecast window (`weather/*`) | Pronóstico window | U6 | Shot `u6-forecast`; `WeatherModelTests` |
| Goals window (`goals/*`) | Objetivos window | U6 | Shot `u6-goals`; `GoalsModelTests` |
| News line with queue, alerts, slide (`NewsLine`, `noticeModel.ts`) | News line, `NoticeQueue` | U3 | Shots `u3-news`, `u3-news-alert`; `NoticeQueueTests`, `NoticeTextTests` |
| Avisos window with "Ver" (`AvisosWindow`) | Avisos window | U3 | Shot `u3-avisos`; `NoticeQueueTests` |
| Decision dialogs bomb and fire (`DecisionDialogs`) | Decision dialogs | U3 | Shots `u3-dialog-bomb`, `u3-dialog-fire`; `DecisionModelTests`, `EventDialogsPlayTests` |
| Information dialogs: stars, tower rank, welcome, pending stars (`InfoDialogs`) | Information dialogs | U3 | Shots `u3-dialog-stars`, `u3-dialog-rank`, `u3-dialog-welcome`; `InfoDialogModelTests` |
| Window kit: drag, clamp, z-order, limits, remembered positions (`kit/Window`, `windowStack.ts`) | `WindowStack` and window frame | U3 | Shot `u1-windows`; `WindowStackTests`, `WindowHostTests` |
| Kit controls and focus (`kit/*`) | USS control classes, UI gallery | U1 | Shots `u1-gallery-720` to `u1-gallery-2160`; `UiAssetsTests` |
| Keyboard: Esc chain, M, F, shortcuts blocked in fields (`keys.ts`, `input/keyboard.ts`) | `ShortcutMap` | U3, U7 | `ShortcutKeysTests`, `WindowHostTests` |
| Camera keys and mouse (`cameraInput.ts`) | Existing `CameraInput`, plus `PointerBlocked` | U3 | `CameraInputTests`, `CameraInputPlayTests` |
| Developer menu with infinite money (`developer/*`) | Menú "Debug" for developer accounts | U7 | Shot `u7-menu-debug`; `SettingsPlayTests` |
| Sound on and off, effects and music volume in the Menú (`soundSettings.ts`, `musicSettings.ts`) | Sound rows first in the Menú | Project 5, done | Shot `p5-menu-sound`; `MusicWindowPlayTests` (`SoundRowsAreFirstInTheMenu`, `SoundOffDisablesMenuSlidersOnly`, `VolumeSyncsBetweenMenuAndWindow`), `ClientSettingsTests` |
| UI click sound and event sounds (`useSfx`) | `Core/Audio` cues and triggers, played by `Ui/Audio/AudioDirector` | Project 5, done | `SfxTriggersTests`, `SfxCuesTests`, `SfxGainTests`, `AudioManifestTests`, `AudioPlayTests` |
| Graphics loading message (`StageHost`) | Loading state | U2 | Shot `u2-loading`; `StartFlowTests` |
| Development stats line (`ui.stage.stats`) | Existing debug overlay, shown while the console is open | done in project 3 | `ConsoleParserTests` (project 3) |
| UI kit demo page (`kit.html`) | UI gallery dev screen | U1 | Shots `u1-gallery-720` to `u1-gallery-2160` |
