using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cameras;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using AirTrack = CarParty.EditorTools.DriftPortBuilder.Track;
using AirMesh = CarParty.EditorTools.DriftPortBuilder.MeshBuilder;
using AirKit = CarParty.EditorTools.DriftPortBuilder.Kit;

namespace CarParty.EditorTools
{
    /// <summary>
    /// DRIFT KRALI "Terk Edilmis Havalimani" (docs/MapPlan.md 3.6 #4): Map_Drift_Airfield, an abandoned airfield at sunset,
    /// built round <see cref="DriftAirCourse"/> from the parts of ArtSource/Maps/_build/DriftAir.py (Art/Arenas/DriftAir*.fbx).
    /// <para>
    /// Heights: road top 0, runway and apron tiles' top -0.06, hangar floor -0.06, land -0.2. Road paint climbs a ladder
    /// over the road: cracks 6-10.2 mm, centre dashes 11.5, edge lines 12, the crossing's hatching 13 and 14.5, tyre marks
    /// 15.5-19, kerbs 20, the start 22; the mode's zone marks 80.
    /// </para>
    /// <para>
    /// The course crosses itself: one branch's road is cut along the other's edges (the colliders stay whole, overlapping
    /// harmlessly), the barriers and lines stop short of the other road, and a block of tyres closes each of the crossing's
    /// four corners. Jersey barriers 1.2 m with an invisible wall to 3 m along the course; a 4 m fence round the field (its
    /// collider 5 m) on a ground box; a KillVolume far under it, and the mode's own fall check.
    /// </para>
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int DriftAirVersion = 1;
        const string DriftAirStampPrefix = "Drift Airfield #";
        const string DriftAirFolder = "Assets/_Game/Art/Drift/AirGenerated";
        static readonly Vector3 DriftAirCenter = new(-1400f, 300f, -2600f);

        const float DriftAirLandTop = -0.2f, DriftAirPavedTop = -0.06f;
        const float DriftAirHalf = DriftAirCourse.Width * 0.5f, DriftAirEdge = DriftAirHalf + 0.6f;
        const float DriftAirBarrierHeight = 1.2f, DriftAirWallHeight = 3f;
        // The hangar's middle (the lanes run through it along x on z -100 and -126), the tower's, the airliner's.
        static readonly Vector2 DriftAirHangarAt = new(160f, -113f);
        static readonly Vector2 DriftAirTowerAt = new(-101f, -22.5f);
        static readonly Vector2 DriftAirPlaneAt = new(-40f, 100f);
        // The fence.
        const float DriftAirFenceX = 330f, DriftAirFenceS = -180f, DriftAirFenceN = 240f;

        static readonly string[] DriftAirParts =
        {
            "DriftAirRunway", "DriftAirRunwayB", "DriftAirRunwayEnd", "DriftAirRunwayEnd09", "DriftAirHangar", "DriftAirTower", "DriftAirRadar", "DriftAirPlane",
            "DriftAirStairs", "DriftAirFuelTruck", "DriftAirCone", "DriftAirFence", "DriftAirWeeds", "DriftAirBeacon", "DriftAirSockPole", "DriftAirSock", "DriftAirLand",
        };

        static string DriftAirModelPath(string key) => $"{Root}/Art/Arenas/{key}.fbx";
        static string DriftAirScenePath => $"{MapsFolder}/{DriftAirCourse.SceneName}.unity";

