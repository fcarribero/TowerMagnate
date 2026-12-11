# Tower Magnate art style guide

Version 0.2, 10 December 2026. Owner: pixel art.

The tower is shown as a side-view cross-section: a fixed palette, flat colors, hard pixel edges and a light source from the upper left. Since December 2026 the art is drawn at 12 art pixels per tile, 1.5 times the old 8, in the flat geometric style called style C (see Style below). All art is original and drawn by the scripts in `tools/art`. Nothing is traced or copied from SimTower, Yoot Tower or any other game.

## Palette

The palette has 54 slots: slot 0 is transparent, slots 1 to 31 are the tower colors, slots 32 to 39 are the `obra-*` colors of the UI icons and slots 40 to 53 are the colors added for the 12 px art. Every sprite uses only these colors, and scripts refer to them by id, never by raw hex. The source of truth is `tools/art/palette.json`, and `tools/art/src/palette.mjs` loads it. `docs/art/palette-swatch.png` shows the colors in index order, eight per row (`pnpm art:build` regenerates it).

| Index | Id | Hex | Use |
|---|---|---|---|
| 0 | clear | transparent | empty pixels |
| 1 | ink | #141218 | outlines, darkest shadow |
| 2 | charcoal | #2e2c36 | dark interiors, burnt remains |
| 3 | slate | #4f4e5c | metal shadow, elevator shafts |
| 4 | gray | #7b7a86 | metal base, machinery |
| 5 | silver | #a9a8b0 | metal highlight, furniture |
| 6 | cloud | #d6d4d0 | light walls, paper, sheets |
| 7 | white | #f4f1e8 | brightest highlight |
| 8 | concrete-dark | #6b5f55 | slab shadow, basement walls |
| 9 | concrete | #948576 | floor slab, structure |
| 10 | concrete-light | #bfb19c | slab highlight, lobby floor |
| 11 | wood-dark | #5a3a26 | wood shadow, roaches, soil |
| 12 | wood | #8a5a36 | desks, doors, counters |
| 13 | wood-light | #c08a54 | wood highlight, warm floors |
| 14 | sky-deep | #3d6fb6 | upper day sky |
| 15 | sky | #6f9fd8 | day sky |
| 16 | sky-light | #a9cdee | horizon day sky |
| 17 | night-deep | #10183a | upper night sky, unlit windows |
| 18 | night | #23305e | night sky, night window glass |
| 19 | dusk | #e0875a | sunrise and sunset, fire edges |
| 20 | glass | #8fb8c8 | day window glass |
| 21 | lamp | #f2d36b | lit windows, lamps, fire core |
| 22 | lamp-glow | #fff3b8 | light sources, sparkle |
| 23 | leaf-dark | #2f5a32 | plant shadow, grime |
| 24 | leaf | #4f8a3e | plants, grass, signs |
| 25 | skin-dark | #7a4a32 | skin tone |
| 26 | skin-mid | #b97a52 | skin tone |
| 27 | skin-light | #e6b48a | skin tone |
| 28 | cloth-red | #b0353a | clothing, signage, alarms |
| 29 | cloth-blue | #2f4f9a | clothing, uniforms |
| 30 | stress-pink | #f07aa8 | stressed people only |
| 31 | stress-red | #d81e2a | very stressed people only |
| 40 | eye | #5a3a2e | eyes of people (never `ink`) |
| 41 | cheek | #ea8a7e | cheeks of people |
| 42 | mustard-light | #ecbe55 | mustard highlight |
| 43 | mustard | #cf9a33 | mustard base |
| 44 | mustard-dark | #b3822a | mustard shadow |
| 45 | navy-light | #4a4a72 | navy highlight |
| 46 | navy | #2f2f4e | navy base |
| 47 | cloth-red-light | #cf5a5e | red cloth highlight |
| 48 | cloth-red-dark | #8a2429 | red cloth shadow |
| 49 | cloth-blue-light | #5577bd | blue cloth highlight |
| 50 | cloth-blue-dark | #1f3770 | blue cloth shadow |
| 51 | leaf-light | #7bb35e | plant highlight |
| 52 | gray-light | #9a99a5 | metal base highlight |
| 53 | gray-dark | #5f5e6c | metal base shadow |

