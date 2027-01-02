using System;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.TrackGen.Game.EditorTools
{
    /// <summary>
    /// The countryside race tracks' materials (Shaders/Race*.shader), made once under Materials/Race and set on each
    /// generator when RaceModeTracks builds it. The shared M_TrackGen_* materials stay for the other maps.
    /// </summary>
    public static class RaceLook
    {
        const string Folder = "Assets/_Game/TrackGen/Materials/Race";
        const string RocksFolder = "Assets/_Game/TrackGen/Biomes/Rocks";
        static readonly string[] Keys = { "Meadow", "Valley", "Summit" };

        /// <summary>The land, grass and trackside things a track wears: its own, or another's it shares.</summary>
        static string LookOf(string key) => key switch { "Plains" => "Meadow", "Forest" => "Valley", _ => key };

        public static bool Covers(string key) => Array.IndexOf(Keys, LookOf(key)) >= 0;

        /// <summary>The race look on one track's generator; false when it already had it (or the track is not a countryside one).</summary>
        public static bool Apply(TrackGenerator generator, string key)
        {
            if (!generator || !Covers(key)) return false;
            key = LookOf(key);
            bool meadow = key == "Meadow";
            string look = meadow ? "Meadow" : "Alpine";
            EnsureRocks();
            bool changed = false;
            changed |= Band(generator, BandType.Asphalt, Asphalt(look, meadow));
            changed |= Band(generator, BandType.EdgeLine, Line(look, meadow));
            changed |= Band(generator, BandType.Kerb, Kerb(look, meadow));
            changed |= Band(generator, BandType.Grass, Verge(key));
            changed |= Band(generator, BandType.Gravel, Gravel(key));
            changed |= Band(generator, BandType.Runoff, Runoff(look, meadow));
            changed |= Barrier(generator, BarrierType.Armco, Armco());
            changed |= Barrier(generator, BarrierType.Concrete, Concrete());
            var terrain = LandMaterial(key);
            if (terrain && generator.TerrainMaterial != terrain)
            {
                generator.TerrainMaterial = terrain;
                changed = true;
            }
            var grass = GrassKit.For($"Race_{key}", terrain, new Color(0.8f, 0.68f, 0.36f, 0f));
            if (!System.Linq.Enumerable.SequenceEqual(generator.GrassTufts, grass))
            {
                generator.GrassTufts = grass;
                changed = true;
            }
            Broadleaves(generator);
            changed |= Dress(generator, key);
            if (changed) EditorUtility.SetDirty(generator);
            return changed;
        }

        static bool Dress(TrackGenerator generator, string key)
        {
            var dressing = TracksideKit.For($"Race_{key}");
            if (!generator || !dressing || generator.Dressing == dressing) return false;
            generator.Dressing = dressing;
            EditorUtility.SetDirty(generator);
            return true;
        }

        /// <summary>Headless entry: the look set on the green tracks and the marina, each saved.</summary>
        public static void ApplyToRaceScenes()
        {
            foreach (var key in new[] { "Summit", "Plains", "Forest", "Marina" })
            {
                string path = $"Assets/_Game/Scenes/Maps/Map_Race_{key}.unity";
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                TrackGenerator generator = null;
                foreach (var root in scene.GetRootGameObjects())
                    if (!generator) generator = root.GetComponentInChildren<TrackGenerator>(true);
                bool changed = Apply(generator, key) || Dress(generator, key);
                if (changed) EditorSceneManager.SaveScene(scene);
                Debug.Log($"[RaceLook] {path}: {(generator ? changed ? "materials set" : "already set" : "no generator")}");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Broad-leaved trees and bushes among the pines, on the countryside biome the track (and its combat cousin) grows.</summary>
        static void Broadleaves(TrackGenerator generator)
        {
            var biome = generator.Definition ? generator.Definition.biome : null;
            if (!biome) return;
            const string tea = "Assets/_Game/Art/Drift/TeaGenerated/Vegetation/";
            bool low = biome.name.Contains("Meadow"), added = false;
            // groves in the open meadow; up in the pine hills only bushes and a few alders
            void Add(string name, Vector2 scale, float spacing, float density, float patchiness, float beyond, bool sightlines)
            {
                if (biome.scatter.Exists(r => r.name == name)) return;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{tea}{name}.prefab");
                if (!prefab) return;
                biome.scatter.Insert(0, new ScatterRule
                {
                    name = name, prefab = prefab, scale = scale, spacing = spacing, density = density, patchiness = patchiness, patchScale = 130f,
                    minBeyondBarrier = beyond, maxSlope = 26f, maxRock = 0.15f, keepOutOfSightlines = sightlines,
                });
                added = true;
            }
            if (low) Add("KitChestnut", new Vector2(0.75f, 1.1f), 14f, 0.45f, 0.52f, 8f, true);
            Add("KitAlderB", new Vector2(0.75f, 1.1f), 9f, low ? 0.5f : 0.3f, low ? 0.58f : 0.66f, 7f, true);
            if (low) Add("KitAlderA", new Vector2(0.75f, 1.1f), 9f, 0.45f, 0.58f, 7f, true);
            Add("KitHazel", new Vector2(0.6f, 1.1f), 6f, low ? 0.45f : 0.35f, 0.55f, 4f, false);
            if (added) EditorUtility.SetDirty(biome);
        }

        static bool Band(TrackGenerator generator, BandType band, Material material)
        {
            if (!material || generator.GetBandMaterial(band) == material) return false;
            generator.SetBandMaterial(band, material);
            return true;
        }

        static bool Barrier(TrackGenerator generator, BarrierType type, Material material)
        {
            if (!material || generator.GetBarrierMaterial(type) == material) return false;
            generator.SetBarrierMaterial(type, material);
            return true;
        }

        // colours are sRGB, as in the inspector

        static Material Asphalt(string look, bool meadow) => Make($"M_Race_{look}_Asphalt", "CarParty/Race Asphalt", m =>
        {
            Set(m, "_Color", meadow ? C(0.25f, 0.25f, 0.26f) : C(0.27f, 0.27f, 0.28f));
            Set(m, "_ColorAged", meadow ? C(0.38f, 0.37f, 0.355f) : C(0.42f, 0.42f, 0.42f));
            Set(m, "_Aged", meadow ? 0.45f : 0.7f);
            Set(m, "_Grain", meadow ? 0.55f : 0.7f);
            Set(m, "_Rubber", meadow ? 0.55f : 0.5f);
            Set(m, "_Streaks", meadow ? 0.5f : 0.55f);
            Set(m, "_Dust", meadow ? 0.35f : 0.5f);
            Set(m, "_DustColor", meadow ? C(0.58f, 0.52f, 0.42f) : C(0.56f, 0.55f, 0.52f));
            Set(m, "_Patches", meadow ? 0.25f : 0.55f);
            Set(m, "_PatchColor", C(0.18f, 0.18f, 0.19f));
            Set(m, "_Cracks", meadow ? 0.25f : 0.6f);
            Set(m, "_Smoothness", meadow ? 0.24f : 0.2f);
            Set(m, "_Paint", 0f);
        });

        static Material Line(string look, bool meadow) => Make($"M_Race_{look}_EdgeLine", "CarParty/Race Asphalt", m =>
        {
            m.CopyPropertiesFromMaterial(Asphalt(look, meadow));
            Set(m, "_Paint", 1f);
            Set(m, "_PaintColor", C(0.9f, 0.9f, 0.87f));
            Set(m, "_Chips", meadow ? 0.22f : 0.42f);
            Set(m, "_Patches", 0f);
        });

        static Material Runoff(string look, bool meadow) => Make($"M_Race_{look}_Runoff", "CarParty/Race Asphalt", m =>
        {
            m.CopyPropertiesFromMaterial(Asphalt(look, meadow));
            Set(m, "_Paint", 1f);
            Set(m, "_PaintColor", meadow ? C(0.27f, 0.47f, 0.3f) : C(0.33f, 0.39f, 0.5f));
            Set(m, "_Chips", meadow ? 0.12f : 0.25f);
            Set(m, "_Patches", 0f);
            Set(m, "_Rubber", 0.2f);
        });

        static Material Kerb(string look, bool meadow) => Make($"M_Race_{look}_Kerb", "CarParty/Race Kerb", m =>
        {
            Set(m, "_ColorA", meadow ? C(0.8f, 0.12f, 0.09f) : C(0.74f, 0.1f, 0.08f));
            Set(m, "_ColorB", C(0.92f, 0.92f, 0.9f));
            Set(m, "_Concrete", C(0.62f, 0.61f, 0.58f));
            Set(m, "_DirtColor", meadow ? C(0.45f, 0.36f, 0.25f) : C(0.44f, 0.4f, 0.35f));
            Set(m, "_Wear", meadow ? 0.28f : 0.5f);
            Set(m, "_Rubber", meadow ? 0.5f : 0.45f);
            Set(m, "_Dirt", meadow ? 0.35f : 0.45f);
        });

        static Material Gravel(string key) => Make($"M_Race_{key}_Gravel", "CarParty/Race Ground Strip", m =>
        {
            // the track's own turf creeps over the trap's edges
            var verge = Verge(key);
            if (verge) m.CopyPropertiesFromMaterial(verge);
            bool meadow = key == "Meadow";
            Set(m, "_Gravel", 1f);
            Set(m, "_GravelColor", meadow ? C(0.8f, 0.75f, 0.66f) : C(0.72f, 0.71f, 0.69f));
            Set(m, "_GravelDark", meadow ? C(0.56f, 0.52f, 0.45f) : C(0.48f, 0.48f, 0.48f));
        });

        static Material Verge(string key) => Make($"M_Race_{key}_Grass", "CarParty/Race Ground Strip", m =>
        {
            Land(m, key);
            Set(m, "_Gravel", 0f);
            Set(m, "_Worn", key == "Meadow" ? 0.3f : 0.45f);
        });

        static Material LandMaterial(string key) => Make($"M_Race_{key}_Terrain", "CarParty/Race Terrain", m =>
        {
            Land(m, key);
            m.enableInstancing = true;
        });

        /// <summary>One land per track, the same on its terrain and verges.</summary>
        static void Land(Material m, string key)
        {
            switch (key)
            {
                case "Meadow":
                    Set(m, "_GrassLush", C(0.33f, 0.56f, 0.16f));
                    Set(m, "_GrassDry", C(0.66f, 0.64f, 0.36f));
                    Set(m, "_GrassDark", C(0.2f, 0.4f, 0.1f));
                    Set(m, "_DryAmount", 0.35f);
                    Set(m, "_FlowerColor", C(1f, 0.86f, 0.25f));
                    Set(m, "_Flowers", 0.6f);
                    Set(m, "_DirtColor", C(0.47f, 0.36f, 0.24f));
                    Set(m, "_RockColor", C(0.64f, 0.61f, 0.56f));
                    Set(m, "_RockDark", C(0.37f, 0.35f, 0.32f));
                    Set(m, "_Strata", 0.4f);
                    Set(m, "_Lichen", 0.3f);
                    Set(m, "_Snow", 0f);
                    break;
                case "Valley":
                    Set(m, "_GrassLush", C(0.28f, 0.46f, 0.17f));
                    Set(m, "_GrassDry", C(0.58f, 0.56f, 0.36f));
                    Set(m, "_GrassDark", C(0.16f, 0.3f, 0.12f));
                    Set(m, "_DryAmount", 0.55f);
                    Set(m, "_FlowerColor", C(0.72f, 0.56f, 0.92f));
                    Set(m, "_Flowers", 0.15f);
                    Set(m, "_DirtColor", C(0.42f, 0.36f, 0.28f));
                    Set(m, "_RockColor", C(0.62f, 0.62f, 0.62f));
                    Set(m, "_RockDark", C(0.31f, 0.31f, 0.33f));
                    Set(m, "_Strata", 0.7f);
                    Set(m, "_Lichen", 0.5f);
                    Set(m, "_Snow", 0f);
                    break;
                default: // Summit
                    Set(m, "_GrassLush", C(0.3f, 0.44f, 0.2f));
                    Set(m, "_GrassDry", C(0.6f, 0.58f, 0.42f));
                    Set(m, "_GrassDark", C(0.18f, 0.3f, 0.14f));
                    Set(m, "_DryAmount", 0.7f);
                    Set(m, "_FlowerColor", C(0.72f, 0.56f, 0.92f));
                    Set(m, "_Flowers", 0.05f);
                    Set(m, "_DirtColor", C(0.4f, 0.35f, 0.29f));
                    Set(m, "_RockColor", C(0.64f, 0.64f, 0.65f));
                    Set(m, "_RockDark", C(0.3f, 0.3f, 0.32f));
                    Set(m, "_Strata", 0.8f);
                    Set(m, "_Lichen", 0.55f);
                    Set(m, "_Snow", 0.85f);
                    Set(m, "_SnowLine", 36f);
                    break;
            }
        }

        static Material Armco() => Make("M_Race_ArmcoSteel", "CarParty/Race Barrier", m =>
        {
            Set(m, "_Metal", 1f);
            Set(m, "_Color", C(0.72f, 0.74f, 0.76f));
            Set(m, "_Dark", C(0.5f, 0.5f, 0.5f));
            Set(m, "_Smoothness", 0.55f);
            Set(m, "_Streaks", 0.3f);
            Set(m, "_Rust", 0.35f);
        });

        static Material Concrete() => Make("M_Race_Concrete", "CarParty/Race Barrier", m =>
        {
            Set(m, "_Metal", 0f);
            Set(m, "_Color", C(0.68f, 0.67f, 0.64f));
            Set(m, "_Dark", C(0.46f, 0.46f, 0.44f));
            Set(m, "_Smoothness", 0.16f);
            Set(m, "_Streaks", 0.5f);
            Set(m, "_Moss", 0.3f);
        });

        /// <summary>The scattered rocks' materials on the Race Rock shader (their own textures kept), moss by kind.</summary>
        static void EnsureRocks()
        {
            var shader = Shader.Find("CarParty/Race Rock");
            if (!shader) return;
            foreach (var (name, moss) in new[] { ("RockBase", 0.3f), ("RockDark", 0.2f), ("RockMoss", 0.65f) })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{RocksFolder}/M_TrackGen_{name}.mat");
                if (!m || m.shader == shader) continue;
                m.shader = shader;
                Set(m, "_Moss", moss);
                Set(m, "_MossColor", C(0.3f, 0.4f, 0.15f));
                Set(m, "_Lichen", 0.35f);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
            }
        }

        /// <summary>The material at Materials/Race/name, made with its settings when missing (kept as it is after).</summary>
        static Material Make(string name, string shaderName, Action<Material> setUp)
        {
            string path = $"{Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            var shader = Shader.Find(shaderName);
            if (!shader)
            {
                Debug.LogWarning($"[RaceLook] shader {shaderName} not found; {name} not made.");
                return null;
            }
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/TrackGen/Materials", "Race");
            material = new Material(shader) { name = name };
            setUp(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Color C(float r, float g, float b) => new(r, g, b, 1f);
        static void Set(Material m, string property, Color value) { if (m.HasProperty(property)) m.SetColor(property, value); }
        static void Set(Material m, string property, float value) { if (m.HasProperty(property)) m.SetFloat(property, value); }
    }
}