        static string DriftAirStamp()
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            var text = new System.Text.StringBuilder(DriftAirCourse.Course.Signature + "|v" + DriftAirVersion);
            foreach (string key in DriftAirParts)
                if (File.Exists(DriftAirModelPath(key)))
                    text.Append(System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(DriftAirModelPath(key)))));
            return Hash128.Compute(text.ToString()).ToString().Substring(0, 10);
        }

        static bool DriftAirOutOfDate() =>
            File.Exists(DriftAirModelPath("DriftAirHangar"))
            && (!File.Exists(DriftAirScenePath) || !File.ReadAllText(DriftAirScenePath).Contains("m_Name: " + DriftAirStampPrefix + DriftAirStamp()));

        // The mode must know the course (DriftCourses.All) before the scene goes on its list: it would play the port's line.
        static bool DriftAirKnownToMode => DriftCourses.ForScene(DriftAirCourse.SceneName) != null;

        static bool DriftAirRegistered()
        {
            if (!EditorBuildSettings.scenes.Any(b => b.path == DriftAirScenePath && b.enabled)) return false;
            return !File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + DriftAirCourse.SceneName);
        }

        /// <summary>The upkeep: the airfield built again when its parts or course changed, and put on the drift mode's map list.</summary>
        public static void BuildDriftAirIfOutOfDate()
        {
            bool due = DriftAirOutOfDate();
            bool unregistered = DriftAirKnownToMode && File.Exists(DriftAirModelPath("DriftAirHangar")) && !DriftAirRegistered();
            if (!due && !unregistered) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if (due) BuildDriftAirScene();
                RegisterDriftAir();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Drift/Rebuild Airfield")]
        public static void BuildDriftAir()
        {
            BuildDriftAirScene();
            RegisterDriftAir();
        }

        static void RegisterDriftAir()
        {
            if (!File.Exists(DriftAirScenePath)) return;
            if (!DriftAirKnownToMode)
            {
                Debug.LogWarning("[CarParty] Map_Drift_Airfield is built but not on the drift mode's list: add DriftAirCourse.Course to DriftCourses.All.");
                return;
            }
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == DriftAirScenePath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(DriftAirScenePath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + DriftAirCourse.SceneName)) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<DriftMode>(true))
                {
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    var list = so.FindProperty("mapScenes");
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = DriftAirCourse.SceneName;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log("[CarParty] The drift mode plays on the airfield too.");
        }

        // ================= The crossing =================

        /// <summary>Where the course crosses itself: which samples run through it on which branch, and the two roads' sideways axes.</summary>
        sealed class DriftAirCross
        {
            public readonly Vector3 at, dirA, dirB, rightA, rightB;
            readonly AirTrack t;
            readonly bool[] a, b;

            public DriftAirCross(AirTrack t)
            {
                this.t = t;
                at = new Vector3(DriftAirCourse.Crossing.x, 0f, DriftAirCourse.Crossing.y);
                dirA = new Vector3(-1f, 0f, -1f).normalized; // the first time through: south-west
                dirB = new Vector3(1f, 0f, -1f).normalized;  // the second: south-east
                rightA = new Vector3(dirA.z, 0f, -dirA.x);
                rightB = new Vector3(dirB.z, 0f, -dirB.x);
                a = new bool[t.Count];
                b = new bool[t.Count];
                for (int i = 0; i < t.Count; i++)
                {
                    if ((t.p[i] - at).magnitude > 60f) continue;
                    a[i] = Vector3.Dot(t.Dir(i), dirA) > 0.99f;
                    b[i] = Vector3.Dot(t.Dir(i), dirB) > 0.99f;
                }
            }

            public bool IsB(int i) => b[(i % t.Count + t.Count) % t.Count];

            // How far a point is out from the OTHER road's middle (a sample off both branches: as good as infinitely).
            float OffOther(int i, Vector3 point)
            {
                i = (i % t.Count + t.Count) % t.Count;
                if (a[i]) return Mathf.Abs(Vector3.Dot(point - at, rightB));
                if (b[i]) return Mathf.Abs(Vector3.Dot(point - at, rightA));
                return float.MaxValue;
            }

            /// <summary>The quad from sample i to the next, s metres out, stays at least this far out from the other road's middle.</summary>
            public bool Clear(int i, float s, float margin) =>
                OffOther(i, t.At(i, s)) >= margin && OffOther(i, t.At(i + 1, s)) >= margin;

            /// <summary>The convex polygon's parts outside the first road (beyond its edge, either side): for the second road's quads.</summary>
            public IEnumerable<List<Vector3>> OutsideA(List<Vector3> polygon, float edge)
            {
                var plus = ClipA(polygon, 1f, edge);
                if (plus.Count >= 3) yield return plus;
                var minus = ClipA(polygon, -1f, edge);
                if (minus.Count >= 3) yield return minus;
            }

            List<Vector3> ClipA(List<Vector3> polygon, float sign, float edge)
            {
                var kept = new List<Vector3>();
                for (int k = 0; k < polygon.Count; k++)
                {
                    Vector3 p = polygon[k], q = polygon[(k + 1) % polygon.Count];
                    float sp = sign * Vector3.Dot(p - at, rightA) - edge, sq = sign * Vector3.Dot(q - at, rightA) - edge;
                    if (sp >= 0f) kept.Add(p);
                    if (sp >= 0f != sq >= 0f) kept.Add(Vector3.Lerp(p, q, sp / (sp - sq)));
                }
                return kept;
            }
        }

        // ================= The build =================

        static bool DriftAirIsPaved(Vector3 p)
        {
            bool In(float x0, float x1, float z0, float z1) => p.x >= x0 && p.x <= x1 && p.z >= z0 && p.z <= z1;
            return In(-320f, 320f, 130f, 210f) || In(-120f, 40f, 50f, 130f) || In(-160f, -40f, -82.5f, 37.5f) || In(100f, 260f, -60f, 20f)
                   || In(DriftAirHangarAt.x - 30f, DriftAirHangarAt.x + 30f, DriftAirHangarAt.y - 25f, DriftAirHangarAt.y + 25f);
        }

        static bool DriftAirInHangar(Vector3 p) =>
            Mathf.Abs(p.x - DriftAirHangarAt.x) < 32f && Mathf.Abs(p.z - DriftAirHangarAt.y) < 27f;

        static void BuildDriftAirScene()
        {
            if (!File.Exists(DriftAirModelPath("DriftAirHangar")))
            {
                Debug.LogWarning("[CarParty] Art/Arenas/DriftAir*.fbx are missing: run ArtSource/Maps/_build/DriftAir.py first.");
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            DriftAirEnsureFolder(DriftAirFolder);
            foreach (string key in DriftAirParts) ConfigurePrefixedImport(DriftAirModelPath(key));

            var root = new GameObject(DriftAirStampPrefix + DriftAirStamp()).transform;
            root.position = DriftAirCenter;
            var kit = new AirKit();
            var t = new AirTrack(DriftAirCourse.Course.Line3(3f));
            var cross = new DriftAirCross(t);
            var palette = PaletteMaterial();

            DriftAirRoad(root, t, cross, kit);
            DriftAirVerges(root, t, kit);
            DriftAirBarriers(root, t, cross, kit);
            DriftAirCrossingCorners(root, cross, kit);
            DriftAirMarkings(root, t, cross, kit);
            DriftAirGround(root, palette);
            DriftAirRunwayTiles(root, palette);
            DriftAirSetPieces(root, palette, kit);
            DriftAirCones(root, palette);
            DriftAirWeeds(root, t, palette);
            DriftAirFence(root, palette);
            DriftAirPaddock(root, t);
            DriftAirTrackside(root, t);
            DriftAirCrows(root, kit);
            DriftAirSky(root, kit);

            // Far under everything: the mode's fall check (10 m under the road) has already caught whatever could get there.
            var killVolume = new GameObject("KillVolume");
            killVolume.transform.SetParent(root, false);
            killVolume.transform.localPosition = Vector3.down * 45f;
            killVolume.layer = 2; // Ignore Raycast
            var killBox = killVolume.AddComponent<BoxCollider>();
            killBox.isTrigger = true;
            killBox.size = new Vector3(2400f, 10f, 2400f);

            // Sunset: the sun 9 degrees up in the west-south-west, long shadows across the field, a warm low haze; the sky
            // dome is the Sky material's, the camera's clear colour only showing if anything is ever missing.
            var fog = new Color(0.86f, 0.5f, 0.34f);
            var atmosphere = root.gameObject.AddComponent<DriftAtmosphere>();
            atmosphere.Configure(new Vector3(9f, 75f, 0f), new Color(1f, 0.62f, 0.36f), 1.7f, fog, 0.0004f, new Color(0.55f, 0.35f, 0.42f),
                new Color(0.42f, 0.4f, 0.66f), new Color(0.95f, 0.6f, 0.45f), new Color(0.3f, 0.24f, 0.22f), 1f);
            atmosphere.ClearToSky();

            DriftAirMarkStatic(root);
            kit.Save(DriftAirFolder + "/Meshes.asset");

            // The scene's own lighting settings (seen while editing it alone; in play the DriftAtmosphere sets them).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = 0.0004f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.4f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.95f, 0.6f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.24f, 0.22f);
            RenderSettings.skybox = null;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, DriftAirScenePath);
            Debug.Log($"[CarParty] {DriftAirCourse.SceneName} built (Terk Edilmis Havalimani): {t.length:0} m of course.");
        }

        static void DriftAirEnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            DriftAirEnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        // A model at its place: turned so Blender +Y is the yaw's forward (the import has it the other way round), its
        // bounds' middle over (x, z), its lowest point at y. The parent is not turned yet (groups turn afterwards).
        static GameObject DriftAirPlace(Transform parent, string key, Vector3 at, float yaw, Material palette)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(DriftAirModelPath(key));
            if (!asset)
            {
                Debug.LogWarning($"[CarParty] Airfield: {key}.fbx is missing; its place stays empty.");
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = key;
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(0f, yaw + 180f, 0f) * go.transform.localRotation;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers) r.sharedMaterial = palette;
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                Vector3 want = parent.TransformPoint(at);
                go.transform.position += new Vector3(want.x - bounds.center.x, want.y - bounds.min.y, want.z - bounds.center.z);
            }
            return go;
        }

        static Material DriftAirPaint(string name, Color color, float smoothness, float metallic = 0f)
        {
            string path = $"{DriftAirFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================= The road =================

        static void DriftAirRoad(Transform root, AirTrack t, DriftAirCross cross, AirKit kit)
        {
            const float tile = 8f;
            var road = new AirMesh();
            for (int i = 0; i < t.Count; i++)
            {
                int j = (i + 1) % t.Count;
                Vector3 p0 = t.At(i, -DriftAirEdge), p1 = t.At(j, -DriftAirEdge), p2 = t.At(j, DriftAirEdge), p3 = t.At(i, DriftAirEdge);
                if (!cross.IsB(i))
                {
                    float u0 = -DriftAirEdge / tile, u1 = DriftAirEdge / tile, v0 = t.along[i] / tile, v1 = t.AlongEnd(i) / tile;
                    road.Quad(p0, p1, p2, p3, new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0), Vector3.up);
                    continue;
                }
                // The second time through the crossing: only what lies outside the first road (never two faces in one plane).
                foreach (var part in cross.OutsideA(new List<Vector3> { p0, p1, p2, p3 }, DriftAirEdge))
                    for (int k = 1; k + 1 < part.Count; k++)
                        road.Triangle(part[0], part[k], part[k + 1], Vector3.up, 1f / tile);
            }
            DriftPortBuilder.Renderer(root, "Course tarmac", kit.Mesh(road, "Road"), kit.Asphalt, ShadowCastingMode.Off);

            // What the wheels stand on: the road whole, both branches (colliders may overlap; nothing shows).
            var whole = new AirMesh();
            DriftPortBuilder.Strip(whole, t, -DriftAirEdge, DriftAirEdge, 0f, 0f, tile, _ => Vector3.up);
            var ground = new GameObject("Course collider");
            ground.transform.SetParent(root, false);
            ground.AddComponent<MeshCollider>().sharedMesh = kit.Mesh(whole, "RoadCollider");
        }

        // A worn concrete shoulder behind the barriers where the land would meet them: not on the paved ground, nor where
        // another stretch of the road comes near.
        static void DriftAirVerges(Transform root, AirTrack t, AirKit kit)
        {
            var mat = DriftAirPaint("Verge", new Color(0.62f, 0.58f, 0.52f), 0.12f);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Art/Surfaces/Concrete/Concrete_BaseColor.png");
            if (albedo) mat.SetTexture("_BaseMap", albedo);
            mat.SetTextureScale("_BaseMap", Vector2.one * 0.5f);
            var verge = new AirMesh();
            const float from = DriftAirEdge + 0.7f, to = DriftAirEdge + 5.5f;
            foreach (float side in new[] { -1f, 1f })
                DriftPortBuilder.Strip(verge, t, side * from, side * to, -0.02f, -0.19f, 6f, _ => Vector3.up, i =>
                {
                    Vector3 p = t.At(i, side * to);
                    if (DriftAirIsPaved(p)) return false;
                    for (int k = 0; k < t.Count; k++)
                    {
                        int apart = Mathf.Abs(k - i);
                        if (Mathf.Min(apart, t.Count - apart) < 14) continue;
                        if ((t.p[k] - p).sqrMagnitude < (DriftAirEdge + 7f) * (DriftAirEdge + 7f)) return false;
                    }
                    return true;
                });
            DriftPortBuilder.Renderer(root, "Shoulders", kit.Mesh(verge, "Shoulders"), mat, ShadowCastingMode.Off);
        }

        // Concrete jersey barriers either side, red and white on the course side through the bends, skirted down into the
        // ground; an invisible wall over them to 3 m. Both stop short of the other road at the crossing.
        static void DriftAirBarriers(Transform root, AirTrack t, DriftAirCross cross, AirKit kit)
        {
            var parent = DriftPortBuilder.Group(root, "Barriers");
            var concrete = new AirMesh();
            var red = new AirMesh();
            var white = new AirMesh();
            float h = DriftAirBarrierHeight;
            Vector2[] profile =
            {
                new(0f, -0.5f), new(0f, 0f), new(0.06f, 0.09f), new(0.2f, 0.36f), new(0.26f, h), new(0.54f, h), new(0.6f, 0.36f), new(0.74f, 0.09f), new(0.8f, 0f), new(0.8f, -0.5f),
            };
            const float margin = DriftAirEdge + 1f;
            var collider = new AirMesh();
            foreach (float side in new[] { -1f, 1f })
            {
                bool Keep(int i) => cross.Clear(i, side * DriftAirEdge, margin) && cross.Clear(i, side * (DriftAirEdge + 0.8f), margin);
                for (int i = 0; i < t.Count; i++)
                {
                    if (!Keep(i)) continue;
                    int j = (i + 1) % t.Count;
                    float v0 = t.along[i] / 2f, v1 = t.AlongEnd(i) / 2f;
                    bool painted = t.Bend(i) || t.Bend(j);
                    for (int k = 0; k < profile.Length - 1; k++)
                    {
                        Vector2 a = profile[k], b = profile[k + 1];
                        var mb = painted && k >= 1 && k < 4 ? (i / 2 % 2 == 0 ? red : white) : concrete;
                        Vector3 facing = k < 4 ? -t.right[i] * side + Vector3.up * (k == 0 ? 0f : 0.2f)
                            : k == 4 ? Vector3.up : t.right[i] * side + Vector3.up * (k == profile.Length - 2 ? 0f : 0.2f);
                        float sa = side * (DriftAirEdge + a.x), sb = side * (DriftAirEdge + b.x);
                        mb.Quad(t.At(i, sa, a.y), t.At(j, sa, a.y), t.At(j, sb, b.y), t.At(i, sb, b.y),
                            new Vector2(k * 0.15f, v0), new Vector2(k * 0.15f, v1), new Vector2((k + 1) * 0.15f, v1), new Vector2((k + 1) * 0.15f, v0), facing);
                    }
                }
                // The wall the cars hit.
                float inner = side * DriftAirEdge, outer = side * (DriftAirEdge + 0.7f);
                DriftPortBuilder.Strip(collider, t, inner, inner, 0f, DriftAirWallHeight, 1f, i => -t.right[i] * side, Keep);
                DriftPortBuilder.Strip(collider, t, inner, outer, DriftAirWallHeight, DriftAirWallHeight, 1f, _ => Vector3.up, Keep);
                DriftPortBuilder.Strip(collider, t, outer, outer, DriftAirWallHeight, 0f, 1f, i => t.right[i] * side, Keep);
            }
            DriftPortBuilder.Renderer(parent, "Barrier concrete", kit.Mesh(concrete, "Barrier"), kit.Barrier, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Barrier red", kit.Mesh(red, "BarrierRed"), kit.Red, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Barrier white", kit.Mesh(white, "BarrierWhite"), kit.White, ShadowCastingMode.On);
            var walls = new GameObject("Barrier collider");
            walls.transform.SetParent(parent, false);
            walls.AddComponent<MeshCollider>().sharedMesh = kit.Mesh(collider, "BarrierCollider");
            walls.AddComponent<CameraPassThrough>(); // unseen over the barrier: the chase camera looks through it
        }

        // A block of tyres on a concrete plinth in each of the crossing's four corners, 4.4 m square: its corner on the two
        // roads' edges, covering the barriers' ends (they stop up to 4 m short of the other road, the samples being 3 m apart).
        static void DriftAirCrossingCorners(Transform root, DriftAirCross cross, AirKit kit)
        {
            var plinth = new AirMesh();
            var tyres = new AirMesh();
            var tops = new AirMesh();
            DriftPortBuilder.Cube(plinth, new Vector3(-2.2f, -0.5f, -2.2f), new Vector3(2.2f, 0.45f, 2.2f));
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    for (int level = 0; level < 3; level++)
                        DriftPortBuilder.Cylinder(level == 2 && (x + z) % 2 == 0 ? tops : tyres,
                            new Vector3(x * 1.4f + level * 0.03f, 0.47f + level * 0.25f, z * 1.4f), 0.62f, 0.62f, 0.24f, 8);
            Mesh plinthMesh = kit.Mesh(plinth, "CrossingPlinth"), tyreMesh = kit.Mesh(tyres, "CrossingTyres"), topMesh = kit.Mesh(tops, "CrossingTyreTops");
            var parent = DriftPortBuilder.Group(root, "Crossing corners");
            float yaw = DriftPortBuilder.Yaw(cross.dirA);
            const float off = DriftAirEdge + 2.2f;
            foreach (float sa in new[] { -1f, 1f })
                foreach (float sb in new[] { -1f, 1f })
                {
                    var block = DriftPortBuilder.Renderer(parent, "Tyre block", plinthMesh, kit.Barrier, ShadowCastingMode.On);
                    block.transform.SetLocalPositionAndRotation(cross.at + cross.rightA * (sa * off) + cross.rightB * (sb * off), Quaternion.Euler(0f, yaw, 0f));
                    DriftPortBuilder.Renderer(block.transform, "Tyres", tyreMesh, kit.Black, ShadowCastingMode.On);
                    DriftPortBuilder.Renderer(block.transform, "Red tyres", topMesh, kit.Red, ShadowCastingMode.On);
                    var box = block.AddComponent<BoxCollider>();
                    box.center = new Vector3(0f, DriftAirWallHeight * 0.5f - 0.25f, 0f);
                    box.size = new Vector3(4.4f, DriftAirWallHeight + 0.5f, 4.4f);
                    block.AddComponent<CameraPassThrough>();
                }
        }

        static void DriftAirMarkings(Transform root, AirTrack t, DriftAirCross cross, AirKit kit)
        {
            var course = DriftAirCourse.Course;
            var white = new AirMesh();
            var red = new AirMesh();
            var black = new AirMesh();
            var yellow = new AirMesh();
            var skid = new AirMesh();
            var crack = new AirMesh();
            float half = DriftAirHalf;
            const float clearOf = DriftAirEdge + 0.4f;
            foreach (float side in new[] { -1f, 1f })
            {
                float s0 = side * (half - 0.55f), s1 = side * (half - 0.3f);
                DriftPortBuilder.Strip(white, t, s0, s1, 0.012f, 0.012f, 1f, _ => Vector3.up, i => cross.Clear(i, s0, clearOf) && cross.Clear(i, s1, clearOf));
                for (int i = 0; i < t.Count; i++)
                {
                    if (!t.Bend(i) || Mathf.Sign(t.turn[i]) != side) continue;
                    int i0 = i;
                    DriftPortBuilder.Strip(i % 2 == 0 ? red : white, t, side * (half - 0.3f), side * (DriftAirEdge - 0.05f), 0.02f, 0.02f, 1f, _ => Vector3.up, k => k == i0);
                }
            }
            // The centre dashes down the straights, stopping for the crossing.
            DriftPortBuilder.Strip(white, t, -0.25f, 0.25f, 0.0115f, 0.0115f, 1f, _ => Vector3.up, i => i % 5 < 2 && !t.Bend(i) && !t.Bend((i + 1) % t.Count) && cross.Clear(i, 0f, clearOf));

            // The crossing's yellow hatching: lines of one road's way, then the other's over them.
            const float hatch = DriftAirEdge - 0.6f;
            for (float o = -hatch + 1f; o < hatch; o += 3.2f)
            {
                DriftPortBuilder.Flat(yellow, cross.at + cross.rightA * o - cross.dirA * hatch + Vector3.up * 0.013f, cross.rightA * 0.3f, cross.dirA * (hatch * 2f));
                DriftPortBuilder.Flat(yellow, cross.at + cross.rightB * o - cross.dirB * hatch + Vector3.up * 0.0145f, cross.rightB * 0.3f, cross.dirB * (hatch * 2f));
            }

            // The start and the grid (DriftMode.GetSpawnPose).
            int start = t.SampleAt(course.StartDistance);
            Vector3 forward = t.Dir(start), across = t.right[start];
            const int columns = 14;
            float cell = course.Width / columns;
            for (int c = 0; c < columns; c++)
                for (int row = 0; row < 2; row++)
                {
                    Vector3 corner = t.p[start] + across * (c * cell - half) + forward * (row * 1.2f) + Vector3.up * 0.022f;
                    DriftPortBuilder.Flat((c + row) % 2 == 0 ? white : black, corner, across * cell, forward * 1.2f);
                }
            for (int slot = 0; slot < 8; slot++)
            {
                int s = t.SampleAt(course.StartDistance - (6f + slot / 2 * 9f) * course.GridSpacing + 2.8f);
                Vector3 middle = t.p[s] + t.right[s] * ((slot % 2 == 0 ? -1f : 1f) * course.Width * 0.22f) + Vector3.up * 0.022f;
                DriftPortBuilder.Flat(white, middle - t.right[s] * 1.3f, t.right[s] * 2.6f, t.Dir(s) * 0.3f);
            }

            // Old tyre marks through every bend, and the concrete cracked across (dark, thin, off the crossing).
            var random = new System.Random(211);
            int set = 0;
            foreach (int apex in DriftAirCorners(t))
                for (int pass = 0; pass < 3; pass++)
                {
                    int from = apex - 10 - random.Next(6), to = apex + 8 + random.Next(6);
                    float o = (float)(random.NextDouble() * 2.0 - 1.0) * (half - 4f);
                    float y = 0.0155f + (set++ % 6) * 0.0007f;
                    foreach (float wheel in new[] { -0.8f, 0.8f })
                        DriftPortBuilder.Strip(skid, t, o + wheel - 0.13f, o + wheel + 0.13f, y, y, 1f, _ => Vector3.up, i =>
                        {
                            for (int k = from; k <= to; k++)
                                if ((k % t.Count + t.Count) % t.Count == i) return true;
                            return false;
                        });
                }
            for (int k = 0; k < 90; k++)
            {
                int i = random.Next(t.Count);
                float s = (float)(random.NextDouble() * 2.0 - 1.0) * (half - 1f);
                if (!cross.Clear(i, s, DriftAirEdge + 1f)) continue;
                Vector3 p = t.At(i, s);
                float heading = (float)random.NextDouble() * Mathf.PI * 2f;
                float y = 0.006f + (k % 8) * 0.0006f;
                int pieces = 3 + random.Next(4);
                for (int piece = 0; piece < pieces; piece++)
                {
                    heading += ((float)random.NextDouble() - 0.5f) * 1.1f;
                    Vector3 next = p + new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading)) * 1.5f;
                    if (Mathf.Abs(Vector3.Dot(next - t.p[i], t.right[i])) > half - 0.6f) break;
                    Vector3 w = new Vector3(-Mathf.Sin(heading), 0f, Mathf.Cos(heading)) * 0.06f;
                    crack.Quad(p - w + Vector3.up * y, next - w + Vector3.up * y, next + w + Vector3.up * y, p + w + Vector3.up * y,
                        Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.up);
                    p = next;
                    y += 0.0003f; // the next piece a hair over this one: where they meet at a kink they share no plane
                }
            }

            var parent = DriftPortBuilder.Group(root, "Markings");
            DriftPortBuilder.Renderer(parent, "Lines", kit.Mesh(white, "MarksWhite"), kit.White, ShadowCastingMode.Off);
            DriftPortBuilder.Renderer(parent, "Kerbs", kit.Mesh(red, "MarksRed"), kit.Red, ShadowCastingMode.Off);
            DriftPortBuilder.Renderer(parent, "Start", kit.Mesh(black, "MarksBlack"), kit.Black, ShadowCastingMode.Off);
            DriftPortBuilder.Renderer(parent, "Crossing hatching", kit.Mesh(yellow, "MarksYellow"), kit.Yellow, ShadowCastingMode.Off);
            DriftPortBuilder.Renderer(parent, "Tyre marks", kit.Mesh(skid, "MarksSkid"), DriftAirPaint("Skid", new Color(0.07f, 0.07f, 0.08f), 0.1f), ShadowCastingMode.Off);
            DriftPortBuilder.Renderer(parent, "Cracks", kit.Mesh(crack, "MarksCrack"), DriftAirPaint("Crack", new Color(0.05f, 0.05f, 0.05f), 0.05f), ShadowCastingMode.Off);
        }

        // The middle samples of the bends (the sharpest point of each run of bend samples).
        static List<int> DriftAirCorners(AirTrack t)
        {
            var corners = new List<int>();
            int n = t.Count;
            int i = 0;
            while (i < n && t.Bend(i)) i++;
            for (int k = 0; k < n; k++)
            {
                int at = (i + k) % n;
                if (!t.Bend(at)) continue;
                int best = at, end = k;
                while (end < n && t.Bend((i + end) % n))
                {
                    int s = (i + end) % n;
                    if (Mathf.Abs(t.turn[s]) > Mathf.Abs(t.turn[best])) best = s;
                    end++;
                }
                corners.Add(best);
                k = end;
            }
            return corners;
        }

        // ================= The field =================

        static void DriftAirGround(Transform root, Material palette)
        {
            var land = DriftAirPlace(root, "DriftAirLand", new Vector3(0f, DriftAirLandTop, 0f), 0f, palette);
            if (land) foreach (var r in land.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            var ground = new GameObject("Ground collider");
            ground.transform.SetParent(root, false);
            ground.transform.localPosition = new Vector3(0f, DriftAirLandTop - 2f, 0f);
            ground.AddComponent<BoxCollider>().size = new Vector3(2400f, 4f, 2400f);
        }

        static void DriftAirRunwayTiles(Transform root, Material palette)
        {
            var parent = DriftPortBuilder.Group(root, "Runway and aprons");
            // Tiles 40 m square, tops 6 cm under the road (their slabs' top 0.15 up from their foot).
            float y = DriftAirPavedTop - 0.15f;
            var random = new System.Random(77);
            void Lay(float x, float z, string key = null, float? yaw = null)
            {
                string k = key ?? (random.Next(4) == 0 ? "DriftAirRunwayB" : "DriftAirRunway");
                DriftAirPlace(parent, k, new Vector3(x, y, z), yaw ?? random.Next(4) * 90f, palette);
            }
            // The runway along x: threshold tiles at its ends, their piano keys outward, the rest broken concrete.
            for (float x = -300f; x <= 300f; x += 40f)
                foreach (float z in new[] { 150f, 190f })
                {
                    if (x < -299f) Lay(x, z, "DriftAirRunwayEnd09", 90f);
                    else if (x > 299f) Lay(x, z, "DriftAirRunwayEnd", -90f);
                    else Lay(x, z);
                }
            // The airliner's apron, the tower's, and the cone park.
            foreach (float x in new[] { -100f, -60f, -20f, 20f })
                foreach (float z in new[] { 70f, 110f })
                    Lay(x, z);
            foreach (float x in new[] { -140f, -100f, -60f })
                foreach (float z in new[] { -62.5f, -22.5f, 17.5f })
                    Lay(x, z);
            foreach (float x in new[] { 120f, 160f, 200f, 240f })
                foreach (float z in new[] { -40f, 0f })
                    Lay(x, z);
        }

        static void DriftAirSetPieces(Transform root, Material palette, AirKit kit)
        {
            var parent = DriftPortBuilder.Group(root, "Set pieces");
            // The hangar across the course: its doors face west and east (+Y of the model along x), the lanes between its walls.
            float floorFoot = DriftAirPavedTop - 0.15f;
            DriftAirPlace(parent, "DriftAirHangar", new Vector3(DriftAirHangarAt.x, floorFoot, DriftAirHangarAt.y), 90f, palette);
            foreach (float side in new[] { -1f, 1f })
            {
                var wall = new GameObject("Hangar wall");
                wall.transform.SetParent(parent, false);
                wall.transform.localPosition = new Vector3(DriftAirHangarAt.x, 6f, DriftAirHangarAt.y + side * 24.8f);
                wall.AddComponent<BoxCollider>().size = new Vector3(60f, 12f, 0.4f);
            }
            // Its lamps hang from the frames; what daylight comes in comes through the doors and the holes.
            var lamps = new AirMesh();
            var lampLights = DriftPortBuilder.Group(parent, "Hangar lights");
            foreach (float x in new[] { 142f, 176f })
                foreach (float z in new[] { -100f, -126f })
                {
                    DriftPortBuilder.Cube(lamps, new Vector3(x - 0.9f, 8.7f, z - 0.25f), new Vector3(x + 0.9f, 8.95f, z + 0.25f));
                    var go = new GameObject("Lamp");
                    go.transform.SetParent(lampLights, false);
                    go.transform.localPosition = new Vector3(x, 8.4f, z);
                    var light = go.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = new Color(1f, 0.78f, 0.5f);
                    light.range = 30f;
                    light.intensity = 9f;
                    light.shadows = LightShadows.None;
                }
            DriftPortBuilder.Renderer(parent, "Hangar lamps", kit.Mesh(lamps, "HangarLamps"), kit.Lamp, ShadowCastingMode.Off);
            // Cones down the spine between the two lanes.
            for (float x = 134f; x <= 158f; x += 4f)
                DriftAirPlace(parent, "DriftAirCone", new Vector3(x, DriftAirPavedTop, DriftAirHangarAt.y), 0f, palette);

            // The control tower in the middle of the 8's far loop: a radar turning on its roof, a lamp on the mast.
            var towerAt = new Vector3(DriftAirTowerAt.x, DriftAirLandTop, DriftAirTowerAt.y);
            DriftAirPlace(parent, "DriftAirTower", towerAt, 20f, palette);
            var scanner = DriftPortBuilder.Group(parent, "Radar");
            scanner.localPosition = new Vector3(towerAt.x, DriftAirLandTop + 21.9f, towerAt.z);
            DriftAirPlace(scanner, "DriftAirRadar", Vector3.zero, 0f, palette);
            scanner.gameObject.AddComponent<DriftSpin>().Configure(Vector3.up, 42f, 0f);
            var beacon = new AirMesh();
            DriftPortBuilder.Cube(beacon, new Vector3(-0.16f, 0f, -0.16f), new Vector3(0.16f, 0.28f, 0.16f));
            Vector3 mastTop = Quaternion.Euler(0f, 20f, 0f) * new Vector3(2.8f, 0f, 2.8f);
            DriftPortBuilder.Renderer(parent, "Tower lamp", kit.Mesh(beacon, "TowerLamp"), kit.Lamp, ShadowCastingMode.Off).transform.localPosition =
                towerAt + mastTop + Vector3.up * 24f;

            // The airliner on its apron (its nose down, on its belly), its stairs up to where the door was, a bowser by its nose.
            const float planeYaw = 205f;
            var planeTurn = Quaternion.Euler(0f, planeYaw, 0f);
            Vector3 planeAt = new(DriftAirPlaneAt.x, DriftAirPavedTop - 0.02f, DriftAirPlaneAt.y);
            DriftAirPlace(parent, "DriftAirPlane", planeAt, planeYaw, palette);
            DriftAirPlace(parent, "DriftAirStairs", planeAt + planeTurn * new Vector3(6f, 0f, -11f), planeYaw + 90f, palette);
            DriftAirPlace(parent, "DriftAirFuelTruck", planeAt + planeTurn * new Vector3(14f, 0f, -9f), planeYaw + 14f, palette);

            // A forgotten bowser west of the tower, a second set of stairs in the weeds.
            DriftAirPlace(parent, "DriftAirFuelTruck", new Vector3(-226f, DriftAirLandTop, -40f), 62f, palette);
            DriftAirPlace(parent, "DriftAirStairs", new Vector3(-215f, DriftAirLandTop, 42f), 140f, palette);

            // Windsocks, swinging about the wind from the west.
            foreach (var (x, z, phase) in new[] { (-225f, 95f, 0f), (150f, 100f, 1.3f) })
            {
                DriftAirPlace(parent, "DriftAirSockPole", new Vector3(x, DriftAirLandTop, z), 0f, palette);
                var sock = DriftPortBuilder.Group(parent, "Windsock");
                sock.localPosition = new Vector3(x, DriftAirLandTop + 7.75f, z);
                DriftAirPlace(sock, "DriftAirSock", new Vector3(0f, -0.55f, 2.1f), 0f, palette);
                sock.localRotation = Quaternion.Euler(0f, 80f, 0f);
                sock.gameObject.AddComponent<DriftWave>().Configure(Vector3.up, 16f, 3.4f, phase);
            }

            // The runway's edge lights, dead on their masts, every 40 m along both its sides.
            for (float x = -300f; x <= 300f; x += 40f)
                foreach (float z in new[] { 128f, 212f })
                {
                    if (Mathf.Abs(x) > 230f && z < 150f) continue; // the road sweeps through there
                    if ((new Vector2(x, z) - DriftAirPlaneAt).sqrMagnitude < 30f * 30f) continue;
                    DriftAirPlace(parent, "DriftAirBeacon", new Vector3(x, DriftAirLandTop, z), z > 150f ? 0f : 180f, palette);
                }
        }

        // The old gymkhana in the 8's near loop: two rings of cones and a slalom, on their own apron.
        static void DriftAirCones(Transform root, Material palette)
        {
            var parent = DriftPortBuilder.Group(root, "Cones");
            void Ring(float cx, float cz, float radius, int count)
            {
                for (int k = 0; k < count; k++)
                {
                    float a = k * Mathf.PI * 2f / count;
                    DriftAirPlace(parent, "DriftAirCone", new Vector3(cx + Mathf.Cos(a) * radius, DriftAirPavedTop, cz + Mathf.Sin(a) * radius), k * 31f, palette);
                }
            }
            Ring(190f, -25f, 28f, 36);
            Ring(190f, -25f, 12f, 16);
            Ring(125f, -20f, 14f, 18);
            for (float x = 108f; x <= 252f; x += 12f)
                DriftAirPlace(parent, "DriftAirCone", new Vector3(x, DriftAirPavedTop, 12f), x, palette);
        }

        static void DriftAirWeeds(Transform root, AirTrack t, Material palette)
        {
            var parent = DriftPortBuilder.Group(root, "Weeds");
            var random = new System.Random(303);
            void Try(Vector3 p)
            {
                if (DriftAirInHangar(p)) return;
                var flat = new Vector2(p.x, p.z);
                if ((flat - DriftAirPlaneAt).sqrMagnitude < 26f * 26f || (flat - DriftAirTowerAt).sqrMagnitude < 8f * 8f) return;
                if (t.Distance(flat) < DriftAirEdge + 1.3f) return;
                p.y = DriftAirIsPaved(p) ? DriftAirPavedTop : DriftAirLandTop;
                var go = DriftAirPlace(parent, "DriftAirWeeds", p, (float)random.NextDouble() * 360f, palette);
                if (go) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            for (int k = 0; k < 420; k++)
                Try(new Vector3((float)(random.NextDouble() * 650.0 - 325.0), 0f, (float)(random.NextDouble() * 410.0 - 175.0)));
            // And thick along the barriers' feet.
            for (int k = 0; k < 110; k++)
            {
                int i = random.Next(t.Count);
                float side = random.Next(2) == 0 ? -1f : 1f;
                Try(t.At(i, side * (DriftAirEdge + 1.6f + (float)random.NextDouble() * 2.5f)));
            }
        }

        static void DriftAirFence(Transform root, Material palette)
        {
            var parent = DriftPortBuilder.Group(root, "Perimeter fence");
            var random = new System.Random(19);
            float foot = DriftAirLandTop - 0.02f;
            for (float z = DriftAirFenceS + 5f; z < DriftAirFenceN; z += 10f)
                foreach (float x in new[] { -DriftAirFenceX, DriftAirFenceX })
                    if (random.Next(14) != 0) DriftAirPlace(parent, "DriftAirFence", new Vector3(x, foot, z), 0f, palette);
            for (float x = -DriftAirFenceX + 5f; x < DriftAirFenceX; x += 10f)
                foreach (float z in new[] { DriftAirFenceS, DriftAirFenceN })
                    if (random.Next(14) != 0) DriftAirPlace(parent, "DriftAirFence", new Vector3(x, foot, z), 90f, palette);
            // The whole line collides, gaps and all: nobody leaves the field.
            void Wall(Vector3 centre, Vector3 size)
            {
                var wall = new GameObject("Fence collider");
                wall.transform.SetParent(parent, false);
                wall.transform.localPosition = centre;
                wall.AddComponent<BoxCollider>().size = size;
            }
            float length = DriftAirFenceN - DriftAirFenceS, midZ = (DriftAirFenceN + DriftAirFenceS) * 0.5f;
            foreach (float x in new[] { -DriftAirFenceX, DriftAirFenceX }) Wall(new Vector3(x, 2.5f, midZ), new Vector3(1f, 5.4f, length));
            foreach (float z in new[] { DriftAirFenceS, DriftAirFenceN }) Wall(new Vector3(0f, 2.5f, z), new Vector3(DriftAirFenceX * 2f, 5.4f, 1f));
        }

        // ================= The people: the drift meet that has taken over the place =================

        static void DriftAirPaddock(Transform root, AirTrack t)
        {
            var course = DriftAirCourse.Course;
            int start = t.SampleAt(course.StartDistance);
            Vector3 at = t.p[start], forward = t.Dir(start);
            Vector3 infield = Vector3.back, outfield = Vector3.forward; // the runway runs east: south is the infield
            const float faceFromInfield = 0f, faceFromOutfield = 180f;
            var parent = DriftPortBuilder.Group(root, "Paddock");
            Vector3 Inside(float a, float from) => at + forward * a + infield * (DriftAirEdge + from) + Vector3.up * DriftAirPavedTop;
            Vector3 Outside(float a, float from) => at + forward * a + outfield * (DriftAirEdge + from) + Vector3.up * DriftAirPavedTop;

            for (int k = -2; k <= 2; k++) DriftPortBuilder.Model(parent, "Grandstand", Outside(k * 6.6f, 5f), faceFromOutfield);
            var random = new System.Random(11);
            var crowd = DriftPortBuilder.Group(parent, "Crowd at the start");
            for (int k = 0; k < 16; k++)
            {
                float a = (k % 2 == 0 ? -1f : 1f) * Mathf.Lerp(18f, 40f, (float)random.NextDouble());
                bool inside = k % 3 == 0;
                Vector3 p = inside ? Inside(a, 1.4f) : Outside(a, 1.3f + (float)random.NextDouble());
                DriftPortBuilder.Model(crowd, k % 3 == 0 ? "SpectatorCheering" : "SpectatorStanding", p,
                    (inside ? faceFromInfield : faceFromOutfield) + (float)(random.NextDouble() - 0.5) * 40f);
            }
            crowd.gameObject.AddComponent<PortCheer>();

            for (int k = 0; k < 6; k++)
            {
                DriftPortBuilder.Model(parent, "ServiceTent", Inside(-40f + k * 15f, 12f), faceFromInfield);
                DriftPortBuilder.Model(parent, k % 2 == 0 ? "TireRack" : "ToolChest", Inside(-36f + k * 15f, 5f), faceFromInfield);
                if (k % 2 == 1) DriftPortBuilder.Model(parent, "FlightCase", Inside(-44f + k * 15f, 18f), faceFromInfield + 90f);
            }
            DriftPortBuilder.Model(parent, "Generator", Inside(52f, 14f), faceFromInfield);
            DriftPortBuilder.Model(parent, "CableReel", Inside(47f, 12f), faceFromInfield);
            DriftPortBuilder.Model(parent, "EventDisplay", Inside(30f, 3f), faceFromInfield, 1.4f);
            foreach (float a in new[] { -26f, 22f }) DriftPortBuilder.Model(parent, "Floodlight", Inside(a, 1.5f), faceFromInfield, 1.6f);
            for (float a = -90f; a <= 90f; a += 18f)
            {
                if (Mathf.Abs(a) < 22f) continue;
                DriftPortBuilder.Model(parent, "FlagBanner", Outside(a, 1.6f), faceFromOutfield);
            }
            DriftPortBuilder.Model(parent, "FestivalArch", at + forward * 6f, DriftPortBuilder.Yaw(forward) + 180f, 1.65f * course.Width / DriftPortTrack.Width);
        }

        static void DriftAirTrackside(Transform root, AirTrack t)
        {
            var parent = DriftPortBuilder.Group(root, "Trackside");
            var corners = DriftAirCorners(t);
            var random = new System.Random(23);

            // Chevrons outside the sharper bends, facing the cars coming at them.
            foreach (int i in corners)
            {
                float turn = t.turn[i];
                if (Mathf.Abs(turn) < 38f) continue;
                float yaw = DriftPortBuilder.Yaw(-t.Dir(i - 9));
                float outside = -Mathf.Sign(turn) * (DriftAirEdge + 1.4f);
                float y = DriftAirIsPaved(t.At(i, outside)) ? DriftAirPavedTop : DriftAirLandTop;
                foreach (int k in new[] { -3, 0, 3 })
                    DriftPortBuilder.Model(parent, "RaceChevron", t.At(i + k, outside, y), yaw, 1.6f, mirror: turn < 0f);
            }

            // Crowds and marshals outside the bends in the open (the hangar's walls stand too close there), tyres and a drum behind.
            int crowds = 0, marshals = 0;
            foreach (int i in corners.OrderByDescending(i => Mathf.Abs(t.turn[i])))
            {
                float outside = -Mathf.Sign(t.turn[i]);
                if (DriftAirInHangar(t.At(i, outside * DriftAirEdge))) continue;
                float y = DriftAirIsPaved(t.At(i, outside * (DriftAirEdge + 3f))) ? DriftAirPavedTop : DriftAirLandTop;
                float face = DriftPortBuilder.Yaw(-t.right[i] * outside);
                if (crowds < 4)
                {
                    var group = DriftPortBuilder.Group(parent, "Crowd at a bend");
                    for (int k = -3; k <= 3; k++)
                        DriftPortBuilder.Model(group, k % 2 == 0 ? "SpectatorCheering" : "SpectatorStanding",
                            t.At(i + k * 2, outside * (DriftAirEdge + 2f + (float)random.NextDouble() * 4f), y), face + (float)(random.NextDouble() - 0.5) * 30f);
                    group.gameObject.AddComponent<PortCheer>();
                    DriftPortBuilder.Model(parent, "Floodlight", t.At(i + 6, outside * (DriftAirEdge + 7f), y), face, 1.5f);
                    for (int k = -1; k <= 1; k++)
                        DriftPortBuilder.Model(parent, "TireBarrier", t.At(i + k * 4 + 12, outside * (DriftAirEdge + 2.4f), y), DriftPortBuilder.Yaw(t.Dir(i)));
                    DriftPortBuilder.Model(parent, "OilDrum", t.At(i - 14, outside * (DriftAirEdge + 2.5f), y), 0f);
                    crowds++;
                }
                if (marshals < 6)
                {
                    var marshal = DriftPortBuilder.Group(parent, "Marshal");
                    marshal.localPosition = t.At(i - 8, outside * (DriftAirEdge + 1.6f), y);
                    marshal.localRotation = Quaternion.Euler(0f, face, 0f);
                    DriftPortBuilder.Model(marshal, "SpectatorStanding", Vector3.zero, 0f);
                    var arm = DriftPortBuilder.Group(marshal, "Flag arm");
                    arm.localPosition = new Vector3(0.35f, 1.35f, 0.1f);
                    DriftPortBuilder.Model(arm, "HandheldFlag", Vector3.zero, 90f);
                    arm.gameObject.AddComponent<DriftWave>().Configure(Vector3.forward, 38f, 0.75f, marshals * 1.7f, -10f, 0.55f);
                    marshals++;
                }
            }
        }

        // Crows wheeling over the tower and the wreck (the port's gulls' way of flying).
        static void DriftAirCrows(Transform root, AirKit kit)
        {
            var parent = DriftPortBuilder.Group(root, "Crows");
            var feathers = DriftAirPaint("Feathers", new Color(0.05f, 0.05f, 0.07f), 0.1f);
            var body = new AirMesh();
            DriftPortBuilder.Cube(body, new Vector3(-0.1f, -0.08f, -0.34f), new Vector3(0.1f, 0.08f, 0.3f));
            DriftPortBuilder.Cube(body, new Vector3(-0.06f, -0.02f, 0.3f), new Vector3(0.06f, 0.07f, 0.42f));
            var left = new AirMesh();
            var right = new AirMesh();
            DriftPortBuilder.Cube(left, new Vector3(-0.8f, -0.012f, -0.15f), new Vector3(0f, 0.012f, 0.15f));
            DriftPortBuilder.Cube(right, new Vector3(0f, -0.012f, -0.15f), new Vector3(0.8f, 0.012f, 0.15f));
            Mesh bodyMesh = kit.Mesh(body, "CrowBody"), leftMesh = kit.Mesh(left, "CrowWingLeft"), rightMesh = kit.Mesh(right, "CrowWingRight");
            var random = new System.Random(41);
            foreach (var centre in new[] { DriftAirTowerAt, DriftAirPlaneAt, new Vector2(150f, -60f) })
            {
                var flock = DriftPortBuilder.Group(parent, "Flock");
                flock.localPosition = new Vector3(centre.x, 36f + (float)random.NextDouble() * 22f, centre.y);
                flock.localScale = Vector3.one * 1.8f;
                for (int g = 0; g < 4; g++)
                {
                    var bird = DriftPortBuilder.Group(flock, "Bird");
                    var l = DriftPortBuilder.Renderer(bird, "Wing", leftMesh, feathers, ShadowCastingMode.Off).transform;
                    var r = DriftPortBuilder.Renderer(bird, "Wing", rightMesh, feathers, ShadowCastingMode.Off).transform;
                    l.localPosition = new Vector3(-0.09f, 0.03f, 0f);
                    r.localPosition = new Vector3(0.09f, 0.03f, 0f);
                    DriftPortBuilder.Renderer(bird, "Body", bodyMesh, feathers, ShadowCastingMode.Off);
                }
                flock.gameObject.AddComponent<PortGulls>().Configure(20f + (float)random.NextDouble() * 14f, 4f);
            }
        }

        // ================= The sky =================

        static string DriftAirSkyPath => $"{DriftAirFolder}/Sky.png";

        /// <summary>The sunset dome's picture, Sky.png (the sun at <paramref name="sunAngle"/> round the horizon, radians).</summary>
        internal static void DriftAirSkyTexture(float sunAngle)
        {
            string path = DriftAirSkyPath;
            const int w = 2048, h = 1024; // the dome all round: 512 wide was a blur
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            Color[] stops = { new(1f, 0.56f, 0.26f), new(0.98f, 0.46f, 0.3f), new(0.76f, 0.36f, 0.42f), new(0.36f, 0.28f, 0.52f), new(0.11f, 0.13f, 0.32f) };
            float[] at = { 0f, 0.08f, 0.2f, 0.42f, 1f };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w, v = y / (float)(h - 1);
                    int s = 0;
                    while (s < at.Length - 2 && v > at[s + 1]) s++;
                    Color c = Color.Lerp(stops[s], stops[s + 1], Mathf.InverseLerp(at[s], at[s + 1], v));
                    float off = Mathf.Abs(Mathf.DeltaAngle(u * 360f, sunAngle * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
                    c *= Mathf.Lerp(0.72f, 1f, Mathf.Cos(off) * 0.5f + 0.5f);
                    c += new Color(1f, 0.6f, 0.26f) * (0.65f * Mathf.Exp(-off * off / 0.45f) * Mathf.Exp(-v * v / 0.05f));
                    // Streaks: noise drawn out along the horizon, tiling round it, thinning out overhead.
                    float noise = Mathf.PerlinNoise(Mathf.Cos(u * Mathf.PI * 2f) * 3f + 5f + v * 2f, Mathf.Sin(u * Mathf.PI * 2f) * 3f + v * 34f);
                    float cloud = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.56f, 0.74f, noise)) * Mathf.InverseLerp(0.03f, 0.09f, v) * (1f - Mathf.InverseLerp(0.3f, 0.6f, v));
                    c = Color.Lerp(c, Color.Lerp(new Color(0.42f, 0.28f, 0.42f), new Color(1f, 0.62f, 0.42f), Mathf.Cos(off) * 0.5f + 0.5f), cloud * 0.75f);
                    c += Dither(x, y);
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }

        /// <summary>The sun's bearing round the horizon (radians) the air field's sky is painted for.</summary>
        internal static float DriftAirSunAngle()
        {
            Vector3 sun = (Quaternion.Euler(9f, 75f, 0f) * Vector3.back).normalized;
            return Mathf.Atan2(sun.z, sun.x);
        }

        /// <summary>
        /// A colour's worth of noise under one step of 8 bits (±half a step), different every pixel: a smooth sky saved in
        /// 8 bits shows its steps as bands, and this breaks them up.
        /// </summary>
        static Color Dither(int x, int y)
        {
            uint n = (uint)(x * 73856093) ^ (uint)(y * 19349663);
            n = (n ^ (n >> 13)) * 1274126177u;
            float r = ((n >> 8) & 255) / 255f - 0.5f;
            return new Color(r, r, r, 0f) / 255f;
        }

        // A dome painted with the sunset (one texture: orange at the horizon, deepening through rose to violet overhead, the
        // glow gathered round the sun, thin cloud streaks lit from under), the sun's disc on it. Well inside the camera's far
        // plane (1500 m) wherever on the field the camera is, the fog only a light veil on it.
        static void DriftAirSky(Transform root, AirKit kit)
        {
            const float radius = 950f;
            Vector3 sun = (Quaternion.Euler(9f, 75f, 0f) * Vector3.back).normalized;
            float sunAngle = Mathf.Atan2(sun.z, sun.x);
            DriftAirSkyTexture(sunAngle);
            string path = DriftAirSkyPath;

            Material Unlit(string name, Color colour, Texture2D map = null)
            {
                string matPath = $"{DriftAirFolder}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!m)
                {
                    m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    AssetDatabase.CreateAsset(m, matPath);
                }
                m.SetColor("_BaseColor", colour);
                if (map) m.SetTexture("_BaseMap", map);
                EditorUtility.SetDirty(m);
                return m;
            }

            var dome = new AirMesh();
            const int around = 48, up = 10;
            Vector3 Point(int k, int e)
            {
                float az = k * Mathf.PI * 2f / around, el = e * (Mathf.PI * 0.5f) / up;
                return new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Sin(az)) * radius;
            }
            for (int k = 0; k < around; k++)
            {
                float u0 = k / (float)around, u1 = (k + 1) / (float)around;
                Vector3 inward = -Point(k, 0).normalized;
                // A skirt down past the hills' feet.
                dome.Quad(Point(k, 0) + Vector3.down * 60f, Point(k + 1, 0) + Vector3.down * 60f, Point(k + 1, 0), Point(k, 0),
                    new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 0f), new Vector2(u0, 0f), inward);
                for (int e = 0; e < up; e++)
                {
                    float v0 = e / (float)up, v1 = (e + 1) / (float)up;
                    Vector3 p0 = Point(k, e), p1 = Point(k + 1, e), p2 = Point(k + 1, e + 1), p3 = Point(k, e + 1);
                    if (e == up - 1) dome.Triangle(p0, p1, p3, -(p0 + p3), 0f);
                    else dome.Quad(p0, p1, p2, p3, new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1), -(p0 + p2));
                }
            }
            var domeGo = DriftPortBuilder.Renderer(root, "Sky", kit.Mesh(dome, "Sky"), Unlit("Sky", Color.white, AssetDatabase.LoadAssetAtPath<Texture2D>(path)), ShadowCastingMode.Off);
            domeGo.GetComponent<Renderer>().receiveShadows = false;

            var disc = new AirMesh();
            Vector3 centre = sun * (radius - 20f);
            Vector3 side = Vector3.Cross(Vector3.up, sun).normalized, top = Vector3.Cross(sun, side).normalized;
            for (int k = 0; k < 20; k++)
            {
                float a0 = k * Mathf.PI * 2f / 20f, a1 = (k + 1) * Mathf.PI * 2f / 20f;
                disc.Triangle(centre, centre + (side * Mathf.Cos(a0) + top * Mathf.Sin(a0)) * 46f, centre + (side * Mathf.Cos(a1) + top * Mathf.Sin(a1)) * 46f, -sun);
            }
            var discGo = DriftPortBuilder.Renderer(root, "Sun", kit.Mesh(disc, "SunDisc"), Unlit("SunDisc", new Color(1f, 0.86f, 0.56f)), ShadowCastingMode.Off);
            discGo.GetComponent<Renderer>().receiveShadows = false;
        }

        // Everything that never moves batched together: all but the moving things and what they carry.
        static void DriftAirMarkStatic(Transform root)
        {
            var moving = new HashSet<Transform>();
            foreach (var b in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (b is PortGulls or PortCheer or DriftSpin or DriftWave) moving.Add(b.transform);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root) continue;
                bool under = false;
                for (var x = t; x && x != root; x = x.parent)
                    if (moving.Contains(x)) { under = true; break; }
                if (!under) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }
        }
    }
}
