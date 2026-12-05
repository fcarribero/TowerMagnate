# Unity and web parity check

Date: 4 December 2026. Task 8 of project 5 (`2026-12-04-unity-project5-design.md`, "Parity check"). It walks the parity checklist of project 4 (`2026-12-03-unity-ui-design.md`, "Parity checklist") and the three project 5 rows against the web client in `apps/web/src` at commit f846455c, the last state before the web client is deleted.

## How the rows were compared

The comparison is written, not a shot of the web client per row. The web client has not changed since 29 November 2026 (`git log -- apps/web/src`), so the Unity port was written against its final state. For each row the web source named in the checklist was read next to the Unity presenter or model and the named shot or test. These checks ran across all rows:

- Strings: every key of the web's `SPANISH_STRINGS` was compared with `Ui/Resources/Strings/es.json`. All texts are identical except the keys the project 4 spec drops or rewrites for the desktop (`ui.viewportTooSmall`, `ui.stage.*`, `game.outdated`, `game.reload`, and `dialog.newTowerFailed.body`, which the spec rewrote).
- Window widths: all 13 web windows (`width={...}`) have the same width in Unity.
- Model constants: the notice queue (4000 ms, 5 waiting, 20000 ms, 50 kept), the window clamp (24 and 12), the skip ahead targets and speed, the auto pause triggers, the game speeds and keys, the register validation limits and the status bar fit rule match.
- Hover texts: every `title=` and kit `<Tooltip>` of the web UI was looked up in Unity. This is where the fixes below come from.

## Suites and shots

Run on the final state (f3c20c63), from `scripts/unity`:

- EditMode: 1637 passed, 0 failed (1635 before the fixes, plus two `StarsModelTests` cases).
- PlayMode: 209 passed, 0 failed, 3 skipped.
- Shots: every shot of `Dev/shots.json`, 203 PNGs written, test passed. The shots of the rows were looked at for `p5-music`, `p5-menu-sound`, `u4-buildbar-unlocked` and `u7-menu-debug`.

## Fixes

The web shows browser `title` attributes and kit tooltips on hover. Unity set some of these texts on `VisualElement.tooltip`, which a runtime panel never draws, and left others out. Six commits close the gap; each changes one or two files besides its tests.

| Commit | What |
| --- | --- |
| 0c2aab18 | `TooltipPresenter.ShowTitlesUnder` shows the `tooltip` text of any element under the UI root in the kit tooltip box, after 0.5 s, below the element. This makes the texts already set in Unity visible: speed buttons, window buttons, the people row's "Ver a esta persona", the "Dejar de seguir" button, the music deck buttons. Texts that already had their own tooltip code (build bar, overlay digits, elevator car limits, lobby and unit upgrades) are unchanged. Test: `SpeedRowTests.HoverTextsShowInTheTooltip`. |
| 3d59843f | Speed row texts as `SpeedControls.tsx` and `SkipAheadButton.tsx`: "Pausa (Espacio)", and a running skip shows "Dejar de avanzar: <target>". |
| e1ef2738 | Top bar texts as `StatusPanel.tsx`: money "Finanzas", stars with the rank and the next star's checklist (`StarsModel.BlockTitle`, two `StarsModelTests` cases), weather "Clima: <condition>, <n> grados". The stars and weather texts are made when the pointer comes over the block, so steady frames still allocate nothing (`AllocationTests` pass). |
| 78fa2c45 | The rename pencils of the unit and person windows show "Cambiar nombre". |
| 1281562f | The window close button shows "Cerrar" (`WindowHost.CloseTitle`, set by `UiRoot`). |
| f3c20c63 | The vehicle portrait and the music volume bar lose hover texts the web does not have. |

## Rows

Of the 76 rows (75 of the project 4 checklist and the locked tools row of project 5): 62 same, 2 same (user change), 10 fixed, 2 open.

Result is same, fixed or open. "Same (user change)" marks a row where Unity differs from the web by the user's decision.

