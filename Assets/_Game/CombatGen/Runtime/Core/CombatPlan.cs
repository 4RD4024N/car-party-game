using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>A combat map as plain data before anything is in a scene; pure, so tests need no scene.</summary>
    public class CombatPlan
    {
        public CombatTrackDefinition definition;
        public int seed;
        public Skeleton skeleton;
        public List<TrackControlPoint> controlPoints;
        public TrackSpline spline;
        public float length;
        public TrackSample[] samples;
        public TrackLine line;
        public TrackAnalysis analysis;
        public CrossSection[] sections;
        public RoadSurface[] surfaces;
        public List<EdgeRun> edgeRuns;
        public EdgeProfile[] left, right;
        public List<PieceSpan> pieces = new();
        /// <summary>Edge stretches pieces asked for; the planner fills the rest of the lap round them.</summary>
        public readonly List<EdgeRun> fixedEdges = new();
        /// <summary>Stretches kept tidy (bridges): asphalt, no shoulder, no earth on the road. From and to in m along the lap.</summary>
        public readonly List<(float from, float to)> cleanSpans = new();
        /// <summary>Valleys and lakes bridges cross, shaped over the whole map.</summary>
        public readonly List<Basin> basins = new();
        /// <summary>Valleys pieces dig under the road (bridges).</summary>
        public readonly List<TerrainCut> terrainCuts = new();
        /// <summary>Boxes where a car has fallen off (under bridges), local to the generator: put back at its last gate.</summary>
        public readonly List<FallZone> fallZones = new();
        /// <summary>Set when a piece moved the road's heights: frames and grades are made again before the land.</summary>
        public bool framesStale;
        public readonly List<TrackIssue> issues = new();
        public readonly List<(string stage, double ms)> stageTimes = new();

        public bool HasErrors => issues.Exists(i => i.severity == TrackIssueSeverity.Error);
        public bool Ready => samples != null && !HasErrors;

        /// <summary>The surface settings with the road style's surface, if the definition has a style.</summary>
        public RoadSurfaceSettings SurfaceSettings
        {
            get
            {
                var own = definition.surface;
                if (!definition.roadStyle) return own;
                return new RoadSurfaceSettings
                {
                    mode = definition.roadStyle.surface, minBlock = own.minBlock, maxBlock = own.maxBlock,
                    asphaltStart = own.asphaltStart, startAsphalt = own.startAsphalt, seamSpread = own.seamSpread,
                    seamTracks = own.seamTracks,
                };
            }
        }

        public float ShoulderDepth => definition.roadStyle ? definition.roadStyle.shoulderDepth : definition.shoulder.depth;

        public static CombatPlan Make(CombatTrackDefinition definition)
        {
            var plan = new CombatPlan { definition = definition, seed = definition.seed };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            void Lap(string stage)
            {
                plan.stageTimes.Add((stage, watch.Elapsed.TotalMilliseconds));
                watch.Restart();
            }

            plan.skeleton = SkeletonGenerator.Generate(definition.skeleton, definition.seed);
            Lap("Skeleton");
            if (plan.skeleton.points == null)
            {
                plan.issues.Add(new TrackIssue(TrackIssueSeverity.Error, 0, 0,
                    $"No usable loop in {definition.skeleton.attempts} attempts (last: {plan.skeleton.rejection}). Try another seed."));
                return plan;
            }
            plan.controlPoints = plan.skeleton.points;
            plan.Resample();
            plan.TurnToStraightest(StartStretch);
            Lap("Spline, samples, start");

            RoadWidthPlanner.Apply(plan.samples, plan.length, definition.widths, plan.seed);
            plan.issues.AddRange(TrackValidator.Validate(plan.samples, definition.validation));
            // a first look at bends and speeds, for the pieces to judge where they fit
            plan.analysis = TrackAnalyzer.Analyse(plan.samples, true, plan.length, Quick(definition.analysis), new List<TrackIssue>());
            Lap("Widths and first analysis");

            plan.pieces = definition.pieces != null && definition.pieces.Count > 0
                ? new List<PieceSpan>(definition.pieces)
                : RecipePlacer.Place(plan, definition.recipe, plan.seed);
            foreach (var span in plan.pieces)
            {
                var piece = CombatPieces.Get(span.piece);
                if (piece == null)
                    plan.issues.Add(new TrackIssue(TrackIssueSeverity.Warning, 0, 0, $"Unknown piece \"{span.piece}\"."));
                else piece.Shape(plan, span);
            }
            if (plan.framesStale) PieceTools.RefreshFrames(plan.samples);
            plan.framesStale = false;
            Lap("Pieces");

            plan.analysis = TrackAnalyzer.Analyse(plan.samples, true, plan.length, definition.analysis, plan.issues);
            plan.line = new TrackLine(plan.samples, true, plan.length);
            Lap("Analysis");

            var style = definition.roadStyle;
            plan.sections = style
                ? NaturalCrossSection.Build(plan.line, style.Shoulder, style.edgeLine, plan.seed)
                : NaturalCrossSection.Build(plan.line, definition.shoulder, plan.seed);
            plan.surfaces = RoadSurfacePlanner.Plan(plan.line, plan.SurfaceSettings, plan.seed);
            plan.ApplyCleanSpans();
            var curvature = plan.analysis.smoothedCurvature ?? new float[plan.samples.Length];
            plan.OpenByMadeGround();
            CombatSea.OpenToSea(plan);
            plan.edgeRuns = EdgePlanner.Runs(plan.line, curvature, definition.edges, plan.seed, plan.fixedEdges);
            plan.left = EdgePlanner.Profiles(plan.line, plan.sections, curvature, plan.edgeRuns, definition.edges, false, plan.seed);
            plan.right = EdgePlanner.Profiles(plan.line, plan.sections, curvature, plan.edgeRuns, definition.edges, true, plan.seed);
            if (style)
                for (int i = 0; i < plan.samples.Length; i++)
                {
                    plan.left[i].roughness = style.vergeBumps;
                    plan.right[i].roughness = style.vergeBumps;
                }
            Lap("Cross-sections, surfaces, edges");

            CombatRules.CheckAll(plan, plan.issues);
            Lap("Rules");
            return plan;
        }

        /// <summary>No bank, ditch or belt of trees between the road and level made ground beside it (an apron, a runway): the edge is open there.</summary>
        void OpenByMadeGround()
        {
            const float Reach = 34f, Step = 6f, Ends = 12f;
            var zones = definition.terrain.flatZones;
            if (zones == null || zones.Count == 0) return;
            foreach (bool right in new[] { false, true })
            {
                float from = -1f, to = 0f;
                for (int i = 0; i < samples.Length; i++)
                {
                    var s = samples[i];
                    bool near = false;
                    float edge = right ? s.widthRight : s.widthLeft;
                    for (float past = 0f; past <= Reach && !near; past += Step)
                    {
                        var p = s.PointAt((right ? 1f : -1f) * (edge + past));
                        foreach (var zone in zones)
                            if (zone.DistanceTo(new Vector2(p.x, p.z)) <= 2f) { near = true; break; }
                    }
                    if (near)
                    {
                        if (from < 0f) from = s.distance;
                        to = s.distance;
                    }
                    if (from >= 0f && (!near || i == samples.Length - 1))
                    {
                        PieceTools.FixEdge(this, "open", from - Ends, to + Ends, right, default, 5f);
                        from = -1f;
                    }
                }
            }
        }

        const float CleanBlend = 15f;

        /// <summary>How tidy the road is at a distance along the lap: 1 in a clean span, 0 away from any, blended between.</summary>
        public float Clean(float along)
        {
            float most = 0f;
            foreach (var (from, to) in cleanSpans)
            {
                float x = Mathf.Repeat(along - from + CleanBlend, length) - CleanBlend;
                float span = to - from;
                float w = x < 0f ? 1f - Mathf.Clamp01(-x / CleanBlend) : x > span ? 1f - Mathf.Clamp01((x - span) / CleanBlend) : 1f;
                most = Mathf.Max(most, w);
            }
            return most;
        }

        // asphalt, and the shoulder narrowing to nothing, along the clean spans
        void ApplyCleanSpans()
        {
            if (cleanSpans.Count == 0) return;
            for (int i = 0; i < samples.Length; i++)
            {
                float clean = Clean(samples[i].distance);
                if (clean <= 0f) continue;
                if (clean > 0.5f) surfaces[i] = RoadSurface.Asphalt;
                sections[i].left.outer *= 1f - clean;
                sections[i].right.outer *= 1f - clean;
            }
        }

        // the start line sits in the middle of the straightest stretch this long (m)
        const float StartStretch = 240f;

        static TrackAnalysisSettings Quick(TrackAnalysisSettings settings)
        {
            var quick = (TrackAnalysisSettings)System.Activator.CreateInstance(typeof(TrackAnalysisSettings));
            foreach (var field in typeof(TrackAnalysisSettings).GetFields()) field.SetValue(quick, field.GetValue(settings));
            quick.racingLineIterations = Mathf.Min(settings.racingLineIterations, 60);
            return quick;
        }

        /// <summary>Starts the lap at the control point whose surroundings bend least, so the start straight is a straight.</summary>
        public void TurnToStraightest(float stretch)
        {
            int n = controlPoints.Count;
            int best = 0;
            float bestBend = float.MaxValue;
            for (int c = 0; c < n; c++)
            {
                // the sample nearest the control point
                int at = 0;
                float near = float.MaxValue;
                for (int i = 0; i < samples.Length; i++)
                {
                    float d = (samples[i].position - controlPoints[c].position).sqrMagnitude;
                    if (d >= near) continue;
                    near = d;
                    at = i;
                }
                float bend = 0f;
                float centre = samples[at].distance;
                for (int i = 0; i < samples.Length; i++)
                {
                    float d = Mathf.Abs(Mathf.DeltaAngle(0f, (samples[i].distance - centre) / length * 360f)) / 360f * length;
                    if (d <= stretch * 0.5f) bend = Mathf.Max(bend, Mathf.Abs(samples[i].curvature));
                }
                if (bend >= bestBend) continue;
                bestBend = bend;
                best = c;
            }
            if (best == 0) return;
            var turned = new List<TrackControlPoint>(n);
            for (int k = 0; k < n; k++) turned.Add(controlPoints[(best + k) % n]);
            controlPoints = turned;
            Resample();
        }

        /// <summary>Spline and samples from the control points again (pieces that move points call this).</summary>
        public void Resample()
        {
            spline = new TrackSpline(controlPoints, true, definition.sampling.alpha);
            var table = new ArcLengthTable(spline);
            length = table.TotalLength;
            samples = TrackSampler.Sample(spline, table, definition.sampling);
            line = new TrackLine(samples, true, length);
        }

        public int SampleAt(float along)
        {
            along = Mathf.Repeat(along, length);
            int lo = 0, hi = samples.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (samples[mid].distance <= along) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }
    }
}