Slots 32 to 39 stay the `obra-*` colors, so new colors always go after slot 39. Every new color has a night step in `toNight` (`tools/art/src/night.mjs`) and a burnt step in `tools/art/src/burnt.mjs`, so night sprites, lights-off sprites and burnt units keep working.

The stress bands of the stress evaluation spec (3.2) use three of these colors:

| Band | Stress steps | Token | Hex |
|---|---|---|---|
| normal | under 90 | `ink` | #141218 |
| high | 90 to 179 | `stress-pink` | #f07aa8 |
| very high | 180 or more | `stress-red` | #d81e2a |

People sprites have no stress variants: the client always draws a person in their own colors.

Materials use three-step ramps: dark, base and light. The ramps are gray (slate, gray, silver, plus gray-dark and gray-light between them), concrete (concrete-dark, concrete, concrete-light), wood (wood-dark, wood, wood-light), day sky (sky-deep, sky, sky-light), skin (skin-dark, skin-mid, skin-light), mustard (mustard-dark, mustard, mustard-light), navy (navy, navy-light), red cloth (cloth-red-dark, cloth-red, cloth-red-light), blue cloth (cloth-blue-dark, cloth-blue, cloth-blue-light) and leaf (leaf-dark, leaf, leaf-light). Stress-pink and stress-red are reserved for people, so the stress colors are never confused with furniture or signs.

## Sizes

These numbers are fixed. They live in `tools/art/metrics.json`, and the Unity client has the same values in `Metrics.cs` and `WorldMap.cs` (`WorldMap.ArtPixel` is 1/12 of a world unit), so code and art never disagree.

| Measure | Pixels at zoom 1 |
|---|---|
| Tile (one casillero) | 12 wide |
| Floor height | 48 |
| Floor slab | bottom 5 rows of each floor |
| Usable interior height | 43 |
| Tower width, 375 tiles | 4500 |
| Person frame | 12 x 24 |
| Person body | 8 x 21 |
| Standard and service elevator car | 48 x 48, in a 48 px shaft |
| Express elevator car | 72 x 48, in a 72 px shaft |
| UI icon | 16 x 16 (unchanged) |

A measurement from the old 8 px art that has no rule of its own converts with `scalePx` (`tools/art/src/scale.mjs`): `Math.round(p * 1.5)`, so a half rounds up. The C# side uses `ArtScale.ScalePx`, which rounds the same way. Positions that must stay on a row (the floor row, the slab rows, window tops) come from the constants above, not from `scalePx`.

A unit sprite is exactly `width in tiles x 12` by `floors x 48` pixels. An office (9 x 1) is 108 x 48, a cinema (31 x 2) is 372 x 96 and the cathedral (28 x 4) is 336 x 192. The sprite's origin is its top-left pixel, and it is placed at the top-left corner of its leftmost tile on its topmost floor.

People stand on the slab: the bottom row of the person frame sits on the row just above the slab, which is row 42 of the floor counting from 0 at the top (`FLOOR_ROW = 48 - 5 - 1`). Elevator cars sit on the same row when stopped at a floor.

The Unity client draws the sprites on quads with point filtering. Its camera keeps the same framing as before, so one art pixel is smaller on screen than at 8 px and objects keep their on-screen size.

## Style

The 12 px art uses style C of `docs/art/hd-proposal.html`: flat geometric shapes.

- Each material has 2 or 3 flat tones from its ramp. No gradients, no partial alpha.
- Shapes are rounded where the object is round: `fillRoundRect`, `fillEllipse` and `fillPolygon` in `tools/art/src/canvas.mjs` draw them on whole pixels.
- People face the front when they stand and are seen in profile, facing right, when they walk. They have no outline, and their eyes are `eye`, never `ink`.

## Outlines

