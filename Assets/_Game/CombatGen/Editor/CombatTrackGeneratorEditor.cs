using System.Linq;
using System.Text;
using CarParty.TrackGen;
using UnityEditor;
using UnityEngine;

namespace CarParty.CombatGen.EditorTools
{
    [CustomEditor(typeof(CombatTrackGenerator))]
    public class CombatTrackGeneratorEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var generator = (CombatTrackGenerator)target;
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(!generator.Definition))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Üret")) Generate(generator);
                if (GUILayout.Button("Yeni seed + üret"))
                {
                    Undo.RecordObject(generator.Definition, "New Combat Seed");
                    generator.Definition.seed = Random.Range(1, 1_000_000);
                    EditorUtility.SetDirty(generator.Definition);
                    Generate(generator);
                }
                if (GUILayout.Button("Temizle")) generator.Clear();
            }
            var build = generator.LastBuild;
            if (build?.plan != null) EditorGUILayout.HelpBox(Report(build), build.plan.HasErrors ? MessageType.Warning : MessageType.Info);
            PiecesGUI(generator);
            ViewsGUI();
        }

        // ---- debug views: which ones the scene view draws, kept per user ----

        public const string ViewEdges = "CombatGen.View.Edges", ViewPieces = "CombatGen.View.Pieces", ViewBoxes = "CombatGen.View.Boxes",
            ViewFalls = "CombatGen.View.Falls", ViewSight = "CombatGen.View.Sight", ViewJumps = "CombatGen.View.Jumps",
            ViewCuts = "CombatGen.View.Cuts", EditPieces = "CombatGen.EditPieces";

        static bool showViews = true;

        static void ViewsGUI()
        {
            EditorGUILayout.Space();
            showViews = EditorGUILayout.Foldout(showViews, "Debug views", true);
            if (!showViews) return;
            EditorGUI.BeginChangeCheck();
            Toggle(ViewEdges, "Edge stretches (by kind)", true);
            Toggle(ViewPieces, "Set pieces", true);
            Toggle(ViewBoxes, "Boxes (gold: reward, blue: in the air) and boost pads", false);
            Toggle(ViewFalls, "Fall boxes", false);
            Toggle(ViewSight, "Sight line (green: 80 m ahead in view, red: not)", false);
            Toggle(ViewJumps, "Jump arcs (slowest and fastest take-off)", false);
            Toggle(ViewCuts, "Corner cuts found (blocked with rocks)", true);
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
        }

        static void Toggle(string key, string label, bool fallback) =>
            EditorPrefs.SetBool(key, EditorGUILayout.ToggleLeft(label, EditorPrefs.GetBool(key, fallback)));

        public static bool On(string key, bool fallback) => EditorPrefs.GetBool(key, fallback);

        // ---- pieces by hand ----

        static void PiecesGUI(CombatTrackGenerator generator)
        {
            var definition = generator.Definition;
            if (!definition) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Set pieces", EditorStyles.boldLabel);
            var plan = generator.LastBuild?.plan;
            if (definition.pieces == null || definition.pieces.Count == 0)
            {
                EditorGUILayout.LabelField($"From the recipe ({plan?.pieces.Count ?? 0} placed).");
                using (new EditorGUI.DisabledScope(plan == null))
                    if (GUILayout.Button("Edit by hand (copy the placed pieces)"))
                    {
                        Undo.RecordObject(definition, "Edit Pieces By Hand");
                        definition.pieces = new System.Collections.Generic.List<PieceSpan>(plan.pieces);
                        EditorUtility.SetDirty(definition);
                    }
                return;
            }
            var ids = CombatPieces.All.Select(p => p.id).ToArray();
            int remove = -1;
            for (int i = 0; i < definition.pieces.Count; i++)
            {
                var span = definition.pieces[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    int kind = EditorGUILayout.Popup(Mathf.Max(0, System.Array.IndexOf(ids, span.piece)), ids, GUILayout.Width(110));
                    float from = EditorGUILayout.FloatField(span.from, GUILayout.Width(60));
                    float to = EditorGUILayout.FloatField(span.to, GUILayout.Width(60));
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(definition, "Change Piece");
                        span.piece = ids[kind];
                        span.from = from;
                        span.to = Mathf.Max(from + 10f, to);
                        definition.pieces[i] = span;
                        EditorUtility.SetDirty(definition);
                    }
                    if (GUILayout.Button("x", GUILayout.Width(20))) remove = i;
                }
            }
            if (remove >= 0)
            {
                Undo.RecordObject(definition, "Remove Piece");
                definition.pieces.RemoveAt(remove);
                EditorUtility.SetDirty(definition);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Back to the recipe"))
                {
                    Undo.RecordObject(definition, "Pieces From Recipe");
                    definition.pieces.Clear();
                    EditorUtility.SetDirty(definition);
                }
                if (GUILayout.Button("Rebuild")) Generate(generator);
            }
            Toggle(EditPieces, "Drag piece ends in the scene (rebuilds on release)", false);
        }

        bool dragged;

        void OnSceneGUI()
        {
            var generator = (CombatTrackGenerator)target;
            var definition = generator.Definition;
            var plan = generator.LastBuild?.plan;
            if (!On(EditPieces, false) || !definition || plan == null || definition.pieces == null || definition.pieces.Count == 0) return;
            var matrix = generator.transform.localToWorldMatrix;
            for (int i = 0; i < definition.pieces.Count; i++)
            {
                var span = definition.pieces[i];
                for (int end = 0; end < 2; end++)
                {
                    float along = end == 0 ? span.from : span.to;
                    var local = SeamBlend.Interpolate(plan, along, out _).position;
                    var world = matrix.MultiplyPoint3x4(local) + Vector3.up * 2f;
                    float size = HandleUtility.GetHandleSize(world) * 0.12f;
                    Handles.color = Colour(span.piece);
                    EditorGUI.BeginChangeCheck();
                    var moved = Handles.FreeMoveHandle(world, size, Vector3.zero, Handles.SphereHandleCap);
                    if (!EditorGUI.EndChangeCheck()) continue;
                    // onto the road: the nearest sample's distance, kept on the same lap as before
                    var p = generator.transform.InverseTransformPoint(moved);
                    float to = RaceExtrasPlanner.Along(plan, p);
                    if (to - along > plan.length * 0.5f) to -= plan.length;
                    else if (along - to > plan.length * 0.5f) to += plan.length;
                    Undo.RecordObject(definition, "Move Piece End");
                    if (end == 0) span.from = Mathf.Min(to, span.to - 10f);
                    else span.to = Mathf.Max(to, span.from + 10f);
                    definition.pieces[i] = span;
                    EditorUtility.SetDirty(definition);
                    dragged = true;
                }
            }
            if (dragged && Event.current.type == EventType.MouseUp)
            {
                dragged = false;
                Generate(generator);
            }
        }

        static Color Colour(string piece) => Color.HSVToRGB(Mathf.Repeat((piece?.GetHashCode() ?? 0) * 0.000137f, 1f), 0.8f, 1f);

        static void Generate(CombatTrackGenerator generator)
        {
            var build = generator.Generate();
            Debug.Log("[CombatGen] " + Report(build));
            SceneView.RepaintAll();
        }

        public static string Report(CombatBuild build)
        {
            var plan = build.plan;
            var text = new StringBuilder();
            text.Append($"Seed {plan.seed}");
            if (plan.skeleton?.points != null)
                text.Append($", loop attempt {plan.skeleton.attempt + 1}, {plan.controlPoints.Count} points, {plan.length:0} m, " +
                            $"{plan.samples.Length} samples");
            if (plan.analysis != null) text.Append($", lap ≈ {plan.analysis.lapTime:0} s");
            text.AppendLine();
            if (plan.edgeRuns != null)
                foreach (bool right in new[] { false, true })
                {
                    var runs = plan.edgeRuns.Where(r => r.right == right).ToList();
                    text.AppendLine($"{(right ? "Right" : "Left")} edge: {runs.Count} stretches — " +
                                    string.Join(", ", runs.GroupBy(r => EdgeKinds.IdAt(r.kind)).Select(g => $"{g.Key} {g.Count()}")) +
                                    $", longest {runs.Max(r => r.to - r.from):0} m");
                }
            if (plan.surfaces != null)
                text.AppendLine($"Road: {RoadSurfacePlanner.Runs(plan.surfaces).Count} surface stretches, " +
                                $"{plan.surfaces.Count(s => s == RoadSurface.Dirt) * 100 / Mathf.Max(1, plan.surfaces.Length)}% dirt");
            if (build.root)
                text.AppendLine($"{build.roadChunks.Count} road chunks, {build.vertexCount} vertices, {build.scatterCount} trees and rocks");
            if (build.sightOpen != null)
                text.AppendLine($"Sight: 80 m ahead in view on {build.sightShare:P0} of the lap, longest open {build.sightLongestOpen:0.0} s; " +
                                $"{build.cornerCuts.Count} corner cuts blocked");
            text.AppendLine("Times: " + string.Join(", ", build.stageTimes.Select(t => $"{t.stage} {t.ms:0} ms")) +
                            $" — total {build.milliseconds:0} ms");
            foreach (var issue in plan.issues.OrderByDescending(i => i.severity))
                text.AppendLine((issue.severity == TrackIssueSeverity.Error ? "ERROR " : "warn ") + issue.message);
            return text.ToString().TrimEnd();
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        static void DrawViews(CombatTrackGenerator generator, GizmoType type)
        {
            var build = generator.LastBuild;
            if (build?.plan?.samples == null) return;
            var matrix = generator.transform.localToWorldMatrix;
            if (On(ViewEdges, true)) DrawEdges(generator);
            if (On(ViewPieces, true)) DrawPieces(build, matrix);
            if (On(ViewBoxes, false)) DrawBoxes(build, matrix);
            if (On(ViewFalls, false)) DrawFalls(build, matrix);
            if (On(ViewSight, false)) DrawSight(build, matrix);
            if (On(ViewJumps, false)) DrawJumps(build, matrix);
            if (On(ViewCuts, true)) DrawCuts(build, matrix);
        }

        static void DrawPieces(CombatBuild build, Matrix4x4 matrix)
        {
            var plan = build.plan;
            foreach (var span in plan.pieces)
            {
                Handles.color = Gizmos.color = Colour(span.piece);
                var points = new System.Collections.Generic.List<Vector3>();
                for (float along = span.from; along <= span.to; along += 4f)
                    points.Add(matrix.MultiplyPoint3x4(SeamBlend.Interpolate(plan, along, out _).position) + Vector3.up * 3f);
                if (points.Count > 1) Handles.DrawAAPolyLine(6f, points.ToArray());
                var middle = matrix.MultiplyPoint3x4(SeamBlend.Interpolate(plan, 0.5f * (span.from + span.to), out _).position);
                Handles.Label(middle + Vector3.up * 8f, $"{span.piece} {Mathf.Repeat(span.from, plan.length):0}–{Mathf.Repeat(span.to, plan.length):0}");
            }
        }

        static CombatBuild extrasFor;
        static RaceExtras extras;

        static void DrawBoxes(CombatBuild build, Matrix4x4 matrix)
        {
            if (extrasFor != build)
            {
                extras = RaceExtrasPlanner.Plan(build.plan);
                extrasFor = build;
            }
            foreach (var spot in extras.spots)
            {
                Gizmos.color = spot.airborne ? new Color(0.3f, 0.7f, 1f) : spot.reward ? new Color(1f, 0.8f, 0.2f) : Color.white;
                Gizmos.DrawSphere(matrix.MultiplyPoint3x4(spot.position) + Vector3.up * 1.3f, 0.7f);
            }
            Gizmos.color = new Color(0.2f, 0.9f, 1f);
            foreach (var pad in extras.pads)
                Gizmos.DrawWireCube(matrix.MultiplyPoint3x4(pad.position), new Vector3(pad.halfWidth * 2f, 0.2f, pad.halfLength * 2f));
        }

        static void DrawFalls(CombatBuild build, Matrix4x4 matrix)
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);
            foreach (var zone in build.plan.fallZones)
            {
                var keep = Gizmos.matrix;
                var forward = zone.forward.sqrMagnitude > 1e-4f ? zone.forward : Vector3.forward;
                Gizmos.matrix = matrix * Matrix4x4.TRS(zone.centre, Quaternion.LookRotation(forward, Vector3.up), Vector3.one);
                Gizmos.DrawWireCube(Vector3.zero, zone.halfSize * 2f);
                Gizmos.matrix = keep;
            }
        }

        static void DrawSight(CombatBuild build, Matrix4x4 matrix)
        {
            var open = build.sightOpen;
            var samples = build.plan.samples;
            if (open == null || open.Length != samples.Length) return;
            for (int i = 0; i < samples.Length; i++)
            {
                int j = (i + 1) % samples.Length;
                Gizmos.color = open[i] ? new Color(0.3f, 1f, 0.3f) : new Color(1f, 0.25f, 0.2f);
                Gizmos.DrawLine(matrix.MultiplyPoint3x4(samples[i].position) + Vector3.up * 2f,
                    matrix.MultiplyPoint3x4(samples[j].position) + Vector3.up * 2f);
            }
        }

        // a car leaving the crest's top (or the ramp's lip) at the slowest likely speed and the planner's, falling under gravity
        static void DrawJumps(CombatBuild build, Matrix4x4 matrix)
        {
            var plan = build.plan;
            foreach (var span in plan.pieces)
            {
                float lip;
                float angle;
                if (span.piece == "crest-jump")
                {
                    lip = span.from + CrestJumpPiece.Rise;
                    angle = 0f;
                }
                else if (span.piece == "ramp")
                {
                    lip = span.from + RampPiece.RampLength;
                    angle = Mathf.Atan(RampPiece.RampHeight / RampPiece.RampLength);
                }
                else continue;
                var s = SeamBlend.Interpolate(plan, lip, out _);
                float fast = plan.analysis.speed[plan.SampleAt(lip)];
                foreach (float v in new[] { 0.8f * fast, fast })
                {
                    Gizmos.color = v < fast ? new Color(1f, 0.6f, 0.2f) : new Color(0.3f, 0.9f, 1f);
                    var start = s.position + Vector3.up * (span.piece == "ramp" ? RampPiece.RampHeight : 0.5f);
                    var forward = new Vector3(s.tangent.x, 0f, s.tangent.z).normalized;
                    var velocity = forward * (v * Mathf.Cos(angle)) + Vector3.up * (v * Mathf.Sin(angle));
                    var previous = start;
                    for (float t = 0.05f; t < 3f; t += 0.05f)
                    {
                        var p = start + velocity * t + 0.5f * Physics.gravity * t * t;
                        Gizmos.DrawLine(matrix.MultiplyPoint3x4(previous), matrix.MultiplyPoint3x4(p));
                        previous = p;
                        var below = SeamBlend.Interpolate(plan, lip + Vector3.Dot(p - start, forward), out _).position;
                        if (p.y < below.y) break;
                    }
                }
            }
        }

        static void DrawCuts(CombatBuild build, Matrix4x4 matrix)
        {
            Gizmos.color = Color.red;
            foreach (var (from, to) in build.cornerCuts)
                Gizmos.DrawLine(matrix.MultiplyPoint3x4(from) + Vector3.up * 2f, matrix.MultiplyPoint3x4(to) + Vector3.up * 2f);
        }

        // the planned edges along the shoulder's outer line, coloured by kind, so the stretches can be checked from above
        static void DrawEdges(CombatTrackGenerator generator)
        {
            var plan = generator.LastBuild?.plan;
            if (plan?.left == null || plan.samples == null) return;
            var matrix = generator.transform.localToWorldMatrix;
            foreach (bool right in new[] { false, true })
            {
                var profiles = right ? plan.right : plan.left;
                for (int i = 0; i < plan.samples.Length; i++)
                {
                    int j = (i + 1) % plan.samples.Length;
                    Gizmos.color = Colour(profiles[i].kindA);
                    Gizmos.DrawLine(matrix.MultiplyPoint3x4(Edge(plan.samples[i], profiles[i], right)),
                        matrix.MultiplyPoint3x4(Edge(plan.samples[j], profiles[j], right)));
                }
            }
        }

        static Vector3 Edge(TrackSample s, EdgeProfile p, bool right)
        {
            float lateral = (right ? s.widthRight : s.widthLeft) + p.shoulder + p.verge;
            return s.PointAt(right ? lateral : -lateral) + Vector3.up * 1.5f;
        }

        static Color Colour(int kind) => Color.HSVToRGB(Mathf.Repeat(kind * 0.31f + 0.08f, 1f), 0.85f, 1f);
    }
}
