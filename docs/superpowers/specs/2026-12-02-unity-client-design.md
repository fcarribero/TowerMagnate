# Unity port, project 3: client host and 3D scene

Date: 2 December 2026. Project 3 of `2026-12-02-unity-port-design.md`, which is the binding frame: Windows PC only, all simulation in the client, a lateral view of a 3D scene through a near-orthographic camera, each unit a 3D box, people and props as flat quads with the existing 2D sprites, 3D elevators, URP with HDR, bloom and depth of field. The save API it talks to is `2026-12-02-unity-server-design.md` (project 2). The in-game UI, toolbar, panels and login screens are project 4.

## Intent

A Unity application that loads a tower, runs the C# engine on its own thread at the five game speeds, draws the tower as a 3D diorama seen from the side with the art the web client draws today, and saves the tower to the server through the v2 routes. A player can watch a 15,000-person tower at the top speed while panning and zooming without a hitch. Building and other player actions go through a developer console until project 4 brings the real tools.

## Goals

- A Unity 6000.6.3f1 project in `apps/unity` with URP, a Windows 64-bit Mono player, and tests that an agent can run from the command line.
- A host that owns the engine state on one simulation thread, keeps the game clock, applies player commands, and hands the render side what it draws without locks on the main thread.
- A 3D scene with the same content the web client draws: sky, city, structure, lobbies, units and their interiors, transports, shafts, elevator cars, people, events and weather, with day and night.
- A camera with pan and the four zoom stops of the web client, and post-processing (bloom, depth of field focused on the tower front).
- Load, autosave and quit save through `/api/v2/tower`, with a local copy so a dropped connection does not lose play.
- The open items of project 1 closed first (see M0).
- Batch-mode screenshots and a performance report, so an unattended agent can check what the game looks like and how fast it runs.

## Non-goals

- The real UI: toolbar, status bar, windows, panels, notices, the build ghost, selection markers, tooltips, login and account screens. Project 4.
- Audio and music. Project 5.
- Feature parity sign-off and removal of the web client. Project 5.
- New art. The scene uses the atlases `pnpm art:build` makes today. A sprite that does not exist yet is drawn as a flat colored face, not painted for this project.
- Mouse building tools. Project 3 builds through console commands only.
- Shadows cast by the sun, reflections, and per-room real-time lights.
- Other platforms, IL2CPP as the shipping backend (see "Scripting backend"), and the arbiter.

## Anti-goals

- The main thread waiting on the simulation thread, or the simulation thread waiting on the main thread.
- Any engine call from the main thread. The engine state belongs to the simulation thread alone.
- Managed allocations on the main thread in a steady frame.
- One GameObject per person, prop or unit.
- People drawn into prop or unit art. Beds and desks stay empty; people appear only as the game's real people (user rule from 19 November 2026).
- Game rules in the client. Anything that decides an outcome lives in the engine.

## Starting point

What the web client does today, which the Unity client follows unless this document says otherwise.

- Art is pixel art at 8 pixels per column and 32 pixels per floor (`tools/art/metrics.json`). The tower is 375 columns wide and spans levels -10 to 104 with no level 0. `pnpm art:build` writes 32 atlases (`assets/atlases/<name>.png` and `.json`, TexturePacker-style frames, not in git) and the id list `atlasManifest.ts`. Sprite ids are `<atlas>/<subject>/<state>[_<frame>]`, with `_day` and `_night` variants for units and structure.
- The stage draws, back to front: sky (gradient by altitude, stars, sun, moon, clouds, hills, skyline, rain and overcast), structure (floor walls, slabs, edges, basement, bedrock, lobbies with doors and seeded props and pictures, roof, parapet, rooftop props), units (the sprite, or a bare room plus seeded furniture from `render/interior`, construction stages, no-access sign, for-rent and for-sale tape, garbage bags, overlay checker), shafts, front units (stairs and escalators), people, cars with their riders, the heat overlay, event effects (fire, smoke, bomb, helicopter, roaches, wedding, Santa), the build ghost, selection markers and request balloons.
- A person is five stacked layers of one 8 by 16 frame (pants, shirt, skin, hair, fixed parts), each tinted from a look worked out from the person id (`personLook.ts`), with `stand`, `walk_01..02` and `idle_01..02` frames. People inside their unit move on a client-side animation (`insideMotion.ts`); people on stairs and escalators follow their flight progress (`flightMotion.ts`).
- Time of day comes from the step: 8,640 steps a day, night from 20:00 to 06:00, sky keys at 4, 6, 8, 17, 19 and 21 hours (`timeOfDay.ts`). Weather is the engine's `sunny`, `cloudy` or `rain`.
- The clock: at speed 1 one game minute lasts one real second, so 6 steps a second. The speeds are x1, x2, x5, x10 and x20 on keys 1 to 5, so speed 5 is 120 steps a second. A catch-up is capped at 120 real seconds. The clock holds while `starsPending` is set.
- The host (`packages/host`) steps the state, applies queued commands in a zero-step `step` call, builds view snapshots (`views/snapshot.ts`: units, shafts, cars, people in the viewport, events), autosaves every 30 seconds and 5 seconds after a change, retries at 5, 15, 30 and 60 seconds, and stops on a stale play token.
- The camera has zoom stops 1 to 4 (screen pixels per art pixel), middle-button drag, wheel, arrows and WASD to pan, Ctrl+wheel and +/- to zoom, and starts with two basement floors in view.

What the C# engine offers (`packages/engine-cs`): `EngineApi.NewTower(seed)`, `Step(state, commands, steps)` that mutates the state in place, typed commands with a JSON converter, `ToGzip` and `FromGzip`, `HashState`, and every module public (people views, trek phases, outfits, weather, event views). The person pool is struct-of-arrays, dense and in id order. A step costs 2.66 ms median on a Ryzen 7 5800X under CoreCLR for 15,000 people and allocates about 116 KB; the once-a-day step spikes to 140-220 ms; a player command costs about 4.6 ms because it runs on a clone.

## Project location and setup

