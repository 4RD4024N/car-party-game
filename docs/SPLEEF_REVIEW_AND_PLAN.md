# Spleef review and development plan

Review date: 17 October 2026.

Scope: source inspection of SpleefMode, PartyModeNet, ArenaKit, PartyArt, GameMode, GameManager, BotDriver, shared/follow cameras, match audio, Playground scene values, the procedural tile source and its saved render, and PartyModeTests. No live playtest or new test execution was performed. Gameplay pacing and final in-game visual quality need playtest validation. No gameplay code was changed.

## First implementation milestone

The initial implementation now includes evenly distributed participant spawns (including sparse slots), a no-point draw for multiple timeout survivors, no early victory for an unsupported final car, and preserved floor damage during results. New rounds reset the floor and its warning deadlines.

Outer rings start warning after 35 playing seconds, with a four-second collapse warning and an eight-second interval between rings, stopping at a minimum 5×5 central footprint. These timings remain tuning candidates; the original 25×25 board is retained. Warning urgency uses replicated server-clock deadlines and an amber/orange pulse rather than returning to a visually safe state between flashes. The inspector accepts smaller boards for subsequent playtests.

Validation: all 10 selected PlayMode tests passed in an isolated Unity 6000.3.10f1 project copy: eight focused regressions in `Assets/_Game/Tests/PlayMode/SpleefModeTests.cs`, the existing Spleef trail-collapse test, and the Number Floor regression for the shared networking code. Live visual review, real host/client latency validation, gap-aware bot routing, and arena-size comparisons remain follow-up work. The findings below describe the reviewed baseline rather than claiming every item has been implemented.

## Visual feedback package

Implemented after the user deferred bot work: warning overlays preserve the original blue surface, white bevel and palette material. An amber/red perimeter and growing cracks communicate urgency during the final two seconds. On replicated Gone, collision is disabled immediately while the existing slab falls and tilts for up to 0.75 seconds, then hides. Newly loaded gone tiles do not replay the effect. New rounds restore position, rotation, collision and warning visibility. Nearby warnings/collapses reuse spatial clank/crunch sounds, with distance and rate limits during bulk ring collapse. Warning overlays are created on demand and share one material; no physics debris is spawned.

Validated manually in the already-open Unity editor at `/Users/barankoca/car-party-game`: entered Solo, selected Spleef, observed warnings, falling tiles, elimination/result screens and subsequent round reset. The shader compiled and rendered on Metal. Audio triggers are implemented; no captured audio listening assessment was performed. The Console showed a Netcode SceneEventProgress.SetAsyncOperation NullReferenceException on leaving Play. Fixed 19 October 2026: the shutdown despawned every car, GameManager.OnPlayerDespawned took that for players leaving mid-match and returned to the lobby, which asked NGO to load the lobby scene while Play was being left (Unity returns no AsyncOperation then). GameManager now ignores despawns and starts no scene event while the session is ending; `PartyModeTests.LeavingMidMatch_StartsNoSceneEvent` covers it. No new batch-mode test environment was used for this package.

Bot route/driver changes are deferred and excluded from this package. Their draft is preserved separately; BotGoal, BotDriver and the Spleef bot implementation remain at the first package's committed behavior.

## Direction

Keep the central promise: **cut off your friends' escape routes while keeping an escape route for yourself.** Steering, braking, drifting and collisions should create the memorable moments. Build one strong single-floor version before adding powers, multiple layers or random hazards.

The current implementation is a functional rules prototype. Its strongest foundations are a simple rule, authoritative shared floor state, replaceable visual assets, integrated elimination/spectating, and one existing collapse regression test. Its largest risks are low encounter density, weak endgame pressure, incomplete bot safety and insufficiently informative collapse feedback.

## Findings

### P0: scoring contradicts the stated rule

SpleefMode.IsRoundOver ends at the 150-second limit. EndRound returns every remaining player; GameManager awards each one a point. Consequently multiple survivors all score, despite the instruction saying the last remaining car wins.

Recommendation: preserve a single-winner competitive rule. Introduce a clearly announced sudden-death phase before the hard deadline. At the hard deadline, multiple survivors draw without points. Keep lone-player practice behavior explicitly separate. Define simultaneous elimination behavior, including two unsupported cars falling toward the elimination threshold; do not accidentally let frame/list order select the winner.

### P0: spawn distribution is uneven

GetSpawnPose divides the ring into at least eight positions. With four consecutive slots 0–3, players occupy 0°, 45°, 90° and 135° before snapping to cells. This gives unequal immediate neighbors and starting space.

