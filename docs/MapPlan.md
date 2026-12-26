# Car Party: map master plan

Status: plan only. Nothing in this document has been built yet. It is the brief for the map waves.
Author: map designer pass, 2026-11-05.
User direction (translated): review every map; maps of one mode must not feel like the same map re-skinned; every theme
unique across the whole game; at least 4 maps per mode; no z-fighting; nobody falls out of the world; high quality.

---

## 0. Summary: mode to maps

The status column uses these labels:
- **K**: keep as it is (z-fix only).
- **R**: keep the theme but give it a new layout.
- **T**: keep the layout but give it a new theme.
- **N**: new map.

| # | Mode (Turkish UI) | Maps (status) | How built |
|---|---|---|---|
| 1 | FUTBOL | Stadyum (K), Plaj Kupası (R), Sokak Kafesi (K), Volkan Kalderası (N), Buz Fiyordu (N) | scenes |
| 2 | SUMO | Dev Pikap (its own turntable deck, was 01 dohyo), Dev Langırt (its own pinball playfield, was 02 hexagon), Gökdelen Tepesi (T of 03 cross), Yörünge İstasyonu (its own wheel, was 04 donut), Kıyamet Stadyumu (T of 05 tiers), Yüzen Pazar (T of 06 islands) | scenes + SumoArenas.fbx |
| 3 | TAÇ KAPMA (King of the Hill) | Sirk Çadırı (N), Dev Doğum Günü Pastası (N), Dev Satranç Parkı (N), Deniz Feneri Kayası (N) | new scenes + HillArenas.fbx |
| 4 | YARIŞ | Anadolu Grand Prix (K), Ege Sahil Yolu (K), Kartal Geçidi (K), İskoç Yaylaları (N) | scenes |
| 5 | SAVAŞ YARIŞI | Askeri Poligon (N), Pamukkale Travertenleri (N), Dinozor Vadisi (N), Gelecek Şehri (N) | scenes. Shipped: it no longer shares the race tracks. |
| 6 | DRİFT KRALI | Konteyner Limanı (day/night), Kızıl Çöl, Rize Çay Vadisi, Uluslararası Havalimanı | track generator (menu Car Party/Drift Generator) + DriftCourse |
| 7 | BOMBA | Bomba Fabrikası (K), Hurdalık (K), Taş Ocağı (K), Metro İstasyonu (N) | code |
| 8 | ÇÖKEN ZEMİN (Spleef) | Kristal Mağara (N), Cam Sera (N), Opera Sahnesi (N), Dev Yapboz (N) | code. Retires sky / lava / glacier. |
| 9 | SAYI KAPMACA | Disko (R), Bataklık Nilüferleri (T+R of Orman Gölü), Yarışma Stüdyosu (N, replaces Gök Karesi), Arı Kovanı (N) | code |
| 10 | KIRMIZI IŞIK | Oyun Parkı (K), Lale Bahçeleri (N, replaces Şehir Caddesi), Şantiye (R), Gece Müzesi (N) | code |
| 11 | BAYRAK KAPMA | Golf Kulübü (T of Gökyüzü Çayırı), Orman Kampı (R), Mars Üssü (R), Korsan Koyu (N) | code |
| 12 | DEMOLITION DERBY | Toprak Arena (K), Çiftlik Çamuru (R), Gladyatör Kolezyumu (N, replaces Liman), Kaykay Parkı (N) | code |
| 13 | KRAL ARABASI | Turnuva Meydanı (T+R of Kale Bahçesi), Çöl Kalesi (R), Oyuncak Odası (N, replaces Buz Kalesi), Batık Atlantis (N) | code |
| 14 | LABİRENT | Çit Labirenti (K), Mısır Tarlası (R), Antik Tapınak (R), Dev Kütüphane (N) | code (generator variants) |
| 15 | MAYIN TARLASI | Cephe Hattı (K), Dev Mayın Avcısı (N), Savana (N), Tuz Gölü (N); Dağ Cephesi, Çöl Cephesi (docs/FrontGenerator.md) | code; generated scenes |
| 16 | BOYA SAVAŞI | Boya Fabrikası (N), Buz Gölü (N) | scene (Blender) |
| 17 | TRON | Sanal Izgara (K), Derin Okyanus Çukuru (N), Retrowave Gün Batımı (N), Aurora Taş Çemberi (N) | code |
| 18 | GECE AVI | Lanetli Köy (K, one corner changed), Gece Hayvanat Bahçesi (N), Dev Mantar Ormanı (N), Sular Altındaki Kasaba (N) | code |
| 19 | TRAFİKTE SAKLAMBAÇ | Merkez Şehir (K), İstanbul Mahallesi (N), Banliyö (N), Neon Tokyo (N) | code (TrafficCity presets) |
| 20 | HIRSIZ POLİS | Kıyı Mahallesi (CityGen, `Map_Cops_Gen_Kiyi`); Kıyı Şehri, Kapadokya, Altına Hücum Kasabası ve Hapishane Adası kaldırıldı (2026-12-16/17) | scenes |
| 21 | PARK USTASI | AVM Otoparkı (K), Açık Hava Sineması (N), Otoyol Dinlenme Tesisi (N) | scenes |
| 22 | DYNO | Motorsport Atölyesi (K), Mahalle Sanayisi (N), Ar-Ge Laboratuvarı (N), Yeraltı Tuning Garajı (N) | Atölye: scenes by player count; the other three built in code |
| 23 | AKROBASİ YARIŞI | Gökyüzü Pisti (K), Aquapark Kaydırakları (T of Duvar Ustası), Saat Kulesi (T of Spiral Kule), Rüzgâr Santrali (T of Uçuş Hattı), Mini Bahçe (T of Yılan Yolu) | code |

Totals: 23 modes and 96 maps. Of these, 21 are kept as they are (z-fix only), 9 keep their theme with a new layout,
15 get a new theme (some with a new layout as well), and 51 are new. Section 6 has the full table of themes, with no duplicates.

---

## 1. What exists today (inventory)

The modes are registered on the GameManager in `Assets/_Game/Scenes/Playground.unity`, which has the `mapScene` and
`mapScenes` fields. Code arenas use `GameMode.CodeMapCount` / `MapChoice`. Each `*.Arenas.cs` partial has
`const int Arenas`, `ArenaNames`, `onlyArena` and `PickMapChoice()` (never the same arena twice in a row). Arena centres
float at y = 300 in the sky, each at its own XZ, so the arenas never overlap.

| Mode | Script | Maps today | Gameplay constraint the layout must provide | Fall handling today |
|---|---|---|---|---|
| Futbol | FootballMode.cs | Map_Football (stadium), Map_Football_Beach, Map_Football_Street (night cage) | Pitch on X: red goal at -X, blue at +X. Goals whose posts slide in during the last minute (NarrowTo). Space under the pitch to park `ball2`. `ballOutHeight`. A closed box so the ball never leaves. | Ball: `ballOutHeight`. Cars: none. The walls are the only guard. **Z-fighting reported by the user.** |
| Sumo | SumoMode.cs + SumoArenaSet | 6 scenes `Map_Sumo_01..06`, all the same "sky islands" look | `ARENA_` roots in SumoArenas.fbx: `ROAD_` floor, `SOLID_` rim and obstacles, `rot` rotators, `brk` breakables, 8 spawns, hill ring, `rmax`. Hazards: heave patch, sweep bar, wind, boulders, sudden death. | Below `EliminationHeight` is out. Falling off is the game. |
| Taç Kapma | KingOfTheHillMode.cs | Shares Sumo 01, 02 and 05 | A ring at the centre (`hill`, `hill_r`), room for 8, a platform you can be shoved off. Gusts and boulders through the ring. | `fallHeight`, then respawn. |
| Yarış | RaceMode.cs + RaceTrackSet | GrandPrix, CoastalRoad, MountainPass | Closed loop, checkpoint gates, `fallY` per track, a reset to the last gate. | `fallY`, then the last gate. |
| Savaş Yarışı | CombatRaceMode.cs | Same 3 race scenes | As race, plus rows of pickup boxes every ~170 m (`pickupLateral` 4.5 m): needs road at least 12 m wide and straights for aiming. | As race. |
| Drift | DriftMode.cs, DriftCourse(s) | Port (day/night toss), Pass (mountain meadow, golden hour), Canyon (red lakebed) | Closed course line with corner radii, drift zones at the corners, walled both sides, a grid. | y < centre - 10, then respawn. |
| Bomba | BombMode.Arena/Yards.cs | Factory, Scrapyard, Quarry (code, 140 m yard in the sky) | A walled yard, start ring round the middle, a road graph for bots (BotNavGraph), cover and loops to chase round, one moving hazard (crane / magnet / boulder). | `FallY = centre - 8`, then eliminated. **Z-fighting reported by the user.** |
| Çöken Zemin | SpleefMode(.Arenas).cs | Sky platform, Lava lake, Glacier: the same square grid, carved | Cell grid (`cellsPerSide` 25, two car lengths a cell), `CarveFloor` shape, launcher cells. | `Fell(centre - fallDepth)`, then out. |
| Sayı Kapmaca | NumberFloorMode(.Arenas).cs | Sky tiles, Disco, Forest lake: the same 10x10 grid | 100 cells a little larger than a car; cells vanish and return. | `Fell`, then out. |
| Kırmızı Işık | RedLightMode(.Arenas).cs | Playground, City avenue, Building site: the same 360 m straight strip, same obstacle seed | A long strip, light and watcher at the finish, quarter-line checkpoints. | local y < -10, then back to the checkpoint. |
| Bayrak Kapma | CaptureTheFlagMode(.Arenas).cs | Sky meadow, Forest camp, Mars: same layout (140 x 76) | Two bases, symmetric, middle and flank cover, ramps. | y < centre - 8: flag dropped, respawn. |
| Derby | DerbyMode(.Arenas).cs | Dirt arena, Farm mud, Harbour quay at night: same oval | A walled bowl, a repair kit near the middle, room to build speed. | `Fell(centre - 10)`. |
| Kral Arabası | KingCarMode(.Arenas).cs | Castle garden, Desert kasbah, Ice castle (fields differ a little, castles in the same place) | A castle at each end (king spawns), bot castle roads (`ArenaRoadPoints`). | y < centre - 10, then back to spawn. |
| Labirent | LabyrinthMode(.Themes).cs | Hedge, Corn, Temple: same generator | 8 symmetric regions, `quadrantCells`, mist past a sight circle, three camera views below wall height, a breakable wall. | y < centre - 10. |
| Mayın Tarlası | MineRaceMode.cs | 1: walled dirt strip | Cell rows, hidden mines, crossed / blown cell marks, a path always exists. | y < centre - 10. |
| Boya Savaşı | PaintMode.cs | 1: square floor in the sky, low rim (1.4 m) | 48 x 48 paint cells on one texture quad, bombs fall onto it. | `Fell(centre - fallDepth)`, but the rim is only 1.4 m: a car can be launched over it. |
| Tron | TronMode.cs | 1: dark square in the sky (half 90 m) | Flat floor (trails judged in 2D), an edge that shrinks to `minHalf`, a solid outer wall. | `Fell(centre - 8)`. |
| Gece Avı | NightHuntMode.cs | 1: cursed village (chapel, graveyard, dead forest, hamlet, burnt farm, scrapyard, crypt) | A closed area, a hunter start, hider spawns round the edge, cover, dark and fog. | y < centre - 10, then spawn. |
| Trafikte Saklambaç | TrafficHuntMode.cs, TrafficCity | 1: downtown grid | A lane graph for TrafficSim (right-hand, one lane each way), a nav graph, a police station. | y < centre - 10, then respawn. |
| Hırsız Polis | CopsAndRobbersMode.cs | Map_Cops_Gen_* (CityGen) | Police station, hideout, escape zones, gold spawns, `Soaked` water put-back. | `fallHeight` or Soaked, then put back. |
| Park Ustası | ParkingMode.cs | 1: Map_Parking (mall garage, baked light) | Rows of bays (target cells), parked-car slots, pillars. | Scene walls. No kill plane in code. |
| Dyno | DynoMode.cs | 1 workshop, baked per player count (Map_Dyno_01..07) | 1-8 bays on rollers, a shared camera, a megascreen; the third miss blows the engine: out. | n/a (cars are fixed). |
| Akrobasi | StuntRaceMode.cs, StuntTrack | 5 tracks, all sky: Sky, Walls, Tower, Flight, Snake | Pieces: straights, banks, spirals, wall rides, loops, kickers; checkpoints at the piece ends. | killY under the track, then the last checkpoint. |

Theme collisions today:
- **Sky:** 13 maps (6 sumo, spleef, number floor, CTF meadow, paint, tron, stunt sky; the red-light strip floats in the void).
- **Hedge garden twice:** labyrinth hedge maze and the king's castle garden.
- **Ice three times:** king's ice castle, spleef glacier, and football (planned).
- **Lava twice:** spleef lava lake, and football volcano (planned).
- **Harbour at night twice:** drift port night and derby harbour quay.
- **Mountain pass twice:** race MountainPass and drift Pass.
- **Forest lake / forest camp:** too close.
- **City three times:** red-light avenue, traffic hunt and cops.
- **Shared maps:** King of the Hill uses the sumo islands. (The combat race shared the race tracks until wave 5.)
- **Scrapyard twice:** the bomb scrapyard, and the night hunt's scrapyard corner.

---

## 2. Global rules (apply to every map)

### 2.1 Theme and layout uniqueness
1. One theme per map in the whole game. The table in section 6 is the registry: add a row before building a map.
   Near-duplicates count. One biome / material family / landmark type (ice, lava, sky, harbour, forest, city grid,
   castle, temple...) has one owner.
2. Within a mode, every map differs on at least three of these axes:
   - outline shape
   - route structure (open / lanes / loop / branching)
   - verticality (flat / two levels / bowls / ramps)
   - cover density
   - chokepoints
   - moving hazard
   - lighting / time of day

   Re-skinning a layout is not allowed. Each layout section below names its axes.
