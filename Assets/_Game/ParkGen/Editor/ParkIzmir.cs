using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using CarParty.TrackGen.Game.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.ParkGen.EditorTools
{
    /// <summary>
    /// PARK USTASI's Map_Park_Izmir: the fairground in the city park by the bay, an hour after sunset. Same bays, starts, rings, train and solid shapes as
    /// Map_Park_Fair (its rig, ParkFairRig, too).
    /// </summary>
    public static partial class ParkIzmir
    {
        public const string Scene = "Map_Park_Izmir";
        const string ScenePath = "Assets/_Game/Scenes/Maps/" + Scene + ".unity", Folder = "Assets/_Game/ParkGen/Izmir";
        // ParkingMode.center
        static readonly Vector3 Origin = new(-1200f, 300f, 2400f);
        const float RoadHalf = 6.4f, RoadZ = -128f, QuayZ = -152f, SeaLevel = -1.8f, FarShore = -640f;

        [MenuItem("Car Party/Maps/Parking/Build Map_Park_Izmir (fairground)")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var definition = Kordon();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);

            var go = new GameObject("Land");
            go.transform.position = Origin;
            var generator = go.AddComponent<TrackGenerator>();
            generator.Definition = definition;
            generator.BuildOnLoad = true;
            RaceLook.Apply(generator, "Meadow");
            TrackGenMenu.FillMissingMaterials(generator);
            generator.Dressing = null;
            var land = Copy("M_Park_Izmir_Land", generator.TerrainMaterial, ("_GrassLush", "4C7842"), ("_GrassDry", "6C8850"), ("_GrassDark", "396036"), ("_RockColor", "7C7266"), ("_RockDark", "564E4C"));
            generator.TerrainMaterial = land;
            generator.SetBandMaterial(BandType.Grass, land);
            go.AddComponent<ParkBay>().Set(QuayZ, FarShore, SeaLevel, 250f, 215f, 105f);
            var result = generator.Generate();
            var bad = Lot(result);

            Light(new GameObject("Atmosphere"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            return $"[ParkIzmir] {result.length:0} m of road, {result.scatterCount} scattered, {result.milliseconds:0} ms" +
                   string.Concat(result.stageTimes.OrderByDescending(s => s.ms).Take(5).Select(s => $", {s.stage} {s.ms:0}")) +
                   string.Concat(result.issues.Select(i => $"\n  {i.severity}: {i.message}")) + string.Concat(bad.Select(b => "\n  " + b));
        }

        static void Light(GameObject go)
        {
            go.transform.position = Origin;
            // night, but a city's: the moon over the bay, a glow of lamps along the horizon, nothing in it black
            go.AddComponent<DriftAtmosphere>().Within(1300f).ClearToSky().Sky(SkyStyle.Night).Configure(new Vector3(42f, 28f, 0f), new Color(0.62f, 0.7f, 1f), 0.7f,
                new Color(0.27f, 0.2f, 0.4f), 0.0009f, new Color(0.035f, 0.06f, 0.2f), new Color(0.34f, 0.38f, 0.66f), new Color(0.44f, 0.36f, 0.5f), new Color(0.26f, 0.21f, 0.27f), 1f);
        }

        static Material Copy(string file, Material source, params (string name, string hex)[] colours)
        {
            string path = $"{Folder}/{file}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(source), path);
            else m.CopyPropertiesFromMaterial(source);
            foreach (var (name, hex) in colours)
                if (m.HasProperty(name) && ColorUtility.TryParseHtmlString("#" + hex, out var c)) m.SetColor(name, c);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Water() => Copy("M_Park_Izmir_Water", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Arenas/ParkFerry_Water.mat"), ("_ShallowColor", "2A5578"), ("_DeepColor", "14284E"), ("_SkyZenith", "2C3568"));

        // the promenade road between the park and the water
        static TrackDefinition Kordon()
        {
            var definition = ParkRoad.Definition(Folder + "/Park_Izmir.asset", RoadHalf, "Race_Meadow", new(-430f, 0f, -96f), new(-320f, 0f, -118f), new(-170f, 0f, RoadZ), new(0f, 0f, RoadZ), new(170f, 0f, RoadZ), new(320f, 0f, -118f), new(430f, 0f, -96f));
            var land = definition.terrain;
            (land.margin, land.resolution, land.seed, land.amplitude, land.scale, land.heightOffset, land.erosion) = (600f, HeightmapResolution._1025, 35, 4f, 240f, 0f, 0f);
            (land.platform, land.blend, land.maxSlope) = (4f, 30f, 0.8f);
            // trees of the land's own only on the hills: the park and the streets are planted by hand
            land.flatZones = new List<TerrainFlatZone>
            {
                new() { center = new Vector2(0f, 32f), size = new Vector2(500f, 366f), height = -0.05f, blend = 12f, sink = 0f },
                new() { center = new Vector2(0f, -146f), size = new Vector2(860f, 20f), height = -0.05f, blend = 4f, sink = 0f },
            };
            definition.biome = Hills(definition.biome);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        static TrackBiome Hills(TrackBiome source)
        {
            const string path = Folder + "/Biome_Park_Izmir.asset";
            var biome = ParkBolu.Asset<TrackBiome>(path);
            EditorUtility.CopySerialized(source, biome);
            biome.name = Path.GetFileNameWithoutExtension(path);
            ScatterRule Rule(string name, Vector2 scale, float spacing, float density, float patch) => new()
            {
                name = name, prefab = ParkThings.Plant(name), scale = scale, spacing = spacing, density = density, patchiness = patch, minBeyondBarrier = 26f, keepOutOfSightlines = false, maxSlope = 38f, maxRock = 0.6f,
            };
            biome.scatter = new List<ScatterRule>
            {
                Rule("StreetTree_Umbrella", new Vector2(0.9f, 1.4f), 8f, 0.7f, 0.36f), Rule("StreetTree_Tall", new Vector2(0.9f, 1.4f), 8f, 0.45f, 0.4f), Rule("Bush_Round", new Vector2(0.9f, 1.7f), 7f, 0.3f, 0.4f),
            };
            // the bay's level, so nothing grows in it
            var venue = biome.venue = new TrackVenue { enabled = true };
            venue.floodlights.enabled = venue.city.enabled = venue.fences.enabled = venue.atmosphere.enabled = venue.stands.curved = false;
            (venue.surroundings.water, venue.surroundings.waterSurface, venue.surroundings.waterLevel) = (true, false, SeaLevel);
            (venue.surroundings.skylineCount, venue.surroundings.yachtCount) = (0, 0);
            EditorUtility.SetDirty(biome);
            return biome;
        }
    }
}
