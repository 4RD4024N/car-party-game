# Modular warm workshop / Dyno

`Assets/_Game/Scenes/Maps/Map_Dyno.unity` is the warm workshop from
`ArtSource/Workshop/WarmWorkshop_05.blend`, loaded additively by the existing network map flow.
The previous v4 Blender document is preserved; v5 contains the authored architecture additions. The previous map is preserved at
`ArtSource/Workshop/Backups/Map_Dyno_before_modular.unity`.

## Layout

The saved scene previews four players. Select `WarmWorkshop_Modular`, set **Preview Count**
on `DynoHallView`, then use its component context menu **Preview Player Count** to inspect 1–8.
Only visibility and positions change. All textured meshes retain unit scale.

- One 4.6m structure slice and one dyno station per player, centered on X.
- Four static station/structure variants preserve the source wear and prop differences;
  variants repeat for players 5–8. Meshes and materials are shared between instances.
- Rear columns follow the module boundaries. Only the two outer front columns remain visible.
- The 4m office and 4m storage ends move to the edges of the selected layout.
- Building width is `4.6 * playerCount + 8` metres: 21.8m at three players, 44.8m at eight.
- Office, storage, walls, floor colliders, conduits and lights move with their modules.
- The row and player-to-bay assignment freeze for Countdown, Playing and RoundEnd. A departure
  leaves its existing bay empty. The next round can select a smaller layout.

`DynoMode` binds the saved `DynoHallView` through `MapLinks`. It does not construct the building.
The physical telemetry screens display each player's name, live power and peak marker. A local
HUD cue keeps the QTE readable when the shared camera has to show eight stations.
Each axle's two drums rotate about their own pivots and follow the vehicle's wheelbase;
the cooling fan retains its own pivot. Scene reload/unload uses the existing Netcode scene flow.

## Materials and lighting

`Assets/_Game/Art/Workshop/WorkshopLit.shader` adapts the source to URP, using the original three
albedo PNGs. Concrete, enamel and clay use the same metre-based planar projection as Blender;
world projection keeps adjoining pieces continuous after relocation without stretching textures.
UVs and corner normals also survive export. Bevels and font geometry are evaluated offline.

Blender-only shader nodes do not transfer directly: albedo-derived roughness and surface relief
are approximated in the Unity shader. Feathered wear is retained with vertex opacity and baked
broad noise variation; this is not a pixel-identical bake of Blender's procedural noise.
Glazing uses transparent materials. The preview-only sky backing is excluded.

The editable modular source uses realtime lights and a realtime reflection probe. Production
layouts lock the architecture before baking, with per-layout lightmaps, shadowmasks and baked reflections. `WorkshopLighting` temporarily disables the outdoor
scene's directional lights and applies an indoor ambient/background setup during play; it restores
those settings on unload. The old fixed-hall lighting bake command rejects modular halls.
Baked lightmaps for one layout must not be reused after moving these modules; each player count has its own baked scene.

The full v5 roof and facade use ShadowsOnly renderers for the game camera: their geometry still
blocks sunlight and participates in bake. The original rear roof band / skylights and side-wall
architecture remain visible. For the baked reflection capture, the occluding envelope is temporarily
visible so metals reflect the closed room rather than a missing ceiling.

## Re-export / rebuild

1. Run Blender in background without saving the source document:
   `Blender -b ArtSource/Workshop/WarmWorkshop_05.blend --python ArtSource/Workshop/_build/export_unity.py`
2. In Unity choose **Car Party → Maps → Workshop → Import Blender Modules and Build Dyno Scene**.
   This explicitly rebuilds the generated map and prefabs. Make authored layout changes in the
   Blender source/exporter or importer before rebuilding; ordinary scene opening does not rebuild.
3. Native mesh assets are saved under `Assets/_Game/Art/Workshop/Meshes`, shared materials under
   `Assets/_Game/Materials/Workshop`, and reusable visual/station prefabs under
   `Assets/_Game/Prefabs/Party/Workshop`.

The JSON interchange in `ArtSource/Workshop/UnityExport` contains evaluated, grouped geometry,
material references, normals, UVs, vertex alpha and triangles in Unity metre/axis conventions.
Unity builds native `.asset` meshes from it, avoiding a Blender/FBX dependency in player builds.
The original individual prop objects remain editable in Blender. Re-import preserves existing
mesh/material/prefab asset GUIDs.

## Verification

**Car Party → Maps → Workshop → Check (Layouts + PlayMode Tests)** produces eight Unity renders, checks
module counts and unit mesh scale, then runs the focused integration suite (the import runs the layout
check by itself too).
Reports and images are in `output/workshop-unity`.

The focused suite checks:

- Additive load, links, every count 1–8, end positions, materials/textures, colliders, unchanged
  object identities while reconfiguring, and unload/reload.
- Three and eight actual vehicles in a local hosted round, camera capture, personal QTE and power reporting.
- Mid-round removal of a bot without resizing the workshop or moving surviving players.
- The existing report-power / three-misses scoring behavior.

This is local-host validation with bots; a separate remote-client multiplayer session has not been run.


## Per-player baked layouts (v5)

`WorkshopBaker` generates `Scenes/Maps/DynoLayouts/Map_Dyno_01` through `Map_Dyno_08` from the
editable modular `Map_Dyno` scene. Geometry is placed before baking, then locked with
`DynoHallView.BakedPlayerCount`. The GPU lightmapper is required by the native Apple Silicon editor.

The custom shader includes a metre-projected Meta pass, lightmap / directional lightmap and
shadowmask sampling, plus an SSAO depth-normal pass. Each native mesh has generated secondary UVs.
Static architecture and dyno bodies receive baked GI; fans, drums, telemetry fills and cars remain dynamic.
Warm front pendants and rear-window daylight are Mixed; rear pendant diffusers and end lights
are broad Baked area lights. Supporting task fixtures are also Baked. Per-layout
light probes provide indirect light to vehicles. Reflections are baked with the roof visible.
Broad baked ceiling panels cover two rows across the full building width, including end rooms,
to soften the dark gaps between pendants. Raised indoor ambient and lighter contact AO keep
walls and aisles readable; the runtime ambient palette matches the production bake.

**Car Party → Maps → Workshop → Bake All Layouts and Connect Game** bakes every count (the three-player
layout first, so it can be looked at while the rest bake) and connects the
host's player-count selection to the existing replicated map-choice flow. No runtime baking is used.
The source scene remains the editable 1–8 layout preview; baked scene geometry must not be resized.
Reports and bake screenshots are saved under `output/workshop-unity/baked`.