- Units get a 1 px ink outline on their outer edge only. Inner details use the dark step of their own ramp, not ink.
- Neighbouring units share no outline pixel. Each unit draws its own frame inside its own rectangle.
- People have no outline.
- Elevator cars get an ink outline. Shafts use slate walls with no outline.
- UI icons use the `obra-*` colors (`obra-ink` `#111111`, `obra-paper`, `obra-paper-shade`, `obra-yellow`, `obra-red`, `obra-blue`, `obra-green`, `obra-muted`) and a 2 px `obra-ink` outline, so they read on both `obra.paper` and `obra.yellow` blocks. Tower art never uses the `obra-*` colors.

## Shading

- Light comes from the upper left. The top and left edges of a shape use the light step of its ramp, the bottom and right edges use the dark step and the middle uses the base.
- No anti-aliasing, no gradients and no soft shadows. A pixel is one palette color.
- No dithering anywhere, the sky included.
- Every interior has a back wall, a floor and a small number of readable props (desks, beds, counters). Leave empty wall pixels so the room reads when zoomed out.
- No unit or prop sprite has a person in it. People are always drawn by the client on their own.

## Day and night

Every unit has a day and a night sprite. Night is drawn as its own sprite with the same layout: walls and props move one step down their ramp, window glass changes from glass to night, and lit windows use lamp with a lamp-glow centre. An occupied unit at night has lit windows. An empty unit at night has dark windows (night-deep).

## Unit states

| State | What it shows |
|---|---|
| empty | the bare room the client puts the seeded furniture on |
| occupied | furniture in use, lights on at night |
| dirty | hotel rooms only: unmade bed, leaf-dark and concrete-dark grime pixels on the floor |
| infested | hotel rooms only: the dirty sprite plus roaches as small wood-dark marks |
| burnt | charcoal and ink walls, no furniture, broken windows; one sprite for day and night |
| wedding | cathedral only: red carpet down the aisle, bows on the pews, flowers by the altar, a garland across the nave and the bell swinging; stained glass lit at night |

Stair, escalator, lobby and elevator sprites have no states, only day and night.

The cathedral has two states, `empty` and `wedding`. Its stained glass shows color by day. At night it is dark (night-deep) when empty and lit during a wedding.

The cinema (31 x 2) has `empty` and `show`: the screen is dark when empty and shows a film with a projector beam during a show, by day and by night. The seats are empty; the audience is drawn by the client. The party hall (24 x 2) has `empty` and `party`: the party adds a lit dance floor, streamers, balloons and confetti, and its windows glow at night only during a party. Both are one tall room, so there is no slab between their two floors.

## People

- There is one man model and one woman model. Everyone is drawn from them, and the client varies each person from a hash of the person id: skin tone, hair style and color, shirt style and color, lower body and color, height and build.
- The frame is 12 x 24. The head takes rows 1 to 8, the neck row 9, the torso rows 10 to 16, the legs rows 17 to 21 and the shoes rows 22 and 23. Eyes are in `eye` and cheeks in `cheek`.
- Each person has two views. `stand`, `idle_01` and `idle_02` face the front: the body is 8 px wide (columns 2 to 9), with arms on columns 2 and 9, two eyes and two cheeks. `walk_01` and `walk_02` are in profile facing right, and the client mirrors them for a person walking left: the torso is columns 4 to 7, one arm swings beside it, the head shows a nose, one eye and one cheek, and props hang from the profile hand. There is no front walk and no profile idle.
- The recolorable layers are drawn in white with cloud as the single shade. The client multiplies each layer by its color, so the palette-only rule applies to the layers and the runtime colors come from `apps/unity/Assets/TowerMagnate/Core/Looks/PersonLook.cs`.
- The client stacks the layers in this order: skin, pants, shirt, hair, then the fixed layer. Skin is at the bottom so clothes cover the arms and legs and bare skin shows where the clothes leave it.
- Shoes, eyes, cheeks, uniform parts (caps, apron, badge, tie, vest stripe) and carried things are drawn in their own palette colors in the fixed layer of each type and model.
- Uniform types keep fixed clothes colors (maid, security, builder, staff, vip) and still vary in skin, hair, height and build. The other types take clothes from a broad free palette.
- Stress has no sprites: stressed people look like everyone else.
- Walking uses 2 profile frames: in `walk_01` the legs are apart and the arm swings back, in `walk_02` the legs pass and the far foot is lifted. Standing uses `stand` plus two looping idle frames from the front; `idle_02` lowers the head and shoulders by one pixel.

