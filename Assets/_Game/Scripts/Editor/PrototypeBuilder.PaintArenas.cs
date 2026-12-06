using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// What the paint war's later modelled arenas share (Lale Bahçesi and on; Boya Fabrikası and Buz Gölü keep their own builders): for an arena named Paint&lt;X&gt;,
    /// model Art/Arenas/Paint&lt;X&gt;.fbx, scene Map_Paint_&lt;X&gt;, mask Resources/PaintMaps/Paint&lt;X&gt;Mask.txt, the floor's picture Paint&lt;X&gt;_Floor.png.
    /// Here: the stamp and the stale test, the scene's frame (model, stamp, paint layer's link, save), the layer's and the floor's materials, particles,
    /// and the check of PaintMode's contract (layer, link, mask, edge, starts, loose props, registration).
    /// A new arena: its own file with its look, air and rig, one line in <see cref="UpdatePaintArenas"/>, its scene in PaintModelledScenes, its name in PaintMode.SceneArenaNames
    /// and the Loc files (map.paint.N), its floor's surface in MapFloorSurfaces.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const float PaintArenaCell = 3f;
        const float PaintArenaHalf = PaintMode.ModelledCells * PaintArenaCell * 0.5f;

        static string PaintArenaModelPath(string name) => $"{Root}/Art/Arenas/{name}.fbx";
        static string PaintArenaMaskPath(string name) => $"{Root}/Resources/PaintMaps/{name}Mask.txt";
        static string PaintArenaScenePath(string scene) => $"{MapsFolder}/{scene}.unity";

        /// <summary>The upkeep's step for the arenas after Buz Gölü, in arena order: each scene when stale, then PaintMode's map list and the build</summary>
        public static void UpdatePaintArenas()
        {
            UpdatePaintTulip();
            UpdatePaintGraffiti();
        }

        /// <summary>A paint arena's model other than the first two's (those name theirs)</summary>
        static bool IsPaintArenaModel(string path) => path.Contains("/Art/Arenas/Paint") && path.EndsWith(".fbx");

        /// <summary>PaintMode's arenas whose scenes exist, in arena order: what mapScenes holds once registered</summary>
        static string[] PaintArenaScenesBuilt() => PaintModelledScenes.Where(n => File.Exists(PaintArenaScenePath(n))).ToArray();

        static string PaintArenaStamp(string name, int version)
        {
            string model = PaintArenaModelPath(name);
            var bytes = File.Exists(model) ? File.ReadAllBytes(model) : new byte[0];
            return Hash128.Compute(System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes))
                                   + "|" + PaintFactoryOrigin().ToString("F2") + "|v" + version).ToString().Substring(0, 10);
        }

        /// <summary>Model present, scene missing or built from another model / floor centre / version</summary>
        static bool PaintArenaOutOfDate(string name, string scene, int version)
        {
            if (!File.Exists(PaintArenaModelPath(name))) return false;
            string path = PaintArenaScenePath(scene);
            return !File.Exists(path) || !File.ReadAllText(path).Contains($"m_Name: {name} #{PaintArenaStamp(name, version)}");
        }

        /// <summary>Runs a build that opens scenes, then puts the editor's open scenes back (in batch mode only when <paramref name="restoreInBatch"/>)</summary>
        static void PaintArenaKeepingScenes(System.Action build, bool restoreInBatch)
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                build();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if ((restoreInBatch || !Application.isBatchMode) && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>
        /// The scene's frame: a new scene with the model round PaintMode's floor centre, the stamp, what <paramref name="dress"/> makes of it
        /// (it returns the paint layer's renderer and a few words for the log), the map link giving PaintMode the layer, saved with network ids.
        /// </summary>
        static void BuildPaintArenaScene(string name, string scene, int version, System.Func<Transform, Vector3, (Renderer layer, string made)> dress)
        {
            Vector3 origin = PaintFactoryOrigin();
            string model = PaintArenaModelPath(name);
            var built = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(model, name, origin);
            new GameObject($"{name} #{PaintArenaStamp(name, version)}");

            var (layer, made) = dress(root.transform, origin);

            string component = $"{typeof(PaintMode).FullName}, {typeof(PaintMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "factoryLayer", array = false, values = new Object[] { layer } },
            });
            EditorUtility.SetDirty(links);

            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            int colliders = root.GetComponentsInChildren<Collider>(true).Length, renderers = root.GetComponentsInChildren<Renderer>(true).Length;
            string layerName = layer ? layer.name : "MISSING";
            SaveWithNetworkIds(built, PaintArenaScenePath(scene));
            Debug.Log($"[CarParty] {scene} built from {model} at {origin}: {renderers} renderers, {colliders} colliders, {made}, paint layer {layerName}.");
        }

        /// <summary>The paint layer's renderer, dressed: its see-through material, no shadow, not static</summary>
        static Renderer PaintArenaLayer(Transform root, string name)
        {
            var layer = root.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.StartsWith("PAINT_Layer"));
            if (!layer) return null;
            layer.sharedMaterial = PaintArenaLayerMaterial(name);
            layer.shadowCastingMode = ShadowCastingMode.Off;
            layer.lightProbeUsage = LightProbeUsage.Off;
            GameObjectUtility.SetStaticEditorFlags(layer.gameObject, 0);
            return layer;
        }

        /// <summary>
        /// The paint layer's material (&lt;name&gt;_PaintLayer.mat): URP Lit, see-through (alpha blend, no depth write, no shadow), drawn before the other see-through things.
        /// Its own map is a clear texel (&lt;name&gt;_Clear.png), so the layer shows nothing until PaintMode gives its copy the round's paint texture (alpha 0 where bare).
        /// </summary>
        static Material PaintArenaLayerMaterial(string name)
        {
            string clearPath = $"{Root}/Art/Arenas/{name}_Clear.png";
            if (!File.Exists(clearPath))
            {
                var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                image.SetPixels32(Enumerable.Repeat(new Color32(0, 0, 0, 0), 4).ToArray());
                File.WriteAllBytes(clearPath, image.EncodeToPNG());
                Object.DestroyImmediate(image);
                AssetDatabase.ImportAsset(clearPath);
            }
            if (AssetImporter.GetAtPath(clearPath) is TextureImporter importer
                && (!importer.alphaIsTransparency || importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed))
            {
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            string path = $"{Root}/Art/Arenas/{name}_PaintLayer.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(clearPath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.5f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Back);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("_ALPHATEST_ON");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent - 10;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The play floor's material (&lt;name&gt;_Floor.mat): the floor's picture (&lt;name&gt;_Floor.png, written by the arena's Blender script) on the sheet's UVs,
        /// with the surface library's surface named for it in MapFloorSurfaces over it as a detail. Null (and an error) without the picture: the floor keeps the palette.
        /// </summary>
        static Material PaintArenaFloorMaterial(string name)
        {
            string picture = $"{Root}/Art/Arenas/{name}_Floor.png";
            if (!File.Exists(picture))
            {
                Debug.LogError($"[CarParty] {picture} is missing (run ArtSource/Maps/_build/{name}.py): the floor keeps the palette");
                return null;
            }
            if (!AssetImporter.GetAtPath(picture)) AssetDatabase.ImportAsset(picture);
            if (AssetImporter.GetAtPath(picture) is TextureImporter importer
                && (importer.wrapMode != TextureWrapMode.Clamp || importer.anisoLevel != 8 || importer.maxTextureSize != 2048 || !importer.mipmapEnabled
                    || importer.textureCompression != TextureImporterCompression.CompressedHQ || importer.filterMode != FilterMode.Trilinear))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            string file = name + "_Floor";
            if (!MapFloorSurfaces.ContainsKey(file)) Debug.LogWarning($"[CarParty] {file} names no surface in MapFloorSurfaces: concrete");
            var m = MapShaderMaterial(file, "CarParty/Surface Triplanar");
            MapSurfaces(m);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(picture));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_SurfaceUse", 1f);
            m.SetFloat("_Finish", 0f);
            m.SetFloat("_Smoothness", 0.15f);
            m.SetFloat("_NormalStrength", 1f);
            m.SetFloat("_Weathering", 0.5f);
            return m;
        }

        static ParticleSystem PaintArenaParticles(Transform parent, string name, Vector3 at, Material material, int most)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startColor = Color.white;
            main.maxParticles = most;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        static void PaintArenaFade(ParticleSystem ps, float full, float hold)
        {
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, full), new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
        }

        /// <summary>A chimney's smoke rising from a marker and drifting off on the wind</summary>
        static ParticleSystem PaintArenaSmoke(Transform parent, Transform mark, Material material, Vector2 size, float rate, Vector3 wind)
        {
            var smoke = PaintArenaParticles(parent, "Smoke " + mark.name, mark.position, material, 40);
            smoke.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = smoke.emission;
            emission.rateOverTime = rate;
            var shape = smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 5f;
            shape.radius = size.x * 0.25f;
            var drift = smoke.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = new ParticleSystem.MinMaxCurve(wind.x * 0.6f, wind.x * 1.3f);
            drift.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            drift.z = new ParticleSystem.MinMaxCurve(wind.z * 0.6f, wind.z * 1.3f);
            var grow = smoke.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.4f));
            PaintArenaFade(smoke, 0.12f, 0.55f);
            smoke.Play(true);
            return smoke;
        }

        /// <summary>
        /// The things that turn (name part _spinX_/_spinY_/_spinZ_: the model's axis, about the object's own origin): a <see cref="CarParty.Fx.DriftSpin"/> each, not static.
        /// Model x is world x, model y is world z, model z is up.
        /// </summary>
        static int PaintArenaSpinners(Transform root, System.Func<string, float> degreesPerSecond)
        {
            int turning = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true).ToList())
            {
                string n = t.name;
                int at = n.IndexOf("_spin", System.StringComparison.Ordinal);
                if (at < 0 || at + 6 >= n.Length || n[at + 6] != '_') continue;
                Vector3 world = n[at + 5] == 'X' ? Vector3.right : n[at + 5] == 'Y' ? Vector3.forward : Vector3.up;
                t.gameObject.AddComponent<CarParty.Fx.DriftSpin>().Configure(t.InverseTransformDirection(world).normalized, degreesPerSecond(n), turning * 1.7f);
                foreach (var child in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
                turning++;
            }
            return turning;
        }

        /// <summary>
        /// Opens the arena's scene and checks it against PaintMode's contract: the layer's UVs are the square's (a mirrored export's would not be; the layer need not
        /// reach the square's corners), it lies 2 cm over the floor, see-through, no shadow or collider, and a map link gives it to PaintMode;
        /// the mask's solid cells are the ones under something standing (loose props apart) and the floor's top is at the centre's height;
        /// from every open cell rays all round meet the edge inside the paint square, up to a jump's height;
        /// every open cell can be driven to from the starts' ring and the ring is clear;
        /// the loose props (<paramref name="props"/>: every BRK_ kind, null for an arena with none) stand on the floor clear of the rest, with their kind's mass and a network id;
        /// the scene is in the build and in PaintMode.mapScenes at its place.
        /// Returns the scene's roots for the arena's own checks; <paramref name="fail"/> takes each failure.
        /// </summary>
        static GameObject[] CheckPaintArenaContract(string name, string scene, Dictionary<string, (float mass, bool round, Impact.ImpactSurface surface)> props, System.Action<string> fail)
        {
            const float half = PaintArenaHalf, cell = PaintArenaCell;
            string tag = $"[{name}]";
            Vector3 origin = PaintFactoryOrigin();
            var roots = EditorSceneManager.OpenScene(PaintArenaScenePath(scene), OpenSceneMode.Single).GetRootGameObjects();
            var layer = roots.SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true)).FirstOrDefault(f => f.name.StartsWith("PAINT_Layer"));
            if (!layer || !layer.sharedMesh) fail("no PAINT_Layer mesh in the scene");
            else
            {
                var mesh = layer.sharedMesh;
                var vertices = mesh.vertices;
                var uvs = mesh.uv;
                float worst = 0f, lowest = float.MaxValue, highest = float.MinValue;
                var reach = new Bounds(layer.transform.TransformPoint(vertices[0]) - origin, Vector3.zero);
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 world = layer.transform.TransformPoint(vertices[i]);
                    var expected = new Vector2((world.x - (origin.x - half)) / (2f * half), (world.z - (origin.z - half)) / (2f * half));
                    worst = Mathf.Max(worst, (expected - uvs[i]).magnitude);
                    lowest = Mathf.Min(lowest, world.y);
                    highest = Mathf.Max(highest, world.y);
                    reach.Encapsulate(world - origin);
                }
                var normal = layer.transform.TransformDirection(mesh.normals.Length > 0 ? mesh.normals[0] : Vector3.up);
                var renderer = layer.GetComponent<Renderer>();
                var material = renderer ? renderer.sharedMaterial : null;
                Debug.Log($"{tag} UV check: the layer spans x {reach.min.x:F2}..{reach.max.x:F2}, z {reach.min.z:F2}..{reach.max.z:F2} about the centre (square {half:F0}), " +
                          $"worst uv error {worst:F5} over {vertices.Length} vertices, height {lowest - origin.y:F3}..{highest - origin.y:F3} above the floor, normal {normal:F2}, " +
                          $"material {(material ? material.name : "NONE")} queue {(material ? material.renderQueue : 0)} shadows {(renderer ? renderer.shadowCastingMode.ToString() : "-")} collider {(layer.GetComponent<Collider>() ? "YES" : "none")}");
                if (worst > 0.001f) fail($"layer UVs are off the square's by {worst:F4}");
                if (Mathf.Abs(lowest - origin.y - 0.02f) > 0.005f || Mathf.Abs(highest - origin.y - 0.02f) > 0.005f) fail("the layer is not 2 cm over the floor");
                if (normal.y < 0.99f) fail("the layer faces " + normal);
                if (layer.GetComponent<Collider>()) fail("the layer has a collider");
                if (!material || material.GetFloat("_Surface") < 0.5f || material.GetFloat("_ZWrite") > 0.5f || material.GetShaderPassEnabled("ShadowCaster")) fail("the layer's material is not see-through");
                if (renderer && renderer.shadowCastingMode != ShadowCastingMode.Off) fail("the layer casts shadows");
            }

            var links = roots.SelectMany(r => r.GetComponentsInChildren<MapLinks>(true)).FirstOrDefault();
            var link = links ? links.Links.FirstOrDefault(l => l.field == "factoryLayer") : null;
            if (link == null || link.values.Length != 1 || !(link.values[0] is Renderer) || (layer && link.values[0] != layer.GetComponent<Renderer>())) fail("no map link gives PaintMode the layer");

            // the floor and what stands on it, by rays (the scene's colliders, as the cars meet them); the mask knows nothing of the loose props
            Physics.SyncTransforms();
            float Top(Vector3 at)
            {
                float top = float.NegativeInfinity;
                foreach (var hit in Physics.RaycastAll(at + Vector3.up * 28f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.rigidbody) top = Mathf.Max(top, hit.point.y - origin.y);
                return top;
            }

            string maskPath = PaintArenaMaskPath(name);
            string[] rows = File.Exists(maskPath) ? File.ReadAllText(maskPath).Replace("\r", "").Split('\n') : new string[0];
            int side = PaintMode.ModelledCells;
            bool masked = rows.Length == side && rows.All(r => r.Length == side);
            if (!masked) fail($"the mask is {rows.Length} lines of {string.Join("/", rows.Select(r => r.Length).Distinct())}, not {side} x {side}");
            else
            {
                int solid = 0, noBomb = 0, solidFlat = 0, openRaised = 0, noFloor = 0, unknown = 0;
                var odd = new List<string>();
                for (int z = 0; z < side; z++)
                for (int x = 0; x < side; x++)
                {
                    char c = rows[z][x];
                    if (c == '#') solid++;
                    else if (c == 'b') noBomb++;
                    else if (c != '.') unknown++;
                    var local = new Vector3((x + 0.5f) * cell - half, 0f, (z + 0.5f) * cell - half);
                    // the mask's own rule (the arena's script): solid when half of the cell's 6 x 6 samples are under something; a little slack for the edge cases
                    int raised = 0, missing = 0;
                    float low = 0f;
                    for (int j = 0; j < 6; j++)
                    for (int i = 0; i < 6; i++)
                    {
                        float top = Top(origin + local + new Vector3(i * 0.5f - 1.25f, 0f, j * 0.5f - 1.25f));
                        if (float.IsNegativeInfinity(top)) missing++;
                        else if (top > 0.5f) raised++;
                        else if (Mathf.Abs(top) > Mathf.Abs(low)) low = top;
                    }
                    if (missing > 0) { noFloor++; if (odd.Count < 8) odd.Add($"hole@{x},{z}"); }
                    else if (c == '#' && raised < 13) { solidFlat++; if (odd.Count < 8) odd.Add($"flat#{x},{z}({raised}/36)"); }
                    else if (c != '#' && raised > 23) { openRaised++; if (odd.Count < 8) odd.Add($"raised@{x},{z}({c},{raised}/36)"); }
                    else if (Mathf.Abs(low) > 0.02f) { noFloor++; if (odd.Count < 8) odd.Add($"floor{low:0.00}@{x},{z}"); }
                }
                Debug.Log($"{tag} Mask check: {rows.Length} x {rows[0].Length} cells, solid {solid}, no-bomb {noBomb}, open {side * side - solid - noBomb}; " +
                          $"against the scene's colliders: solid but flat {solidFlat}, open but raised {openRaised}, floor not at the centre's height {noFloor} [{string.Join(" ", odd)}]");
                if (unknown > 0) fail($"{unknown} unknown mask characters");
                if (solidFlat > 0 || noFloor > 0) fail("the mask and the scene disagree (mirrored?)");
                if (openRaised > 0) fail("something stands on cells the mask leaves open");
            }

            if (masked)
            {
                // a car cannot leave: from every open cell, rays all round meet the edge's wall (or something standing on the floor) inside the paint square, up to a jump's height
                int gaps = 0, casts = 0;
                float nearest = float.MaxValue, farthest = 0f;
                for (int z = 0; z < side; z++)
                for (int x = 0; x < side; x++)
                {
                    if (rows[z][x] == '#') continue;
                    var from = origin + new Vector3((x + 0.5f) * cell - half, 0f, (z + 0.5f) * cell - half);
                    if (Top(from) > 0.5f) continue;     // under something small that stands in an open cell
                    for (int k = 0; k < 16; k++)
                    foreach (float height in new[] { 0.5f, 3f, 9f })
                    {
                        var direction = Quaternion.Euler(0f, k * 22.5f + 7f, 0f) * Vector3.forward;
                        casts++;
                        var hits = Physics.RaycastAll(from + Vector3.up * height, direction, 200f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.rigidbody).ToArray();
                        if (hits.Length == 0) { gaps++; continue; }
                        var at = hits.OrderBy(h => h.distance).First().point - origin;
                        if (Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.z)) > half + 0.05f) gaps++;
                        if (height > 8f)
                        {
                            float far = new Vector2(at.x, at.z).magnitude;
                            nearest = Mathf.Min(nearest, far);
                            farthest = Mathf.Max(farthest, far);
                        }
                    }
                }
                Debug.Log($"{tag} Edge check: {casts} rays out from the open cells, the edge's wall {nearest:F1}..{farthest:F1} m from the centre (paint square {half:F0}), gaps {gaps}");
                if (gaps > 0 || casts == 0) fail("the edge leaves gaps");

                // every open cell can be driven to from the ring the cars start on (PaintMode.SpawnPose: 0.62 of the half side), and the ring is clear all round
                float ring = half * 0.62f;
                int open = rows.Sum(r => r.Count(ch => ch != '#')), solidStarts = 0, tightStarts = 0;
                var seen = new HashSet<int>();
                var todo = new Stack<int>();
                var ringCells = new List<int>();
                for (int a = 0; a < 360; a += 5)
                {
                    var local = Quaternion.Euler(0f, a, 0f) * Vector3.forward * ring;
                    int x = Mathf.FloorToInt((local.x + half) / cell), z = Mathf.FloorToInt((local.z + half) / cell);
                    if (rows[z][x] == '#') { solidStarts++; continue; }
                    ringCells.Add(x + side * z);
                    for (int k = 0; k < 12; k++)
                        if (Physics.Raycast(origin + local + Vector3.up * 0.6f, Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward, 4f, ~0, QueryTriggerInteraction.Ignore)) { tightStarts++; break; }
                }
                if (ringCells.Count > 0)
                {
                    seen.Add(ringCells[0]);
                    todo.Push(ringCells[0]);
                }
                while (todo.Count > 0)
                {
                    int c = todo.Pop(), x = c % side, z = c / side;
                    foreach (var (nx, nz) in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
                        if (nx >= 0 && nz >= 0 && nx < side && nz < side && rows[nz][nx] != '#' && seen.Add(nx + side * nz)) todo.Push(nx + side * nz);
                }
                int strandedStarts = ringCells.Count(c => !seen.Contains(c));
                Debug.Log($"{tag} Reach check: {open} paintable cells ({100f * open / (side * side):F1}% of the square), {open - seen.Count} cut off from the starts; " +
                          $"the starts' ring at {ring:F1} m: {solidStarts} bearings on solid cells, {strandedStarts} cut off, {tightStarts} with something within 4 m");
                if (open - seen.Count > 0) fail("some paintable cells cannot be reached");
                if (solidStarts > 0 || strandedStarts > 0 || tightStarts > 0) fail("a start is blocked");
            }

            // the loose props: each a body with its kind's mass, a collider and a network id, standing on the floor clear of what stands on it
            var loose = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name.StartsWith("BRK_")).ToArray();
            if (props == null)
            {
                if (loose.Length > 0) fail($"{loose.Length} loose props and no masses for them");
            }
            else
            {
                int bare = 0, unknownKind = 0, offMass = 0, floating = 0, onSolid = 0;
                var kinds = new SortedDictionary<string, int>();
                var inSolidCell = new List<string>();
                foreach (var t in loose)
                {
                    string kind = BreakableType(t.name);
                    kinds[kind] = kinds.TryGetValue(kind, out int had) ? had + 1 : 1;
                    var body = t.GetComponent<Rigidbody>();
                    var shape = t.GetComponent<Collider>();
                    if (!body || !shape || !t.GetComponent<Unity.Netcode.NetworkObject>()) { bare++; continue; }
                    if (!props.TryGetValue(kind, out var type)) unknownKind++;
                    else if (!Mathf.Approximately(body.mass, type.mass)) offMass++;
                    float foot = t.GetComponentsInChildren<Collider>().Min(c => c.bounds.min.y) - origin.y;
                    if (Mathf.Abs(foot) > 0.06f) floating++;
                    var at = t.position - origin;
                    int x = Mathf.FloorToInt((at.x + half) / cell), z = Mathf.FloorToInt((at.z + half) / cell);
                    // sunk into the edge or something standing (its own shapes against the scene's, the floor apart), or off the square;
                    // a solid cell's free part is no harm (said, not failed)
                    float sunk = 0f;
                    foreach (var own in t.GetComponents<Collider>())
                    foreach (var other in Physics.OverlapBox(own.bounds.center, own.bounds.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        if (!other.attachedRigidbody && !other.name.EndsWith("_floor")
                            && Physics.ComputePenetration(own, t.position, t.rotation, other, other.transform.position, other.transform.rotation, out _, out float depth)) sunk = Mathf.Max(sunk, depth);
                    bool under = sunk > 0.03f;
                    if (x < 0 || z < 0 || x >= side || z >= side || under)
                    {
                        onSolid++;
                        Debug.LogWarning($"{tag} {t.name} at {at.x:F2}, {at.z:F2} (cell {x},{z}) is off the square or {sunk:F2} m into something standing");
                    }
                    else if (masked && rows[z][x] == '#') inSolidCell.Add($"{t.name}@{x},{z}");
                }
                Debug.Log($"{tag} Loose props: {loose.Length} ({string.Join(", ", kinds.Select(k => $"{k.Key} x{k.Value}"))}); no body, collider or network id {bare}, " +
                          $"kinds without a mass {unknownKind}, off their kind's mass {offMass}, not standing on the floor {floating}, in something standing or outside {onSolid}; " +
                          $"on the free part of a solid cell (no paint under it) {inSolidCell.Count} [{string.Join(" ", inSolidCell)}]");
                if (bare > 0) fail("a loose prop has no body, collider or network id");
                if (unknownKind > 0) fail("a loose prop's kind has no mass");
                if (offMass > 0) fail("a loose prop does not weigh what its kind does");
                if (floating > 0) fail("a loose prop does not stand on the floor");
                if (onSolid > 0) fail("a loose prop is in something standing or outside the square");
            }

            string path = PaintArenaScenePath(scene);
            bool inBuild = EditorBuildSettings.scenes.Any(b => b.path == path && b.enabled);
            var listed = File.Exists(PlaygroundScenePath) ? PaintModeMapScenesInFile(File.ReadAllText(PlaygroundScenePath)) : null;
            Debug.Log($"{tag} Registered: in the build {inBuild}, PaintMode.mapScenes [{(listed == null ? "?" : string.Join(", ", listed))}], floor centre {origin}");
            if (!inBuild || listed == null || !listed.SequenceEqual(PaintArenaScenesBuilt()) || !listed.Contains(scene)) fail("the scene is not registered at its place among PaintMode's arenas");
            if (!PaintMode.MaskResourceFor(scene).EndsWith("/" + name + "Mask")) fail("PaintMode looks for this scene's mask under another name");
            return roots;
        }
    }
}
