# Labyrinth Maze Kit: modelling spec

This spec is for the Blender agents who build new art for the Labyrinth mode (`LabyrinthMode`). There are four looks:

| Code | Folder | Look (in game) | Arena index |
|---|---|---|---|
| GDN | Garden | Çit Labirenti: hedge garden | 0 |
| CRN | Corn | Mısır Tarlası: corn field | 1 |
| TPL | Temple | Antik Tapınak: sandstone temple | 2 |
| LIB | Library | Dev Kütüphane: night library | 3 |

The maze is grown in code each round from a seed. You are building a **modular kit** that the code lays out on a grid. You are not building a scene. You do not need to read any C#: every number you need is in this file.

---

## 1. How the maze is built (gameplay numbers you must not change)

- **Grid.** 30 × 30 cells, 7.0 m per cell (`cellSize`). The maze spans 210 × 210 m. It is split into 8 mirrored, sealed regions (wedges). Each region holds the same maze, rotated or mirrored.
- **Walls** sit on the cell lines, centred on them, and are **1.0 m thick** (`wallThickness`). A wall face is 0.5 m from the line, so the clear corridor between two faces is **6.0 m**.
- **Wall height H.** 14.0 m for GDN, CRN and TPL. **4.0 m for LIB** (the library uses its own low camera).
- **Closed edges.** About 1,000 of the ~1,860 grid edges are walls. Today the code lays them two ways:
  - Inner walls (the breakable ones, inside a region) get one box per cell edge.
  - All other walls (outer boundary, region dividers) get one long box per straight run.
  - With the new kit, colliders stay as they are now: code-made boxes with no renderer. The visuals become kit pieces laid **one segment per cell edge plus one node piece per grid corner** (section 3).
- **Smashing.** Once per round a player can honk to smash the inner wall ahead. The same template wall disappears in all 8 regions. The code destroys that edge's collider and visual, and places a **broken-wall debris piece** there. The two nodes at its ends are re-picked, because their connection type changes.
- **Diagonal blocks.** The 7 × 7 cells on the region dividers are solid blocks enclosed by walls on every side, so nobody ever sees them. **They need no art**: the code keeps them as invisible colliders.
- **Floor.** One flat 266 × 266 m collider (top at y = 0). That is the maze plus a 28 m apron outside it. Visuals are kit floor tiles of **14 × 14 m (19 × 19 tiles)**. Tile edges fall on cell lines.
- **Rim.** A 5 m tall wall stands round the apron at ±133 m (266 m per side). The library also has an outer wall at ±119 m (238 m per side). Players only see it while leaving the maze through an exit.
- **Exits.** Each region has one exit: a 6 m gap in the outer boundary. A glowing green floor mark (6.3 × 6.3 m) lies across the gap. Driving past the boundary ends that player's run, and their car leaves the world.

### Camera and what the player sees

| | GDN / CRN / TPL | LIB |
|---|---|---|
| Camera height over floor, from above | 13.0 m (below the 14 m wall tops) | 3.85 m (below the 4 m tops) |
| Pitch | 87° below horizon | 87° |
| Vertical FOV | 80° | 124° (very wide) |
| Sight circle round the car, clear to / nothing past | 7.5 m / 11.5 m | 5.5 m / 9 m |

Since 2026-12-26 the player picks one of three views with the camera key (`LabyrinthMode.View.cs`): from above with north
up, from above turning with the car, from behind the car (5.2 m back, 2.5 m up, FOV 66°, kept in the corridor by a cast).
**No view may show more than another:** every camera stays below the wall tops, and `Fx.MazeSight` paints solid mist past the
sight circle, measured from the car, whatever the camera, aspect ratio or graphics settings. The engine's own fog is
pushed out of the way. A new view must keep both rules.

Mist colour as sRGB 0–1:

| Theme | Mist |
|---|---|
| GDN | (0.68, 0.74, 0.74) cool grey |
| CRN | (0.84, 0.78, 0.65) pale straw |
| TPL | (0.50, 0.42, 0.33) sandstone dust |
| LIB | (0.20, 0.17, 0.25) night violet |

What this means for the art:

