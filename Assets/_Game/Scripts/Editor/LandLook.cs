using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The generated maps' land on the texture sets of Art/Ground (ArtSource/RoadTextures/make_ground_textures.py) and, for bare
    /// earth, the dirt roads' own sets: which set each ground reads, by the map's character. A material's colours stay as they are.
    /// Safe to run again; run it after a new land material is made.
    /// </summary>
    public static class LandLook
    {
        const string Textures = "Assets/_Game/Art/Ground";
        const string Race = "Assets/_Game/TrackGen/Materials/Race/M_Race_", Drift = "Assets/_Game/TrackGen/Materials/Drift/M_Drift_";
        const string Combat = "Assets/_Game/CombatGen/Materials/Ground/M_";
        const string Front = "Assets/_Game/FrontGen/Materials/M_Front_";
        const string Marina = Race + "Marina_Terrain", Verge = "Assets/_Game/TrackGen/Biomes/GulfNight/Materials/GV_Verge";

        // file, tile (m), mean albedo (linear), mean smoothness, laid straight (slabs): ArtSource/RoadTextures/grounds.json, roads.json
        static readonly Dictionary<string, (string file, Vector4 set)> Sets = new()
        {
            ["Turf"] = (Textures + "/T_Ground_Turf", new Vector4(3f, 0.1686f, 0.1908f, 0f)),
            ["Dune"] = (Textures + "/T_Ground_Dune", new Vector4(4f, 0.2998f, 0.1006f, 0f)),
            ["Cliff"] = (Textures + "/T_Ground_Cliff", new Vector4(6f, 0.2565f, 0.2347f, 0f)),
            ["Beds"] = (Textures + "/T_Ground_Beds", new Vector4(6f, 0.2533f, 0.1519f, 1f)),
            ["Gravel"] = (Textures + "/T_Ground_Gravel", new Vector4(2f, 0.2789f, 0.2124f, 0f)),
            ["Paving"] = (Textures + "/T_Ground_Paving", new Vector4(4f, 0.2951f, 0.2402f, 1f)),
            ["Earth"] = ("Assets/_Game/Art/Roads/T_Road_Earth", new Vector4(3f, 0.2503f, 0.1378f, 0f)),
            ["Sand"] = ("Assets/_Game/Art/Roads/T_Road_Sand", new Vector4(3f, 0.2977f, 0.1317f, 0f)),
            ["Asphalt"] = ("Assets/_Game/Art/Roads/T_Road_Street", new Vector4(3f, 0.1784f, 0.2976f, 0f)),
            ["Concrete"] = (Textures + "/T_Ground_Concrete", new Vector4(4f, 0.2982f, 0.2220f, 0f)),
            ["Screed"] = (Textures + "/T_Ground_Screed", new Vector4(8f, 0.2839f, 0.2867f, 0f)),
            ["Deck"] = (Textures + "/T_Ground_Deck", new Vector4(6f, 0.2400f, 0.1873f, 1f)),
            ["Plate"] = (Textures + "/T_Ground_Plate", new Vector4(3f, 0.2728f, 0.3353f, 1f)),
            ["Basalt"] = (Textures + "/T_Ground_Basalt", new Vector4(7f, 0.2130f, 0.2236f, 0f)),
        };

        /// <summary>A set's texture path (without _Albedo.png) and its values, for GroundSetsBuilder.</summary>
        internal static (string file, Vector4 set) SetOf(string key) => Sets[key];

        // what lies where the paint says grass, earth and rock
        static readonly (string material, string grass, string dirt, string rock)[] Lands =
        {
            (Race + "Meadow_Terrain", "Turf", "Earth", "Cliff"), (Race + "Valley_Terrain", "Turf", "Earth", "Cliff"), (Race + "Summit_Terrain", "Turf", "Earth", "Cliff"),
            (Race + "Meadow_Grass", "Turf", "Earth", null), (Race + "Valley_Grass", "Turf", "Earth", null), (Race + "Summit_Grass", "Turf", "Earth", null),
            (Race + "Meadow_Gravel", "Turf", "Earth", null), (Race + "Valley_Gravel", "Turf", "Earth", null), (Race + "Summit_Gravel", "Turf", "Earth", null),
            (Marina, "Dune", "Paving", "Dune"), (Verge, "Turf", "Earth", null),
            (Drift + "Desert_Land", "Dune", "Sand", "Beds"), (Drift + "Rize_Land", "Turf", "Earth", "Cliff"),
            (Drift + "Airport_Land", "Turf", "Earth", "Cliff"), (Drift + "Port_Land", "Paving", "Earth", "Cliff"),
            (Combat + "Meadow_Land", "Turf", "Earth", "Cliff"), (Combat + "Summit_Land", "Turf", "Earth", "Cliff"),
            (Combat + "Jungle_Land", "Turf", "Earth", "Cliff"), (Combat + "Military_Land", "Dune", "Sand", "Beds"),
            (Combat + "Coast_Land", "Dune", "Sand", "Cliff"), (Combat + "Airport_Land", "Turf", "Earth", "Cliff"),
            (Front + "Desert_Land", "Dune", "Sand", "Beds"), (Front + "Mountain_Land", "Turf", "Earth", "Cliff"),
            (RoadLook.CityPalette.Replace(".mat", ""), "Turf", null, null),
        };

        [MenuItem("Car Party/Roads/Apply Ground Textures")]
        public static void Apply()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Textures })) RoadLook.Import(AssetDatabase.GUIDToAssetPath(guid));
            MarinaLand();
            MarinaVerge();
            foreach (string key in new[] { "Meadow", "Valley", "Summit" }) Trap(key);
            int done = Lay(string.Empty);
            AssetDatabase.SaveAssets();
            Debug.Log($"[LandLook] {done} ground materials on the sets of {Textures}");
        }

        /// <summary>The ground materials whose path starts like this, for a map made later than the rest.</summary>
        public static int Lay(string start)
        {
            int done = 0;
            foreach (var (path, grass, dirt, rock) in Lands)
            {
                if (!path.StartsWith(start)) continue;
                var m = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
                if (!m)
                {
                    Debug.LogWarning($"[LandLook] no material {path}");
                    continue;
                }
                Lay(m, "Grass", grass);
                if (dirt != null) Lay(m, "Dirt", dirt);
                if (rock != null) Lay(m, "Rock", rock);
                if (m.HasProperty("_Snow") && m.GetFloat("_Snow") > 0f) Lay(m, "Snow", "Dune");
                if (m.HasProperty("_Gravel") && m.GetFloat("_Gravel") > 0.5f) Lay(m, "Gravel", "Gravel");
                m.SetFloat("_GroundMix", 1f);
                if (!Mathf.Approximately(m.GetFloat("_GroundMix"), 1f) || !m.GetTexture("_GrassTex")) Debug.LogError($"[LandLook] {m.name} did not take its textures");
                EditorUtility.SetDirty(m);
                done++;
            }
            return done;
        }

        static void Lay(Material m, string slot, string set)
        {
            var (file, values) = Sets[set];
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(file + "_Albedo.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(file + "_Normal.png");
            if (!albedo || !normal) Debug.LogError($"[LandLook] no texture {file}");
            m.SetTexture($"_{slot}Tex", albedo);
            m.SetTexture($"_{slot}Nrm", normal);
            m.SetVector($"_{slot}Set", values);
        }

        /// <summary>The marina's sand, promenade and dunes, in the colours its terrain layers had.</summary>
        static void MarinaLand()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(Marina + ".mat")) return;
            var m = new Material(Shader.Find("CarParty/Race Terrain")) { name = "M_Race_Marina_Terrain" };
            m.SetColor("_GrassLush", new Color(0.86f, 0.76f, 0.58f));
            m.SetColor("_GrassDry", new Color(0.9f, 0.8f, 0.62f));
            m.SetColor("_GrassDark", new Color(0.78f, 0.67f, 0.49f));
            m.SetColor("_DirtColor", new Color(0.74f, 0.74f, 0.72f));
            m.SetColor("_RockColor", new Color(0.76f, 0.63f, 0.46f));
            m.SetColor("_RockDark", new Color(0.68f, 0.55f, 0.4f));
            m.SetFloat("_Lichen", 0f);
            m.SetFloat("_Strata", 0f);
            AssetDatabase.CreateAsset(m, Marina + ".mat");
        }

        /// <summary>A race track's gravel trap takes its verge's land (the turf that creeps over its edges), and keeps its own gravel.</summary>
        static void Trap(string key)
        {
            var verge = AssetDatabase.LoadAssetAtPath<Material>($"{Race}{key}_Grass.mat");
            var trap = AssetDatabase.LoadAssetAtPath<Material>($"{Race}{key}_Gravel.mat");
            if (!verge || !trap) return;
            Color light = trap.GetColor("_GravelColor"), dark = trap.GetColor("_GravelDark");
            trap.CopyPropertiesFromMaterial(verge);
            trap.SetFloat("_Gravel", 1f);
            trap.SetColor("_GravelColor", light);
            trap.SetColor("_GravelDark", dark);
        }

        /// <summary>Its watered verge: the green it had, as turf.</summary>
        static void MarinaVerge()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(Verge + ".mat");
            if (!m || m.shader.name == "CarParty/Race Ground Strip") return;
            m.shader = Shader.Find("CarParty/Race Ground Strip");
            m.SetColor("_GrassLush", new Color(0.15f, 0.46f, 0.26f));
            m.SetColor("_GrassDry", new Color(0.2f, 0.52f, 0.28f));
            m.SetColor("_GrassDark", new Color(0.12f, 0.38f, 0.22f));
            m.SetFloat("_Flowers", 0f);
            m.SetFloat("_Worn", 0f);
        }
    }
}
