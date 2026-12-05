using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// The paint war's <b>Buz Gölü</b> (Map_Paint_IceLake, PaintMode's arena 5): a small frozen mountain lake whose shore is the edge of the play floor, PaintIceLake.fbx (PaintIceLake.py),
    /// built round PaintMode's floor centre so its 120 m of ice is the mode's 40 x 40 cells.
    /// The scene holds the model, the see-through paint layer's material (PaintMode clones it and gives it the round's paint texture),
    /// its light (<see cref="DriftAtmosphere"/>, a low afternoon sun over the open lake), a little snow in the air, smoke from the chimneys, the fire at the middle,
    /// the gondolas riding the ski lift, and the <see cref="MapLinks"/> giving PaintMode the layer.
    /// The cells under something solid come from Resources/PaintMaps/PaintIceLakeMask.txt, written by the same Blender script.
    /// Built again when the model changes (<see cref="BuildPaintIceLakeIfOutOfDate"/>); <see cref="RegisterPaintFactory"/> names it among PaintMode's map scenes and puts it in the build.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int PaintIceLakeVersion = 3;
        public const string PaintIceLakeScene = "Map_Paint_IceLake";
        const string PaintIceLakeModelPath = Root + "/Art/Arenas/PaintIceLake.fbx";
        const string PaintIceLakeMaskPath = Root + "/Resources/PaintMaps/PaintIceLakeMask.txt";
        const string PaintIceLakeStampPrefix = "PaintIceLake #";
        const float PaintIceLakeCell = 3f;
        const float PaintIceLakeHalf = PaintMode.ModelledCells * PaintIceLakeCell * 0.5f;

        // the light comes low over the open lake, 33 degrees up, onto the village and the cliff (PaintIceLake.py SUN_EL, SUN_AZ)
        static readonly Vector3 PaintIceLakeSun = new(33f, 230f, 0f);

        static string PaintIceLakePath => $"{MapsFolder}/{PaintIceLakeScene}.unity";

        static string PaintIceLakeStamp()
        {
            var bytes = File.Exists(PaintIceLakeModelPath) ? File.ReadAllBytes(PaintIceLakeModelPath) : new byte[0];
            return Hash128.Compute(System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes))
                                   + "|" + PaintFactoryOrigin().ToString("F2") + "|v" + PaintIceLakeVersion).ToString().Substring(0, 10);
        }

        /// <summary>Model present, scene missing or built from another model / floor centre / version</summary>
        public static bool PaintIceLakeOutOfDate()
        {
            if (!File.Exists(PaintIceLakeModelPath)) return false;
            return !File.Exists(PaintIceLakePath) || !File.ReadAllText(PaintIceLakePath).Contains("m_Name: " + PaintIceLakeStampPrefix + PaintIceLakeStamp());
        }

        public static void BuildPaintIceLakeIfOutOfDate()
        {
            if (!PaintIceLakeOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildPaintIceLakeScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>The upkeep's step: the scene when stale, then PaintMode's map list and the build (no-ops when they hold)</summary>
        public static void UpdatePaintIceLake()
        {
            BuildPaintIceLakeIfOutOfDate();
            RegisterPaintFactory();
        }

        [MenuItem("Car Party/Maps/Paint/Rebuild Buz Gölü")]
        public static void BuildPaintIceLake()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildPaintIceLakeScene();
                RegisterPaintFactory();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (!Application.isBatchMode && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>From the command line: builds, registers and checks the scene (<c>-executeMethod CarParty.EditorTools.PrototypeBuilder.BuildAndCheckPaintIceLake</c>)</summary>
        public static void BuildAndCheckPaintIceLake()
        {
            BuildPaintIceLakeScene();
            RegisterPaintFactory();
            bool ok = CheckPaintIceLake();
            Debug.Log($"[CarParty] Paint ice lake check: {(ok ? "PASS" : "FAIL")}");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        static void BuildPaintIceLakeScene()
        {
            Vector3 origin = PaintFactoryOrigin();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(PaintIceLakeModelPath, "PaintIceLake", origin);
            new GameObject(PaintIceLakeStampPrefix + PaintIceLakeStamp());

            var layer = PaintIceLakeLook(root.transform);
            int air = PaintIceLakeAir(root.transform, origin);
            int moving = PaintIceLakeRig(root.transform);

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
            SaveWithNetworkIds(scene, PaintIceLakePath);
            Debug.Log($"[CarParty] {PaintIceLakeScene} built from {PaintIceLakeModelPath} at {origin}: {renderers} renderers, {colliders} colliders, " +
                      $"{air} smokes and fires, {moving} gondolas, paint layer {layerName}.");
        }

        // the palette's variants (lit windows and lamps, the lake's sheen, wet ice) and the see-through paint layer; the land and the far forest throw no shadow
        static Renderer PaintIceLakeLook(Transform root)
        {
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            Material Mat(string name, float smoothness, float emission, Color? tint = null)
            {
                string path = $"{Root}/Art/Arenas/Palette_PaintIceLake_{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(m, path);
                }
                m.SetTexture("_BaseMap", palette);
                m.SetColor("_BaseColor", tint ?? Color.white);
                m.SetFloat("_Smoothness", smoothness);
                if (emission > 0f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetTexture("_EmissionMap", palette);
                    m.SetColor("_EmissionColor", Color.white * emission);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                EditorUtility.SetDirty(m);
                return m;
            }
            var glow = Mat("Glow", 0.2f, 1.5f);
            var ice = Mat("Ice", 0.42f, 0f, new Color(0.83f, 0.9f, 0.98f));     // a shade under the snow and bluer: the floor reads as ice from car height, and white paint shows on it
            var gloss = Mat("Gloss", 0.82f, 0f);
            var layerMaterial = PaintIceLakeLayerMaterial();

            Renderer layer = null;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.StartsWith("PAINT_Layer"))
                {
                    layer = r;
                    r.sharedMaterial = layerMaterial;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
                }
                else if (n.Contains("_glow_"))
                {
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (n.Contains("_gloss_")) r.sharedMaterial = gloss;
                else if (n.Contains("_ice_"))
                {
                    r.sharedMaterial = ice;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }

                if (n.Contains("_terrain") || n.EndsWith("_pines_far")) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return layer;
        }

        /// <summary>
        /// The paint layer's material: URP Lit, see-through (alpha blend, no depth write, no shadow), drawn before the other see-through things.
        /// Its own map is a clear texel, so the layer shows nothing until PaintMode gives its copy the round's paint texture (alpha 0 where bare).
        /// </summary>
        static Material PaintIceLakeLayerMaterial()
        {
            const string clearPath = Root + "/Art/Arenas/PaintIceLake_Clear.png";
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

            const string path = Root + "/Art/Arenas/PaintIceLake_PaintLayer.mat";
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

        // cold clear daylight, a few flakes drifting down, smoke from the chimneys (MK_SMOKE_), the fire at the middle (MK_FIRE)
        static int PaintIceLakeAir(Transform root, Vector3 origin)
        {
            var air = new GameObject("Air").transform;
            air.SetParent(root, false);
            var soft = SoftParticleTexture();

            var flake = CreateFxMaterial("PaintIceLakeSnow", additive: false, soft);
            flake.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.9f));
            EditorUtility.SetDirty(flake);
            var snow = PaintIceLakeParticles(air, "Snowfall", origin + Vector3.up * 30f, flake, 700);
            var main = snow.main;
            main.startLifetime = 15f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.19f);
            var emission = snow.emission;
            emission.rateOverTime = 42f;
            var shape = snow.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(170f, 1f, 170f);
            var fall = snow.velocityOverLifetime;
            fall.enabled = true;
            fall.space = ParticleSystemSimulationSpace.World;
            fall.x = new ParticleSystem.MinMaxCurve(-0.9f, -0.3f);
            fall.y = new ParticleSystem.MinMaxCurve(-2.3f, -1.6f);
            fall.z = new ParticleSystem.MinMaxCurve(-0.7f, -0.2f);
            var flutter = snow.noise;
            flutter.enabled = true;
            flutter.strength = 0.5f;
            flutter.frequency = 0.2f;
            flutter.scrollSpeed = 0.1f;
            snow.Play(true);

            var puff = CreateFxMaterial("PaintIceLakeSmoke", additive: false, soft);
            puff.SetColor("_BaseColor", new Color(0.93f, 0.94f, 0.97f, 0.42f));
            EditorUtility.SetDirty(puff);
            var smokes = FindAllPrefixed(root, "MK_SMOKE_");
            foreach (var mark in smokes)
            {
                bool big = mark.name.Contains("cabin");
                var smoke = PaintIceLakeParticles(air, "Smoke " + mark.name, mark.position, puff, 40);
                smoke.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                main = smoke.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                main.startSize = big ? new ParticleSystem.MinMaxCurve(0.8f, 1.3f) : new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                emission = smoke.emission;
                emission.rateOverTime = big ? 2.6f : 2f;
                shape = smoke.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 5f;
                shape.radius = big ? 0.22f : 0.08f;
                var drift = smoke.velocityOverLifetime;
                drift.enabled = true;
                drift.space = ParticleSystemSimulationSpace.World;
                drift.x = new ParticleSystem.MinMaxCurve(-0.75f, -0.35f);
                drift.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                drift.z = new ParticleSystem.MinMaxCurve(-0.5f, -0.2f);
                var grow = smoke.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.4f));
                PaintIceLakeFade(smoke, 0.12f, 0.55f);
                smoke.Play(true);
            }

            int fires = 0;
            var blaze = CreateFxMaterial("PaintIceLakeFlame", additive: true, soft);
            blaze.SetColor("_BaseColor", new Color(1f, 0.56f, 0.16f, 0.7f));
            EditorUtility.SetDirty(blaze);
            foreach (var mark in FindAllPrefixed(root, "MK_FIRE"))
            {
                var flame = PaintIceLakeParticles(air, "Flames", mark.position - Vector3.up * 0.4f, blaze, 40);
                flame.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                main = flame.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
                emission = flame.emission;
                emission.rateOverTime = 24f;
                shape = flame.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 9f;
                shape.radius = 0.5f;
                var shrink = flame.sizeOverLifetime;
                shrink.enabled = true;
                shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));
                PaintIceLakeFade(flame, 0.15f, 0.5f);
                flame.Play(true);

                var light = new GameObject("Firelight").AddComponent<Light>();
                light.transform.SetParent(air, false);
                light.transform.position = mark.position + Vector3.up * 0.8f;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.6f, 0.26f);
                light.range = 15f;
                light.intensity = 26f;
                light.shadows = LightShadows.None;
                fires++;
            }

            root.gameObject.AddComponent<DriftAtmosphere>().Within(700f).ClearToSky().Sky(SkyStyle.Day).Configure(PaintIceLakeSun, new Color(1f, 0.95f, 0.86f), 1.15f,
                new Color(0.8f, 0.88f, 0.96f), 0.0011f, new Color(0.24f, 0.47f, 0.84f),
                new Color(0.56f, 0.7f, 0.95f), new Color(0.78f, 0.84f, 0.93f), new Color(0.5f, 0.56f, 0.68f), 1f);
            return smokes.Length + fires;
        }

        static ParticleSystem PaintIceLakeParticles(Transform parent, string name, Vector3 at, Material material, int most)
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

        static void PaintIceLakeFade(ParticleSystem ps, float full, float hold)
        {
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, full), new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
        }

        // the gondolas ride round the ski lift (MK_LIFT_ corners): each on a carrier that takes the loop's heading, the gondola under it as modelled
        static int PaintIceLakeRig(Transform root)
        {
            var gondolas = FindAllPrefixed(root, "DECO_PaintIceLake_gondola_");
            var corners = FindAllPrefixed(root, "MK_LIFT_");
            if (gondolas.Length == 0 || corners.Length < 3) return 0;
            var line = new GameObject("Ski lift").transform;
            line.SetParent(root, false);
            foreach (var gondola in gondolas)
            {
                var carrier = new GameObject("Gondola").transform;
                carrier.SetParent(line, false);
                var heading = Vector3.ProjectOnPlane(gondola.forward, Vector3.up);
                carrier.SetPositionAndRotation(gondola.position, heading.sqrMagnitude > 0.01f ? Quaternion.LookRotation(heading.normalized) : Quaternion.identity);
                gondola.SetParent(carrier, true);
                foreach (var child in gondola.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
            }
            line.gameObject.AddComponent<DriftCableway>().Configure(corners.Select(c => line.InverseTransformPoint(c.position)).ToArray(), 3.2f);
            return gondolas.Length;
        }

        /// <summary>
        /// Checks the built scene against PaintMode's contract: the layer's UVs land on the floor's world corners (a mirrored export would not),
        /// the ice's top is at the centre's height, the shore's wall closes the lake all round, the mask's solid cells are the land and what stands on the ice,
        /// every open cell can be driven to from the starts' ring,
        /// and the gondolas hang on the lift's loop facing along it.
        /// </summary>
        public static bool CheckPaintIceLake()
        {
            bool ok = true;
            void Fail(string what)
            {
                ok = false;
                Debug.LogError("[PaintIceLake] FAIL " + what);
            }

            Vector3 origin = PaintFactoryOrigin();
            var scene = EditorSceneManager.OpenScene(PaintIceLakePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var layer = roots.SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true)).FirstOrDefault(f => f.name.StartsWith("PAINT_Layer"));
            if (!layer || !layer.sharedMesh) Fail("no PAINT_Layer mesh in the scene");
            else
            {
                var mesh = layer.sharedMesh;
                var vertices = mesh.vertices;
                var uvs = mesh.uv;
                float worst = 0f, lowest = float.MaxValue, highest = float.MinValue;
                Vector3 zero = default, one = default;
                float zeroBest = float.MaxValue, oneBest = float.MaxValue;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 world = layer.transform.TransformPoint(vertices[i]);
                    var expected = new Vector2((world.x - (origin.x - PaintIceLakeHalf)) / (2f * PaintIceLakeHalf), (world.z - (origin.z - PaintIceLakeHalf)) / (2f * PaintIceLakeHalf));
                    worst = Mathf.Max(worst, (expected - uvs[i]).magnitude);
                    lowest = Mathf.Min(lowest, world.y);
                    highest = Mathf.Max(highest, world.y);
                    if (uvs[i].sqrMagnitude < zeroBest) { zeroBest = uvs[i].sqrMagnitude; zero = world; }
                    if ((uvs[i] - Vector2.one).sqrMagnitude < oneBest) { oneBest = (uvs[i] - Vector2.one).sqrMagnitude; one = world; }
                }
                var normal = layer.transform.TransformDirection(mesh.normals.Length > 0 ? mesh.normals[0] : Vector3.up);
                var renderer = layer.GetComponent<Renderer>();
                var material = renderer ? renderer.sharedMaterial : null;
                Debug.Log($"[PaintIceLake] UV check: uv (0,0) at world {zero:F2} (want {origin + new Vector3(-PaintIceLakeHalf, 0.02f, -PaintIceLakeHalf):F2}), " +
                          $"uv (1,1) at world {one:F2} (want {origin + new Vector3(PaintIceLakeHalf, 0.02f, PaintIceLakeHalf):F2}), worst uv error {worst:F5} over {vertices.Length} vertices, " +
                          $"height {lowest - origin.y:F3}..{highest - origin.y:F3} above the floor, normal {normal:F2}, " +
                          $"material {(material ? material.name : "NONE")} queue {(material ? material.renderQueue : 0)} shadows {(renderer ? renderer.shadowCastingMode.ToString() : "-")} collider {(layer.GetComponent<Collider>() ? "YES" : "none")}");
                if (worst > 0.001f) Fail($"layer UVs are off the floor's corners by {worst:F4}");
                if (Mathf.Abs(lowest - origin.y - 0.02f) > 0.005f || Mathf.Abs(highest - origin.y - 0.02f) > 0.005f) Fail("the layer is not 2 cm over the ice");
                if (normal.y < 0.99f) Fail("the layer faces " + normal);
                if (layer.GetComponent<Collider>()) Fail("the layer has a collider");
                if (!material || material.GetFloat("_Surface") < 0.5f || material.GetFloat("_ZWrite") > 0.5f || material.GetShaderPassEnabled("ShadowCaster")) Fail("the layer's material is not see-through");
                if (renderer && renderer.shadowCastingMode != ShadowCastingMode.Off) Fail("the layer casts shadows");
            }

            var links = roots.SelectMany(r => r.GetComponentsInChildren<MapLinks>(true)).FirstOrDefault();
            var link = links ? links.Links.FirstOrDefault(l => l.field == "factoryLayer") : null;
            if (link == null || link.values.Length != 1 || !(link.values[0] is Renderer) || (layer && link.values[0] != layer.GetComponent<Renderer>())) Fail("no map link gives PaintMode the layer");

            // the ice and the shore, by rays (the scene's colliders, as the cars meet them)
            Physics.SyncTransforms();
            float Top(Vector3 at)
            {
                float top = float.NegativeInfinity;
                foreach (var hit in Physics.RaycastAll(at + Vector3.up * 28f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore)) top = Mathf.Max(top, hit.point.y - origin.y);
                return top;
            }

            string[] rows = File.Exists(PaintIceLakeMaskPath) ? File.ReadAllText(PaintIceLakeMaskPath).Replace("\r", "").Split('\n') : new string[0];
            int side = PaintMode.ModelledCells;
            if (rows.Length != side || rows.Any(r => r.Length != side)) Fail($"the mask is {rows.Length} lines of {string.Join("/", rows.Select(r => r.Length).Distinct())}, not {side} x {side}");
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
                    var local = new Vector3((x + 0.5f) * PaintIceLakeCell - PaintIceLakeHalf, 0f, (z + 0.5f) * PaintIceLakeCell - PaintIceLakeHalf);
                    // the mask's own rule (PaintIceLake.py): solid when half of the cell's 6 x 6 samples are under something; a little slack for the edge cases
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
                Debug.Log($"[PaintIceLake] Mask check: {rows.Length} x {rows[0].Length} cells, solid {solid}, no-bomb {noBomb}, open {side * side - solid - noBomb}; " +
                          $"against the scene's colliders: solid but flat {solidFlat}, open but raised {openRaised}, floor not at the centre's height {noFloor} [{string.Join(" ", odd)}]");
                if (unknown > 0) Fail($"{unknown} unknown mask characters");
                if (solidFlat > 0 || noFloor > 0) Fail("the mask and the scene disagree (mirrored?)");
                if (openRaised > 0) Fail("something stands on cells the mask leaves open");
            }

            // a car cannot leave: from every open cell, rays all round meet the shore's wall (or something standing on the ice) inside the paint square, up to a jump's height
            bool masked = rows.Length == side && rows.All(r => r.Length == side);
            int gaps = 0, casts = 0;
            float nearest = float.MaxValue, farthest = 0f;
            if (masked)
            {
                for (int z = 0; z < side; z++)
                for (int x = 0; x < side; x++)
                {
                    if (rows[z][x] == '#') continue;
                    var from = origin + new Vector3((x + 0.5f) * PaintIceLakeCell - PaintIceLakeHalf, 0f, (z + 0.5f) * PaintIceLakeCell - PaintIceLakeHalf);
                    if (Top(from) > 0.5f) continue;     // under something small that stands in an open cell
                    for (int k = 0; k < 16; k++)
                    foreach (float height in new[] { 0.5f, 3f, 9f })
                    {
                        var direction = Quaternion.Euler(0f, k * 22.5f + 7f, 0f) * Vector3.forward;
                        casts++;
                        if (!Physics.Raycast(from + Vector3.up * height, direction, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore)) { gaps++; continue; }
                        var at = hit.point - origin;
                        if (Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.z)) > PaintIceLakeHalf + 0.05f) gaps++;
                        if (height > 8f)
                        {
                            float reach = new Vector2(at.x, at.z).magnitude;
                            nearest = Mathf.Min(nearest, reach);
                            farthest = Mathf.Max(farthest, reach);
                        }
                    }
                }
            }
            Debug.Log($"[PaintIceLake] Shore check: {casts} rays out from the open cells, the shore's wall {nearest:F1}..{farthest:F1} m from the centre (paint square {PaintIceLakeHalf:F0}), gaps {gaps}");
            if (gaps > 0 || casts == 0) Fail("the shore leaves gaps");

            // every open cell can be driven to from the ring the cars start on (PaintStudioArena.SpawnPose: 0.62 of the half side), and the ring is clear all round
            if (masked)
            {
                float ring = PaintIceLakeHalf * 0.62f;
                int open = rows.Sum(r => r.Count(ch => ch != '#')), solidStarts = 0, tightStarts = 0, strandedStarts = 0;
                var seen = new HashSet<int>();
                var todo = new Stack<int>();
                var ringCells = new List<int>();
                for (int a = 0; a < 360; a += 5)
                {
                    var local = Quaternion.Euler(0f, a, 0f) * Vector3.forward * ring;
                    int x = Mathf.FloorToInt((local.x + PaintIceLakeHalf) / PaintIceLakeCell), z = Mathf.FloorToInt((local.z + PaintIceLakeHalf) / PaintIceLakeCell);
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
                strandedStarts = ringCells.Count(c => !seen.Contains(c));
                Debug.Log($"[PaintIceLake] Reach check: {open} paintable cells ({100f * open / (side * side):F1}% of the square), {open - seen.Count} cut off from the starts; " +
                          $"the starts' ring at {ring:F1} m: {solidStarts} bearings on solid cells, {strandedStarts} cut off, {tightStarts} with something within 4 m");
                if (open - seen.Count > 0) Fail("some paintable cells cannot be reached");
                if (solidStarts > 0 || strandedStarts > 0 || tightStarts > 0) Fail("a start is blocked");
            }

            // the lift: every gondola under its carrier on the loop, looking along the stretch it rides
            var lift = roots.SelectMany(r => r.GetComponentsInChildren<DriftCableway>(true)).FirstOrDefault();
            var corners = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name.StartsWith("MK_LIFT_")).OrderBy(t => t.name).Select(t => t.position).ToArray();
            if (!lift || corners.Length < 3 || lift.transform.childCount == 0) Fail("the ski lift has no loop or no gondolas");
            else
            {
                float off = 0f, turned = 0f;
                foreach (Transform carrier in lift.transform)
                {
                    // at a corner either stretch will do
                    float best = float.MaxValue, angle = 180f;
                    for (int i = 0; i < corners.Length; i++)
                    {
                        Vector3 a = corners[i], b = corners[(i + 1) % corners.Length];
                        float t = Mathf.Clamp01(Vector3.Dot(carrier.position - a, b - a) / (b - a).sqrMagnitude);
                        float d = Vector3.Distance(carrier.position, Vector3.Lerp(a, b, t));
                        best = Mathf.Min(best, d);
                        if (d < 0.5f) angle = Mathf.Min(angle, Vector3.Angle(carrier.forward, Vector3.ProjectOnPlane(b - a, Vector3.up)));
                    }
                    off = Mathf.Max(off, best);
                    turned = Mathf.Max(turned, angle);
                    var body = carrier.GetComponentInChildren<Renderer>();
                    if (!body || body.bounds.center.y > carrier.position.y - 1f) Fail("a gondola does not hang under the rope");
                }
                Debug.Log($"[PaintIceLake] Lift check: {lift.transform.childCount} gondolas, {corners.Length} corners, farthest off the loop {off:F2} m, most turned from its stretch {turned:F1} degrees");
                if (off > 0.5f) Fail("a gondola is off the lift's loop");
                if (turned > 20f) Fail("a gondola does not face along the rope (export axes?)");
            }

            bool inBuild = EditorBuildSettings.scenes.Any(b => b.path == PaintIceLakePath && b.enabled);
            var listed = File.Exists(PlaygroundScenePath) ? PaintModeMapScenesInFile(File.ReadAllText(PlaygroundScenePath)) : null;
            Debug.Log($"[PaintIceLake] Registered: in the build {inBuild}, PaintMode.mapScenes [{(listed == null ? "?" : string.Join(", ", listed))}], floor centre {origin}");
            if (!inBuild || listed == null || !listed.SequenceEqual(new[] { PaintFactoryScene, PaintIceLakeScene })) Fail("the scene is not registered as arena 5, after the factory");
            return ok;
        }
    }
}
