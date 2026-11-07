# Model z-fighting audit

Scanner: `ArtSource/ZFix3/_build/zscan_fbx.py` (Blender headless). Coplanar = within 2 mm and normals within ~5.7 deg; overlap = projected intersection > 0.2 cm^2 (pairs that only share an edge are ignored). COL_/MK_ objects have no renderer in game and are excluded from the main counts.

Scanned 399 FBX, 179 have visible same-facing overlaps, 78 only have back-to-back faces.

Columns: pairs = overlapping polygon pairs; area = overlap m^2; mismatch = pairs/area whose two faces have different palette colours (these flicker visibly); under = area on downward faces; same/cross = within one mesh / between meshes of the FBX; COL = pairs involving invisible COL_/MK_ meshes; b2b = back-to-back pairs.

## ArtSource/Party/_build/build_ctf_themes.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Party/CtfForestFloor.fbx | 70 | 706.644 | 47 | 634.463 | 1.95 | 0.000 | 70/0 | 0 | 87 | CtfForestFloor / CtfForestFloor, 70, 706.644, [23.333, -12.667, 0.45] |
| Party/CtfMarsFloor.fbx | 88 | 690.669 | 56 | 657.427 | 1.90 | 0.000 | 88/0 | 0 | 76 | CtfMarsFloor / CtfMarsFloor, 88, 690.669, [23.333, -12.667, 0.45] |
| Party/CtfMarsRover.fbx | 24 | 5.760 | 24 | 5.760 | 1.01 | 0.000 | 24/0 | 0 | 10 | CtfMarsRover / CtfMarsRover, 24, 5.760, [0.373, -0.947, 0.272] |
| Party/CtfForestWall.fbx | 22 | 2.591 | 22 | 2.591 | 0.00 | 2.591 | 22/0 | 0 | 22 | CtfForestWall / CtfForestWall, 22, 2.591, [0.167, 1.667, -1.5] |
| Party/CtfForestRamp.fbx | 138 | 1.846 | 138 | 1.846 | 0.50 | 0.336 | 138/0 | 0 | 0 | CtfForestRamp / CtfForestRamp, 138, 1.846, [1.667, -2.993, 0.01] |
| Party/CtfMarsAntenna.fbx | 350 | 1.569 | 22 | 1.200 | 0.00 | 0.012 | 350/0 | 0 | 12 | CtfMarsAntenna / CtfMarsAntenna, 350, 1.569, [1.5, 0.5, -4.9] |
| Party/CtfMarsRamp.fbx | 87 | 1.469 | 87 | 1.469 | 0.50 | 0.000 | 87/0 | 0 | 0 | CtfMarsRamp / CtfMarsRamp, 87, 1.469, [-3.687, -2.323, 0.25] |
| Party/CtfMarsDome.fbx | 2 | 1.272 | 2 | 1.272 | 0.00 | 1.272 | 2/0 | 0 | 3 | CtfMarsDome / CtfMarsDome, 2, 1.272, [-0.488, -7.589, -4.0] |
| Party/CtfMarsFlankLong.fbx | 12 | 0.576 | 12 | 0.576 | 0.00 | 0.000 | 12/0 | 0 | 132 | CtfMarsFlankLong / CtfMarsFlankLong, 12, 0.576, [-5.853, 1.95, -0.717] |
| Party/CtfMarsMiddle.fbx | 10 | 0.255 | 5 | 0.134 | 1.00 | 0.000 | 10/0 | 0 | 4 | CtfMarsMiddle / CtfMarsMiddle, 10, 0.255, [0.283, 6.86, 0.198] |
| Party/CtfMarsWall.fbx | 8 | 0.072 | 0 | 0.000 | 0.00 | 0.000 | 8/0 | 0 | 26 | CtfMarsWall / CtfMarsWall, 8, 0.072, [-0.328, 5.0, 0.117] |
| Party/CtfForestFlankShort.fbx | 4 | 0.032 | 4 | 0.032 | 0.00 | 0.000 | 4/0 | 0 | 0 | CtfForestFlankShort / CtfForestFlankShort, 4, 0.032, [-1.823, -5.0, -0.55] |
| Party/CtfMarsFlankShort.fbx | 20 | 0.021 | 16 | 0.004 | 0.00 | 0.000 | 20/0 | 0 | 21 | CtfMarsFlankShort / CtfMarsFlankShort, 20, 0.021, [1.94, -4.82, 0.464] |
| Party/CtfForestTent.fbx | 10 | 0.020 | 6 | 0.013 | 0.00 | 0.016 | 10/0 | 0 | 8 | CtfForestTent / CtfForestTent, 10, 0.020, [0.583, 0.591, -1.5] |
| Party/CtfForestCampfire.fbx | 1 | 0.000 | 0 | 0.000 | 0.00 | 0.000 | 1/0 | 0 | 7 | CtfForestCampfire / CtfForestCampfire, 1, 0.000, [0.079, 0.277, -0.56] |

## ArtSource/Arenas/_build/build_sumo.py (+sumo_arenas_a.py, sumo_arenas_b.py, sumo_lib.py)

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Arenas/SumoArenas.fbx | 659 | 1121.164 | 531 | 656.882 | 0.57 | 1063.061 | 659/0 | 0 | 150 | DECO_cross_env_clouds / DECO_cross_env_clouds, 36, 270.801, [250.587, -22.786, -11.571] |