People sprites are in `tools/art/src/groups/people.mjs`. The feet are on the bottom row, so the frame's bottom sits on row 42 of the floor.

| Type | Fixed parts | Carries |
|---|---|---|
| `worker` | collar and tie | briefcase |
| `resident` | none | nothing |
| `guest` | none | suitcase |
| `customer` | none | paper shopping bag |
| `maid` (woman only) | cloth-blue apron, cloud cap | nothing |
| `security` | ink cap, lamp badge, belt | nothing |
| `vip` | white shirt front, sunglasses, lamp lapel pin | nothing |
| `wedding-guest` | man: white shirt front, lapel pin; woman: white corsage | nothing |
| `bride` (woman, gown) | veil | bouquet |
| `groom` (man) | white shirt front and flower | nothing |
| `builder` | lamp hard hat and vest stripe | nothing |
| `staff` | wood apron, red cap | nothing |
| `staffbag` | the same as `staff` | black garbage bag |

Each layer has `walk_01`, `walk_02`, `stand`, `idle_01` and `idle_02`. The people atlas has 41 subjects:

| Layer | Subjects |
|---|---|
| skin | `people/skin-man`, `people/skin-woman` |
| pants | `people/pants-trousers`, `people/pants-shorts`, `people/pants-skirt`, `people/pants-gown` |
| shirt | `people/shirt-<model>-<style>`, style `tee`, `jacket` or `sweater` |
| hair | `people/hair-man-<style>`, style `short`, `curly` or `bald`; `people/hair-woman-<style>`, style `bob`, `long` or `bun` |
| fixed | `people/fixed-<type>-<model>` |

Uniforms fix the shirt style (maid, staff, staffbag, builder and bride wear `tee`; security and groom wear `jacket`) and the lower body (the maid a skirt, the bride a gown, the other uniforms trousers). Residents and guests pick their lower body: a man trousers or shorts, a woman a skirt or trousers. Everyone else wears trousers (man) or a skirt (woman).

At runtime the client picks the model, styles, colors, height and build from the person id (the same on every frame and in a car or on a floor). A grown-up is 21 to 27 px tall (the old 14 to 18 times 1.5, a woman a little shorter) and 11 to 15 px wide; a child is 14 to 17 px tall and 8 or 9 px wide. The feet stay on the floor line. Skin has 9 tones, hair 16 colors, shirts 30 colors, trousers 15 colors and skirts 22.

`pnpm art:build` writes `docs/art/people-preview.png`, a sheet with one row per type and the man and the woman in each pose, in sample colors.

## Sprite ids

A sprite id is a path of lowercase segments joined by `/`: `<group>/<subject>/<variant>`. Words inside a segment use hyphens. The variant joins state, time of day and frame with underscores, in that order, leaving out the parts that do not apply.

Groups: `units`, `transport`, `people`, `structure`, `sky`, `ui`, `events`, `effects`, `rooftop`, `lobby`, and one group per interior kind (`office`, `condo`, `hotel`, `housekeeping`, `restaurant`, `fast-food`, `retail`, `lounge`, `library`, `gym`, `spa`, `coworking`, `daycare`, `medical`, `security`, `cleaning`, `obrador`, `pool`, `terrace`, `viewpoint`, `helipad`, `parking`).

| Example id | Meaning |
|---|---|
| `units/office/occupied_day` | office, occupied, daytime |
| `units/office/empty_night` | office, empty, at night |
| `units/single-room/infested_day` | single hotel room with roaches, daytime |
| `units/office/burnt` | burnt office, same at any hour |
| `transport/standard-car/open` | standard elevator car, doors open |
| `transport/stairs/day` | stairs, daytime |
| `people/skin-woman/walk_02` | skin layer of the woman model, walking, frame 2 |
| `people/hair-woman-bun/stand` | bun hair layer of the woman model, standing |
| `office/desk-v2/idle` | second drawing of the office desk prop |
| `structure/floor/day` | bare floor tile |
| `sky/day/top` | day sky tile, upper band |
| `ui/tool-bulldozer` | bulldozer tool icon |
| `ui/unit-office` | toolbar icon of a catalog unit |
| `ui/cat-hotel` | toolbar category icon |