| Row | Result | Notes |
| --- | --- | --- |
| Login screen (`auth/AuthScreen.tsx`) | same | Texts from the shared string table; shot `u2-login`. |
| Register screen and validation (`authValidation.ts`) | same | Same rules and limits (3 to 20 characters of `[a-z0-9_]`, password 8 or more). Unity also checks the server's 128 maximum before sending, with the web's own `auth.passwordLong` text. |
| Connecting message (`SessionGate`, `ConnectionOverlay`) | same | |
| Tower loading and load failure with retry (`TowerLoader`) | same | Desktop texts (`start.*`) as the project 4 spec set them. |
| Session lost on 401 (`auth.sessionClosed`) | same | |
| Tower taken over in another tab (`PlayBlocker` takenOver) | same | Desktop text "La torre se abrió en otra computadora." in place of "otra ventana", by the project 4 spec. |
| New game version, reload (`PlayBlocker` outdated) | same | Dropped by the project 4 spec: no version check on desktop. |
| Fatal error, reload (`PlayBlocker` error) | same | Reintentar in place of reload. |
| Save failing warning (`game.saveFailing`) | same | |
| Logout after the last save (`App.logout`) | same | |
| New tower with two confirms and failure dialog (`RestartTowerDialogs`) | same | The failure body is the spec's desktop text. |
| Viewport too small (`ui.viewportTooSmall`) | same | Desktop text `ui.windowTooSmall`. |
| Logo block and Menú (`menu/GameMenu.tsx`) | open | Rows and texts match; the order follows the project 4 spec, not the web. Web: sound rows, window rows, a rule, Empezar una torre nueva, Pausa automática, Debug, a rule, Cerrar sesión. Unity: sound rows, window rows, Configuración, Pausa automática, Debug, a rule, Empezar una torre nueva, Cerrar sesión with no rule before it. |
| Date and time block with weekend tag (`StatusPanel`) | same | |
| Money block, negative and infinite (`StatusPanel`) | fixed | Values matched; the "Finanzas" hover text was missing (e1ef2738). |
| Population block | same | |
| Stars block with next-star bar and tooltip | fixed | The bar matched; the hover text (the rank, "Próxima estrella: n de m requisitos", then "Falta: ..." or "Todo listo para la próxima estrella") was missing (e1ef2738). |
| Weather block | fixed | The "Clima: condición, n grados" hover text was missing (e1ef2738). |
| Overlay selector, 6 overlays, Shift+1 to 6 (`OverlaySelector`) | open | Rules match. The web titles every button with its name; Unity shows the name on hover only while the buttons show digits, as the project 4 spec (FU-3) and `OverlayPlayTests.DigitButtonsShowTheNameInTheTooltip` ask. Left for the user. |
| Overlay legend (`OverlayLegend`) | same | |
| Evaluation, price and hotel checkers (`overlayChecker.ts`, `overlayColors.ts`) | same | |
| Noise and dirt heat maps (`heatLayer.ts`) | same | |
| Window buttons Mapa, Objetivos, Seguidos, Avisos with unread badge | fixed | The web's kit tooltip with each window's name never showed: Unity set `VisualElement.tooltip`, which a runtime panel does not draw (0c2aab18). |
| Música button and window (`music/MusicWindow.tsx`) | same | Project 5 row. Width 300, top right corner, title, status, four buttons with their hover names, volume bar and spectrum as the web; shot `p5-music`. The volume bar's hover text, which the web does not have, was removed (f3c20c63). The LCD text glow is missing: open, accepted by the user. |
| Window buttons moving into the Menú when narrow (`statusLayout.ts`) | same | |
| Speed controls, keys 1 to 5 and Space, remembered (`speed/*`) | fixed | Rules matched; the hover texts "Pausa (Espacio)" and "2x (2)" never showed (0c2aab18, 3d59843f). |
| Skip ahead (`SkipAheadButton`, `useSkipAhead`) | fixed | Rules matched; a running skip's hover text now names the target, "Dejar de avanzar: El próximo lunes" (3d59843f). |
| Auto pause settings (`AutoPausePanel`, `useAutoPause`) | same | Same triggers (bomb, fire, `news.vipArrives`), all on by default, only above x1. |
| Fixed tools Lupa, Topadora, Manito, keys L, T, H (`Toolbar`) | same | |
| Category tabs, tool tiles, locks, tooltips, detail box (`Toolbar`, `toolbarModel.ts`) | same | Locked tools are hidden (project 5 row, f846455c). |
| Lobby height choice and notes | same | |
| Zoom buttons | same | |
| Ghost, cost label, green and red pre-check | same | |
| Floor and lobby drags, unit drag building, shaft drag, transports (`bindBuildInput.ts`) | same | |
| Manito shaft resize (`grabShaft`) | same | |
| Topadora outline, runs, confirms (`bindDemolishInput.ts`, `DemolishConfirm`) | same | |
| Hover cell frame and inspect hover frame | same | |
| Build feedback: floating cost and refund (`BuildFeedback`) | same | |
| Income floaters over units (`IncomeFloaters`) | same | |
| Rejection toasts (`Toasts`) | same | |
| Level ruler, both edges (`LevelRuler`) | same (user change) | No box, white number with a dark outline, floor 1 and multiples of 15 in yellow. |
| Lupa name tooltip after 0.5 s | same | |
| Unit window and fixed panel with every row and control (`unit/*`) | fixed | The rename pencil had no hover text; the web titles it "Cambiar nombre" (78fa2c45). The people row's "Ver a esta persona" hover text was set but never drawn (0c2aab18). |
| Rename window | same | |
| Evaluation reasons tooltip | same | |
| Price tiles with fair price | same | |
| People row with portraits (`PeopleRow`) | same | |
| Customers-per-hour chart (`VenueChartView`) | same | |
| Listed toggle, site priority, venue hours, upgrades, buyback, film change | same | |
| Person window with stress, reasons, home, vehicle, Seguir, Centrar (`person/*`) | fixed | Pencil hover text "Cambiar nombre" added (78fa2c45); the vehicle portrait's hover text, which the web has only as an aria label, removed (f3c20c63). |
| Selection arrow and trip path (`selectionMarker.ts`) | same | |
| Followed marker (`followedMarker.ts`) | same | |
| Request balloons (`requestBalloons.ts`) | same | |
| Personas seguidas window (`FollowedWindow`) | fixed | The stop button's "Dejar de seguir" hover text was set but never drawn (0c2aab18). |
| Elevator window: tabs, draft, apply, enable, delete (`elevator/*`) | same | The shaft drawn one floor below its bottom stop is a user change in the tower view, not in the window. |
| Lobby window with upgrades (`LobbyWindows`) | same | |
| Finance window with weeks table and loans (`finance/*`) | same | |
| Tower map window (`TowerMapWindow`) | same | The ruins colors stay out of scope by the user's decision. |
| Stars window (`stars/*`) | same | |
| Weather forecast window (`weather/*`) | same | |
| Goals window (`goals/*`) | same | |
| News line with queue, alerts, slide (`NewsLine`, `noticeModel.ts`) | same | |
| Avisos window with "Ver" (`AvisosWindow`) | same | |
| Decision dialogs bomb and fire (`DecisionDialogs`) | same | |
| Information dialogs: stars, tower rank, welcome, pending stars (`InfoDialogs`) | same | |
| Window kit: drag, clamp, z-order, limits, remembered positions (`kit/Window`, `windowStack.ts`) | fixed | The close button's "Cerrar" hover text was missing (1281562f). |
| Kit controls and focus (`kit/*`) | same | |
| Keyboard: Esc chain, M, F, shortcuts blocked in fields (`keys.ts`, `input/keyboard.ts`) | same | |
| Camera keys and mouse (`cameraInput.ts`) | same | |
| Developer menu with infinite money (`developer/*`) | same | |
| Sound on and off, effects and music volume in the Menú (`soundSettings.ts`, `musicSettings.ts`) | same | Project 5 row: "Sonido: sí/no", "Efectos" and "Música" first in the Menú, both sliders disabled while sound is off, as `GameMenu.tsx` `SoundItems`; shot `p5-menu-sound`. |
| UI click sound and event sounds (`useSfx`) | same | Project 5 row: the nine effects with the triggers, intervals and ducking of `sfxTriggers.ts` and `sfxCues.ts` (`SfxTriggersTests`, `SfxCuesTests`, `AudioPlayTests`). |
| Graphics loading message (`StageHost`) | same | The loading state covers it; `ui.stage.*` is dropped by the project 4 spec. |
| Development stats line (`ui.stage.stats`) | same (user change) | The debug console opens on the º key and its overlay shows only while the console is open. |
| UI kit demo page (`kit.html`) | same | |
| Locked build tools hidden (`Toolbar.tsx`, 6a1e2363) | same | Project 5 row (f846455c); shot `u4-buildbar-unlocked`. |

## Open items

- Menú order (row "Logo block and Menú"). The project 4 spec set the Unity order; the web puts "Empezar una torre nueva" right after the window rows with a rule above it, then "Pausa automática" and "Debug", then a rule and "Cerrar sesión". Changing it means changing the spec's order in `MenuPresenter` groups and the `u7-menu` shots; the user decides.
- Overlay selector hover text (row "Overlay selector"). The web titles every button with its name; Unity shows the name only while the buttons show digits, as the project 4 spec and `OverlayPlayTests` ask.
- Accepted earlier by the user and not reopened here: the Música window has no LCD text glow; the project 4 budget misses, the scrim, the glow, the map ruins colors and IL2CPP are out of scope.
- The hover box is the kit tooltip in every place, where the web mixes kit tooltips and browser titles: same texts, the game's look.
