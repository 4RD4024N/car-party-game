# Procedural Race Track Generator: Technical Breakdown

A Unity editor tool that turns a centre line into a complete, raceable circuit: road, kerbs, verges, gravel traps and
run-off, barriers, terrain, forest, grandstands, track wear, and the data the game's race mode needs (gates, grid,
bot racing line). It was built as a standalone system (`Assets/_Game/TrackGen`) with a thin bridge into the game.

![Final result](trackgen/01_final.jpg)

*The default layout: 1.7 km, nine corners, built in about 0.6 s.*

---

## Pipeline

Each stage takes plain data from the one before and is tested on its own (74 EditMode tests).

| # | Stage | Output |
|---|---|---|
| 1 | Centripetal Catmull-Rom spline, arc-length table | continuous centre line |
| 2 | Adaptive sampling, frames, bank | `TrackSample[]` |
| 3 | Analysis: curvature, corners, racing line, speed profile, crossings | `TrackAnalysis` |
| 4 | Cross-section bands | kerb / verge / gravel / run-off per sample |
| 5 | Barriers and race layout | barrier runs, gates, grid, bot path |
| 6 | Meshes: road, barriers, marks, loose props | chunked meshes and colliders |
| 7 | Terrain, scatter, trackside, bridges | Unity Terrain, tree instances, grass |
| 8 | Surface map and build steps | runtime band lookup, game hooks |

---

## 1. Spline and sampling

- **Centripetal Catmull-Rom** (α = 0.5) with an analytic derivative. Uniform Catmull-Rom loops and cusps when control
  points bunch up; centripetal knots provably don't. A test reproduces the loop with α = 0 and shows it gone at 0.5.
- **Arc-length parameterisation:** a dense length table, so samples are evenly spaced in metres. Spacing then
  tightens in bends until the road turns at most 3° between samples.
- **Frames:** "level" frames by default (right = up × tangent, so zero bank means a level road over crests); a
  rotation-minimising frame (double reflection) for loops, with the closing twist spread over the lap.
- **Measured limit:** Catmull-Rom is only C1. On a circle the radius is within 0.1%, but the curvature swings ±10% at
  the control points, so curvature is smoothed (Gaussian over distance) before anything uses it.

## 2. Analysis

![Curvature and corners](trackgen/02_curvature_corners.jpg)

*Curvature heat map and detected corners (direction, turn, minimum radius, apex speed).*

- **Corners:** smoothed curvature above a threshold. Same-direction runs a short gap apart are merged (double apex),
  small kinks are dropped, and hairpins (≥150°) and chicanes are labelled.
- **Racing line:** inside the road, the line with the least bending. Each point is moved to minimise its second
  differences, then projected back onto its own cross-section and clamped. On its own this smoothing spreads too
  slowly, so it runs **coarse to fine** (48 m stations down to 3 m), a cheap multigrid. On a 90° corner the line
  bends 15%+ less than the road, and the lap is 2%+ faster than on the centre line.
- **Speed profile:** banked grip limit `v² = gR(μ + tanθ)/(1 − μ tanθ)`, then a forward pass (acceleration fading
  towards top speed) and a backward pass (braking). Starting both at the slowest point settles a closed lap in one
  pass.
- **Crossings:** a spatial hash finds where the road overlaps itself. Enough height makes it a bridge; too little is
  an error.

![Speed and racing line](trackgen/03_speed_racing_line.jpg)

*Racing line coloured by estimated speed (green fast, red slow), and braking zones (red bars) into the hairpin.*

## 3. Cross-section bands and surface physics

- Each sample has bands outward from the road edge: edge line, kerb, verge, gravel or asphalt run-off, then the
  barrier gap. They are placed from the analysis:
  - kerbs on the inside at the apex and on the outside on the exit;
  - run-off on the outside, as deep as the turn-in speed needs (∝ v²);
  - slow corners get gravel, fast corners get asphalt run-off.
- **Keeping bands from overlapping:**
  - On the inside of a bend, everything keeps within 85% of the radius.
  - Where bands from one stretch would reach another stretch, both give way and their barriers stand back to back.
- **Kerbs** have a rounded crown, `h = H(1 − cos 2πt)/2`: flat where they meet road and verge, with normals from the
  profile's slope. The collider shares the mesh, so cars feel them.