- **Most of the screen is wall faces and corridor floor.** You look down into a 6 m trench. Floor fills the middle of the screen and wall faces fill the sides, steeply foreshortened. Spend detail, texture resolution and polygons there.
- **The detail zone is the 0–8.5 m band** of 14 m walls, or the whole face of library walls. The 8.5–14 m band is only seen steeply from above: model it simply, keeping the same silhouette and materials. Wall tops are never seen from inside: a plain cap is enough.
- Past the sight circle everything is mist, and anything past the next wall is hidden. Nothing outside the rim is ever seen, so build no backdrop.
- **Readability.** The corridor floor must contrast clearly in value with the wall bases. The floor must stay low in contrast and calm so that cars, the green exit and the HUD arrows read. No busy high-frequency patterns.
- There is no lightmapping, because everything is built at runtime. Bake ambient occlusion and contact darkening into the textures, especially at wall bases.

---

## 2. Global conventions

### Axes and pivots (Blender, metres, Z up)
- The code places every kit model under a 180° turn about Y, as `ArenaKit` does now. As a result, **Blender's top view is Unity's top view**:
  - Blender **+X → Unity +X** (east)
  - Blender **+Y → Unity +Z** (north)
  - Blender **+Z → Unity +Y** (up)
- **Long pieces** (wall segments, rim, slabs) run along **Blender Y**. Their faces look along ±X.
- **Front.** Props that face a corridor, or stand with their back to a wall, have their **front at +Y** and their back at −Y. Exceptions are noted where they apply.
- **Pivot (object origin): bottom centre** of the piece (x = 0, y = 0, z = 0 at floor contact). Exceptions:
  - floor tiles: centre of the top surface;
  - crow body, crow wing, globe ball and temple dial needle: they turn in place, so their pivot sits on their turning point (see each piece).
- Apply all transforms (location, rotation and scale at identity, scale 1). Apply modifiers. One mesh object per file, named exactly like the file. No empties, armatures, lights, cameras or collision meshes (no `UCX_`).
- Leave out bottom faces that sit on the floor or on another piece. Every visible face needs correct outward normals. Use weighted or custom normals on bevelled hard-surface edges.

### Size rules
- **Props and mechanic pieces** (section 4) must fill their listed box: final bounds equal the listed size within ±1 cm on each axis. The code uses that box as the collider and may fit the model to it, so nothing may hang outside it.
- **Wall segments and node pieces** have an exact **core box** (the gameplay collider). Visual detail may go past it only as far as the per-theme **puff** allows (section 3.4). The code places these at their pivot without scaling.

### Export (identical for every FBX; this matches the project's other kits)
```python
bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
    bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE",
    add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
```
- Scene units are metric with unit scale 1.0, and 1 Blender m = 1 Unity unit.
- Do not embed textures. Textures are separate PNGs.

### Files and names
| What | Path |
|---|---|
| Build script (reproducible, headless) | `ArtSource/Maze/_build/MazeKit_<Folder>.py` |
| Source .blend | `ArtSource/Maze/MazeKit_<Folder>.blend` |
| FBX, one per piece | `Assets/_Game/Art/Resources/MazeKit/<Folder>/MZ_<CODE>_<Piece>.fbx` |
| Textures | `Assets/_Game/Art/Maze/<Folder>/Textures/T_MZ_<CODE>_<Slot>_<Map>.png` |
| Report | `ArtSource/Maze/_build/MazeKit_<Folder>_report.json` |
| Optional preview renders (at most 2 per theme) | `ArtSource/Renders/mazekit_<folder>_*.png` |

For example: `Assets/_Game/Art/Resources/MazeKit/Garden/MZ_GDN_WallA.fbx`.

- Run Blender headless: `"D:\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup --python ArtSource/Maze/_build/MazeKit_<Folder>.py`.
- Do not run Unity, and do not touch C# or any other theme's files. Materials, prefabs and Unity importer settings are made by the integration step.
- Optionally, make **one** mock render from the game camera to check the mood: from 13 m up (3.85 m for LIB), pitch 87°, FOV 80° (124° for LIB), over a small layout of segments, nodes and floor. Do not iterate on renders.
- No readable text, logos or brand marks anywhere: book spines, plaques, signs or crates.