## ArtSource/Party/_build/build_derby_redlight_themes.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Party/DerbyFarmFloor.fbx | 98 | 571.535 | 63 | 348.496 | 1.97 | 0.000 | 98/0 | 0 | 0 | DerbyFarmFloor / DerbyFarmFloor, 98, 571.535, [-21.667, 16.333, 0.435] |
| Party/DerbyDockFloor.fbx | 104 | 159.657 | 69 | 157.946 | 2.00 | 0.000 | 104/0 | 0 | 0 | DerbyDockFloor / DerbyDockFloor, 104, 159.657, [3.978, -44.679, 0.459] |
| Party/RedLightSiteFloor.fbx | 37 | 129.006 | 37 | 129.006 | 1.62 | 0.000 | 37/0 | 0 | 0 | RedLightSiteFloor / RedLightSiteFloor, 37, 129.006, [-0.249, -196.363, 0.467] |
| Party/RedLightCityBlock.fbx | 551 | 21.011 | 202 | 7.183 | 0.00 | 1.481 | 551/0 | 0 | 810 | RedLightCityBlock / RedLightCityBlock, 551, 21.011, [4.339, -14.019, -15.967] |
| Party/RedLightCityFloor.fbx | 23 | 15.853 | 22 | 15.772 | 1.62 | 0.000 | 23/0 | 0 | 0 | RedLightCityFloor / RedLightCityFloor, 23, 15.853, [-12.763, -80.839, 0.472] |
| Party/DerbyDockShip.fbx | 7 | 10.040 | 7 | 10.040 | 0.00 | 4.840 | 7/0 | 0 | 39 | DerbyDockShip / DerbyDockShip, 7, 10.040, [19.867, 2.2, -0.0] |
| Party/DerbyDockCrane.fbx | 20 | 6.497 | 4 | 1.319 | 0.00 | 1.768 | 20/0 | 0 | 74 | DerbyDockCrane / DerbyDockCrane, 20, 6.497, [-6.334, -4.65, -7.775] |
| Party/RedLightSiteScaffold.fbx | 85 | 4.944 | 57 | 4.874 | 0.00 | 0.109 | 85/0 | 0 | 371 | RedLightSiteScaffold / RedLightSiteScaffold, 85, 4.944, [9.64, -0.165, -9.7] |
| Party/RedLightSiteCrane.fbx | 985 | 4.927 | 0 | 0.000 | 0.60 | 0.235 | 985/0 | 0 | 28 | RedLightSiteCrane / RedLightSiteCrane, 985, 4.927, [-3.781, -5.055, -27.97] |
| Party/DerbyFarmBarn.fbx | 142 | 3.049 | 8 | 0.290 | 0.00 | 0.055 | 142/0 | 0 | 233 | DerbyFarmBarn / DerbyFarmBarn, 142, 3.049, [-9.493, -0.862, -5.5] |
| Party/DerbyFarmSilo.fbx | 257 | 0.662 | 80 | 0.113 | 0.00 | 0.046 | 257/0 | 0 | 7 | DerbyFarmSilo / DerbyFarmSilo, 257, 0.662, [2.932, -0.364, -4.95] |
| Party/DerbyDockStand.fbx | 100 | 0.562 | 4 | 0.101 | 0.00 | 0.000 | 100/0 | 0 | 136 | DerbyDockStand / DerbyDockStand, 100, 0.562, [-13.94, -4.54, -2.95] |
| Party/RedLightCityWall.fbx | 43 | 0.522 | 25 | 0.415 | 0.85 | 0.428 | 43/0 | 0 | 41 | RedLightCityWall / RedLightCityWall, 43, 0.522, [-0.48, 1.667, -1.2] |
| Party/RedLightSiteWall.fbx | 390 | 0.518 | 0 | 0.000 | 0.00 | 0.040 | 390/0 | 0 | 67 | RedLightSiteWall / RedLightSiteWall, 390, 0.518, [0.012, -5.0, -0.293] |
| Party/DerbyDockLight.fbx | 149 | 0.395 | 0 | 0.000 | 0.00 | 0.055 | 149/0 | 0 | 26 | DerbyDockLight / DerbyDockLight, 149, 0.395, [-0.9, 0.86, 7.973] |
| Party/DerbyFarmLight.fbx | 18 | 0.395 | 4 | 0.130 | 0.00 | 0.130 | 18/0 | 0 | 13 | DerbyFarmLight / DerbyFarmLight, 18, 0.395, [1.38, 0.06, -9.0] |
| Party/DerbyFarmTractor.fbx | 11 | 0.391 | 10 | 0.231 | 0.00 | 0.000 | 11/0 | 0 | 40 | DerbyFarmTractor / DerbyFarmTractor, 11, 0.391, [-1.44, -1.011, -0.763] |
| Party/RedLightSitePallet.fbx | 16 | 0.222 | 0 | 0.000 | 0.00 | 0.006 | 16/0 | 0 | 34 | RedLightSitePallet / RedLightSitePallet, 16, 0.222, [-1.413, -1.333, -0.54] |
| Party/DerbyDockWall.fbx | 4 | 0.198 | 4 | 0.198 | 2.00 | 0.000 | 4/0 | 0 | 0 | DerbyDockWall / DerbyDockWall, 4, 0.198, [-0.066, 1.227, 1.097] |
| Party/DerbyFarmFence.fbx | 12 | 0.037 | 6 | 0.017 | 1.29 | 0.001 | 12/0 | 0 | 68 | DerbyFarmFence / DerbyFarmFence, 12, 0.037, [0.001, -2.48, -0.57] |
| Party/DerbyFarmStand.fbx | 10 | 0.004 | 10 | 0.004 | 0.00 | 0.000 | 10/0 | 0 | 53 | DerbyFarmStand / DerbyFarmStand, 10, 0.004, [13.6, -3.661, -3.767] |
| Party/DerbyDockFlag.fbx | 8 | 0.002 | 8 | 0.002 | 0.00 | 0.001 | 8/0 | 0 | 13 | DerbyDockFlag / DerbyDockFlag, 8, 0.002, [0.064, -0.046, 2.18] |
| Party/RedLightCityLamp.fbx | 6 | 0.001 | 0 | 0.000 | 0.00 | 0.000 | 6/0 | 0 | 4 | RedLightCityLamp / RedLightCityLamp, 6, 0.001, [0.04, 0.941, 3.487] |

## ArtSource/Party/_build/build_king_spleef_arenas.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Party/SpleefIceberg.fbx | 15 | 434.096 | 11 | 182.067 | 0.00 | 434.096 | 15/0 | 0 | 7 | SpleefIceberg / SpleefIceberg, 15, 434.096, [0.776, 3.78, -4.5] |
| Party/SpleefLavaRocks.fbx | 24 | 301.004 | 16 | 200.207 | 0.00 | 301.004 | 24/0 | 0 | 0 | SpleefLavaRocks / SpleefLavaRocks, 24, 301.004, [3.928, 4.375, -3.0] |
| Party/KingDesertFloor.fbx | 11 | 108.389 | 7 | 101.340 | 1.99 | 0.000 | 11/0 | 0 | 0 | KingDesertFloor / KingDesertFloor, 11, 108.389, [-1.437, -38.633, 0.483] |
| Party/KingDesertTower.fbx | 19 | 32.251 | 5 | 31.947 | 0.00 | 32.099 | 19/0 | 0 | 78 | KingDesertTower / KingDesertTower, 19, 32.251, [0.881, 0.881, -6.0] |
| Party/KingDesertWall.fbx | 14 | 5.856 | 6 | 0.998 | 0.00 | 0.000 | 14/0 | 0 | 26 | KingDesertWall / KingDesertWall, 14, 5.856, [0.171, 5.0, 0.6] |
| Party/KingDesertHouse.fbx | 48 | 3.406 | 32 | 1.237 | 0.00 | 1.809 | 48/0 | 0 | 34 | KingDesertHouse / KingDesertHouse, 48, 3.406, [1.663, 2.11, -3.0] |
| Party/SpleefIceCell.fbx | 2 | 1.483 | 0 | 0.000 | 0.77 | 0.000 | 2/0 | 0 | 0 | SpleefIceCell / SpleefIceCell, 2, 1.483, [-0.347, 1.27, 0.473] |
| Party/SpleefLavaCell.fbx | 3 | 0.540 | 0 | 0.000 | 0.75 | 0.000 | 3/0 | 0 | 4 | SpleefLavaCell / SpleefLavaCell, 3, 0.540, [1.014, 1.361, 0.463] |
| Party/KingDesertWell.fbx | 6 | 0.258 | 6 | 0.258 | 0.00 | 0.258 | 6/0 | 0 | 21 | KingDesertWell / KingDesertWell, 6, 0.258, [-0.956, 1.209, -1.5] |
| Party/KingDesertStall.fbx | 11 | 0.133 | 4 | 0.018 | 0.00 | 0.111 | 11/0 | 0 | 37 | KingDesertStall / KingDesertStall, 11, 0.133, [0.498, 1.072, -2.0] |
| Party/KingIceIgloo.fbx | 1 | 0.055 | 1 | 0.055 | 0.00 | 0.055 | 1/0 | 0 | 0 | KingIceIgloo / KingIceIgloo, 1, 0.055, [-0.3, -2.554, -1.75] |
| Party/KingIceGate.fbx | 2 | 0.026 | 0 | 0.000 | 0.00 | 0.000 | 2/0 | 0 | 36 | KingIceGate / KingIceGate, 2, 0.026, [1.243, -0.576, -0.189] |
| Party/KingIceWall.fbx | 3 | 0.011 | 0 | 0.000 | 0.00 | 0.000 | 3/0 | 0 | 5 | KingIceWall / KingIceWall, 3, 0.011, [-0.648, 0.562, 1.995] |

