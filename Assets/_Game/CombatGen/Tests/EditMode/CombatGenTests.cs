using System.Collections.Generic;
using System.Linq;
using CarParty.TrackGen;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.CombatGen.Tests
{
    public class SkeletonTests
    {
        static readonly int[] Seeds = { 1, 2, 3, 7, 42 };

        [Test]
        public void LoopsAreUsableAndHitTheLength([ValueSource(nameof(Seeds))] int seed)
        {
            var settings = new SkeletonSettings();
            var skeleton = SkeletonGenerator.Generate(settings, seed);
            Assert.IsNotNull(skeleton.points, skeleton.rejection);
            Assert.IsNull(SkeletonGenerator.Check(skeleton.points, settings));
            float length = new ArcLengthTable(new TrackSpline(skeleton.points, true)).TotalLength;
            Assert.That(length, Is.EqualTo(settings.targetLength).Within(settings.targetLength * 0.02f));
        }

        [Test]
        public void SameSeedSameLoop()
        {
            var a = SkeletonGenerator.Generate(new SkeletonSettings(), 11);
            var b = SkeletonGenerator.Generate(new SkeletonSettings(), 11);
            Assert.AreEqual(a.points.Count, b.points.Count);
            for (int i = 0; i < a.points.Count; i++) Assert.AreEqual(a.points[i].position, b.points[i].position);
        }

        [Test]
        public void OtherSeedOtherLoop()
        {
            var a = SkeletonGenerator.Generate(new SkeletonSettings(), 11);
            var b = SkeletonGenerator.Generate(new SkeletonSettings(), 12);
            bool same = a.points.Count == b.points.Count && a.points.Zip(b.points, (p, q) => p.position == q.position).All(x => x);
            Assert.IsFalse(same);
        }

        [Test]
        public void CheckRejectsALoopThatComesBackOnItself()
        {
            // a long thin loop: its two sides run 30 m apart
            var points = new List<TrackControlPoint>();
            for (int i = 0; i < 24; i++)
            {
                float t = i * Mathf.PI * 2f / 24;
                points.Add(new TrackControlPoint(new Vector3(Mathf.Cos(t) * 900f, 0f, Mathf.Sin(t) * 15f)));
            }
            Assert.IsNotNull(SkeletonGenerator.Check(points, new SkeletonSettings { minRadius = 1f }));
        }
    }

    public class CombatPlanTests
    {
        static CombatTrackDefinition Definition(int seed)
        {
            var definition = ScriptableObject.CreateInstance<CombatTrackDefinition>();
            definition.seed = seed;
            definition.analysis.racingLineIterations = 40;
            return definition;
        }

        static readonly int[] Seeds = { 1, 5, 9 };

        [Test]
        public void PlansWithoutErrors([ValueSource(nameof(Seeds))] int seed)
        {
            var plan = CombatPlan.Make(Definition(seed));
            Assert.IsTrue(plan.Ready, string.Join("\n", plan.issues.Select(i => i.ToString())));
            Assert.AreEqual(plan.samples.Length, plan.left.Length);
            Assert.AreEqual(plan.samples.Length, plan.surfaces.Length);
        }

        [Test]
        public void WidthsStayInRangeAndStartIsWide()
        {
            var definition = Definition(3);
            var plan = CombatPlan.Make(definition);
            var w = definition.widths;
            foreach (var s in plan.samples)
            {
                Assert.GreaterOrEqual(Mathf.Min(s.widthLeft, s.widthRight), w.narrow * (1f - w.asymmetry) - 0.01f);
                Assert.LessOrEqual(Mathf.Max(s.widthLeft, s.widthRight), w.wide * (1f + w.asymmetry) + 0.01f);
            }
            // at the start the road is at least the start width (less the side-to-side skew), bends permitting
            var first = plan.samples[0];
            Assert.GreaterOrEqual(first.widthLeft + first.widthRight, 2f * w.startWidth * (1f - w.asymmetry) - 0.5f);
        }

        [Test]
        public void EdgeStretchesFollowTheRules()
        {
            var definition = Definition(5);
            var plan = CombatPlan.Make(definition);
            Assert.Greater(EdgeKinds.All.Count, 1);
            foreach (bool right in new[] { false, true })
            {
                var runs = plan.edgeRuns.Where(r => r.right == right).OrderBy(r => r.from).ToList();
                Assert.Greater(runs.Count, 10);
                Assert.AreEqual(0f, runs[0].from, 1e-3f);
                Assert.AreEqual(plan.length, runs[runs.Count - 1].to, 1e-3f);
                for (int i = 0; i < runs.Count; i++)
                {
                    if (!runs[i].byPiece) Assert.LessOrEqual(runs[i].to - runs[i].from, definition.edges.maxRun + 1e-3f);
                    var next = runs[(i + 1) % runs.Count];
                    if (!(runs[i].byPiece && next.byPiece))
                        Assert.AreNotEqual(runs[i].kind, next.kind, $"same kind twice in a row at {runs[i].to:0} m");
                    Assert.AreEqual(runs[i].to, i + 1 < runs.Count ? next.from : plan.length, 1e-3f);
                }
            }
        }

        [Test]
        public void SidesMostlyDiffer()
        {
            var plan = CombatPlan.Make(Definition(9));
            int same = 0;
            for (int i = 0; i < plan.samples.Length; i++)
                if (plan.left[i].kindA == plan.right[i].kindA) same++;
            Assert.Less(same, plan.samples.Length * 0.5f);
        }

        [Test]
        public void ProfilesBlendWhereStretchesMeet()
        {
            var plan = CombatPlan.Make(Definition(1));
            for (int i = 0; i < plan.samples.Length; i++)
            {
                Assert.That(plan.left[i].blend, Is.InRange(0f, 0.5f));
                Assert.Greater(plan.left[i].verge, 0f);
                Assert.Greater(plan.left[i].shoulder, 0f);
            }
            // across a handover the mix moves smoothly: no jump in the shape's height 5 m past the verge
            for (int i = 0; i < plan.samples.Length; i++)
            {
                int j = (i + 1) % plan.samples.Length;
                Assert.Less(Mathf.Abs(plan.left[i].Height(5f) - plan.left[j].Height(5f)), 1.5f,
                    $"jump at {plan.samples[i].distance:0} m");
            }
        }
    }

    public class PieceTests
    {
        static CombatRecipe Recipe()
        {
            var recipe = ScriptableObject.CreateInstance<CombatRecipe>();
            void Add(string piece, float min, float max, bool required = true) =>
                recipe.entries.Add(new CombatRecipe.Entry { piece = piece, length = new Vector2(min, max), required = required });
            Add("combat-zone", 120f, 160f);
            Add("canyon", 180f, 260f);
            Add("crest-jump", 0f, 0f);
            Add("downhill", 200f, 300f);
            Add("chokepoint", 40f, 70f);
            Add("combat-zone", 100f, 140f);
            Add("crest-jump", 0f, 0f, false);
            Add("canyon", 160f, 220f, false);
            Add("chokepoint", 40f, 70f, false);
            return recipe;
        }

        static CombatPlan Plan(int seed)
        {
            var definition = ScriptableObject.CreateInstance<CombatTrackDefinition>();
            definition.seed = seed;
            definition.analysis.racingLineIterations = 40;
            definition.recipe = Recipe();
            return CombatPlan.Make(definition);
        }

        static readonly int[] Seeds = { 1, 2, 3, 4, 5, 6 };

        [Test]
        public void RecipeIsPlacedInOrderWithRoomBetween([ValueSource(nameof(Seeds))] int seed)
        {
            var plan = Plan(seed);
            Assert.IsTrue(plan.Ready, string.Join("\n", plan.issues.Select(i => i.ToString())));
            Assert.AreEqual("start", plan.pieces[0].piece);
            Assert.GreaterOrEqual(plan.pieces.Count, 7);
            for (int i = 1; i < plan.pieces.Count; i++)
            {
                Assert.GreaterOrEqual(plan.pieces[i].from, plan.pieces[i - 1].to + plan.definition.recipe.breathing - 1e-3f);
                Assert.LessOrEqual(plan.pieces[i].to, plan.length + plan.pieces[0].from);
            }
        }

        [Test]
        public void StartIsStraight([ValueSource(nameof(Seeds))] int seed)
        {
            var plan = Plan(seed);
            Assert.Less(PieceTools.MaxCurvature(plan, -60f, 60f), 1f / 120f);
        }

        [Test]
        public void PiecesSetTheirWidths()
        {
            var plan = Plan(3);
            foreach (var span in plan.pieces)
            {
                int mid = plan.SampleAt(0.5f * (span.from + span.to));
                float half = Mathf.Max(plan.samples[mid].widthLeft, plan.samples[mid].widthRight);
                if (span.piece == "chokepoint") Assert.Less(half, 5.5f);
                if (span.piece == "canyon") Assert.Less(half, 6.6f);
                if (span.piece == "combat-zone") Assert.Greater(half, 9f);
            }
        }

        [Test]
        public void CrestLiftsTheRoadAndLaunchesFastCars()
        {
            Assert.AreEqual(0f, CrestJumpPiece.Crest(0f, 2.5f), 1e-4f);
            Assert.AreEqual(2.5f, CrestJumpPiece.Crest(CrestJumpPiece.Rise, 2.5f), 1e-4f);
            Assert.AreEqual(0f, CrestJumpPiece.Crest(CrestJumpPiece.Rise + CrestJumpPiece.Drop, 2.5f), 1e-4f);
            Assert.That(CrestJumpPiece.TakeOffSpeed(2.5f), Is.InRange(18f, 28f));

            var plan = Plan(2);
            foreach (var span in plan.pieces.Where(p => p.piece == "crest-jump"))
            {
                // above the line from its foot to its far foot, whatever slope it sits on
                float length = CrestJumpPiece.Rise + CrestJumpPiece.Drop;
                float foot = plan.samples[plan.SampleAt(span.from)].position.y;
                float far = plan.samples[plan.SampleAt(span.from + length)].position.y;
                float top = plan.samples[plan.SampleAt(span.from + CrestJumpPiece.Rise)].position.y;
                Assert.Greater(top - Mathf.Lerp(foot, far, CrestJumpPiece.Rise / length), 1.5f, $"crest at {span.from:0} m");
            }
        }

        [Test]
        public void DownhillsGoDown([ValueSource(nameof(Seeds))] int seed)
        {
            var plan = Plan(seed);
            foreach (var span in plan.pieces.Where(p => p.piece == "downhill"))
                Assert.Less(PieceTools.MeanGrade(plan, span.from, span.to), -0.02f, $"downhill at {span.from:0} m");
        }

        [Test]
        public void FixedEdgesAreKept()
        {
            var plan = Plan(4);
            int slope = EdgeKinds.IndexOf("slope");
            foreach (var span in plan.pieces.Where(p => p.piece == "canyon"))
            {
                int mid = plan.SampleAt(0.5f * (span.from + span.to));
                Assert.AreEqual(slope, plan.left[mid].kindA);
                Assert.AreEqual(slope, plan.right[mid].kindA);
                Assert.Less(plan.left[mid].verge, 2.5f);
            }
        }
    }

    public class RaceExtrasTests
    {
        static CombatPlan Plan(int seed)
        {
            var definition = ScriptableObject.CreateInstance<CombatTrackDefinition>();
            definition.seed = seed;
            definition.analysis.racingLineIterations = 40;
            definition.recipe = ScriptableObject.CreateInstance<CombatRecipe>();
            foreach (var (piece, min, max) in new[] { ("combat-zone", 120f, 160f), ("canyon", 180f, 260f), ("crest-jump", 0f, 0f),
                         ("downhill", 200f, 300f), ("chokepoint", 40f, 70f), ("combat-zone", 100f, 140f) })
                definition.recipe.entries.Add(new CombatRecipe.Entry { piece = piece, length = new Vector2(min, max) });
            return CombatPlan.Make(definition);
        }

        static readonly int[] Seeds = { 1, 3, 6 };

        [Test]
        public void BoxesNeverFarApart([ValueSource(nameof(Seeds))] int seed)
        {
            var plan = Plan(seed);
            var extras = RaceExtrasPlanner.Plan(plan);
            var along = extras.spots.Select(s => RaceExtrasPlanner.Along(plan, s.position)).Distinct().OrderBy(a => a).ToList();
            Assert.Greater(along.Count, 8);
            // no longer than the most, not counting stretches no box may go in (squeezes, jumps)
            for (int i = 0; i + 1 < along.Count; i++)
            {
                float open = along[i + 1] - along[i] - RaceExtrasPlanner.BlockedWithin(plan, extras, along[i], along[i + 1]);
                Assert.LessOrEqual(open, RaceExtrasPlanner.MaxGap + 20f, $"gap after {along[i]:0} m");
            }
            Assert.GreaterOrEqual(along[0], RaceExtrasPlanner.StartClearance - 1f);
        }

        [Test]
        public void NothingInSqueezesOrOnLandings([ValueSource(nameof(Seeds))] int seed)
        {
            var plan = Plan(seed);
            var extras = RaceExtrasPlanner.Plan(plan);
            foreach (var spot in extras.spots.Where(s => !s.reward && !s.airborne))
            {
                float a = RaceExtrasPlanner.Along(plan, spot.position);
                foreach (var span in plan.pieces.Where(p => p.piece == "canyon" || p.piece == "chokepoint" || p.piece == "crest-jump"))
                    Assert.IsFalse(Mathf.Repeat(a - span.from, plan.length) < span.to - span.from, $"box in {span.piece} at {a:0} m");
            }
        }

        [Test]
        public void JumpsGetAPadAndAnAirborneReward()
        {
            var plan = Plan(1);
            var extras = RaceExtrasPlanner.Plan(plan);
            int jumps = plan.pieces.Count(p => p.piece == "crest-jump");
            Assert.AreEqual(jumps * RaceExtrasPlanner.RowSize, extras.spots.Count(s => s.airborne));
            Assert.GreaterOrEqual(extras.pads.Count, jumps);
            Assert.LessOrEqual(extras.pads.Count, jumps + 4);
        }

        [Test]
        public void BoxesComeInRowsOfThree([ValueSource(nameof(Seeds))] int seed)
        {
            var plan = Plan(seed);
            var extras = RaceExtrasPlanner.Plan(plan);
            Assert.AreEqual(0, extras.spots.Count % RaceExtrasPlanner.RowSize);
            // rows are added whole: each three in turn stand across the road at one place, all alike
            for (int i = 0; i < extras.spots.Count; i += RaceExtrasPlanner.RowSize)
            {
                var row = extras.spots.Skip(i).Take(RaceExtrasPlanner.RowSize).ToList();
                float along = RaceExtrasPlanner.Along(plan, row[0].position);
                foreach (var spot in row)
                {
                    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, (RaceExtrasPlanner.Along(plan, spot.position) - along) / plan.length * 360f)) / 360f * plan.length, 8f);
                    Assert.AreEqual(row[0].reward, spot.reward);
                    Assert.AreEqual(row[0].airborne, spot.airborne);
                }
                Assert.Greater((row[2].position - row[0].position).magnitude, 4f);
            }
        }

        [Test]
        public void RowsNeverStackUp([ValueSource(nameof(Seeds))] int seed)
        {
            var plan = Plan(seed);
            var extras = RaceExtrasPlanner.Plan(plan);
            var rows = new List<float>();
            for (int i = 0; i < extras.spots.Count; i += RaceExtrasPlanner.RowSize) rows.Add(RaceExtrasPlanner.Along(plan, extras.spots[i].position));
            rows.Sort();
            for (int i = 0; i < rows.Count; i++)
            {
                float gap = i + 1 < rows.Count ? rows[i + 1] - rows[i] : rows[0] + plan.length - rows[i];
                Assert.GreaterOrEqual(gap, RaceExtrasPlanner.MinRowGap - 8f, $"rows at {rows[i]:0} m and {gap:0} m on");
            }
        }

        [Test]
        public void CorridorCoversTheRoad()
        {
            var plan = Plan(3);
            var extras = RaceExtrasPlanner.Plan(plan);
            Assert.AreEqual(extras.corridor.Length, extras.corridorHalfWidth.Length);
            foreach (var s in plan.samples.Where((_, i) => i % 7 == 0))
            {
                // both road edges are within the corridor
                foreach (float lateral in new[] { -s.widthLeft, s.widthRight })
                {
                    var p = s.PointAt(lateral);
                    float past = float.MaxValue;
                    for (int k = 0; k < extras.corridor.Length; k++)
                        past = Mathf.Min(past, new Vector2(p.x - extras.corridor[k].x, p.z - extras.corridor[k].z).magnitude - extras.corridorHalfWidth[k]);
                    Assert.LessOrEqual(past, 0.5f);
                }
            }
        }

        [Test]
        public void RaceLayoutHasGatesAndAGrid()
        {
            var plan = Plan(6);
            var layout = RaceLayoutPlanner.Plan(plan.line, plan.analysis, plan.sections, plan.definition.race, new List<TrackIssue>());
            Assert.Greater(layout.gates.Length, 15);
            Assert.AreEqual(plan.definition.race.gridSlots, layout.spawns.Length);
            Assert.Greater(layout.path.Length, 500);
        }
    }

    public class BridgeAndRampTests
    {
        static CombatPlan Plan(int seed, params (string piece, float min, float max)[] wishes)
        {
            var definition = ScriptableObject.CreateInstance<CombatTrackDefinition>();
            definition.seed = seed;
            definition.analysis.racingLineIterations = 40;
            definition.recipe = ScriptableObject.CreateInstance<CombatRecipe>();
            foreach (var (piece, min, max) in wishes)
                definition.recipe.entries.Add(new CombatRecipe.Entry { piece = piece, length = new Vector2(min, max) });
            return CombatPlan.Make(definition);
        }

        [Test]
        public void CutIsDeepInTheMiddleAndFadesOut()
        {
            var cut = new TerrainCut { from = 100f, to = 200f, depth = 10f, halfWidth = 8f, sideRun = 20f, endRun = 30f };
            Assert.AreEqual(1f, cut.Weight(50f, 0f), 1e-4f);
            Assert.AreEqual(1f, cut.Weight(50f, 7f), 1e-4f);
            Assert.AreEqual(0f, cut.Weight(50f, 30f), 1e-4f);
            Assert.AreEqual(0f, cut.Weight(-31f, 0f), 1e-4f);
            Assert.AreEqual(0f, cut.Weight(131f, 0f), 1e-4f);
            Assert.That(cut.Weight(-15f, 0f), Is.InRange(0.3f, 0.7f));
        }

        [Test]
        public void BridgeCrossesLowGroundWithAFallBox([Values(1, 4, 7)] int seed)
        {
            var plan = Plan(seed, ("combat-zone", 120f, 160f), ("bridge", 90f, 130f), ("canyon", 180f, 240f));
            var bridge = plan.pieces.FirstOrDefault(p => p.piece == "bridge");
            Assert.IsNotNull(bridge.piece, "no bridge placed");
            Assert.AreEqual(1, plan.basins.Count);
            Assert.AreEqual(1, plan.fallZones.Count);
            var basin = plan.basins[0];
            // the floor well below the road where it crosses
            Assert.Less(basin.Ground(basin.centre), plan.samples[plan.SampleAt(0.5f * (bridge.from + bridge.to))].position.y - 9f);
            var mid = plan.samples[plan.SampleAt(0.5f * (bridge.from + bridge.to))];
            var box = plan.fallZones[0];
            // the box hangs under the deck: its top below the road, the road's line inside it seen from above
            Assert.Less(box.centre.y + box.halfSize.y, mid.position.y - 3f);
            Assert.Less(new Vector2(box.centre.x - mid.position.x, box.centre.z - mid.position.z).magnitude, 5f);
            Assert.Less(Mathf.Max(mid.widthLeft, mid.widthRight), 6.6f);
            // nowhere on the road is a car inside it (a road dipping off the deck's end sent cars back, 2026-12-08)
            var forward = box.forward.normalized;
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            foreach (var s in plan.samples)
                foreach (float lateral in new[] { -s.widthLeft, 0f, s.widthRight })
                {
                    var local = s.position + s.right * lateral + Vector3.up * 0.3f - box.centre;
                    bool inside = Mathf.Abs(local.y) <= box.halfSize.y && Mathf.Abs(Vector3.Dot(local, right)) <= box.halfSize.x
                                  && Mathf.Abs(Vector3.Dot(local, forward)) <= box.halfSize.z;
                    Assert.IsFalse(inside, $"road at {s.distance:0} m is inside the fall box");
                }
        }

        // a slope that starts on one line came out as a row of teeth up to 80 cm high, each a little jump ramp (2026-12-31)
        [Test]
        public void SlopesStartWithoutTeeth([Values(1, 4)] int seed)
        {
            var plan = Plan(seed, ("canyon", 180f, 240f), ("canyon", 180f, 240f));
            var land = new TrackTerrainBuilder(plan.line, plan.sections, CombatTrackGenerator.LandSettings(plan));
            int slope = EdgeKinds.IndexOf("slope"), n = plan.samples.Length, seen = 0;
            var teeth = new System.Collections.Generic.List<float>();
            foreach (bool right in new[] { false, true })
            {
                var profiles = right ? plan.right : plan.left;
                for (int i = 0; i < n; i++)
                {
                    // the foot's height over the road's edge at three points a sample apart: a tooth stands out from its neighbours
                    float Foot(int k)
                    {
                        var s = plan.samples[k % n];
                        var p = profiles[k % n];
                        float edge = (right ? s.widthRight : s.widthLeft) + p.shoulder, side = right ? 1f : -1f;
                        var foot = s.PointAt(side * (edge + p.verge + 0.5f));
                        return land.GroundAt(foot.x, foot.z) - s.PointAt(side * edge).y;
                    }
                    bool all = true;
                    for (int k = 0; k < 3; k++) all &= profiles[(i + k) % n] is var p && p.kindA == slope && p.blend <= 0f;
                    if (!all) continue;
                    seen++;
                    teeth.Add(Mathf.Abs(Foot(i + 1) - 0.5f * (Foot(i) + Foot(i + 2))));
                }
            }
            Assert.Greater(seen, 60, "no slopes to look at");
            teeth.Sort();
            Assert.Less(teeth[(int)(teeth.Count * 0.95f)], 0.1f, "teeth along the foot of the slopes (m)");
        }

        static Basin Basin(BasinKind kind) => new()
        {
            kind = kind, centre = Vector2.zero, along = Vector2.up, floorY = 0f, floorHalfWidth = 30f, bankSlope = 0.45f,
            floorLength = 50f, endSlope = 0.2f, fall = 0.01f, meander = 15f, meanderLength = 300f, waterLevel = 3f,
        };

        [Test]
        public void ValleyFloorRunsOnAndItsBanksStayGentle()
        {
            var valley = Basin(BasinKind.Valley);
            Assert.AreEqual(0f, valley.Ground(Vector2.zero), 1e-3f);
            Assert.AreEqual(0f, valley.Ground(new Vector2(25f, 0f)), 1e-3f);
            Assert.AreEqual(0.45f * 10f, valley.Ground(new Vector2(40f, 0f)), 0.01f);
            Assert.Less(valley.Ground(new Vector2(0f, 400f)), 0f + 20f * 0.45f);
            Assert.IsFalse(valley.UnderWater(Vector2.zero));
        }

        [Test]
        public void LakeIsAClosedBowlHoldingItsWater()
        {
            var lake = Basin(BasinKind.Lake);
            Assert.IsTrue(lake.UnderWater(Vector2.zero));
            Assert.IsFalse(lake.UnderWater(new Vector2(0f, 300f)));
            Assert.IsFalse(lake.UnderWater(new Vector2(200f, 0f)));
            var reach = lake.WaterReach;
            Assert.GreaterOrEqual(lake.Ground(new Vector2(0f, reach.y + 1f)), lake.waterLevel - 0.01f);
            Assert.GreaterOrEqual(lake.Ground(new Vector2(reach.x + 1f, 0f)), lake.waterLevel - 0.01f);
        }

        [Test]
        public void WedgeRisesToItsHeightAndFacesOut()
        {
            var start = new TrackSample { position = Vector3.zero, tangent = Vector3.forward, right = Vector3.right, up = Vector3.up };
            var end = start;
            end.position = new Vector3(0f, 0f, 8f);
            var mesh = RampPiece.Wedge(start, end, 0.5f, 6f, 1.4f);
            Assert.AreEqual(1.4f, mesh.bounds.max.y, 0.01f);
            Assert.AreEqual(8f, mesh.bounds.size.z, 0.01f);
            var v = mesh.vertices;
            var t = mesh.triangles;
            var corners = v.Distinct().ToList();
            var centre = corners.Aggregate(Vector3.zero, (sum, c) => sum + c) / corners.Count;
            Assert.AreEqual(6, corners.Count);
            for (int i = 0; i < t.Length; i += 3)
            {
                var n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                Assert.Greater(Vector3.Dot(n, (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f - centre), 0f);
            }
        }

        [Test]
        public void RampGetsABoxRowOnItsLip()
        {
            var plan = Plan(2, ("combat-zone", 120f, 160f), ("ramp", 0f, 0f), ("canyon", 180f, 240f));
            var ramp = plan.pieces.FirstOrDefault(p => p.piece == "ramp");
            Assert.IsNotNull(ramp.piece, "no ramp placed");
            var extras = RaceExtrasPlanner.Plan(plan);
            int airborne = extras.spots.Count(s => s.airborne);
            Assert.AreEqual(RaceExtrasPlanner.RowSize, airborne);
            var mid = plan.samples[plan.SampleAt(ramp.from)];
            Assert.GreaterOrEqual(Mathf.Min(mid.widthLeft, mid.widthRight), 7.5f);
        }
    }

    public class RuleTests
    {
        static CombatTrackDefinition Definition(int seed)
        {
            var definition = ScriptableObject.CreateInstance<CombatTrackDefinition>();
            definition.seed = seed;
            definition.analysis.racingLineIterations = 40;
            return definition;
        }

        [Test]
        public void EveryRuleIsFound()
        {
            var plan = CombatRules.All.Select(r => r.id).ToList();
            foreach (var id in new[] { "lap-length", "min-width", "lap-time", "choke-count", "jump-landing", "piece-gap", "box-gap" })
                Assert.Contains(id, plan);
            var built = CombatBuildRules.All.Select(r => r.id).ToList();
            Assert.Contains("sight-line", built);
            Assert.Contains("cover-off-line", built);
        }

        [Test]
        public void AJumpPlacedOnABendIsAnError()
        {
            var definition = Definition(2);
            var probe = CombatPlan.Make(definition);
            // the tightest bend of the lap, the jump's landing on it
            int tight = 0;
            for (int i = 0; i < probe.samples.Length; i++)
                if (Mathf.Abs(probe.analysis.smoothedCurvature[i]) > Mathf.Abs(probe.analysis.smoothedCurvature[tight])) tight = i;
            float at = probe.samples[tight].distance - CrestJumpPiece.Rise - CrestJumpPiece.Drop - 10f;
            definition.pieces = new List<PieceSpan> { new() { piece = "crest-jump", from = at, to = at + 101f, seed = 1 } };
            var plan = CombatPlan.Make(definition);
            Assert.IsTrue(plan.issues.Any(i => i.severity == TrackIssueSeverity.Error && i.message.Contains("lands on a bend")));
        }

        [Test]
        public void PiecesTooCloseAreWarned()
        {
            var definition = Definition(3);
            definition.pieces = new List<PieceSpan>
            {
                new() { piece = "combat-zone", from = 500f, to = 620f, seed = 1 },
                new() { piece = "chokepoint", from = 640f, to = 690f, seed = 2 },
            };
            var plan = CombatPlan.Make(definition);
            Assert.IsTrue(plan.issues.Any(i => i.message.Contains("apart")));
        }

        [Test]
        public void PlacedJumpsNeverLandOnBends([Values(1, 2, 3, 4, 5, 6)] int seed)
        {
            var definition = Definition(seed);
            definition.recipe = ScriptableObject.CreateInstance<CombatRecipe>();
            foreach (var piece in new[] { "crest-jump", "ramp", "crest-jump" })
                definition.recipe.entries.Add(new CombatRecipe.Entry { piece = piece, required = false });
            var plan = CombatPlan.Make(definition);
            Assert.IsFalse(plan.issues.Any(i => i.message.Contains("lands on a bend")), string.Join("\n", plan.issues));
        }
    }

    public class SurfaceTests
    {
        static TrackLine Line(float length, int n)
        {
            var samples = new TrackSample[n];
            for (int i = 0; i < n; i++) samples[i].distance = length * i / n;
            return new TrackLine(samples, true, length);
        }

        [Test]
        public void SingleModesAreOneSurface()
        {
            var line = Line(4800f, 800);
            Assert.IsTrue(RoadSurfacePlanner.Plan(line, new RoadSurfaceSettings { mode = RoadSurfaceMode.Dirt }, 1)
                .All(s => s == RoadSurface.Dirt));
            Assert.IsTrue(RoadSurfacePlanner.Plan(line, new RoadSurfaceSettings { mode = RoadSurfaceMode.Asphalt }, 1)
                .All(s => s == RoadSurface.Asphalt));
        }

        [Test]
        public void MixedComesInLongBlocksStartingOnAsphalt()
        {
            var line = Line(4800f, 800);
            var settings = new RoadSurfaceSettings { mode = RoadSurfaceMode.Mixed };
            var surfaces = RoadSurfacePlanner.Plan(line, settings, 4);
            Assert.AreEqual(RoadSurface.Asphalt, surfaces[0]);
            var runs = RoadSurfacePlanner.Runs(surfaces);
            Assert.Greater(runs.Count, 2);
            for (int i = 0; i < runs.Count - 1; i++)
            {
                float length = line.samples[runs[i].to].distance - line.samples[runs[i].from].distance + 6f;
                Assert.GreaterOrEqual(length, settings.minBlock * 0.5f);
            }
            Assert.AreEqual(surfaces.Length, runs.Sum(r => r.to - r.from + 1));
        }
    }
}