### Materials and textures
- **The kit uses its own materials, not the city palette.** Today `ArenaKit` puts the shared `CityPalette` material on every model. The integration step turns that off for `MZ_` keys.
- **Material slot names:** `MZ_<CODE>_<Slot>`, for example `MZ_GDN_Hedge`. Use at most **8 slots per theme** and at most **3 slots on any one piece**. The integration step builds one Unity material per slot, **`CarParty/Maze Kit`** with GPU instancing on (relief from the paint's own brightness, tone drift, earth at the wall's foot, wind and light through `_Cut` leaves; per-slot numbers in `MazeKitLooks`), and remaps the FBX slots to it by name.
- **Slot suffixes** tell the integration step which shader settings to use:
  - `..._Cut`: alpha clipping, threshold 0.5, two-sided. BaseColor alpha is coverage. Use it for leaf and corn cards.
  - `..._Glow`: emission. BaseColor × the emission colour and intensity given in the report. Use it for lamps, exit marks, embers and bulbs.
  - `..._Water`: becomes the project's `CarParty/Map Water` shader (ripples and foam come from the project). Use it for the temple pool only. UV0 in metres, flat surface.
  - Anything else: opaque `CarParty/Maze Kit`.
- **Maps per slot** (PNG):
  - `_BaseColor`: sRGB, RGB colour, A = coverage for `_Cut` slots. Bake ambient occlusion into it.
  - `_Normal`: linear, OpenGL convention (+Y green), as Blender bakes it.
  - Optional `_MS`: linear, R = metallic, A = smoothness.
  - If a slot has no `_MS`, give flat metallic and smoothness values in the report.
- **Budget per theme:** at most 6 texture sets at 2048² plus at most 4 at 1024². Texel density on wall faces in the detail zone and on the floor must be **at least 200 px/m**. The upper wall band may drop to 60 px/m.
- **Tiling rule (seamless at any count).** A wall run is segment, node, segment, node and so on, which repeats every **7.0 m**. A floor tile repeats every **14.0 m**. Choose one of two approaches:
  - **Tiling materials.** The horizontal texture period T must divide 7 m (7, 3.5, 2.333, 1.75, 1.4 or 1.0) and must be identical on segments and nodes. Set U as follows:
    - segment faces: `U = (localY + 3.5) / T`
    - node faces along Y: `U = localY / T`
    - node faces along X: `U = localX / T`
    - Vertical V is in metres from z = 0 (`V = z / Tv`) on every piece, so courses and bands line up.
  - **Unique UVs (atlas or trim sheet).** These are allowed, as long as the colour, profile and lighting at the join planes (segment ends at y = ±3.0, node arm faces at ±0.5) match exactly, so any segment variant joins any node.
  - **Floor tiles:** `U = (localX + 7) / T`, `V = (localY + 7) / T`, with T dividing 14 m.
- Since the code mirrors and rotates regions, no piece may rely on a world direction for light or wear. Bake ambient occlusion only. No baked sun shadows.

### Polygon budgets (triangles)
| Piece | Budget | Instances in a maze |
|---|---|---|
| Wall segment (each variant) | ≤ 6,000 (LIB ≤ 7,000 for books) | ~1,000 |
| Node piece | ≤ 1,500 | ~950 |
| Broken wall | ≤ 4,000 | ≤ 8 per round |
| Floor tile | ≤ 3,000 | 361 |
| Rim segment / corner | ≤ 1,500 / ≤ 400 | ~150 |
| Exit floor / beacon | ≤ 1,500 / ≤ 2,500 | 8 / 16 |
| Props | as listed per piece, ≤ 8,000 | ≤ 100 |

The camera's frustum and the high walls cull almost everything, so only a few dozen pieces draw at once. No LODs are needed.

### Report JSON (written by your build script, read by the integration step)
```json
{
  "theme": "Garden", "code": "GDN", "wallHeight": 14.0,
  "pieces": [
    {"key": "MZ_GDN_WallA", "file": "Assets/_Game/Art/Resources/MazeKit/Garden/MZ_GDN_WallA.fbx",
     "boundsMin": [-0.6, -3.1, 0.0], "boundsMax": [0.6, 3.1, 14.0], "tris": 5400,
     "slots": ["MZ_GDN_Hedge", "MZ_GDN_HedgeCut", "MZ_GDN_Stone"]}
  ],
  "materials": [
    {"slot": "MZ_GDN_HedgeCut", "baseColor": "T_MZ_GDN_HedgeCut_BaseColor.png", "normal": "T_MZ_GDN_HedgeCut_Normal.png",
     "ms": null, "metallic": 0.0, "smoothness": 0.15, "alphaClip": true,
     "emission": [0, 0, 0], "emissionIntensity": 0.0, "shader": "Lit"}
  ]
}
```
Bounds are in Blender axes. `shader` is `"Lit"` or `"MapWater"`.