## ArtSource/Party/_build/build_bomb_arenas.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Party/ScrapFloor.fbx | 3 | 130.582 | 3 | 130.582 | 0.00 | 0.000 | 3/0 | 0 | 0 | ScrapFloor / ScrapFloor, 3, 130.582, [-43.044, 45.719, 0.495] |
| Party/QuarryFloor.fbx | 9 | 121.162 | 7 | 90.164 | 0.82 | 0.000 | 9/0 | 0 | 90 | QuarryFloor / QuarryFloor, 9, 121.162, [-31.728, 29.319, 0.317] |
| Party/ScrapCrusher.fbx | 46 | 14.191 | 46 | 14.191 | 0.00 | 0.486 | 46/0 | 0 | 19 | ScrapCrusher / ScrapCrusher, 46, 14.191, [1.339, 0.8, -1.848] |
| Party/ScrapTyrePile.fbx | 348 | 11.381 | 0 | 0.000 | 0.00 | 3.101 | 348/0 | 0 | 0 | ScrapTyrePile / ScrapTyrePile, 348, 11.381, [3.313, 1.19, -1.6] |
| Party/QuarryCliff.fbx | 14 | 9.005 | 14 | 9.005 | 0.00 | 8.490 | 14/0 | 0 | 137 | QuarryCliff / QuarryCliff, 14, 9.005, [0.121, 2.0, 3.371] |
| Party/QuarryTruck.fbx | 13 | 4.804 | 4 | 0.348 | 0.00 | 4.804 | 13/0 | 0 | 2 | QuarryTruck / QuarryTruck, 13, 4.804, [-1.075, -0.607, 1.341] |
| Party/QuarryExcavator.fbx | 5 | 4.440 | 3 | 2.127 | 0.00 | 2.538 | 5/0 | 0 | 9 | QuarryExcavator / QuarryExcavator, 5, 4.440, [0.714, -2.368, -1.274] |
| Party/QuarryCrusher.fbx | 857 | 4.112 | 4 | 2.699 | 0.00 | 0.309 | 857/0 | 0 | 47 | QuarryCrusher / QuarryCrusher, 857, 4.112, [-3.289, -3.703, -4.539] |
| Party/QuarryGravelPile.fbx | 15 | 1.282 | 14 | 1.264 | 0.00 | 1.282 | 15/0 | 0 | 0 | QuarryGravelPile / QuarryGravelPile, 15, 1.282, [3.21, -3.615, -2.5] |
| Party/ScrapHulk.fbx | 8 | 1.211 | 8 | 1.211 | 0.00 | 0.135 | 8/0 | 0 | 9 | ScrapHulk / ScrapHulk, 8, 1.211, [0.307, 0.72, -0.576] |
| Party/QuarryRamp.fbx | 12 | 0.793 | 12 | 0.793 | 0.00 | 0.000 | 12/0 | 0 | 0 | QuarryRamp / QuarryRamp, 12, 0.793, [1.171, -1.667, 0.25] |
| Party/QuarryTrestle.fbx | 408 | 0.627 | 8 | 0.073 | 0.00 | 0.016 | 408/0 | 0 | 8 | QuarryTrestle / QuarryTrestle, 408, 0.627, [-1.034, -0.236, 2.994] |
| Party/ScrapFence.fbx | 37 | 0.594 | 37 | 0.594 | 0.00 | 0.323 | 37/0 | 0 | 80 | ScrapFence / ScrapFence, 37, 0.594, [0.25, 1.66, -1.6] |
| Party/ScrapCubeGreen.fbx | 1 | 0.315 | 0 | 0.000 | 0.49 | 0.000 | 1/0 | 0 | 16 | ScrapCubeGreen / ScrapCubeGreen, 1, 0.315, [0.717, -0.914, 0.669] |
| Party/ScrapCubeWhite.fbx | 3 | 0.225 | 2 | 0.023 | 1.04 | 0.000 | 3/0 | 0 | 14 | ScrapCubeWhite / ScrapCubeWhite, 3, 0.225, [1.061, -1.055, -0.537] |
| Party/ScrapCubeRed.fbx | 1 | 0.133 | 1 | 0.133 | 1.13 | 0.000 | 1/0 | 0 | 15 | ScrapCubeRed / ScrapCubeRed, 1, 0.133, [-0.496, 1.026, 0.681] |
| Party/ScrapCubeYellow.fbx | 4 | 0.059 | 2 | 0.057 | 0.00 | 0.000 | 4/0 | 0 | 12 | ScrapCubeYellow / ScrapCubeYellow, 4, 0.059, [-1.061, -1.007, -0.312] |
| Party/ScrapCubeBlue.fbx | 3 | 0.050 | 1 | 0.001 | 0.70 | 0.000 | 3/0 | 0 | 13 | ScrapCubeBlue / ScrapCubeBlue, 3, 0.050, [1.061, 0.708, -0.042] |
| Party/QuarryTNT.fbx | 8 | 0.017 | 8 | 0.017 | 0.00 | 0.009 | 8/0 | 0 | 0 | QuarryTNT / QuarryTNT, 8, 0.017, [0.185, -0.185, 0.5] |
| Party/QuarryConveyor.fbx | 2 | 0.000 | 2 | 0.000 | 0.00 | 0.000 | 2/0 | 0 | 19 | QuarryConveyor / QuarryConveyor, 2, 0.000, [-0.281, 0.352, 0.34] |

## ArtSource/Lobby/_build/build_lobby.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Lobby/Lobby.fbx | 144 | 84.448 | 3 | 27.693 | 0.01 | 28.293 | 143/1 | 640 | 220 | DECO_sign_letters / DECO_sign_letters, 45, 48.960, [-24.4, 22.333, 12.9] |

## ArtSource/Party/_build/build_maze_number_themes.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Party/MazeCornFloor.fbx | 736 | 52.657 | 309 | 10.672 | 2.00 | 0.000 | 736/0 | 0 | 0 | MazeCornFloor / MazeCornFloor, 736, 52.657, [42.456, -72.859, 0.474] |
| Party/MazeTempleBlock.fbx | 128 | 4.816 | 128 | 4.816 | 2.00 | 0.000 | 128/0 | 0 | 5 | MazeTempleBlock / MazeTempleBlock, 128, 4.816, [3.13, 0.417, 0.483] |
| Party/NumberPondRock.fbx | 84 | 0.571 | 24 | 0.124 | 0.00 | 0.571 | 84/0 | 0 | 9 | NumberPondRock / NumberPondRock, 84, 0.571, [-0.391, 0.929, -1.0] |
| Party/NumberRaftCell.fbx | 16 | 0.230 | 16 | 0.230 | 0.40 | 0.000 | 16/0 | 0 | 8 | NumberRaftCell / NumberRaftCell, 16, 0.230, [0.82, -2.262, 0.5] |
| Party/MazeTempleFloor.fbx | 270 | 0.074 | 136 | 0.038 | 0.00 | 0.000 | 270/0 | 0 | 0 | MazeTempleFloor / MazeTempleFloor, 270, 0.074, [-65.492, -114.921, 0.489] |
| Party/MazeCornBlock.fbx | 2 | 0.059 | 2 | 0.059 | 0.35 | 0.000 | 2/0 | 0 | 0 | MazeCornBlock / MazeCornBlock, 2, 0.059, [-1.665, -3.479, -2.333] |
| Party/NumberDiscoBall.fbx | 1 | 0.014 | 1 | 0.014 | 0.00 | 0.000 | 1/0 | 0 | 0 | NumberDiscoBall / NumberDiscoBall, 1, 0.014, [0.048, 0.0, 2.0] |
| Party/NumberPondLily.fbx | 40 | 0.008 | 0 | 0.000 | 0.00 | 0.000 | 40/0 | 0 | 15 | NumberPondLily / NumberPondLily, 40, 0.008, [-0.749, 0.68, -0.243] |
| Party/MazeTempleStatue.fbx | 2 | 0.005 | 2 | 0.005 | 0.00 | 0.000 | 2/0 | 0 | 1 | MazeTempleStatue / MazeTempleStatue, 2, 0.005, [0.687, -0.905, -1.712] |

## ArtSource/Tracks/_build/build_mountain.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Tracks/MountainPass.fbx | 10 | 58.353 | 3 | 1.852 | 1.90 | 55.163 | 5/5 | 3206 | 0 | DECO_clouds / DECO_clouds, 5, 55.163, [-281.685, -34.231, 138.892] |