Frame numbers have two digits and start at `01`. Ids in the atlas JSON are exactly these strings, with no `.png` suffix.

The full list of unit states, in the order scripts generate them: `empty`, `occupied`, `dirty`, `infested`, `burnt`, `wedding`. Times: `day`, `night`.

For people the subject is a layer and the variant is the action (`walk`, `stand`, `idle`) and the frame, so `people/shirt-man-tee/walk_01` is the tee shirt layer of the man model.

## Interior props and variants

The furniture of a unit's interior is drawn by the group of its kind (`tools/art/src/groups/office.mjs` and the others listed above) and placed by the client from a seeded layout (`InteriorSpecs.cs`). Every prop kind has 3 drawings of the same width and height: `<group>/<kind>/<look>`, `<group>/<kind>-v2/<look>` and `<group>/<kind>-v3/<look>`. The client picks one from the kind and the position of the prop (`Interior.VariantOf`), so a prop keeps its drawing from frame to frame, and falls back to the first drawing if a variant is missing. The three drawings differ in shape, not only in color.

## Structure and sky

Structure sprites are in `tools/art/src/groups/structure.mjs`. Each one has a `day` and a `night` variant. The night sprite is the day drawing with every material one step down its ramp and glass turned to night (`tools/art/src/night.mjs`), plus the lit lamps.

| Subject | Size | Use |
|---|---|---|
| `floor` | 12 x 48 | a built floor with nothing on it |
| `lobby-1`, `lobby-2`, `lobby-3` | 12 x 48, 96 or 144 | one lobby column for a lobby 1, 2 or 3 floors tall; `lobby-<n>-wall` is the same column without glass |
| `lobby-door-left`, `lobby-door-right` | 24 x 36 | the glass doors at each end of the main lobby |
| `sky-lobby` | 12 x 48 | sky lobby with a glass band, handrail and parquet |
| `basement` | 12 x 48 | an excavated basement level with nothing on it |
| `soil-1` to `soil-9` | 768 x 48 | unbuilt ground for basement levels S1 to S9, repeated sideways |
| `bedrock` | 768 x 48 | rock above the subway tunnel |
| `edge-left`, `edge-right` | 5 x 48 | outer wall, drawn just outside the first and last column of each floor |
| `basement-edge-left`, `basement-edge-right` | 5 x 48 | retaining wall beside basement levels |
| `roof`, `roof-left`, `roof-right` | 12 x 6, 5 x 6 | parapet above the top floor of each column, and its two corners |
| `parapet-left`, `parapet-right` | 5 x 12 | the taller parapet corners |
| `ruins` | 12 x 48 | a destroyed floor tile |
| `subway-tunnel`, `subway-tunnel-lamp` | 12 x 48 | one column of the S10 tunnel; place the lamp column every 4 tiles |
| `subway-tunnel-edge-left`, `subway-tunnel-edge-right` | 12 x 48 | the first and last column of the tunnel, closed by a concrete bulkhead on the outer side |

### Rooftop props

The `rooftop` atlas has 8 props with `day` and `night` sprites: `vent` (12 x 9), `antenna` (12 x 27), `stack` (12 x 17), `air-conditioner` (24 x 14), `dish` (24 x 17), `water-tank` (24 x 24), `air-conditioner-bank` (36 x 14) and `penthouse` (36 x 20). Widths are whole tiles and the bottom row rests on the parapet. The client draws them on every roof span that has nothing built above it, chosen from the level and column, so they are the same on every frame and reload. They are decoration only: no cost, no grid space, not clickable, and they disappear when something is built above. The night versions use `toNight`, and the antenna tip lights up in lamp colors.

### Lobby props