---

## 3. The modular wall kit (all four themes)

H = 14.0 for GDN, CRN and TPL, and 4.0 for LIB.

### 3.1 Pieces

| Piece | Core box X × Y × Z (Blender) | Pivot | Notes |
|---|---|---|---|
| `WallA`, `WallB`, `WallC` | 1.0 × **6.0** × H | bottom centre (centre of the cell edge) | Fills the gap between two node faces. Two-sided: both ±X faces are corridor faces. Three variants with identical end profiles. The code picks one per template edge, so all 8 regions match. A is the most common. B and C carry the theme's accents (section 5). |
| `WallBroken` | footprint 1.0 × 6.0, see notes | bottom centre | Smashed debris. Torn or jagged stubs may rise to full height but only within **0.3 m of each end** (y ∈ [±2.7, ±3.0]). Everything else is floor rubble **≤ 0.15 m high**, spread up to 1.5 m into the corridors on both sides (X ∈ [−2.0, 2.0]). No collider: cars drive over it. |
| `NodeEnd` | 1.0 × 1.0 × H | node centre, bottom | Wall attaches on **−Y**. The finished end faces +Y and ±X. |
| `NodeStraight` | 1.0 × 1.0 × H | as above | Walls attach on −Y and +Y. A seamless 1 m filler, or a pilaster or buttress where the theme wants rhythm (within puff). |
| `NodeCorner` | 1.0 × 1.0 × H | as above | Walls attach on −Y and +X. |
| `NodeTee` | 1.0 × 1.0 × H | as above | Walls attach on −Y, +Y and +X. |
| `NodeCross` | 1.0 × 1.0 × H | as above | Walls attach on all four sides. |
| `FloorA`, `FloorB` | 14.0 × 14.0, top at z = 0 | **centre of top surface** | Visual relief between −0.05 and +0.03 m. Wall-agnostic: no borders, no gutters, no wall shadows. Edges must tile with themselves and with each other. The code places them **unrotated** (they need not survive 90° turns). B is a variation, about 1 tile in 4. Within a tile, cell lines run at local X, Y ∈ {−7, 0, 7}. |
| `Rim` | 1.0 × 7.0 × 5.0 | bottom centre | Outer apron wall, seen only when leaving. The −X face looks into the maze; +X faces outward and may be plain. |
| `RimCorner` | 1.2 × 1.2 × 5.4 | bottom centre | Hides where two rim lines cross. |
| `ExitFloor` | 6.3 × 6.3 × 0.06 | bottom centre | Lies across the exit gap, half inside and half outside. **It must read as a bright, unmistakable green glow from above**: a `_Glow` slot, colour ≈ (0.3, 0.95, 0.4). Add the theme's own framing around it (stone, wood or brass inlay). +Y points outward (out of the maze). |
| `ExitBeacon` | 1.0 (along the wall, X) × 0.4 (Y) × up to 6.0 (LIB: up to 3.6) | bottom centre of the back face (the face that touches the wall) | Mounted on the outside face of the boundary at both nodes beside each exit gap. The back is at y = 0 and the body extends to +Y, away from the wall. Something green and lit (lantern, flag, torch) makes the way out read from a distance. |

The code turns the node pieces to match how many walls meet at each grid corner. A corner with no walls gets no piece. Model each arm exactly as named above: the code relies on these directions.

### 3.2 Joins
- At the join planes (segment ends at y = ±3.0, node arm faces at ±0.5) the cross-section silhouette must be **identical** on all wall variants and node arms. Any segment then joins any node with no step or gap.
- Do not put coplanar faces on a join plane, because they flicker. End caps of segments and arm faces of nodes need no face there (leave them open, or put them slightly inside the neighbour).
- Organic detail (leaves, stalks, books) may overlap into the neighbour by up to **0.15 m** past the join plane to hide the seam.
- Horizontal bands, courses, shelves and rails must sit at the same heights on every wall piece and node.