## ArtSource/Party/_build/build_traffic.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Party/TrafficTowerA.fbx | 61 | 21.172 | 60 | 20.902 | 0.00 | 21.172 | 61/0 | 0 | 292 | TrafficTowerA / TrafficTowerA, 61, 21.172, [3.1, 10.693, -21.0] |
| Party/TrafficOffice.fbx | 46 | 10.842 | 45 | 10.762 | 0.00 | 10.402 | 46/0 | 0 | 92 | TrafficOffice / TrafficOffice, 46, 10.842, [3.267, 8.827, -10.0] |
| Party/TrafficTowerB.fbx | 16 | 6.480 | 16 | 6.480 | 0.00 | 6.480 | 16/0 | 0 | 95 | TrafficTowerB / TrafficTowerB, 16, 6.480, [2.8, 10.56, -15.0] |
| Party/TrafficPoliceStation.fbx | 26 | 6.292 | 26 | 6.292 | 0.00 | 6.292 | 26/0 | 0 | 89 | TrafficPoliceStation / TrafficPoliceStation, 26, 6.292, [6.9, 4.793, -6.0] |
| Party/TrafficApartment.fbx | 13 | 1.488 | 13 | 1.488 | 0.00 | 1.488 | 13/0 | 0 | 109 | TrafficApartment / TrafficApartment, 13, 1.488, [1.267, 10.16, -8.0] |
| Party/TrafficShop.fbx | 9 | 0.339 | 3 | 0.264 | 0.00 | 0.264 | 9/0 | 0 | 97 | TrafficShop / TrafficShop, 9, 0.339, [1.467, -4.867, -3.5] |

## ArtSource/Tracks/_build/build_grandprix.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Tracks/GrandPrix.fbx | 9 | 46.257 | 6 | 6.403 | 1.08 | 31.258 | 9/0 | 6668 | 295 | DECO_pit_building / DECO_pit_building, 2, 29.778, [-168.995, 316.773, 9.0] |

## ArtSource/Tracks/_build/build_coastal.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Tracks/CoastalRoad.fbx | 27 | 42.976 | 16 | 40.520 | 1.46 | 13.550 | 27/0 | 2581 | 296 | SOLID_town_R / SOLID_town_R, 13, 29.240, [171.227, 34.087, 30.763] |

## ArtSource/Party/_build/build_four_modes.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Party/MineStartArch.fbx | 2 | 32.000 | 2 | 32.000 | 0.00 | 0.000 | 2/0 | 0 | 0 | MineStartArch / MineStartArch, 2, 32.000, [2.733, -0.75, -0.2] |
| Party/DerbyStand.fbx | 16 | 3.840 | 0 | 0.000 | 0.00 | 0.000 | 16/0 | 0 | 67 | DerbyStand / DerbyStand, 16, 3.840, [-13.4, -4.6, 1.067] |
| Party/KingWall.fbx | 4 | 1.560 | 4 | 1.560 | 0.00 | 0.000 | 4/0 | 0 | 0 | KingWall / KingWall, 4, 1.560, [0.217, 5.0, 1.0] |
| Party/KingGate.fbx | 1 | 0.315 | 1 | 0.315 | 0.00 | 0.000 | 1/0 | 0 | 1 | KingGate / KingGate, 1, 0.315, [-0.367, 1.0, 0.483] |
| Party/MineCrater.fbx | 5 | 0.200 | 5 | 0.200 | 0.00 | 0.200 | 5/0 | 0 | 0 | MineCrater / MineCrater, 5, 0.200, [1.229, 0.514, -0.2] |
| Party/KingTower.fbx | 1 | 0.104 | 0 | 0.000 | 0.00 | 0.000 | 1/0 | 0 | 1 | KingTower / KingTower, 1, 0.104, [2.123, 2.385, 6.0] |
| Party/DerbyLight.fbx | 40 | 0.064 | 0 | 0.000 | 0.00 | 0.032 | 40/0 | 0 | 0 | DerbyLight / DerbyLight, 40, 0.064, [-0.427, -1.293, -5.943] |
| Party/MineTracks.fbx | 8 | 0.048 | 4 | 0.035 | 0.00 | 0.024 | 8/0 | 0 | 1 | MineTracks / MineTracks, 8, 0.048, [-1.113, 1.192, 0.01] |
| Party/ParkBooth.fbx | 1 | 0.030 | 1 | 0.030 | 0.00 | 0.030 | 1/0 | 0 | 6 | ParkBooth / ParkBooth, 1, 0.030, [0.5, 0.5, -1.5] |
| Party/MineWire.fbx | 28 | 0.014 | 0 | 0.000 | 0.00 | 0.000 | 28/0 | 0 | 0 | MineWire / MineWire, 28, 0.014, [0.139, -4.709, 0.581] |
| Party/MineSign.fbx | 2 | 0.005 | 0 | 0.000 | 0.00 | 0.000 | 2/0 | 0 | 1 | MineSign / MineSign, 2, 0.005, [-0.102, 0.022, 0.343] |
| Party/MineFinishArch.fbx | 2 | 0.001 | 2 | 0.001 | 0.00 | 0.000 | 2/0 | 0 | 2 | MineFinishArch / MineFinishArch, 2, 0.001, [-21.492, 0.008, 0.75] |

## ArtSource/City/City.blend (hand/gen scene; exported by ArtSource/ZFix/_build/export_city.py)

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| City/City.fbx | 103 | 23.829 | 60 | 22.644 | 1.98 | 19.473 | 77/26 | 33803 | 7578 | DECO_skyline / DECO_skyline, 2, 18.736, [407.489, -313.004, -2.0] |

## ArtSource/Party/_build/build_bomb_factory.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Party/BombPedestal.fbx | 4 | 6.048 | 4 | 6.048 | 0.00 | 0.000 | 4/0 | 0 | 5 | BombPedestal / BombPedestal, 4, 6.048, [3.0, 0.5, -0.21] |
| Party/BombPallet.fbx | 5 | 1.989 | 5 | 1.989 | 0.00 | 1.979 | 5/0 | 0 | 73 | BombPallet / BombPallet, 5, 1.989, [0.697, 0.34, 0.02] |
| Party/BombCrane.fbx | 414 | 1.040 | 2 | 0.180 | 0.00 | 0.119 | 414/0 | 0 | 28 | BombCrane / BombCrane, 414, 1.040, [-7.633, 0.367, 10.0] |
| Party/BombShedWall.fbx | 80 | 0.320 | 80 | 0.320 | 0.00 | 0.160 | 80/0 | 0 | 82 | BombShedWall / BombShedWall, 80, 0.320, [0.067, 1.667, -2.5] |
| Party/BombLightMast.fbx | 464 | 0.314 | 8 | 0.008 | 0.00 | 0.008 | 464/0 | 0 | 88 | BombLightMast / BombLightMast, 464, 0.314, [0.213, -0.16, 2.627] |
| Party/BombContainerBlue.fbx | 164 | 0.242 | 78 | 0.117 | 0.00 | 0.117 | 164/0 | 0 | 282 | BombContainerBlue / BombContainerBlue, 164, 0.242, [0.383, 1.98, -1.12] |
| Party/BombContainerGreen.fbx | 164 | 0.242 | 78 | 0.117 | 0.00 | 0.117 | 164/0 | 0 | 282 | BombContainerGreen / BombContainerGreen, 164, 0.242, [0.383, 1.98, -1.12] |
| Party/BombContainerGrey.fbx | 164 | 0.242 | 78 | 0.117 | 0.00 | 0.117 | 164/0 | 0 | 282 | BombContainerGrey / BombContainerGrey, 164, 0.242, [0.383, 1.98, -1.12] |
| Party/BombContainerOrange.fbx | 164 | 0.242 | 78 | 0.117 | 0.00 | 0.117 | 164/0 | 0 | 282 | BombContainerOrange / BombContainerOrange, 164, 0.242, [0.383, 1.98, -1.12] |
| Party/BombContainerRed.fbx | 164 | 0.242 | 78 | 0.117 | 0.00 | 0.117 | 164/0 | 0 | 282 | BombContainerRed / BombContainerRed, 164, 0.242, [0.383, 1.98, -1.12] |
| Party/BombContainerYellow.fbx | 164 | 0.242 | 78 | 0.117 | 0.00 | 0.117 | 164/0 | 0 | 282 | BombContainerYellow / BombContainerYellow, 164, 0.242, [0.383, 1.98, -1.12] |
| Party/BombShedPillar.fbx | 12 | 0.126 | 4 | 0.007 | 0.00 | 0.012 | 12/0 | 0 | 22 | BombShedPillar / BombShedPillar, 12, 0.126, [0.01, 0.08, -3.44] |
| Party/BombRack.fbx | 60 | 0.098 | 0 | 0.000 | 0.00 | 0.000 | 60/0 | 0 | 77 | BombRack / BombRack, 60, 0.098, [-0.244, -5.925, -1.276] |
| Party/BombConveyor.fbx | 4 | 0.061 | 4 | 0.061 | 0.00 | 0.000 | 4/0 | 0 | 22 | BombConveyor / BombConveyor, 4, 0.061, [-0.76, 1.287, 0.207] |
| Party/BombTanker.fbx | 10 | 0.032 | 2 | 0.018 | 0.00 | 0.014 | 10/0 | 0 | 64 | BombTanker / BombTanker, 10, 0.032, [0.133, -0.33, 2.1] |
| Party/BombBoiler.fbx | 1 | 0.027 | 1 | 0.027 | 0.00 | 0.000 | 1/0 | 0 | 42 | BombBoiler / BombBoiler, 1, 0.027, [1.744, 0.077, 2.5] |
| Party/BombBarrelRed.fbx | 1 | 0.020 | 1 | 0.020 | 2.00 | 0.000 | 1/0 | 0 | 0 | BombBarrelRed / BombBarrelRed, 1, 0.020, [-0.033, -0.537, 0.005] |
| Party/BombBridgePillar.fbx | 8 | 0.002 | 0 | 0.000 | 0.00 | 0.000 | 8/0 | 0 | 2 | BombBridgePillar / BombBridgePillar, 8, 0.002, [0.34, 0.02, -1.768] |