Recommendation: assign evenly spaced positions from the current round's ordered participants, supporting sparse slot IDs. Verify unique snapped cells, equal edge clearance and comparable initial escape options. Retain the inward-facing start for immediate interaction, then test it against tangential starts.

### P1: the board permits avoidance without an escalation system

The scene uses 25×25 tiles at 8 metres each: 625 tiles and a 200×200-metre board. Anti-camping limits sitting on one tile; it does not prevent players touring separate fresh areas. There is no scheduled contraction or other endgame pressure.

Recommendation: compare smaller playable footprints using the existing cell size before changing vehicle feel. Try 13×13, 17×17 and the current 25×25 with two and four players. These are experiment values, not validated balance. The current Min(25) inspector constraint must be revised for these trials. Reserve enough space for the least agile vehicle to turn. Once footprint is chosen, test an announced outer-ring collapse starting around 30–40 seconds, repeating around every 8–12 seconds. Tune to actual round data; do not commit all those timings at once.

### P1: solid destinations do not make safe bot routes

PickSolid checks randomly sampled destination tiles, but not the traversed corridor. Spleef supplies no navigation graph, and BotDriver's obstacle rays detect walls rather than absent ground. The fallback target is the arena center even when that cell is gone. Bots drive at a requested 12 m/s regardless of route risk.

Recommendation: use the live grid for route planning. Start with neighboring reachable tiles and short steering-feasible paths. Reject gaps, account for warning deadlines and travel time, discourage tight turns near edges, and select a reachable local fallback. Replan after relevant tile changes. Add aggression/personality only after baseline survival works.

### P1: collapse timing lacks a shared presentation clock

PartyModeNet replicates a cell byte, but no per-tile collapse deadline. Spleef uses host Time.time for destruction and each machine's Time.time for a global warning flash. Warnings therefore show a state, not reliable progress toward disappearance. Remote cars are observed by the host through replicated positions while their physics are owner-simulated, so perceived trail position and local floor loss need latency testing.

Recommendation: represent collapse deadlines in server time with a round/reset generation. Derive visual/audio progress from that clock. Specify handling for late updates and state resets. This improves presentation consistency but does not alone solve differences in observed vehicle positions; validate those separately before considering broader authority changes.

### P1: tile activation semantics need an explicit decision

CellAt reads the vehicle transform's horizontal position. It does not test wheel contact, vehicle footprint, or swept movement between received positions. A car can project onto tiles while airborne, or skip intermediate tiles when its observed position advances several cells.

Recommendation: write down whether the rule follows the car's center or tire contact, and whether jumping should spare tiles. Keep the chosen rule consistent across fast movement, reversing, seams, shared occupancy and airborne motion. If grounded traversal should affect every crossed tile, use bounded swept grid traversal with appropriate contact/height checks and teleport exclusion.

### P2: presentation and result flow undersell the mechanic

The tile render has a useful beveled silhouette, cool upper face, light border and dark underside. Runtime warning replaces the model's palette material with a flat orange material, losing its surface color hierarchy. Gone tiles are disabled instantly, with no Spleef-specific collapse sound or falling fragment. EndRound restores the entire floor immediately, reducing the visual evidence of the final struggle.

Recommendation: preserve the palette and overlay damage/emission or a dedicated state mask. Keep the destroyed floor visible through the result beat, then restore it before spawning the next round. Decorative falling pieces must lose gameplay collision at the authoritative collapse time and use pooled, bounded effects.

### P2: performance should be measured before restructuring

There are 625 tile objects/colliders plus model instances, a full tile scan every Update, repeated warning material assignments and per-tick ToList allocations. Materials from ArenaKit.Lit are cached; this is not a new-material-per-tile-per-frame bug.

Recommendation: profile map creation, reset, steady play and a large simultaneous collapse on target hardware. Then replace list-copy hot paths and redundant presentation updates where measurements justify it. Keep ordinary box colliders. Do not introduce an ECS rewrite or complex rendering architecture without a measured bottleneck.

## Art direction: a collapsing sky game-show arena

Use the existing angular, flat-color party-game style. Make the floor feel like modular breakaway panels suspended above a clearly separated abyss. Retain cool blue/cyan safe surfaces, light edge bevels and dark undersides. The current tile suggests an engineered panel more than natural ice; build on that unless playtesting establishes a reason to change theme.

The visual priority is: own car and nearby opponents, safe route versus hole, time left on a failing tile, arena atmosphere. Keep the playable surface quiet. Put event branding, suspended structures and a few large landmark shapes outside the driving envelope. Test the cool floor against the existing bright sky and warm lighting; strong edge and hole contrast matter more than extra detail.

