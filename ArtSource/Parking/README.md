# Exterior pass v08

Current source: `MallParking_144_v08_Exterior.blend`. `exterior_v08.py` dresses the six existing buildings, adds the north mall mass and logo, loading doors, a lower service road with sidewalks and lamp fixtures, and eight low-poly trees. Existing sunset skybox retained. Exterior dressing is inaccessible visual geometry; no extra realtime street lights. Unity import and static floor/barrier/binding validation passed. Preview: `output/parking-unity/parking-exterior.png`. Final light baking remains pending.

# Entrance detail pass v07

Current source: `MallParking_144_v07_Details.blend`. `detail_v07.py` adds the illuminated entrance fascia, two wall posters, warm lobby lights and a cart corral. Existing carts move into the visible lobby alcove. Unity entrance preview: `output/parking-unity/parking-entrance.png`. Light baking is still pending.

# Visual pass v06

Current Blender source: `MallParking_144_v06_Style.blend`; Unity map remains `Map_Parking`.
`style_v06.py` applies turquoise/orange/blue/purple zone materials to columns and wayfinding, replaces column P1 labels with A/B/C/D, and gives the existing worn floor a satin finish. Object material overrides preserve shared geometry. Unity importer uses a 16-degree warm sun, warmer procedural sky and floor-specific roughness (0.28–0.48); cool ceiling lights remain. Import validation passes for 144 bays, eight starts, open joins and the ramp barrier. Preview: `output/parking-unity/parking-unity.png`.

# Current map: four modules (v05)

Open `MallParking_144_v05.blend`. The Unity map is `Assets/_Game/Scenes/Maps/Map_Parking.unity`.

- Four 36-bay modules A/B/C/D in a 2×2 layout: 144 bays, 90 × 92 m main deck.
- C and D extend 46 m south of A and B. Roof, services, indicators, wear, perimeter fencing and lower deck extend with them. The former south boundary is moved to the new edge; three connecting lanes are checked for unobstructed collision.
- Eight runtime starts span both halves. Bay dimensions remain 3.2 × 6 m; aisles remain 8 m wide.
- `expand_four_modules_v05.py` upgrades v04 once. `export_unity.py` exports all four modules and generates the current manifest.
- Unity import validation passed for 144 bays and 8 starts. Eight-player local-host PlayMode integration passed on 2026-10-21 (1 passed, 0 failed), including lamps, grounded cars, blocked ramp and unload.

Earlier versions below document the development history; their counts and integration status describe those versions.

# Mall parking — first playable-layout art pass

Open `MallParking_72_v01.blend`, scene `Mall_Parking_72`.

- Two modules, each 45 × 46 m with four rows of nine bays. Total parking floor: 90 × 46 m.
- Bay dimensions: 3.2 × 6 m. Drive aisles: 8 m clear between bay mouths.
- Move each module using `Module_A_MOVE_THIS` / `Module_B_MOVE_THIS`. The B module shares mesh and font geometry with A; object transforms and material assignments remain independent.
- Outer perimeter and mall entrance are scene-level dressing, separate from modules.
- `Ceiling_Toggle_For_Interior` contains roof slabs and beams. Hidden for the cutaway overview; toggle both viewport and render visibility for interior views.
- 72 parking anchors have unique `bay_id` values (0–71), dimensions and approach direction. Eight editor-only spawn markers are present.
- Red/green indicators are illustrative material states, not connected to occupancy or gameplay. No real-time lights are attached to individual indicators.
- `parking_layout.json` stores Blender Z-up positions. Unity positions map `(x,y,z)` to `(x,z,y)`; facing must also be converted.

This is a Blender environment draft, not a Unity-integrated level. The existing ParkingMode uses points, so elimination rules, target activation, collisions, camera clearance and eight-player driving need separate implementation/testing. No existing gameplay code was changed.

`build_mall_parking.py` creates the scene via Blender MCP; `finalize_mall_parking.py` adds move roots and validates anchor counts. Run on a fresh scene/file to avoid duplicating the environment.

## Enclosed v02

Latest file: `MallParking_72_v02_Enclosed.blend`. Opens with interior chase-height preview camera. Both 36-bay modules remain intact. Full perimeter walls, visible roof at 5.85 m underside, ventilation, sprinkler pipes, hanging signs, fire cabinets and emergency doors added. Twelve broad ceiling area lights plus a warm entrance light illuminate the interior. Indicator states remain illustrative.

Interior previews: `MallParking_Interior_v02.png`, `MallParking_Entry_v02.png`. These are Blender renders; gameplay camera collision and multiplayer driving have not been tested. `enclose_mall_parking.py` upgrades the v01 scene once; do not rerun on v02.

## Midlevel v03

Latest file: `MallParking_72_v03_Midlevel.blend`. Open-sided intermediate deck: south and end facades use concrete parapets, welded-wire fencing and upper headers. The north mall lobby remains enclosed. Lower-level structure, a street 8 m below and simplified neighbouring buildings establish elevation.

A decorative 8 m wide upper ramp rises 6 m over 30 m outside the east edge; three concrete barriers and a red gate block its entrance visually. Unity collision is not implemented. The parking targets remain 72.

Embedded procedural noise/roughness/bump materials weather concrete, asphalt and painted markings. Oil patches, parapet rain streaks and tapered rubber turning marks provide local wear. These Blender shaders must be baked or rebuilt for Unity; no external texture files are required to open the blend.

Previews: `MallParking_OpenSide_v03.png` and `MallParking_Ramp_v03.png`. Previous v01 and v02 files remain available. `weather_midlevel_v03.py` is the one-time base upgrade from v02; the final blend also includes adjusted floor contrast and curved tire traces from visual refinement.

## Vehicle scale check v04

`MallParking_72_v04_CarScale.blend` includes the project's Mercedes W124 source model at scale 1, matching its CarModelLibrary entry. It is centered in bay A05 with tires at floor level. Measured exterior envelope: 1.900 m wide × 4.768 m long × 1.427 m high. Bay: 3.2 × 6 m; centerline clearances are 0.65 m per side and 0.616 m at each end (paint has finite thickness). Drive aisle between bay mouths: 8 m. Ceiling underside: 5.85 m; beam underside: 5.45 m; indicator underside: 3.10 m.

See `vehicle_scale_check.json` for bounds, wheel bounds and static clearances. This does not validate turning radius, open doors, gameplay colliders or chase-camera collision. Perspective and top previews: `MallParking_CarScale_v04.png`, `MallParking_CarScale_Top_v04.png`.

## Unity integration

The playable map is `Assets/_Game/Scenes/Maps/Map_Parking.unity`, registered in Build Settings and assigned to ParkingMode in Playground. It loads additively through the existing GameManager/MapLinks flow. `ParkingHallView` binds 144 targets, 8 starts and per-bay lamps (off/green/red). The scale-check Mercedes is excluded from export. Existing scoring rules are retained; musical-chairs elimination is a separate gameplay change.

`export_unity.py` exports evaluated geometry, corrects face orientation and bakes six procedural albedo tiles. Unity menu **Car Party → Maps → Parking → Import Mall and Open Scene** generates meshes/materials, collision, lighting and skybox. **Car Party → Maps → Parking → Check (Preview + PlayMode Test)** captures the preview, then validates an actual local host with seven bots, scene loading, all targets, lamp state, grounded vehicles, blocked ramp and scene unload. Latest run: 1 passed, 0 failed; results in `output/parking-unity/`.