### 3.3 Solid core (the integration step relies on it)
- **TPL.** The middle of every wall segment and node must stay solid within **x ∈ [−0.25, 0.25]** over the full height. Open temple door slabs (0.4 m thick) slide into and hide inside the wall segment next to the doorway. Carving may cut into the faces down to that depth.
- **CRN and GDN.** Give the wall an opaque inner card or volume at about x ∈ [−0.3, 0.3], so you can never see through a wall into the next corridor.

### 3.4 Puff (visual overhang past the ±0.5 collider faces)
| Theme | Segment faces | Node faces |
|---|---|---|
| GDN, CRN | ≤ 0.10 m (leaves) | ≤ 0.10 m |
| TPL | ≤ 0.05 m | ≤ 0.10 m (pilasters) |
| LIB | **0.00 m**. Nothing proud of x = ±0.50: ladders slide 0.02 m off the face and sconces hang there | ≤ 0.10 m |

A wall may have a **ground skirt**: a flat strip ≤ 0.02 m high reaching up to 0.5 m out from each face. Use it for grass, sand drift, soil ridge or kickboard shadow, to ground the wall. It counts as part of the segment or node and has no collision.

---

## 4. Theme pieces (existing mechanics that must keep working)

All sizes below are X × Y × Z in Blender. Bounds must match within ±1 cm (see the size rules). "Collider" means the code puts a box of exactly that size there; it does not mean you model a collider. The front is +Y unless noted.

### GDN: hedge garden (new dead-end dressing; the code gains a decor pass like the corn field's)
| Piece | Size | Notes |
|---|---|---|
| `Fountain` | 3.0 × 3.0 × 2.2 | Collider. Stone basin with a small spout. Dead-end prop. |
| `Topiary` | 1.8 × 1.8 × 3.2 | Collider. Clipped box shape (ball or spiral) in a stone planter. |
| `Bench` | 2.6 × 0.9 × 1.1 | Collider. Iron and wood bench, backrest at −Y. |

### CRN: corn field
| Piece | Size | Notes |
|---|---|---|
| `HayBale` | 2.2 × 2.6 × 2.2 | Collider. A round bale **lying on its side, axis along Y**. Replaces the shared `RedLightHayBale`, which stays in the project for Red Light. |
| `CobCrate` | 2.4 × 2.4 × 1.64 | Collider. Wooden crate heaped with cobs. |
| `CropCircleA`, `CropCircleB` | 19.6 × 19.6 × 0.12 | No collider. Flattened-corn floor decal for the 3 × 3-cell clearings. Top ≤ 0.12, mostly ≤ 0.05 at the edges. Two different swirl designs. Pivot bottom centre. |
| `Scarecrow`, `ScarecrowBlue` | 5.4 × 2.0 × 6.2 | No collider on the model. The **post stands on the origin**; the code puts a 0.7 × 0.7 × 5.0 post collider there. Arms and hat must be at least 2.2 m off the ground, because cars pass under them. It faces the clearing's door (+Y). It sways about its foot, so keep its weight balanced over the origin. Two colourways: straw/red check and denim blue. |
| `Crow` | 0.44 × 1.7 × 0.48 | No collider. Body flying toward **+Y**. **Pivot at the body's centre.** |
| `CrowWing` | 2.4 × 0.73 × 0.53 | No collider. Both wings as one mesh, spread along X, root at the centre. **Pivot at the wing root (bottom centre).** The code flaps the wings by scaling Z between 0.15× and 1.17× of the model height. Model the wings as a shallow V (tips up), so squashing in Z reads as a downstroke. |