Tile feedback sequence:

1. Solid: calm surface and readable seams.
2. Warning onset: sharp activation sound, amber edge and a non-color damage cue.
3. Approaching collapse: progressively stronger cracks/segmented countdown and restrained motion. Avoid a board-wide strobe; tiles should communicate their own urgency.
4. Collapse: local snap/clunk, a brief dust/chip effect and a falling visual slab; collision removal stays authoritative.
5. Hole: empty, unmistakable negative space with sufficient contrast from background scenery.

Use a more elevated, forward-looking chase preset to expose several route choices. Compare with existing Far and Overview modes in actual play before fixing the angle. Avoid large shakes and bloom that hide holes. Keep the alive counter prominent, announce sudden death, and let eliminated players follow the final duel with the existing spectator controls.

## Delivery sequence and acceptance gates

| Stage | Work | Gate before advancing |
|---|---|---|
| 1. Rules and fairness | Specify timeout/draw and simultaneous-fall outcomes; fix spawn distribution; decide tile contact semantics; add focused regression coverage. | Two/four-player and sparse-slot starts are fair; timeout, disconnect and simultaneous-fall cases resolve according to the written rule. |
| 2. Pacing prototype | Expose arena settings; compare footprints and turning room; prototype warned ring contraction; assess car-model advantages. | Human playtests show deliberate cutoffs and recoveries; a provisional median round target is 45–90 seconds, with few hard-timeout draws and tolerable spectator waits. |
| 3. Multiplayer and bots | Shared tile deadlines/reset generation; latency tests; gap-aware routes, turn-aware speeds and safe fallback. | Two processes agree on cell lifecycle and outcomes; warning time stays usable under the tested latency/jitter conditions; bots do not routinely choose routes through obvious gaps. |
| 4. Art and camera | One production-quality tile state sequence, readable camera preset, restrained arena landmarks, spatial audio and result beat. | First-time players can identify safe/warning/gone states and explain their elimination; holes remain readable at target resolution, with color vision checks. |
| 5. Release validation | Profile/reset stress tests, repeated-round and mode-transition checks, full-car-roster playtests and final tuning. | Meets the project's chosen frame-time budget; no stale tiles/effects across rounds; no unresolved scoring or network regressions. |

Suggested tuning matrix: two/four humans, one human with bots, most/least agile car, keyboard/controller, follow/far/overview camera, host/client, representative latency and jitter. Run short paired comparisons rather than a full factorial matrix initially.

Record round duration, first-elimination time, wait after elimination, timeout/draw rate, distance between survivors, remaining floor at end, cause of death, car model and bot/human status. Ask whether players understood why they fell and whether they intentionally blocked someone. These measures decide whether an adjustment improves the mode.

Expand the existing Spleef_CellLeftBehindFalls test with camping's 3-second warning plus 2-second collapse, no deadline extension on re-entry, shared occupancy, spawn distribution, traversal/airborne semantics, scoring, simultaneous falls, disconnects, reset and host/client state agreement. Keep visual and fun assessments in playtests rather than asserting them through implementation-mirroring unit tests.

Defer weapons, jumps, multiple floors, random tile types and additional environments until the single-floor version passes the pacing and readability gates. The first implementation milestone should be fair spawns and explicit scoring, followed immediately by an arena-size playtest.

## Package delivery workflow

Use the already-open Unity project at `/Users/barankoca/car-party-game`, on branch `codex/spleef-live`. Preserve unrelated scene and asset changes in that checkout; stage only this package's reviewed files. Do not open a separate Unity project for validation. The starting upstream commit is `4d73a08b92bed2ff45cc4ffcd1a3f16c2af5270e`; `origin/main` was fetched and matched that commit when this branch was prepared.

1. Package 1: spawn fairness, scoring, shrinking floor, shared warning deadlines and regression tests.
2. Package 2: tile warning overlays, cosmetic falling slabs and local collapse audio; visually checked in the open editor.
3. Deferred: gap-aware bot routes, safe fallback targets and tests for changing floor states. Camera readability remains a separate polish task.
4. Package 3: player-count arena sizing and per-ring preview/countdown. Higher camera remains deferred at the user’s request; handling-profile pacing trials still need human playtests.
5. Package 5: real host/client timing checks, repeated-round validation and final integration.

Commit each package separately after its relevant checks pass. Stage explicit paths or reviewed hunks; do not include unrelated scene, palette, model or generated meta changes. Hold pushes and main-branch integration until the development series is ready. Before any eventual push, fetch origin again, inspect new commits and overlapping file changes (especially PartyModeNet and README), integrate required upstream changes in this worktree, and rerun affected checks. Never force-push to overwrite another developer's work.