- **Surface physics without textures:** a baked `TrackSurfaceMap` finds the band under any point (nearest sample via a
  grid, then the sideways offset). The game's bridge assembly turns that into the game's own `DriveSurface` per tyre:
  asphalt, kerb, grass, gravel.

![Kerb and verge](trackgen/06_kerb_verge.jpg)

*Crowned kerb. The verge is the terrain itself, so grass runs from the kerb to the hills in one surface.*

## 4. Barriers and race data

- **Barrier types:**
  - tyre walls behind deep run-off,
  - concrete along the start straight,
  - armco on posts elsewhere.
- **Colliders:** separate from the visuals, a smooth face on the road side (cars slide along instead of snagging on
  posts or tyres) rising 3 m above what is seen.
- **Race layout:**
  - gates at the start line and every corner exit, at most 220 m apart and kept 100 m from crossings;
  - a staggered two-column grid behind the start line;
  - fall height under the lowest point;
  - the racing line as the bots' path.

  These fill the game's own `RaceTrackSet`, and `MapLinks` hands it to the race mode.

![Race layout](trackgen/04_race_layout.jpg)

*Start gate, grid slots, and grandstands. The green wire is the barrier collision strips, which rise above the visible barriers.*

![Barriers](trackgen/05_barriers.jpg)

*Tyre wall behind the hairpin's gravel trap, loose tyres to knock over, and a grandstand.*

## 5. Terrain

- **Distance field:** for every heightmap point, the nearest stretch of track, its sideways offset, the band there
  and the distance past the barrier. Each track segment stamps only the cells beside it; per row, that range comes
  from one division. This took the field from **391 ms to 182 ms** with identical output. Where two levels claim a
  cell, the lower road keeps the ground.
- **Heights:**
  - just under the road and kerbs (deep in the middle, a few centimetres at the edges, so no trough shows);
  - flush at the verge;
  - a level platform behind the barrier;
  - a smooth blend into fractal hills, never steeper than a set slope.
- **Painting:** rock on steep ground, a thin worn strip at the barrier foot, grass elsewhere.
- **Bridges:** a deck and piers wherever the road runs well above the ground. No pier is placed on the road below.

## 6. Environment and wear

- **Scatter:** a jittered grid at each rule's spacing (Poisson-like without the cost), widest spacing first. Filters:
  distance from the barrier, slope, noise patches, and **corner sightlines** (nothing tall inside a bend, so drivers
  see the exit).
- **Rocks sit in the ground, not on it.** Each prefab's footprint (how far its mesh starts above its pivot, its height
  and radius) is read from its bounds. Terrain trees only turn about the vertical, so a rock cannot lean with a slope:
  it is buried by the larger of a share of its height and the fall across its half-width (capped at 60% of its height),
  so the downhill edge touches. Rocks also prefer hillsides and gather in small clusters, at least 10 m past the barrier.
- **Trees are Unity terrain tree instances**, so they are drawn instanced with their LODs. That is 5,600 trees on the
  default track and 18,000 on the imported Grand Prix, with no GameObject per tree.
- **Grass:** two detail layers, short mown grass near the track and long rough grass in patches further out. A detail
  cell gets grass only if all four corners are bare ground, so blades never land on a kerb.
- **Trackside props:**
  - grandstands on the start straight and outside slow corners;
  - 3-2-1 brake boards before real braking zones, on the outside;
  - marshal posts.
- **Wear marks** form one ribbon mesh over a four-band atlas, with vertex alpha fading each ribbon in and out:
  - skid marks along the racing line in braking zones;
  - marbles outside the line;
  - gravel carried onto the asphalt after gravel traps;
  - tyre tracks across the verge.
- **Loose cones and tyres** are sleeping rigidbodies. They are put back at every round's countdown.

## 7. Bringing existing tracks in

`Import Race Track...` reads a modelled track's centre line from its scene file (as text; nothing is opened) and fits
control points to it:

1. Douglas-Peucker simplification.
2. A maximum spacing between points.
3. Refinement against the spline itself: wherever the fitted spline misses the original line by more than the
   tolerance, the worst original point is put back.

| Track | Original points | Control points | Max deviation | Corners |
|---|---|---|---|---|
| Anadolu Grand Prix | 532 | 142 | 0.84 m | 17 |
| Ege Sahil Yolu | 411 | 107 | 0.86 m | 15 |
| Kartal Geçidi | 547 | 154 | 0.68 m | 20 |
| İskoç Yaylaları | 561 | 163 | 0.90 m | 20 (with its bridge) |