The `lobby` atlas has 14 floor props with `day` and `night` sprites: `side-table` (12 x 21, with a lamp), `coffee-table` (24 x 11), `armchair` (12 x 15), `loveseat` (24 x 15), `sofa` (36 x 15), `plant-small` (12 x 17), `plant-tall` (12 x 30), `flower-vase` (12 x 21), `flower-pot` (12 x 17), `reception-desk` (36 x 20), `bench` (24 x 12), `floor-lamp` (12 x 30), `notice-board` (12 x 27) and `umbrella-stand` (12 x 18). It also has 7 wall pictures: `picture-abstract` (12 x 14), `picture-portrait` and `picture-vase` (12 x 17), `picture-pair` (24 x 12), `picture-hills` and `picture-sea` (24 x 15) and `picture-mountains` (36 x 17). Widths are whole tiles, every prop is lower than the lobby ceiling and its bottom row rests on the lobby floor. The client places them on the bottom row of every lobby run, chosen from the level and column: about one prop per 4 to 6 tiles, never overlapping, and never in the 3 tiles at each end of a main lobby where the glass doors stand. Sky lobbies get only plants and benches. They are decoration only: no cost, no grid space, not clickable. The night versions use `toNight`, and the two lamps light up in lamp colors. Lobbies have no columns.

Unbuilt soil uses `soil-1` to `soil-9` for levels S1 to S9 (`soil-1` has grass on top), `bedrock` under them and `subway-tunnel` across the whole site at S10.

Sky sprites are in `tools/art/src/groups/sky.mjs`. The times are `day`, `dusk` (sunrise and sunset) and `night`.

| Subject | Size | Use |
|---|---|---|
| `sky/<time>/top`, `middle`, `horizon` | 96 x 48 | sky bands from the top of the view down; repeat `horizon` down to the ground |
| `sky/skyline/<time>` | 192 x 72 | distant city, bottom on the ground line, repeats sideways |
| `sky/hills/<time>` | 192 x 24 | hills behind the skyline, repeats sideways |
| `sky/cloud-a/<time>`, `sky/cloud-b/<time>` | 36 x 12, 24 x 9 | drifting clouds |
| `sky/sun/day`, `sky/moon/night` | 18 x 18, 15 x 15 | sun for day and dusk, moon for night |

Stars are part of the night `top` and `middle` bands. `pnpm art:build` also writes `docs/art/structure-preview.png`, a 2x cross-section at day, dusk and night that uses every structure sprite.

## Elevators

Elevator sprites are in `tools/art/src/groups/transport.mjs`. They are indoors, so they have no day or night variant. Standard and service shafts are 4 tiles wide (48 px) and express shafts 6 tiles (72 px), as in rule C-33 of the construction design.

| Id | Size | Use |
|---|---|---|
| `transport/<type>-shaft/body` | 48 or 72 x 48 | one level of shaft, repeated on every level it serves; `body-open` and `brick` are the see-through and bare-brick backs |
| `transport/<type>-shaft/top` | 48 or 72 x 48 | machine room with sheave, motor and cables, drawn just above the top level |
| `transport/<type>-shaft/bottom` | 48 or 72 x 48 | pit with tension sheave, buffers and concrete base, drawn just below the lowest level |
| `transport/<type>-car/open`, `closed` | 48 x 48, express 72 x 48 | the car, doors open or closed |
| `transport/<type>-shaft/landing` | 48 or 72 x 48 | hall door frame on every level where the car stops, drawn over the body and under the car |
| `transport/call-button/idle`, `up`, `down`, `both` | 5 x 11 | call panel at the right edge of the shaft, row 18 of the level; a lit button is a waiting call |

The types are `standard`, `service` and `express`. The beam across the shaft at each slab tells the types apart: plain slate for standard, lamp and ink stripes for service, cloth-blue for express. `pnpm art:build` writes `docs/art/transport-preview.png`, a 3x sheet with each shaft and its car.

## Stairs and escalators

Stairs and escalators are in `tools/art/src/transport/walkways.mjs` and have day and night variants. Stairs are 72 x 60: a 48 x 48 flight, 4 tiles wide and one level tall, with 12 spare columns on each side and 12 spare rows on top for the steps and handrail that stick out. The client draws them at their own size from 1 tile left of their cells (`TransportGeometry.cs`). Escalators are 96 x 96, 8 tiles wide and two levels tall: two tiles of flat landing on each side and a 1:1 flight over the middle 4 tiles, from the floor of level L to the floor of level L+1.