## ArtSource/Party/_build/build_remaining_modes.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Party/RedLightHousing.fbx | 1 | 4.800 | 1 | 4.800 | 0.00 | 0.000 | 1/0 | 0 | 42 | RedLightHousing / RedLightHousing, 1, 4.800, [0.833, -1.0, -2.167] |
| Party/MineArchPost.fbx | 60 | 2.891 | 0 | 0.000 | 0.00 | 1.100 | 60/0 | 0 | 57 | MineArchPost / MineArchPost, 60, 2.891, [-0.707, 0.55, -4.0] |
| Party/DriftZonePost.fbx | 1 | 0.059 | 1 | 0.059 | 0.00 | 0.059 | 1/0 | 0 | 2 | DriftZonePost / DriftZonePost, 1, 0.059, [0.11, -0.064, -2.94] |
| Party/PaintPot.fbx | 32 | 0.041 | 0 | 0.000 | 0.00 | 0.000 | 32/0 | 0 | 31 | PaintPot / PaintPot, 32, 0.041, [-1.352, 1.368, 0.849] |
| Party/RedLightGantryPost.fbx | 4 | 0.024 | 4 | 0.024 | 0.00 | 0.024 | 4/0 | 0 | 10 | RedLightGantryPost / RedLightGantryPost, 4, 0.024, [0.133, 0.133, -5.9] |

## ArtSource/Party/_build/build_hideouts.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Party/HauntBus.fbx | 4 | 2.148 | 4 | 2.148 | 0.00 | 0.000 | 4/0 | 0 | 5 | HauntBus / HauntBus, 4, 2.148, [-1.3, -3.315, -1.385] |
| Party/HauntRuinCorner.fbx | 1 | 1.080 | 1 | 1.080 | 0.00 | 0.000 | 1/0 | 0 | 13 | HauntRuinCorner / HauntRuinCorner, 1, 1.080, [0.25, -1.2, -0.5] |
| Party/HauntWreckPile.fbx | 4 | 0.946 | 4 | 0.946 | 0.00 | 0.000 | 4/0 | 0 | 2 | HauntWreckPile / HauntWreckPile, 4, 0.946, [1.165, 0.798, -1.2] |
| Party/HauntBarnWall.fbx | 12 | 0.704 | 12 | 0.704 | 0.00 | 0.000 | 12/0 | 0 | 0 | HauntBarnWall / HauntBarnWall, 12, 0.704, [0.077, 5.0, -1.133] |
| Party/HauntTarp.fbx | 3 | 0.102 | 2 | 0.068 | 0.00 | 0.000 | 3/0 | 0 | 0 | HauntTarp / HauntTarp, 3, 0.102, [1.167, -4.5, 1.274] |
| Party/HauntBarnRoof.fbx | 76 | 0.074 | 10 | 0.024 | 1.64 | 0.000 | 76/0 | 0 | 10 | HauntBarnRoof / HauntBarnRoof, 76, 0.074, [4.167, -10.376, -0.244] |

## ArtSource/Party/_build/build_horror.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Party/HauntCrypt.fbx | 16 | 1.899 | 8 | 1.819 | 0.00 | 1.819 | 16/0 | 0 | 38 | HauntCrypt / HauntCrypt, 16, 1.899, [4.509, -2.471, -2.1] |
| Party/HauntShedWall.fbx | 13 | 1.435 | 8 | 0.868 | 0.00 | 0.000 | 13/0 | 0 | 1 | HauntShedWall / HauntShedWall, 13, 1.435, [0.034, -4.0, -1.647] |
| Party/HauntAltar.fbx | 31 | 0.705 | 7 | 0.347 | 0.00 | 0.705 | 31/0 | 0 | 23 | HauntAltar / HauntAltar, 31, 0.705, [0.8, -0.35, 0.35] |
| Party/HauntCrate.fbx | 62 | 0.503 | 53 | 0.401 | 0.00 | 0.091 | 62/0 | 0 | 14 | HauntCrate / HauntCrate, 62, 0.503, [-0.16, -0.45, -0.388] |
| Party/HauntChapelWall.fbx | 12 | 0.072 | 12 | 0.072 | 0.00 | 0.000 | 12/0 | 0 | 2 | HauntChapelWall / HauntChapelWall, 12, 0.072, [0.133, 5.0, 1.667] |
| Party/HauntChapelRoof.fbx | 61 | 0.057 | 1 | 0.019 | 0.00 | 0.000 | 61/0 | 0 | 3 | HauntChapelRoof / HauntChapelRoof, 61, 0.057, [11.977, 14.567, -1.391] |
| Party/HauntWall.fbx | 8 | 0.026 | 4 | 0.026 | 0.00 | 0.000 | 8/0 | 0 | 1 | HauntWall / HauntWall, 8, 0.026, [-0.15, 5.0, -0.633] |
| Party/HauntLamp.fbx | 4 | 0.002 | 4 | 0.002 | 0.00 | 0.002 | 4/0 | 0 | 4 | HauntLamp / HauntLamp, 4, 0.002, [0.348, -0.177, 2.02] |

## ArtSource/RealCars/gen_mitsubishi_l300.py + ArtSource/RealCars/export_realcar.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| RealCars/mitsubishi-l300/mitsubishi-l300.fbx | 106 | 4.653 | 106 | 4.653 | 2.00 | 0.930 | 92/14 | 0 | 12 | body_details / body_details, 36, 4.274, [0.46, -0.815, -2.17] |

## ArtSource/Arenas/_build/build_football_themes.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Arenas/FootballField_Street.fbx | 116 | 3.519 | 0 | 0.000 | 0.00 | 0.460 | 116/0 | 4 | 30 | DECO_building / DECO_building, 12, 2.480, [17.0, 37.733, 1.1] |
| Arenas/FootballField_Beach.fbx | 28 | 0.520 | 28 | 0.520 | 0.00 | 0.000 | 28/0 | 4 | 50 | DECO_stands / DECO_stands, 28, 0.520, [8.667, 27.533, 0.9] |

## unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script)

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Drift/Models/PortCrane.fbx | 116 | 2.373 | 116 | 2.373 | 0.00 | 1.110 | 0/116 | 0 | 8 | Side X bracing.018 / Side X bracing.019, 2, 0.078, [-11.4, 2.525, 19.806] |
| Drift/Models/ServiceTent.fbx | 32 | 0.339 | 24 | 0.334 | 0.00 | 0.005 | 0/32 | 0 | 14 | Equipment case.002 / Equipment case.003, 12, 0.309, [1.29, 0.66, 0.383] |
| Drift/Models/Container.fbx | 100 | 0.119 | 100 | 0.119 | 1.00 | 0.008 | 0/100 | 0 | 4 | Corner post.006 / Long edge beam.005, 1, 0.008, [2.969, -1.13, 1.724] |
| Drift/Models/TireRack.fbx | 148 | 0.110 | 148 | 0.110 | 0.00 | 0.041 | 0/148 | 0 | 4 | Shelf rail.008 / Side rail.010, 12, 0.008, [-1.03, -0.342, 1.01] |
| Drift/Models/Pallet.fbx | 6 | 0.081 | 6 | 0.081 | 0.00 | 0.081 | 0/6 | 0 | 9 | Bottom rail.003 / Pallet spacer block.011, 1, 0.013, [0.199, 0.359, -0.0] |
| Drift/Models/TireBarrier.fbx | 2 | 0.058 | 2 | 0.058 | 0.00 | 0.058 | 0/2 | 0 | 0 | End tie upright.002 / Ground foot left.001, 1, 0.029, [-1.24, 0.124, -0.0] |
| Drift/Models/EventDisplay.fbx | 50 | 0.045 | 50 | 0.045 | 1.00 | 0.000 | 0/50 | 0 | 17 | Truss cross brace.056 / Truss cross brace.057, 2, 0.002, [-3.153, -0.298, 4.713] |
| Drift/Models/FestivalArch.fbx | 80 | 0.044 | 40 | 0.022 | 0.00 | 0.000 | 0/80 | 0 | 6 | Cross brace.029 / Diagonal brace.024, 2, 0.001, [-6.011, -0.442, 6.044] |
| Drift/Models/Grandstand.fbx | 20 | 0.044 | 20 | 0.044 | 0.00 | 0.000 | 0/20 | 0 | 53 | Rear rail post.008 / Rear safety rail.002, 2, 0.004, [1.392, 1.844, 2.359] |
| Drift/Models/Floodlight.fbx | 8 | 0.037 | 8 | 0.037 | 0.00 | 0.000 | 0/8 | 0 | 5 | Lamp mounting bracket 1.001 / Lighting crossbar.001, 2, 0.009, [-1.009, -0.06, 6.904] |
| Drift/Models/Guardrail.fbx | 3 | 0.031 | 3 | 0.031 | 0.00 | 0.031 | 0/3 | 0 | 0 | Guardrail post.011 / Post anchor.003, 1, 0.010, [-1.304, 0.061, -0.0] |
| Drift/Models/SponsorBarrier.fbx | 8 | 0.009 | 8 | 0.009 | 0.00 | 0.000 | 0/8 | 0 | 295 | Barrier post.002 / Frame horizontal rail.002, 2, 0.002, [-1.022, -0.035, 0.816] |
| Drift/Models/ChevronBoard.fbx | 2 | 0.007 | 2 | 0.007 | 0.00 | 0.007 | 0/2 | 0 | 0 | Galvanised post.003 / Steel foot.005, 1, 0.003, [1.07, 0.077, -0.0] |
| Drift/Models/SpareWheel.fbx | 5 | 0.005 | 5 | 0.005 | 0.50 | 0.000 | 0/5 | 0 | 48 | Alloy spoke 1.001 / Wheel central hub.001, 1, 0.001, [0.159, -0.095, 0.459] |
| Drift/Models/TrackCurb.fbx | 4 | 0.004 | 4 | 0.004 | 1.00 | 0.004 | 0/4 | 0 | 0 | Curb segment 07.001 / Recessed fixing.006, 1, 0.001, [0.946, -0.137, 0.064] |
| Drift/Models/MooringRope.fbx | 2 | 0.001 | 2 | 0.001 | 0.00 | 0.000 | 0/2 | 0 | 1 | Loose rope end.001 / Six turn coiled mooring rope.001, 2, 0.001, [0.345, 0.001, 0.086] |

## ArtSource/Party/_build/build_party.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Party/DynoScreen.fbx | 26 | 1.072 | 0 | 0.000 | 0.00 | 0.496 | 26/0 | 0 | 0 | DynoScreen / DynoScreen, 26, 1.072, [-24.567, 0.047, -2.0] |
| Party/DynoTruss.fbx | 20 | 0.327 | 20 | 0.327 | 0.00 | 0.000 | 20/0 | 0 | 8 | DynoTruss / DynoTruss, 20, 0.327, [-2.18, -0.44, -0.47] |
| Party/DynoCabinet.fbx | 16 | 0.078 | 16 | 0.078 | 0.00 | 0.000 | 16/0 | 0 | 0 | DynoCabinet / DynoCabinet, 16, 0.078, [-0.65, -2.28, -0.743] |

## ArtSource/RealCars/gen_dodge_charger_1969.py + ArtSource/RealCars/export_realcar.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| RealCars/dodge-charger-1969/dodge-charger-1969.fbx | 226 | 1.170 | 174 | 0.923 | 1.50 | 0.187 | 226/0 | 0 | 20 | body_details / body_details, 37, 0.486, [-0.353, -0.47, -2.561] |

## ArtSource/RealCars/gen_lancia_delta_integrale.py + ArtSource/RealCars/export_realcar.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| RealCars/lancia-delta-integrale/lancia-delta-integrale.fbx | 280 | 0.657 | 271 | 0.616 | 2.00 | 0.169 | 280/0 | 0 | 2 | body_details / body_details, 40, 0.569, [0.5, -1.333, 1.453] |

## external (Kenney Car Kit, patched by ArtSource/CarFix/_build/carchain.py)

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| CarKit/Models/race-future.fbx | 44 | 0.315 | 24 | 0.301 | 0.00 | 0.000 | 44/0 | 0 | 28 | wheel-front-left / wheel-front-left, 11, 0.079, [0.96, -1.086, 0.23] |
| CarKit/Models/race.fbx | 42 | 0.095 | 0 | 0.000 | 0.00 | 0.000 | 42/0 | 0 | 7 | wheel-back-left / wheel-back-left, 10, 0.025, [0.929, 1.212, 0.404] |
| CarKit/Models/suv.fbx | 12 | 0.011 | 0 | 0.000 | 0.00 | 0.005 | 12/0 | 0 | 11 | body / body, 8, 0.009, [-0.197, 0.008, 1.64] |
| CarKit/Models/truck.fbx | 8 | 0.005 | 0 | 0.000 | 0.00 | 0.002 | 8/0 | 0 | 5 | body / body, 8, 0.005, [-0.301, 0.662, 0.93] |
| CarKit/Models/van.fbx | 8 | 0.001 | 0 | 0.000 | 1.00 | 0.000 | 8/0 | 0 | 22 | wheel-front-right / wheel-front-right, 3, 0.000, [-0.92, -1.225, 0.265] |

## ArtSource/RealCars/export_realcar.py (from .blend, car-from-images)

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| RealCars/sedan-sports/sedan-sports.fbx | 26 | 0.371 | 26 | 0.371 | 0.00 | 0.148 | 26/0 | 0 | 25 | body_details / body_details, 4, 0.191, [-0.118, -0.602, -2.12] |

## ArtSource/RealCars/gen_lada_niva.py + ArtSource/RealCars/export_realcar.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| RealCars/lada-niva/lada-niva.fbx | 157 | 0.358 | 99 | 0.250 | 1.20 | 0.000 | 157/0 | 0 | 20 | body_details / body_details, 88, 0.318, [-0.253, -0.665, -1.756] |

## ArtSource/Party/_build/build_creature.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| RealCars/creature/creature.fbx | 99 | 0.182 | 99 | 0.182 | 1.69 | 0.033 | 99/0 | 0 | 10 | body_flesh / body_flesh, 69, 0.121, [-0.003, -1.117, -1.904] |

## ArtSource/Weapons/_build/build_weapons.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Weapons/PickupBox.fbx | 48 | 0.173 | 0 | 0.000 | 0.00 | 0.029 | 48/0 | 0 | 0 | DECO_PickupBox / DECO_PickupBox, 48, 0.173, [-0.193, -0.6, -0.52] |

