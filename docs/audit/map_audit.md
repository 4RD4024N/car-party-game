# Map audit: z-fighting and falling out of the world

Date: 2026-11-05. The audit covers every map of every mode: 61 mode/map combinations in play mode, plus 30 map scenes scanned in the editor.

## How it was run

The user asked that the run not use up GPU memory while they played. Every Unity run therefore used `-batchmode -nographics`, which uses no GPU and no VRAM. Because nothing is rendered, the usual camera stills could not be taken. In their place the audit writes one PNG per map, drawn on the CPU from a top-down height map of the floor colliders:

- grey: floor, shaded by height
- blue-tinted: floor no car can reach
- magenta: holes
- yellow: open edges
- red: z-fight spots
- cyan: places where a car left the world

### Tools

- `Assets/_Game/Tests/PlayMode/MapAuditPlaytest.cs` (`[Explicit]`, category Playtest)
  - `AuditEveryMap` (PlayMode test). It loads the Playground, starts solo with 5 bots and the local car turned into a bot, and goes through every mode in `GameManager.Modes`. It forces each of the mode's maps:
    - code arenas through `onlyArena` / `onlyMap`;
    - scene maps through a single-entry `mapScenes`;
    - for the dyno, only the six-bay hall is tested, because the hall is picked by player count.
    For each map it does the following:
    1. **Z-scan.** It collects the world triangles of every visible, opaque, static `MeshRenderer`. Player cars and dynamic rigidbodies are skipped. Triangles are grouped by normal, cut into planes 2 mm thick, and swept along one axis. A pair is reported when its exact overlap area (polygon clip) is at least 4 cm². Each pair is tagged with:
       - SAME: same renderer, meaning the overlap is inside one model;
       - same-material;
       - DUPLICATE: two renderers with an identical transform;
       - covered: the spot lies inside another collider.
    2. **Floor grid.** It casts rays down over the bounds of the map colliders, every 0.5 to 1 m. It takes the highest upward face with room for a car below the cars' height, so a stadium lid is not counted as floor. It floods outward from the cars over steps a wheel can take. It reports holes (no floor, with floor on all four sides within 6 m, and next to an area cars can reach). It reports open edges (reachable floor that ends with no wall at 0.6 m height).
    3. **Drop test.** One car is teleported 25 m below the lowest floor. The mode has 5 s to take it out or put it back.
    4. **Drive.** Bots drive for 22 s. Any car more than 20 m below the lowest floor for over 3 s that nothing handles is logged, with the place it left from.
  - `ScanScenesInEditMode` (run with `-executeMethod`). This runs the same z-scan over every scene in `Scenes/Maps`, opened in the editor. Imported models cannot be read in play mode, and static batching merges them there. Objects that are animated or moved by a script are skipped (cable cars, birds, sheep, tumbleweeds, cranes), because the editor position is not where they are seen.
  - `DumpMeshCache` (run with `-executeMethod`). In edit mode it writes the vertex and index data of every non-readable mesh under `Assets/_Game/Art` to `Recordings/MapAudit/meshcache`, about 3,500 meshes and 58 MB. The play-mode scan reads them from there. Without this cache, imported models placed by the C# arena builders could not be scanned.
- Runner: `Unity.exe -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testFilter CarParty.Tests.MapAuditPlaytest`. `MAPAUDIT_OUT` sets the output folder. `MAPAUDIT_ONLY` takes comma-separated substrings of map labels.
- Output folders, all git-ignored, under `Recordings/MapAudit/`:
  - `before_play/` and `before/` (scenes): the first runs;
  - `after_play/`, `after2_play/`, `after3_play/`, `after/` (scenes): the runs after the fixes;
  - `final_play.txt`: the latest result for each map.

The upkeep step `PrototypeBuilder.RunUpkeepOnce` ran first. The re-exported models imported, and the Football Beach and Street scenes were rebuilt. Upkeep also asked for "Car Party → Rebuild Cars" for 7 RealCars that were imported again. That step was not run, because it touches `Car.prefab`.

## Falling out of the world

Before the fixes, three modes had **no fall check at all**: a car under the map kept falling forever.