- `apps/unity`, Unity 6000.6.3f1, created as an empty project with the packages below and set up from code (see "Calls made by the author"). Build target Windows x86-64, Direct3D 11, linear color space, API compatibility level .NET Standard 2.1.
- Packages: Universal RP (the version bound to the editor), Input System, Test Framework, and `com.unity.nuget.newtonsoft-json` 3.2.1 for the engine's Newtonsoft dependency, as `unity-check` uses today. Burst, Collections and Mathematics only if a milestone shows a need.
- Code lives under `Assets/TowerMagnate/` in four assembly definitions:
  - `TowerMagnate.Client.Core`: host, clock, command queue, render frames, view building, person looks, save client. `noEngineReferences: true`, so it cannot touch `UnityEngine` and its tests are plain C#.
  - `TowerMagnate.Client.Scene`: MonoBehaviours, renderers, shaders' C# side, camera, atlas loading.
  - `TowerMagnate.Client.Dev`: console, debug overlay, screenshot and performance runners. Compiled only in the editor and development builds (`defineConstraints`).
  - `TowerMagnate.Client.Tests.EditMode` and `TowerMagnate.Client.Tests.PlayMode`.
- One scene, `Assets/TowerMagnate/Scenes/Tower.unity`, with a bootstrap object. Everything else is created from code, so an agent changes text files, not scene YAML.
- Shaders are hand-written HLSL `.shader` files for URP, not Shader Graph assets, for the same reason.
- `.gitignore` in `apps/unity`: `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Build/`, `Shots/`, `Perf/`, the copied engine DLL and the copied art.

## Getting the engine and the art into Unity

`scripts/unity/sync.ps1` does both, in the style of `scripts/engine-cs/unity-check.ps1`:

1. `dotnet build` of `TowerMagnate.Engine` in Release, then copies `TowerMagnate.Engine.dll` and its `.pdb` to `apps/unity/Assets/Plugins/TowerMagnate.Engine/`. The folder's `.meta` files are committed with fixed GUIDs and plugin settings (editor and Windows 64-bit); the DLL itself is ignored.
2. Writes `engine.stamp` next to it: the git commit and a hash of `packages/engine-cs/src/**/*.cs`. An editor script compares the stamp with the sources on domain reload and logs an error when they differ, so a stale DLL is never tested by mistake.
3. Runs `pnpm art:build` and copies `assets/atlases/*.png` and `*.json` to `apps/unity/Assets/StreamingAssets/Art/`.
4. Copies the dev towers to `Assets/StreamingAssets/DevTowers/`: the fixture states in `packages/engine-cs/fixtures/states/` and `full-15k.tmsave`, the generated 15,000-person tower, written by a new `--write-full-tower <path>` option of the engine bench.

Every test, screenshot and performance script calls `sync.ps1` first.

Atlases load at startup from StreamingAssets with `Texture2D.LoadImage`: sRGB, bilinear filter with texel snapping in the shader (see "Camera"), clamp, no mipmaps, then made non-readable. The JSON frames become an in-memory table from sprite id to a UV rectangle and pixel size. Unity `Sprite` objects are not created. Loading the art at runtime means the copied files need no `.meta` files and no import settings, and their GUIDs cannot drift between clones.

## Host architecture

### Threads

- Main thread: input, camera, reading the newest render frame, uploading GPU buffers, drawing.
- Simulation thread: one dedicated `System.Threading.Thread` (background, normal priority) that owns the `TowerState`. It is the only code that calls the engine, including `HashState`, view building and the clone for saving.
- Save worker: a `Task` that turns a cloned state into gzip and talks HTTP. It never sees the live state.

The engine's static memos (heat, comfort and the like) assume one thread at a time. One simulation thread keeps that true. Serializing a clone on the save worker while the simulation thread steps the live state runs engine code on two threads at once; M0 confirms that serialization reads no shared mutable static. If it does, serialization moves to the simulation thread and only gzip and HTTP stay on the worker.

### Clock

The clock lives in the host, not the engine, and uses `Stopwatch`:

- `targetStep = anchorStep + floor(elapsedRealSeconds * 6 * multiplier)`, with multipliers 1, 2, 5, 10 and 20 for speeds 1 to 5 and 0 for pause. Changing the speed re-anchors.
- A gap longer than 120 real seconds (a sleeping PC, a debugger break) counts as a pause, as `MAX_CATCH_UP_MS` does today.
- The clock holds while `starsPending` is set, and re-anchors when the stars are accepted.
- The simulation thread loop: drain the command queue; if `state.Step < targetStep`, run one step with `EngineApi.Step(state, commands, 1)`; publish a render frame when the main thread has taken the last one; otherwise sleep until the next step is due (a `ManualResetEventSlim` wait with a timeout, so a command or speed change wakes it early).
- When the simulation cannot keep up (the daily step, a slow PC), it runs steps back to back and the game runs slower than the nominal speed. The render side never waits. The debug overlay shows the lag in steps.

### Commands