### TPL: temple (sliding-door chambers)
| Piece | Size | Notes |
|---|---|---|
| `DoorPost` | 1.3 × 1.3 × 14.4 | Collider. A carved column standing at each end of a doorway. **It replaces the node piece at that corner**, so walls may butt into it from any side: segment ends sit 0.15 m inside its faces. |
| `DoorSill` | 1.8 × 5.7 × 0.05 | No collider. Threshold stone in the doorway, along Y. It must carry **two bronze strips 0.15 m wide at x = ±0.675**, running 5.4 m along Y. The code lays glowing strips over them. |
| `DoorSlabA`, `DoorSlabB` | **0.4** × 7.2 × 13.5 | Collider. A sliding stone door that moves along Y. Keep it **strictly within x ∈ [−0.2, 0.2]**: when open it hides inside the wall. Set A has sun-gold accents and set B lapis-blue accents, matching the dial. |
| `Dial` | 6.4 × 6.4 × 0.06 | No collider. A floor clock showing when each door set shuts. **Keep these arcs exactly.** Angles are in degrees clockwise from +Y, and the needle turns 20° a second. |
| `Needle` | 0.7 × 5.6 × 0.03 | No collider. **Pivot at the centre** (its turning point). The pointer end is at +Y (north at rest). It may be lopsided (long pointer, short tail) inside the box. |
| `Brazier` | 2.0 × 2.0 × 2.4 | Collider. A bronze bowl on a stand. The bowl's top is at about 2.3 m, and the flame sits on it. |
| `Flame` | 1.0 × 1.0 × 1.4 | No collider. A `_Glow` slot, rough and readable from above. Pivot bottom centre. The code scales it 0.82–1.18× in height and 0.92–1.08× in width, and spins it about Z. |
| `Pool` | 8.0 × 8.0 × 0.08 | No collider. A shallow reflecting pool, flat, top ≤ 0.08. Stone rim plus a separate flat water surface in a `MZ_TPL_Water` slot (`_Water` suffix). |
| `Treasure` | 2.6 × 2.6 × 1.2 | Collider. A chest and heaped gold. Dead-end prop. |
| `Statue` | 2.0 × 2.0 × 4.0 | Collider. A seated guardian on a plinth. Dead-end prop. |
| `Urn` | 1.2 × 1.2 × 1.6 | Collider. A painted clay amphora. Dead-end prop. |

Dial arcs (keep exactly; angles in degrees clockwise from +Y, radii in metres, inside the 6.4 m disc):

| Arc | Angle (°) | Radius (m) | Colour |
|---|---|---|---|
| Outer ring | 0–360 | 2.98–3.20 | gold |
| Set A, shut | 200–320 | 2.10–2.90 | sun gold |
| Set B, shut | 20–140 | 2.10–2.90 | lapis blue |
| Warnings | 160–200 and 340–20 | 2.10–2.90 | amber |
| Ticks | every 20°, 5° wide | 1.72–2.02 | |
| Inner ring | | 1.05–1.22 | |

You may add decoration outside these bands. Keep it flat (≤ 0.06 m).

### LIB: night library (H = 4.0)
| Piece | Size | Notes |
|---|---|---|
| `Pivot` | 5.9 × 0.5 × 3.9 | No model collider. A one-way rotating bookcase that fills a 6 m doorway. **The push side is −Y**: brass plates, chevron inlays and a lit `_Glow` lamp strip. The +Y side looks like an ordinary shelf. **It must be symmetric in X**: the hinge is at x = +2.65 or −2.65, picked per door. |
| `PivotMark` | 4.6 × 2.6 × 0.02 | No collider. A brass floor inlay of chevrons **pointing +Y** (the push direction). |
| `Ladder` | 1.2 × 0.55 × 3.7 | No collider. A rolling library ladder, back (wall side) at −Y. Its top hooks sit at about 3.6 m. The code slides it ±1.75 m along the wall, so no floor-fixed parts. |
| `Lamp` | 0.9 × 0.55 × 0.75 | No collider. A green banker's sconce mounted on the wall (back at −Y), with the shade or bulb in a `_Glow` slot. It hangs with its centre at 2.725 m. |
| `Desk` | 3.0 × 1.2 × 1.4 | Collider. A reading desk with open books, back at −Y. The code lights a lamp over it. |
| `GlobeStand` | 1.66 × 1.66 × 2.16 | Collider. A floor globe's stand **without the ball**. The ball's centre is at 1.45 m. |
| `GlobeBall` | 1.2 × 1.2 × 1.2 | No collider. **Pivot at the centre.** It spins about Z. |
| `BookPile` | 1.8 × 1.4 × 1.2 | Collider. Stacked and toppled books. |
| `Rug` | 5.4 × 3.2 × 0.02 | No collider. A Persian-style runner. **The long side is along X.** |

Pivot posts are now the LIB node pieces, so `MazeLibraryPost` is gone. The library's outer wall at ±119 m uses `Rim` and `RimCorner` (5 m tall).

---

## 5. Art briefs

