using UnityEditor;
using UnityEngine;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>Inspector and scene tools: control points edited in the scene, live rebuild, debug views</summary>
    [CustomEditor(typeof(TrackGenerator))]
    public class TrackGeneratorEditor : Editor
    {
        enum DebugView { None, Curvature, Speed, Grade, Bank }

        const string PrefsPrefix = "CarParty.TrackGen.";

        static int selected = -1;
        static bool autoRebuild = true;
        static bool autoTerrain;
        bool terrainStale;
        static bool showFrames;
        static bool showSamples;
        static bool showRacingLine = true;
        static bool showCorners = true;
        static bool showBrakeZones = true;
        static bool showBarrierLine = true;
        static bool showRaceLayout = true;
        static DebugView debugView = DebugView.Curvature;

        TrackGenerator generator;
        Editor definitionEditor;
        bool rebuildPending;

        void OnEnable()
        {
            generator = (TrackGenerator)target;
            autoRebuild = EditorPrefs.GetBool(PrefsPrefix + "autoRebuild", true);
            autoTerrain = EditorPrefs.GetBool(PrefsPrefix + "autoTerrain", false);
            showFrames = EditorPrefs.GetBool(PrefsPrefix + "showFrames", false);
            showSamples = EditorPrefs.GetBool(PrefsPrefix + "showSamples", false);
            showRacingLine = EditorPrefs.GetBool(PrefsPrefix + "showRacingLine", true);
            showCorners = EditorPrefs.GetBool(PrefsPrefix + "showCorners", true);
            showBrakeZones = EditorPrefs.GetBool(PrefsPrefix + "showBrakeZones", true);
            showBarrierLine = EditorPrefs.GetBool(PrefsPrefix + "showBarrierLine", true);
            showRaceLayout = EditorPrefs.GetBool(PrefsPrefix + "showRaceLayout", true);
            debugView = (DebugView)EditorPrefs.GetInt(PrefsPrefix + "debugView", (int)DebugView.Curvature);
            Undo.undoRedoPerformed += OnUndoRedo;
            if (generator.LastResult == null && generator.Definition) generator.Analyse();
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            if (definitionEditor) DestroyImmediate(definitionEditor);
        }

        void OnUndoRedo() => RequestRebuild();

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("definition"));
            materialsFoldout = EditorGUILayout.Foldout(materialsFoldout, "Materials", true);
            if (materialsFoldout)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("roadMaterial"), new GUIContent("Asphalt"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("edgeLineMaterial"), new GUIContent("Edge Line"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("kerbMaterial"), new GUIContent("Kerb"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("grassMaterial"), new GUIContent("Grass"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("gravelMaterial"), new GUIContent("Gravel"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("runoffMaterial"), new GUIContent("Run-off"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("tyreWallMaterial"), new GUIContent("Tyre Wall"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("armcoMaterial"), new GUIContent("Armco"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("concreteMaterial"), new GUIContent("Concrete Wall"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("seatMaterial"), new GUIContent("Grandstand Seats"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("boardMaterial"), new GUIContent("Brake Board"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("stripeMaterial"), new GUIContent("Brake Board Stripes"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("marshalMaterial"), new GUIContent("Marshal Post"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("decalMaterial"), new GUIContent("Marks (decal atlas)"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("coneMaterial"), new GUIContent("Cone"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("terrainMaterial"), new GUIContent("Terrain"));
                }
            }
            EditorGUILayout.PropertyField(serializedObject.FindProperty("validation"), true);
            bool ownChanged = EditorGUI.EndChangeCheck();
            serializedObject.ApplyModifiedProperties();

            var definition = generator.Definition;
            if (!definition)
            {
                EditorGUILayout.HelpBox("Assign a Track Definition, or make a new one.", MessageType.Info);
                if (GUILayout.Button("New Track Definition")) TrackGenMenu.CreateDefinitionFor(generator);
                return;
            }

            DrawGizmosWarning();
            DrawSetupHints();
            if (BiomeTabs.Draw(generator)) Rebuild(full: true, withTerrain: true);
            DrawBuildControls();
            DrawStats();
            DrawPerformance();
            DrawSectionPreview();
            DrawSelectedPoint(definition);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Definition", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            CreateCachedEditor(definition, null, ref definitionEditor);
            definitionEditor.OnInspectorGUI();
            if (EditorGUI.EndChangeCheck() || ownChanged) RequestRebuild();

            FlushRebuild();
        }

        static bool materialsFoldout;

        void DrawSetupHints()
        {
            var t = generator.transform;
            if (t.rotation != Quaternion.identity || (t.lossyScale - Vector3.one).sqrMagnitude > 1e-6f)
                EditorGUILayout.HelpBox("Keep the generator unrotated and unscaled: a Unity terrain ignores its parents' rotation and scale, so the land would not line up with the track.",
                    MessageType.Warning);
            if (TrackGenMenu.MissingMaterials(generator))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox("Some bands, barriers or trackside things have no material, or the track has no biome.", MessageType.Info);
                    if (GUILayout.Button("Fill\nMissing", GUILayout.Width(64), GUILayout.ExpandHeight(true)))
                    {
                        TrackGenMenu.FillMissingMaterials(generator);
                        RequestRebuild();
                    }
                }
            }
            if (!TrackGenMenu.HasGameSurfaces(generator))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox("Not hooked up to the game: tyres won't feel the bands, and the race won't find the track.", MessageType.Warning);
                    if (GUILayout.Button("Hook\nUp", GUILayout.Width(64), GUILayout.ExpandHeight(true)))
                    {
                        TrackGenMenu.AddGameSurfaces(generator);
                        RequestRebuild();
                    }
                }
            }
        }

        // with Gizmos off Unity draws none of the scene handles
        static void DrawGizmosWarning()
        {
            var view = SceneView.lastActiveSceneView;
            if (!view || view.drawGizmos) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.HelpBox("Gizmos are off in the Scene view, so the debug views and point handles are hidden.",
                    MessageType.Warning);
                if (GUILayout.Button("Turn On\nGizmos", GUILayout.Width(64), GUILayout.ExpandHeight(true)))
                {
                    view.drawGizmos = true;
                    view.Repaint();
                }
            }
        }

        void DrawSeed()
        {
            var definition = generator.Definition;
            if (definition.terrain == null) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                int seed = EditorGUILayout.IntField(new GUIContent("Seed", "Hills, forest and marks."), definition.terrain.seed);
                bool roll = GUILayout.Button(new GUIContent("New", "A random seed, and the land rebuilt."), GUILayout.Width(44));
                if (roll) seed = Random.Range(1, 100000);
                if (EditorGUI.EndChangeCheck() || roll)
                {
                    Undo.RecordObject(definition, "Change Seed");
                    definition.terrain.seed = seed;
                    EditorUtility.SetDirty(definition);
                    Rebuild(full: true, withTerrain: true);
                }
            }
        }

        static bool performanceFoldout;

        void DrawPerformance()
        {
            var result = generator.LastResult;
            if (result == null || (result.stageTimes.Count == 0 && result.costs.Count == 0)) return;
            performanceFoldout = EditorGUILayout.Foldout(performanceFoldout, "Performance", true);
            if (!performanceFoldout) return;
            using (new EditorGUI.IndentLevelScope())
            {
                foreach (var (stage, ms) in result.stageTimes)
                    EditorGUILayout.LabelField(stage, $"{ms:0} ms", EditorStyles.miniLabel);
                EditorGUILayout.Space(2);
                EditorGUILayout.LabelField("Part", "renderers · slots · shadows · triangles · colliders", EditorStyles.miniBoldLabel);
                int slots = 0, tris = 0;
                foreach (var c in result.costs)
                {
                    if (c.renderers == 0 && c.colliders == 0) continue;
                    string lods = c.lodGroups > 0 ? $" · {c.lodGroups} LOD" : "";
                    EditorGUILayout.LabelField(c.part, $"{c.renderers} · {c.materialSlots} · {c.shadowCasters} · {c.triangles:N0} · {c.colliders}{lods}", EditorStyles.miniLabel);
                    slots += c.materialSlots;
                    tris += c.triangles;
                }
                EditorGUILayout.LabelField("All (up close)", $"{slots} draw slots · {tris:N0} triangles · {result.treeInstances:N0} trees", EditorStyles.miniBoldLabel);
            }
        }

        static bool sectionFoldout;
        static float sectionDistance;

        /// <summary>Cross-section at a distance along the track, drawn to scale with racing line and estimated speed</summary>
        void DrawSectionPreview()
        {
            var result = generator.LastResult;
            if (result?.samples == null || result.sections == null) return;
            sectionFoldout = EditorGUILayout.Foldout(sectionFoldout, "Cross Section", true);
            if (!sectionFoldout) return;
            EditorGUI.BeginChangeCheck();
            sectionDistance = EditorGUILayout.Slider("At (m)", sectionDistance, 0f, result.length);
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();

            int i = SampleNear(result.samples, sectionDistance);
            var s = result.samples[i];
            var sec = result.sections[i];
            float leftExtent = s.widthLeft + sec.left.Beyond + sec.left.barrierGap;
            float rightExtent = s.widthRight + sec.right.Beyond + sec.right.barrierGap;

            var rect = GUILayoutUtility.GetRect(10f, 70f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, new Color(0.13f, 0.13f, 0.14f));
            float scale = (rect.width - 8f) / Mathf.Max(1f, leftExtent + rightExtent);
            float X(float lateral) => rect.x + 4f + (lateral + leftExtent) * scale;
            float y = rect.y + 30f, h = 18f;

            void Band(float from, float to, Color color)
            {
                if (to - from <= 0.001f) return;
                EditorGUI.DrawRect(new Rect(X(from), y, Mathf.Max(1f, (to - from) * scale), h), color);
            }
            Color asphalt = new(0.32f, 0.33f, 0.35f), line = Color.white, kerb = new(0.85f, 0.15f, 0.15f), grass = new(0.3f, 0.55f, 0.22f),
                gravel = new(0.8f, 0.72f, 0.55f), runoff = new(0.35f, 0.42f, 0.55f), barrier = new(1f, 0.55f, 0.1f);
            Band(-s.widthLeft, s.widthRight, asphalt);
            foreach (bool right in new[] { false, true })
            {
                var side = sec.Side(right);
                float road = right ? s.widthRight : s.widthLeft;
                float sign = right ? 1f : -1f;
                void SideBand(float a, float b, Color c) => Band(Mathf.Min(sign * a, sign * b), Mathf.Max(sign * a, sign * b), c);
                SideBand(road - side.line, road, line);
                SideBand(road, road + side.kerb, kerb);
                SideBand(road + side.kerb, road + side.kerb + side.grass, grass);
                SideBand(road + side.kerb + side.grass, road + side.Beyond, side.outerType == BandType.Runoff ? runoff : gravel);
                float wall = sign * (road + side.Beyond + side.barrierGap);
                EditorGUI.DrawRect(new Rect(X(wall) - (right ? 2f : 0f), y - 10f, 2f, h + 10f), barrier);
            }
            EditorGUI.DrawRect(new Rect(X(0f), y - 4f, 1f, h + 8f), new Color(1f, 1f, 1f, 0.5f));
            var a = result.analysis;
            if (a?.racingLineOffset != null)
                EditorGUI.DrawRect(new Rect(X(a.racingLineOffset[i]) - 1f, y - 6f, 3f, h + 12f), Color.yellow);

            var label = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = new Color(0.85f, 0.85f, 0.85f) } };
            string speed = a?.speed != null ? $" · {a.speed[i] * 3.6f:0} km/h" : "";
            GUI.Label(new Rect(rect.x + 4f, rect.y + 2f, rect.width, 16f),
                $"{s.distance:0} m · road {s.widthLeft + s.widthRight:0.0} m · bank {s.bank:0.0}° · grade {s.grade * 100f:0.0}%{speed}", label);
            GUI.Label(new Rect(rect.x + 4f, y + h + 2f, rect.width, 16f),
                $"L: kerb {sec.left.kerb:0.0} grass {sec.left.grass:0.0} {Outer(sec.left)}    R: kerb {sec.right.kerb:0.0} grass {sec.right.grass:0.0} {Outer(sec.right)}", label);
        }

        static string Outer(SideBands side) => side.outer > 0f ? $"{(side.outerType == BandType.Runoff ? "run-off" : "gravel")} {side.outer:0.0}" : "";

        static int SampleNear(TrackSample[] samples, float distance)
        {
            int lo = 0, hi = samples.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (samples[mid].distance <= distance) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }

        void DrawBuildControls()
        {
            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Generate", GUILayout.Height(26))) Rebuild(full: true, withTerrain: true);
                if (GUILayout.Button(new GUIContent("Road Only", "Everything but the land, trees and bridges: quick."), GUILayout.Height(26), GUILayout.Width(80)))
                    Rebuild(full: true, withTerrain: false);
                if (GUILayout.Button("Clear", GUILayout.Height(26), GUILayout.Width(60)))
                {
                    Undo.RegisterFullObjectHierarchyUndo(generator.gameObject, "Clear Track");
                    generator.Clear();
                }
            }
            DrawSeed();

            EditorGUI.BeginChangeCheck();
            autoRebuild = EditorGUILayout.Toggle(new GUIContent("Auto Rebuild", "Rebuild the road whenever the track changes."), autoRebuild);
            using (new EditorGUI.DisabledScope(!autoRebuild))
                autoTerrain = EditorGUILayout.Toggle(new GUIContent("  …Terrain Too", "Also rebuild the land and bridges on every change (slower). Off: press Generate for them."), autoTerrain);
            if (terrainStale)
                EditorGUILayout.HelpBox("The land and bridges were built for an older shape of the track: press Generate.", MessageType.Info);
            debugView = (DebugView)EditorGUILayout.EnumPopup("Debug View", debugView);
            showFrames = EditorGUILayout.Toggle(new GUIContent("Show Frames", "Tangent (blue), right (red) and up (green) at every sample."), showFrames);
            showSamples = EditorGUILayout.Toggle("Show Samples", showSamples);
            showRacingLine = EditorGUILayout.Toggle(new GUIContent("Show Racing Line", "The least-bending line through the road, coloured by estimated speed."), showRacingLine);
            showCorners = EditorGUILayout.Toggle(new GUIContent("Show Corners", "T1, T2... at each apex with radius, turn and apex speed."), showCorners);
            showBrakeZones = EditorGUILayout.Toggle(new GUIContent("Show Brake Zones", "Where the estimated driver brakes (red bars across the road)."), showBrakeZones);
            showBarrierLine = EditorGUILayout.Toggle(new GUIContent("Show Barrier Line", "Where the barriers stand: past every band, by the barrier gap (orange)."), showBarrierLine);
            showRaceLayout = EditorGUILayout.Toggle(new GUIContent("Show Race Layout", "Gates (cyan, barrier to barrier) and the starting grid."), showRaceLayout);
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetBool(PrefsPrefix + "autoRebuild", autoRebuild);
                EditorPrefs.SetBool(PrefsPrefix + "autoTerrain", autoTerrain);
                EditorPrefs.SetBool(PrefsPrefix + "showFrames", showFrames);
                EditorPrefs.SetBool(PrefsPrefix + "showSamples", showSamples);
                EditorPrefs.SetBool(PrefsPrefix + "showRacingLine", showRacingLine);
                EditorPrefs.SetBool(PrefsPrefix + "showCorners", showCorners);
                EditorPrefs.SetBool(PrefsPrefix + "showBrakeZones", showBrakeZones);
                EditorPrefs.SetBool(PrefsPrefix + "showBarrierLine", showBarrierLine);
                EditorPrefs.SetBool(PrefsPrefix + "showRaceLayout", showRaceLayout);
                EditorPrefs.SetInt(PrefsPrefix + "debugView", (int)debugView);
                SceneView.RepaintAll();
            }
        }

        void DrawStats()
        {
            var result = generator.LastResult;
            if (result == null) return;
            if (result.samples != null)
            {
                float minRadius = float.PositiveInfinity, maxGrade = 0f;
                foreach (var s in result.samples)
                {
                    minRadius = Mathf.Min(minRadius, s.Radius);
                    maxGrade = Mathf.Max(maxGrade, Mathf.Abs(s.grade));
                }
                string environment = result.terrainBuilt && result.terrain
                    ? $"\n{result.scatterCount:N0} trees and rocks · {result.trackside.FindAll(p => p.kind == TracksideKind.Grandstand).Count} grandstands · " +
                      $"{result.trackside.FindAll(p => p.kind == TracksideKind.BrakeBoard).Count} brake boards · {result.trackside.FindAll(p => p.kind == TracksideKind.MarshalPost).Count} marshal posts"
                    : "";
                if (result.marks.Count > 0 || result.loose.Count > 0)
                    environment += $"\n{result.marks.Count} marks (skids, marbles, gravel, dirt) · {result.loose.Count} loose cones and tyres";
                string mesh = result.chunkCount > 0
                    ? $"\n{result.chunkCount} chunks, {result.vertexCount:N0} vertices, {result.triangleCount:N0} triangles"
                    : "";
                string drive = "";
                var a = result.analysis;
                if (a?.speed != null)
                {
                    int chicanes = a.corners.FindAll(c => c.chicane).Count, hairpins = a.corners.FindAll(c => c.hairpin).Count;
                    drive = $"\n{a.corners.Count} corners ({hairpins} hairpins, {chicanes} in chicanes) · {a.brakeZones.Count} brake zones · {a.crossings.Count} crossings" +
                            $"\nLap ≈ {FormatTime(a.lapTime)} · top {Kmh(a.maxSpeed)} · slowest {Kmh(a.minSpeed)} · average {Kmh(result.length / Mathf.Max(0.1f, a.lapTime))}";
                }
                EditorGUILayout.HelpBox(
                    $"Length {result.length:N0} m · {result.samples.Length} samples · tightest bend {minRadius:0.0} m · steepest {maxGrade * 100f:0.0}%{drive}{environment}{mesh}\nBuilt in {result.milliseconds:0.0} ms",
                    MessageType.None);
                DrawCornerTable(result);
            }
            foreach (var issue in result.issues)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox(issue.message,
                        issue.severity == TrackIssueSeverity.Error ? MessageType.Error : MessageType.Warning);
                    if (result.samples != null && GUILayout.Button("Show", GUILayout.Width(48), GUILayout.ExpandHeight(true)))
                        FrameSample(result.samples[(issue.fromSample + issue.toSample) / 2]);
                }
            }
        }

        static bool cornersFoldout;

        void DrawCornerTable(TrackBuildResult result)
        {
            var a = result.analysis;
            if (a?.corners == null || a.corners.Count == 0) return;
            cornersFoldout = EditorGUILayout.Foldout(cornersFoldout, "Corners", true);
            if (!cornersFoldout) return;
            foreach (var c in a.corners)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    string dir = c.direction > 0 ? "R" : "L";
                    EditorGUILayout.LabelField(
                        $"{c.Label}  {dir} {c.turnDegrees:0}°  r {c.minRadius:0} m  {c.Kind}  {Kmh(c.approachSpeed)} → {Kmh(c.apexSpeed)}",
                        EditorStyles.miniLabel);
                    if (GUILayout.Button("Show", EditorStyles.miniButton, GUILayout.Width(44)))
                        FrameSample(result.samples[c.apex]);
                }
            }
        }

        static string Kmh(float metresPerSecond) => $"{metresPerSecond * 3.6f:0} km/h";

        static string FormatTime(float seconds) => $"{(int)(seconds / 60f)}:{seconds % 60f:00.0}";

        void DrawSelectedPoint(TrackDefinition definition)
        {
            if (selected < 0 || selected >= definition.controlPoints.Count) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Control Point {selected}", EditorStyles.boldLabel);
            var point = definition.controlPoints[selected];

            EditorGUI.BeginChangeCheck();
            Vector3 position = EditorGUILayout.Vector3Field("Position", point.position);
            float bank = EditorGUILayout.Slider("Bank", point.bank, -30f, 30f);
            float left = EditorGUILayout.FloatField("Width Left", point.widthLeft);
            float right = EditorGUILayout.FloatField("Width Right", point.widthRight);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(definition, "Edit Control Point");
                point.position = position;
                point.bank = bank;
                point.widthLeft = Mathf.Max(TrackDefinition.MinHalfWidth, left);
                point.widthRight = Mathf.Max(TrackDefinition.MinHalfWidth, right);
                EditorUtility.SetDirty(definition);
                RequestRebuild();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Insert After")) InsertAfter(definition, selected);
                using (new EditorGUI.DisabledScope(definition.controlPoints.Count <= definition.MinimumPoints))
                    if (GUILayout.Button("Delete")) Delete(definition, selected);
                if (GUILayout.Button("Frame")) FramePoint(point.position);
            }
        }

        void OnSceneGUI()
        {
            var definition = generator.Definition;
            if (!definition || definition.controlPoints == null) return;

            using (new Handles.DrawingScope(generator.transform.localToWorldMatrix))
            {
                DrawDebug();
                DrawSectionMarker();
                InsertOnShiftClick(definition);
                DrawPointHandles(definition);
                DrawCornerLabels();
                DrawPitHandle(definition);
            }
            FlushRebuild();
        }

        /// <summary>The pit lane: drawn along its length, its middle dragged along the track to move it.</summary>
        void DrawPitHandle(TrackDefinition definition)
        {
            var result = generator.LastResult;
            if (definition.pit == null || !definition.pit.enabled || result?.samples == null) return;
            var pit = result.pit;
            if (pit != null)
            {
                var line = new TrackLine(result.samples, definition.closed, result.length);
                Handles.color = new Color(1f, 0.85f, 0.2f);
                var inner = new Vector3[pit.samples.Length];
                var outer = new Vector3[pit.samples.Length];
                for (int k = 0; k < pit.samples.Length; k++)
                {
                    inner[k] = pit.Point(line, k, pit.inner[k]) + Vector3.up * 0.3f;
                    outer[k] = pit.Point(line, k, pit.outer[k]) + Vector3.up * 0.3f;
                }
                Handles.DrawAAPolyLine(4f, inner);
                Handles.DrawAAPolyLine(4f, outer);
            }
            int at = SampleNear(result.samples, Mathf.Repeat(definition.pit.at, result.length));
            var position = result.samples[at].position + Vector3.up * 1.5f;
            float size = HandleUtility.GetHandleSize(position) * 0.15f;
            Handles.color = new Color(1f, 0.85f, 0.2f);
            Handles.Label(position + Vector3.up * size * 4f, "Pit", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            var moved = Handles.FreeMoveHandle(position, size * 1.6f, Vector3.zero, Handles.SphereHandleCap);
            if (!EditorGUI.EndChangeCheck()) return;
            // the nearest point of the centre line to where it was dragged
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < result.samples.Length; i++)
            {
                var d = result.samples[i].position - moved;
                d.y = 0f;
                if (d.sqrMagnitude < bestDistance)
                {
                    bestDistance = d.sqrMagnitude;
                    best = i;
                }
            }
            Undo.RecordObject(definition, "Move Pit");
            definition.pit.at = result.samples[best].distance;
            EditorUtility.SetDirty(definition);
            RequestRebuild();
        }

        void DrawSectionMarker()
        {
            var result = generator.LastResult;
            if (!sectionFoldout || result?.samples == null || result.sections == null) return;
            int i = SampleNear(result.samples, sectionDistance);
            var s = result.samples[i];
            var sec = result.sections[i];
            Handles.color = Color.magenta;
            Handles.DrawAAPolyLine(6f, s.PointAt(-(s.widthLeft + sec.left.Beyond)) + s.up * 0.3f, s.PointAt(s.widthRight + sec.right.Beyond) + s.up * 0.3f);
        }

        /// <summary>Shift + click on the centre line puts a control point there (between the two it falls between).</summary>
        void InsertOnShiftClick(TrackDefinition definition)
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (!e.shift) return;
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
            var result = generator.LastResult;
            if (result?.samples == null || e.type != EventType.MouseDown || e.button != 0) return;

            int nearest = -1;
            float best = 20f; // pixels
            for (int i = 0; i < result.samples.Length; i++)
            {
                float d = Vector2.Distance(HandleUtility.WorldToGUIPoint(result.samples[i].position), e.mousePosition);
                if (d < best)
                {
                    best = d;
                    nearest = i;
                }
            }
            if (nearest < 0) return;
            var s = result.samples[nearest];
            int after = Mathf.Clamp(Mathf.FloorToInt(s.u), 0, definition.controlPoints.Count - 1);
            Undo.RecordObject(definition, "Insert Control Point");
            var point = definition.controlPoints[after].Clone();
            point.position = s.position;
            point.widthLeft = s.widthLeft;
            point.widthRight = s.widthRight;
            point.bank = s.bank;
            definition.controlPoints.Insert(after + 1, point);
            selected = after + 1;
            EditorUtility.SetDirty(definition);
            RequestRebuild();
            e.Use();
        }

        void DrawPointHandles(TrackDefinition definition)
        {
            var points = definition.controlPoints;
            var result = generator.LastResult;
            for (int i = 0; i < points.Count; i++)
            {
                var point = points[i];
                float size = HandleUtility.GetHandleSize(point.position) * 0.12f;
                Handles.color = i == selected ? Color.yellow : (i == 0 ? new Color(0.3f, 1f, 0.4f) : Color.white);
                if (Handles.Button(point.position, Quaternion.identity, size, size * 1.3f, Handles.SphereHandleCap))
                {
                    selected = i;
                    Repaint();
                }
                // point numbers only close up or selected: zoomed out they bury everything
                if (i == selected || HandleUtility.GetHandleSize(point.position) < PointLabelMaxHandleSize)
                    Handles.Label(point.position + Vector3.up * size * 3f, i.ToString(), EditorStyles.whiteMiniLabel);
            }

            if (selected < 0 || selected >= points.Count) return;
            var sel = points[selected];

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(sel.position, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(definition, "Move Control Point");
                sel.position = moved;
                EditorUtility.SetDirty(definition);
                RequestRebuild();
            }

            if (result?.samples == null || result.samples.Length == 0) return;
            var frame = NearestSample(result.samples, sel.position);
            Handles.color = new Color(1f, 0.6f, 0.1f);
            float handleSize = HandleUtility.GetHandleSize(sel.position) * 0.08f;

            EditorGUI.BeginChangeCheck();
            Vector3 leftEdge = Handles.Slider(sel.position - frame.right * sel.widthLeft, -frame.right, handleSize,
                Handles.CubeHandleCap, 0.1f);
            Vector3 rightEdge = Handles.Slider(sel.position + frame.right * sel.widthRight, frame.right, handleSize,
                Handles.CubeHandleCap, 0.1f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(definition, "Change Road Width");
                sel.widthLeft = Mathf.Max(TrackDefinition.MinHalfWidth, Vector3.Dot(sel.position - leftEdge, frame.right));
                sel.widthRight = Mathf.Max(TrackDefinition.MinHalfWidth, Vector3.Dot(rightEdge - sel.position, frame.right));
                EditorUtility.SetDirty(definition);
                RequestRebuild();
            }
            Handles.DrawLine(sel.position - frame.right * sel.widthLeft, sel.position + frame.right * sel.widthRight);

            Vector3 along = Vector3.ProjectOnPlane(frame.tangent, Vector3.up).normalized;
            if (along.sqrMagnitude > 0.5f)
            {
                Handles.color = new Color(0.6f, 0.9f, 1f);
                var level = Quaternion.LookRotation(along, Vector3.up);
                EditorGUI.BeginChangeCheck();
                var turned = Handles.Disc(level * Quaternion.AngleAxis(-sel.bank, Vector3.forward), sel.position, along,
                    HandleUtility.GetHandleSize(sel.position) * 0.7f, false, 1f);
                if (EditorGUI.EndChangeCheck())
                {
                    Vector3 up = turned * Vector3.up;
                    float bank = -Vector3.SignedAngle(Vector3.up, Vector3.ProjectOnPlane(up, along), along);
                    Undo.RecordObject(definition, "Bank Control Point");
                    sel.bank = Mathf.Clamp(bank, -30f, 30f);
                    EditorUtility.SetDirty(definition);
                    RequestRebuild();
                }
                Handles.Label(sel.position + Vector3.up * HandleUtility.GetHandleSize(sel.position) * 0.8f, $"bank {sel.bank:0.0}°", EditorStyles.miniLabel);
            }

            var e = Event.current;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace) &&
                points.Count > definition.MinimumPoints)
            {
                Delete(definition, selected);
                e.Use();
            }
        }

        void DrawDebug()
        {
            var result = generator.LastResult;
            if (result?.samples == null || result.samples.Length < 2) return;
            var samples = result.samples;
            bool closed = generator.Definition.closed;
            int count = closed ? samples.Length : samples.Length - 1;

            for (int i = 0; i < count; i++)
            {
                var a = samples[i];
                var b = samples[(i + 1) % samples.Length];
                Handles.color = ViewColor(a, result.analysis, i);
                Handles.DrawAAPolyLine(4f, a.position + a.up * 0.05f, b.position + b.up * 0.05f);
                Handles.color = new Color(1f, 1f, 1f, 0.5f);
                Handles.DrawLine(a.LeftEdge, b.LeftEdge);
                Handles.DrawLine(a.RightEdge, b.RightEdge);
            }

            if (showSamples || showFrames)
            {
                foreach (var s in samples)
                {
                    float size = HandleUtility.GetHandleSize(s.position);
                    if (showSamples)
                    {
                        Handles.color = new Color(1f, 1f, 1f, 0.35f);
                        Handles.DrawLine(s.LeftEdge, s.RightEdge);
                    }
                    if (!showFrames) continue;
                    float len = size * 0.4f;
                    Handles.color = Color.blue;
                    Handles.DrawLine(s.position, s.position + s.tangent * len);
                    Handles.color = Color.red;
                    Handles.DrawLine(s.position, s.position + s.right * len);
                    Handles.color = Color.green;
                    Handles.DrawLine(s.position, s.position + s.up * len);
                }
            }

            foreach (var issue in result.issues)
            {
                Handles.color = issue.severity == TrackIssueSeverity.Error ? Color.red : new Color(1f, 0.8f, 0f);
                for (int i = issue.fromSample; i <= issue.toSample && i < samples.Length; i++)
                {
                    var s = samples[i];
                    Handles.DrawAAPolyLine(6f, s.LeftEdge + s.up * 0.1f, s.RightEdge + s.up * 0.1f);
                }
            }

            DrawAnalysis(result, closed);

            var start = samples[0];
            Handles.color = Color.white;
            Handles.DrawAAPolyLine(8f, start.LeftEdge + start.up * 0.1f, start.RightEdge + start.up * 0.1f);
            Handles.ArrowHandleCap(0, start.position + start.up * 0.5f, Quaternion.LookRotation(start.tangent, start.up),
                HandleUtility.GetHandleSize(start.position) * 0.8f, EventType.Repaint);
        }

        void DrawAnalysis(TrackBuildResult result, bool closed)
        {
            var a = result.analysis;
            var samples = result.samples;
            if (a?.speed == null) return;
            int n = samples.Length;

            if (showBrakeZones)
            {
                foreach (var zone in a.brakeZones)
                {
                    float zoneLength = Mathf.Max(1f, zone.length);
                    float lastBar = float.NegativeInfinity;
                    for (int i = zone.from, guard = 0; guard < n; guard++)
                    {
                        float along = Distance(result, zone.from, i);
                        if (along - lastBar >= 4f)
                        {
                            var s = samples[i];
                            Handles.color = Color.Lerp(new Color(1f, 0.6f, 0.6f, 0.6f), new Color(0.9f, 0f, 0f, 0.9f),
                                Mathf.Clamp01(along / zoneLength));
                            Handles.DrawAAPolyLine(3f, s.LeftEdge + s.up * 0.12f, s.RightEdge + s.up * 0.12f);
                            lastBar = along;
                        }
                        int next = i + 1;
                        if (i == zone.to || (!closed && next >= n)) break;
                        i = next % n;
                    }
                }
            }

            if (showBarrierLine && result.sections != null)
            {
                Handles.color = new Color(1f, 0.55f, 0.1f, 0.9f);
                int count = closed ? n : n - 1;
                for (int i = 0; i < count; i++)
                {
                    int j = (i + 1) % n;
                    Handles.DrawAAPolyLine(3f, BarrierPoint(samples[i], result.sections[i], false), BarrierPoint(samples[j], result.sections[j], false));
                    Handles.DrawAAPolyLine(3f, BarrierPoint(samples[i], result.sections[i], true), BarrierPoint(samples[j], result.sections[j], true));
                }
            }

            if (showRaceLayout && result.race != null)
            {
                var race = result.race;
                for (int g = 0; g < race.gates.Length; g++)
                {
                    var pose = race.gates[g];
                    Vector3 across = pose.rotation * Vector3.right * race.gateHalfWidths[g];
                    Handles.color = g == 0 ? Color.white : new Color(0.2f, 0.9f, 1f);
                    Handles.DrawAAPolyLine(g == 0 ? 6f : 3f, pose.position - across + Vector3.up * 0.4f, pose.position + across + Vector3.up * 0.4f);
                    Handles.Label(pose.position + Vector3.up * 3f, g == 0 ? "START" : $"G{g}", EditorStyles.whiteMiniLabel);
                }
                Handles.color = new Color(1f, 1f, 1f, 0.8f);
                foreach (var spawn in race.spawns)
                {
                    var m = Matrix4x4.TRS(spawn.position + Vector3.up * 0.6f, spawn.rotation, new Vector3(2f, 1.2f, 4.2f));
                    using (new Handles.DrawingScope(Handles.matrix * m)) Handles.DrawWireCube(Vector3.zero, Vector3.one);
                }
            }

            if (showRacingLine && a.racingLinePoints != null)
            {
                int count = closed ? n : n - 1;
                for (int i = 0; i < count; i++)
                {
                    int j = (i + 1) % n;
                    Handles.color = SpeedColor(a.speed[i], a);
                    Handles.DrawAAPolyLine(5f, a.racingLinePoints[i] + samples[i].up * 0.15f, a.racingLinePoints[j] + samples[j].up * 0.15f);
                }
            }

            foreach (var crossing in a.crossings)
            {
                Handles.color = new Color(0.4f, 0.8f, 1f);
                var up = samples[crossing.upper].position;
                var low = samples[crossing.lower].position;
                Handles.DrawDottedLine(up, low, 4f);
                Handles.Label(Vector3.Lerp(up, low, 0.5f), $"bridge · {crossing.clearance:0.0} m", EditorStyles.whiteMiniLabel);
            }
        }

        void DrawCornerLabels()
        {
            var result = generator.LastResult;
            var a = result?.analysis;
            if (!showCorners || a?.corners == null || result.samples == null) return;
            var samples = result.samples;
            var style = CornerLabelStyle();
            foreach (var c in a.corners)
            {
                // outside of the bend: the inside of a hairpin is where the other leg runs
                var apex = samples[c.apex];
                Vector3 outside = apex.position + apex.right * (c.direction > 0 ? -apex.widthLeft - 14f : apex.widthRight + 14f);
                Handles.color = c.hairpin ? new Color(1f, 0.3f, 0.3f) : c.chicane ? new Color(1f, 0.8f, 0.2f) : Color.white;
                Handles.DrawDottedLine(apex.position, outside, 3f);
                Handles.Label(outside,
                    $"<b>{c.Label}</b> {(c.direction > 0 ? "R" : "L")} {c.turnDegrees:0}°\n<size=9>r {c.minRadius:0} m · {Kmh(c.apexSpeed)}</size>", style);
            }
        }

        const float PointLabelMaxHandleSize = 40f;

        static GUIStyle cornerLabelStyle;
        static Texture2D cornerLabelBackground;

        static GUIStyle CornerLabelStyle()
        {
            if (cornerLabelStyle != null && cornerLabelBackground) return cornerLabelStyle;
            cornerLabelBackground = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            cornerLabelBackground.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.1f, 0.78f));
            cornerLabelBackground.Apply();
            cornerLabelStyle = new GUIStyle(EditorStyles.whiteLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                fontSize = 11,
                padding = new RectOffset(6, 6, 3, 3),
                normal = { background = cornerLabelBackground, textColor = Color.white },
            };
            return cornerLabelStyle;
        }

        static Vector3 BarrierPoint(TrackSample s, CrossSection section, bool right)
        {
            var side = section.Side(right);
            float offset = (right ? s.widthRight : s.widthLeft) + side.Beyond + side.barrierGap;
            return s.PointAt(right ? offset : -offset) + s.up * 0.3f;
        }

        static float Distance(TrackBuildResult result, int from, int to)
        {
            float d = result.samples[to].distance - result.samples[from].distance;
            return d < 0f ? d + result.length : d;
        }

        static Color SpeedColor(float v, TrackAnalysis a)
        {
            float f = Mathf.InverseLerp(a.minSpeed, a.maxSpeed, v);
            return f < 0.5f ? Color.Lerp(Color.red, Color.yellow, f * 2f) : Color.Lerp(Color.yellow, Color.green, (f - 0.5f) * 2f);
        }

        static Color ViewColor(TrackSample s, TrackAnalysis analysis, int index)
        {
            switch (debugView)
            {
                case DebugView.Speed:
                    return analysis?.speed != null ? SpeedColor(analysis.speed[index], analysis) : Color.white;
                case DebugView.Curvature:
                    if (analysis?.smoothedCurvature != null) s.curvature = analysis.smoothedCurvature[index];
                    // straight green, 100 m radius yellow, 25 m and tighter red; left bends tinted blue
                    float k = Mathf.Clamp01(Mathf.Abs(s.curvature) * 25f);
                    var c = k < 0.25f ? Color.Lerp(Color.green, Color.yellow, k * 4f) : Color.Lerp(Color.yellow, Color.red, (k - 0.25f) / 0.75f);
                    return s.curvature < 0f ? Color.Lerp(c, Color.cyan, 0.25f) : c;
                case DebugView.Grade:
                    float g = Mathf.Clamp(s.grade / 0.12f, -1f, 1f);
                    return g >= 0f ? Color.Lerp(Color.white, Color.red, g) : Color.Lerp(Color.white, Color.blue, -g);
                case DebugView.Bank:
                    float b = Mathf.Clamp(s.bank / 12f, -1f, 1f);
                    return b >= 0f ? Color.Lerp(Color.white, Color.magenta, b) : Color.Lerp(Color.white, Color.cyan, -b);
                default:
                    return Color.white;
            }
        }

        void InsertAfter(TrackDefinition definition, int index)
        {
            var points = definition.controlPoints;
            bool last = index == points.Count - 1;
            Undo.RecordObject(definition, "Insert Control Point");
            TrackControlPoint inserted;
            if (last && !definition.closed)
            {
                var a = points[index];
                var dir = index > 0 ? (a.position - points[index - 1].position) : Vector3.forward * 40f;
                inserted = a.Clone();
                inserted.position = a.position + dir;
            }
            else
            {
                var spline = new TrackSpline(points, definition.closed, definition.sampling.alpha);
                var a = points[index];
                var b = points[(index + 1) % points.Count];
                inserted = a.Clone();
                inserted.position = spline.Evaluate(index + 0.5f);
                inserted.bank = (a.bank + b.bank) * 0.5f;
                inserted.widthLeft = (a.widthLeft + b.widthLeft) * 0.5f;
                inserted.widthRight = (a.widthRight + b.widthRight) * 0.5f;
            }
            points.Insert(index + 1, inserted);
            selected = index + 1;
            EditorUtility.SetDirty(definition);
            RequestRebuild();
        }

        void Delete(TrackDefinition definition, int index)
        {
            if (definition.controlPoints.Count <= definition.MinimumPoints) return;
            Undo.RecordObject(definition, "Delete Control Point");
            definition.controlPoints.RemoveAt(index);
            selected = Mathf.Min(index, definition.controlPoints.Count - 1);
            EditorUtility.SetDirty(definition);
            RequestRebuild();
        }

        void RequestRebuild() => rebuildPending = true;

        // dragging analyses every event but builds meshes only on mouse release
        void FlushRebuild()
        {
            if (!rebuildPending) return;
            var e = Event.current;
            bool dragging = GUIUtility.hotControl != 0 && e != null && e.type != EventType.MouseUp;
            // dragging: road shape only; release: driving analysis, meshes if auto
            if (dragging) generator.Analyse(driving: false);
            else if (autoRebuild) Rebuild(full: true, withTerrain: autoTerrain);
            else generator.Analyse();
            rebuildPending = dragging;
            SceneView.RepaintAll();
            Repaint();
        }

        void Rebuild(bool full, bool withTerrain = true)
        {
            if (full)
            {
                generator.Generate(withTerrain);
                terrainStale = !withTerrain && generator.Definition.terrain is { enabled: true };
                if (!Application.isPlaying)
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(generator.gameObject.scene);
            }
            else generator.Analyse();
            SceneView.RepaintAll();
        }

        static TrackSample NearestSample(TrackSample[] samples, Vector3 position)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < samples.Length; i++)
            {
                float d = (samples[i].position - position).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return samples[best];
        }

        void FrameSample(TrackSample s) => FramePoint(s.position);

        void FramePoint(Vector3 local)
        {
            var view = SceneView.lastActiveSceneView;
            if (!view) return;
            view.Frame(new Bounds(generator.transform.TransformPoint(local), Vector3.one * 40f), false);
        }
    }
}
