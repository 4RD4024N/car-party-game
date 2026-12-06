using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
    /// The paint war's <b>Boya Fabrikası</b> (Map_Paint_Factory, PaintMode's arena 4): a paint factory hall, PaintFactory.fbx (PaintFactory.py),
    /// built round PaintMode's floor centre so its 120 m floor is the mode's 40 x 40 cells.
    /// The scene holds the model, the see-through paint layer's material (PaintMode clones it and gives it the round's paint texture),
    /// its light (<see cref="DriftAtmosphere"/>, the sun down the sawtooth's glazing), lamps, light shafts with dust, the turning fans and stirrers,
    /// the crane's swaying load, the tins riding the canning line, and the <see cref="MapLinks"/> giving PaintMode the layer.
    /// The cells under something solid come from Resources/PaintMaps/PaintFactoryMask.txt, written by the same Blender script.
    /// Built again when the model changes (<see cref="BuildPaintFactoryIfOutOfDate"/>); <see cref="RegisterPaintFactory"/> names it PaintMode's map scene and puts it in the build.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int PaintFactoryVersion = 3;
        public const string PaintFactoryScene = "Map_Paint_Factory";
        const string PaintFactoryModelPath = Root + "/Art/Arenas/PaintFactory.fbx";
        const string PaintFactoryMaskPath = Root + "/Resources/PaintMaps/PaintFactoryMask.txt";
        const string PaintFactoryStampPrefix = "PaintFactory #";
        const float PaintFactoryCell = 3f;
        const float PaintFactoryHalf = PaintMode.FactoryCells * PaintFactoryCell * 0.5f;

        // the light comes in through the sawtooth's glazing, 55 degrees up, toward the tank farm (PaintFactory.py SUN_EL)
        static readonly Vector3 PaintFactorySun = new(55f, 180f, 0f);

        static string PaintFactoryPath => $"{MapsFolder}/{PaintFactoryScene}.unity";

        /// <summary>PaintMode's floor centre as the Playground has it: the hall stands round it</summary>
        static Vector3 PaintFactoryOrigin()
        {
            var fallback = new Vector3(-1400f, 300f, -1400f);
            if (!File.Exists(PlaygroundScenePath)) return fallback;
            var match = Regex.Match(File.ReadAllText(PlaygroundScenePath).Replace("\r\n", "\n"),
                @"m_EditorClassIdentifier: CarParty\.Runtime::CarParty\.Modes\.PaintMode\n(?:  (?!floorCenter:).*\n)*?  floorCenter: \{x: ([-\d.eE+]+), y: ([-\d.eE+]+), z: ([-\d.eE+]+)\}");
            if (!match.Success) return fallback;
            float Value(int group) => float.Parse(match.Groups[group].Value, System.Globalization.CultureInfo.InvariantCulture);
            return new Vector3(Value(1), Value(2), Value(3));
        }

        static string PaintFactoryStamp()
        {
            var bytes = File.Exists(PaintFactoryModelPath) ? File.ReadAllBytes(PaintFactoryModelPath) : new byte[0];
            return Hash128.Compute(System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes))
                                   + "|" + PaintFactoryOrigin().ToString("F2") + "|v" + PaintFactoryVersion).ToString().Substring(0, 10);
        }

        /// <summary>Model present, scene missing or built from another model / floor centre / version</summary>
        public static bool PaintFactoryOutOfDate()
        {
            if (!File.Exists(PaintFactoryModelPath)) return false;
            return !File.Exists(PaintFactoryPath) || !File.ReadAllText(PaintFactoryPath).Contains("m_Name: " + PaintFactoryStampPrefix + PaintFactoryStamp());
        }

        public static void BuildPaintFactoryIfOutOfDate()
        {
            if (!PaintFactoryOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildPaintFactoryScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>The upkeep's step: the scene when stale, then PaintMode's map list and the build (no-ops when they hold)</summary>
        public static void UpdatePaintFactory()
        {
            BuildPaintFactoryIfOutOfDate();
            RegisterPaintFactory();
        }

        [MenuItem("Car Party/Maps/Paint/Rebuild Boya Fabrikası")]
        public static void BuildPaintFactory()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildPaintFactoryScene();
                RegisterPaintFactory();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (!Application.isBatchMode && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>From the command line: builds, registers and checks the scene (<c>-executeMethod CarParty.EditorTools.PrototypeBuilder.BuildAndCheckPaintFactory</c>)</summary>
        public static void BuildAndCheckPaintFactory()
        {
            BuildPaintFactoryScene();
            RegisterPaintFactory();
            bool ok = CheckPaintFactory();
            Debug.Log($"[CarParty] Paint factory check: {(ok ? "PASS" : "FAIL")}");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        static void BuildPaintFactoryScene()
        {
            Vector3 origin = PaintFactoryOrigin();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(PaintFactoryModelPath, "PaintFactory", origin);
            new GameObject(PaintFactoryStampPrefix + PaintFactoryStamp());

            var layer = PaintFactoryLook(root.transform);
            int lamps = PaintFactoryLights(root.transform);
            int moving = PaintFactoryRig(root.transform);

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
            SaveWithNetworkIds(scene, PaintFactoryPath);
            Debug.Log($"[CarParty] {PaintFactoryScene} built from {PaintFactoryModelPath} at {origin}: {renderers} renderers, {colliders} colliders, " +
                      $"{lamps} lamps, {moving} moving parts, paint layer {layerName}.");
        }

        // the palette's own shaders (lit panes and lamps, wet paint), the light shafts, and the see-through paint layer; the hall's shell throws no shadow so the sun gets in
        static Renderer PaintFactoryLook(Transform root)
        {
            var glow = MapGlowMaterial("Palette_PaintFactory_Glow", 2.1f);
            var panes = MapGlowMaterial("Palette_PaintFactory_Panes", 1.05f);
            panes.SetFloat("_Rich", 0.15f);
            panes.SetFloat("_FarBoost", 0.3f);
            var gloss = MapPaintMaterial("Palette_PaintFactory_Gloss");
            var rays = CreateFxMaterial("PaintFactoryRays", additive: true, null);
            rays.SetColor("_BaseColor", new Color(1f, 0.9f, 0.66f, 0.15f));
            EditorUtility.SetDirty(rays);
            var layerMaterial = PaintFactoryLayerMaterial();
            var floor = PaintFactoryFloorMaterial();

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
                else if (n.EndsWith("_rays"))
                {
                    r.sharedMaterial = rays;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
                }
                else if (n.Contains("_glow_"))
                {
                    r.sharedMaterial = n.Contains("_glow_windows") || n.Contains("_glow_skylight") ? panes : glow;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (n.Contains("_gloss_")) r.sharedMaterial = gloss;
                else if (n.EndsWith("_floor") && floor) r.sharedMaterial = floor;

                if (n.Contains("_shell_")) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return layer;
        }

        /// <summary>
        /// The play floor's material: the floor's picture (PaintFactory_Floor.png, written by PaintFactory.py: concrete slabs, old dried splatters, worn lines,
        /// all soft-edged) on the sheet's UVs, with the surface library's concrete over it as a detail, as the palette's concrete cells have it.
        /// </summary>
        static Material PaintFactoryFloorMaterial()
        {
            const string picture = Root + "/Art/Arenas/PaintFactory_Floor.png";
            if (!File.Exists(picture))
            {
                Debug.LogError($"[CarParty] {picture} is missing (run ArtSource/Maps/_build/PaintFactory.py): the floor keeps the palette");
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
            var m = MapShaderMaterial(MapFloorMaterialName, "CarParty/Surface Triplanar");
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

        /// <summary>
        /// The paint layer's material: URP Lit, see-through (alpha blend, no depth write, no shadow), drawn before the other see-through things.
        /// Its own map is a clear texel, so the layer shows nothing until PaintMode gives its copy the round's paint texture (alpha 0 where bare).
        /// </summary>
        static Material PaintFactoryLayerMaterial()
        {
            const string clearPath = Root + "/Art/Arenas/PaintFactory_Clear.png";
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

            const string path = Root + "/Art/Arenas/PaintFactory_PaintLayer.mat";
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

        // warm lamps over the floor, dust in the light shafts, and the hall's own light and haze
        static int PaintFactoryLights(Transform root)
        {
            var lights = new GameObject("Lights").transform;
            lights.SetParent(root, false);
            var lamps = FindAllPrefixed(root, "MK_LAMP_");
            foreach (var mark in lamps)
            {
                var light = new GameObject("Lamp " + mark.name).AddComponent<Light>();
                light.transform.SetParent(lights, true);
                light.transform.position = mark.position;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.8f, 0.54f);
                light.range = 60f;
                light.intensity = 110f;
                light.shadows = LightShadows.None;
            }

            var dust = CreateFxMaterial("PaintFactoryDust", additive: true, SoftParticleTexture());
            dust.SetColor("_BaseColor", new Color(1f, 0.92f, 0.74f, 0.4f));
            EditorUtility.SetDirty(dust);
            foreach (var mark in FindAllPrefixed(root, "MK_DUST_")) PaintFactoryDust(mark, dust);

            root.gameObject.AddComponent<DriftAtmosphere>().Within(320f).ClearToSky().Configure(PaintFactorySun, new Color(1f, 0.93f, 0.8f), 1.2f,
                new Color(0.87f, 0.76f, 0.62f), 0.0017f, new Color(0.87f, 0.78f, 0.66f),
                new Color(0.8f, 0.77f, 0.72f), new Color(0.86f, 0.75f, 0.62f), new Color(0.46f, 0.4f, 0.36f), 1f);
            return lamps.Length;
        }

        // motes drifting in a light shaft
        static void PaintFactoryDust(Transform at, Material material)
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(at, false);
            go.transform.rotation = Quaternion.identity;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.22f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.2f);
            main.startColor = Color.white;
            main.maxParticles = 45;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 3.5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(7f, 13f, 9f);
            shape.randomDirectionAmount = 1f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play(true);
        }

        // fans and stirrers turn (_spinX/Y/Z_: the model's axis), the crane's load sways (_sway_), the tins ride round the canning line (MK_BELT_ corners)
        static int PaintFactoryRig(Transform root)
        {
            void Loose(Transform t)
            {
                foreach (var child in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
            }

            int moving = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true).ToList())
            {
                string n = t.name;
                int at = n.IndexOf("_spin", System.StringComparison.Ordinal);
                if (at >= 0 && at + 6 < n.Length && n[at + 6] == '_')
                {
                    // model x is world x, model y is world z, model z is up
                    Vector3 world = n[at + 5] == 'X' ? Vector3.right : n[at + 5] == 'Y' ? Vector3.forward : Vector3.up;
                    bool fan = n.Contains("_fan_");
                    t.gameObject.AddComponent<DriftSpin>().Configure(t.InverseTransformDirection(world).normalized, fan ? 95f + 20f * (moving % 3) : 34f, moving * 1.7f);
                    Loose(t);
                    moving++;
                }
                else if (n.Contains("_sway_"))
                {
                    t.gameObject.AddComponent<PortSway>().Configure(0f, 1.5f, 1.1f, 7f, 0f);
                    Loose(t);
                    moving++;
                }
            }

            var tins = FindAllPrefixed(root, "DECO_PaintFactory_can_");
            var corners = FindAllPrefixed(root, "MK_BELT_");
            if (tins.Length > 0 && corners.Length >= 3)
            {
                var line = new GameObject("Canning line").transform;
                line.SetParent(root, false);
                foreach (var tin in tins)
                {
                    // a carrier rides the loop; the tin keeps its own turn and scale under it
                    var carrier = new GameObject("Tin").transform;
                    carrier.SetParent(line, false);
                    carrier.position = tin.position;
                    tin.SetParent(carrier, true);
                    Loose(tin);
                }
                line.gameObject.AddComponent<DriftCableway>().Configure(corners.Select(c => line.InverseTransformPoint(c.position)).ToArray(), 2.2f);
                moving += tins.Length;
            }
            return moving;
        }

        static string[] PaintModeMapScenesInFile(string playgroundText)
        {
            var match = Regex.Match(playgroundText.Replace("\r\n", "\n"),
                @"m_EditorClassIdentifier: CarParty\.Runtime::CarParty\.Modes\.PaintMode\n(?:  (?!mapScenes:).*\n)*?  mapScenes:(?: \[\])?\n((?:  - .*\n)*)");
            if (!match.Success) return null;
            return match.Groups[1].Value.Split('\n').Where(l => l.StartsWith("  - ")).Select(l => l.Substring(4).Trim()).ToArray();
        }

        /// <summary>PaintMode's arenas, in arena order (0, 1, ...): each one's scene goes in mapScenes once its file exists. Add new ones at the end.</summary>
        static readonly string[] PaintModelledScenes = { PaintFactoryScene, "Map_Paint_IceLake", "Map_Paint_Tulip", "Map_Paint_Graffiti" };

        /// <summary>Names the modelled scenes that exist PaintMode's map scenes (its arenas) and puts them in the build; no-op when both hold, so the upkeep calls it each time</summary>
        public static void RegisterPaintFactory()
        {
            if (!File.Exists(PlaygroundScenePath)) return;
            var wanted = PaintModelledScenes.Where(n => File.Exists($"{MapsFolder}/{n}.unity")).ToArray();
            if (wanted.Length == 0) return;
            var builds = EditorBuildSettings.scenes.ToList();
            bool buildsChanged = false;
            foreach (var name in wanted)
            {
                string path = $"{MapsFolder}/{name}.unity";
                if (builds.Any(b => b.path == path && b.enabled)) continue;
                var entry = builds.FirstOrDefault(b => b.path == path);
                if (entry == null) builds.Add(new EditorBuildSettingsScene(path, true));
                else entry.enabled = true;
                buildsChanged = true;
                Debug.Log($"[CarParty] {name} added to the build's scenes.");
            }
            if (buildsChanged) EditorBuildSettings.scenes = builds.ToArray();

            var listed = PaintModeMapScenesInFile(File.ReadAllText(PlaygroundScenePath));
            if (listed != null && listed.SequenceEqual(wanted)) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
                var modes = playground.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PaintMode>(true)).ToList();
                bool held = modes.Count > 0 && modes.All(mode =>
                {
                    var list = new SerializedObject(mode).FindProperty("mapScenes");
                    return list.arraySize == wanted.Length && Enumerable.Range(0, wanted.Length).All(i => list.GetArrayElementAtIndex(i).stringValue == wanted[i]);
                });
                if (modes.Count == 0 || held) return;
                SetMapScenes(playground, typeof(PaintMode), wanted);
                EditorSceneManager.MarkSceneDirty(playground);
                EditorSceneManager.SaveScene(playground);
                Debug.Log($"[CarParty] The paint war's modelled arenas: PaintMode.mapScenes = [{string.Join(", ", wanted)}].");
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (!Application.isBatchMode && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>
        /// Checks the built scene against PaintMode's contract: the layer's UVs land on the floor's world corners (a mirrored export would not),
        /// the floor's top is at the centre's height, walls stand on the square's edge, and the mask's solid cells are the ones something stands on.
        /// </summary>
        public static bool CheckPaintFactory()
        {
            bool ok = true;
            void Fail(string what)
            {
                ok = false;
                Debug.LogError("[PaintFactory] FAIL " + what);
            }

            Vector3 origin = PaintFactoryOrigin();
            var scene = EditorSceneManager.OpenScene(PaintFactoryPath, OpenSceneMode.Single);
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
                    var expected = new Vector2((world.x - (origin.x - PaintFactoryHalf)) / (2f * PaintFactoryHalf), (world.z - (origin.z - PaintFactoryHalf)) / (2f * PaintFactoryHalf));
                    worst = Mathf.Max(worst, (expected - uvs[i]).magnitude);
                    lowest = Mathf.Min(lowest, world.y);
                    highest = Mathf.Max(highest, world.y);
                    if (uvs[i].sqrMagnitude < zeroBest) { zeroBest = uvs[i].sqrMagnitude; zero = world; }
                    if ((uvs[i] - Vector2.one).sqrMagnitude < oneBest) { oneBest = (uvs[i] - Vector2.one).sqrMagnitude; one = world; }
                }
                var normal = layer.transform.TransformDirection(mesh.normals.Length > 0 ? mesh.normals[0] : Vector3.up);
                var renderer = layer.GetComponent<Renderer>();
                var material = renderer ? renderer.sharedMaterial : null;
                Debug.Log($"[PaintFactory] UV check: uv (0,0) at world {zero:F2} (want {origin + new Vector3(-PaintFactoryHalf, 0.02f, -PaintFactoryHalf):F2}), " +
                          $"uv (1,1) at world {one:F2} (want {origin + new Vector3(PaintFactoryHalf, 0.02f, PaintFactoryHalf):F2}), worst uv error {worst:F5} over {vertices.Length} vertices, " +
                          $"height {lowest - origin.y:F3}..{highest - origin.y:F3} above the floor, normal {normal:F2}, " +
                          $"material {(material ? material.name : "NONE")} queue {(material ? material.renderQueue : 0)} shadows {(renderer ? renderer.shadowCastingMode.ToString() : "-")} collider {(layer.GetComponent<Collider>() ? "YES" : "none")}");
                if (worst > 0.001f) Fail($"layer UVs are off the floor's corners by {worst:F4}");
                if (Mathf.Abs(lowest - origin.y - 0.02f) > 0.005f || Mathf.Abs(highest - origin.y - 0.02f) > 0.005f) Fail("the layer is not 2 cm over the floor");
                if (normal.y < 0.99f) Fail("the layer faces " + normal);
                if (layer.GetComponent<Collider>()) Fail("the layer has a collider");
                if (!material || material.GetFloat("_Surface") < 0.5f || material.GetFloat("_ZWrite") > 0.5f || material.GetShaderPassEnabled("ShadowCaster")) Fail("the layer's material is not see-through");
                if (renderer && renderer.shadowCastingMode != ShadowCastingMode.Off) Fail("the layer casts shadows");
            }

            var links = roots.SelectMany(r => r.GetComponentsInChildren<MapLinks>(true)).FirstOrDefault();
            var link = links ? links.Links.FirstOrDefault(l => l.field == "factoryLayer") : null;
            if (link == null || link.values.Length != 1 || !(link.values[0] is Renderer) || (layer && link.values[0] != layer.GetComponent<Renderer>())) Fail("no map link gives PaintMode the layer");

            // the floor and the walls, by rays (the scene's colliders, as the cars meet them)
            Physics.SyncTransforms();
            float Top(Vector3 at)
            {
                float top = float.NegativeInfinity;
                foreach (var hit in Physics.RaycastAll(at + Vector3.up * 28f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore)) top = Mathf.Max(top, hit.point.y - origin.y);
                return top;
            }

            string[] rows = File.Exists(PaintFactoryMaskPath) ? File.ReadAllText(PaintFactoryMaskPath).Replace("\r", "").Split('\n') : new string[0];
            int side = PaintMode.FactoryCells;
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
                    var local = new Vector3((x + 0.5f) * PaintFactoryCell - PaintFactoryHalf, 0f, (z + 0.5f) * PaintFactoryCell - PaintFactoryHalf);
                    // the mask's own rule (PaintFactory.py): solid when half of the cell's 6 x 6 samples are under something; a little slack for the edge cases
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
                Debug.Log($"[PaintFactory] Mask check: {rows.Length} x {rows[0].Length} cells, solid {solid}, no-bomb {noBomb}, open {side * side - solid - noBomb}; " +
                          $"against the scene's colliders: solid but flat {solidFlat}, open but raised {openRaised}, floor not at the centre's height {noFloor} [{string.Join(" ", odd)}]");
                if (unknown > 0) Fail($"{unknown} unknown mask characters");
                if (solidFlat > 0 || noFloor > 0) Fail("the mask and the scene disagree (mirrored?)");
                if (openRaised > 0) Fail("something stands on cells the mask leaves open");
            }

            // a car cannot leave: every 3 m along each edge, a ray from inside meets a wall on the square's edge, up to a jump's height
            int gaps = 0;
            float nearest = float.MaxValue, farthest = 0f;
            foreach (var direction in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                var across = Vector3.Cross(Vector3.up, direction);
                for (float along = -PaintFactoryHalf + 1.5f; along < PaintFactoryHalf; along += 3f)
                foreach (float height in new[] { 0.5f, 3f, 9f })
                {
                    var from = origin + across * along + direction * (PaintFactoryHalf - 12f) + Vector3.up * height;
                    if (!Physics.Raycast(from, direction, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)) { gaps++; continue; }
                    float reach = PaintFactoryHalf - 12f + hit.distance;
                    nearest = Mathf.Min(nearest, reach);
                    farthest = Mathf.Max(farthest, reach);
                    if (reach > PaintFactoryHalf + 0.6f) gaps++;
                }
            }
            Debug.Log($"[PaintFactory] Wall check: rays out from the floor meet a wall {nearest:F1}..{farthest:F1} m from the centre (edge {PaintFactoryHalf:F0}), gaps {gaps}");
            if (gaps > 0) Fail("the walls leave gaps");

            bool inBuild = EditorBuildSettings.scenes.Any(b => b.path == PaintFactoryPath && b.enabled);
            var listed = File.Exists(PlaygroundScenePath) ? PaintModeMapScenesInFile(File.ReadAllText(PlaygroundScenePath)) : null;
            Debug.Log($"[PaintFactory] Registered: in the build {inBuild}, PaintMode.mapScenes [{(listed == null ? "?" : string.Join(", ", listed))}], floor centre {origin}");
            if (!inBuild || listed == null || !listed.Contains(PaintFactoryScene)) Fail("the scene is not registered");
            return ok;
        }
    }
}
