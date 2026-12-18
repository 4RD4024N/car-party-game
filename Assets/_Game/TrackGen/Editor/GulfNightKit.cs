using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>
    /// The Gulf Night biome, a floodlit marina circuit at dusk. Models: ArtSource/TrackGen/_build/gulf_venue.py.
    /// </summary>
    public static class GulfNightKit
    {
        const string Folder = "Assets/_Game/TrackGen/Biomes/GulfNight";
        const string ModelsFolder = Folder + "/Models";
        const string MaterialsFolder = Folder + "/Materials";
        public const string BiomePath = "Assets/_Game/TrackGen/Biomes/Biome_GulfNight.asset";
        public const string BlenderScript = "ArtSource/TrackGen/_build/gulf_venue.py";
        public const string CircuitKitPath = "Assets/_Game/TrackGen/Biomes/Biome_CircuitKit.asset";

        static readonly string[] Models =
        {
            "GV_Floodlight", "GV_StandModule", "GV_StandEnd", "GV_PitGarage", "GV_PitEnd", "GV_PitWallStand",
            "GV_Palm0", "GV_Palm1", "GV_Palm2", "GV_Shrub", "GV_Tower0", "GV_Tower1", "GV_Tower2", "GV_Yacht",
            "GV_PitBox", "GV_PitGantry", "GV_Block0", "GV_Block1", "GV_Shops", "GV_Hotel", "GV_Villa",
            "GV_Factory", "GV_Mill", "GV_Tank", "GV_Stack", "GV_PipeRack", "GV_Silos", "GV_Plant",
            "GV_AirlinerA", "GV_AirlinerB", "GV_AirlinerC", "GV_TerminalHall", "GV_TerminalWing", "GV_JetBridge", "GV_ControlTower",
            "GV_HangarOpen", "GV_HangarShut", "GV_FuelTruck", "GV_AirStairs", "GV_BagTrain", "GV_ApronBus", "GV_PushTug",
        };

        /// <summary>The town's and the works' buildings, every map's: their walls are <see cref="Facades"/>.</summary>
        static readonly string[] Buildings =
        {
            "GV_Tower0", "GV_Tower1", "GV_Tower2", "GV_Block0", "GV_Block1", "GV_Shops", "GV_Hotel", "GV_Villa",
            "GV_Factory", "GV_Mill", "GV_Tank", "GV_Stack", "GV_PipeRack", "GV_Silos", "GV_Plant",
            "GV_AirlinerA", "GV_AirlinerB", "GV_AirlinerC", "GV_TerminalHall", "GV_TerminalWing", "GV_JetBridge", "GV_ControlTower",
            "GV_HangarOpen", "GV_HangarShut", "GV_FuelTruck", "GV_AirStairs", "GV_BagTrain", "GV_ApronBus", "GV_PushTug",
        };

        /// <summary>A wall with windows (CarParty/Building Facade): one material per kind of building, shared by every map.</summary>
        sealed class Facade
        {
            public string wall, band, frame = "E6E6E0", glass = "6B8F9E";
            public float bandHeight = 0.12f, smoothness = 0.2f, ribs, stain = 0.25f;
            public Vector2 cell = new(3.2f, 3.4f), opening = new(0.62f, 0.56f), panes = new(2f, 1f);
            public float raise = 0.04f, reveal = 0.22f, frameWidth = 0.07f, mirror = 0.14f;
            public float bays = 1f, depth = 4.5f, office, blinds = 0.6f, litDay = 0.06f, litNight = 0.42f, glow = 1.5f;
        }

        static readonly Dictionary<string, Facade> Facades = new()
        {
            // curtain-walled towers
            ["GV_Facade"] = new() { wall = "3A4759", band = "2C3645", bandHeight = 0.2f, smoothness = 0.45f, stain = 0.1f, frame = "8E99A6", glass = "5F86A0",
                cell = new(3f, 3.6f), opening = new(0.92f, 0.72f), raise = 0.1f, reveal = 0.1f, frameWidth = 0.06f, mirror = 0.2f, bays = 3f, depth = 8f, office = 0.8f,
                blinds = 0.4f, litDay = 0.12f, litNight = 0.4f, glow = 1.35f },
            // the office block: all glass
            ["GV_FacadeGlass"] = new() { wall = "5C7486", band = "43596A", bandHeight = 0.16f, smoothness = 0.5f, stain = 0.05f, frame = "C9D2D8", glass = "6FA0AC",
                cell = new(3.25f, 3.6f), opening = new(0.94f, 0.78f), raise = 0.08f, reveal = 0.08f, frameWidth = 0.05f, mirror = 0.22f, bays = 2f, depth = 9f, office = 1f,
                blinds = 0.35f, litDay = 0.18f, litNight = 0.45f, glow = 1.4f },
            // flats and the shops' upper floor
            ["GV_Render"] = new() { wall = "E2D2B2", band = "CDB992", cell = new(2.75f, 3.2f), opening = new(0.5f, 0.6f), reveal = 0.28f, mirror = 0.12f,
                blinds = 0.75f, litDay = 0.04f, litNight = 0.45f, glow = 1.5f },
            ["GV_FacadeHotel"] = new() { wall = "D9CBB8", band = "B89F80", cell = new(3f, 3.3f), opening = new(0.66f, 0.66f), reveal = 0.3f, mirror = 0.13f, depth = 6f,
                blinds = 0.8f, litDay = 0.04f, litNight = 0.5f, glow = 1.45f },
            // ground floors: shops and lobbies, lit and deep
            ["GV_Shopfront"] = new() { wall = "4A4F58", band = "343941", bandHeight = 0.06f, smoothness = 0.35f, frame = "3A3F47", glass = "8FB0B4",
                cell = new(4.2f, 4f), opening = new(0.86f, 0.74f), raise = -0.06f, reveal = 0.18f, panes = new(3f, 1f), mirror = 0.12f, depth = 7f, office = 0.15f,
                blinds = 0.08f, litDay = 0.6f, litNight = 0.95f, glow = 1.8f },
            // an airport's halls: floor to ceiling glass, lit right through
            ["GV_FacadeTerminal"] = new() { wall = "DDE1E4", band = "C3CACF", bandHeight = 0.05f, smoothness = 0.4f, stain = 0.03f, frame = "EEF1F2", glass = "86AEB8",
                cell = new(3f, 5.2f), opening = new(0.95f, 0.93f), raise = 0.01f, reveal = 0.12f, frameWidth = 0.1f, panes = new(1f, 2f), mirror = 0.14f, bays = 4f, depth = 12f,
                office = 0f, blinds = 0f, litDay = 0.75f, litNight = 1.3f, glow = 1.5f },
            // the pit's hospitality suites and race control: floor to ceiling glass in a dark frame, lit and busy day and night
            ["GV_Suite"] = new() { wall = "2B3440", band = "2B3440", bandHeight = 0f, smoothness = 0.45f, stain = 0.02f, frame = "3A4552", glass = "5D8294",
                cell = new(3f, 2.6f), opening = new(0.96f, 0.9f), raise = 0f, reveal = 0.07f, frameWidth = 0.045f, panes = new(2f, 1f), mirror = 0.2f, bays = 1f, depth = 6f,
                office = 1f, blinds = 0.12f, litDay = 0.7f, litNight = 0.95f, glow = 1.35f },
            // works
            ["GV_FacadeBrick"] = new() { wall = "A5573D", band = "8A4631", bandHeight = 0.07f, smoothness = 0.12f, stain = 0.6f, frame = "4B5A5E", glass = "7E938F",
                cell = new(3.4f, 3.9f), opening = new(0.6f, 0.62f), reveal = 0.34f, frameWidth = 0.06f, panes = new(4f, 3f), mirror = 0.1f, bays = 4f, depth = 10f, office = 0.7f,
                blinds = 0.06f, litDay = 0.2f, litNight = 0.5f, glow = 1.3f },
            ["GV_FacadeMetal"] = new() { wall = "8FA3AE", band = "6F828D", bandHeight = 0.05f, smoothness = 0.35f, ribs = 1f, stain = 0.4f, frame = "39434A", glass = "7E938F",
                cell = new(3f, 3.8f), opening = new(0.5f, 0.3f), raise = 0.14f, reveal = 0.12f, frameWidth = 0.06f, mirror = 0.12f, bays = 3f, depth = 8f, office = 0.8f,
                blinds = 0.1f, litDay = 0.2f, litNight = 0.45f, glow = 1.3f },
        };

        public static bool ModelsPresent => Array.TrueForAll(Models, m => File.Exists(ModelPath(m)));

        static string ModelPath(string name) => $"{ModelsFolder}/{name}.fbx";

        /// <summary>colour, smoothness, metallic, emission (HDR; black for none)</summary>
        static readonly Dictionary<string, (Color colour, float smooth, float metal, Color glow)> Looks = new()
        {
            ["GV_Concrete"] = (new Color(0.86f, 0.85f, 0.82f), 0.25f, 0f, Color.black),
            ["GV_Structure"] = (new Color(0.93f, 0.93f, 0.92f), 0.3f, 0f, Color.black),
            ["GV_Steel"] = (new Color(0.62f, 0.64f, 0.68f), 0.3f, 0f, Color.black),
            ["GV_Housing"] = (new Color(0.13f, 0.15f, 0.21f), 0.3f, 0f, Color.black),
            ["GV_Lamp"] = (new Color(1f, 0.97f, 0.9f), 0.5f, 0f, new Color(1f, 0.95f, 0.85f) * 2.5f), // a flat lit face, no bloom halo
            ["GV_Seat"] = (new Color(0.05f, 0.48f, 0.55f), 0.4f, 0f, Color.black),
            ["GV_CrowdA"] = (new Color(0.8f, 0.12f, 0.12f), 0.2f, 0f, Color.black),
            ["GV_CrowdB"] = (new Color(0.92f, 0.92f, 0.92f), 0.2f, 0f, Color.black),
            ["GV_CrowdC"] = (new Color(0.12f, 0.25f, 0.65f), 0.2f, 0f, Color.black),
            ["GV_CrowdD"] = (new Color(0.95f, 0.72f, 0.1f), 0.2f, 0f, Color.black),
            ["GV_CrowdE"] = (new Color(0.12f, 0.12f, 0.13f), 0.2f, 0f, Color.black),
            ["GV_Skin"] = (new Color(0.78f, 0.58f, 0.44f), 0.25f, 0f, Color.black),
            // the tents glow a little under the floodlights, as the real canopies do at dusk
            ["GV_Membrane"] = (new Color(0.96f, 0.96f, 0.94f), 0.2f, 0f, new Color(1f, 0.93f, 0.86f) * 0.18f),
            ["GV_Accent"] = (new Color(0.98f, 0.78f, 0.08f), 0.35f, 0f, new Color(1f, 0.75f, 0.1f) * 0.15f),
            ["GV_Glass"] = (new Color(0.16f, 0.27f, 0.34f), 0.8f, 0f, new Color(0.1f, 0.13f, 0.17f) * 0.4f),
            ["GV_Team"] = (new Color(0.1f, 0.2f, 0.6f), 0.3f, 0f, Color.black),
            ["GV_Dark"] = (new Color(0.09f, 0.12f, 0.18f), 0.3f, 0f, Color.black),
            ["GV_Floor"] = (new Color(0.45f, 0.46f, 0.48f), 0.3f, 0f, Color.black),
            ["GV_Sign"] = (new Color(0.09f, 0.12f, 0.18f), 0.3f, 0f, Color.black),
            ["GV_SignGlow"] = (new Color(0.3f, 0.85f, 1f), 0.5f, 0f, new Color(0.3f, 0.85f, 1f) * 2.5f),
            ["GV_Warm"] = (new Color(1f, 0.75f, 0.45f), 0.3f, 0f, new Color(1f, 0.75f, 0.45f) * 1.4f),
            ["GV_Tyre"] = (new Color(0.1f, 0.12f, 0.17f), 0.2f, 0f, Color.black),
            ["GV_PalmTrunk"] = (new Color(0.5f, 0.38f, 0.25f), 0.1f, 0f, Color.black),
            ["GV_PalmLeaf"] = (new Color(0.22f, 0.45f, 0.16f), 0.25f, 0f, Color.black),
            ["GV_Coconut"] = (new Color(0.32f, 0.22f, 0.1f), 0.2f, 0f, Color.black),
            ["GV_Shrub"] = (new Color(0.28f, 0.42f, 0.18f), 0.15f, 0f, Color.black),
            ["GV_Facade"] = (new Color(0.18f, 0.22f, 0.3f), 0.3f, 0f, Color.black),
            ["GV_Window"] = (new Color(1f, 0.82f, 0.55f), 0.6f, 0f, new Color(1f, 0.82f, 0.55f) * 2.2f),
            ["GV_Hull"] = (new Color(0.95f, 0.95f, 0.95f), 0.3f, 0f, Color.black),
            ["GV_Deck"] = (new Color(0.55f, 0.4f, 0.26f), 0.3f, 0f, Color.black),
            ["GV_Render"] = (new Color(0.88f, 0.82f, 0.7f), 0.15f, 0f, Color.black),
            ["GV_WindowDark"] = (new Color(0.12f, 0.17f, 0.22f), 0.8f, 0f, Color.black),
            ["GV_Paving"] = (new Color(0.72f, 0.7f, 0.66f), 0.2f, 0f, Color.black),
            ["GV_Pool"] = (new Color(0.2f, 0.75f, 0.85f), 0.9f, 0f, new Color(0.1f, 0.6f, 0.8f) * 0.8f),
            // idle trackside lights glow amber, not red (red means taken or danger)
            ["GV_Red"] = (new Color(1f, 0.62f, 0.15f), 0.3f, 0f, new Color(1f, 0.6f, 0.12f) * 2.5f),
            ["GV_Green"] = (new Color(0.1f, 1f, 0.2f), 0.3f, 0f, new Color(0.1f, 1f, 0.2f) * 2.5f),
            ["GV_Paint"] = (new Color(0.95f, 0.95f, 0.93f), 0.3f, 0f, Color.black),
        };

        static readonly (string name, Color colour)[] Teams =
        {
            ("GV_TeamNavy", new Color(0.06f, 0.12f, 0.35f)),
            ("GV_TeamRed", new Color(0.75f, 0.06f, 0.06f)),
            ("GV_TeamTeal", new Color(0.0f, 0.55f, 0.55f)),
            ("GV_TeamOrange", new Color(1f, 0.45f, 0.05f)),
            ("GV_TeamSilver", new Color(0.7f, 0.72f, 0.75f)),
            ("GV_TeamGreen", new Color(0.0f, 0.38f, 0.25f)),
            ("GV_TeamBlack", new Color(0.09f, 0.12f, 0.18f)),
            ("GV_TeamPink", new Color(0.95f, 0.45f, 0.65f)),
        };

        /// <summary>The walls' materials set from the table and the building models read in again; nothing else of the kit is touched.</summary>
        [MenuItem("Car Party/Track Generator/Biomes/Update Buildings (walls and windows)")]
        public static void UpdateBuildings()
        {
            EnsureFolder(MaterialsFolder);
            var materials = new Dictionary<string, Material>();
            foreach (var name in Looks.Keys.Concat(Teams.Select(t => t.name)))
                if (AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/{name}.mat") is { } existing) materials[name] = existing;
            PaintFacades(materials);
            foreach (var name in Buildings) ImportModel(name, materials);
            AssetDatabase.SaveAssets();
        }

        static void PaintFacades(Dictionary<string, Material> materials)
        {
            var shader = Shader.Find("CarParty/Building Facade");
            if (!shader)
            {
                Debug.LogError("[TrackGen] CarParty/Building Facade is missing: the buildings keep their old walls.");
                return;
            }
            foreach (var (name, f) in Facades)
            {
                string path = $"{MaterialsFolder}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(shader) { name = name };
                    AssetDatabase.CreateAsset(m, path);
                }
                if (m.shader != shader)
                {
                    m.shader = shader;
                    m.shaderKeywords = Array.Empty<string>();
                }
                void Colour(string property, string hex)
                {
                    if (ColorUtility.TryParseHtmlString("#" + hex, out var c)) m.SetColor(property, c);
                }
                Colour("_BaseColor", f.wall);
                Colour("_Band", f.band);
                Colour("_Frame", f.frame);
                Colour("_Glass", f.glass);
                m.SetFloat("_BandHeight", f.bandHeight);
                m.SetFloat("_Smoothness", f.smoothness);
                m.SetFloat("_Ribs", f.ribs);
                m.SetFloat("_Stain", f.stain);
                m.SetVector("_Cell", f.cell);
                m.SetVector("_Opening", f.opening);
                m.SetFloat("_Raise", f.raise);
                m.SetFloat("_Reveal", f.reveal);
                m.SetFloat("_FrameWidth", f.frameWidth);
                m.SetFloat("_Panes", f.panes.x);
                m.SetFloat("_PaneRows", f.panes.y);
                m.SetFloat("_Mirror", f.mirror);
                m.SetFloat("_RoomBays", f.bays);
                m.SetFloat("_RoomDepth", f.depth);
                m.SetFloat("_Office", f.office);
                m.SetFloat("_Blinds", f.blinds);
                m.SetFloat("_LitDay", f.litDay);
                m.SetFloat("_LitNight", f.litNight);
                m.SetFloat("_Glow", f.glow);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                materials[name] = m;
            }
        }

        static readonly string[] PitModels = { "GV_PitGarage", "GV_PitEnd", "GV_PitBox", "GV_PitGantry", "GV_PitWallStand" };

        /// <summary>The pit kit alone: its screens', glass's and suites' materials made, its models imported with them.</summary>
        [MenuItem("Car Party/Track Generator/Biomes/Update Pit Kit (screens, glass, names)")]
        public static void UpdatePitKit()
        {
            EnsureFolder(MaterialsFolder);
            var materials = new Dictionary<string, Material>();
            foreach (var name in Looks.Keys.Concat(Teams.Select(t => t.name)))
                if (AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/{name}.mat") is { } existing) materials[name] = existing;
            PaintFacades(materials);
            PitMaterials(materials);
            foreach (var name in PitModels) ImportModel(name, materials);
            foreach (var path in new[] { BiomePath, CircuitKitPath })
            {
                var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(path);
                if (!biome || biome.venue == null) continue;
                PitSignLook(biome.venue.pit);
                EditorUtility.SetDirty(biome);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// The pit's own materials: its displays (CarParty/Pit Screen draws what each shows), clear glass on the bay lines
        /// and along the balcony's edge. The suites' windows are a <see cref="Facades"/> entry (GV_Suite).
        /// </summary>
        static void PitMaterials(Dictionary<string, Material> materials)
        {
            string path = $"{MaterialsFolder}/GV_Screen.mat";
            var screen = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("CarParty/Pit Screen");
            if (shader)
            {
                if (!screen)
                {
                    screen = new Material(shader) { name = "GV_Screen" };
                    AssetDatabase.CreateAsset(screen, path);
                }
                if (screen.shader != shader)
                {
                    screen.shader = shader; // the same asset, so every model and scene keeps its link
                    screen.shaderKeywords = Array.Empty<string>();
                }
                screen.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                screen.enableInstancing = true;
                EditorUtility.SetDirty(screen);
                materials["GV_Screen"] = screen;
            }
            else Debug.LogError("[TrackGen] CarParty/Pit Screen is missing: the pit's screens keep their old material.");

            // clear, a little blue, mirroring the sky at a slant; drawn after the solids and casting no shadow
            var tint = new Color(0.62f, 0.78f, 0.86f, 0.16f);
            var glass = Lit("GV_GlassClear", tint, 0.93f, 0f, Color.black);
            glass.SetColor("_BaseColor", tint);
            glass.SetColor("_Color", tint);
            glass.SetFloat("_Surface", 1f);
            glass.SetFloat("_Blend", 0f);
            glass.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_SrcBlendAlpha", 1f);
            glass.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0f);
            glass.SetFloat("_Cull", 2f);
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            glass.SetShaderPassEnabled("DepthOnly", false);
            glass.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(glass);
            materials["GV_GlassClear"] = glass;
        }

        /// <summary>The race lettering (Resources/RaceGateLook) for the names written over the bays.</summary>
        static void PitSignLook(VenuePit pit)
        {
            var look = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Game/Resources/RaceGateLook.asset");
            if (!look) return;
            var so = new SerializedObject(look);
            pit.signFont = so.FindProperty("font")?.objectReferenceValue as Font;
            pit.signMaterial = so.FindProperty("text")?.objectReferenceValue as Material;
        }

        [MenuItem("Car Party/Track Generator/Biomes/Rebuild Gulf Night Kit")]
        static void RebuildMenu() => Ensure(rebuild: true);

        /// <summary>The biome asset, made (or with <paramref name="rebuild"/>, made again) from the models and materials.</summary>
        public static TrackBiome Ensure(bool rebuild = false)
        {
            var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(BiomePath);
            if (biome && !rebuild) return biome;
            if (!ModelsPresent)
            {
                Debug.LogWarning($"[TrackGen] Gulf Night: models missing in {ModelsFolder}. Run Blender -b -P {BlenderScript} first.");
                return biome;
            }
            EnsureFolder(MaterialsFolder);

            var materials = new Dictionary<string, Material>();
            foreach (var (name, look) in Looks) materials[name] = Lit(name, look.colour, look.smooth, look.metal, look.glow);
            PaintFacades(materials); // GV_Facade and GV_Render are no longer plain paint
            PitMaterials(materials);
            materials["GV_PalmLeaf"].SetFloat("_Cull", 0f); // the fronds are single sheets seen from below
            foreach (var name in Models) ImportModel(name, materials);

            bool fresh = !biome;
            if (fresh) biome = ScriptableObject.CreateInstance<TrackBiome>();
            Fill(biome, materials);
            if (fresh) AssetDatabase.CreateAsset(biome, BiomePath);
            EditorUtility.SetDirty(biome);
            AssetDatabase.SaveAssets();
            Debug.Log($"[TrackGen] Gulf Night biome ready: {BiomePath}");
            // the circuit kit is a copy of it: kept in step
            if (rebuild && AssetDatabase.LoadAssetAtPath<TrackBiome>(CircuitKitPath)) EnsureCircuitKit(rebuild: true);
            return biome;
        }

        /// <summary>
        /// The pit buildings, grandstands and catch fences alone, as a countryside track's circuit kit.
        /// </summary>
        public static TrackBiome EnsureCircuitKit(bool rebuild = false)
        {
            var kit = AssetDatabase.LoadAssetAtPath<TrackBiome>(CircuitKitPath);
            if (kit && !rebuild) return kit;
            var gulf = Ensure();
            if (!gulf) return kit;
            bool fresh = !kit;
            if (fresh) kit = ScriptableObject.CreateInstance<TrackBiome>();
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(gulf), kit);
            kit.name = "Biome_CircuitKit";
            kit.scatter = new List<ScatterRule>();
            kit.terrainLayers = Array.Empty<TerrainLayer>();
            var v = kit.venue;
            v.enabled = true;
            v.bands = new VenueBandLook();
            v.floodlights.enabled = false;
            v.city.enabled = false;
            v.surroundings.water = false;
            v.surroundings.skylineCount = 0;
            v.surroundings.yachtCount = 0;
            v.atmosphere.enabled = false;
            // the countryside: a few small stands at the start and the slowest corners, not a stadium
            var st = v.stands;
            st.maxCount = 4;
            st.maxLength = 80f;
            st.minLength = 25f;
            st.rows = 7;
            st.lead = 0f;
            st.crowd = 0.5f;
            if (fresh) AssetDatabase.CreateAsset(kit, CircuitKitPath);
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            return kit;
        }

        /// <summary>A pit lane beside the start straight and curved grandstands, on a track whose biome has no venue.</summary>
        public static void ApplyCircuit(TrackDefinition definition)
        {
            definition.circuit = EnsureCircuitKit();
            definition.pit ??= new TrackPitSettings();
            definition.pit.enabled = true;
            // stands round the slower half of the corners, not only the hairpins
            definition.trackside ??= new TracksideSettings();
            definition.trackside.grandstandBelowSpeed = Mathf.Max(definition.trackside.grandstandBelowSpeed, 28f);
        }

        static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(name));

        /// <summary>The FBX's GV_* material slots taken over by the kit's own materials; readable for static batching.</summary>
        static void ImportModel(string name, Dictionary<string, Material> materials)
        {
            string path = ModelPath(name);
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) return;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.addCollider = false;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.isReadable = true;
            importer.globalScale = 1f;
            foreach (var (slot, material) in materials)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), material);
            importer.SaveAndReimport();
        }

        const string CoatedFolder = "Assets/_Game/TrackGen/Biomes/GulfNight/Coated";
        // recoloured per team, replaced by the pit's signs and screens, or drawn better by their own shader
        static readonly HashSet<string> OwnPaint = new() { "GV_Team", "GV_Screen", "GV_Sign", "GV_SignGlow", "GV_Floor", "GV_Structure", "GV_Glass" };
        public static readonly string[] CoatedModels = { "GV_PitGarage", "GV_PitEnd", "GV_PitWallStand", "GV_PitGantry" };

        /// <summary>A pit building with its plain paints in one draw: the garage comes in 23 materials.</summary>
        public static GameObject Coated(string name, bool again = false)
        {
            string path = $"{CoatedFolder}/{name}.prefab";
            var made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (made && !again) return made;
            Directory.CreateDirectory(CoatedFolder);
            AssetDatabase.Refresh();
            var model = Model(name);
            var (whole, materials) = CoatBaker.Whole(model);
            var (mesh, paints) = CoatBaker.Bake(whole, materials, CoatBaker.Coat(alwaysLit: true), m => OwnPaint.Contains(m.name));
            mesh.name = name;
            var root = new GameObject(name);
            root.transform.localScale = model.transform.localScale;
            root.AddComponent<MeshFilter>().sharedMesh = CoatBaker.Store(mesh, $"{CoatedFolder}/PitMeshes.asset");
            root.AddComponent<MeshRenderer>().sharedMaterials = paints;
            made = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return made;
        }

        /// <summary>The shore's palms and shrubs as terrain trees: the model near, its picture far (TreeLook).</summary>
        public static int PictureTrees(TrackBiome biome) => TreeLook.Apply(biome, "Assets/_Game/TrackGen/Biomes/GulfNight/Trees", turning: true);

        static void Fill(TrackBiome biome, Dictionary<string, Material> materials)
        {
            biome.scatter = new List<ScatterRule>
            {
                Palm("Palm (tall)", "GV_Palm1", 13f, 0.9f),
                Palm("Palm", "GV_Palm0", 10f, 0.9f),
                Palm("Palm (short)", "GV_Palm2", 9f, 0.75f),
                new()
                {
                    name = "Shrub", prefab = Model("GV_Shrub"), scale = new Vector2(0.8f, 1.6f), spacing = 5f, density = 0.6f,
                    minBeyondBarrier = 3f, maxSlope = 30f, maxRock = 1f, patchiness = 0.4f, patchScale = 60f, keepOutOfSightlines = false,
                },
            };
            PictureTrees(biome);
            biome.terrainLayers = new[]
            {
                Layer("Sand", 61, new Color(0.83f, 0.72f, 0.54f), new Color(0.9f, 0.8f, 0.62f), 8f, tiles: false),
                Layer("Paving", 62, new Color(0.7f, 0.7f, 0.68f), new Color(0.78f, 0.78f, 0.76f), 4f, tiles: true),
                Layer("Dune", 63, new Color(0.68f, 0.55f, 0.4f), new Color(0.76f, 0.63f, 0.46f), 10f, tiles: false),
            };
            // sand does not take grass
            biome.grassTexture = null;
            biome.grassDensity = 0;

            var venue = biome.venue ??= new TrackVenue();
            venue.enabled = true;
            venue.bands = Bands();
            venue.floodlights.mast = FloodlightKit.Mast;
            // every other mast of a lap lights its road; from 26 m up that takes this much
            venue.floodlights.realLights = 31;
            venue.floodlights.intensity = 2800f;
            venue.floodlights.colour = new Color(1f, 0.86f, 0.66f);
            venue.floodlights.range = 85f;
            venue.pit.garage = Coated("GV_PitGarage");
            venue.pit.garageEnd = Coated("GV_PitEnd");
            venue.pit.wallStand = Coated("GV_PitWallStand");
            venue.pit.pitBox = Model("GV_PitBox");
            venue.pit.gantry = Coated("GV_PitGantry");
            venue.pit.teamColours = TeamColours();
            PitSignLook(venue.pit);
            var stands = venue.stands;
            stands.curved = true;
            stands.structure = materials["GV_Concrete"];
            stands.seat = materials["GV_Seat"];
            stands.skin = materials["GV_Skin"];
            stands.membrane = materials["GV_Membrane"];
            stands.steel = materials["GV_Steel"];
            stands.fascia = materials["GV_SignGlow"];
            stands.crowdColours = new[] { materials["GV_CrowdA"], materials["GV_CrowdB"], materials["GV_CrowdC"], materials["GV_CrowdD"], materials["GV_CrowdE"] };
            stands.crowdCards = CrowdCards(stands);
            venue.city.enabled = true;
            venue.city.low = new[] { Model("GV_Villa"), Model("GV_Shops"), Model("GV_Villa") };
            venue.city.mid = new[] { Model("GV_Block0"), Model("GV_Block1"), Model("GV_Hotel"), Model("GV_Block0") };
            venue.city.high = new[] { Model("GV_Tower0"), Model("GV_Tower1"), Model("GV_Tower2"), Model("GV_Block1") };
            venue.fences.enabled = true;
            venue.fences.mesh = FenceMaterial();
            venue.fences.posts = materials["GV_Steel"];
            venue.stands.module = Model("GV_StandModule");
            venue.stands.end = Model("GV_StandEnd");
            venue.surroundings.skyline = new[] { Model("GV_Tower0"), Model("GV_Tower1"), Model("GV_Tower2") };
            venue.surroundings.yacht = Model("GV_Yacht");
            venue.surroundings.waterLevel = -1.5f;
            venue.surroundings.skylineCount = 10;
            venue.surroundings.waterMaterial = WaterMaterial();
            Night(venue.atmosphere ??= new VenueAtmosphere());
        }

        /// <summary>
        /// The kit's look put on its materials and biome, without importing the models. Runs once per LookVersion. Batch:
        /// -executeMethod CarParty.TrackGen.EditorTools.GulfNightKit.ApplyShaders
        /// </summary>
        public static void ApplyShaders()
        {
            var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(BiomePath);
            if (!biome)
            {
                Ensure();
                return;
            }
            var materials = new Dictionary<string, Material>();
            foreach (var (name, look) in Looks) materials[name] = Lit(name, look.colour, look.smooth, look.metal, look.glow);
            materials["GV_PalmLeaf"].SetFloat("_Cull", 0f);
            PitMaterials(materials);
            var fence = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/GV_Fence.mat");
            if (fence) FenceLook(fence);
            var venue = biome.venue ??= new TrackVenue();
            venue.bands = Bands();
            venue.pit.teamColours = TeamColours();
            PitSignLook(venue.pit);
            venue.surroundings.waterMaterial = WaterMaterial();
            Night(venue.atmosphere ??= new VenueAtmosphere());
            EditorUtility.SetDirty(biome);
            AssetDatabase.SaveAssets();
            Debug.Log($"[TrackGen] Gulf Night: look applied to its materials ({BiomePath}).");
        }

        /// <summary>Bump when Looks, Bands or Night change: the editor applies them once more on its own.</summary>
        const int LookVersion = 2;

        [InitializeOnLoad]
        static class LookUpkeep
        {
            static LookUpkeep() => EditorApplication.delayCall += Run;

            static void Run()
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    EditorApplication.delayCall += Run;
                    return;
                }
                string key = "CarParty.GulfNightLook@" + Application.dataPath;
                if (EditorPrefs.GetInt(key, 0) == LookVersion) return;
                if (!AssetDatabase.LoadAssetAtPath<TrackBiome>(BiomePath)) return;
                try
                {
                    ApplyShaders();
                    EditorPrefs.SetInt(key, LookVersion);
                }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        /// <summary>Night, as the art rules have it: sun 42° pale blue 0.58, blue ambient, nothing pitch black.</summary>
        static void Night(VenueAtmosphere a)
        {
            a.enabled = true;
            a.sky = VenueSky.Night;
            a.sunAngles = new Vector3(42f, -60f, 0f);
            // the floodlights light the lap: the moon and the sky stay low and blue, or their pools and shadows drown
            a.sunColour = new Color(0.55f, 0.68f, 1f);
            a.sunIntensity = 0.32f;
            a.fogColour = new Color(0.13f, 0.15f, 0.28f);
            a.fogDensity = 0.0011f;
            a.skyColour = new Color(0.04f, 0.07f, 0.17f);
            a.ambientSky = new Color(0.15f, 0.2f, 0.36f);
            a.ambientEquator = new Color(0.14f, 0.165f, 0.26f);
            a.ambientGround = new Color(0.08f, 0.09f, 0.13f);
            a.ambientIntensity = 1f;
            a.glow = 1f;
        }

        // the race tracks' own materials (TrackGen/Materials/Race), shared with Meadow
        const string RaceFolder = "Assets/_Game/TrackGen/Materials/Race";
        static Material Race(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{RaceFolder}/{name}.mat");

        /// <summary>The road's bands: the race tracks' asphalt, kerbs, lines and walls; teal painted run-off on the same shader.</summary>
        static VenueBandLook Bands()
        {
            var runoff = RaceRunoff();
            return new VenueBandLook
            {
                asphalt = Race("M_Race_Meadow_Asphalt"),
                kerb = Race("M_Race_Meadow_Kerb"),
                edgeLine = Race("M_Race_Meadow_EdgeLine"),
                runoff = runoff,
                gravel = runoff, // a slow corner's trap is painted asphalt here too
                grass = Painted("GV_Verge", NoiseTexture("T_GV_Verge", new Color(0.13f, 0.42f, 0.24f), new Color(0.16f, 0.5f, 0.28f), 5)),
                concreteWall = Race("M_Race_Concrete"),
            };
        }

        /// <summary>The Meadow run-off (Race Asphalt, painted) in the marina's teal.</summary>
        static Material RaceRunoff()
        {
            var source = Race("M_Race_Meadow_Runoff");
            if (!source) return null;
            string path = $"{MaterialsFolder}/GV_Runoff.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(source) { name = "GV_Runoff" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = source.shader;
            material.shaderKeywords = Array.Empty<string>();
            material.CopyPropertiesFromMaterial(source);
            material.SetColor("_PaintColor", new Color(0.05f, 0.55f, 0.58f));
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The pit bays' colours as flat painted panels.</summary>
        static Material[] TeamColours() =>
            Array.ConvertAll(Teams, t => Lit(t.name, t.colour, 0.3f, 0f, Color.black));

        static ScatterRule Palm(string name, string model, float spacing, float density) => new()
        {
            name = name, prefab = Model(model), scale = new Vector2(0.85f, 1.25f), spacing = spacing, density = density,
            minBeyondBarrier = 3f, maxSlope = 25f, maxRock = 1f, patchiness = 0.35f, patchScale = 120f, keepOutOfSightlines = true,
        };

        /// <summary>The settings a Gulf Night track wants on its definition: flat land by the sea, paved everywhere, floodlit.</summary>
        public static void ApplyTrackSettings(TrackDefinition definition)
        {
            definition.terrain ??= new TrackTerrainSettings();
            var t = definition.terrain;
            t.amplitude = 4f;
            t.scale = 380f;
            t.heightOffset = 1.5f;  // dry land round the track...
            t.coastDrop = 18f;      // ...falling into the sea on one side: the marina
            t.coastStart = 0.2f;
            t.coastWidth = 0.35f;
            t.erosion = 0f;
            t.rockSlope = 45f;
            t.dirtAroundBarrier = 7f;   // paving round the barriers and stands
            t.platform = 8f;
            t.blend = 45f;
            t.maxSlope = 0.35f;
            definition.bands ??= new TrackBandSettings();
            var b = definition.bands;
            b.grassWidth = 0.6f;
            b.pavedApron = 6f;
            b.asphaltRunoffAboveSpeed = 0f; // every run-off is painted asphalt
            b.kerbWidth = Mathf.Max(b.kerbWidth, 1.6f);
            definition.trackside ??= new TracksideSettings();
            definition.trackside.grandstandRows = 10; // the modelled stand is ten rows deep
            definition.trackside.grandstandBelowSpeed = Mathf.Max(definition.trackside.grandstandBelowSpeed, 26f);
            // concrete and armco with catch fences round the lap; tyre walls only behind the deepest run-off
            definition.barriers ??= new TrackBarrierSettings();
            definition.barriers.tyreWallMinRunoff = 14f;
            definition.pit ??= new TrackPitSettings();
            definition.pit.enabled = true; // beside the start straight, on the inside; move it with Pit > At
            definition.debris ??= new TrackDebrisSettings();
            definition.debris.intensity = Mathf.Min(definition.debris.intensity, 0.35f);
        }


        /// <summary>The harbour at night on the track's own water shader (Race Marina Water), else URP Lit.</summary>
        static Material WaterMaterial()
        {
            string path = $"{MaterialsFolder}/GV_Water.mat";
            var shader = Shader.Find("CarParty/Race Marina Water");
            if (!shader) return Lit("GV_Water", new Color(0.04f, 0.2f, 0.25f), 0.85f, 0f, Color.black);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool fresh = !material;
            if (fresh) material = new Material(shader) { name = "GV_Water" };
            else if (material.shader != shader) material.shader = shader;
            material.shaderKeywords = Array.Empty<string>();
            material.renderQueue = -1; // the shader's: after the opaque scene, which it reads

            material.SetColor("_BaseColor", new Color(0.03f, 0.1f, 0.13f, 1f));
            material.SetColor("_ShallowColor", new Color(0.1f, 0.3f, 0.3f, 1f));
            material.SetColor("_HorizonGlow", new Color(0.17f, 0.22f, 0.33f, 1f)); // night: pale blue, not dusk peach
            material.SetColor("_FoamColor", new Color(0.8f, 0.82f, 0.8f, 1f));
            material.SetFloat("_DepthFade", 3f);
            material.SetFloat("_Clarity", 1.2f);
            material.SetFloat("_Smoothness", 0.94f);
            material.SetFloat("_CityLights", 1f);
            material.SetFloat("_CityHeight", 0.07f);
            material.SetFloat("_RippleSize", 2.5f);
            material.SetFloat("_RippleStrength", 0.16f);
            material.SetFloat("_SwellSize", 24f);
            material.SetFloat("_SwellStrength", 0.06f);
            material.SetFloat("_WaveSpeed", 0.6f);
            material.SetFloat("_WindAngle", 215f);
            material.SetFloat("_Foam", 0.5f);

            if (fresh) AssetDatabase.CreateAsset(material, path);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Diamond wire mesh, cut out; seen from both sides. UVs are metres.</summary>
        /// <summary>The fans' far cards: one material in all their clothes' colours.</summary>
        public static Material CrowdCards(VenueStands stands)
        {
            string path = $"{MaterialsFolder}/GV_CrowdCards.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("CarParty/Race Crowd")) { name = "GV_CrowdCards" };
                AssetDatabase.CreateAsset(m, path);
            }
            for (int i = 0; i < 5; i++)
                if (i < stands.crowdColours.Length && stands.crowdColours[i]) m.SetColor("_Color" + "ABCDE"[i], stands.crowdColours[i].GetColor("_BaseColor"));
            if (stands.skin) m.SetColor("_Skin", stands.skin.GetColor("_BaseColor"));
            if (stands.seat) m.SetColor("_Seat", stands.seat.GetColor("_BaseColor"));
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material FenceMaterial()
        {
            var texture = SaveTexture("T_GV_Fence", 64, (x, y, size) =>
            {
                // 64 px a metre, wires 6 cm apart on the diagonals... every 16 px
                bool wire = (x + y) % 16 < 2 || (x - y + 64) % 16 < 2;
                bool rail = y < 2; // a horizontal tension wire every metre
                return wire || rail ? new Color32(150, 155, 160, 255) : new Color32(150, 155, 160, 0);
            });
            var material = Lit("GV_Fence", Color.white, 0.3f, 0f, Color.black);
            material.SetTexture("_BaseMap", texture);
            FenceLook(material);
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            material.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Painted wire: no metal, matte.</summary>
        static void FenceLook(Material material)
        {
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.3f);
            EditorUtility.SetDirty(material);
        }

        static Material Painted(string name, Texture2D texture)
        {
            var material = Lit(name, Color.white, 0.35f, 0f, Color.black);
            material.SetTexture("_BaseMap", texture);
            material.SetTextureScale("_BaseMap", new Vector2(0.125f, 0.125f)); // UVs are metres
            EditorUtility.SetDirty(material);
            return material;
        }

        static TerrainLayer Layer(string name, int seed, Color a, Color b, float tile, bool tiles)
        {
            string path = $"{MaterialsFolder}/TL_GV_{name}.terrainlayer";
            var texture = tiles
                ? SaveTexture($"T_GV_{name}", 128, (x, y, size) =>
                {
                    bool joint = x % 32 < 1 || y % 32 < 1; // 1 m slabs on a 4 m tile
                    float n = Mathf.PerlinNoise(x * 0.08f + seed, y * 0.08f);
                    var c = Color.Lerp(a, b, n);
                    return (Color32)(joint ? c * 0.82f : c);
                })
                : NoiseTexture($"T_GV_{name}", a, b, seed);
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (!layer)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = texture;
            layer.tileSize = new Vector2(tile, tile);
            EditorUtility.SetDirty(layer);
            return layer;
        }

        static Material Lit(string name, Color colour, float smoothness, float metallic, Color glow)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (Shader.Find("Universal Render Pipeline/Lit") is { } lit && material.shader != lit)
            {
                // off the retired Race Marina shaders
                material.shader = lit;
                material.shaderKeywords = Array.Empty<string>();
            }
            material.SetColor("_BaseColor", colour);
            material.SetColor("_Color", colour);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            if (glow.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", glow);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Texture2D NoiseTexture(string name, Color a, Color b, int seed)
        {
            var random = new System.Random(seed);
            const int size = 128;
            var values = new float[size * size];
            for (int i = 0; i < values.Length; i++) values[i] = (float)random.NextDouble();
            return SaveTexture(name, size, (x, y, s) =>
            {
                float coarse = Mathf.PerlinNoise(x * 0.05f + seed, y * 0.05f);
                return (Color32)Color.Lerp(a, b, Mathf.Clamp01(coarse * 0.75f + values[y * s + x] * 0.25f));
            });
        }

        static Texture2D SaveTexture(string name, int size, Func<int, int, int, Color32> pixel)
        {
            string path = $"{MaterialsFolder}/{name}.png";
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = pixel(x, y, size);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG()); // overwriting keeps the guid and the links
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