## ArtSource/Weapons/_build/build_icons_new.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| Weapons/Icon_FakeBox.fbx | 88 | 0.134 | 24 | 0.020 | 0.00 | 0.028 | 88/0 | 0 | 8 | DECO_Icon_FakeBox / DECO_Icon_FakeBox, 88, 0.134, [0.22, 0.073, -0.013] |
| Weapons/Icon_Jump.fbx | 9 | 0.015 | 0 | 0.000 | 0.00 | 0.000 | 9/0 | 0 | 0 | DECO_Icon_Jump / DECO_Icon_Jump, 9, 0.015, [0.057, -0.05, -0.268] |
| Weapons/Icon_Hook.fbx | 2 | 0.010 | 0 | 0.000 | 0.00 | 0.000 | 2/0 | 0 | 0 | DECO_Icon_Hook / DECO_Icon_Hook, 2, 0.010, [0.175, -0.06, -0.105] |

## ArtSource/RealCars/gen_lamborghini_countach.py + ArtSource/RealCars/export_realcar.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| RealCars/lamborghini-countach/lamborghini-countach.fbx | 116 | 0.082 | 116 | 0.082 | 2.00 | 0.031 | 116/0 | 0 | 16 | body_details / body_details, 39, 0.049, [0.3, -0.282, -2.067] |

## ArtSource/RealCars/gen_mercedes_w124.py + ArtSource/RealCars/export_realcar.py

| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |
|---|---|---|---|---|---|---|---|---|---|---|
| RealCars/mercedes-w124/mercedes-w124.fbx | 41 | 0.048 | 38 | 0.048 | 2.00 | 0.000 | 41/0 | 0 | 22 | body_details / body_details, 17, 0.016, [0.862, -0.647, -0.821] |

## Back-to-back only (no same-facing overlap)

| model | script | b2b pairs | area m2 |
|---|---|---|---|
| Arenas/FootballField.fbx | ArtSource/Arenas/_build/build_football.py | 20 | 821.092 |
| Party/SpleefLavaSpire.fbx | ArtSource/Party/_build/build_king_spleef_arenas.py | 8 | 212.717 |
| Party/HauntBigCrypt.fbx | ArtSource/Party/_build/build_hideouts.py | 64 | 149.334 |
| Drift/Models/CargoShip.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 1 | 87.734 |
| Party/BombWall.fbx | ArtSource/Party/_build/build_bomb_factory.py | 5 | 55.200 |
| Party/QuarryLedge.fbx | ArtSource/Party/_build/build_bomb_arenas.py | 51 | 50.052 |
| Party/MineWall.fbx | ArtSource/Party/_build/build_four_modes.py | 4 | 37.440 |
| Party/BombShedRoof.fbx | ArtSource/Party/_build/build_bomb_factory.py | 72 | 34.363 |
| Party/HauntSteeple.fbx | ArtSource/Party/_build/build_horror.py | 8 | 23.840 |
| Party/KingDesertGate.fbx | ArtSource/Party/_build/build_king_spleef_arenas.py | 30 | 21.152 |
| Party/HauntHayWall.fbx | ArtSource/Party/_build/build_hideouts.py | 1 | 18.253 |
| Party/ScrapHandler.fbx | ArtSource/Party/_build/build_bomb_arenas.py | 5 | 14.315 |
| Party/KingIceBlock.fbx | ArtSource/Party/_build/build_king_spleef_arenas.py | 5 | 14.069 |
| Party/StuntStartBanner.fbx | ArtSource/Party/_build/build_remaining_modes.py | 22 | 12.081 |
| Party/MazeTempleWall.fbx | ArtSource/Party/_build/build_maze_number_themes.py | 4 | 9.007 |
| Party/TrafficWall.fbx | ArtSource/Party/_build/build_traffic.py | 1 | 8.400 |
| Party/BombKicker.fbx | ArtSource/Party/_build/build_bomb_factory.py | 2 | 6.460 |
| Party/HauntCulvert.fbx | ArtSource/Party/_build/build_hideouts.py | 24 | 5.947 |
| Party/RedLightWatcherBody.fbx | ArtSource/Party/_build/build_remaining_modes.py | 31 | 5.165 |
| Party/BombLightHead.fbx | ArtSource/Party/_build/build_bomb_factory.py | 110 | 4.933 |
| Party/ScrapMagnet.fbx | ArtSource/Party/_build/build_bomb_arenas.py | 1 | 3.739 |
| Party/DerbyTires.fbx | ArtSource/Party/_build/build_four_modes.py | 50 | 2.691 |
| Party/KingIceTower.fbx | ArtSource/Party/_build/build_king_spleef_arenas.py | 32 | 1.936 |
| Party/KingThrone.fbx | ArtSource/Party/_build/build_four_modes.py | 8 | 1.771 |
| Party/NumberDiscoCell.fbx | ArtSource/Party/_build/build_maze_number_themes.py | 16 | 1.451 |
| Party/NumberDiscoSpeaker.fbx | ArtSource/Party/_build/build_maze_number_themes.py | 13 | 1.247 |
| Party/KingFloor.fbx | ArtSource/Party/_build/build_four_modes.py | 2 | 0.960 |
| Drift/Models/Generator.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 3 | 0.727 |
| Party/BombChimney.fbx | ArtSource/Party/_build/build_bomb_factory.py | 17 | 0.705 |
| Party/RedLightCityCones.fbx | ArtSource/Party/_build/build_derby_redlight_themes.py | 4 | 0.677 |
| Drift/Models/QuayWall.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 4 | 0.673 |
| Party/RedLightCityBarrier.fbx | ArtSource/Party/_build/build_derby_redlight_themes.py | 10 | 0.570 |
| Party/HauntGraveHole.fbx | ArtSource/Party/_build/build_hideouts.py | 9 | 0.460 |
| Party/ParkTargetSign.fbx | ArtSource/Party/_build/build_four_modes.py | 17 | 0.306 |
| Party/KingBannerBlue.fbx | ArtSource/Party/_build/build_four_modes.py | 7 | 0.293 |
| Party/KingBannerRed.fbx | ArtSource/Party/_build/build_four_modes.py | 7 | 0.293 |
| Party/RedLightCityTree.fbx | ArtSource/Party/_build/build_derby_redlight_themes.py | 5 | 0.281 |
| Party/KingIceSnowman.fbx | ArtSource/Party/_build/build_king_spleef_arenas.py | 1 | 0.278 |
| Drift/Models/ToolChest.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 2 | 0.273 |
| Weapons/Mount_Mine.fbx | ArtSource/Weapons/_build/build_mounts.py | 2 | 0.234 |
| Weapons/Mount_Homing.fbx | ArtSource/Weapons/_build/build_mounts.py | 12 | 0.224 |
| CarKit/Models/hatchback-sports.fbx | external (Kenney Car Kit, patched by ArtSource/CarFix/_build/carchain.py) | 27 | 0.218 |
| Weapons/Mount_Rocket.fbx | ArtSource/Weapons/_build/build_mounts.py | 12 | 0.215 |
| CarKit/Models/sedan-sports.fbx | external (Kenney Car Kit, patched by ArtSource/CarFix/_build/carchain.py) | 43 | 0.201 |
| Props/Crate.fbx | ArtSource/Props/_build/build_props.py | 24 | 0.185 |
| Drift/Models/TrafficCone.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 4 | 0.177 |
| Party/TrafficSignal.fbx | ArtSource/Party/_build/build_traffic.py | 6 | 0.168 |
| Party/StuntCheckpointPost.fbx | ArtSource/Party/_build/build_remaining_modes.py | 3 | 0.166 |
| Party/HauntWreck.fbx | ArtSource/Party/_build/build_horror.py | 2 | 0.164 |
| Party/StuntStartPost.fbx | ArtSource/Party/_build/build_remaining_modes.py | 1 | 0.163 |
| CarKit/Models/sedan.fbx | external (Kenney Car Kit, patched by ArtSource/CarFix/_build/carchain.py) | 22 | 0.151 |
| Party/StuntTakeoffBeacon.fbx | ArtSource/Party/_build/build_remaining_modes.py | 4 | 0.151 |
| Party/BombBridgeRail.fbx | ArtSource/Party/_build/build_bomb_factory.py | 10 | 0.144 |
| Drift/Models/ConcreteBarrier.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 12 | 0.137 |
| Party/DriftCone.fbx | ArtSource/Party/_build/build_remaining_modes.py | 12 | 0.120 |
| Drift/Models/DirectionSign.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 632 | 0.112 |
| Party/TrafficParkingSign.fbx | ArtSource/Party/_build/build_traffic.py | 12 | 0.098 |
| Party/TrafficBench.fbx | ArtSource/Party/_build/build_traffic.py | 16 | 0.097 |
| Drift/Models/HandheldFlag.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 1 | 0.088 |
| Party/HauntPew.fbx | ArtSource/Party/_build/build_horror.py | 4 | 0.085 |
| Weapons/Mount_Emp.fbx | ArtSource/Weapons/_build/build_mounts.py | 26 | 0.083 |
| Drift/Models/FlagBanner.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 450 | 0.075 |
| Drift/Models/CargoCrate.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 8 | 0.074 |
| Party/HauntScarecrow.fbx | ArtSource/Party/_build/build_horror.py | 1 | 0.050 |
| Party/StuntLandingBeacon.fbx | ArtSource/Party/_build/build_remaining_modes.py | 2 | 0.048 |
| Party/DerbyFlag.fbx | ArtSource/Party/_build/build_four_modes.py | 3 | 0.046 |
| Weapons/Icon_Teleport.fbx | ArtSource/Weapons/_build/build_icons_new.py | 2 | 0.036 |
| Drift/Models/FloorJack.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 6 | 0.029 |
| Party/TrafficRoofUnit.fbx | ArtSource/Party/_build/build_traffic.py | 2 | 0.020 |
| Party/ParkLamp.fbx | ArtSource/Party/_build/build_four_modes.py | 1 | 0.014 |
| Party/DerbyFarmFlag.fbx | ArtSource/Party/_build/build_derby_redlight_themes.py | 1 | 0.012 |
| Drift/Models/CrowdFence.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 2 | 0.007 |
| Weapons/Icon_Mirror.fbx | ArtSource/Weapons/_build/build_icons_new.py | 1 | 0.007 |
| Drift/Models/SpectatorCheering.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 1 | 0.004 |
| Drift/Models/SpectatorStanding.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 1 | 0.004 |
| RealCars/fiat-126p-mavi/fiat-126p-mavi.fbx | ArtSource/RealCars/export_realcar.py (from .blend, car-from-images) | 8 | 0.004 |
| Props/LootBag.fbx | ArtSource/Props/_build/build_props.py | 2 | 0.003 |
| Drift/Models/RaceChevron.fbx | unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script) | 2 | 0.000 |