## Package 3: compact arenas and readable contraction

The host now selects the arena before spawning: 1–4 players use 13×13 (104 m), 5–8 use 17×17 (136 m), 9–12 use 21×21, and larger rosters use 25×25. The existing inspector width caps these presets, rounded down to an odd width. Cell size, driving controls, camera and bot behaviour are unchanged. This is initial tuning, not a measured human-playtest result.

The selected width stays fixed throughout a round. Clients derive the width from the host’s replicated cell count, rather than their local roster. Geometry, spawn positions, collision lookup and shrinking rings share that width. Rebuilding disables the old root immediately so its colliders cannot overlap the replacement until deferred destruction.

Every upcoming ring gets a dashed amber preview during the three seconds before contraction starts. Preview tiles remain solid and do not start warning sounds or collapse deadlines. Actual warning tiles retain their continuous edge/crack feedback. The HUD reports the current ring’s collapse countdown during its warning window, then the next contraction countdown; the last ring finishes its warning before “SON ALAN” appears. Central warnings now precede every ring, not just the first.

Validation is performed in the already-open editor. The Spleef regressions include compact-floor bounds, replicated cell count, unchanged fair spawns and a harmless preview / collapse HUD transition. Real separate-client synchronization and human pacing comparisons remain pending.

Validation result: all 10 Spleef PlayMode tests passed in the running Unity editor (2026-10-18 local time), including the two new compact-arena and contraction-HUD regressions. Result XML: `/tmp/spleef-package3-results.xml`. Compilation completed without C# errors. The existing chase-camera view and four-car start were observed during the run. Dashed-ring appearance still needs a manual playtest: screenshot access worked, but coordinate clicks returned Computer Use `noWindowsAvailable`, so the contraction preview was not visually approved in this session. A temporary editor-only test launcher was removed after the run and is excluded from the package.


## Package 4: suspended arena scenery

Added a static dark-steel frame 12 m beyond the playable edge and 5 m below the panels, four corner towers with cyan strips / gold beacons, inward-facing mode and sector signs, and a low service-deck outline 58 m beneath the arena. Existing panels and the dark abyss remain intact. The sign silhouettes and corner markers give the arena an identity from the existing chase camera without adding obstacles to the floor.

All decorative primitives immediately disable their colliders before deferred destruction. Decoration casts no shadows onto the driving surface. Light strips use one owned unlit material and per-renderer colors; there are no additional real-time lights, particles or per-frame scenery animation. Scenery shares the arena root and is rebuilt/removed alongside the selected floor width. The material is disposed with the map. Camera and bot code are unchanged.

Validated in the already-open Unity editor, in a live four-car Spleef round: signs and towers rendered from the existing Follow camera; scenery reported zero enabled colliders and zero unsupported shaders. Compilation passed. The temporary local preview driver was removed after leaving Play mode and is excluded from the commit. This was a presentation/collision smoke check; the ten previously passing rule regressions were not rerun because gameplay rules did not change. Separate-client rendering, target-device profiling, larger-room framing and a fall-through-hole review remain release checks.


## Package 5: bold warnings and moving panels

Warning/preview borders are substantially wider (6–7.5% of overlay width versus 1.4–2.4%), with dark outer contours for contrast on the bright blue panels. Crack strokes grow to 2% UV width, with a wider dark outline, and warning tiles receive a restrained warm surface tint. Preview dashes are larger and more opaque. The overlay footprint grows from 84% to 90% of the tile.

Tile art now lives in a separate, world-sized visual transform alongside the stationary collision root. During warning it jitters and tilts, intensifies over the final two seconds, and sinks about 25 cm. Gone disables collision immediately; the art continues down with acceleration and rotation for 0.9 seconds before disappearing. Reset restores both visual pose and collision. The original art materials remain intact; a primitive fallback still renders without the model. The arena owns and removes the new visual roots with the map.

A focused PlayMode regression covers warning sink with unchanged collision position, collider shutdown at Gone, visible fall, hidden slab and the next-round reset. The existing editor was used for the live warning preview; no separate Unity project was opened.

Validation result (2026-10-18): 11/11 Spleef PlayMode tests passed in the open editor, including the new warning-motion / collision / falling / reset regression. Result XML: `/tmp/spleef-feedback-results.xml`. Thick outlined borders were visually checked in the existing Follow camera. C# and warning-shader compilation had no errors. Temporary editor preview/test launchers were removed after use. Separate-client timing and target-device profiling remain pending.