| Mode | Before | Fix | After |
|---|---|---|---|
| Football (all 3 pitches) | Drop test: NOT CAUGHT. The stadiums are sealed (0 m of open edge, no holes), so this was a missing safety net, not a known exit. | `FootballMode.Tick`: a car more than 12 m below the pitch (in pitch space) is put back on its kick-off spot. | caught |
| Dyno (`Map_Dyno_06`, the six-bay hall that is actually played) | Drop test: NOT CAUGHT. | `DynoMode.Tick`: a car below `center.y - 10` goes back onto its own bay. | caught |
| Parking (`Map_Parking`) | Drop test: NOT CAUGHT. | `ParkingMode.Tick`: a car below `center.y - 10` goes back to its start. | caught |

All other modes already caught falls: sumo, king of the hill, spleef, number floor, bomb, derby, tron and paint eliminate the car; the races, CTF, the maze, the king's car, night hunt, traffic hunt, mine race, red light, drift and stunt respawn it. In the 22 s bot drives, **no car left the world uncaught on any map**, before or after the fixes. Dyno layouts 01 to 05 and 07 to 08 showed "falls" in the first run, but those came from the audit forcing a hall that does not match the player count (six cars put on bays that are not in that scene). They cannot happen in the game, and the audit now tests only the matching hall.

Holes and open edges that remain are all in modes that catch falls:

- Race tracks: 4 to 298 "holes", which are gaps between wall segments and the shore along the road, plus 183 to 379 m of open edge. RaceMode respawns below `fallY`.
- Drift Pass and Canyon: open terrain and the cliff edge (590 to 636 holes, 117 to 6,388 m of open edge). DriftMode respawns below `center.y - 10`.
- Cops and Robbers (City): 7 holes and 133 m of open edge. It respawns below `fallHeight`.
- Sumo, spleef, number floor and bomb #2 (quarry): their edges are open by design, and they eliminate below the floor.

## Z-fighting: what was found and fixed (C# arena builders)