## Clean (142)

Arenas/FootballBall.fbx, CarKit/Lamps/hatchback-sports-lamps.fbx, CarKit/Lamps/race-future-lamps.fbx, CarKit/Lamps/race-lamps.fbx, CarKit/Lamps/sedan-lamps.fbx, CarKit/Lamps/sedan-sports-lamps.fbx, CarKit/Lamps/suv-lamps.fbx, CarKit/Lamps/truck-lamps.fbx, CarKit/Lamps/van-lamps.fbx, Drift/Models/CableReel.fbx, Drift/Models/FlightCase.fbx, Drift/Models/MooringBollard.fbx, Drift/Models/MooringChain.fbx, Drift/Models/OilDrum.fbx, Drift/Models/QuayLadder.fbx, Drift/Models/SpectatorSeated.fbx, Party/BombBarrelYellow.fbx, Party/BombBridgeDeck.fbx, Party/BombCarried.fbx, Party/BombFloor.fbx, Party/BombGiant.fbx, Party/BombJersey.fbx, Party/BombPlaza.fbx, Party/BombRamp.fbx, Party/BombTyre.fbx, Party/CtfBase_Blue.fbx, Party/CtfBase_Red.fbx, Party/CtfBlock.fbx, Party/CtfFloor.fbx, Party/CtfForestFlankLong.fbx, Party/CtfForestMiddle.fbx, Party/CtfForestTree.fbx, Party/CtfMarsRock.fbx, Party/CtfRamp.fbx, Party/CtfWall.fbx, Party/DerbyBarrier.fbx, Party/DerbyFarmBale.fbx, Party/DerbyFloor.fbx, Party/DerbySmoke.fbx, Party/DriftFloor.fbx, Party/DriftTyreWall.fbx, Party/DynoBay.fbx, Party/DynoFanRotor.fbx, Party/DynoFanStand.fbx, Party/DynoFloor.fbx, Party/DynoPost.fbx, Party/DynoRamp.fbx, Party/DynoRoller.fbx, Party/DynoRoof.fbx, Party/DynoServiceBay.fbx, Party/DynoSideWall.fbx, Party/DynoWall.fbx, Party/Flag_Blue.fbx, Party/Flag_Red.fbx, Party/HauntBush.fbx, Party/HauntCross.fbx, Party/HauntFence.fbx, Party/HauntFloor.fbx, Party/HauntGrave.fbx, Party/HauntHay.fbx, Party/HauntRuinWall.fbx, Party/HauntShedRoof.fbx, Party/HauntTallGrass.fbx, Party/HauntTree.fbx, Party/HauntWell.fbx, Party/HazardBoulder.fbx, Party/KingCrown.fbx, Party/KingDesertPalm.fbx, Party/KingHedge.fbx, Party/KingIceCrystal.fbx, Party/KingIceFloor.fbx, Party/KingIcePine.fbx, Party/KingPillar.fbx, Party/KingStatue.fbx, Party/MazeBlock.fbx, Party/MazeCornWall.fbx, Party/MazeExit.fbx, Party/MazeFloor.fbx, Party/MazeTempleUrn.fbx, Party/MazeWall.fbx, Party/MineFloor.fbx, Party/NumberCell.fbx, Party/NumberPondFrog.fbx, Party/NumberPondReeds.fbx, Party/PaintRim.fbx, Party/ParkBarrier.fbx, Party/ParkFloor.fbx, Party/ParkPillar.fbx, Party/ParkWheelStop.fbx, Party/QuarryBenchTop.fbx, Party/QuarryRocks.fbx, Party/RedLightFloor.fbx, Party/RedLightGantry.fbx, Party/RedLightHayBale.fbx, Party/RedLightSitePipe.fbx, Party/RedLightStand.fbx, Party/RedLightWall.fbx, Party/RedLightWatcherHead.fbx, Party/SpleefCell.fbx, Party/SpleefLavaVolcano.fbx, Party/SpleefPenguins.fbx, Party/SpleefSnowPeak.fbx, Party/StuntFinishBanner.fbx, Party/StuntFinishPost.fbx, Party/StuntHub.fbx, Party/StuntSweeper.fbx, Party/TrafficFence.fbx, Party/TrafficFountain.fbx, Party/TrafficHedge.fbx, Party/TrafficStreetLamp.fbx, Party/TrafficTree.fbx, Party/TronEdgeWall.fbx, Props/RaceGateBanner.fbx, Props/RaceGatePillar.fbx, Props/TrafficCone.fbx, Props/Tree_A.fbx, Props/Tree_B.fbx, Weapons/HomingRocket.fbx, Weapons/Icon_BoostThief.fbx, Weapons/Icon_Emp.fbx, Weapons/Icon_Ghost.fbx, Weapons/Icon_Gun.fbx, Weapons/Icon_Homing.fbx, Weapons/Icon_Leader.fbx, Weapons/Icon_Mine.fbx, Weapons/Icon_Mystery.fbx, Weapons/Icon_Nitro.fbx, Weapons/Icon_Oil.fbx, Weapons/Icon_Rocket.fbx, Weapons/Icon_Shield.fbx, Weapons/Icon_Shockwave.fbx, Weapons/Icon_Smoke.fbx, Weapons/Mine.fbx, Weapons/Mount_Gun.fbx, Weapons/Mount_Nitro.fbx, Weapons/Mount_Oil.fbx, Weapons/Mount_Shield.fbx, Weapons/Mount_Shockwave.fbx, Weapons/OilSlick.fbx, Weapons/Rocket.fbx, Weapons/ShieldBubble.fbx, Weapons/ShockRing.fbx