| Id | Use |
|---|---|
| `transport/stairs/<time>` | a concrete flight of eight steps with a wood handrail |
| `transport/escalator/<time>_01` to `_04` | escalator going up to the right; the four frames loop |

`pnpm art:build` writes `docs/art/walkway-preview.png`, a 3x sheet with the stairs and each escalator frame over two levels, day above night.

## Level ruler

The ruler is in `tools/art/src/groups/ui.mjs` and has no time variant. `ui/ruler-background` (24 x 48) is one level of the strip on the left edge of the view. `ui/ruler-plate` (20 x 13) goes on top of it at (1, 9), and the hovered level uses `ui/ruler-plate-hover`, lit in lamp. The client writes the label (`12`, `S3`) in ink on the plate.

## Hotel

Hotel sprites are in `tools/art/src/units/hotel.mjs` and `tools/art/src/units/housekeeping.mjs`.

| Subject | Size | States |
|---|---|---|
| `single-room` | 48 x 48 | empty, vacant, closed, occupied, sleeping, dirty, infested |
| `double-room` | 72 x 48 | empty, vacant, closed, occupied, sleeping, dirty, infested |
| `suite` | 120 x 48 | empty, vacant, closed, occupied, sleeping, dirty, infested |
| `housekeeping` | 180 x 48 | empty, occupied |

Every state has a `day` and a `night` sprite. Hotel rooms have cloud walls with a concrete-light wainscot, a red carpet, a lamp-colored room number above the door and a bed with the headboard on the right. An empty room has a made bed and a closed door. An occupied room adds a suitcase, a red tag on the door handle and lit lamps, and its windows are lit at night. A dirty room has an unmade bed, a towel on the floor and grime pixels. An infested room is the dirty room with roaches on the walls, the bed and the floor, so it reads even at night. Housekeeping is a service room with linen shelves, washers, a sink and laundry carts; in the occupied state the door is open. The maids are drawn by the client, not in the sprite.

`pnpm art:build` also writes `docs/art/hotel-preview.png`, a 2x sheet with one row per hotel subject and every variant left to right.

## Service facilities

Service sprites are in `tools/art/src/units/services.mjs`. Each subject has `closed` and `occupied` sprites for `day` and `night`, and one `burnt` sprite. A unit with seeded furniture also has a bare `empty` room. None of these sprites has a person in it.

| Subject | Size | Occupied shows |
|---|---|---|
| `security` | 192 x 48 | lit monitors at the desk |
| `medical-center` | 312 x 48 | made beds and lit equipment |
| `recycling-center` | 300 x 96 | running sorter, loaded conveyor |
| `parking-ramp` | 192 x 48 | a car on the ramp |
| `parking-space` | 48 x 48 | a parked car |
| `subway-station` | 360 x 144 | a train at the platform |

The recycling center and the subway station have 2 and 3 floors, so `roomShell` takes a floor count. The parking units have no windows, so their night sprite is the day drawing one step darker. The subway station has skylights on its top floor.

The burnt sprite comes from `toBurnt` in `tools/art/src/burnt.mjs`. It works on any unit sprite: it keeps the ink frame and the slabs, turns the room into charcoal with soot that thickens toward the ceiling, covers each floor in rubble with a few embers and breaks the windows it is given. Pass the unit's window list so the broken panes land where the glass was.

The service shaft has a maintenance hatch, `transport/service-shaft/hatch` (15 x 21), a gray door with lamp and ink hazard stripes.

`pnpm art:build` also writes `docs/art/services-preview.png`, one row per service subject.

## Building the art

`pnpm art:build` draws every sprite group in `tools/art/src/groups` and rewrites the generated files. Each group is one module with a `name` (one of the groups above) and a `draw()` function that returns `{ id, canvas }` pairs. A new group is added to `tools/art/src/groups/index.mjs`.