3. Every map has:
   - one **signature set piece**, readable from the default camera;
   - one **ambient animation** (spinning, swaying, flying, flickering);
   - its own **light rig** (sun angle and colour, fog colour and density, ambient, post grade).

   The light rig values sit in the arena's `Build<Theme>()` or the scene's lighting asset.
4. Theme readability within 2 seconds: floor material, wall material and skyline each say the theme on their own.

### 2.2 No z-fighting: the rulebook
Z-fighting is coplanar overlapping faces, or a face lying inside another. Sources found in this codebase:

| Source | Where | Rule |
|---|---|---|
| Wall pieces stretched `each + 0.02f` | CTF `WallRun`, RedLight `SideWall`, Bomb `PieceWalls`, Derby walls | Neighbouring pieces overlap 2 cm, so their front and back faces are coplanar over that strip and flicker at every joint. Make the models without end caps and lay them at exactly `each` (no overlap), **or** keep the overlap and inset every other piece by 3 mm (alternate the thickness, e.g. 1.000 / 0.994 m). |
| A prop's bottom face on the floor's top face | Every `ArenaKit.Box` dressed with a model whose base sits at y = 0 on a floor box whose top is y = 0 | In Blender the props get **no bottom face** (`skip=("-z",)`). In code, props sink 1 cm into the floor (`at.y - 0.01`). |
| Flat marks (lines, zebra, zone discs, decals) on floors | FlatMarks, football pitch lines, bomb plaza paint, parking bays, drift zones | A fixed height ladder above the floor's top: **asphalt / grass 0, paint lines +0.015, decals and logos +0.03, glowing zones +0.05, puddles / oil +0.07**. Never two layers on the same rung where they overlap. Large flat layers (> 30 m) at least +0.02, because of depth precision at camera distance. |
| Stacked boxes touching face to face (containers two high, crates, scrap cubes) | Bomb factory containers, scrapyard cubes, quarry piles | The upper box's faces must not be coplanar with the lower box's sides: offset the upper 5-10 cm sideways, or make it 2 cm smaller. Add a 1 cm vertical gap or no bottom face. |
| Two models built in one Blender file that share a plane (a band painted round a box) | Football goals, stands | Bands as separate geometry with `skip=` on the faces under them, as the brief says. Run `ArtSource/ZFix/_build/zfix_v22.py` / `ZFix2/zfix2.py` on every exported FBX. |
| Water / lava planes meeting the ground | Lake, sea, canal edges | Water plane ≥ 5 cm below the bank's lip, and the bank faces go below the water. |
| Far coplanar terrain skirts / backdrops | Big ground under sky arenas | One skirt per arena, at least 2 m below anything else. Never two big planes at the same height. |

**Tooling, one gate for every wave:**
- **(a)** Blender side: every new build script ends with `F.check_mesh` plus a coplanar-overlap scan per exported FBX.
  Reuse `ArtSource/ZFix/_build/zscan*` / `raycmp.py`. The report must show 0 overlapping coplanar pairs larger than
  1 cm².
- **(b)** Unity side: a new EditMode test, `ArenaZAudit` (Editor/Tests), for every code arena and every map scene:
  1. Build the arena. For a code arena: `onlyArena = i`, call BuildMap.
  2. Gather the world-space triangles of every renderer.
  3. Bucket them by plane, at 1 mm and 0.5° tolerance.
  4. Fail when two triangles from different renderers or submeshes share a plane and overlap by more than 1 cm².

  It runs headless (batchmode, `-runTests`), so it fits the "only the Unity owner runs it" rule. The waves use it as
  their gate.
- **(c)** Visual check: the playtest contact sheet (`Tools/playtest.sh`) takes 4 low-angle shots per map. Z-fighting
  shows best at grazing angles.

### 2.3 Nobody falls out of the world: the rulebook
Each map states its **edge type**, and the build must honour it:

| Edge type | Use | Requirement |
|---|---|---|
| **Wall** (non-elimination modes: football, derby, CTF, king, bomb, paint, red light, mine race, night hunt, labyrinth, parking, drift, traffic, cops) | Every edge the car can reach | Solid collider at least **2.4 m** high. **3.5 m** next to any ramp, kicker, bowl or bumper that can launch a car. Plus an **invisible containment shell**: box colliders 12 m tall round the play area (layer `ArenaShell`, no renderer). Over open arenas, also an invisible ceiling at +25 m. |
| **Drop** (sumo, KotH, spleef, number floor, tron edge, stunt) | Falling off is the mechanic | Visible lip. A **kill plane 8-12 m below** the floor. The mode's response is out / respawn. Below the kill plane there is a themed backdrop (sea, city, space), never a bare void the car can fall through for seconds. |
| **Water** (rivers, canals, moats inside arenas) | Hazard or obstacle inside a wall | Either shallow (≤ 0.4 m: slows, drivable), or deep with a `Soaked` trigger that puts the car back (the cops pattern). Never deep without a trigger. |

Code-side safety nets:
1. A **shared fall guard in GameMode**. A `protected virtual float WorldFloorY` defaults to `ArenaCentre.y - 20`. The
   base class checks every car each second: below it (and not `TeleportPending`), it calls the mode's
   `OnFellOutOfWorld(p)`. The default is `PlaceAtSpawn`. The elimination modes override it with `Eliminate`. The guard
   catches any map whose mode forgot a check. Today Football, Parking and Paint (low rim) have none.
2. The Paint rim goes from 1.4 m to 2.4 m, plus the shell. The rim art stays low, with an invisible collider above it.
3. Scene maps get one `KillVolume` prefab (a big trigger box 30 m under the lowest road) that calls the same hook. The
   map validator below checks that it is there.
4. Ramps: no ramp lip within 15 m of an outer wall unless the wall there is 3.5 m. The validator checks ramp positions
   against the wall height.
5. Respawn spots: every map lists its spawns. The validator drops a car on each and checks that ground is found within
   2 m below.

**Map validator** (one EditMode test, `MapSanity`, for every map). It checks:
- spawns on ground;
- the shell or kill volume is there;
- no ramp near a low wall;
- bot nav nodes are on ground;
- ArenaZAudit passes.

It also runs a **launch test**: 8 cars with a scripted 40 m/s shove from the centre at 16 headings, plus a boost
off every ramp. The test asserts that no car ends up outside the shell or below WorldFloorY without the mode's response.

### 2.4 Build conventions (how a map is made)
- **Code arenas** follow the existing pattern:
  - `Arenas`, `ArenaNames`, `onlyArena`, `PickMapChoice` in `<Mode>.Arenas.cs`.
  - A new layout gets its **own `Build<Theme>()` method** with its own spawns, cover list, bot data (road points /
    BotNavGraph / BotGrid) and art prefix `<Mode><Theme><Part>`.
  - Shared mode logic (scoring, phases) stays untouched.
  - Large partials split per theme: `<Mode>.Arena.<Theme>.cs`.
- **Models:** one Python build script per mode wave, in `ArtSource/Party/_build/`, using `build_bomb_factory as F` and
  `arena_lib as A` as in the brief:
  - Exports go to `Assets/_Game/Art/Resources/Party/<Key>.fbx`.
  - Renders go to `ArtSource/Renders/`.
  - Colours are palette cells only.
  - Tri budgets: small props < 1500 tris, walls < 2500, floors < 9000.
  - Sizes below are the `dims` (X width, Y length, Z height) in metres.
