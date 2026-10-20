# Warm industrial workshop — first visual study

## Architecture and indoor lighting — v5 / 2026-10-20

`WarmWorkshop_05.blend` is the current architecture revision, authored through Blender MCP.
`WarmWorkshop_04.blend` remains the preceding visual study.

- Full modular forward roof, steel truss chords/diagonals, purlins and front light closure.
- Camera-cutaway objects carry `unity_shadow_only=True`: Unity imports them as ShadowsOnly;
  Cycles excludes them from camera rays while retaining their shadow / indirect-light contribution.
- Full-height side walls with concrete footing, faded dado, warm plaster and shallow fired brick.
- Office end: electrical cabinet, notices and safety signs. Storage end: extraction duct,
  pneumatic hose reel and tool rail. Both ends have structural posts, braces, conduits and service pipes.
- Rear sunlight is aimed into the working bays. Warm pendant lights are the interior's main sources.
- The revised source is reproducible from `_build/add_architecture.py`; the read-only exporter
  `_build/export_unity.py` preserves the geometry and creates separate occluder modules.

## Unity integration — 2026-10-20

The source has now been exported to native Unity mesh assets and shared URP materials.
`Map_Dyno.unity` uses one fixed-size structure and dyno module per player for **every count 1–8**,
with movable office/storage ends. Earlier four/eight-only suggestions below describe the initial
study and are superseded by this implementation. Original source geometry remains editable here.
See `docs/dyno-scene.md` for layout controls, export/rebuild instructions, material conversion
limits and focused PlayMode verification. Unity screenshots and test reports live in
`output/workshop-unity/`.

`WarmWorkshop_04.blend` contains an editable four-station design, plus the preserved initial Blender scene. The active design scene is `Workshop_04_Design`.

- Four stations at 4.6 m pitch; 26.4 m total width including two 4 m end sections.
- 16 m floor depth, approximately 7.6 m rear-wall height.
- Blender axes: X across bays, +Y toward rear wall, Z up; metres.
- `Structure_Slice_01`–`04`: independently positioned architectural modules.
- `Station_01`–`04`: dyno machinery, fans, telemetry panels and workbenches.
- `Office_End` / `Storage_End`: fixed-width ends for later four/eight-bay layouts.
- Two cameras: `Workshop presentation` and `Gameplay preview`.
- Front facade and forward roof are cut away for presentation. Existing gameplay assets have not been replaced.
- REDLINE / MOTOR WORKS is provisional signage.

## Outputs

- `previews/workshop_04_overview.png`: overview.
- `previews/workshop_04_front.png`: gameplay-like frontal camera; not an actual Unity screenshot.
- `_build/build_workshop.py`: builds a new design scene without clearing other scenes.
- `_build/finish_workshop.py`: run once after the base script for props and visibility adjustments.

Materials include procedural concrete and separate metal, brick, enamel and rubber. Shader conversion to Unity is still needed. Text objects are design placeholders. No vehicle fit, multiplayer behavior or in-engine lighting validation has been performed yet. Meshes remain separated for editing; consolidate static geometry by material/module at export rather than treating each prop component as a Unity GameObject.

## Next implementation stage

1. Review the four-station art direction and test existing cars on the platforms.
2. Export module geometry with correct axis/pivots, retaining separate fan/roller animation pivots.
3. Build four/eight-bay prefabs using shared pieces, with material preservation.
4. Unify runtime/editor layout creation; choose four bays for up to four players and eight for five to eight. Freeze station assignments during each round.
5. Fit the camera to the active layout and validate UI readability, lighting, collision and performance in Unity.

## Window and lighting pass

Run `_build/add_windows_lighting.py` once after the base and finish passes. It preserves the pre-window design in `WarmWorkshop_04_before_windows.blend` and updates `WarmWorkshop_04.blend`.

- Real rear-wall openings with steel mullions, sills and transparent panes.
- Four roof apertures with glazed curbs.
- Office rebuilt as a thin-walled interior with desk, shelving and warm interior light.
- Separate cool window/roof fill, warm pendants and workbench task lights.
- Preview-only sky backing carries `preview_only=True`; omit it from game export.
- Updated previews: `workshop_04_windows_overview.png` and `workshop_04_windows_front.png`.

These are Blender lighting previews, not baked Unity lightmaps. Before baking, finish the closed roof/facade geometry, convert materials, generate non-overlapping lightmap UVs and create independent lighting data for fixed four-bay and eight-bay layouts. Keep vehicle, fan, roller and gameplay display lighting separate from static geometry. Validate probe sampling and reflections on actual cars. Blender area lights are design references; tune corresponding Unity lighting in the game's render pipeline.

## Wear pass

`_build/add_wear.py` adds a deterministic, independently editable `Wear_Detail_Layer`: feathered oil residue and drips, faded entry tire marks, chipped safety paint, cabinet edge rubs, minor oxidation, fine worktop scratches, sill dust and a few concrete hairlines. Concrete receives subtle procedural color variation. The previous clean version is retained as `WarmWorkshop_04_before_wear.blend`.

The overlays are Blender meshes with vertex-opacity materials, not Unity decal components. Convert them to shared decal atlases/materials or consolidated meshes on export; retain categories stored in `decal_category`. Previews: `workshop_04_wear_overview.png`, `workshop_04_wear_detail.png`.

## Generated material textures

Built-in image_gen created three albedo images, saved in `Assets/_Game/Art/Workshop/Textures/`:

- `workshop_concrete_albedo_v1.png`: worn aggregate concrete, fine cracks and grease discoloration.
- `workshop_red_paint_albedo_v1.png`: oxide-red enamel, scratches and small exposed-steel chips.
- `workshop_clay_albedo_v1.png`: porous fired clay, intentionally without brick outlines or mortar (the bricks already have geometry).

Exact prompts and generator mode are recorded in `texture_prompts.json`. `_build/apply_textures.py` applies the bitmaps with metre-scaled planar UVs (`MaterialUV`), fixes outward normals on those meshes, and packs the images into the Blender file. The pre-texture scene is retained as `WarmWorkshop_04_before_textures.blend`.

Roughness and bump are approximate shader interpretations of albedo, not independent scanned PBR maps. Unity equivalents still need material creation or texture-map baking. Seamless tiling was requested from the generator; final seam/repetition inspection must also be performed in the game, particularly under moving lights. These are source textures, not completed Unity materials.

Updated renders: `previews/workshop_04_textured_overview.png` and `previews/workshop_04_textured_detail.png`.
