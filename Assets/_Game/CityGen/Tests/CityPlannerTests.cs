using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace CarParty.Cities.Tests
{
    public class CityPlannerTests
    {
        const string Path = "Assets/_Game/CityGen/Cities/City_Kiyi.asset";

        static CityDefinition With(int seed)
        {
            var source = AssetDatabase.LoadAssetAtPath<CityDefinition>(Path);
            Assert.NotNull(source, Path);
            var city = UnityEngine.Object.Instantiate(source);
            city.seed = seed;
            return city;
        }

        /// <summary>A component that shares its file with another one is saved as an empty slot: the gate then never opens and nothing says so.</summary>
        [Test]
        public void StreetPropsKeepTheirScripts()
        {
            var paths = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/CityGen/Props" }).Select(AssetDatabase.GUIDToAssetPath).ToList();
            Assert.IsNotEmpty(paths);
            var bad = paths.Where(p => AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(p).GetComponentsInChildren<UnityEngine.Transform>(true)
                .Any(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0)).ToList();
            Assert.IsEmpty(bad, string.Join("\n", bad));
            foreach (var (prefab, script) in new[] { ("CityGate", "CityGate"), ("CityGate", "CityKnockable"), ("CitySignal", "CitySignal"), ("CityBeacon", "CityBlink"),
                         ("CityWorkSign", "CityBlink"), ("CityLamp", "TrackFloodlight"), ("CityLampDouble", "TrackFloodlight"),
                         ("CityLamp", "CityPole"), ("CityLampDouble", "CityPole"), ("CitySignal", "CityPole") })
                Assert.IsTrue(AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>($"Assets/_Game/CityGen/Props/{prefab}.prefab")
                    .GetComponentsInChildren<UnityEngine.MonoBehaviour>(true).Any(c => c && c.GetType().Name == script), $"{prefab}: {script}");
        }

        /// <summary>Green paint is not lawn, glass is see-through and lamps shine: every cut-out part of a model has its own material.</summary>
        [Test]
        public void ModelsHaveAMaterialForEveryPart()
        {
            var kit = With(1).kit;
            Assert.AreEqual(0f, kit.paint.GetFloat("_Grass"), "the models' palette draws grass");
            Assert.Greater(kit.palette.GetFloat("_Grass"), 0f, "the ground's palette lost its grass");
            Assert.IsTrue(kit.pane && kit.lamp && kit.rock, "glass, lamp or rock material missing");
            foreach (var thing in kit.things.Where(t => t.mesh))
            {
                Assert.AreEqual(thing.mesh.subMeshCount, thing.materials.Length, thing.kind.ToString());
                Assert.IsTrue(thing.materials.All(m => m), thing.kind.ToString());
            }
            foreach (var kind in new[] { PropKind.Lanterns, PropKind.Kiosk, PropKind.BusStop }) CollectionAssert.Contains(kit.Find(kind).materials, kit.lamp, kind.ToString());
            CollectionAssert.Contains(kit.Find(PropKind.BusStop).materials, kit.pane);
            foreach (var kind in new[] { PropKind.Booth, PropKind.Excavator })
                CollectionAssert.Contains(kit.Find(kind).model.GetComponentInChildren<UnityEngine.MeshRenderer>().sharedMaterials, kit.pane, kind.ToString());
        }

        [Test]
        public void EverySeedIsWholeAndHasNoProblems()
        {
            var bad = Enumerable.Range(1, 30).Select(seed => (seed, plan: CityPlanner.Plan(With(seed)))).Where(x => x.plan.problems.Count > 0)
                .Select(x => $"seed {x.seed}: {string.Join("; ", x.plan.problems.Take(4))}").ToList();
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void SameSeedSameCity()
        {
            Assert.AreEqual(CityPlanner.Plan(With(5)).Hash(), CityPlanner.Plan(With(5)).Hash());
            Assert.AreNotEqual(CityPlanner.Plan(With(5)).Hash(), CityPlanner.Plan(With(6)).Hash());
        }

        [Test]
        public void HirsizPolisFindsItsPlacesOnEverySeed()
        {
            var bad = Enumerable.Range(1, 30).Select(seed => (seed, cops: new CityCopsPlan(CityPlanner.Plan(With(seed), false), seed))).Where(x => x.cops.problems.Count > 0)
                .Select(x => $"seed {x.seed}: {string.Join("; ", x.cops.problems.Take(4))}").ToList();
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void KerbsKeepTheStreetsWidth()
        {
            foreach (int seed in new[] { 1, 7, 16 })
            {
                var plan = CityPlanner.Plan(With(seed));
                foreach (var block in plan.blocks.Where(b => !b.outside))
                    foreach (var p in block.kerb)
                        foreach (var road in plan.roads.Where(r => RoadSizes.Drivable(r.kind)))
                            Assert.Greater(CityGeometry.Distance(p, road.line), road.Half - 0.45f, $"seed {seed}: kerb at {p} on a {road.kind}");
            }
        }

        [Test]
        public void NoTreeStandsInTheRoad()
        {
            foreach (int seed in new[] { 4, 16, 23 })
            {
                var plan = CityPlanner.Plan(With(seed), false);
                foreach (var tree in plan.props.Where(p => p.kind is PropKind.Tree or PropKind.StreetTree))
                    Assert.IsTrue(plan.blocks.Any(b => b.kerb.Count > 2 && CityGeometry.Inside(b.kerb, tree.at)), $"seed {seed}: tree at {tree.at} is not on a block");
            }
        }

        [Test]
        public void GroundFacesUpAndCoversTheBlocks()
        {
            var plan = CityPlanner.Plan(With(16));
            foreach (var block in plan.blocks.Where(b => b.kerb.Count > 2))
            {
                var t = CityGeometry.Triangulate(block.kerb);
                float area = 0f;
                for (int i = 0; i < t.Count; i += 3)
                    area += CityGeometry.Cross(block.kerb[t[i + 1]] - block.kerb[t[i]], block.kerb[t[i + 2]] - block.kerb[t[i]]) * 0.5f;
                Assert.AreEqual(CityGeometry.Area(block.kerb), area, 0.5f);
            }
        }

        [Test]
        public void CrossingsRunFromPavementToPavement()
        {
            foreach (int seed in new[] { 1, 7, 16, 23 })
            {
                var plan = CityPlanner.Plan(With(seed), false);
                Assert.Greater(plan.crosswalks.Count, 20, $"seed {seed}");
                foreach (var walk in plan.crosswalks)
                {
                    var side = CityGeometry.Left(walk.toward) * (plan.roads[walk.road].Half + 0.5f);
                    Assert.IsTrue(plan.OnBlock(walk.at + side) && plan.OnBlock(walk.at - side), $"seed {seed}: crossing at {walk.at} ends on the road");
                    Assert.IsFalse(plan.OnBlock(walk.at), $"seed {seed}: crossing at {walk.at} is not on a road");
                }
            }
        }

        [Test]
        public void LightsAndSignsStandOnThePavementNotInAWayIn()
        {
            foreach (int seed in new[] { 1, 7, 16, 23 })
            {
                var plan = CityPlanner.Plan(With(seed), false);
                Assert.IsTrue(plan.props.Any(p => p.kind == PropKind.Signal), $"seed {seed}: no lights");
                foreach (var post in plan.props.Where(p => p.kind is PropKind.Signal or PropKind.StopSign))
                    Assert.IsTrue(plan.OnBlock(post.at), $"seed {seed}: {post.kind} at {post.at} stands on the road");
                foreach (var thing in plan.props.Where(p => p.kind is PropKind.Lamp or PropKind.StreetTree or PropKind.Bench or PropKind.BusStop))
                    foreach (var way in plan.driveways)
                        Assert.Greater(CityGeometry.Distance(thing.at, way.from, way.to), way.width * 0.5f, $"seed {seed}: {thing.kind} in the way in at {way.to}");
            }
        }

        [Test]
        public void CarParksHaveStallsGatesAndAFenceWithWaysThrough()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                var plan = CityPlanner.Plan(With(seed), false);
                var lots = plan.blocks.Where(b => !b.outside && b.kind == BlockKind.CarPark).ToList();
                Assert.IsNotEmpty(lots, $"seed {seed}");
                foreach (var lot in lots)
                {
                    Assert.AreEqual(3, plan.props.Count(p => p.kind == PropKind.Gate && CityGeometry.Inside(lot.plot, p.at)), $"seed {seed}: gates");
                    Assert.Greater(plan.stalls.Count(s => CityGeometry.Inside(lot.plot, s.at)), 3, $"seed {seed}: stalls of the lot at {CityGeometry.Centroid(lot.plot)}");
                }
                foreach (var way in plan.driveways)
                    Assert.IsFalse(plan.fences.Any(f => CityGeometry.Distance((way.from + way.to) * 0.5f, f.from, f.to) < 0.5f), $"seed {seed}: a fence shuts the way in at {way.to}");
            }
        }

        /// <summary>Each side starts side by side on level ground, nothing before it out to the street.</summary>
        [Test]
        public void BothSidesStartSideBySideWithAClearWayOut()
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                var plan = CityPlanner.Plan(With(seed), false);
                var cops = new CityCopsPlan(plan, seed);
                Assert.AreEqual(CityCopsPlan.Starts, plan.stalls.Count(s => s.side == CitySide.Police), $"seed {seed}: police stalls");
                Assert.GreaterOrEqual(plan.stalls.Count(s => s.side == CitySide.Robbers), 5, $"seed {seed}: robbers' stalls");
                foreach (var starts in new[] { cops.police, cops.robbers })
                {
                    Assert.AreEqual(CityCopsPlan.Starts, starts.Count, $"seed {seed}");
                    foreach (var a in starts)
                        foreach (var b in starts.Where(o => o.at != a.at))
                        {
                            var apart = b.at - a.at;
                            Assert.IsFalse(UnityEngine.Mathf.Abs(UnityEngine.Vector2.Dot(apart, CityGeometry.Left(a.front))) < 2.4f && UnityEngine.Mathf.Abs(UnityEngine.Vector2.Dot(apart, a.front)) < 11f,
                                $"seed {seed}: {b.at} starts behind {a.at}");
                        }
                }
                foreach (var stall in plan.stalls.Where(s => s.side != CitySide.None))
                {
                    Assert.Less(UnityEngine.Mathf.Abs(plan.Height(stall.at + stall.front * 6f) - plan.Height(stall.at)), 0.15f, $"seed {seed}: the yard slopes at {stall.at}");
                    for (float d = 0f; d < 8f; d += 1f)
                    {
                        var p = stall.at + stall.front * d;
                        Assert.IsFalse(plan.fences.Any(f => CityGeometry.Distance(p, f.from, f.to) < 1f) || plan.walls.Any(w => CityGeometry.Distance(p, w.from, w.to) < 1f)
                            || plan.props.Any(o => o.kind is not PropKind.Lanterns && UnityEngine.Vector2.Distance(o.at, p) < 1.2f) || plan.parked.Any(c => UnityEngine.Vector2.Distance(c.at, p) < 2.2f && CityGeometry.Inside(plan.blocks.Find(b => CityGeometry.Inside(b.plot, stall.at)).plot, c.at)),
                            $"seed {seed}: something before the stall at {stall.at}, {d} m on");
                    }
                }
            }
        }

        /// <summary>The fountain is as round to run into as it looks, and a site's ground is earth and not paint.</summary>
        [Test]
        public void FountainAndSiteAreWhatTheyLook()
        {
            var kit = With(16).kit;
            foreach (var kind in new[] { PropKind.Fountain, PropKind.Sand, PropKind.Spoil })
            {
                var thing = kit.Find(kind);
                Assert.IsTrue(thing != null && thing.model && thing.solid == UnityEngine.Vector3.zero, $"{kind}: no box round a round thing");
                var solids = thing.model.GetComponentsInChildren<UnityEngine.MeshCollider>();
                Assert.IsNotEmpty(solids, kind.ToString());
                var drawn = thing.model.GetComponentInChildren<UnityEngine.MeshFilter>().sharedMesh.bounds;
                foreach (var solid in solids)
                {
                    Assert.IsTrue(solid.convex && solid.sharedMesh, kind.ToString());
                    foreach (var v in solid.sharedMesh.vertices) Assert.LessOrEqual(new UnityEngine.Vector2(v.x, v.z).magnitude, drawn.extents.x + 0.02f, $"{kind}: runs into air");
                }
            }
            Assert.IsTrue(kit.site && kit.sand && kit.marble && kit.fountain, "the kit's materials for sites and fountains");
            var plan = CityPlanner.Plan(With(16), false);
            var site = CityMeshBuilder.Build(plan).Where(p => p.name.StartsWith("Site_")).ToList();
            Assert.IsNotEmpty(site);
            foreach (var piece in site) Assert.IsTrue(piece.look == CityLook.Site && piece.ground == CityGround.Dirt && piece.road.Count == piece.vertices.Count, piece.name);
            foreach (var prop in plan.props.Where(p => p.kind is PropKind.Bricks or PropKind.Pipes or PropKind.Spoil))
                Assert.IsTrue(plan.tracks.All(t => CityGeometry.Distance(prop.at, t.from, t.to) > 2.5f), $"{prop.kind} in the way through the site");
        }

        [Test]
        public void GardensHaveGatesPathsAndPlanting()
        {
            foreach (int seed in new[] { 1, 7, 16, 23 })
            {
                var plan = CityPlanner.Plan(With(seed), false);
                Assert.Greater(plan.beds.Count, 10, $"seed {seed}: beds");
                Assert.AreEqual(plan.walks.Count, plan.props.Count(p => p.kind == PropKind.GardenGate), $"seed {seed}: a path without its gate");
                foreach (var walk in plan.walks)
                    Assert.IsFalse(plan.walls.Any(w => w.solid > 0f && CityGeometry.Distance((walk.from + walk.to) * 0.5f, w.from, w.to) < 0.4f), $"seed {seed}: an edge across the path at {walk.to}");
            }
        }

        [Test]
        public void TheParksEarthRoadIsClear()
        {
            foreach (int seed in new[] { 1, 7, 16, 23 })
            {
                var plan = CityPlanner.Plan(With(seed), false);
                var tracks = plan.roads.Where(r => r.kind == RoadKind.Promenade).ToList();
                Assert.IsNotEmpty(tracks, $"seed {seed}");
                Assert.IsNotEmpty(plan.trails, $"seed {seed}: trails");
                foreach (var thing in plan.props.Where(p => p.kind is PropKind.StreetTree or PropKind.Tree or PropKind.Bench or PropKind.Boulder or PropKind.Parasol or PropKind.Bin))
                    foreach (var road in tracks)
                        Assert.Greater(CityGeometry.Distance(thing.at, road.line), road.Half, $"seed {seed}: {thing.kind} at {thing.at} on the earth road");
                foreach (var tree in plan.props.Where(p => p.kind is PropKind.StreetTree or PropKind.Tree))
                    foreach (var trail in plan.trails)
                        Assert.Greater(CityGeometry.Distance(tree.at, trail.line), trail.half, $"seed {seed}: a tree on the path at {tree.at}");
                foreach (var post in plan.props.Where(p => p.kind == PropKind.Bollard))
                    Assert.IsTrue(plan.OnBlock(post.at), $"seed {seed}: bollard at {post.at} on the road");
            }
        }

        /// <summary>The pavement runs on along the park's earth road, with a bench every few steps all round the park, none in a car's way.</summary>
        [Test]
        public void TheParkHasPavementAndBenchesAllRound([Values(1, 7, 16, 23)] int seed)
        {
            var plan = CityPlanner.Plan(With(seed), false);
            var bad = new System.Collections.Generic.List<string>();
            foreach (var road in plan.roads.Where(r => r.kind == RoadKind.Promenade))
                foreach (float side in new[] { -1f, 1f })
                    for (float s = 22f; s < road.Length - 22f; s += 3f)
                    {
                        var at = CityGeometry.At(road.line, s, out var dir);
                        var p = at + CityGeometry.Left(dir) * (side * (road.Half + 1.2f));
                        if (plan.blocks.Any(b => b.plot.Count > 2 && CityGeometry.Inside(b.plot, p)) || !plan.OnBlock(p)) bad.Add($"no pavement at {p}");
                    }
            Assert.IsEmpty(bad, string.Join("\n", bad.Take(12)));
            var benches = plan.props.Where(p => p.kind == PropKind.Bench).ToList();
            foreach (var block in plan.blocks.Where(b => !b.outside && b.kind == BlockKind.Shore))
            {
                var near = benches.Where(b => CityGeometry.Distance(b.at, block.plot, true) < 5f).ToList();
                float length = 0f;
                for (int i = 0; i < block.plot.Count; i++) length += UnityEngine.Vector2.Distance(block.plot[i], block.plot[(i + 1) % block.plot.Count]);
                Assert.Greater(near.Count, length / 20f, $"seed {seed}: benches round {length:0} m of park");
            }
            foreach (var bench in benches)
            {
                foreach (var road in plan.roads.Where(r => RoadSizes.Drivable(r.kind))) Assert.Greater(CityGeometry.Distance(bench.at, road.line), road.Half + 0.3f, $"seed {seed}: bench at {bench.at} on a {road.kind}");
                foreach (var other in plan.props.Where(o => o.kind is PropKind.Bench or PropKind.BusStop or PropKind.Planter or PropKind.Simit && o.at != bench.at))
                    Assert.Greater(UnityEngine.Vector2.Distance(other.at, bench.at), 1.5f, $"seed {seed}: bench at {bench.at} in a {other.kind}");
            }
        }

        [Test]
        public void StoneAndEarthKnowTheirRoad()
        {
            var pieces = CityMeshBuilder.Build(CityPlanner.Plan(With(16), false));
            foreach (var look in new[] { CityLook.Setts, CityLook.Earth, CityLook.Ways }) Assert.IsTrue(pieces.Any(p => p.look == look), look.ToString());
            foreach (var piece in pieces.Where(p => p.look != CityLook.Palette))
            {
                Assert.AreEqual(piece.vertices.Count, piece.road.Count, piece.name);
                Assert.AreEqual(piece.vertices.Count, piece.colours.Count, piece.name);
            }
            var kit = AssetDatabase.LoadAssetAtPath<CityDefinition>(Path).kit;
            Assert.IsTrue(kit.setts && kit.earth && kit.ways, "the kit's materials for stone streets, earth and ways in");
        }

        /// <summary>A hollow outline cut by a square used to leave a green sliver on the road beside it.</summary>
        [Test]
        public void ACutOutlineCoversNothingOutsideItself()
        {
            var outline = new System.Collections.Generic.List<UnityEngine.Vector2> { new(-0.7f, -3f), new(0.3f, 0f), new(-0.16f, 1.4f), new(-1.6f, 6f), new(-9f, 6f), new(-9f, -3f) };
            var part = CityGeometry.ClipToRect(outline, new UnityEngine.Rect(0f, 0f, 4f, 4f));
            var t = CityGeometry.Triangulate(part);
            float area = 0f;
            for (int i = 0; i < t.Count; i += 3)
                area += UnityEngine.Mathf.Abs(CityGeometry.Cross(part[t[i + 1]] - part[t[i]], part[t[i + 2]] - part[t[i]])) * 0.5f;
            Assert.AreEqual(CityGeometry.Area(part), area, 1e-3f);
            Assert.Less(area, 0.2f);
        }

        [Test]
        public void KerbsAreRampsACarRollsUp()
        {
            var plan = CityPlanner.Plan(With(16), false);
            var pieces = CityMeshBuilder.Build(plan);
            var ramps = pieces.Where(p => p.unseen).ToList();
            Assert.IsNotEmpty(ramps);
            var bad = new System.Collections.Generic.List<string>();
            foreach (var piece in ramps)
            {
                Assert.IsTrue(piece.collider);
                for (int i = 0; i < piece.triangles.Count; i += 3)
                {
                    var a = piece.vertices[piece.triangles[i]];
                    var (e, f) = (piece.vertices[piece.triangles[i + 1]] - a, piece.vertices[piece.triangles[i + 2]] - a);
                    var normal = UnityEngine.Vector3.Cross(e, f);
                    // a sliver lower than 2 cm is no step, however it faces
                    if (normal.magnitude < 0.02f * UnityEngine.Mathf.Max(e.magnitude, f.magnitude, (f - e).magnitude)) continue;
                    // (a flat piece facing down is the ground's cutting into cells: another lies over it)
                    if (UnityEngine.Mathf.Abs(normal.normalized.y) < 0.82f) bad.Add($"{piece.name} at {a}: {normal.normalized.y:0.00}, {normal.magnitude * 0.5f:0.000} m2, edges {e.magnitude:0.00} {f.magnitude:0.00} {(f - e).magnitude:0.00}");
                }
            }
            Assert.IsEmpty(bad, "faces steeper than a ramp:\n" + string.Join("\n", bad.Take(12)));
            Assert.IsFalse(pieces.Any(p => p.collider && !p.unseen && p.name.StartsWith("Pavement")), "the drawn kerb is not driven on");
        }

        /// <summary>The sea park's grass hung over the street at a corner: its plot was rounded tighter than the kerb round it.</summary>
        [Test]
        public void NoPlotReachesPastItsKerb([NUnit.Framework.Range(1, 30)] int seed)
        {
            var bad = new System.Collections.Generic.List<string>();
            foreach (var block in CityPlanner.Plan(With(seed), false).blocks.Where(b => b.plot.Count > 2 && b.kerb.Count > 2))
                foreach (var p in block.plot)
                    if (!CityGeometry.Inside(block.kerb, p) || CityGeometry.Distance(p, block.kerb, true) < 0.1f)
                        bad.Add($"{block.kind} at {p}: {(CityGeometry.Inside(block.kerb, p) ? "" : "-")}{CityGeometry.Distance(p, block.kerb, true):0.00} m from the kerb's edge");
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>From the street into a car park, a pitch or a building site and out: what is driven on is what is seen, and nowhere a step.
        /// (The seeds are the ones whose ways lie at a corner or meet a street at a slant.)</summary>
        [Test]
        public void LotsAreEnteredOverADroppedKerb([Values(1, 8, 12, 16, 18, 22, 30)] int seed)
        {
            var plan = CityPlanner.Plan(With(seed), false);
            var pieces = CityMeshBuilder.Build(plan);
            var ways = plan.driveways.Where(w => plan.blocks.Any(b => !b.outside && b.kind is BlockKind.CarPark or BlockKind.Pitch or BlockKind.Site && CityGeometry.Inside(b.plot, w.from))).ToList();
            Assert.IsNotEmpty(ways);
            var bad = new System.Collections.Generic.List<string>();
            foreach (var way in ways)
            {
                Assert.IsTrue(way.dropped, $"the way in at {way.to}");
                var outward = (way.to - way.from).normalized;
                var side = CityGeometry.Left(outward);
                var (solid, drawn) = (Near(pieces.Where(p => p.collider), way.to, way.width + 4f), Near(pieces.Where(p => !p.unseen), way.to, way.width + 4f));
                foreach (float across in new[] { -0.45f, -0.2f, 0f, 0.2f, 0.45f })
                {
                    float last = float.NaN;
                    for (float d = -0.4f; d < UnityEngine.Vector2.Distance(way.from, way.to) + 1.5f; d += 0.1f)
                    {
                        var p = way.from + outward * d + side * (way.width * across);
                        float on = Top(solid, p) - plan.Height(p), seen = Top(drawn, p) - plan.Height(p);
                        // (paint on the street lies up to 4 cm over it)
                        if (UnityEngine.Mathf.Abs(on - seen) > (on < 0.005f ? 0.045f : 0.035f)) bad.Add($"at {p}: drawn {seen:0.000}, driven on {on:0.000}");
                        if (UnityEngine.Mathf.Abs(on - last) > 0.03f) bad.Add($"at {p}: a step from {last:0.000} to {on:0.000}");
                        last = on;
                    }
                }
            }
            Assert.IsEmpty(bad, string.Join("\n", bad.Take(20)));
        }

        static System.Collections.Generic.List<(UnityEngine.Vector3 a, UnityEngine.Vector3 b, UnityEngine.Vector3 c)> Near(System.Collections.Generic.IEnumerable<CityMeshBuilder.Piece> pieces, UnityEngine.Vector2 at, float within)
        {
            var found = new System.Collections.Generic.List<(UnityEngine.Vector3, UnityEngine.Vector3, UnityEngine.Vector3)>();
            foreach (var piece in pieces)
                for (int i = 0; i < piece.triangles.Count; i += 3)
                {
                    var (a, b, c) = (piece.vertices[piece.triangles[i]], piece.vertices[piece.triangles[i + 1]], piece.vertices[piece.triangles[i + 2]]);
                    if (UnityEngine.Mathf.Min(a.x, b.x, c.x) < at.x + within && UnityEngine.Mathf.Max(a.x, b.x, c.x) > at.x - within
                        && UnityEngine.Mathf.Min(a.z, b.z, c.z) < at.y + within && UnityEngine.Mathf.Max(a.z, b.z, c.z) > at.y - within) found.Add((a, b, c));
                }
            return found;
        }

        static float Top(System.Collections.Generic.List<(UnityEngine.Vector3 a, UnityEngine.Vector3 b, UnityEngine.Vector3 c)> triangles, UnityEngine.Vector2 p)
        {
            float top = float.NegativeInfinity;
            foreach (var (a, b, c) in triangles)
            {
                float whole = (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
                if (UnityEngine.Mathf.Abs(whole) < 1e-7f) continue;
                float v = ((p.x - a.x) * (c.z - a.z) - (p.y - a.z) * (c.x - a.x)) / whole, w = ((b.x - a.x) * (p.y - a.z) - (b.z - a.z) * (p.x - a.x)) / whole;
                if (v >= -1e-4f && w >= -1e-4f && v + w <= 1.0002f) top = UnityEngine.Mathf.Max(top, a.y + (b.y - a.y) * v + (c.y - a.y) * w);
            }
            return top;
        }

        /// <summary>Lamps and traffic lights are thin from the ground up and go down when a car hits them; far off a plain model keeps their light.</summary>
        [Test]
        public void StreetPolesAreThinAndGoDown([Values(PropKind.Lamp, PropKind.LampDouble, PropKind.Signal)] PropKind kind)
        {
            var thing = With(16).kit.Find(kind);
            Assert.That(thing.breakSpeed, Is.InRange(2f, 5f), "knocked down at a street's speed");
            Assert.LessOrEqual(thing.solid.x, 0.25f, "no wider to run into than it looks");
            var go = UnityEngine.Object.Instantiate(thing.model);
            try
            {
                var steps = go.GetComponent<UnityEngine.LODGroup>().GetLODs();
                Assert.AreEqual(2, steps.Length);
                foreach (var step in steps)
                {
                    Assert.IsTrue(step.renderers.Length > 0 && step.renderers.All(r => r));
                    var mesh = step.renderers[0].GetComponent<UnityEngine.MeshFilter>().sharedMesh;
                    foreach (var v in mesh.vertices.Where(v => v.y < 2f)) Assert.Less(new UnityEngine.Vector2(v.x, v.z).magnitude, 0.09f, $"{mesh.name} is thick at {v.y:0.0} m");
                    Assert.IsTrue(step.renderers.Any(r => r.GetComponent<UnityEngine.MeshFilter>().sharedMesh.colors32.Any(c => c.a > 127)), $"{mesh.name} has no light");
                }
                Assert.Less(steps[1].renderers[0].GetComponent<UnityEngine.MeshFilter>().sharedMesh.triangles.Length / 3, 170, "the far model");
                Assert.IsEmpty(go.GetComponentsInChildren<UnityEngine.Collider>(), "a standing pole's head is not solid");
                var pole = go.GetComponent<Game.CityPole>();
                var signal = go.GetComponent<Game.CitySignal>();
                if (signal) signal.Setup(0);
                int Lit() => go.GetComponentsInChildren<UnityEngine.MeshRenderer>().Count(r => r.name is "Red" or "Amber" or "Green");
                pole.Out(true);
                Assert.IsTrue(pole.Down && Lit() == 0 && go.GetComponentsInChildren<UnityEngine.MeshRenderer>().All(r => r.HasPropertyBlock()), "still lit on the ground");
                Assert.IsNotEmpty(go.GetComponentsInChildren<UnityEngine.Collider>(), "its head sinks into the road");
                pole.Out(false);
                Assert.IsTrue(!pole.Down && go.GetComponentsInChildren<UnityEngine.MeshRenderer>().All(r => !r.HasPropertyBlock()), "not back as it was");
                if (signal) Assert.Greater(Lit(), 0, "no light once it stands again");
                Assert.IsEmpty(go.GetComponentsInChildren<UnityEngine.Collider>());
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
