using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cameras;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// SAVAŞ YARIŞI "Dinozor Vadisi" (docs/MapPlan.md 3.5 #3): Map_Combat_Dino, a prehistoric jungle river valley in morning
    /// haze, from the prefixed model of ArtSource/Maps/_build/CombatDino.py (Art/Arenas/CombatDino.fbx) and its centre line
    /// (ArtSource/Tracks/CombatDino.path.json).
    /// <para>
    /// The scene holds its own <see cref="RaceTrackSet"/> with this one track; <see cref="MapLinks"/> hands it to the
    /// Playground's combat race when the scene loads (every machine), so CombatRaceMode's "tracks" is this track for the round.
    /// </para>
    /// <para>
    /// The lap (v2) is about 4.8 km with 20 gates about 240 m apart: the start straight, the south jungle's sweepers, esses and
    /// hairpin, the tunnel behind the fall, fast kinks along the escarpment, the NE hairpin, the Brachio straight, the north
    /// jungle up to the crest, the far-west loop and the log-bridge split; no straight much over 250 m, corners r 35 and up.
    /// </para>
    /// <para>
    /// Heights in the model: road 0 at the start, south crest 7, south hairpin 1.5, tunnel 3, NE hairpin 12, Brachio straight 5,
    /// north crest 18, split 4; water -5. Paint on the road
    /// 3 cm up; the Brachio's shadow 6 cm. Rails 1.4 m, invisible walls 8 m (Ignore Raycast, the camera looks through them);
    /// the fall check 10 m under the lowest road, a KillVolume under that.
    /// </para>
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int CombatDinoVersion = 2;
        const string CombatDinoSceneName = "Map_Combat_Dino";
        const string CombatDinoStampPrefix = "Dinozor Vadisi #";
        const string CombatDinoShown = "Dinozor Vadisi";
        const string CombatDinoGenerated = "Assets/_Game/Art/Arenas/CombatDinoGenerated";
        // Far from every other map's place (only one combat map is loaded at a time; the Playground's own race tracks stay
        // within about 2.7 km of the middle), and high enough for the fall check to be well above any y=0 ground.
        static readonly Vector3 CombatDinoCenter = new(4200f, 300f, 4200f);

        static string CombatDinoModelPath => $"{Root}/Art/Arenas/CombatDino.fbx";
        static string CombatDinoScenePath => $"{MapsFolder}/{CombatDinoSceneName}.unity";

        static string CombatDinoStamp()
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Tracks", "CombatDino.path.json"));
            var text = new System.Text.StringBuilder("v" + CombatDinoVersion);
            if (File.Exists(CombatDinoModelPath)) text.Append(System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(CombatDinoModelPath))));
            if (File.Exists(path)) text.Append(System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(path))));
            return Hash128.Compute(text.ToString()).ToString().Substring(0, 10);
        }

        static bool CombatDinoOutOfDate() =>
            File.Exists(CombatDinoModelPath)
            && (!File.Exists(CombatDinoScenePath) || !File.ReadAllText(CombatDinoScenePath).Contains("m_Name: " + CombatDinoStampPrefix + CombatDinoStamp()));

        static bool CombatDinoRegistered()
        {
            if (!EditorBuildSettings.scenes.Any(b => b.path == CombatDinoScenePath && b.enabled)) return false;
            return !File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + CombatDinoSceneName);
        }

        /// <summary>The upkeep: the valley built again when its model changed, and put on the combat race's map list.</summary>
        public static void BuildCombatDinoIfOutOfDate()
        {
            bool due = CombatDinoOutOfDate();
            bool unregistered = File.Exists(CombatDinoModelPath) && !CombatDinoRegistered();
            if (!due && !unregistered) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if (due) BuildCombatDinoScene();
                RegisterCombatDino();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Combat/Rebuild Dinozor Vadisi")]
        public static void BuildCombatDino()
        {
            BuildCombatDinoScene();
            RegisterCombatDino();
        }

        static void RegisterCombatDino()
        {
            if (!File.Exists(CombatDinoScenePath)) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == CombatDinoScenePath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(CombatDinoScenePath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + CombatDinoSceneName)) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<CombatRaceMode>(true))
                {
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    var list = so.FindProperty("mapScenes");
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = CombatDinoSceneName;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log("[CarParty] The combat race plays in the dinosaur valley too.");
        }

        static void BuildCombatDinoScene()
        {
            if (!File.Exists(CombatDinoModelPath))
            {
                Debug.LogWarning("[CarParty] Art/Arenas/CombatDino.fbx is missing: run ArtSource/Maps/_build/CombatDino.py first.");
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CombatDinoEnsureFolder(CombatDinoGenerated);

            var holder = new GameObject(CombatDinoStampPrefix + CombatDinoStamp()).transform;
            var root = InstantiatePrefixedModel(CombatDinoModelPath, "CombatDino", CombatDinoCenter).transform;
            root.SetParent(holder, true);

            // Nothing sees or rests on the invisible walls; the camera looks through them.
            foreach (var t in FindAllPrefixed(root, "COL_"))
            {
                t.gameObject.layer = 2; // Ignore Raycast
                t.gameObject.AddComponent<CameraPassThrough>();
            }
            Physics.SyncTransforms();

            var set = CombatDinoTrack(root, holder);
            CombatDinoLinks(set, holder);
            var rig = CombatDinoLife(root, holder);
            CombatDinoTorches(root);

            // Far under everything: the race's fall check (10 m under the lowest road) has already caught whatever could get there.
            var killVolume = new GameObject("KillVolume");
            killVolume.transform.SetParent(holder, false);
            killVolume.transform.position = CombatDinoCenter + Vector3.down * 60f;
            killVolume.layer = 2;
            var killBox = killVolume.AddComponent<BoxCollider>();
            killBox.isTrigger = true;
            killBox.size = new Vector3(5000f, 10f, 5000f);

            // A humid morning: the sun low in the east, pale green haze thick enough to swallow the far side of the valley.
            var fog = new Color(0.71f, 0.81f, 0.72f);
            // Its own object in the middle of the valley: it measures its reach from where it stands (the holder is at the origin).
            var air = new GameObject("Atmosphere");
            air.transform.SetParent(holder, false);
            air.transform.position = CombatDinoCenter;
            var atmosphere = air.AddComponent<DriftAtmosphere>();
            atmosphere.Configure(new Vector3(24f, -62f, 0f), new Color(1f, 0.86f, 0.66f), 1.45f, fog, 0.0016f, new Color(0.7f, 0.82f, 0.76f),
                new Color(0.58f, 0.74f, 0.66f), new Color(0.74f, 0.8f, 0.6f), new Color(0.24f, 0.3f, 0.2f), 1f);
            atmosphere.Within(2200f).ClearToSky();

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = 0.0016f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.74f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.74f, 0.8f, 0.6f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.3f, 0.2f);
            RenderSettings.skybox = null;

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, CombatDinoScenePath);
            Debug.Log($"[CarParty] {CombatDinoSceneName} built ({CombatDinoShown}); walker rig: {(rig ? "ok" : "MISSING")}.");
        }

        static void CombatDinoEnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            CombatDinoEnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        // ================= The track =================

        /// <summary>This map's <see cref="RaceTrackSet"/>: gates on the markers, the starting grid, the fall height, the bots' line.</summary>
        static RaceTrackSet CombatDinoTrack(Transform root, Transform holder)
        {
            var markers = FindAllPrefixed(root, "MK_GATE_");
            var poses = markers.Select(m =>
            {
                var forward = Vector3.ProjectOnPlane(m.forward, Vector3.up);
                return new Pose(m.position, forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity);
            }).ToArray();
            var halfWidths = poses.Select(p => GateHalfWidth(p, root)).ToArray();
            var arches = BuildRaceGates("RaceGates_CombatDino", poses, halfWidths);
            arches.gates[0].parent.SetParent(holder, true);

            var spawns = FindAllPrefixed(root, "MK_SPAWN_");
            var fall = FindPrefixed(root, "MK_FALL_Y");
            float fallY = fall ? fall.position.y : arches.gates.Min(g => g.position.y) - 10f;
            var path = LoadTrackPath("CombatDino", markers.Select(m => m.position).ToArray());
            var gatePathIndex = arches.gates.Select(g => ClosestIndex(path, g.position)).ToArray();

            var go = new GameObject("RaceTracks_CombatDino");
            go.transform.SetParent(holder, false);
            var set = go.AddComponent<RaceTrackSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("tracks");
            list.arraySize = 1;
            var element = list.GetArrayElementAtIndex(0);
            element.FindPropertyRelative("name").stringValue = CombatDinoShown;
            AssignArray(element.FindPropertyRelative("gates"), arches.gates);
            var widths = element.FindPropertyRelative("gateHalfWidths");
            widths.arraySize = halfWidths.Length;
            for (int i = 0; i < halfWidths.Length; i++) widths.GetArrayElementAtIndex(i).floatValue = halfWidths[i];
            AssignArray(element.FindPropertyRelative("banners"), arches.banners);
            AssignArray(element.FindPropertyRelative("spawns"), spawns);
            element.FindPropertyRelative("fallY").floatValue = fallY;
            var points = element.FindPropertyRelative("path");
            points.arraySize = path.Length;
            for (int i = 0; i < path.Length; i++) points.GetArrayElementAtIndex(i).vector3Value = path[i];
            var indices = element.FindPropertyRelative("gatePathIndex");
            indices.arraySize = gatePathIndex.Length;
            for (int i = 0; i < gatePathIndex.Length; i++) indices.GetArrayElementAtIndex(i).intValue = gatePathIndex[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            if (spawns.Length == 0 || path.Length == 0)
                Debug.LogWarning($"[CarParty] {CombatDinoShown}: {spawns.Length} starts, {path.Length} path points.");
            Debug.Log($"[CarParty] {CombatDinoShown}: {arches.gates.Length} gates {halfWidths.Min() * 2f:0}-{halfWidths.Max() * 2f:0} m wide, {spawns.Length} starts, {path.Length} path points, falls below {fallY:0.0}.");
            return set;
        }

        /// <summary>The scene's set becomes the combat race's "tracks" while the map is loaded, on every machine.</summary>
        static void CombatDinoLinks(RaceTrackSet set, Transform holder)
        {
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new()
                {
                    target = "GameSystems",
                    component = $"{typeof(CombatRaceMode).FullName}, {typeof(CombatRaceMode).Assembly.GetName().Name}",
                    field = "tracks",
                    values = new Object[] { set },
                },
            });
        }

        // ================= The life =================

        static void CombatDinoFree(Transform t)
        {
            foreach (var part in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0);
        }

        static CombatDinoRig CombatDinoLife(Transform root, Transform holder)
        {
            Transform Mark(string name) => FindPrefixed(root, name);
            var baseMark = Mark("MK_BRACHIO_BASE");
            var head = Mark("MK_BRACHIO_HEAD");
            Transform a0 = Mark("MK_BRACHIO_A0"), a1 = Mark("MK_BRACHIO_A1"), b0 = Mark("MK_BRACHIO_B0"), b1 = Mark("MK_BRACHIO_B1");
            if (!baseMark || !head || !a0 || !a1 || !b0 || !b1)
            {
                Debug.LogError("[CarParty] CombatDino.fbx has no Brachio markers.");
                return null;
            }

            var rig = holder.gameObject.AddComponent<CombatDinoRig>();

            // The walker: its pieces under one body at its feet, turned as the markers say the model faces.
            var walker = new GameObject("Brachio");
            walker.transform.SetParent(holder, false);
            walker.transform.SetPositionAndRotation(baseMark.position, Quaternion.identity);
            walker.layer = 2;
            var body = walker.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            walker.AddComponent<CameraPassThrough>();
            Transform Piece(string key)
            {
                var t = FindPrefixed(root, $"DECO_CombatDinoBrachio{key}");
                if (!t)
                {
                    Debug.LogError($"[CarParty] CombatDino.fbx has no Brachio {key}.");
                    return null;
                }
                CombatDinoFree(t);
                t.SetParent(walker.transform, true);
                return t;
            }
            Piece("Body");
            var neck = Piece("Neck");
            var tail = Piece("Tail");
            var legs = new[] { Piece("LegFL"), Piece("LegFR"), Piece("LegBL"), Piece("LegBR") };
            // Solid: the legs (static boxes, wider than they swing), the belly from 4.6 m up. A car can get between the legs.
            Vector3 forward = Vector3.ProjectOnPlane(head.position - baseMark.position, Vector3.up).normalized;
            Vector3 sideways = Vector3.Cross(Vector3.up, forward);
            void Box(string name, Vector3 centre, Vector3 size)
            {
                var c = new GameObject(name);
                c.transform.SetParent(walker.transform, false);
                c.transform.localPosition = centre;
                c.transform.localRotation = Quaternion.LookRotation(forward);
                c.layer = 2;
                c.AddComponent<BoxCollider>().size = size;
                c.AddComponent<CameraPassThrough>();
            }
            foreach (var (sx, fy) in new[] { (-2.05f, 3f), (2.05f, 3f), (-2.05f, -2.4f), (2.05f, -2.4f) })
                Box("Leg collider", sideways * sx + forward * fy + Vector3.up * 2.6f, new Vector3(1.7f, 5.2f, 3f));
            Box("Body collider", forward * 0.2f + Vector3.up * 6.7f, new Vector3(5.2f, 4.2f, 8f));
            Box("Neck collider", forward * 6f + Vector3.up * 10.2f, new Vector3(2f, 7f, 5f));
            Box("Tail collider", forward * -7f + Vector3.up * 5.9f, new Vector3(1.6f, 1.8f, 8f));

            // Its shadow: a soft dark oval on the ground, reaching ahead when it nears the road.
            var quad = CombatDinoAsset("Quad.asset", () =>
            {
                var m = new Mesh { name = "CombatDinoQuad" };
                m.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
                m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
                m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            });
            var shadow = new GameObject("Brachio shadow");
            shadow.transform.SetParent(holder, false);
            shadow.transform.position = baseMark.position + Vector3.up * 0.06f;
            shadow.AddComponent<MeshFilter>().sharedMesh = quad;
            var shadowRenderer = shadow.AddComponent<MeshRenderer>();
            shadowRenderer.sharedMaterial = CombatDinoSeeThrough("Shadow", CombatDinoBlob(), new Color(0.02f, 0.02f, 0.03f, 0.45f));
            shadowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            shadowRenderer.receiveShadows = false;

            // The lamps on the crossing posts.
            var lamp = CombatDinoLampMaterial();
            var beacons = new List<Renderer>();
            foreach (var m in FindAllPrefixed(root, "MK_BEACON_"))
            {
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(ball.GetComponent<Collider>());
                ball.name = "Crossing lamp";
                ball.transform.SetParent(holder, false);
                ball.transform.position = m.position;
                ball.transform.localScale = Vector3.one * 0.62f;
                var r = ball.GetComponent<Renderer>();
                r.sharedMaterial = lamp;
                r.shadowCastingMode = ShadowCastingMode.Off;
                beacons.Add(r);
            }
            rig.ConfigureWalker(body, legs, neck, tail, a0.position, a1.position, b0.position, b1.position, forward, shadow.transform, shadowRenderer, beacons.ToArray());

            // The falls' sheets, between the marker pairs (top corner, bottom corner).
            var curtains = new List<Renderer>();
            var sheet = CombatDinoSeeThrough("Waterfall", CombatDinoStreaks(), new Color(0.84f, 0.97f, 0.95f, 0.86f));
            for (int k = 0; ; k++)
            {
                var top = Mark($"MK_CURTAIN_{k}A");
                var bottom = Mark($"MK_CURTAIN_{k}B");
                if (!top || !bottom) break;
                curtains.Add(CombatDinoCurtain(k, top.position, bottom.position, sheet, holder));
            }

            var logs = FindAllPrefixed(root, "DECO_CombatDinoDriftLog_");
            var pteros = FindAllPrefixed(root, "DECO_CombatDinoPtero_");
            var spray = FindAllPrefixed(root, "DECO_CombatDinoSpray_");
            foreach (var t in logs.Concat(pteros).Concat(spray)) CombatDinoFree(t);
            var river = FindAllPrefixed(root, "MK_RIVER_").Select(t => t.position).ToArray();
            rig.ConfigureLife(curtains.ToArray(), logs, river, pteros, new Vector3(CombatDinoCenter.x, baseMark.position.y, CombatDinoCenter.z), spray);

            // Big ferns nodding in the air off the river.
            int fern = 0;
            foreach (var t in FindAllPrefixed(root, "DECO_CombatDinoFernSway_"))
            {
                CombatDinoFree(t);
                t.gameObject.AddComponent<DriftWave>().Configure(Vector3.right, 3.5f + (fern % 3), 3.4f + fern * 0.21f, fern * 0.7f);
                fern++;
            }
            EditorUtility.SetDirty(rig);
            return rig;
        }

        static void CombatDinoTorches(Transform root)
        {
            foreach (var m in FindAllPrefixed(root, "MK_TORCH_"))
            {
                var light = new GameObject("Torch light").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.position = m.position;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.68f, 0.34f);
                light.range = 24f;
                light.intensity = 7f;
                light.shadows = LightShadows.None;
            }
        }

        // ================= Assets it makes =================

        delegate T Make<T>() where T : Object;

        static T CombatDinoAsset<T>(string file, Make<T> make) where T : Object
        {
            string path = $"{CombatDinoGenerated}/{file}";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = make();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        // A sheet of falling water from the top corner to the bottom corner, its texture repeating down it.
        static Renderer CombatDinoCurtain(int k, Vector3 top, Vector3 bottom, Material material, Transform holder)
        {
            float height = top.y - bottom.y;
            Vector3 topEnd = new(bottom.x, top.y, bottom.z), bottomStart = new(top.x, bottom.y, top.z);
            Vector3 origin = (top + bottom) * 0.5f;
            float width = Vector3.Distance(top, topEnd);
            var mesh = CombatDinoAsset($"Curtain{k}.asset", () => new Mesh { name = $"CombatDinoCurtain{k}" });
            mesh.Clear();
            mesh.vertices = new[] { top - origin, topEnd - origin, bottom - origin, bottomStart - origin };
            mesh.uv = new[] { new Vector2(0f, height / 22f), new Vector2(width / 22f, height / 22f), new Vector2(width / 22f, 0f), Vector2.zero };
            // One sheet: its material draws both faces, for the river and for the tunnel behind it.
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var go = new GameObject($"Waterfall {k}");
            go.transform.SetParent(holder, false);
            go.transform.position = origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        // See-through and unlit (the fall lights itself), both sides, no depth written.
        static Material CombatDinoSeeThrough(string name, Texture2D texture, Color color)
        {
            string path = $"{CombatDinoGenerated}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material CombatDinoLampMaterial()
        {
            string path = $"{CombatDinoGenerated}/Lamp.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", new Color(0.22f, 0.13f, 0.06f));
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D CombatDinoTexture(string file, int width, int height, System.Func<int, int, Color> pixel, TextureWrapMode wrap)
        {
            string path = $"{CombatDinoGenerated}/{file}";
            if (!File.Exists(path))
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        texture.SetPixel(x, y, pixel(x, y));
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                bool changed = importer.wrapMode != wrap || !importer.alphaIsTransparency;
                importer.wrapMode = wrap;
                importer.alphaIsTransparency = true;
                if (changed) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Streaks of foam down darker, half-clear water; repeats both ways.
        static Texture2D CombatDinoStreaks()
        {
            const int w = 128, h = 256;
            var random = new System.Random(55);
            var columns = new float[w];
            var phases = new float[w];
            for (int x = 0; x < w; x++)
            {
                columns[x] = (float)random.NextDouble();
                phases[x] = (float)random.NextDouble() * Mathf.PI * 2f;
            }
            return CombatDinoTexture("Streaks.png", w, h, (x, y) =>
            {
                float column = (columns[x] + columns[(x + 1) % w] + columns[(x + 2) % w]) / 3f;
                float along = 0.5f + 0.5f * Mathf.Sin(y / (float)h * Mathf.PI * 2f * (1 + x % 5) + phases[x]);
                float foam = Mathf.Clamp01((column - 0.42f) * 3f) * (0.55f + 0.45f * along);
                Color c = Color.Lerp(new Color(0.42f, 0.74f, 0.74f), Color.white, foam);
                c.a = Mathf.Lerp(0.5f, 1f, foam);
                return c;
            }, TextureWrapMode.Repeat);
        }

        // A soft oval: dark in the middle, nothing at its edge. Its colour comes from the material.
        static Texture2D CombatDinoBlob() =>
            CombatDinoTexture("Blob.png", 64, 64, (x, y) =>
            {
                float dx = (x + 0.5f) / 32f - 1f, dy = (y + 0.5f) / 32f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                return new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.55f, 1f, d)));
            }, TextureWrapMode.Clamp);
    }
}