The build writes one PNG per sprite to `assets/sprites/<id>.png` and one atlas per group to `assets/atlases/<group>.png` and `assets/atlases/<group>.json`. The JSON uses the PixiJS 8 spritesheet hash format, and ids ending in `_01`, `_02` and so on are listed as animations. The output depends only on the drawing code, so two builds give byte-identical files. The generated files and the previews in `docs/art` are not committed, except `docs/art/people-preview.png`. `scripts/unity/sync.ps1` runs `pnpm art:build` and copies the atlases to `apps/unity/Assets/StreamingAssets/Art`, and every Unity test, screenshot and performance script runs it first. The art tests are in `tools/art/test` and run with vitest from `tools/art`.

## Event animations

Event sprites are in `tools/art/src/groups/events.mjs`, in the `events` atlas, and have no day or night variant. `events/wedding-bell/swing_01` to `_04` (48 x 39) is the cathedral bell hanging from a yoke at the top of the frame. The frames swing left, through the middle, right and back, so the client loops them in order over the belfry. `events/wedding-petals/burst_01` to `_04` (48 x 48) is a petal burst at the door. Its origin is the bottom center, 6 px above the slab line, and the petals spread, fall and shrink over the four frames. Petals use white, cloud, lamp-glow and cloth-red. `pnpm art:build` writes `docs/art/events-preview-1x.png` and `docs/art/events-preview.png` (4x).

## UI icons

Icons are in `tools/art/src/icons`, drawn from 16 x 16 character maps. Ids are `ui/tool-{inspect,bulldozer,car}`, `ui/unit-{unitId}`, `ui/cat-{categoryId}`, `ui/star-full`, `ui/star-empty`, `ui/money`, `ui/population`, `ui/window-{map,finances,followed,news}`, `ui/alarm`, `ui/lock` and `ui/weather-{sun,cloud,rain,moon}`. The tool, category, unit, money and population maps are drawn in the tower palette and `toObra` in `tools/art/src/icons/obra.mjs` recolors them with the `obra-*` colors and thickens the outline to 2 px. The window icons, the alarm, the lock and the weather icons are drawn directly in `tools/art/src/icons/windows.mjs`. The filled star is solid `obra-ink` and the empty star is a 1 px `obra-muted` outline, as the status bar spec says. `ui/alarm` is 16 x 16, the news line shows it at 1x. `ui/lock` is the 8 x 8 badge for locked tools: a yellow lock on an ink square. `pnpm art:build` writes `docs/art/ui-icons-preview.png` (4x) with every icon.

## Event effects

Effects are in `tools/art/src/groups/effects.mjs` and form the `effects` atlas. Animated effects are numbered `_01`, `_02` and so on, so the atlas JSON lists them as animations.

| Id | Size | Frames | Used for |
|---|---|---|---|
| `effects/fire/flame` | 12 x 24 | 4 | one burning column |
| `effects/fire/front` | 12 x 12 | 3 | the column the fire reaches next |
| `effects/smoke/puff` | 12 x 15 | 4 | smoke rising over a fire |
| `effects/bomb/blast` | 48 x 48 | 5 | bomb explosion, the last frame is smoke |
| `effects/bomb/rubble_a`, `rubble_b` | 12 x 48 | 1 | rubble pile on a destroyed cell |
| `effects/roach/crawl` | 12 x 8 | 3 | cockroach |
| `effects/helicopter/fly` | 38 x 20 | 3 | helicopter facing right, flip for the other way |
| `effects/helicopter/water` | 24 x 24 | 3 | water drop that ends in a splash |
| `effects/santa/sleigh` | 84 x 33 | 3 | sleigh with a sack and two reindeer facing left |
| `effects/treasure/chest` | 21 x 14 | 3 | treasure chest with a moving glint |
| `effects/burnt/overlay` | 12 x 48 | 1 | soot over one floor tile |

`pnpm art:build` also writes `docs/art/effects-preview.png` (4x), one row per effect.

`events/wedding-couple/walk_01` and `_02` (24 x 24) are the bride and groom walking side by side, and `events/wedding-couple/stand` is the pair standing. They face right like every person and are drawn with the bride and groom layers stacked in fixed colors, so the feet are on the bottom row.