- The main thread calls `host.Submit(Command command, Action<CommandResult> onResult)`. The host gives the command an id (`c1`, `c2`, ...) and puts it on a `ConcurrentQueue`.
- The simulation thread drains the queue before each step and applies the drained commands in one `EngineApi.Step(state, commands, 0)` call, then steps. Results and the events of every step go into a second `ConcurrentQueue` that the main thread drains once per frame, where it calls `onResult`.
- Every applied command is logged with the step it ran at, in memory, so a later arbiter has something to read. Saving this log is out of scope.
- Host-only developer settings that the web runner has today, such as infinite money (`topUpMoney` with `MONEY_CAP`), are applied by the host between steps, as the web runner does.
- Queries the UI will need (inspect a unit, list followed people) go through the same queue as requests that run on the simulation thread and answer on the main thread. Project 3 builds the mechanism and one query (the debug overlay's population and money); project 4 adds the rest.

### Render frames

The main thread must not copy 15,000 people a frame and must not read the live state. The simulation thread writes what is drawn into a render frame, and the frames pass through a triple buffer:

- Three preallocated `RenderFrame` objects. The simulation thread fills the back one and swaps it with the ready one with `Interlocked.Exchange`; the main thread swaps the ready one with its front one when the "new" flag is set. No locks, and each side always has a whole frame.
- Arrays inside a frame grow by doubling on the simulation thread only, when a tower grows past their size. Nothing else allocates.
- The simulation thread publishes only after the main thread took the previous frame, so every published frame is drawn and the "from" positions below are always the ones on screen.

A render frame holds:

- `step`, the step of the previous published frame, time of day and sky phase inputs, weather, the stars-pending flag, money and population for the overlay.
- People: one 32-byte record per person in the tower (outside the tower and asleep left out, as `peopleViews` does): from and to position in world units, facing, mode (walk, wait, stairs, ride, inside), stress tint, carrying, uniform, flight progress, the index of the person's look, and the id. Copying all people costs about 15,000 records per publish, well under a millisecond on the simulation thread, and lets the camera move between publishes without asking the simulation for a new viewport. The previous position comes from a merge with the last published frame by person id, which is linear because the pool is dense and in id order.
- Cars: shaft, from and to position, door state, load.
- Active events: fire spans and effect drawings, as `eventPlan.ts` builds them.
- A layout reference, the drawn chunks and a unit-state version (below).

Layout (structure rows, lobby heights, units, sites, transports, shafts) changes only on build and demolish commands, construction progress and layout events. The simulation thread builds a new immutable `LayoutSnapshot` when the layout version changes, as the web runner's `layoutVersion` does, and the frame carries a reference to it. That allocation is rare and accepted. Unit visual state (day or night variant, occupied, people inside, sleepers, construction percent, no access, for rent or sale, garbage, interior state) is rebuilt at most once per game minute and on layout change. The simulation thread draws the changed units into the chunks it rebuilds, so the frame carries the chunks and the unit-state version, not a list of the units whose state changed. Only the tests read the version.

Person looks are computed once per person on the simulation thread, the first time a person id is seen, by a C# port of `personLook.ts`, and stored in a look table that the frame indexes. The look table is uploaded to the GPU only when it changes.

The view building is a C# port of the parts of `packages/host/src/views/snapshot.ts` the scene draws (`peopleViews`, `standsStill`, `modeOfPhase`, `flightOf`, `stressLevel`, `unitView`, `siteView`, `structureRows`, `shaftView`, `carViews`), in `Client.Core`, with its tests ported too.

### Interpolation

The render side draws one publish behind the simulation, as the web client draws one delta behind. Each frame, the main thread computes a render step from the clock, moved back by the lag the taken frame was published with (so while the simulation runs behind the clock, the render step follows the published frames instead of running ahead to each new step and waiting there), and turns it into `t = (renderStep - fromStep) / (step - fromStep)`, clamped to 0..1, and sets it as a shader global. People and cars lerp from their from position to their to position in the vertex shader. The render step never goes backwards. After a stall (the daily step) the render step eases forward over a few frames instead of jumping; a gap of more than 6 steps times the speed snaps, as `CAR_SNAP_GAP_STEPS` does today.

Animation that does not come from the simulation (walk and idle frames, people moving inside units, cloud drift, event loops) runs on an animation clock that runs at the game speed and stops when paused, like `animationClock.ts`. Inside-unit motion is a port of `insideMotion.ts` evaluated in the people vertex shader from the person id and the animation clock, so it costs nothing on the CPU. If the port does not fit in a shader, it moves to a Burst job; it never runs per person in managed code on the main thread.

### Saves

The client talks to the server with `System.Net.Http.HttpClient` from `Client.Core`, so the whole save flow is testable without Unity through a fake handler.

- Server address: `TM_SERVER_URL` from the environment, then `StreamingAssets/server.json`, then `http://localhost:4101` in the editor and development builds. 4101 is where `pnpm stack` publishes the server (`PORT_BASE + 1`, mapped to the container's port 3000), so the default reaches the local stack. The production address is project 5 work.
- Session: project 3 logs in through the console (`login <user> <password>`), with `POST /api/auth/login` and `x-session-mode: token`, or reads `TM_SESSION_TOKEN`. The token is kept in `Application.persistentDataPath/session.json`. Project 4 adds the login screen and may wrap the file with DPAPI.
- Start: `POST /api/v2/tower/play` gives the play token, the seed and the save details. With a save, `GET /api/v2/tower/save` and `EngineApi.FromGzip` on the simulation thread before the clock starts, with a loading message on screen. Without one, `EngineApi.NewTower(seed)`.
- Upload: the simulation thread clones the state between two steps (`TowerState.Clone`, about 5 ms on CoreCLR) and hands the clone to the save worker, which runs `EngineApi.ToGzip` and `PUT /api/v2/tower/save` with `x-play-token` and `x-save-schema-version: 1`. One upload in flight at a time; a save that comes due meanwhile waits for it and then sends the newest state.
- Schedule, as the web `SaveScheduler`: every 30 seconds of real time while running, 5 seconds after an accepted command, retries at 5, 15, 30 and 60 seconds (the last repeats), "saving is failing" after 120 seconds. On quit, one last save with a 5 second limit.
- 409 `staleToken`: the tower was opened on another machine. The clock stops, saving stops, and the screen says so. 401: saving stops and the console asks for a login. 413 and 400 are logged as errors and kept in the local copy.
- Local copy: each save is also written to `persistentDataPath/towers/<userId>/latest.tmsave` with a small JSON beside it (step, local time, the server `savedAt` it was based on, uploaded or not), written to a temporary file and renamed so a crash never leaves half a file.
- Offline: when the server cannot be reached at start and a local copy exists for the remembered user, the client plays from the local copy and keeps retrying. When the server answers again, the client calls `play` for a new token, compares the server's latest `savedAt` with the one the local copy was based on, and uploads the local copy if they match. If the server has a newer save, the server copy wins, the local one is kept as `conflict-<time>.tmsave`, and a message says so. A first start with no server and no local copy cannot play, because the server picks the seed.
- Dev towers (scenarios, the 15k tower) run in a local-only session that never uploads and never touches the local copy.

## Scene composition

### Coordinates

One world unit is one grid column, 8 art pixels. A floor is 4 units tall, so one art pixel is 0.125 units.

- `x = column`, from 0 at the left edge to 375 at the right.
- `y = (levelIndex - 10) * 4`, where `levelIndex` is the web's dense index (0 for level -10, no level 0). The floor of level 1 is at `y = 0`, level 104's floor at 412, and level -10's floor at -40.
- `z` grows away from the camera. The tower front is the plane `z = 0`.

`Client.Core` has the mapping functions both ways and the cell under a screen point (a ray against `z = 0`), for project 4's tools.

### Depth layers

| Layer | z (units) | What |
| --- | --- | --- |
| Overlays | -1.0 | Heat overlay, unit overlay checker, the cell pick marker of the console. Project 4 adds ghost and selection here. |
| Front effects | -0.6 | Fire fronts, smoke, bomb blasts, water, wedding petals and bells. The helicopter flies at -0.65. |
| Corridor people | -0.4 | People walking, waiting and on stairs, and their balloons later. |
| Front transports | -0.2 | Stairs and escalators. |
| Tower front | 0 | Slab edges, columns, exterior edges, lobby doors, unit signs and tapes, garbage bags. |
| People inside | 1.0 | People inside their unit or lobby. |
| Furniture | 1.5 to 2.5 | Seeded interior props, lobby furniture, rooftop props, each at a depth from its prop kind. |
| Wall props | 2.9 | Pictures, notice boards, curtains, wall clocks. |
| Back wall | 3.0 | The unit, lobby, floor and shaft sprites. |
| Elevator cars | 0.5 to 2.5 | Car boxes inside the shafts, riders at 1.5, door leaves at 0.5. |
| City | 120, 250, 450 | Three skyline planes, darker and bluer with distance. |
| Hills | 900 | Hills strip. |
| Clouds, sun, moon, stars | 1,500 to 2,500 | Sky objects. |
| Sky | camera-locked | Gradient background. |

Everything nearer than `z = 3` uses alpha clip and writes depth, so nothing in the tower needs sorting and depth of field reads a correct depth for every pixel.

### Structure

Each built level row becomes the web's structure pieces turned into geometry: a floor slab box (3 art pixels thick, from `z = 0` to `z = 3`) under each built run, the floor wall sprite on the back wall where no unit covers it, left and right edge walls as boxes, the roof slab and parapet at the top, basement walls and bedrock below ground. The ground is a plane at `y = 0` in front of the tower (a sidewalk strip to `z = -8`) and behind it (under the city), cut away where basements are so they stay visible as a cross-section. Lobbies (main and sky lobbies, heights 1 to 3) are rooms like units: back wall sprite, door sprites at the ends at `z = 0`, seeded furniture and pictures from a port of `lobbyPlan.ts`. Rooftop props come from a port of `rooftopPlan.ts`. Planning is a port of `structurePlan.ts`; the pieces it returns become instances in the batches below.

### Units

A unit is an open-front box: back wall, side walls, floor and ceiling, from `z = 0` to `z = 3`, sized by its catalog footprint. The back wall carries the unit sprite (for units with seeded interiors, the bare room, as today). The open front is what lets the player see inside, the way the web's cut view does. The side walls and ceiling take a flat color from the sprite's edge pixels, so a room reads as one object.

- Day and night: the shader blends the `_day` and `_night` sprites with a global night weight from the sky phase. Lit pixels of the night sprite (windows, lamps) also go to emission with an intensity above 1, so bloom picks them up at night.
- Underground units use the `-underground` sprites, as `UNDERGROUND_ART` does.
- Construction sites use the construction stage sprites on the back wall and a scaffold quad at the front, from ports of `constructionStages.ts` and `constructionReveal.ts`.
- Seeded interiors: a port of `render/interior` (the specs, the layout and the views, about 3,000 lines of TypeScript without tests) places props as quads at their depth layer, with the same seeds, so a room has the same furniture as in the web client. Curtains and the room shade become quads and a back-wall tint. No prop shows a person.
- Signs and tapes (no access, for rent, for sale), garbage bags and the overlay checker are quads at the tower front.
- Units with no sprite yet are boxes in a flat color from the unit category.

Drawing: there is no GameObject per unit or prop. Boxes and quads are instances in GPU buffers drawn with `Graphics.RenderMeshIndirect`, one draw per material and atlas, per chunk of 8 levels. A chunk's buffers are rebuilt when the layout or unit state of its levels changes, so a build command touches one or two chunks. Culling is per chunk against the camera frustum.

### Transports and elevators

- Stairs and escalators are front quads with their sprites at `z = -0.2`.
- A shaft is a box from its bottom to its top level, 4 columns wide (6 for express), from `z = 0` to `z = 3`. The back wall uses the shaft body sprites as `elevatorPlan.ts` picks them (brick where nothing is built behind, open at a stop with structure behind it), with hall door frames at stops, the machine room above the top and the pit below the bottom.
- A car is a 3D box (32 by 32 art pixels, 48 by 32 for express) between `z = 0.5` and `z = 2.5`, with the car sprite on its back and side faces and two door leaf quads at its front that slide open at stops. Riders stand at `z = 1.5` inside the car, spaced as `elevatorPlan.ts` spaces them. Cars and riders lerp with the same `t`, so riders never drift off the car floor.

### People

All people are drawn in one instanced draw: a quad mesh and a `GraphicsBuffer` of the 32-byte person records, with `Graphics.RenderMeshIndirect`. The vertex shader lerps the position, picks the depth from the mode (corridor, inside, rider), applies the look's height and width scale with the feet as the anchor, and adds inside-unit motion. The fragment shader samples the five layers of the person's frame from the people atlas, tints four of them with the look's colors, stacks them, and alpha-clips. The frame comes from mode, facing and the animation clock (walk frames while moving, idle frames with a per-person phase, stand otherwise). Wedding guests get the warm tint and stressed people the stress tint, as `peopleLayer.ts` does.

The buffer is uploaded once per published frame (about 480 KB for 15,000 people), not per rendered frame. A rendered frame only changes the `t` global and the animation clock.

### Sky, city and lighting

- Sky: a camera-locked background shader. The color of each pixel is `SKY_STOPS` at the altitude where its view ray crosses `z = 0`, blended between the from and to looks of the sky phase, so the sky matches the web client's by altitude. Stars (700, fixed seed) fade in at night.
- Sun and moon: quads on the far sky layer, positioned by hour.
- Clouds: `cloud-a` and `cloud-b` quads, scattered as `makeClouds` does, drifting with the animation clock, tinted by phase.
- City: hills and three skyline planes tiled from the `skyline` strips, each with a different offset, scaled so the strip reads at the same art size, tinted toward the sky color with distance. The parallax between them and the tower gives the depth; depth of field blurs them.
- Light: one directional light from the front left, whose color and intensity follow the sky keys (full white at day so the back wall shows the art's own colors at noon, orange at dusk, low blue at night), plus ambient from the sky color. Faces lit head-on get exactly the art's colors at noon; side walls and ceilings come out darker, which is where the 3D reads.
- Camera-facing faces (back walls and what is drawn on them, props, people and car fronts) keep the art's own colors at every phase, with only a mild tint from the key color: the key brought to full brightness and mixed toward white until every channel is at least 0.85 (`LightKeys.BackWallTint`). The night sprites already carry the night's darkening, as the web draws them unlit, so the key's night intensity on top made them unreadable. The phase key's intensity and color act on side faces, slab undersides and the diffuse term.
- Night: unit emission from the night sprites (above), lobby lights, and the bloom.
- Weather: as on the web, `cloudy` only brings the full cloud cover (sunny clears it). The overcast tint and alpha over the sky and the light, the gray of the clouds and the dimming of the stars and the moon come from the rain alone. An earlier version of this line gave `cloudy` the overcast, which the web does not do. `rain` also adds two scrolling rain sheets, one in front of the tower at `z = -20` and one behind at `z = 60`, with the web's slant and fade times. Transitions ease over the web's 6 and 14 seconds of game time.
- Events: fire, smoke, bomb, roaches, helicopter, Santa and wedding effects are animated quads from a port of `eventPlan.ts`, at the front effects layer. The helicopter flies in the tower plane at `z = -0.65`, just in front of the other effects, one floor over the fire it waters, as `eventLayer.ts` places it; on the sky layer the tower hid it. Santa flies on the sky layer (`z = 1500`) above the tower top.

## Camera

- Perspective with a fixed vertical field of view of 10 degrees. Zoom moves the camera along `z` (a dolly), never the field of view, so the tower front keeps the same perspective at every zoom and the depth of field focus is the camera distance.
- Zoom stops 1, 2, 3 and 4 screen pixels per art pixel at the tower front, as in the web client. The distance for a stop is `(screenHeight / (8 * zoom)) / 2 / tan(fov / 2)`: about 772 units at zoom 1 and 386 at zoom 2 on a 1080-pixel screen. Changing stops eases over 150 ms around the point under the pointer (keyboard zoom: the screen center). Default zoom 2.
- Pan: middle-button drag (content follows the pointer exactly at the tower front), wheel to scroll vertically, Shift+wheel horizontally, arrows and WASD (one floor up or down, 8 columns sideways per press, held keys repeat smoothly). Ctrl+wheel and +/- zoom. Same bindings as `cameraInput.ts`. Left and right click are left to project 4's tools.
- Limits: the view's visible rectangle at `z = 0` stays within the tower width plus 40 columns each side, and between the bedrock (`y = -44`) and 40 units above level 104. When the view is larger than the tower in one direction, the tower is centered on that axis. A bottom inset parameter is kept for project 4's bottom bar, as the web camera has one.
- Start: centered on the tower, with the ground and two basement floors at the bottom of the view.
- Clip planes: near at the camera distance minus 60, far at the camera distance plus 4,000.
- Edge slivers: at the screen edge, the side walls of boxes show a few art pixels. That is the intended 3D look. The 10 degrees is a constant the builder may move between 6 and 15 after looking at screenshots.

Sprites off the focus plane are not at a whole-number pixel scale. All sprite shaders use pixel-art sampling with a one-pixel smooth step at texel edges (computed with `fwidth`) instead of plain point sampling, so back walls and props do not shimmer when the camera pans. The smooth step needs hardware filtering, so the atlases use bilinear filtering with texel snapping: the shader moves each UV to its texel center except within one screen pixel of a texel edge, and each frame's UV rectangle is inset by half a texel so no tap reaches a neighbor frame.

## Post-processing

A URP volume on the camera, with HDR on and MSAA off.

- Bloom: threshold 2.0 in linear light, intensity 0.6, scatter 0.65. URP fixes its soft knee at half the threshold, so a threshold of 1.0 also blooms everything from 0.5 up, which hazed the noon sky and walls (up to 25 levels in a noon shot). At 2.0 nothing at or below 1 blooms, and only emission terms go past it. Lit windows at night: their lamp and glass texels (sRGB luminance over 0.85) add their color times 3 times the night weight. Fire and other event effects: texels over 0.6 luminance have their brightest linear channel lifted to 3.0 at any hour, since a fire is a light by day too; the other channels stay, so a flame keeps its hue on screen and its halo takes the flame's color. Every other color stays at or below 1, so smoke and rain still darken a lit window, and at noon only a fire blooms.
- Tonemapping: none. With no tonemapping, the art's colors stay exact at noon; HDR is there so emission can exceed 1 for bloom. Output is clipped.
- Depth of field: the focus is the camera distance to `z = 0`, set every frame from the camera, so the tower is sharp and the city blurs. URP Gaussian is the first mode: far blur from 12 units behind the tower front to 400 units behind it, with a max radius of 1.5, tuned on screenshots. Measured in M7 on the dev PC (RTX 3060 Ti) at 1080p, full-15k at 22:00 in rain, speed 5, GPU frame time p50 over 5 seconds with VSync off: Gaussian 0.551 ms, Bokeh 0.651 ms, depth of field off 0.444 ms. Gaussian costs 0.107 ms and Bokeh 0.207 ms. Bokeh draws no visible blur here: URP computes its circle of confusion from a physical lens, and with the widest settings it allows (300 mm, f/1) a focus 190 to 770 units away gives a circle far below one pixel, so its shot matches the one with depth of field off. Gaussian stays.
- Color adjustments: none by default. A slight blue grade at night comes from the light, not post.

## Debug input

Project 3 needs to drive the game before project 4 exists. All of this lives in `TowerMagnate.Client.Dev`, compiled only in the editor and development builds.

- Speed: keys 1 to 5 pick x1, x2, x5, x10, x20 as the web client does; Space pauses and resumes.
- Dev towers: F1 to F8 load the fixture towers (hundred-floor, vertical-slice, ten-floor-office, every-unit, the events fixture, vip-wedding, bomb-search; names as in `packages/engine-cs/fixtures/states`) and the 15k tower, in a local-only session.
- Overlay (F9 toggles; F1 to F8 are the dev towers): step, date and hour, speed, simulation step time (last, median, max), lag in steps, frame time, GC allocations this frame, people count, money, save status.
- Console (backquote toggles), an IMGUI window with history. Commands:
  - `load <dev tower>`, `new [seed]`, `play` (server tower), `login <user> <password>`, `logout`, `save`, `reset-local`;
  - `speed <0-5>`, `step <n>`, `days <n>`, `goto <level> [column]`, `zoom <1-4>`, `hour <h>` (dev towers only: steps forward to that hour);
  - `money inf|off`;
  - `cmd <json>`: any engine command as JSON, parsed with the engine's `CommandConverter`, for example `cmd {"type":"buildFloor","level":2,"x0":10,"x1":40}`;
  - shortcuts for the common builds that expand to `cmd`: `floor <level> <x0> <x1>`, `unit <type> <column> <level>`, `shaft <type> <column> <bottom> <top>`, `car <shaft>`, `stairs <column> <level>`, `demolish <id>`;
  - `weather sunny|cloudy|rain|auto` (forces the look only, never the engine; `auto` returns the look to the tower's weather), `shot [name]`, `hash`.
- Command-line arguments for the player and the editor in batch mode: `-tmTower <dev tower>`, `-tmSpeed <n>`, `-tmHour <h>`, `-tmShots <plan.json>`, `-tmPerf <seconds>`, `-tmQuit`.

## Performance budgets

Reference machines: the dev PC (Ryzen 7 5800X, RTX 3060 Ti), where everything is measured, and the target mid-range PC (Ryzen 5 3600, GTX 1660 Super, 16 GB), which the dev numbers must leave room for. The test case is the 15k tower at speed 5, 1920 by 1080, zoom 2 over its busiest floors, at noon and at night with rain.

- Frame: 60 frames a second with VSync. On the dev PC, the 99th percentile frame is under 12 ms over a 5 minute run, and the 99th percentile time between frames is under 17.5 ms, so frames dropped because the GPU or the present was late are counted too. That margin is what the mid-range PC needs to stay under 16.7 ms at the 95th percentile and under 20 ms at the 99th.
- Main thread: under 4 ms a frame on the dev PC in a steady frame, under 8 ms in the frame that applies a build command's chunk rebuild.
- GPU: under 6 ms a frame on the dev PC at 1080p, post-processing included, with post under 1.5 ms.
- Draw calls: under 300 per frame at zoom 1.
- Simulation: the median step on the Mono player at most 5.8 ms on the dev PC (70% of one core at 120 steps a second). The publish (people copy and merge) under 0.5 ms.
- GC: zero bytes of managed allocation on the main thread in a steady frame, measured with the `GC Allocated In Frame` profiler counter. The simulation thread allocates what the engine allocates (about 116 KB a step, about 14 MB a second at x20). Incremental GC on. No frame over 25 ms caused by a collection in the 5 minute run, and no more than one frame over 16.7 ms a minute that the profiler attributes to GC. If the collector cannot meet this, the fix is cutting allocations in the engine step, which is allowed because it changes no result and the traces prove it.
- Save: the clone on the simulation thread under 10 ms. Serialization and gzip on the save worker under 3 seconds for the 15k tower, and no frame over 25 ms while it runs. Load under 5 seconds behind a loading message.

The performance report (`scripts/unity/perf.ps1`) builds a development Mono player, runs it with `-tmTower full-15k -tmSpeed 5 -tmPerf 300`, and writes `apps/unity/Perf/<date>.json` with frame time percentiles, main thread and GPU times, GC allocation per frame, GC count, step time percentiles and lag. Budgets are checked by the script, which exits non-zero on a miss.

### Measured

Measured on 2026-12-03 on the dev PC (Ryzen 7 5800X, RTX 3060 Ti), Unity 6000.6.3f1, Mono development player, incremental GC, `perf.ps1 -Budgets full` (run stamp `2026-12-03-1546`). The 15k tower at speed 5, 1920 by 1080, zoom 2. The noon and night-rain passes run 300 seconds each, the zoom pass 30 seconds at zoom 1, and the post-off pass 60 seconds at night with rain and post-processing off.

Two measures differ from the text above. With VSync on, the frame time Unity reports cannot go under 16.7 ms, so the 12 ms frame budget is checked on the frame's work: the larger of the main thread and render thread CPU times from `FrameTimingManager`. The frame time itself is checked against 17.5 ms at the 99th percentile, which a dropped frame (about 33 ms) breaks once more than 1 frame in 100 drops. And the `Draw Calls Count` profiler counter, like every Render counter, is not available in a player, so draw calls are the sum of the draws the client's renderers submit. That sum leaves out URP's own fixed passes (ground meshes, post-processing blits).

| Budget | Noon | Night with rain | Limit |
| --- | --- | --- | --- |
| Frame work p99 | 1.53 ms | 1.49 ms | under 12 ms |
| Frame time p99 (VSync) | 16.70 ms | 16.70 ms | under 17.5 ms |
| Main thread p99, steady | 1.53 ms | 1.48 ms | under 4 ms |
| Main thread p99, rebuild frame | 1.54 ms | 1.51 ms | under 8 ms |
| GPU p50 / p99 | 0.57 / 1.06 ms | 0.57 / 1.09 ms | under 6 ms |
| Post-processing (night GPU p50 minus post off) | | 0.19 ms | under 1.5 ms |
| Client draw calls | 26 | 26 | under 300 at zoom 1 (30 measured there) |
| Step p50 | 10.88 ms | 10.63 ms | at most 5.8 ms |
| Publish p50 | 0.28 ms | 0.29 ms | under 0.5 ms |
| Main thread frames over the allocation baseline | 6 of about 18,000 | 5 of about 18,000 | 0 |
| GC frames over 25 ms | 0 | 0 | 0 |
| GC frames over 16.7 ms a minute | 0.8 | 0.2 | at most 1 |
| Save clone | 30.8 ms | 29.7 ms | under 10 ms |
| Serialize and gzip | 2.13 s | 1.32 s | under 3 s |
| Largest frame during a save | 33.3 ms | 16.7 ms | under 25 ms |
| Load | 2.19 s | 2.12 s | under 5 s |

The simulation thread grows the heap by about 56 KB a step in the engine and 28 KB in the client at noon (623 KB and 63 KB before this milestone's fixes), with 39 collections in the 5 minutes (228 before).

Four budgets are missed.

The step median is 10.6 to 10.9 ms against 5.8. A standalone Mono run of the same tower puts about 11.5 ms of a 13 ms step in the trek (people's route planning) and 1.5 to 2 ms in heat. The allocation cuts lowered the GC count but not the step time. Meeting this budget needs a faster trek or a faster runtime (IL2CPP, which is the user's call).

The save clone is 29 to 31 ms against 10. The same clone takes 6 to 7 ms in the standalone Mono run and about 21 ms in the player with no collection during it, and switching incremental GC off did not change it. That points at how the development player's Mono runs this code, but the exact cause was not found. The clone runs on the simulation thread.

In the noon pass one frame during a save took 33.3 ms, a single dropped frame, against 25. No collection caused it (no GC frame over 25 ms in the pass), and the night pass and the run before this one (stamp `2026-12-03-1435`) had no frame over 16.7 ms during a save. Whether the save worker's gzip, which runs while the frame is drawn, causes it was not isolated.

The main thread allocation gate counts the `GC.Alloc` samples in each frame against a 20 second baseline taken with the client off, where Unity's own allocations give 2 or 3 samples a frame. In 6 frames at noon and 5 at night a frame had 4. Every such frame had a new render frame, all but two had an engine event, none had a collection, and the client's path from an engine event to an effect allocates nothing that was found. Making the effect buffers and the placement list larger did not change the count. The source is not found.

## Testing

- EditMode tests in `TowerMagnate.Client.Tests.EditMode`, for everything in `Client.Core`: clock math (speeds, pause, catch-up cap, stars hold), the triple buffer under two threads, the command queue and result order, the render frame builder and the people merge, the coordinate mapping and picking, the person look port, the view builder ports, the save scheduler with a fake clock and a fake HTTP handler (every status code of the server spec, retries, stale, offline, conflict), and the console command parser. The look and view ports are checked against JSON fixtures written by the TypeScript code (a script in `scripts/engine-cs/` next to the existing fixture scripts), as the engine port did.
- A host determinism test: a trace from `packages/engine-cs/fixtures/traces` replayed through the threaded host, with each command submitted for the step the trace queued it at (a test hook in the host), must give the same daily hashes as the trace.
- PlayMode smoke tests in `TowerMagnate.Client.Tests.PlayMode`: the scene boots, each dev tower loads and runs 600 steps at x20 with no errors in the log, a `cmd` build changes the layout and the scene, a save and reload of a dev tower gives the same hash, the main thread allocates nothing in 300 steady frames.
- A save round trip against the local stack (`pnpm stack`), in PlayMode, marked so it runs only when the server answers: log in with a test user, play, save, quit the session, play again, load, compare hashes.
- Screenshots: `scripts/unity/shots.ps1` runs `sync.ps1`, then the Unity editor with `-batchmode -runTests -testPlatform PlayMode -testFilter Shots` and no `-nographics`, so the GPU renders. The `Shots` test reads `Assets/TowerMagnate/Dev/shots.json`, a list of shots (dev tower, hour, weather, camera center and zoom, resolution), and for each one sets the scene, waits for the frame, renders the camera into a `RenderTexture` through `RenderPipeline.SubmitRenderRequest` so post-processing runs, reads it back and writes `apps/unity/Shots/<name>.png`. An agent then looks at the PNGs. Adding a shot is a JSON edit. The fixed list covers each milestone's result.
- Commands, all from the repository root:
  - `powershell -File scripts/unity/sync.ps1`
  - `powershell -File scripts/unity/test.ps1 [-Platform EditMode|PlayMode]` (runs the Unity Test Runner in batch mode and prints the result XML summary)
  - `powershell -File scripts/unity/shots.ps1`
  - `powershell -File scripts/unity/perf.ps1`
  - `powershell -File scripts/engine-cs/unity-check.ps1` (kept, and extended in M0)

## Milestones

Each one ends in something an agent can run and look at. The plan follows this order.

M0, project 1 carryover. Engine and runtime work before any scene:

- Heat `builtOf` memo (`heat.ts` 62-80, `Heat.cs` 45-75): remove its dependence on grid identity and the 10-minute refresh, the way the comfort memo was fixed, in TypeScript and C#. Regenerate the traces. Add to `HistoryIndependenceTests` a save and load at a step that is not on a 10-minute boundary, after a bomb or fire on a multi-floor unit.
- `ExactJson`: a nesting depth cap of 64 that throws `SaveFormatException`, with a test.
- Mono timing, added to `unity-check`: `ToGzip` and `FromGzip` of the 15k tower, median step time of the 15k tower, GC collections and the largest GC pause during a save, in the editor and in a Mono development player. The numbers go into `packages/engine-cs/README.md`.
- Thread check: confirm that serializing a clone while another thread steps the live state touches no shared mutable static (read the serializer, the `JsNumber` and `ExactJson` paths; run it under stress in a test).
- IL2CPP check: install the Windows IL2CPP module for 6000.6.3f1 (only the Mono player module is installed today) and build the `unity-check` project as an IL2CPP player that runs `TraceCheck` at startup. Record four results: whether `MakeGenericMethod` in the `JsRecord` converter works or needs AOT hints; whether managed stripping removes `BigInteger` (and the `link.xml` that keeps it); whether the det-math fixture still matches bit for bit, which tells whether the C++ compiler fused multiply-adds; and the `FrameworkDescription` value, which picks the number text path. If the module or the C++ build tools cannot be installed unattended, record that and move on. IL2CPP not available on this machine (no IL2CPP player module, no Visual C++ tools); Mono stays. The switch rule is open for the user; the README IL2CPP section has the Mono-side results. `apps/unity` must carry an `Assets/link.xml` that preserves `TowerMagnate.Engine` and `System.Numerics`, or keep managed stripping at Minimal; without it, High stripping fails with "Error creating 'CommandConverter'. No parameterless constructor".
- Done when the engine tests and `unity-check` pass, and the README has the Mono and IL2CPP results.

M1, the host runs. `apps/unity` exists with its packages, assemblies and scene. `sync.ps1` works. The simulation thread, clock, speeds, command queue, render frames and the debug overlay and console run. F-keys load dev towers. Visible: the overlay over an empty scene shows the step and date advancing at each speed, and the 15k tower's step times. Testable: EditMode tests, the host determinism test, the PlayMode boot test.

M2, boxes. Atlas loading, coordinates, camera with pan, zoom and limits, structure geometry (slabs, back walls, edges, lobbies without props, basement, bedrock, ground), unit boxes with their day sprites, shafts as plain boxes, flat directional light and a flat sky color. The screenshot harness lands here. Visible: screenshots of hundred-floor, every-unit and vertical-slice that show the tower in 3D with the unit art.

M3, saves. HTTP client, console login, play, load, autosave, quit save, the local copy, offline play and the conflict rule, stale and logged-out handling. Visible: the overlay's save status; a tower built through the console comes back after a restart. Testable: the save scheduler tests and the round trip against the local stack.

M4, people. Person look port, the instanced people draw, interpolation, walk and idle frames, inside-unit motion, stairs and escalator flights, front transports. Visible: screenshots of people in corridors, rooms and on stairs, and the 15k tower at x20. Testable: the first performance report, with the frame and GC budgets for people alone.

M5, elevators. Shaft details (body pieces, hall doors, machine room, pit), 3D cars with doors, riders, car interpolation. Visible: screenshots of busy shafts; a short frame sequence (8 shots, 100 ms apart) of a car arriving and opening.

M6, interiors and props. Ports of `render/interior`, `lobbyPlan.ts`, `rooftopPlan.ts`, construction stages and reveal, unit signs, tapes, garbage and the overlay checker, heat overlay, and event effects. Visible: screenshots of every interior type (every-unit tower), a construction site at several percentages, the events fixture tower with fire and a wedding.

M7, sky, city, light, weather and post. Sky gradient by altitude, stars, sun, moon, clouds, hills, skyline planes, the light by sky phase, night emission, weather, bloom, depth of field and the Gaussian or Bokeh measurement. Visible: the same view at 03:00, 06:30, 12:00, 19:30 and 22:00, in sun, clouds and rain.

M8, performance sign-off. The full performance report on the dev PC within budget, fixes where it is not (chunking, upload sizes, engine allocations), the Mono player build script, and this document updated with the measured numbers. Visible: the report and a final shot set.

## Calls made by the author (user away)

These were settled by the author, not the user, and can be changed.

- Engine into Unity by a copy script, not a local package or a source folder. Unity would import the engine's `bin` and `obj` folders as code if it compiled the sources, and a local package still needs a built DLL. The copy matches `unity-check.ps1`, and the stamp file stops a stale DLL from being tested.
- Art loaded at runtime from StreamingAssets, not imported as Unity textures. The atlases are generated and not in git, so imported copies would get new GUIDs on every clone and need import settings kept by hand. Runtime loading needs neither, and the frame table is the TexturePacker JSON the web already reads.
- Client logic in a Unity assembly with no engine references, tested with EditMode tests. The port spec puts the host in Unity; keeping it free of `UnityEngine` keeps it testable as plain C# and keeps rendering out of it.
- One simulation thread that owns the state, and no engine call anywhere else. The engine's memos are static and assume one thread, and this is the simplest rule that keeps the main thread from ever waiting.
- Triple buffer with a full copy of drawn people per publish, rather than a viewport-only snapshot or a lock. 15,000 records cost under a millisecond on the simulation thread, the camera can move freely between publishes, and the GPU draws them all in one call. A viewport snapshot would need the simulation to know the camera, which the web needs only because it sends data over a socket.
- From and to positions in the person records, lerped in the vertex shader. A rendered frame then costs one global, not a loop over 15,000 people.
- Publish only after the main thread took the last frame. Every published frame is drawn, so the "from" position of a person is always where it was drawn.
- Commands applied in a zero-step call before the next step, as the web runner does, with the step logged. It keeps the order of results and the rules the same as today.
- Saves cloned on the simulation thread and serialized on a worker. The clone is a few milliseconds; serializing 15,000 people on Mono with the exact number path may take seconds, which would stop the simulation if done on its thread.
- `HttpClient` instead of `UnityWebRequest`. It works off the main thread and in plain C# tests with a fake handler.
- Local save copy and offline play from it, with "server wins on conflict". Losing play to a dropped connection is worse than a rare conflict file; the server stays the source of truth, as project 2 intends.
- Session token in a plain file under `persistentDataPath` for now. Project 4 owns login and can add DPAPI then.
- Open-front room boxes, with the sprite on the back wall. A closed box with the sprite on its front would hide the people inside, which the web's cut view shows. The open front keeps the cut view and gives each room real depth.
- Unit and prop boxes and quads drawn as GPU instances per chunk of 8 levels, with no GameObjects. A full tower has thousands of units and tens of thousands of props; GameObjects at that count cost main-thread time on every change.
- Hand-written HLSL shaders and a scene built from code. An agent can read and edit text; Shader Graph assets and scene YAML are hard to change without the editor.
- One world unit per grid column and 4 per floor. Grid math stays integer at cell edges, and the tower fits in a few hundred units, far from float precision limits.
- Fixed 10 degree field of view, zoom by dolly, the web's four zoom stops. Narrow enough to read as the old flat view, wide enough that side walls show at the screen edges. Keeping the web stops keeps the camera behavior the user asked to keep in the web rework.
- Pixel-art sampling with smoothed texel edges instead of pure point sampling. Only the tower front sits at a whole-number scale; everything behind it would shimmer otherwise. The smoothing needs bilinear filtering, so the atlases load bilinear and the shader snaps UVs to texel centers away from the edges; this replaces the point filter an earlier draft named.
- An empty Unity project with the manifest written by hand and settings applied by an editor script (`ProjectSetup.Apply`), instead of the URP template trimmed down. The only URP template installed with 6000.6.3f1 pins an older URP and brings sample assets; the empty project reaches the same end state with nothing to remove.
- The debug overlay toggles on F9, not F3. F1 to F8 load the eight dev towers, so F3 was taken twice.
- Stressed people get the stress tint (35% toward `STRESS_PINK` or `STRESS_RED`), as the people section above says, although the web's people layer draws none today (only the person window uses those colors). It is kept so the user can judge it on the M4 screenshots; removing it is a one-line shader change. Flagged for the user.
- No tonemapping. The art's own colors stay exact at noon; HDR is there for bloom only.
- Gaussian depth of field first, Bokeh only if it earns its cost. Gaussian's far range maps directly to "behind the tower front", and it is the cheaper mode.
- No sun shadows and no per-room lights in this project. The lateral view gives shadows little to fall on, and lit windows come from the night sprites at no cost.
- Debug console in IMGUI, compiled only in editor and development builds. It needs no assets and leaves the UI framework choice to project 4.
- Speed keys 1 to 5 as in the web client, Space to pause. Project 4 may rebind them.
- The 15k dev tower as a save file written by the engine bench. The generator lives in the bench and test projects, which Unity should not load.
- Scripting backend for the player: Mono. The engine's exact number text and parsing paths are verified under Mono by `unity-check` today; IL2CPP adds a C++ compiler between the engine and the CPU, where fused multiply-adds or other float changes could break determinism without a crash; the `JsRecord` converter's `MakeGenericMethod` needs AOT work under IL2CPP; only the Mono player module is installed; and Mono builds are much faster for an agent that builds often. Windows is the only platform, so IL2CPP's reach to other platforms buys nothing. The condition: if M0 measures the 15k tower's median step on the Mono player above 5.8 ms on the dev PC, and the IL2CPP check passes all four items with a faster step, the player switches to IL2CPP and this call is rewritten. IL2CPP not available on this machine (no IL2CPP player module, no Visual C++ tools); Mono stays. The switch rule is open for the user; the README IL2CPP section has the Mono-side results. When Unity ships its CoreCLR player, the engine picks the native number path by itself through `FrameworkDescription`, and this call should be revisited.
- Direct3D 11. It is the stable Windows default and `RenderMeshIndirect` works on it. Direct3D 12 is a later switch if a measurement asks for it.
- The milestone order puts saves (M3) right after the first boxes, so every later milestone can be played and kept across restarts.

## Left to the builder

- Exact instance record layouts, chunk size if 8 levels proves wrong, and buffer upload strategy, within the budgets.
- How the render step eases after a stall, within the rules above.
- Whether inside-unit motion fits in the vertex shader or needs a Burst job.
- The exact prop depths inside 1.5 to 2.5, side wall colors, light colors per sky key, bloom and blur settings, and the skyline plane scales, by looking at screenshots.
- The heat memo fix itself, as long as results no longer depend on save and load timing.
- Whether a save on quit shows anything on screen.
- The names and order of tests and shots inside each milestone.
- How the debug overlay and console look.
