# The dyno run's halls

Four halls, one party map each (docs/PARTY_MAPS.md), from `ArtSource/Maps/_build/PartyDyno.py`:

| Choice | Party map | Place | Light |
| --- | --- | --- | --- |
| 0 | `dyno_garage` | Night tuning shop: epoxy floor, honeycomb lamps, roller doors open on a shopping street in the rain | Night |
| 1 | `dyno_brick` | Old brick workshop: saw-tooth skylights, arched steel windows, lathes, an oily concrete floor | Late sun |
| 2 | `dyno_tunnel` | Wind tunnel: one 4 m fan to a bay in the front wall, sound foam, a control room | Indoor |
| 3 | `dyno_desert` | Desert paddock: sails over the bays, a lattice for the screen, track, table mountains | Low sun |

Names: `map.dyno.0` .. `3` in both language files.

## How a hall is put together

A hall is as wide as its players are many (4.6 m a bay, 1 to 8), so the map holds what stands still as ordinary parts and **one of each thing that
repeats** as a hub (`HUB_<name>_`). `DynoHall.cs` copies them when it knows the count:

| Hub | What | Where |
| --- | --- | --- |
| `baya`, `bayb` | a bay with its roof, back and front wall | taking turns along x |
| `left`, `right` | the ends, drawn outwards from x = 0 | on the outer edges |
| `rig` | the dyno: deck, ramps, straps, brake, fan drum, hose, desk, board | one a bay |
| `cradle`, `drum` | bearings and the four drums | follow the car's axles; drums turn with the tread |
| `fan` | the blades | turn with the revs |
| `screen` | the big screen | before the local player's own bay |

The cars face +z. What never moves is joined by material, four bays to a mesh, so the models must stay readable (`DynoHallImport`). Views, lamps, the
places of screen, board and fan are in the table `Looks` in `DynoHall.cs`. The player's own bay has the one lamp that throws shadows.
The seat looks from behind and to the left of the car at the screen: nothing may stand in that line (`DynoArenaTests` checks it).

## Surfaces

Shaders `CarParty/Hall Floor`, `Hall Gloss`, `Hall Air` and `Hall Screen` with `HallShared.hlsl`. Their materials are the table `MATS` in the recipe, which
writes `Art/Arenas/Party/Dyno/*.mat`: change a number there, not in the inspector. Hall Floor puts tyre marks, oil and worn lanes where the bays are
(`_HallRow`, set by `DynoHall`), joints and patches in metres, and mirrors the room through `HallReflections`, a box reflection probe drawn once after the
bays are set up.

## Changing one

1. Blender: `blender -b --factory-startup --python ArtSource/Maps/_build/PartyMaps.py -- dyno_garage`
2. Unity: **Car Party > Maps > Party > Update** (stills do it by themselves).
3. Stills: `ArenaStills.Capture -arenas Dyno:0 -tag look [-bays 8]`; tests: `DynoArenaTests` (edit mode), `DynoSceneTests`, `DynoWorkshopIntegrationTests` (play mode).

## The workshop before

`Map_Dyno`, `DynoLayouts/Map_Dyno_01` .. `08`, `DynoHallView` and the tools under **Car Party > Maps > Workshop** are the hall of 2026 and no longer played;
the lobby still uses some of its models.