| Map | Problem | Fix |
|---|---|---|
| Spleef sky arena (#0) | `SuspendedFrame` beams had the same thickness as the `CornerTower`s and ran through them. Beams of neighbouring sides overlapped at the corners. 16 pairs, 86 m². `LowerDeckEdge` corners overlapped the same way. | `SpleefArenaArt`: the frames are 2.6 m thick and end at the towers (`frame*2-3`). The deck edges alternate long and short per side. Now 0 pairs. |
| Spleef lava lake (#1) | 70 random `Crust` slabs at one height: overlapping slabs shared their tops (26 m²). | `SpleefMode.Arenas`: each slab is offset by `(i%7)*3 cm` in height. |
| Stunt race (all maps) | The tops of `Pillar` and `PillarCap` were level (96 pairs, 179 m²). | `StuntTrack`: each pillar ends 0.4 m inside its cap. Now 6 small pairs: checkpoint posts of the Snake wall-ride, and chequer seams. |
| Bomb factory (#0) | Hazard stripe bands of perpendicular walls crossed at the corners at the same height, in two colours (10 m²). The perimeter walls overlapped at the corners. Shed pillars were level with the shed walls' tops. The bridge ramps had the same width as the deck, so their sides lay in the deck's sides. | `BombMode.Arena`: the bands on two of the sides are 5 mm higher. Two of the outer walls stop at the others' inner faces. Pillars go 0.2 m into the roof. Ramps are 6 cm narrower than the deck. |
| Bomb scrapyard / quarry (#1, #2) | `PieceWalls` pieces 10.05 m long overlap their neighbours by 5 cm, with their fronts and tops in one plane. | `BombMode.Yards`: every other piece is 3 cm slimmer and lower. |
| CTF meadow (#0) | The E/W walls ran 0.5 m into the N/S walls at each corner. | `CaptureTheFlagMode`: E/W walls are `size.y - 1` long. |
| CTF forest / Mars (#1, #2) | Corners overlapped the same way, and the 10 m pieces overlapped each other by 2 cm. | `CaptureTheFlagMode.Arenas`: the same shorter side walls, and every other piece slimmer and lower. Mars went from 50 pairs (5.3 m²) to 28 pairs (0.8 m²). |
| Labyrinth (all 3) | At every junction the crossing walls shared their tops, and collinear walls shared tops and fronts. Garden maze: 454 m². Corn maze: 4,497 m². | `LabyrinthMode`: the runs along z are 3 cm taller. Inner walls are 4 cm slimmer and sit 1.5 cm above or below the runs. Alternate inner walls in a line, and alternate themed pieces, are another hair slimmer and lower. Blocks are 3 cm lower. Garden: 454 → 142 m². Corn: 4,497 → 16 m². Temple: 569 → 52 m². What remains are faces inside one model (same palette material). |
| Derby dock (#2) | Container stacks 28 m long were placed 22 m apart, so their sides lay in one plane over 480 m². | `DerbyMode.Arenas`: they are spaced 28.5 m apart. 1,831 m² → 4 m². |
| Parking (all bays) | The four `BayGlow` bars overlapped at the bay corners. | `ParkingMode`: the side bars run past the corners and the end bars sit between them. |
| Race gates (all race tracks) | The banner's ends were flush with the outer sides of the pillar models (9 pairs per gate). | `RaceTrackSet` (applied at runtime) and the `PrototypeBuilder.Modes` gate builder: the banner is `2*half + 0.5`, so its ends sit inside the pillars. |
| Map_Ground (scene) | The four boundary walls overlapped at every corner (4 pairs, 20 m²). | `Map_Ground.unity`: Wall_1 and Wall_3 have scale x 149 instead of 151, and `PrototypeBuilder.Playground` builds them that way. Now 0 pairs. |

Shared `FlatMarks` helper: I first tried stacking every colour 4 mm above the previous one. That collided with the hand-set heights used by TrafficCity (marks at 0.010, 0.015, 0.020 and 0.030 m) and created a new fight there. I reverted it and fixed the only real cross-colour case (the bomb corner stripes) at its call site.

All fixes keep `bash Tools/compile_check.sh` green (`COMPILE OK`).

## Before → after per map (play mode)

The "before" run could not read imported models: 589 meshes were skipped, so arenas built from models looked clean. The after runs read them from the mesh cache, so the after counts include pairs that the first run never saw. Labyrinth, CTF, bomb yards, the king's car, red light and similar arenas show 0 → N for that reason, not because they got worse. Look at the area totals and the classification below.

| Map | Z-fight pairs (cm²) before → after | Holes | Open edge m | Falls not caught | Drop test before → after |
|---|---|---|---|---|---|
| SumoMode/Map_Sumo_01..06 (6 maps) | 0 → 0 | 0 → 0 | 114 to 290 (falling off is the game) | 0 → 0 | caught → caught |
| KingOfTheHillMode/Map_Sumo_01, 02, 05 | 0 → 0 | 0 → 0 | 114 to 160 | 0 → 0 | caught → caught |
| FootballMode/Map_Football | 0 (0) → 0 (0) | 0 → 0 | 0 → 0 | 0 → 0 | **NOT CAUGHT → caught** |
| FootballMode/Map_Football_Beach | 0 (0) → 0 (0) | 0 → 0 | 0 → 0 | 0 → 0 | **NOT CAUGHT → caught** |
| FootballMode/Map_Football_Street | 0 (0) → 0 (0) | 0 → 0 | 0 → 0 | 0 → 0 | **NOT CAUGHT → caught** |
| RaceMode/Map_Race_MountainPass | 0 (0) → 0 (0) | 24 → 24 | 278 → 279 | 0 → 0 | caught → caught |
| RaceMode/Map_Race_GrandPrix | 0 (0) → 1 (10847) | 4 → 4 | 183 → 183 | 0 → 0 | caught → caught |
| RaceMode/Map_Race_CoastalRoad | 0 (0) → 0 (0) | 298 → 298 | 379 → 379 | 0 → 0 | caught → caught |
| BombMode/#0 factory | 3 (112627) → 15 (31609) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| BombMode/#1 scrapyard | 0 (0) → 104 (34038) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| BombMode/#2 quarry | 1 (10) → 79 (190888) | 0 → 0 | 560 → 560 | 0 → 0 | caught → caught |
| CombatRaceMode/Map_Race_MountainPass | 0 (0) → 37 (2726) | 24 → 24 | 278 → 279 | 0 → 0 | caught → caught |
| CombatRaceMode/Map_Race_GrandPrix | 0 (0) → 35 (13081) | 4 → 4 | 183 → 183 | 0 → 0 | caught → caught |
| CombatRaceMode/Map_Race_CoastalRoad | 0 (0) → 24 (4468) | 298 → 298 | 379 → 379 | 0 → 0 | caught → caught |
| CopsAndRobbersMode/Map_City | 0 (0) → 2 (241) | 7 → 7 | 133 → 133 | 0 → 0 | caught → caught |
| CaptureTheFlagMode/#0 meadow | 0 (0) → 2 (9) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| CaptureTheFlagMode/#1 forest | 0 (0) → 25 (5974) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| CaptureTheFlagMode/#2 mars | 0 (0) → 28 (7688) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| DynoMode/Map_Dyno_06 | 89 (52898) → 85 (52504) | 3 → 5 | 36 → 36 | 0 → 0 | **NOT CAUGHT → caught** |
| LabyrinthMode/#0 garden | 0 (0) → 152 (1424665) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| LabyrinthMode/#1 corn | 0 (0) → 581 (162829) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| LabyrinthMode/#2 temple | 0 (0) → 1270 (518073) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| StuntRaceMode (all maps built together) | 96 (1793594) → 6 (17098) | 0 → 0 | 118 → 118 | 0 → 0 | caught → caught |
| SpleefMode/#0 sky | 16 (859998) → 0 (0) | 0 → 0 | 542 → 542 | 0 → 0 | caught → caught |
| SpleefMode/#1 lava | 1 (259760) → 12 (139117) | 0 → 0 | 534 → 534 | 0 → 0 | caught → caught |
| SpleefMode/#2 glacier | 0 (0) → 9 (122571) | 0 → 0 | 814 → 814 | 0 → 0 | caught → caught |
| NumberFloorMode/#0..#2 | 0 → 0 / 12 / 15 | 0 → 0 | 198 | 0 → 0 | caught → caught |
| NightHuntMode | 0 (0) → 72 (83841) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| TrafficHuntMode | 87 (84687200) → 125 (92657620) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| ParkingMode/Map_Parking | 34 (3256441) → 22 (3254260) | 0 → 0 | 0 → 0 | 0 → 0 | **NOT CAUGHT → caught** |
| DerbyMode/#0 dirt | 3 (257) → 47 (32898) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| DerbyMode/#1 farm | 4 (263) → 58 (35561) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| DerbyMode/#2 dock | 2 (140) → 56 (39583); 18,314,170 cm² in the first FBX-aware run | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| KingCarMode/#0..#2 | 0 → 8 / 75 / 75 | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| MineRaceMode | 0 (0) → 6 (18548) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| PaintMode | 0 (0) → 5 (60432) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| RedLightMode/#0..#2 | 1 → 6 / 106 / 100 | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| DriftMode/Map_Drift_Port | 767 (22389230) → 769 (22421610) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |
| DriftMode/Map_Drift_Pass | 5 (62300) → 6 (6506) | 590 → 590 | 6388 → 6388 | 0 → 0 | caught → caught |
| DriftMode/Map_Drift_Canyon | 2 (1117) → 1 (6961) | 636 → 636 | 117 → 117 | 0 → 0 | caught → caught |
| TronMode | 1 (72398) → 5 (142440) | 0 → 0 | 0 → 0 | 0 → 0 | caught → caught |

### What the remaining pairs are

For the final run of each map, the pairs are classified below.

- **Different objects with different materials** (the case that really flickers):
  - Dyno hall (41): pieces of the `WarmWorkshop_Modular` model, such as mortar against wall tops and the rear safety-paint strip.
  - Parking (14): inside the `MallParking_144` model, where the Collision_*, Visual_* and Exterior_* meshes are all drawn on top of each other.
  - Traffic hunt (14): parked and traffic car models (Chassis/Body against body_details).
  - Derby (1 to 3): parked car models.
  - Drift Pass (2): cable-car cabins passing each other, which is transient.
  - Stunt race (2): chequer seams, 5 cm².
  - CTF Mars (1): a rock face level with the ground.
  - Bomb quarry (1).

  None of these comes from the C# arena code.
- **Same material, different objects.** These are mostly the same model meeting itself at wall joins: maze wall models, king's-car desert walls, red light gantry against housing, tron edge walls, paint rims, scrap fences, quarry cliffs. Both faces are the same palette colour with the same normal, so the overlap shows no visible flicker, but it is counted.
- **Same renderer** (inside one model): spleef cells, the stunt piece, drift containers and the port crane, cars, pickups. These are model-internal and outside the scope of this pass (the model workstream).

## Scene maps (edit-mode scan, imported models)

| Scene | Before pairs (cm²) | After pairs (cm²) | Remaining, all inside imported models or builder meshes |
|---|---|---|---|
| Map_Ground | 4 (199735) | **0 (0)** | — |
| Map_Football / Beach / Street | 0 / 0 / 0 | 0 / 0 / 0 | — |
| Map_Sumo_01..06 | 0, 1, 0, 0, 0, 0 | same | hexagon: decals inside DECO_hexagon_decals |
| Map_Race_MountainPass | 3 (5396) | 3 (5396) | ROAD_001 against DECO_startline (FBX); gate banner and pillar (fixed at runtime by RaceTrackSet) |
| Map_Race_GrandPrix | 16 (157050) | 17 (156786) | DECO_ground against ROAD_016/020 and walls, DECO_ads against walls (FBX) |
| Map_Race_CoastalRoad | 13 (365133) | 13 (365133) | WATER_sea level with ROAD_019 (30 m²), DECO_ground and DECO_startline against ROAD_001 (FBX) |
| Map_City | 55 (26468) | 54 (25937) | ROAD_asph against DECO_lines (crosswalk and markings), canopies (City.fbx) |
| Map_Lobby | 8 (10391) | 3 (10328) | ROAD_007 against SOLID_kart_barrier, ROAD_kart_01 against DECO_kart_startline (Lobby.fbx) |
| Map_Parking / ParkingLightingPreview | 21 (3358717) / 22 | 21 / 22 | MallParking_144: Collision_* meshes are rendered on top of the Visual_* and Exterior_* meshes (up to 134 m² per pair) |
| Map_Dyno, Map_Dyno_01..08 | 23 to 104 | about the same | WarmWorkshop_Modular parts (Structure_* WS_Mortar against WS_Warm ivory tops, BoundaryRear paint) |
| Map_Drift_Port | 962 | 765 | Container.fbx bottoms and port crane (same renderer); YardBays (one mesh, one material) |
| Map_Drift_Pass | 378 | 47 | Markings/Lines against Course tarmac in two places (DriftMapBuilder); cabin glass inside CabinBody; ChevronBoard model |
| Map_Drift_Canyon | 87 | 50 | FlagBanner.fbx bands against fabric; tumbleweed (moving) |
| Map_Drift_Port_CoopPreview | 1778 | 1777 | preview scene, not played |

The drift and lobby drops between the two scene scans come from the scanner learning to skip moving objects, not from any fix.

## What remains, and who should fix it

1. **Imported-model overlaps (Blender side)**:
   - City: ROAD against DECO_lines.
   - Race tracks: road against start line, ground and sea.
   - Lobby: kart road against barrier and start line.
   - Dyno workshop.
   - MallParking_144: either hide its Collision_* renderers or drop them from the visible export.
   - Drift FlagBanner, ChevronBoard, Container, PortCrane.

   These are cross-object or same-mesh overlaps inside one FBX, outside the C# map code.
2. **DriftMapBuilder (Drift Pass)**: the white edge lines and kerbs lie in the course tarmac at two spots (y 278 and 352: 11 m² and 2.4 m²). The cabin glass box is level with the body inside the cabin. Fixing this needs the Drift Pass scene rebuilt. The builder also takes capture stills, which needs the GPU, so it was left for a run with graphics.
3. **Same-model joins with the same palette colour** (maze, desert walls, tron, paint, red light gantries): no visible flicker, so they were left alone.
4. **Race gate banners** in the saved race scenes still have the old +0.6 width. `RaceTrackSet` resizes them to +0.5 at runtime, which is what the play audit measures, so in play they are fixed. The saved scene changes the next time the race maps are rebuilt.
5. **Stills**: there are no GPU camera stills (see "How it was run"). Every map has a CPU-drawn height-map PNG with the findings marked, in `Recordings/MapAudit/*_play/`.
