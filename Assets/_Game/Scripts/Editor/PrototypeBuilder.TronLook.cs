using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CarParty.Fx;
using CarParty.Modes;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The light trails arenas' own materials (floors, houses, signs, the planet), and the picture of its surroundings each floor mirrors. The maps
    /// are ArtSource/Maps/_build/PartyTron.py. After a change to one of them: Car Party > Maps > Party > Light trails look.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string TronFolder = Root + "/Art/Arenas/Party/Tron";
        const int TronMirrorSize = 256;
        static readonly string[] TronMaps = { "sky", "city", "caldera", "orbit" };

        [MenuItem("Car Party/Maps/Party/Light trails look")]
        public static void UpdateTronLook()
        {
            Directory.CreateDirectory(TronFolder);
            AssetDatabase.Refresh();
            TronMaterials();
            AssetDatabase.SaveAssets();
            UpdatePartyMaps();
            KeepingOpenScenes(() =>
            {
                for (int i = 0; i < TronMaps.Length; i++) BakeTronMirror(i);
            });
            AssetDatabase.SaveAssets();
        }

        /// <summary>-executeMethod: the same, and out.</summary>
        public static void UpdateTronLookBatch()
        {
            ShaderUtil.allowAsyncCompilation = false;
            UpdateTronLook();
            EditorApplication.Exit(0);
        }

        static Material TronMaterial(string name, string shader, Action<Material> set, string kind = null)
        {
            string path = $"{TronFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = Shader.Find(shader);
            if (kind != null)
            {
                foreach (string on in m.shaderKeywords) m.DisableKeyword(on);
                m.EnableKeyword("_KIND_" + kind.ToUpperInvariant());
                m.SetFloat("_Kind", Array.IndexOf(shader.EndsWith("Ground") ? new[] { "Street", "Glass", "Obsidian", "Deck" } : new[] { "Sign", "Shop", "Crowd", "Solar" }, kind));
            }
            set(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Color Light(string hex, float power)
        {
            var c = Hue(hex).linear * power;
            c.a = 1f;
            return c;
        }

        static void TronMaterials()
        {
            void Ground(string name, string map, string kind, string colour, string second, float smooth, Action<Material> more) =>
                TronMaterial(name, "CarParty/Tron Ground", m =>
                {
                    m.SetColor("_BaseColor", Hue(colour));
                    m.SetColor("_SecondColor", Hue(second));
                    m.SetFloat("_Smoothness", smooth);
                    var mirror = AssetDatabase.LoadAssetAtPath<Cubemap>($"{TronFolder}/Mirror_{map}.cubemap");
                    if (mirror) m.SetTexture("_Mirror", mirror);
                    more(m);
                }, kind);

            void Wet(Material m)
            {
                m.SetFloat("_Wet", 1f);
                m.SetFloat("_Rain", 1f);
                m.SetVector("_Box", new Vector4(104f, 120f, 104f, 0f));
                m.SetFloat("_MirrorStrength", 2f);
                m.SetFloat("_Facing", 0.2f);
                m.SetFloat("_CarLight", 0.5f);
            }
            Ground("Street", "city", "Street", "454850", "5a5c63", 0.66f, Wet);
            Ground("StreetPaint", "city", "Street", "a9aaa6", "8c8d8b", 0.66f, Wet);
            Ground("StreetPaver", "city", "Street", "62605f", "504f52", 0.6f, Wet);

            void Glass(Material m)
            {
                m.SetFloat("_Cell", 6f);
                m.SetFloat("_LineEvery", 6f);
                m.SetColor("_LineColor", Light("3fc8ff", 0.9f));
                m.SetVector("_Box", new Vector4(112f, 60f, 112f, 0f));
                m.SetFloat("_Facing", 0.05f);
                m.SetFloat("_MirrorStrength", 1f);
                m.SetFloat("_Deep", 150f);
            }
            Ground("Glass", "sky", "Glass", "1c232b", "5a636d", 0.94f, Glass);

            void Shards(Material m)
            {
                m.SetFloat("_Cell", 6.5f);
                m.SetColor("_LineColor", Light("ff5a14", 2.2f));
                m.SetVector("_Box", new Vector4(135f, 90f, 135f, 0f));
                m.SetFloat("_Facing", 0.07f);
                m.SetFloat("_MirrorStrength", 1.1f);
            }
            Ground("Obsidian", "caldera", "Obsidian", "2e2d35", "6b625e", 0.9f, Shards);

            void Plates(Material m)
            {
                m.SetFloat("_Cell", 7.5f);
                m.SetFloat("_LineEvery", 30f);
                m.SetColor("_LineColor", Light("7fb4ff", 1.5f));
                m.SetVector("_Box", new Vector4(900f, 900f, 900f, 0f));
                m.SetFloat("_Facing", 0.1f);
                m.SetFloat("_MirrorStrength", 1f);
            }
            Ground("Deck", "orbit", "Deck", "5c636c", "979ba0", 0.74f, Plates);
            Ground("DeckPaint", "orbit", "Deck", "c9a24a", "b08c3c", 0.62f, Plates);
            Ground("DeckWhite", "orbit", "Deck", "b9bcbe", "a3a7aa", 0.64f, Plates);

            void Tower(string name, string wall, string glass, Vector4 bay, float lit, float glow, string street, float power, float foot = 0f, float high = 11f) =>
                TronMaterial(name, "CarParty/Tron Tower", m =>
                {
                    m.SetColor("_BaseColor", Hue(wall));
                    m.SetColor("_Glass", Hue(glass));
                    m.SetVector("_Bay", bay);
                    m.SetFloat("_Lit", lit);
                    m.SetFloat("_Glow", glow);
                    m.SetColor("_Street", Light(street, power));
                    m.SetFloat("_StreetHigh", high);
                    m.SetFloat("_Foot", foot);
                });
            Tower("TowerConcrete", "6a6d78", "2a3644", new Vector4(3.2f, 3.5f, 0.6f, 0.55f), 0.42f, 0.9f, "d85ab0", 0.7f);
            Tower("TowerBrick", "7a5f58", "29303c", new Vector4(2.9f, 3.3f, 0.5f, 0.56f), 0.46f, 0.9f, "ff9a4a", 0.7f);
            Tower("TowerGlass", "39485a", "20364a", new Vector4(1.9f, 3.8f, 0.9f, 0.8f), 0.34f, 0.8f, "48b8e8", 0.6f);
            Tower("TowerFar", "4c5266", "232c40", new Vector4(4.2f, 4f, 0.62f, 0.55f), 0.4f, 0.8f, "b06ac8", 0.35f, 0f, 40f);
            Tower("TowerDeep", "4c566c", "223047", new Vector4(3.6f, 4f, 0.68f, 0.6f), 0.42f, 0.85f, "e8a060", 0.5f, -150f, 30f);
            Tower("Train", "b9c0c6", "202830", new Vector4(2.6f, 20f, 0.78f, 0.07f), 1f, 2.2f, "000000", 0f, 0f);

            void Sign(string name, string kind, float glow, float dots = 90f) => TronMaterial(name, "CarParty/Tron Sign", m =>
            {
                m.SetFloat("_Glow", glow);
                m.SetFloat("_Dots", dots);
                m.SetColor("_ColorA", Light("ff2f9a", 1f));
                m.SetColor("_ColorB", Light("23c8ff", 1f));
                m.SetColor("_ColorC", Light("ffae3c", 1f));
                m.SetColor("_ColorD", Light("8c5cff", 1f));
            }, kind);
            Sign("Sign", "Sign", 1.5f);
            Sign("Board", "Sign", 1.1f, 60f);
            Sign("Shop", "Shop", 1.25f);
            Sign("Crowd", "Crowd", 1.3f);
            Sign("Solar", "Solar", 1f);

            TronMaterial("Earth", "CarParty/Tron Earth", m =>
            {
                m.SetFloat("_Brightness", 1.1f);
                m.SetColor("_Dusk", new Color(1f, 0.5f, 0.26f));
            });
            TronMaterial("EarthAir", "CarParty/Tron Earth", m =>
            {
                m.EnableKeyword("_HALO_ON");
                m.SetFloat("_Halo", 1f);
                m.SetFloat("_Dst", (float)BlendMode.One);
                m.SetFloat("_Cull", (float)CullMode.Front);
                m.SetFloat("_HaloShare", 1f / 1.022f);
                m.SetFloat("_Brightness", 0.9f);
                m.renderQueue = 2700;
            });
            TronMaterial("LavaStream", "CarParty/Tron Lava Stream", m => m.SetFloat("_Glow", 1f));
            TronMaterial("Stars", "CarParty/Tron Orbit Stars", m =>
            {
                m.SetFloat("_Brightness", 2f);
                m.SetFloat("_Density", 50f);
                m.SetFloat("_Twinkle", 0.2f);
                m.SetVector("_BandAxis", new Vector4(0.5f, 0.75f, 0.45f, 6f));
                m.SetFloat("_Nebula", 0.3f);
            });
        }

        /// <summary>The arena as it stands, seen from its middle without its floor and what is on it: what the floor mirrors.</summary>
        static void BakeTronMirror(int arena)
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Playground.unity", OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            ArenaKit.EditorArt = roots.SelectMany(g => g.GetComponentsInChildren<PartyArt>(true)).FirstOrDefault();
            try
            {
                var mode = roots.SelectMany(g => g.GetComponentsInChildren<TronMode>(true)).First();
                mode.SetMapChoice(arena);
                mode.ShowMap();
                var map = Object.FindObjectsByType<PartyMap>().FirstOrDefault(m => m.name == "tron_" + TronMaps[arena]);
                if (!map) return;
                MapStill.Set(map.GetComponentInChildren<DriftAtmosphere>(), "Tron");
                foreach (var r in Object.FindObjectsByType<Renderer>())
                    if (r.name.StartsWith("FLOOR_") || r.name.Contains("_obst") || r.name == "EdgeLight" || r is ParticleSystemRenderer) r.enabled = false;

                var go = new GameObject("Mirror camera");
                go.transform.position = mode.Center + Vector3.up * 3f;
                var camera = go.AddComponent<Camera>();
                camera.nearClipPlane = 0.5f;
                camera.farClipPlane = 3000f;
                camera.clearFlags = CameraClearFlags.Skybox;
                camera.allowHDR = true;
                var target = new RenderTexture(TronMirrorSize, TronMirrorSize, 24, RenderTextureFormat.ARGBHalf) { dimension = TextureDimension.Cube };
                target.Create();
                // the first picture warms up the sky's light
                for (int i = 0; i < 2; i++) camera.RenderToCubemap(target, 63);
                var cube = new Cubemap(TronMirrorSize, TextureFormat.RGBAHalf, true) { name = "Mirror_" + TronMaps[arena] };
                float most = 0f;
                for (int face = 0; face < 6; face++)
                {
                    var read = AsyncGPUReadback.Request(target, 0, 0, TronMirrorSize, 0, TronMirrorSize, face, 1, TextureFormat.RGBAHalf);
                    read.WaitForCompletion();
                    var pixels = new NativeArray<ushort>(read.GetData<ushort>(), Allocator.Temp);
                    // a lamp looked straight into would burn a hole in the mirror
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        float v = Mathf.HalfToFloat(pixels[i]);
                        if (i % 4 < 3) most = Mathf.Max(most, v);
                        pixels[i] = Mathf.FloatToHalf(float.IsNaN(v) ? 0f : Mathf.Clamp(v, 0f, 12f));
                    }
                    cube.SetPixelData(pixels, 0, (CubemapFace)face);
                }
                cube.filterMode = FilterMode.Trilinear;
                cube.Apply(true);
                EditorUtility.CompressCubemapTexture(cube, TextureFormat.BC6H, TextureCompressionQuality.Normal);
                string path = $"{TronFolder}/Mirror_{TronMaps[arena]}.cubemap";
                var old = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
                if (old)
                {
                    EditorUtility.CopySerialized(cube, old);
                    EditorUtility.SetDirty(old);
                }
                else AssetDatabase.CreateAsset(cube, path);
                var made = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
                foreach (string id in AssetDatabase.FindAssets("t:Material", new[] { TronFolder }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id));
                    string wears = m.name.StartsWith("Street") ? "city" : m.name.StartsWith("Glass") ? "sky" : m.name.StartsWith("Obsidian") ? "caldera" : m.name.StartsWith("Deck") ? "orbit" : "";
                    if (wears != TronMaps[arena]) continue;
                    m.SetTexture("_Mirror", made);
                    EditorUtility.SetDirty(m);
                }
                target.Release();
                Debug.Log($"[CarParty] party floor mirror of {TronMaps[arena]} taken, brightest {most:0.0}");
            }
            finally
            {
                ArenaKit.EditorArt = null;
            }
        }

        /// <summary>Trails as they stand in a round, for a still: bends of three cars round the first starts.</summary>
        public static void LayTronTrails(GameMode mode)
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var type = typeof(TronMode);
            Color[] colours = { new(0.1f, 0.75f, 1f), new(1f, 0.45f, 0.1f), new(0.35f, 1f, 0.3f), new(1f, 0.25f, 0.7f) };
            var ribbons = (IDictionary)type.GetField("ribbons", Any).GetValue(mode);
            var cars = new Vector4[12];
            var tints = new Vector4[12];
            var middle = ((TronMode)mode).Center;
            for (int i = 0; i < colours.Length; i++)
            {
                var ribbon = type.GetMethod("NewRibbon", Any).Invoke(mode, null);
                object Get(string field) => ribbon.GetType().GetField(field).GetValue(ribbon);
                var start = mode.GetSpawnPose(0);
                var at = start.position + start.rotation * new Vector3(-9f + i * 6f, -0.6f, 14f + i * 9f);
                float yaw = start.rotation.eulerAngles.y + (i % 2 == 0 ? 50f : -60f);
                for (int k = 0; k < 40; k++)
                {
                    ((IList)Get("points")).Add(at);
                    ((IList)Get("breaks")).Add(k == 0);
                    ((IList)Get("laidAt")).Add(0f);
                    ((IList)Get("along")).Add(k * 2f);
                    yaw += (i % 2 == 0 ? 1f : -1f) * (k / 9 % 2 == 0 ? 5.5f : -3f);
                    at += Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 2f;
                }
                foreach (string look in new[] { "material", "floor" }) ((Material)Get(look)).SetColor("_Color", colours[i]);
                type.GetMethod("Rebuild", Any).Invoke(mode, new[] { ribbon, 0d });
                ribbons[i] = ribbon;
                cars[i] = new Vector4(at.x - middle.x, at.z - middle.z, 1f, 0f);
                tints[i] = colours[i].linear;
            }
            Shader.SetGlobalVectorArray("_TronCars", cars);
            Shader.SetGlobalVectorArray("_TronTints", tints);
            Shader.SetGlobalFloat("_TronCarCount", colours.Length);
        }
    }
}