Shared by all themes: a believable scale for a car about 2 m wide. Rich detail at car height, where the eye looks, fading into calm surfaces higher up. Contact shadow at every base. Clear value contrast between floor and wall. The three wall variants must feel like one material, so the eye never spots a repeating "tile".

### GDN: Çit Labirenti (hedge garden, overcast day, cool grey fog)
- **Mood:** a formal English estate maze, damp morning, soft overcast light. Classical, well kept, slightly mysterious.
- **Walls:** a dense clipped yew or box hedge with a gently bulging face. Leaf cards (`_Cut`) over a dark green opaque core. Darker hollows near the base show woody stems. There is a low weathered limestone plinth (about 0.3 m) with moss at the base, and a skirt of grass tufts on the gravel.
  - Variant B: a carved niche or an ivy-covered stone section.
  - Variant C: a hedge window filled with dark foliage (not see-through), or a white rose climber.
- **Nodes:** softly rounded clipped corners. End caps are rounded hedge ends, or a stone pier with a ball finial (set the finial at about 6–8 m to stay in view). Straight nodes are a seamless hedge.
- **Floor:** raked pale-gold gravel with sparse embedded flat stones. FloorB has a few fallen leaves.
- **Exit:** wrought-iron gate posts with green-glass lanterns. Brass and stone inlay round the green floor glow.
- **Broken:** a torn hedge with snapped branches, scattered leaves and twigs.
- **Colour anchors (reference only, any colours allowed):** hedge #2F4A2B to #3B5A35, gravel #B8AD95, stone #BDB5A2.

### CRN: Mısır Tarlası (corn field, golden hour, warm gold fog)
- **Mood:** a late-summer farm at low sun, warm, dusty, slightly eerie with crows and scarecrows.
- **Walls:** a giant, dense wall of corn stalks. The stalks are 14 m tall: stylised giant corn is fine.
  - Layered stalks with broad arching leaves (`_Cut` cards) over an opaque dark core.
  - Cobs in husks at 1.5–6 m. Dry yellowed lower leaves, a few drooping or broken ones.
  - The soil-ridge skirt carries fallen leaves.
  - Variants vary stalk rhythm, add a leaning stalk, and include a gap filled with dark undergrowth.
- **Nodes:** dense corn clumps. End caps are ragged, with a few outlier stalks within the 0.15 m overlap allowance.
- **Floor:** a packed dry dirt track with straw bits, pebbles and faint, irregular wheel ruts. Keep it direction-neutral.
- **Props:**
  - Round hay bale and crate of cobs.
  - Two crop-circle swirl designs.
  - Two scarecrows: straw hat, burlap face (no lettering), patched clothes.
  - A crow with glossy black feathers.
- **Exit:** wooden farm-gate posts with a hanging green lantern. A rope-and-timber frame round the floor glow.
- **Broken:** trampled, snapped stalks with scattered cobs and leaves.

### TPL: Antik Tapınak (sandstone temple, torchlit dusk, dark brown fog)
- **Mood:** buried ancient sandstone halls lit by braziers. Heavy, monumental, warm stone against dark shadows.
- **Walls:** large weathered ashlar blocks with soft, chipped edges and sand in the joints. Course heights divide 7 m (for example 0.875 m).
  - A carved relief band at about 2–3.5 m: lotus, sun discs and geometric meanders. No glyph text.
  - Hairline cracks and sand drifts in the skirt.
  - Variant B: a painted (faded ochre and lapis) relief panel.
  - Variant C: a recessed false-door niche or a collapsed-corner block, within the solid-core rule.
- **Nodes:** pilasters with base and capital bands, up to 0.10 m proud.
- **Mechanic pieces:**
  - `DoorPost`: a stout carved column with bronze collar bands.
  - Slabs: grooved monolithic stone. A carries sun-disc gold inlay, B lapis inlay.
  - `Dial`: a bronze sundial set in stone.
  - `Brazier`: a bronze bowl on three legs.
  - `Pool`: a stone basin with lotus pads at the rim (pads must stay flat).
- **Floor:** worn sandstone flagstones on a 1.75 m grid, sand in the joints, a few cracked stones.
- **Exit:** two torch sconces with green flame (`_Glow`). A gold-inlay border round the floor glow.
- **Broken:** collapsed blocks and rubble with sand dust.