- **Scene maps** (football, sumo, hill, race, combat, drift, cops, parking, dyno): Blender builds the FBX (`ArtSource/Arenas/_build`). An editor builder (`*MapBuilder.cs` /
  PrototypeBuilder.Auto, per the user's no-manual-steps rule) assembles the scene, lighting, probes and bake. The
  `mapScenes` list in Playground.unity changes in the same commit.
- **Sky placement:** code arenas stay at y = 300 at their own XZ. The theme supplies the world round them:
  - a ground skirt / backdrop 20-60 m below (terrain, sea, city, space);
  - a skybox / fog;
  - far props (no colliders).

  Only Stunt "Gökyüzü Pisti" may show the pure sky.
- **Animations** are code-side transforms: Rotator.cs, PartyMotion.cs, ArenaHazards. Use no Animator controllers. Every
  moving hazard that touches cars is host-timed (PartyModeNet phase or server clock) so every machine sees it at the
  same moment.

---

## 3. Map designs per mode

Every map entry gives the same fields:
- **Theme / mood**: time of day and lighting.
- **Layout**: with an ASCII sketch where it helps.
- **Twist**: the gameplay twist.
- **Set pieces & animation**.
- **New parts**: key with dims in metres.
- **Edge**: the fall prevention.
- **Change**: what existing work changes.

Parts already in the project are reused where noted.

### 3.1 FUTBOL (scenes; wave 1)
> **Rebuilt (2026-12):** all five maps now stand on one pitch, `ArtSource/Arenas/_build/football_shell.py`: 82 x 56 m between
> the walls, rounded corners (10 m), a 2.5 m cove up a 3 m wall, goal mouth 14 x 6 m, invisible walls to a ceiling at 18 m,
> starts for 4 v 4. A theme (`football_<theme>.py` and `DressFootball<Theme>` in the editor builder) only adds colours,
> light, surroundings and life; the volcano keeps its two vents. The per-map layouts below (dunes, bowl and plateau,
> hockey rink with play behind the goals) are retired; their themes and set pieces still describe the maps.

Constraint recap:
- Pitch on X, goals at ±X.
- A closed box over the ball (walls + net / glass ceiling), so `ballOutHeight` is never reached in play.

Wave-1 first task: run ZAudit on the 3 scenes and fix the reported z-fighting. Likely culprits:
- pitch lines on grass at the same height;
- goal frame bands;
- stand seat rows on step tops;
- the street cage's painted court on asphalt.

Move them onto the height ladder (2.2).

**1. Stadyum (K)**
- **Theme / mood:** a modern stadium on a clear evening, floodlights on.
- **Layout:** classic rectangle with angled corner ramps. It stays the reference "pure" football map.
- **Change:** z-fix only.
- **Edge:** stands plus a glass wall, and a net ceiling (invisible collider at +18 m).

**2. Plaj Kupası (R)**
- **Theme / mood:** a tropical beach at noon. Turquoise sea, palm-log boards, a beach-bar stand.
- **Layout change:** four **sand dune banks** in the corners (quarter-pipes 8 m wide, rising 3.5 m) and a lifeguard tower
  behind each goal. The pitch is 10% wider and shorter than the stadium's: more aerial play off the dunes.
  ```
   /‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾\
  |dune            dune|
  |G      (  o  )     G|
  |dune            dune|
   \____________________/   sea beyond the -Z side
  ```
- **Twist:** a "tide" in the last minute: the tide line creeps in (visual only).
- **Set pieces & animation:** palm trees sway (Rotator wobble), gulls circle, beach balls bounce in the sea (no
  colliders).
- **New parts:**
  - `FootballBeachDune` (8 x 8 x 3.5)
  - `FootballBeachLifeguard` (3 x 3 x 6)
  - `FootballBeachGull` (0.8 x 0.6 x 0.2)
- **Edge:** the boards are 2.4 m. Behind each dune the wall is 3.5 m plus a net to +12 m. Kill volume under the scene.

**3. Sokak Kafesi (K)**
- **Theme / mood:** an urban cage at night, sodium lamps, graffiti.
- **Layout:** small and compact. The high fence is drivable as a wall ride.
- **Change:** z-fix (the court paint vs the asphalt).
- **Edge:** a fence 6 m high, with a net roof.

**4. Volkan Kalderası (N)**
- **Theme / mood:** a black basalt pitch inside an active caldera at dusk. Orange rim light from below, a red-brown
  sky, smoke columns, ash falling.
- **Layout:** an **octagonal bowl**, the whole edge a banked half-pipe (rising 4 m, radius 6 m), so every wall is a ramp.
  - A **raised basalt plateau** round the centre circle, 0.6 m high with soft 15° slopes, makes kick-offs bounce.
  - Two **lava vents** on the halfway line by the sidelines: every 20 s they glow, then puff, launching cars or the
    ball 6 m up. Host-timed. Implemented as the existing boost pad / ArenaHazards gust.
  ```
      ____________
    /   ~ vent ~   \
   |G    (plateau)  G|
    \___ ~ vent ~ __/
  ```
- **Twist:** the vents give a set-piece lob; aerial goals off the bowl walls.
- **Set pieces & animation:** the cones of the caldera rim with lava falls, which are emissive scrolling strips. Embers
  rise as a particle loop. The goals are carved obsidian gates with glowing cracks.
- **New parts:**
  - `FootballVolcanoPitch`: octagon 110 x 70, with the bowl and the plateau in one mesh, < 9000 tris
  - `FootballVolcanoGoal` (3 x 12 x 5, posts as separate sliding pieces `FootballVolcanoPost` 1 x 1 x 5)
  - `FootballVolcanoVent` (5 x 5 x 1.2)
  - `FootballVolcanoRim`: backdrop ring, no collider, 300 m across
  - `FootballVolcanoLavaFall` (6 x 1 x 20, emissive)
- **Edge:** the bowl lip goes up to 4 m, then a glass wall to 12 m and a ceiling collider at 20 m. The lava is only
  outside, behind the backdrop; nothing playable touches it.

**5. Buz Fiyordu (N)**
- **Theme / mood:** a frozen fjord at a blue-hour arctic morning, aurora fading. Snowy cliffs, a fishing hut village, a
  moored icebreaker.
- **Layout:** **hockey-style rink**: an oval with rounded corners and goals set **10 m in from the ends**, so play goes
  round behind the goals.
  - Low boards at 1.2 m, topped by clear glass panels to 4 m.
  - The ball rebounds off the round corners.
  ```
   (‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾‾)
   (   [G]          [G]   )   <- play behind the goals
   (______________________)
  ```
- **Twist:** play behind the goals, and banked boards. Optional: grip 85% via `CarHandling` for this map only. This is
  a tuning flag. Without it the map is visual ice only.
- **Set pieces & animation:**
  - The icebreaker's funnel smokes, and its searchlight sweeps.
  - Snow falls.
  - Penguins, re-skinned from the old Glacier props, waddle along the boards outside.
  - The goal nets have frost.
- **New parts:**
  - `FootballIceRink` (120 x 70 oval, ice surface with painted lines on the ladder)
  - `FootballIceBoards`: 10 m pieces, no end caps
  - `FootballIceGlass`: 10 m pieces, transparent
  - `FootballIceGoal`
  - `FootballIceShip` (backdrop 80 x 18 x 25)
  - `FootballIceHut` (4 x 4 x 4)
- **Reuse:** the old king's ice castle igloos and snowmen, and the spleef glacier icebergs, as backdrop here. Those
  modes give up the theme.
- **Edge:** boards 1.2 m plus glass 4 m, then a ceiling net at 16 m.

### 3.2 SUMO (scenes; wave 1)
Keep the six shapes. They are already distinct: round, hexagon with bumpers, cross with a sweeper, donut, tiers,
islands. Give each a **unique theme**, re-dressed in `sumo_arenas_a/b.py`. `ROAD_`, `SOLID_`, the spawns and `rmax`
stay, so SumoArenaSet keeps working; 8 players fit already. KotH stops using these (see 3.3). Each arena exports its
own backdrop (`DECO_<name>_env_*`) instead of the shared clouds and islets.

The edge on all six is **Drop**:
- the lip;
- the kill plane at `EliminationHeight` (8 m below the floor);
- a themed backdrop under it.

**1. Dev Pikap (made again from scratch; was the retheme of 01 dohyo)**
- **Theme / mood:** a giant DJ turntable in a night club. Violet haze, three spots from the lighting rig on the deck,
  neon on the walls, laser fans overhead; the dance floor and its crowd 40 m below.
- **Layout (as built):** a turntable's whole deck, not a plain disc.
  - The **deck** is a rounded rectangle 51 x 42 m, every edge of it a drop.
  - The **platter** (r 18.7 m: the record, r 17 m, and the rim with its four rows of strobe dots) is set flush into
    the deck, its middle the arena's. It turns and carries round whatever stands on it.
  - The platter comes within 2.1 m (a car's width) of the deck's **front, back and left edges**: three stretches of
    rim, their edge lights pink, where a shove off the record is a shove off the deck.
  - Between them the deck's two **left corners**: the strobe lamp with the START-STOP, 33 and 45 pads in the front
    one, the 45 adapter (a chrome puck) in the back one.
  - On the right the **arm board**, 11 m wide: the pitch fader's knob, the cue lever's housing, the tonearm's tower
    in the back corner.
  - The **tonearm** (30 m of it) rests along the right edge, 1.3 m in: a rail nobody is shoved through.
  - Cover: the spindle, the strobe lamp, the adapter, the pitch knob, the target light, the cue housing, the arm's
    rest post. Six loose yellow 45 adapters are the breakables.
  - Starts 1 to 8 stand on the record, a ring of r 13 m (opposite pairs first), each facing in past the spindle the
    way the record turns: the first seconds are a swirl round the middle.
- **Twist:** the record turns and the tonearm plays it (`SumoPikapRig`). Both run off `GameManager.RoundElapsed`
  (the server's clock), so nothing is synced.
  - The **platter** spins up over 2.5 s to 9°/s (2.9 m/s at its rim). Once a 32 s cycle it is pulled back: the **rewind**
    is announced for 1.5 s (the LED ring round the platter blinks amber), then the record runs at -12°/s for 5 s (the
    ring turns magenta and runs the other way), 1.2 s of ramp either side. Through the sumo's sudden death it turns
    at 45 for 33 (x 1.35).
  - The **tonearm** is cued 6 s into the round and every 32 s after: 2.5 s of alarm (the rail's lamps red and
    blinking, the target light on), it swings in over the arm board in 2 s (25 degrees: what stands there is batted
    onto the record), drops its needle and tracks in to the label over 7 s (22 degrees more: a wall across the
    record's flow), lifts for 1.2 s (the chevrons on the arm board blink) and comes back in 2.6 s - sweeping whatever
    is between it and the right edge off the deck. The rewind falls between two of its turns: the arm is home.
- **Set pieces & animation:** the stage on the hall's front wall with the DJ (6 m of him, nodding; he scratches
  through a rewind) behind his booth, an LED wall of sixteen equalizer bars over it; four speaker towers on the
  gallery and the sound system's centre cluster under the rig's hub, pumping on the beat; the octagonal truss rig with
  moving heads, cans, blinders, two line arrays and six laser fans; eight light cones from the dance floor; the
  crowd (430 of them, the floor and the gallery) jumping in three groups; the dance floor's tiles lit in turn; a bar,
  neon signs (a record, a car, a cocktail glass). No mirror ball: that is Disko's (section 6).
- **Parts (in `SumoPikap.fbx`, all `SumoPikap*`):** `ROAD_...Plinth` (the deck), `COL_...Platter` (the still floor
  under the record) and `COL_...ArmTower`, `SOLID_` `Lip`, `Spindle`, `Strobe`, `Pads`, `Adapter`, `PitchKnob`,
  `Target`, `ArmBase`, `Cue`; `SPIN_` `Record` and `Platter` (drawn turning); `ARM_...Tonearm` (Unity makes its
  kinematic body and two box colliders from the `MK_PIKAP_` markers); `LAMP_` (the LED ring's three groups, the rail,
  the chevrons, the pads' lights, the target lens, the stylus: the rig colours them); `BRK_adapter45_1..6`; and the
  club: `Hall_*`, `Stage`, `Booth`, `Screen`, `Podium`, `Truss`, `Rig`, `Body`, `Glow_*` (lit by itself), with `SPK_`,
  `EQ_`, `CROWD_`, `TILE_`, `DJ_`, `LASER_`, `BEAM_` for what the rig moves. 56 k triangles, 103 objects.
- **Edge:** Drop, with the lip (a rubber kerb 8 cm high) and the edge lights. Nothing below the deck has a collider,
  and nothing a falling car could meet lies between -3.4 m and +7 m within 22 m of the deck's edge (the build script
  fails if something does). The turntable's body, the flight case it stands on and the podium are under the deck.
- **Bots:** they take the ledges round the platter and the two left corners for no floor to plan on, and the arm board
  too while the needle is down; they leave the arm's sweep as soon as it is down and drive round its head when it lies
  across their way (`SumoPikapRig.Unsafe` / `SweptSoon` / `Detour`, asked by `SumoMode`). In sumo the bot driver now
  also backs out of a dead end - no ground ahead nor to either side - instead of creeping on over the edge
  (`GameMode.BotsMindGaps`).
- **Axes it differs on:** outline (a deck with a round turning inset), route (a carousel between fixed corners),
  chokepoints (the three thin stretches of rim, the arm when it is down), moving hazard (the floor carries you; the
  arm bats in and sweeps out), cover (the deck's own furniture, and the arm at rest).
- **Distinct from Disko (Sayı Kapmaca):** a machine to stand on, not a dance floor; the dance floor here is 40 m
  below and nobody drives on it.

**2. Dev Langırt (made again from scratch; was the retheme of 02 hexagon)**
- **Theme / mood:** a giant pinball table in an arcade after hours. Two warm pendant lamps over the table, the
  backglass's glow down its top end, the drain's red; round it the dark: a black-light carpet, the other machines'
  screens, neon on the walls.
- **Layout (as built):** a pinball playfield, not a hexagon.
  - The **field** is a slab 42 m wide and 63 m long with an arched top. Its two sides and its arch are drops with a
    white rubber lip: 141 m of open edge.
  - The **drain** is a pit in the field's front, between the two apron blocks and behind the lockdown bar (walls).
    Its upper edge is a V; the two **flippers** (8 m) lie along the V as its gates, and the **mouth** between their
    tips (7.7 m) is always open.
  - The **slingshots**, two rubber-banded triangles above the flippers, make with them the **funnel** that leads a
    shoved car down to the mouth. Outside each runs an **outlane**: a ledge 4.7 m wide between the slingshot's back
    and the drop. The left one goes down to the front corner, the right one to a dead end at the **shooter lane**,
    where the steel ball waits on the plunger.
  - The **jackpot dome** (r 6 m, half a metre high: a hill to drive over) is the arena's middle. Starts 1 to 8 are
    numbered lenses in a ring of r 13 m round it (opposite pairs first), each facing in a little to the right of the
    middle.
  - Up the table: the **bumper nest** (three pop bumpers, 9 to 15 m apart), the **top lanes** (four guides: three car-wide
    chutes out to the arch's edge), three rubber posts along each flank of the arch a car's width apart, the
    **orbit road** painted round it all. A fourth bumper guards the right edge, the target bank the left one; the
    spinner's gate and the wire ramps' tower stand by the right side. Six gold arcade tokens are the breakables.
- **Twist:** what stands on the table kicks, and the drain's gates open (`SumoPinballRig`).
  - A **pop bumper** kicks a car that touches its skirt straight away from its middle at 9 m/s, a **slingshot** off
    its long face across the funnel at 10 m/s; the car keeps a quarter of its own speed. The host decides (it sees
    every car) and knocks the car where it is driven (`NetworkPlayer.Knock`); every machine hears of it
    (`PartyModeNet.SplashPing`) and flashes the cap, slams the ring, snaps the kicker. Through the sumo's sudden
    death they kick 1.3 times as hard.
  - The **flippers** run off `GameManager.RoundElapsed` (the server's clock), so nothing is synced. The left one
    warns 6 s into the round and every 12 s after (1.5 s: its lights red and blinking, an alarm), flicks up in 0.4 s
    (58 degrees: what leans on it is batted up the table), stands up for 2.2 s - the drain's edge under it bare -
    and drops back in 0.8 s, sweeping what is under it into the drain. The right one goes 6 s after the left: never
    both at once.
  - The posts, the lane guides, the targets and the slingshots' bands are rubber: a car bounces off them.
- **Set pieces & animation:** the backbox 22.5 m behind the arch (48 x 36 m): the lit backglass (the name, a steel
  ball, a car leaping off a flipper) throbbing with every kick, 74 chase bulbs round it, the display under it (the
  name; JACKPOT after a kick; a warning while an edge of the drain is bare), a beacon turning on top. The orbit's
  running arrows, the dome's lights, the bonus ladder, the top lanes lit under a car, flashers on the arch's
  plastics; the spinner turning as a car goes under it; two wire ramps overhead. Under the field the cabinet on four
  legs, coin door and all; the arcade 36 m below and around, to the table's own scale: a pinball machine either
  side, six upright cabinets (their screens flickering), a claw machine, basketball, air hockey, skee-ball, a
  gumball machine, the prize counter, six players some 60 m tall swaying at the machines.
- **Parts (in `SumoPinball.fbx`, all `SumoPinball*`):** `ROAD_...Field` and `Dome`; `SOLID_` `Lip`, `Apron` (with
  the lockdown bar), `Lane`, `Ball`, `Sling_L/R`, `Bumper_1..4`, `Guides`, `Bank`, `Posts`, `SpinnerPosts`, `Tower`;
  `COL_...Drain` (the pit's upright walls); `FLIP_...Flipper_L/R` (Unity makes each a kinematic body with a convex
  collider, turned about the `MK_PINBALL_FLIP_` markers); `KICK_`, `RING_`, `CAP_` (what a kick moves and lights);
  `LAMP_` (lights the rig colours: the flippers' and their gates', SHOOT AGAIN, the outlane's), `LIT_` (lights in
  their own printed colours that the rig dims and flashes), `BULB_`, `DMD_`, `SPIN_`, `PERSON_`; `BRK_token_1..6`;
  and what is only looked at: `Art_*` (the print, a rung of the ladder to each layer), `Plastics`, `Ramps`,
  `Plunger`, `Drain`, `Cabinet`, `Shelf`, `Head`, `Arcade_*`, `Glow_*` (lit by itself). 35 k triangles, 105 objects.
- **Edge:** Drop, with the lip. Nothing below the field has a collider but the drain's own walls (upright, 4.6 m
  down: they keep a car that flies across the pit in it; there is nothing of them to land on), and nothing a falling
  car could meet lies between -3.4 m and +7 m within 22 m beyond an open edge (the build script fails if something
  does): the cabinet goes straight down from the edge, its back shelf lies 4.2 m under the field, the backbox stands
  beyond the reach.
- **Bots:** they take the outlanes, where a flipper lies and - while its lights are red - a flipper's whole sweep for
  no floor to plan on, and drive up the table out of a sweep whose lights turn red (`SumoPinballRig.Unsafe` /
  `LeaveSoon`, asked by `SumoMode`).
- **Axes it differs on:** outline (a tombstone with a pit in its front), route (a funnel down to the drain, an orbit
  round the top, chutes out through the lanes), chokepoints (the mouth, the outlanes, the gaps between the bumpers
  and between the flank posts), moving hazard (things that kick when touched; gates that bat and then bare the
  drain), cover (what there is to hide behind bites or bounces).
- **Distinct from Dev Pikap:** warm lamps on blue, red and yellow print, not violet haze; a machine that kicks, not
  one that carries. **From Oyuncak Odası and Dev Mayın Avcısı:** an arcade's machine room, not a bedroom's toys or
  a computer's desktop.

**3. Gökdelen Tepesi (T of 03 cross)**
- **Theme / mood:** a skyscraper crown at sunset, the city lights coming on far below.
- **Layout:** the cross is the roof plus four balcony arms. The rotating sweeper is the **window-washer gondola
  crane**, swinging its boom round. The barrels are AC units and the crates are water tanks: the breakables.
- **Set pieces & animation:**
  - A helicopter circles at a distance.
  - The antenna mast at the centre blinks red.
  - The cross arms end in glass balustrades: low, 0.4 m lips.
- **New parts:**
  - `SumoRoofCrane` (28 x 2 x 6)
  - `SumoRoofAC` (2.4 x 2.4 x 1.8)
  - `SumoRoofTank` (3 dia x 3)
  - `SumoRoofAntenna` (2 x 2 x 18, at the centre, no collider above 3 m)
  - `SumoRoofCityBackdrop` (ring 600 m, skyline cards)

**4. Yörünge İstasyonu (made again from scratch; was the retheme of 04 donut)**
- **Theme / mood:** the top deck of a wheel-shaped orbital station. The Earth stands over the horizon on one side and
  turns; the Sun is hard and white in a black sky; stars and the Milky Way.
- **Layout (as built):** a wheel, not a plain ring.
  - The **ring** (r 16.5 to 30 m, 13.5 m wide) is the main deck: a loop to joust round, open to space outside and to
    four pits inside.
  - The **hub** (r 10.5 m) sits in the middle under the antenna tower's four legs.
  - Four **gangways** (8 m wide) cross the pits from the ring to the hub.
  - Four **airlock gates** stand across the ring on the diagonals (10 m between the pillars): cover, and the roots of
    the four solar wings.
  - Four **docking ports** on the outer rim, one at the end of each gangway's line, each with a parapet either side
    (40 % of the rim): a car cannot be shoved off there, only along the wall to where it ends.
  - Starts 1 to 4 are on the ring in line with the gangways, facing the hub, a port's wall behind them. Starts 5 to 8
    are just before the gates, facing along the ring.
- **Twist:** each gangway is two door leaves that **swing down like bay doors**, an opposite pair at a time
  (`SumoStationRig`). The pair's threshold lights turn red and blink and an alarm sounds for 2 s, the leaves drop,
  hang open for 5 s and come up again; the other pair follows 15 s later. The first warning comes 6 s into the round.
  The timetable runs off `GameManager.RoundElapsed` (the server's clock), so nothing is synced. The pits are 6 m
  across: a car at full boost can jump one.
- **Set pieces & animation:** the Earth and its clouds turning, its air a thin glow past the limb; the radar dish
  turning on the mast; the gates' amber beacons; the solar wings tracking a few degrees; a shuttle keeping station; a
  satellite; someone out on a wing's boom. Oxygen canisters and cargo pods are the breakables.
- **Parts (in `SumoStation.fbx`, all `SumoStation*`):** `Hub`, `Ring_1..4` (floors), `Rim` (the hazard lip),
  `Gate_1..4`, `Port_1..4`, `TowerLeg_1..4` (solid); `GATE_SumoStationGangway_<E|N|W|S>_<hub|ring>` (the leaves) and
  `LAMP_...` (their threshold lights); `Tower`, `Dish`, `Wing_1..4`, `Hull_*`, `Earth`, `EarthClouds`, `EarthAir`,
  `Moon`, `Shuttle`, `Sat`, `Astronaut` (looked at only); `Glow_*` (lit by itself).
- **Edge:** Drop, with the lip. Nothing below the deck has a collider and nothing a falling car could meet lies
  above -3.2 m.
- **Bots:** on this map they keep to 17 m/s without boost, leave a gangway whose lights turn red, and take a red-lit
  gangway for no floor (`SumoMode`). In sumo the bot driver looks at the ground all the way ahead
  (`GameMode.BotsMindGaps`): a pit with floor past it is a drop too.
- **Axes it differs on:** outline (wheel), route (loop plus cross shortcuts), chokepoints (gates, gangways), moving
  hazard (the floor itself opens), cover (ports and gates).
- **Distinct from Mars Üssü (CTF):** this one is black space, white panels and orbit. Mars is red dust and a planet
  surface.

**5. Kıyamet Stadyumu (T of 05 tiers)**
- **Theme / mood:** a post-apocalyptic ruined stadium under a smoky orange afternoon. Overgrown, burning barrels.
- **Layout:** the tiers become collapsing **terraces of a stadium bowl**. The top deck is the old pitch, raised, with a
  broken scoreboard; the ramps are fallen stand sections. The breakables are rusted car wrecks. **Twist:** one of
  four **terrace sections collapses** (`brk` slab) in sudden death.
- **Set pieces & animation:** a leaning floodlight mast that flickers, crows, burning barrels (emissive and smoke).
- **New parts:**
  - `SumoRuinTerrace` (one per tier)
  - `SumoRuinWreck` (4.4 x 2 x 1.5)
  - `SumoRuinFloodlight` (3 x 3 x 30, no collider above the rim)
  - `SumoRuinScoreboard` (14 x 2 x 7)
  - `SumoRuinBarrel` (1 dia x 1.2)
- **Distinct from Football Stadyum:** this one is ruined, overgrown and post-war. The football one is new and clean.

**6. Yüzen Pazar (T of 06 islands)**
- **Theme / mood:** a Thai floating market on a bright morning. Wooden boat platforms, fruit, parasols.
- **Layout:** the islets are moored barges. Each **bobs** gently (heave hazard, ±0.2 m, out of phase). The gaps are
  canals. A **long-tail boat** runs through one canal every 30 s: a moving SOLID that knocks.
- **Set pieces & animation:** parasols spinning slowly, hanging lanterns swaying, fruit-crate breakables.
- **New parts:**
  - `SumoMarketBarge` (per islet)
  - `SumoMarketParasol` (3 dia x 3)
  - `SumoMarketCrate` (1.2 x 1.2 x 1)
  - `SumoMarketBoat` (2 x 10 x 1.5)
  - `SumoMarketStilts` (backdrop houses on stilts)
- **Below:** the water plane 6 m down. The kill plane sits under it; the splash is the elimination effect.
  - *As built:* the water is 0.8 m under the decks, not 6 m, because SumoMode eliminates at FloorY - 3 m. A car
    sinks through the water (no collider) and is out at -3 m, so the splash shows.

**Wiring (as built, wave 1):** SumoMode plays six scenes in this order (`onlyMap` takes a scene name):
`Map_Sumo_01_dohyo` (Dev Pikap), `Map_Sumo_Pinball` (Dev Langırt), `Map_Sumo_Roof` (Gökdelen Tepesi),
`Map_Sumo_Station` (Yörünge İstasyonu), `Map_Sumo_05_tiers` (Kıyamet Stadyumu), `Map_Sumo_06_market` (Yüzen Pazar).
The set (SumoArenas.fbx) gives only 05 now: the turntable and the station are models and scenes of their own
(`SumoPikap.fbx`, `PrototypeBuilder.SumoPikap`; `SumoStation.fbx`, `PrototypeBuilder.SumoStation`), as the pinball
table (`SumoPinball.fbx`, `PrototypeBuilder.SumoPinball`: made again too, where the set's second island stood, 150 m
along), the roof and the market are. The turntable's scene keeps its old name, `Map_Sumo_01_dohyo`, so the mode's
order, the build list and the map's name on screen did not change. It stands in the sumo row's free place, 300 m
along from the arena top (where the set's third island stood; the roof is on the row's other side), not on the first
island's spot: the hill's cake, circus and lighthouse share that one, and a check that loads every map at once
(`ArenaTests`) would find their ramps in its starts. The exported SumoArenas.fbx still holds the old
`ARENA_01_dohyo` and `ARENA_04_donut` until `build_sumo.py` is run again; the editor leaves those nodes out
(`SumoRetiredArenas`). `PrototypeBuilder.SumoMaps` lists all six. The old `Map_Sumo_02_hexagon`, `_03_cross` and
`_06_islands` scenes are retired and kept out of the build (`SumoRetiredScenes`); `Map_Sumo_04_donut` is deleted.

### 3.3 TAÇ KAPMA (scenes; wave 1)
KotH gets its **own** arena set: a new `HillArenas.fbx`, built by `build_hill.py` on `sumo_lib`, with scenes
`Map_Hill_01..04`. It uses the same SumoArenaSet data format (ARENA_ roots, `hill` and `hill_r`, 8 spawns), so no new
runtime code is needed. Only the KotH `mapScenes` list changes.

Every hill ring is raised or set apart, so holding it is a fight for position. The edge is **Drop**: a kill plane 10 m
down, then the mode's respawn.

**1. Sirk Çadırı**
- **Theme / mood:** inside a big top at night. Spotlights, striped canvas, an audience in silhouette.
- **Layout:** a round floor, 46 m across. The **circus ring** is a drum 1.2 m high and 14 m across in the middle, with
  four ramps. Four elephant pedestals stand halfway out as cover.
  ```
        ramp
     .-'‾‾'-.
  ramp( RING )ramp     pedestals at 45°
     '-.__.-'
        ramp
  ```
- **Twist:**
  - A **clown cannon** at the edge fires a big ball across the ring every 15 s: the boulder hazard.
  - A **trapeze bar** swings low over the ring: the gust analogue, a sweeping knock.
- **Set pieces & animation:** spotlights follow the king (cosmetic, local), bunting sways.
- **New parts:**
  - `HillCircusFloor`
  - `HillCircusRing` (14 dia x 1.2, with ramps)
  - `HillCircusPedestal` (3 dia x 1.5)
  - `HillCircusCannon` (3 x 6 x 3)
  - `HillCircusTrapeze` (16 x 1 x 1)
  - `HillCircusTent`: backdrop dome 120 m, no collider
- **Edge:** the floor edge is a 0.4 m curb. Falling past it drops into the safety-net pit, then the kill plane, then
  respawn.

**2. Dev Doğum Günü Pastası**
- **Theme / mood:** a giant three-tier birthday cake on a party table, warm afternoon light through a window.
- **Layout:** stacked discs:
  - tier 1: radius 24, height 0
  - tier 2: radius 16, height +2.5
  - tier 3: radius 8, height +5. The ring is on top.

  A **spiral icing ramp** winds up clockwise. The candles on tier 2 are pillars.
- **Twist:** a **rolling cherry** (the boulder) comes down the spiral every 20 s. The gust is a "birthday blow" across
  the top tier.
- **New parts:**
  - `HillCakeTier1/2/3`
  - `HillCakeSpiral` (ramp ring)
  - `HillCakeCandle` (1 dia x 4, with a flame that flickers)
  - `HillCakeCherry` (3 dia)
  - `HillCakeTable` (backdrop 200 x 120)
  - `HillCakeGiftBox` (backdrop)
- **Edge:** tier 1 has a frosting lip of 0.3 m, then the plate rim, then the drop.

**3. Dev Satranç Parkı**
- **Theme / mood:** a giant chessboard in a city park under a bright spring morning. Trees, benches, pigeons.
- **Layout:** a square board of 8 x 8 squares, 6 m each (48 m), on a plinth. The centre 2 x 2 squares are raised 0.8 m:
  the ring dais.
- **Twist:** **chess pieces move**. Every 10 s one of six big pieces slides one square, host-timed and shown by a
  glowing target square 2 s before. They are kinematic SOLIDs that shove cars.
- **New parts:**
  - `HillChessBoard`
  - `HillChessDais`
  - `HillChessRook` (4 x 4 x 6)
  - `HillChessKnight` (4 x 4 x 6)
  - `HillChessBishop` (3.5 x 3.5 x 7)
  - `HillChessPawn` (3 x 3 x 4)
  - `HillChessParkBackdrop`
- **Edge:** a plinth edge of 0.3 m, the drop into a hedge pit, then the kill plane.

**4. Deniz Feneri Kayası**
- **Theme / mood:** a rocky islet with a red-white lighthouse on a calm sunny morning. Seagulls, a sailboat far off.
  This is deliberately not stormy, to differ from the night and storm maps.
- **Layout:** an **elongated** islet, 70 x 30. The lighthouse stands at one end and is solid. The ring is on a **rock
  plateau** 2 m up in the middle, reached by two causeway ramps at opposite ends. The low shelves round it are tide
  pools.
  ```
  [lighthouse]==shelf==/ramp/[PLATEAU+ring]\ramp\==shelf==(beach)
  ```
- **Twist:** a **wave** washes across the low shelves every 18 s. It is the gust: it pushes cars toward the sea, but
  not up on the plateau. The boulders are rolling buoys.
- **New parts:**
  - `HillLighthouseIsle`
  - `HillLighthouseTower` (8 dia x 26)
  - `HillLighthousePlateau`
  - `HillLighthouseBuoy` (2.5 dia)
  - `HillLighthouseWave`: a transparent sweep strip
  - `HillLighthouseBoat` (backdrop)

### 3.4 YARIŞ (scenes; wave 5)
**1. Grand Prix (K), 2. Sahil Yolu (K), 3. Alp Geçidi (K)**
- **Change:** z-fix verification only; there are ZFix reports already. The track names stay. Alp Geçidi now owns the
  "mountain pass" theme. Drift's pass is re-themed (3.6).

**4. İskoç Yaylaları (N)**
- **Theme / mood:** misty Scottish highlands in the early morning. Purple heather, a loch, a ruined castle, stone
  bridges, sheep.
- **Layout:** a **figure-8 with a stone viaduct crossover**: the only crossing track in the race set. It has:
  - a fast lochside straight;
  - a climbing section through the castle gate (a narrow chicane);
  - a downhill over the viaduct.
- **Twist:** the viaduct crossing. Cars pass over and under each other.
- **Set pieces & animation:** sheep wander behind fences, mist rolls (scrolling fog cards), a piper on the castle wall.
- **New parts:**
  - `RaceHighlandViaduct` (60 x 12 x 14)
  - `RaceHighlandCastleGate` (20 x 10 x 12)
  - `RaceHighlandStoneWall` (10 m)
  - `RaceHighlandSheep`
  - `RaceHighlandCroft`
  - terrain tiles
- **Edge:** stone walls 1.2 m plus invisible rails to 3 m. Over the viaduct, parapets 1.4 m plus an invisible 4 m.
  `fallY` 10 m under the lowest road.

### 3.5 SAVAŞ YARIŞI (scenes; wave 5)
Its own four tracks, which replaced the shared race tracks. Every track has:
- **road at least 14 m wide**;
- straights of at least 250 m (for aiming);
- one **split route** (risk / reward);
- pickup rows on wide flat stretches only.

**1. Askeri Poligon**
- **Theme / mood:** a dusty steppe military proving ground at hard noon.
- **Layout:** a wide rectangle loop with a **hangar split**: through the hangar (short, dark, tight) or round it.
- **Set pieces & animation:**
  - Tank hulls as chicane walls.
  - Target dummies on rails slide across a straight. They are props: hitting them does nothing.
  - A firing range berm.
- **New parts:**
  - `CombatPoligonHangar` (40 x 80 x 14)
  - `CombatPoligonTank` (4 x 8 x 3)
  - `CombatPoligonBunker`
  - `CombatPoligonTarget`

**2. Pamukkale Travertenleri**
- **Theme / mood:** white travertine terraces with turquoise pools at golden afternoon. Ancient columns are kept
  minimal, to stay clear of the colosseum.
- **Layout:** **switchbacks climbing the terraces**, then a long descent on the cliff road. The pools beside the road are
  shallow-water `Soaked` zones that put a car back.
- **New parts:**
  - `CombatTravertineTerrace`, in several step tiles
  - `CombatTravertinePool` (with water)
  - `CombatTravertineArch`

**3. Dinozor Vadisi**
- **Theme / mood:** a prehistoric jungle river valley in humid morning haze. Waterfalls, ferns, no volcano.
- **Layout:**
  - a river crossing on two log bridges (the split);
  - a tunnel behind a waterfall;
  - a long riverside straight.
- **Twist:** an animatronic-style **long-neck dinosaur** walks across one straight on a loop: a moving SOLID with a
  shadow warning.
- **New parts:**
  - `CombatDinoBrachio` (6 x 22 x 14)
  - `CombatDinoRaptorStatue`
  - `CombatDinoLogBridge`
  - `CombatDinoWaterfall` (emissive scroll)
  - `CombatDinoFern`

**4. Gelecek Şehri**
- **Theme / mood:** a clean white and teal future city on a bright day. Glass tube roads, maglev trains, sky gardens.
- **Layout:** a figure-loop with a **glass tube section** (a full tube, so a car can ride the wall) and an elevated ring
  over a park.
- **Set pieces & animation:** maglev trains glide alongside, behind glass.
- **New parts:**
  - `CombatFutureTube` (14 dia, 20 m pieces)
  - `CombatFutureTower`
  - `CombatFutureMaglev`
  - `CombatFutureGarden`

**Edge on all four:** walls or rails at least 1.4 m with an invisible 3.5 m above them. `fallY` 10 m under the lowest
road. A KillVolume.

### 3.6 DRİFT KRALI (scenes; wave 5)
Constraint: a course line (DriftCourse corners with radii), drift zones, walls both sides, a grid.

**1. Liman (K)**
- **Theme / mood:** port by day and port by night, the existing toss. It now owns "harbour".

**2. Kızıl Kanyon (K)**
- **Theme / mood:** a red-rock canyon lakebed in afternoon heat. No western props: those belong to the gold rush.

**3. Rize Çay Bahçeleri (T of Pass)**
- **Theme / mood:** foggy morning on the Black Sea tea terraces. Bright green tea rows, wooden tea-picker huts, a cable
  carrier line, light drizzle.
- **Layout:** keep the Pass course. Its hairpins and elevation are its identity. Swap the dressing:
  - the meadow terrain becomes terraced tea rows;
  - the steel guardrails become concrete-and-moss walls;
  - a mosque minaret and a village sit on the far hill.
- **Animation:** cable-carrier tea sacks slide along the wire, fog banks drift.
- **New parts:**
  - `DriftTeaTerrace` (row tiles 10 x 3 x 1.2)
  - `DriftTeaHut`
  - `DriftTeaCable`
  - `DriftTeaWall` (10 m)
  - `DriftTeaVillage` (backdrop)

**4. Terk Edilmiş Havalimanı (N)**
- **Theme / mood:** an abandoned airfield at sunset. Cracked runway, weeds, a rusty hangar, a parked old airliner.
- **Layout:** **wide-open gymkhana**:
  - the runway is a long double-back with two big sweepers;
  - the taxiway makes a **figure-8 round the control tower**;
  - a tight hairpin goes through the open hangar.
  ```
   ======runway=====================\
   //                               ||
   \\===taxi==(tower)8(cones)=======/
             [HANGAR]
  ```
  Drift zones sit at the runway ends, the 8, and the hangar.
- **Twist:** the widest map: high speed and long tandem lines.
- **New parts:**
  - `DriftAirRunway` (tiles)
  - `DriftAirHangar` (50 x 60 x 16, open both ends)
  - `DriftAirTower` (10 x 10 x 24)
  - `DriftAirPlane` (36 x 40 x 12, a wreck as backdrop)
  - `DriftAirCone`
  - `DriftAirFence`
- **Edge:** jersey barriers 1.2 m plus invisible 3 m along the course. A perimeter fence at 4 m. KillVolume.

### 3.7 BOMBA (code; wave 1)
Constraint: a 140 m walled yard, start ring, BotNavGraph, cover and loops, one moving hazard.

Wave-1 first task: run ZAudit on the factory, scrapyard and quarry, and fix the z-fighting. Expected hits:
- containers stacked two high (coplanar faces): offset 5 cm;
- `PieceWalls` overlap (2.2);
- plaza paint and road lines on asphalt: use the height ladder;
- scrap cubes touching face to face;
- quarry rock piles on the floor: the prop bottoms.

Then verify that `FallY` holds against a car boosted off the kickers into the walls. The walls next to the west
kickers go to 3.5 m.

**1. Bomba Fabrikası (K):** a plaza with four avenues.
**2. Hurdalık (K):** a crusher, car mazes, a magnet crane.
**3. Taş Ocağı (K):** a pit with a bench, a crusher on legs, boulders.

The three bomb maps are already distinct in layout.

**4. Metro İstasyonu (N)**
- **Theme / mood:** a big open-cut metro interchange under a city at late night:
  - tiled walls, fluorescent strips;
  - departure boards;
  - a glass roof on high girders: no collider, the camera sees through it.
- **Layout:** 140 x 140.
  - Two **track trenches** cross the yard on X, 2.5 m deep with sloped ends.
  - Cars cross them on 3 level crossings per trench, or drive down into the trench.
  - Platforms in between, with stair ramps up onto a **mezzanine** (+3.5 m, north and south) and kiosks for cover.
  - The ticket hall in the centre is the start ring.
  ```
   [mezz N ======================]
   ---platform--------------------
   ==TRACK====x=========x=======x==   <- trains
   ---platform--( HALL )----------
   ==TRACK====x=========x=======x==
   ---platform--------------------
   [mezz S ======================]
  ```
- **Twist:** **trains** run through each trench every 25-35 s (host-timed). Warning bells and red lights 3 s before.
  A train in the trench shoves any car out to the platform. This is a moving SOLID; nobody is crushed.
- **Set pieces & animation:** split-flap boards flip, escalators scroll, pigeons.
- **New parts:**
  - `BombMetroTrain` (3 x 40 x 4, 2 cars)
  - `BombMetroPlatform` (10 m pieces)
  - `BombMetroCrossing` (8 x 10 x 0.3, ramped ends)
  - `BombMetroStair` (6 x 8 x 3.5)
  - `BombMetroKiosk` (3 x 3 x 3)
  - `BombMetroGirder`: roof, no collider
  - `BombMetroBoard` (6 x 0.4 x 1.5)
  - `BombMetroWall` (10 m tiled, 4 m high)
- **Edge:**
  - Walls 4 m.
  - The trench ends are walled.
  - The mezzanine has railings 1.2 m plus invisible 3 m.
  - Ceiling collider at +20 m.
  - `FallY` as now.

### 3.8 ÇÖKEN ZEMİN (code; wave 2)
The three current themes go. The football volcano takes lava, the football fjord takes ice, and stunt takes sky. The
cell grid logic stays. Layouts differ through `CarveFloor` masks and per-arena extras. The edge is **Drop**, with a
themed backdrop 20 m below the kill plane.

**1. Kristal Mağara**
- **Theme / mood:** an amethyst crystal cave. Dark blue-violet light, glowing crystal clusters, a chasm below with a
  faint underground river.
- **Layout:** **two stacked floors**:
  - upper 25 x 25 at +0;
  - lower 17 x 17 at -9 m, offset.

  Falling through the upper floor lands on the lower one; only falling off the lower is out.
  This needs a code feature: a second cell grid, `PartyModeNet` cells x2, `fallDepth` measured from the lower floor.
- **Twist:** a second life. The lower floor crumbles **twice as fast**.
- **New parts:**
  - `SpleefCrystalCell` (cell size; amethyst slab with facets, no bottom face)
  - `SpleefCrystalCluster` (4 x 4 x 6)
  - `SpleefCrystalStalactite` (2 x 2 x 10, no collider)
  - `SpleefCrystalCaveBackdrop`

**2. Cam Sera**
- **Theme / mood:** a Victorian glass greenhouse on a bright day. Palm crowns, hanging ferns, sun shafts.
- **Layout:** a **donut**. The ring of cells surrounds a central palm planter (non-cell, solid, a drivable bump edge).
  Four radial aisles cut the ring into quadrants, each 1 cell wide, gone from the start.
- **Twist:** a **sunbeam patch**, 5 x 5 cells, moves slowly round the ring. Cells inside it crumble in half the time.
  It is host-timed and shown as a bright light cookie on the floor.
- **New parts:**
  - `SpleefGreenhouseCell` (a glass pane in an iron frame)
  - `SpleefGreenhousePlanter` (14 dia x 1.5)
  - `SpleefGreenhouseFrame`: the dome ribs, no collider
  - `SpleefGreenhousePalm`
  - `SpleefGreenhouseFern`

**3. Opera Sahnesi**
- **Theme / mood:** an empty opera house at night. Red velvet, gold balconies, a chandelier, one spotlight.
- **Layout:** a **T-shape**: the wide stage (25 x 12 cells) plus a thrust runway (7 x 12) into the stalls.
- **Twist:**
  - **Trapdoors**: every 15 s a spotlight marks 3 cells, which drop 2 s later.
  - At mid-round the **chandelier falls** on a 3 x 3 patch, with a 3 s shadow warning, and takes those cells.
- **New parts:**
  - `SpleefOperaCell` (stage planks)
  - `SpleefOperaChandelier` (8 dia x 6)
  - `SpleefOperaCurtain` (backdrop)
  - `SpleefOperaBalcony` (backdrop)
  - `SpleefOperaFootlight`

**4. Dev Yapboz**
- **Theme / mood:** a giant jigsaw puzzle on a wooden table, cosy lamplight, a half-finished picture.
- **Layout:** **four 11 x 11 islands** joined by **2-cell bridges**: chokepoints. Each cell is a puzzle piece with tabs.
- **Twist:** the bridges are the only links. Kill them to strand rivals.
- **New parts:**
  - `SpleefPuzzleCell` (a piece with tab bumps that are skipped where they touch neighbours; no coplanar tabs)
  - `SpleefPuzzleBox` (backdrop lid)
  - `SpleefPuzzleLamp`
  - `SpleefPuzzleTable`

### 3.9 SAYI KAPMACA (code; wave 3)
Constraint: 10 x 10 logical cells. The layout changes the **world position** of each cell. Add a per-arena
`CellPosition(x, z)`, so the 100 cells can be spread out, offset or stacked while the logic stays a 10 x 10 grid.
The edge is **Drop**: a kill plane `fallDepth` below.

**1. Disko (R)**
- **Theme / mood:** keep the dance floor, mirror ball and spotlights.
- **Layout:** the grid is **rotated 45° into a diamond**, with 0.4 m gaps between cells: a jumpable seam. A DJ booth
  sits at one tip.

**2. Bataklık Nilüferleri (T+R of Orman Gölü)**
- **Theme / mood:** a misty bayou at dusk. Cypress trees, Spanish moss, fireflies, croaking frogs. The lily, raft and
  frog models are reused.
- **Layout:** cells are **jittered**: each offset ±0.8 m and sized 85-110%. They **bob** ±8 cm. This keeps every cell
  reachable: maximum gap 1.4 m.

**3. Yarışma Stüdyosu (replaces Gök Karesi)**
- **Theme / mood:** a TV quiz show studio. A bright set, a host podium, a big screen with the number, a studio
  audience, confetti cannons.
- **Layout:** **four 5 x 5 quadrant podiums at different heights**: 0, +0.6, +1.2, +0.6. The edges between quadrants are
  ramp cells, so a quadrant's border row slopes.
- **Animation:** the screen counts down; confetti bursts on each vanish; applause lights.
- **New parts:**
  - `NumberStudioCell`
  - `NumberStudioRampCell`
  - `NumberStudioScreen` (16 x 1 x 9)
  - `NumberStudioPodium`
  - `NumberStudioAudience` (backdrop)
  - `NumberStudioConfetti`

**4. Arı Kovanı**
- **Theme / mood:** inside a giant beehive. Warm amber light, wax walls, honey dripping, bees flying.
- **Layout:** **brick-offset rows**, each row shifted half a cell, so it reads as honeycomb. Below is a honey pool,
  10 m down.
- **New parts:**
  - `NumberHiveCell` (hex-ish wax cap with a number)
  - `NumberHiveWall` (backdrop)
  - `NumberHiveBee`
  - `NumberHiveHoneyPool` (emissive amber)
  - `NumberHiveDrip`

### 3.10 KIRMIZI IŞIK (code; wave 3)
Constraint: a ~360 m route, light and watcher at the finish, quarter checkpoints, obstacles. The route becomes a
**polyline** per arena: progress is measured along it, which is a small code change from the straight z axis. The
edge is **Wall**: walls 2.4 m plus the shell.

**1. Oyun Parkı (K)**
- **Layout:** the straight strip, hay bales. It stays the original.

**2. Lale Bahçeleri (N, replaces Şehir Caddesi)**
- **Theme / mood:** Dutch tulip fields in spring morning sun. A canal, a drawbridge, and a **windmill as the
  watcher**: its sails stop on red and spin on green.
- **Layout:** an **S-curve** along the canal with **two bridges** (single-lane chokepoints).
- **New parts:**
  - `RedLightTulipRow` (10 x 3 x 0.6)
  - `RedLightTulipWindmill` (12 x 12 x 24, sails separate)
  - `RedLightTulipBridge` (6 x 14 x 1.5)
  - `RedLightTulipCanalWall`
  - `RedLightTulipBike`
- **Edge:** the canal is walled with a 1.2 m rail plus invisible 2.4 m.
- **Retired:** the city avenue parts. The traffic hunt and the cops own the city.

**3. Şantiye (R)**
- **Theme / mood:** keep the building site.
- **Layout:** a **zigzag with height**: ramps up onto a **scaffold deck** (+3 m) for the middle third, then down.
- **Twist:** a tower crane swings a load across the route on green, and **freezes on red** too.
- **New parts:**
  - `RedLightSiteScaffold` (10 m deck)
  - `RedLightSiteRamp`
  - `RedLightSiteLoad` (3 x 3 x 2)
- **Edge:** deck railings 1.2 m plus invisible 3.5 m.

**4. Gece Müzesi (N)**
- **Theme / mood:** a natural history museum at night. Moonlight through skylights, a dinosaur skeleton, marble
  floors. The **watcher is a night guard** whose flashlight cone sweeps on red.
- **Layout:** **branching**: three parallel gallery corridors (dinosaur / space / Egypt rooms) split by walls with
  doorways. They rejoin at every checkpoint hall.
- **New parts:**
  - `RedLightMuseumGuard` (4 x 4 x 9)
  - `RedLightMuseumSkeleton` (6 x 20 x 9)
  - `RedLightMuseumPillar`
  - `RedLightMuseumCase` (3 x 2 x 1.5)
  - `RedLightMuseumRope` (barrier)
  - `RedLightMuseumWall` (10 m)

### 3.11 BAYRAK KAPMA (code; wave 3)
Constraint: 140 x 76, mirror-symmetric (fair), two bases, cover. The edge is **Wall**: walls 3 m plus the shell.
`y < centre - 8` stays the safety.

**1. Golf Kulübü (T of Gökyüzü Çayırı)**
- **Theme / mood:** a golf course on a sunny afternoon. The flags are golf flags, the bases are greens, the cover is
  bunkers (sand, slows), with golf carts and a clubhouse.
- **Layout:** the original. This map is the reference layout.
- **New parts:**
  - `CtfGolfGreen`
  - `CtfGolfBunker` (8 x 6 x 0.3, sunk)
  - `CtfGolfCart`
  - `CtfGolfClubhouse` (backdrop)
  - `CtfGolfWall` (stone and hedge, 10 m)

**2. Orman Kampı (R)**
- **Theme / mood:** keep the forest camp.
- **Layout:** a **river gully** (3 m deep, 10 m wide, shallow water) cuts across the middle on Z. Three log bridges cross
  it: a wide one in the centre and two narrow ones on the flanks. Each bank has 2 ramps down into the gully.
  ```
  [RED]  pines | bridge | ~gully~ | bridge |  pines [BLUE]
               |  BRIDGE (wide, centre)  |
  ```
- **New parts:**
  - `CtfForestGully` (bank pieces)
  - `CtfForestBridgeWide` (12 x 14)
  - `CtfForestBridgeNarrow` (5 x 14)
  - `CtfForestWater`, 5 cm below the lip

**3. Mars Üssü (R)**
- **Theme / mood:** keep Mars.
- **Layout:** **two levels**:
  - the bases sit on **mesas** (+4 m) with two ramps each;
  - the middle is a **crater bowl** (-2 m);
  - on the flanks, two **habitat tubes** (enclosed tunnels) link the mesa feet.
- **New parts:**
  - `CtfMarsMesa`
  - `CtfMarsRamp`
  - `CtfMarsCrater`
  - `CtfMarsTube` (6 x 30 x 5, open ends)
- **Edge:** mesa edges have a 1.2 m rail plus invisible 3.5 m.

**4. Korsan Koyu (N)**
- **Theme / mood:** a pirate cove at golden hour. Turquoise lagoon, palms, a skull rock.
- **Layout:**
  - The bases are **two beached ships** at the ends. Drive up a gangplank ramp onto the deck to reach the flag.
  - The middle is a sandy island with a **treasure cave** tunnel through the skull rock.
  - The lagoon round it is shallow (0.4 m, slows).
  - Rope bridges on the flanks.
- **New parts:**
  - `CtfPirateShip` (14 x 36 x 10, deck +3 m)
  - `CtfPirateGangplank`
  - `CtfPirateSkullRock` (24 x 20 x 12, tunnel 7 m wide)
  - `CtfPiratePalm`
  - `CtfPirateBarrel`
  - `CtfPirateRopeBridge`
- **Edge:** ship deck rails 1.2 m plus invisible 3.5 m.

### 3.12 DEMOLITION DERBY (code; wave 3)
Constraint: a walled bowl, a kit near the middle, room to build speed. The edge is **Wall** (2.4 m, 3.5 m near the
bowls) plus the shell.

**1. Toprak Arena (K)**
- **Layout:** the oval.

**2. Çiftlik Çamuru (R)**
- **Theme / mood:** keep the farm.
- **Layout:** a **figure-8**: two loops with the barn in one and the silo in the other, crossing at the middle (T-bone
  heaven). The kit drops at the crossing.
- **New parts:**
  - `DerbyFarmInfield` (fence islands)
  - `DerbyFarmCrossing`

**3. Gladyatör Kolezyumu (N, replaces Liman Rıhtımı)**
- **Theme / mood:** a Roman colosseum at bright midday. Sand floor, cheering crowd cards, banners, emperor's box.
- **Layout:** an **ellipse with a spina**: a low central wall with 3 gaps and statues, as in a chariot race. The
  **hypogeum lifts** (4 trap platforms) rise as **ramps** for 6 s, every 20 s, at random. They are host-timed and never
  open as holes.
- **New parts:**
  - `DerbyColosseumWall` (10 m)
  - `DerbyColosseumSpina` (10 m)
  - `DerbyColosseumLift` (6 x 6 x 1.5, tilting ramp)
  - `DerbyColosseumStatue`
  - `DerbyColosseumCrowd` (backdrop)
  - `DerbyColosseumBanner`

**4. Kaykay Parkı (N)**
- **Theme / mood:** a seaside concrete skate park on a Californian sunny afternoon. Clean concrete, palm trees.
- **Layout:** a **big central bowl** (-3 m, sloped walls), two **kidney bowls** in the corners, and a **spine ramp**
  between. Hits come downhill.
- **New parts:**
  - `DerbySkateBowlBig`
  - `DerbySkateBowlKidney`
  - `DerbySkateSpine` (4 x 20 x 2)
  - `DerbySkateRail`
  - `DerbySkatePalm`
  - `DerbySkateWall`
- **Retired:** the dock parts. The drift port owns the harbour.

### 3.13 KRAL ARABASI (code; wave 3)
Constraint: castles at both ends in the same place (king spawns and bot castle roads hold), and a field between.
The edge is **Wall** (3 m) plus the shell. `y < centre - 10` stays.

**1. Turnuva Meydanı (T+R of Kale Bahçesi)**
- **Theme / mood:** a medieval jousting tournament on a bright banner-day. Pennants, striped tents, a wooden stand.
- **Layout:** a **tilt barrier**: a long low wooden fence down the middle line, 80 m long, with **3 gaps**. It splits the
  field into two jousting lanes.
- **New parts:**
  - `KingJoustTilt` (10 m)
  - `KingJoustTent` (6 x 6 x 7)
  - `KingJoustStand`
  - `KingJoustPennant`
- **Retired:** the hedges. The labyrinth owns "hedge".

**2. Çöl Kalesi (R)**
- **Theme / mood:** keep the kasbah.
- **Layout:** a sunken **wadi** (-2 m) winds between the castles, with 4 ramps out. The bazaar stalls line the wadi
  rims.
- **New parts:**
  - `KingDesertWadi` (bank pieces)

**3. Oyuncak Odası (N, replaces Buz Kalesi)**
- **Theme / mood:** a child's bedroom floor in warm evening lamplight.
- **Layout:**
  - The castles are toy castles.
  - The field has building-block towers as cover, a rug with raised edges (bumps), and a **bed bridge** you can
    drive under.
  - A **toy train** loops on a track across the field: a moving SOLID.
- **New parts:**
  - `KingToyCastle`: reuses the castle footprint
  - `KingToyBlock` (2 x 2 x 2, colours)
  - `KingToyTrain` (2 x 10 x 2)
  - `KingToyTrack`
  - `KingToyBed` (24 x 30 x 8, legs)
  - `KingToyRug`
- **Retired:** the ice castle parts. The football fjord re-uses them.

**4. Batık Atlantis (N)**
- **Theme / mood:** sunlit shallow underwater ruins. Blue-green caustics, kelp, fish schools.
- **Layout:**
  - Two temples as castles.
  - Collapsed **colonnades** make 3 lanes.
  - The centre is a **sunken plaza** (-3 m) with ramps and a giant statue head.
- **New parts:**
  - `KingAtlantisTemple`
  - `KingAtlantisColumn`
  - `KingAtlantisHead` (10 x 10 x 8)
  - `KingAtlantisKelp`
  - `KingAtlantisFish`
  - `KingAtlantisPlaza`

### 3.14 LABİRENT (code; wave 3)
Constraint: 8 symmetric regions grown from one seed. A layout differs through **generator profiles** per theme. The
symmetry is untouched.
- **Çit Labirenti (K):** the classic profile.
- **Mısır Tarlası (R):** a "long corridors" profile (the growth biased to straight runs), plus 2 **crop-circle
  clearings** per region and scarecrow landmarks.
- **Antik Tapınak (R):** a "chambers" profile: 2 x 2 rooms, and **sliding stone doors** that close and open on a
  host timer, the same in all regions. Four doors a region (owner, 2026-12-26); the other doorways are plain gaps.
- **Dev Kütüphane (N):**
  - **Theme / mood:** a grand old library at night. Bookshelf walls 4 m high, green reading lamps, rolling ladders,
    floating dust.
  - **Profile:** "rotating shelves". 2 per region are one-way **pivot bookcases** you push through.
  - **New parts:**
    - `MazeLibraryWall`
    - `MazeLibraryBlock`
    - `MazeLibraryFloor` (parquet)
    - `MazeLibraryPivot`
    - `MazeLibraryLamp`
    - `MazeLibraryLadder`
- **Edge:** walls plus an outer wall at 5 m, plus the shell.

### 3.15 MAYIN TARLASI (code; wave 2)
Constraint: a cell field with hidden mines, a path always, a finish. The layout uses a **cell mask** per arena (strip,
Y-split, S-curve, square); the path generator respects the mask. The edge is **Wall** (2.4 m) plus the shell.

**1. Cephe Hattı (K)**
- **Layout:** the straight walled dirt strip.

**2. Dev Mayın Avcısı (N)**
- **Theme / mood:** inside a retro 90s desktop. A grey bevelled giant grid, a pixel-art smiley at the finish, a
  teal desktop void, a giant cursor.
- **Layout:** a **square 2x as wide**. Start in one corner, finish at the diagonal one.
- **Twist:** a crossed cell shows the **count of adjacent mines**, as in Minesweeper. The info is shared by everyone.
- **New parts:**
  - `MineRetroCell` (bevelled)
  - `MineRetroNumber1-8` (decals, on the ladder)
  - `MineRetroSmiley` (10 x 2 x 10)
  - `MineRetroCursor`
  - `MineRetroWall`

**3. Savana (N)**
- **Theme / mood:** a golden savanna at sunset. Acacias, giraffes and zebras outside the fence, dust.
- **Layout:** a **Y-split**: one lane splits round a rocky kopje into two lanes that rejoin before the finish.
  Different mine densities: the risk lane is short.
- **New parts:**
  - `MineSavannaKopje` (20 x 40 x 8)
  - `MineSavannaAcacia`
  - `MineSavannaGiraffe`
  - `MineSavannaFence`

**4. Tuz Gölü (N)**
- **Theme / mood:** the salt lake at white-hot noon. Cracked salt crust, heat shimmer, pink flamingos.
- **Layout:** an **S-curve**.
- **Twist:** flamingo flocks take off where a mine blows (cosmetic).
- **New parts:**
  - `MineSaltCell` (polygon cracks)
  - `MineSaltFlamingo`
  - `MineSaltWall` (salt block, 10 m)
  - `MineSaltShimmer`

### 3.16 BOYA SAVAŞI (modelled scenes)
The four code-built arenas (Ressam Atölyesi, Holi Festivali, Çizgi Roman, Çini Avlusu) were removed. The paint war
plays only on Blender-modelled scenes listed in `PaintMode.mapScenes`, in this order (the arena index, `map.paint.N`):

| N | Arena | Scene | Model / script | Builder |
|---|---|---|---|---|
| 0 | **Boya Fabrikası** (Paint Factory) | `Map_Paint_Factory` | `PaintFactory.fbx` / `PaintFactory.py` | `PrototypeBuilder.PaintFactory.cs` |
| 1 | **Buz Gölü** (Ice Lake) | `Map_Paint_IceLake` | `PaintIceLake.fbx` / `PaintIceLake.py` | `PrototypeBuilder.PaintIceLake.cs` |
| 2 | **Lale Bahçesi** (Tulip Garden) | `Map_Paint_Tulip` | `PaintTulip.fbx` / `PaintTulip.py` | `PrototypeBuilder.PaintTulip.cs` |
| 3 | **Grafiti Parkı** (Graffiti Park) | `Map_Paint_Graffiti` | `PaintGraffiti.fbx` / `PaintGraffiti.py` | `PrototypeBuilder.PaintGraffiti.cs` |

Each is a 40 x 40 grid of 3 m cells; its Blender script writes the paintable mask
to `Resources/PaintMaps/Paint<Name>Mask.txt`, and the scene's `PAINT_` mesh carries the paint layer.

**Painting (fine grid).** The mask stays 40 x 40, but the paint is a 240 x 240 grid over the same 120 m square
(`PaintMode.TexelsPerCell` = 6, 0.5 m texels; texels under a `#` cell take no paint), in `PaintGrid.cs` / `PaintMode.Grid.cs`:

- Every physics step each grounded car paints its footprint, an oriented rectangle of `footprintWidth` x `footprintLength`
  (2.0 x 4.5 m, the same for every car model), and the sweep from its last pose. Score = texels of your paint; the HUD shows
  the share of the paintable texels (a car's `ModeValue` is its paint's texel count).
- Bombs still lie on mask cells (the replicated `PartyModeNet` cells, `BombBit`; `b` cells get none); the splash is a disc of
  `bombRadius` x 3 m on the fine grid, sent as the splash event so it is the same everywhere.
- Network: the host's grid is the score. Clients paint their own copy from the cars they see, with the same code; the host
  sends 15 rows every 0.25 s (run-length, or 4 bits a texel where that is shorter: the whole floor every 4 s), the whole floor
  to a late joiner and at the whistle, and a clear at round start. A client's paint under a second old outlasts the rows.
- Look: the layer's runtime material is `Resources/PaintMaps/PaintLayer.mat` (shader `CarParty/Map Paint Floor`, one for all arenas;
  the scenes' own `_PaintLayer.mat` is only the fallback). It reads the paint texture through a world-fixed cellular (Voronoi)
  wobble, adds droplets and a glossy rim, and never draws on unpaintable texels. Look only: the score never sees it.

- **Lale Bahçesi**: an oval meadow inside the square (kerb and tulip beds on three sides, a timber quay on the canal on the fourth; the paint layer
  stops at the quay). Floor picture `PaintTulip_Floor.png`, still canal water (`CarParty/Map Water`), the mill's sails turn, 46 loose props
  (pot, crate, churn, cart, bale, barrow, fence, bike).
- **Grafiti Parkı**: the full square with 12 m rounded corners (the three cells in each corner are solid). Floor picture `PaintGraffiti_Floor.png`,
  every sprayed surface on `PaintGraffiti_Murals.png` (4096, own UVs), a spray off the giant can, 50 loose props (cone, trash, crate, spraycan, barrier).
- Both are built and checked headlessly (`-executeMethod CarParty.EditorTools.PrototypeBuilder.BuildAndCheckPaintTulip` / `BuildAndCheckPaintGraffiti`)
  and rebuilt by the upkeep when their FBX changes (`UpdatePaintArenas` in `PrototypeBuilder.PaintArenas.cs`, which also holds what the arenas share:
  scene frame, layer and floor materials, the contract check). A further arena: its own builder file, one line in `UpdatePaintArenas`, its scene in
  `PaintModelledScenes`, its name in `PaintMode.SceneArenaNames` and `map.paint.N` in the Loc files, its floor's surface in `MapFloorSurfaces`.

### 3.17 TRON (code; wave 2)
Constraint: a flat floor (2D trails), a shrinking edge, an outer solid wall. The shrink shape becomes per-arena
(square / circle / hexagon). The edge: an outer wall at 3 m plus the shell, and `Fell` at `centre - 8` as now.

**1. Sanal Izgara (K)**
- **Layout:** the neon square.

**2. Derin Okyanus Çukuru (N)**
- **Theme / mood:** the abyssal sea floor. Black water, bioluminescent jellyfish drifting, anglerfish lights.
- **Layout:** a **circle** that shrinks as a circle. Four coral pillars are solid obstacles.
- **New parts:**
  - `TronAbyssFloor`
  - `TronAbyssCoral` (6 x 6 x 8)
  - `TronAbyssJelly`
  - `TronAbyssVent`

**3. Retrowave Gün Batımı (N)**
- **Theme / mood:** an 80s synthwave sunset. A striped sun, purple wireframe mountains, palm silhouettes.
- **Layout:** a **hexagon** with six pillar obstacles on an inner ring.
- **New parts:**
  - `TronRetroSun` (backdrop)
  - `TronRetroMountains`
  - `TronRetroPillar`
  - `TronRetroPalm`

**4. Aurora Taş Çemberi (N)**
- **Theme / mood:** a dark moorland at night under green aurora, around a ring of standing stones.
- **Layout:** square. A **ring of 12 standing stones** at radius 40 m inside the arena: the obstacles and the cover
  cuts.
- **New parts:**
  - `TronAuroraStone` (3 x 2 x 7)
  - `TronAuroraSky`
  - `TronAuroraMoor`

### 3.18 GECE AVI (code; wave 2)
Constraint: a closed night arena with fog, a hunter start, hiders round the edge, cover, noise. The edge is **Wall**
(3 m) plus the shell.

**1. Lanetli Köy (K)**
- **Change:** the north-east "scrapyard" corner becomes a **lumber mill**. The scrapyard is the bomb's.

**2. Gece Hayvanat Bahçesi (N)**
- **Theme / mood:** a zoo after closing. Moon, fog, sleeping animals, an aquarium house glowing blue.
- **Layout:** a **ring path** round a central lake, with houses as cover:
  - reptiles;
  - the aquarium (with a drive-through tunnel);
  - an aviary dome;
  - savanna paddocks.

  The hunters start at the keepers' office.
- **New parts:**
  - `HauntZooAquarium` (30 x 20 x 8, tunnel)
  - `HauntZooAviary` (24 dia)
  - `HauntZooCage`
  - `HauntZooGate`
  - `HauntZooElephantSleep`
  - `HauntZooKiosk`

**3. Dev Mantar Ormanı (N)**
- **Theme / mood:** a fantasy forest of giant glowing mushrooms. Each mushroom is a **light source that reveals cars
  near it**: a risk zone.
- **Layout:**
  - Twisty paths between giant stems.
  - Two **cap plateaus** reached by spiral ramps (lookout points).
  - Spore clouds (dense fog pockets) to hide in.
- **New parts:**
  - `HauntShroomGiant` (10 dia x 14, drivable cap)
  - `HauntShroomSmall`
  - `HauntShroomSpore`
  - `HauntShroomRamp`

**4. Sular Altındaki Kasaba (N)**
- **Theme / mood:** a town half-drowned by a dam lake, in fog and moonlight. A church tower sticks out of the water.
- **Layout:**
  - **Causeway streets** above shallow water (0.3 m, drivable, splashes).
  - Rooftop ramps.
  - Narrow causeways (chokepoints).
  - The dam wall to the north.
  - Deep water is walled off with railings.
- **New parts:**
  - `HauntDrownHouse` (half-sunk)
  - `HauntDrownTower` (8 x 8 x 30)
  - `HauntDrownCauseway`
  - `HauntDrownDam`
  - `HauntDrownRail`

### 3.19 TRAFİKTE SAKLAMBAÇ (code; wave 4)
Constraint: TrafficCity generates the lane graph and the nav graph. New maps are **TrafficCity presets**:
- the street pattern generator: grid / organic / curvy loops / two-level;
- the building art set;
- the lighting.

The edge is **Wall**: a city perimeter wall plus the shell. `y < centre - 10` stays.

**1. Merkez Şehir (K)**
- **Layout:** the grid downtown at noon.

**2. İstanbul Mahallesi (N)**
- **Theme / mood:** an organic old-town grid on slopes (yokuş), a **tram line** down the main avenue, a seaside road,
  simit carts, a minaret skyline. Late afternoon.
- **Twist:** the tram is a moving, non-catchable vehicle.
- **New parts:**
  - `TrafficIstHouse` (wooden bay-window house)
  - `TrafficIstTram`
  - `TrafficIstSimit`
  - `TrafficIstSkyline`

**3. Banliyö (N)**
- **Theme / mood:** an American suburb on a sunny weekend.
- **Layout:** **curving loop roads** and **cul-de-sacs**: dead ends to get trapped in. Lawns, a school, sprinklers.
- **New parts:**
  - `TrafficSubHouse` (×3 variants)
  - `TrafficSubFence`
  - `TrafficSubSchool`
  - `TrafficSubMailbox`

**4. Neon Tokyo (N)**
- **Theme / mood:** a Tokyo-style city at rainy night. Neon signs, vending machines.
- **Layout:** a grid plus an **elevated ring expressway** (a second level, 4 ramps): routes in two layers.
- **New parts:**
  - `TrafficTokyoTower`
  - `TrafficTokyoSign` (emissive)
  - `TrafficTokyoExpressway` (20 m pieces, pillars)
  - `TrafficTokyoVending`
- **Edge:** expressway rails 1.4 m plus invisible 3.5 m.

### 3.20 HIRSIZ POLİS (scenes; wave 4)
Constraint: police station, hideout, escape zones, gold spawns, `Soaked` water. The edge is **Wall** plus the scene
KillVolume; water uses Soaked.

**1. Kıyı Şehri (K)**
- **Layout:** Map_City: stream, canal, sea.

**2. Kapadokya (N), kaldırıldı 2026-12-16**
- **Theme / mood:** fairy chimneys and cave houses at sunrise, hot-air balloons in the sky.
- **Layout:**
  - Twisting valleys between chimneys.
  - The hideout is a cave church.
  - Gold sits in the chimney niches.
  - A **tunnel through a rock** is a robbers' shortcut, too narrow for two cars.
- **New parts:**
  - `CopsCappChimney` (×3)
  - `CopsCappCaveHouse`
  - `CopsCappBalloon`
  - `CopsCappTunnel`

**3. Altına Hücum Kasabası (N)**
- **Theme / mood:** a Wild West gold-rush mining town, dusty afternoon.
- **Layout:**
  - A main street.
  - The sheriff's office is the police station.
  - A mine entrance with **mine-cart tunnels** links to the far side.
  - A river ford (Soaked deep pools).
- **New parts:**
  - `CopsWestSaloon`
  - `CopsWestSheriff`
  - `CopsWestMine`
  - `CopsWestCart`
  - `CopsWestWaterTower`

**4. Hapishane Adası (N)**
- **Theme / mood:** a prison island in a foggy bay, grey morning, a foghorn.
- **Layout:**
  - The cops' base is the prison yard.
  - The robbers' hideout is an old boathouse.
  - The escape zones are 2 boat docks.
  - A causeway bridge leads to a small mainland strip.
  - The sea is Soaked.
- **New parts:**
  - `CopsPrisonBlock`
  - `CopsPrisonWall`
  - `CopsPrisonTower`
  - `CopsPrisonDock`
  - `CopsPrisonBoat`

### 3.21 PARK USTASI (scenes; wave 4)
Constraint: rows of bays (target cells), parked-car slots, pillars. Today it has **no fall check**. Add a KillVolume
and the GameMode fall guard. The edge is **Wall** plus the KillVolume.

**1. AVM Otoparkı (K)**
- **Layout:** the mall garage with baked light.

**2. Açık Hava Sineması (N)**
- **Theme / mood:** a drive-in cinema at night. A huge screen showing a film loop, a projector beam, a popcorn stand.
- **Layout:** **curved terraced rows** fanning towards the screen. The bays are angled.
- **New parts:**
  - `ParkCinemaScreen` (40 x 2 x 20, emissive)
  - `ParkCinemaStand`
  - `ParkCinemaSpeakerPost`
  - `ParkCinemaTerrace`

**3. Oto Galeri Fuarı:** removed on 2026-12-14, it did not fit the game's look (docs/ART_DIRECTION.md).

**4. Otoyol Dinlenme Tesisi (N)**
- **Theme / mood:** a highway rest stop at dusk. Fuel islands, a diner with neon, parked trucks.
- **Layout:** open-air. **Trucks drive through** the lot on a fixed lane: a moving hazard.
- **New parts:**
  - `ParkStopFuelIsland`
  - `ParkStopDiner`
  - `ParkStopTruck` (3 x 16 x 4)
  - `ParkStopCanopy`

### 3.22 DYNO (scenes; wave 4)
Constraint: 1-8 bays on rollers, the shared camera, the megascreen. The 7 player-count layouts are baked per theme.
Better, a runtime `EnsureHallCount` builds them per theme, so no 4 x 7 scenes are needed. The edge is not applicable.

**1. Motorsport Atölyesi (K)**
- **Layout:** the bays in a row.

**2. Mahalle Sanayisi (N)**
- **Theme / mood:** a Turkish industrial-estate street of small shops at evening. Each bay is an usta's shop with a
  rolling shutter. A tea stove, signs.
- **Layout:** **a street of shopfronts**: the bays face across the street.
- **New parts:**
  - `DynoSanayiShop`
  - `DynoSanayiShutter`
  - `DynoSanayiTea`
  - `DynoSanayiSign`

**3. Ar-Ge Laboratuvarı (N)**
- **Theme / mood:** a clean white OEM test lab. Robot arms, a glass control room.
- **Layout:** the bays in a **semicircle** round the screen.
- **New parts:**
  - `DynoLabBay`
  - `DynoLabRobot`
  - `DynoLabControl`
  - `DynoLabFan`

**4. Yeraltı Tuning Garajı (N)**
- **Theme / mood:** a concrete basement at night. Underglow neon, posters, a smoke machine.
- **Layout:** **two facing rows**, with the screen on the end wall.
- **New parts:**
  - `DynoUnderBay`
  - `DynoUnderNeon`
  - `DynoUnderPoster`
  - `DynoUnderSpeaker`

### 3.23 AKROBASİ YARIŞI (code; wave 5)
The five tracks are already five different layouts, all in the sky. Give each a theme through its **rail and road
art plus a backdrop**. Only map 1 keeps the pure sky. The edge is **Drop**: killY as now, then the checkpoint.

**1. Gökyüzü Pisti (K)**
- **Theme / mood:** clouds.

**2. Aquapark Kaydırakları (T of Duvar Ustası)**
- **Theme / mood:** tube-slide walls in blue and yellow, pools below (the kill plane under the pool surface),
  inflatables.
- **New parts:**
  - `StuntAquaRail`
  - `StuntAquaPool`
  - `StuntAquaFloatie`

**3. Saat Kulesi (T of Spiral Kule)**
- **Theme / mood:** brass and copper clockwork, giant gears turning beside the spiral, a clock face backdrop.
- **New parts:**
  - `StuntClockGear` (rotating, no collider)
  - `StuntClockFace`
  - `StuntClockRail`

**4. Rüzgâr Santrali (T of Uçuş Hattı)**
- **Theme / mood:** sea cliffs with turning wind turbines; the jumps cross between cliff tops.
- **New parts:**
  - `StuntWindTurbine` (rotating blades)
  - `StuntWindCliff`
  - `StuntWindRail`

**5. Mini Bahçe (T of Yılan Yolu)**
- **Theme / mood:** a tiny car in a garden. Giant flowers, a garden hose as the wall rides, a snail.
- **New parts:**
  - `StuntGardenFlower`
  - `StuntGardenHose`
  - `StuntGardenSnail`
  - `StuntGardenLeaf`

---

## 4. Production waves

Order: buggy and user-flagged first, then the modes with the fewest maps, then the re-layouts, then the heavy scenes.

### Wave 0: tooling (before anything)
- `ArenaZAudit` and `MapSanity` EditMode tests (2.2, 2.3).
- The GameMode shared fall guard (`WorldFloorY` / `OnFellOutOfWorld`).
- A `KillVolume` prefab.
- An `ArenaShell` helper in ArenaKit.
- The Blender coplanar scan in the build scripts.
- **Exit:** the tests run in batchmode and list today's offenders. That list seeds wave 1.

### Wave 1: the bugs and the user's examples
Modes: Futbol, Bomba, Sumo, Taç Kapma.
- **Futbol:** fix z-fighting on the 3 scenes, rework Plaj, add Volcano and Fjord.
- **Bomba:** z-fixes, wall heights at the kickers, add Metro İstasyonu.
- **Sumo:** six re-themes in `sumo_arenas_a/b.py`, with backdrops per arena.
- **Taç Kapma:** the HillArenas set: 4 new maps; the KotH `mapScenes` list switches.

### Wave 2: single-map code modes, plus spleef (which loses all its themes to wave 1)
Modes: Çöken Zemin, Tron, Boya, Mayın Tarlası, Gece Avı.
- **Boya:** the rim fix ships first, inside this wave.
- **Çöken Zemin:** the Kristal Mağara two-floor feature is the riskiest item. Build it last in the wave, behind
  `onlyArena`.

### Wave 3: re-layouts of the themed code modes
Modes: Bayrak Kapma, Derby, Kral Arabası, Kırmızı Işık, Sayı Kapmaca, Labirent.

### Wave 4: cities, interiors, scenes
Modes: Trafikte Saklambaç, Hırsız Polis, Park Ustası, Dyno.

### Wave 5: tracks
Modes: Drift (Rize re-theme, Havalimanı), Yarış (İskoç), Savaş Yarışı (4 tracks), Akrobasi (4 re-themes).

### Gate for every wave
1. `compile_check.sh` passes.
2. ArenaZAudit and MapSanity are green for every map touched.
3. The playtest contact sheet has 4 shots per map, 2 of them at grazing angles.
4. The bots finish a round on every new layout.
5. The theme registry (section 6) is updated.

---

## 5. Retired or reassigned themes

| Old | Where | Becomes | Why |
|---|---|---|---|
| Gök Platformu (sky platform) | Spleef | Kristal Mağara | "Sky" belongs to stunt Gökyüzü Pisti only |
| Lav Gölü (lava lake) | Spleef | Cam Sera | Lava belongs to Futbol Volkan Kalderası |
| Buzul (glacier) | Spleef | Opera Sahnesi | Ice belongs to Futbol Buz Fiyordu |
| (none) | Spleef | Dev Yapboz | A new fourth map |
| Buz Kalesi (ice castle) | King | Oyuncak Odası | Ice belongs to Futbol. Its props go to the fjord backdrop. |
| Kale Bahçesi (hedge garden) | King | Turnuva Meydanı | "Hedge" belongs to the labyrinth |
| Gök Karesi (sky tiles) | Number floor | Yarışma Stüdyosu | Sky |
| Orman Gölü (forest lake) | Number floor | Bataklık Nilüferleri | Too close to the CTF forest camp |
| Liman Rıhtımı (harbour at night) | Derby | Gladyatör Kolezyumu | Harbour belongs to the drift port |
| Şehir Caddesi (city avenue) | Red light | Lale Bahçeleri | City belongs to traffic and cops |
| Gökyüzü Çayırı (sky meadow) | CTF | Golf Kulübü | Sky |
| Dağ Geçidi (mountain pass) | Drift | Rize Çay Bahçeleri | Mountain pass belongs to race Alp Geçidi |
| 6 x sky islands | Sumo | 6 themes | All the same look |
| Sumo islands | KotH | its own HillArenas | Shared maps |
| Race tracks | Combat race | its own 4 tracks | Shared maps |
| Scrapyard corner | Night hunt village | lumber mill | Scrapyard belongs to the bomb |
| Sky backdrop of Tron / Paint / Red light | those modes | per-map themes | Sky |

---

## 6. Theme registry (all 96 maps, one theme each)

| # | Mode | Map | Theme family (the owner) |
|---|---|---|---|
| 1 | Futbol | Stadyum | modern sports stadium |
| 2 | Futbol | Plaj Kupası | tropical beach |
| 3 | Futbol | Sokak Kafesi | urban street court at night (graffiti) |
| 4 | Futbol | Volkan Kalderası | volcano / lava |
| 5 | Futbol | Buz Fiyordu | ice / arctic |
| 6 | Sumo | Dev Pikap | DJ turntable / night club |
| 7 | Sumo | Dev Langırt | pinball / arcade |
| 8 | Sumo | Gökdelen Tepesi | skyscraper rooftop |
| 9 | Sumo | Yörünge İstasyonu | orbital space station |
| 10 | Sumo | Kıyamet Stadyumu | post-apocalyptic ruins |
| 11 | Sumo | Yüzen Pazar | Thai floating market |
| 12 | Taç Kapma | Sirk Çadırı | circus big top |
| 13 | Taç Kapma | Dev Doğum Günü Pastası | cake / party food |
| 14 | Taç Kapma | Dev Satranç Parkı | chess / city park |
| 15 | Taç Kapma | Deniz Feneri Kayası | lighthouse rock islet |
| 16 | Yarış | Grand Prix | motorsport circuit |
| 17 | Yarış | Sahil Yolu | coastal cliff road |
| 18 | Yarış | Alp Geçidi | alpine mountain pass |
| 19 | Yarış | İskoç Yaylaları | Scottish highlands / heather / castle ruins |
| 20 | Savaş Yarışı | Askeri Poligon | military proving ground |
| 21 | Savaş Yarışı | Pamukkale Travertenleri | travertine hot-spring terraces |
| 22 | Savaş Yarışı | Dinozor Vadisi | prehistoric jungle |
| 23 | Savaş Yarışı | Gelecek Şehri | clean future city / glass tubes |
| 24 | Drift | Liman (gündüz/gece) | harbour / container port |
| 25 | Drift | Kızıl Kanyon | red-rock canyon |
| 26 | Drift | Rize Çay Bahçeleri | tea terraces |
| 27 | Drift | Terk Edilmiş Havalimanı | abandoned airfield |
| 28 | Bomba | Bomba Fabrikası | heavy industry factory |
| 29 | Bomba | Hurdalık | scrapyard |
| 30 | Bomba | Taş Ocağı | quarry |
| 31 | Bomba | Metro İstasyonu | underground metro / trains |
| 32 | Çöken Zemin | Kristal Mağara | crystal cave |
| 33 | Çöken Zemin | Cam Sera | glass greenhouse |
| 34 | Çöken Zemin | Opera Sahnesi | opera house / stage |
| 35 | Çöken Zemin | Dev Yapboz | jigsaw puzzle / tabletop |
| 36 | Sayı Kapmaca | Disko | disco dance floor |
| 37 | Sayı Kapmaca | Bataklık Nilüferleri | swamp / bayou |
| 38 | Sayı Kapmaca | Yarışma Stüdyosu | TV quiz show studio |
| 39 | Sayı Kapmaca | Arı Kovanı | beehive / honey |
| 40 | Kırmızı Işık | Oyun Parkı | kids' playground |
| 41 | Kırmızı Işık | Lale Bahçeleri | tulip fields / windmill |
| 42 | Kırmızı Işık | Şantiye | construction site |
| 43 | Kırmızı Işık | Gece Müzesi | museum at night |
| 44 | Bayrak Kapma | Golf Kulübü | golf course |
| 45 | Bayrak Kapma | Orman Kampı | pine forest camp |
| 46 | Bayrak Kapma | Mars Üssü | Mars surface base |
| 47 | Bayrak Kapma | Korsan Koyu | pirate cove |
| 48 | Derby | Toprak Arena | dirt motorsport arena |
| 49 | Derby | Çiftlik Çamuru | farm / barn |
| 50 | Derby | Gladyatör Kolezyumu | Roman colosseum |
| 51 | Derby | Kaykay Parkı | skate park |
| 52 | Kral Arabası | Turnuva Meydanı | medieval jousting tournament |
| 53 | Kral Arabası | Çöl Kalesi | desert kasbah |
| 54 | Kral Arabası | Oyuncak Odası | toy room / bedroom |
| 55 | Kral Arabası | Batık Atlantis | sunken underwater ruins |
| 56 | Labirent | Çit Labirenti | hedge maze |
| 57 | Labirent | Mısır Tarlası | corn field |
| 58 | Labirent | Antik Tapınak | Egyptian sandstone temple |
| 59 | Labirent | Dev Kütüphane | library |
| 60 | Mayın Tarlası | Cephe Hattı | war no-man's-land |
| 61 | Mayın Tarlası | Dev Mayın Avcısı | retro computer desktop |
| 62 | Mayın Tarlası | Savana | African savanna |
| 63 | Mayın Tarlası | Tuz Gölü | salt flat / flamingos |
| 64 | Boya Savaşı | Ressam Atölyesi | artist's studio / canvas |
| 65 | Boya Savaşı | Holi Festivali | Indian colour festival |
| 66 | Boya Savaşı | Çizgi Roman | comic book page |
| 67 | Boya Savaşı | Çini Avlusu | Ottoman tiled courtyard |
| 68 | Tron | Sanal Izgara | virtual neon grid |
| 69 | Tron | Derin Okyanus Çukuru | abyssal deep sea |
| 70 | Tron | Retrowave Gün Batımı | 80s synthwave |
| 71 | Tron | Aurora Taş Çemberi | standing stones under aurora |
| 72 | Gece Avı | Lanetli Köy | cursed village |
| 73 | Gece Avı | Gece Hayvanat Bahçesi | zoo |
| 74 | Gece Avı | Dev Mantar Ormanı | giant glowing mushrooms |
| 75 | Gece Avı | Sular Altındaki Kasaba | drowned town |
| 76 | Trafikte Saklambaç | Merkez Şehir | modern downtown grid |
| 77 | Trafikte Saklambaç | İstanbul Mahallesi | old Istanbul neighbourhood / tram |
| 78 | Trafikte Saklambaç | Banliyö | suburb / cul-de-sacs |
| 79 | Trafikte Saklambaç | Neon Tokyo | Japanese neon night city |
| 80 | Hırsız Polis | Kıyı Şehri | canal and seaside town |
| 81 | Hırsız Polis | Kapadokya | fairy chimneys / cave houses |
| 82 | Hırsız Polis | Altına Hücum Kasabası | Wild West gold rush |
| 83 | Hırsız Polis | Hapishane Adası | prison island |
| 84 | Park Ustası | AVM Otoparkı | mall parking garage |
| 85 | Park Ustası | Açık Hava Sineması | drive-in cinema |
| 86 | - | (removed) | - |
| 87 | Park Ustası | Otoyol Dinlenme Tesisi | highway rest stop / diner |
| 88 | Dyno | Motorsport Atölyesi | motorsport workshop |
| 89 | Dyno | Mahalle Sanayisi | Turkish small-shop industrial estate |
| 90 | Dyno | Ar-Ge Laboratuvarı | clean R&D lab |
| 91 | Dyno | Yeraltı Tuning Garajı | underground tuning basement |
| 92 | Akrobasi | Gökyüzü Pisti | open sky / clouds (removed 2026-12-26: the mode builds its course, `StuntCourse.md`) |
| 93 | Akrobasi | Aquapark Kaydırakları | water park (removed 2026-12-26: the mode builds its course, `StuntCourse.md`) |
| 94 | Akrobasi | Saat Kulesi | clockwork / steampunk (removed 2026-12-26: the mode builds its course, `StuntCourse.md`) |
| 95 | Akrobasi | Rüzgâr Santrali | wind turbines / sea cliffs (removed 2026-12-26: the mode builds its course, `StuntCourse.md`) |
| 96 | Akrobasi | Mini Bahçe | miniature garden (removed 2026-12-26: the mode builds its course, `StuntCourse.md`) |

The duplicate check was done by family. The close calls, kept on purpose and kept apart in dressing:
- **Yörünge İstasyonu vs Mars Üssü:** orbit, black and white, versus a red planet surface. The user asked for a space
  station.
- **Kıyamet Stadyumu vs Futbol Stadyum:** ruined and overgrown versus new. The user asked for a post-apocalyptic stadium.
- **Kızıl Kanyon vs Altına Hücum:** the canyon carries no western props.
- **Pamukkale vs Tuz Gölü:** terraces with water versus a flat cracked crust.
- **Dev Pikap vs Disko:** a turntable machine versus a dance floor. The pikap gets no mirror ball; the disco gets no
  turntable.
- **Neon Tokyo vs Retrowave:** a real city in rain versus an abstract 80s vector world.
- **Plaj Kupası vs Korsan Koyu:** a modern beach bar versus pirate ships. The cove gets no beach-sport props.
- **Rüzgâr Santrali vs Lale Bahçeleri:** modern turbines versus a Dutch windmill.

No other family appears twice.

---

## 7. Risks and open questions
- **Code features needed** (small, each behind its own arena):
  - spleef second floor;
  - number-floor `CellPosition`;
  - red-light polyline progress;
  - mine-race cell mask;
  - paint rectangle plus mask;
  - tron shrink shape;
  - CTF / derby / king per-theme `Build<Theme>()`;
  - TrafficCity presets;
  - KotH's own scene list;
  - Dyno themes via runtime hall building.
- **Ice grip on Buz Fiyordu:** a tuning flag. Decide in playtest.
- **The combat race's overlap with the race tracks has ended:** it plays only its own four `Map_Combat_*` scenes
  (`PrototypeBuilder.CombatMaps`).
- **Bots:** every new layout needs nav data. CTF, king and derby use road points; bomb uses BotNavGraph; spleef, paint
  and tron use BotGrid. A layout is not done until 3 bots play a full round on it.
- **Performance:** every arena stays within the existing per-arena budgets: < 300 draw calls with FlatMarks batching,
  and models within the tri limits in 2.4.