![Imported Grand Prix](trackgen/07_imported_grandprix.jpg)

*Anadolu Grand Prix, re-dressed by the generator: 4.3 km, 29 gates, 18,000 trees, no warnings, built in 0.93 s.*

## 8. Editor tooling

- **Scene editing:** control points edited in the scene (move, width handles at the edges, a bank ring, Shift+click
  to insert on the line). While dragging, only the shape is recomputed (3.7 ms); the full build runs on release.
- **Debug views:** curvature, speed, grade and bank colouring, racing line, corner labels, brake zones, barrier line,
  race layout, frames.
- **Cross-section preview:** the bands at any distance drawn to scale, with the racing line, bank and speed. The same
  section is marked in the scene.
- **Validator:** folding inside edges, steep grades, heavy bank, overlaps, crossings too close to gates, the grid in a
  bend. Each issue has a button that frames it in the scene.
- **Seed and partial rebuilds:** one seed drives hills, forest and marks. A "Road Only" rebuild skips the terrain,
  which is the slow part.

## 9. Performance

Measured in the editor on the default layout (1,676 m). The inspector's *Performance* panel shows the same figures for
any track.

**Build time**

| Stage | Time |
|---|---|
| Spline, analysis, bands, race layout | 65 ms |
| Road mesh | 20 ms |
| Barriers | 41 ms |
| Marks and loose things | 2 ms |
| Land, trees, grass, trackside, bridges | 458 ms |
| **Total** | **≈ 590 ms** |

**Draw cost, up close**

| Part | Renderers | Material slots | Shadow casters | Triangles |
|---|---|---|---|---|
| Road (17 chunks) | 17 | 69 (was 102) | 0 (was 17) | 18,276 |
| Barriers | 41 | 41 | 41 | 133,246 near / tyre walls 2,982 far |
| Trackside | 25 | 50 | 25 | 1,014 |
| Gates | 36 | 36 | 36 | 2,064 |
| Marks and loose things | 14 | 24 | 13 | 2,218 |
| Trees | terrain instancing, 5,573 instances | | | |

**Optimisations, and the reasoning behind them**

- **Empty submeshes dropped per road chunk.** With the terrain drawing the verges, no chunk has grass, and straights
  have no gravel. Each empty submesh still cost its renderer a material slot.
- **No shadows from the road.** It is flat ground, so its shadow falls on itself. It still receives shadows from cars
  and barriers.
- **LOD on tyre walls**, which were most of the triangles. Up close every stack is drawn; further out the wall is one
  banded strip (about 3k triangles for all walls together); when tiny it is culled.
- **Static flags** (batching, occludee) on everything that never moves; loose props stay dynamic.
- **Tree instancing through the terrain** instead of prefab instances.
- **Distance field** traverses only the cells beside each segment (2.1× faster).

**Not measured yet:** frame time on target hardware with eight cars. The editor numbers above are the build's cost
and draw-call budget. A GPU and CPU capture in play mode is the next step.

## 10. Testing

74 EditMode tests cover the math and planning. Examples:

- the spline passes through its points, and its analytic derivative matches a finite difference;
- centripetal knots remove the uniform loop;
- arc-length steps are even;
- curvature on a circle sums to one full turn;
- the speed profile never exceeds the grip, acceleration or braking limits;
- the racing line runs outside-inside-outside;
- bands never fold;
- barriers are continuous all round;
- gates keep clear of crossings;
- the land never rises through the road;
- scatter respects every rule and is deterministic per seed;
- the fitted spline stays within tolerance of the imported line.

---

## Design notes

- **Standalone core, thin bridge.** The generator's assembly knows nothing about the game. The game hooks in through
  `ITrackBuildStep` components (surface physics, race setup), which live in their own assembly.
- **Data first.** Every stage outputs plain data, so tests need no scene. The scene objects are a view of that data,
  rebuilt every time.
- **Visual checks caught what tests couldn't:**
  - grass detail written in the wrong scatter mode (almost no grass);
  - single-pixel marbles invisible from a car;
  - grass blades spilling onto kerbs;
  - three separate grass surfaces reading as a seam;
  - a run-off rule that covered 83% of the lap.

  Each one was fixed and, where it could be, pinned with a test.