### LIB: Dev Kütüphane (grand library at night, moonlit blue with warm lamps, near-black fog)
- **Mood:** a vast old library after closing. Dark walnut, brass, the warm pools of green banker's lamps and cool moonlight. Cosy but labyrinthine.
- **Walls:** 4 m bookcases, the same on both sides.
  - Dark walnut carcass, kickboard plinth, five shelves and a crown moulding (the top 0.15 m is never seen).
  - Varied books: heights, thicknesses, leaning stacks, occasional gaps. Muted spines in oxblood, navy, bottle green and ochre, with gold bands and **no lettering**.
  - Small blank brass shelf plates.
  - **Nothing proud of the ±0.5 faces**: ladders and sconces sit there.
  - Variant B: a glass-fronted cabinet section.
  - Variant C: a section with a carved bust niche, or scrolls and boxes instead of books.
- **Nodes:** carved pilasters and side panels with scroll brackets. End caps are finished bookcase side panels.
- **Floor:** polished herringbone oak parquet (smoothness about 0.5–0.6). Keep it unrotated, because the tiles are never turned.
- **Props:** see the table in section 4. The push side of `Pivot` must be obviously different (brass plus a lit lamp strip).
- **Exit:** brass lamp posts with green glass shades. A brass inlay ring round the floor glow.
- **Broken:** spilled books, splintered shelves and loose pages lying flat.

---

## 6. Old maze art that will be deleted as replaced

- **FBX (with their .meta files)** in `Assets/_Game/Art/Resources/Party/`, 43 files:
  - `MazeWall`, `MazeBlock`, `MazeFloor`, `MazeExit`
  - `MazeCornWall`, `MazeCornBlock`, `MazeCornFloor`
  - `MazeCornFieldCircle`, `MazeCornFieldCircleB`, `MazeCornFieldCrate`, `MazeCornFieldCrow`, `MazeCornFieldCrowWing`, `MazeCornFieldScarecrow`, `MazeCornFieldScarecrowBlue`
  - `MazeTempleWall`, `MazeTempleBlock`, `MazeTempleFloor`, `MazeTempleStatue`, `MazeTempleUrn`
  - `MazeTempleDoorBrazier`, `MazeTempleDoorDial`, `MazeTempleDoorFlame`, `MazeTempleDoorNeedle`, `MazeTempleDoorPool`, `MazeTempleDoorPost`, `MazeTempleDoorSill`, `MazeTempleDoorSlabA`, `MazeTempleDoorSlabB`, `MazeTempleDoorTreasure`
  - `MazeLibraryWall`, `MazeLibraryBlock`, `MazeLibraryFloor`, `MazeLibraryOuter`, `MazeLibraryPivot`, `MazeLibraryPivotMark`, `MazeLibraryPost`, `MazeLibraryLadder`, `MazeLibraryLamp`, `MazeLibraryDesk`, `MazeLibraryGlobeStand`, `MazeLibraryGlobeBall`, `MazeLibraryBookPile`, `MazeLibraryRug`
  - `RedLightHayBale.fbx` stays, because Red Light uses it.
- **Scripts, sources and reports:**
  - `ArtSource/Maps/_build/MazeCornField.py`, `MazeLibrary.py`, `MazeTempleDoor.py` and their `*_report.json`
  - `ArtSource/Maps/MazeCornField.blend` (+ `.blend1`), `MazeLibrary.blend`, `MazeTempleDoor.blend` (+ `.blend1`)
- **Shared scripts: only remove the maze entries.**
  - `ArtSource/Party/_build/build_party.py`: `b_MazeWall`, `b_MazeBlock`, `b_MazeFloor`, `b_MazeExit` and their PARTS rows.
  - `ArtSource/Party/_build/build_maze_number_themes.py`: the MazeCorn* and MazeTemple* parts, helpers used only by them, and their budget and camera entries.
  - Keep the Number* parts. `ArtSource/Party/MazeNumberThemes.blend` and `maze_number_report.json` stay but are rebuilt without the maze parts.
- **Renders and z-fix output:**
  - `ArtSource/Renders/party_Maze*.png`, `bomb_MazeCorn*.png`, `bomb_MazeTemple*.png`, `maze_scene_*.png`
  - `ArtSource/ZFix3/out/Party__Maze*.fbx.json` (12 files)
