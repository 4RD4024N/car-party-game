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
    /// PARK USTASI's Map_Park_Canakkale: a ferry quay on the Dardanelles before sunset, the car ferry's deck part of the lot, the old pier house and the town
    /// behind, hills and a castle across the water. Same bays, starts, tractor lane and solid shapes as Map_Park_Ferry.
    /// </summary>
    public static partial class ParkCanakkale
    {
        public const string Scene = "Map_Park_Canakkale";
        const string ScenePath = "Assets/_Game/Scenes/Maps/" + Scene + ".unity", Folder = "Assets/_Game/ParkGen/Canakkale";
        // ParkingMode.center
        static readonly Vector3 Origin = new(-1200f, 300f, 2400f);
        const float RoadHalf = 4.6f, SeaLevel = -2.2f, Across = -470f;

        [MenuItem("Car Party/Maps/Parking/Build Map_Park_Canakkale (ferry)")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var definition = CoastRoad();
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
            var land = Land(generator.TerrainMaterial);
            generator.TerrainMaterial = land;
            generator.SetBandMaterial(BandType.Grass, land);
            var shaper = go.AddComponent<ParkShaper>();
            shaper.Set(new Vector2(80f, 48f), 0f, 26f, 0.42f, System.Array.Empty<ParkShaper.Tunnel>(), 62f);
            shaper.Range(new Vector4(-1200f, -1200f, 1200f, 84f), 10f, 290f, Vector2.zero, 0.25f);
            go.AddComponent<ParkStrait>().Set(new Vector4(-80f, -24f, 80f, 48f), SeaLevel, Across, 78f);
            var result = generator.Generate();
            var bad = Lot(result);

            Light(new GameObject("Atmosphere"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            return $"[ParkCanakkale] {result.length:0} m of road, {result.scatterCount} scattered, {result.milliseconds:0} ms" +
                   string.Concat(result.stageTimes.OrderByDescending(s => s.ms).Take(5).Select(s => $", {s.stage} {s.ms:0}")) +
                   string.Concat(result.issues.Select(i => $"\n  {i.severity}: {i.message}")) + string.Concat(bad.Select(b => "\n  " + b));
        }

        static void Light(GameObject go)
        {
            go.transform.position = Origin;
            var light = MapSky.GoldenHour;
            // the sun low over the strait, past the ferry's left shoulder: it lights the town and lays a path on the water
            go.AddComponent<DriftAtmosphere>().Within(1300f).ClearToSky().Sky(SkyStyle.GoldenHour).Configure(new Vector3(27f, 52f, 0f), new Color(1f, 0.86f, 0.66f), 1.75f,
                new Color(0.93f, 0.81f, 0.7f), 0.0006f, new Color(0.24f, 0.44f, 0.8f), light.ambientSky * 1.3f, light.ambientEquator * 1.12f, light.ambientGround * 1.3f, 1f);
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

        // late summer: straw and olive, pale limestone; the earth layer light as beach sand
        static Material Land(Material source) => Copy("M_Park_Canakkale_Land", source, ("_GrassLush", "87904A"), ("_GrassDry", "C2AD6E"), ("_GrassDark", "69733E"), ("_RockColor", "C2B49A"), ("_RockDark", "93856F"), ("_DirtColor", "C9B184"));

        static Material Water() => Copy("M_Park_Canakkale_Water", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Arenas/ParkFerry_Water.mat"), ("_ShallowColor", "3E8E92"), ("_DeepColor", "14445E"), ("_SkyZenith", "6E86AE"));

        // two lanes along the shore, behind the pier house
        static TrackDefinition CoastRoad()
        {
            var definition = ParkRoad.Definition(Folder + "/Park_Canakkale.asset", RoadHalf, "Race_Meadow", new(452f, 8f, 210f), new(402f, 6f, 142f), new(300f, 3f, 100f), new(160f, 0.6f, 82f), new(0f, 0f, 80f),
                new(-110f, 0.4f, 86f), new(-190f, 1.4f, 132f), new(-262f, 4f, 206f), new(-280f, 7f, 300f));
            var land = definition.terrain;
            (land.margin, land.resolution, land.seed, land.amplitude, land.scale, land.heightOffset, land.erosion) = (720f, HeightmapResolution._1025, 31, 9f, 210f, 0.6f, 0f);
            (land.platform, land.blend, land.maxSlope) = (4f, 26f, 0.7f);
            land.flatZones.Add(new TerrainFlatZone { center = new Vector2(0f, 60f), size = new Vector2(176f, 26f), height = 0f, blend = 12f, sink = 0.06f });
            // the quay itself: nothing grows on it, its heights are ParkStrait's
            land.flatZones.Add(new TerrainFlatZone { center = new Vector2(0f, 12f), size = new Vector2(162f, 74f), height = 0f, blend = 1f, sink = 0.5f });
            // nor through the houses: a terrace to each row, broken by the lane up the middle
            for (int row = 0; row < Rows; row++)
                foreach (var (a, b) in new[] { (RowFrom(row) - 6f, 0f), (24f, RowTo(row) + 6f) })
                    land.flatZones.Add(new TerrainFlatZone { center = new Vector2((a + b) * 0.5f, RowZ(row)), size = new Vector2(b - a, 7f), height = 0f, blend = 11f, sink = 0f });
            definition.biome = Country(definition.biome);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        // Aegean scrub: umbrella pines and olives in loose groves, cypresses, stones
        static TrackBiome Country(TrackBiome source)
        {
            const string path = Folder + "/Biome_Park_Canakkale.asset";
            var biome = ParkBolu.Asset<TrackBiome>(path);
            EditorUtility.CopySerialized(source, biome);
            biome.name = Path.GetFileNameWithoutExtension(path);
            var rocks = biome.scatter.Where(r => r.name.StartsWith("Rock") && !r.name.Contains("Moss")).ToList();
            foreach (var r in rocks) (r.density, r.minBeyondBarrier) = (r.density * 0.4f, 12f);
            var pines = biome.scatter.Where(r => r.name.StartsWith("Pine")).ToList();
            foreach (var r in pines) (r.spacing, r.density, r.patchiness, r.minBeyondBarrier, r.keepOutOfSightlines) = (10f, 0.32f, 0.5f, 70f, false);
            ScatterRule Rule(string name, Vector2 scale, float spacing, float density, float patch, float beyond) => new()
            {
                name = name, prefab = ParkThings.Plant(name), scale = scale, spacing = spacing, density = density, patchiness = patch, minBeyondBarrier = beyond,
                keepOutOfSightlines = false, maxSlope = 36f, maxRock = 0.4f,
            };
            biome.scatter = new List<ScatterRule>
            {
                Rule("StreetTree_Umbrella", new Vector2(0.85f, 1.4f), 11f, 0.45f, 0.46f, 9f), Rule("StreetTree_Tall", new Vector2(0.9f, 1.4f), 10f, 0.3f, 0.5f, 9f),
                Rule("StreetTree_Round", new Vector2(0.7f, 1f), 9f, 0.35f, 0.4f, 9f), Rule("Bush_Round", new Vector2(0.8f, 1.6f), 5f, 0.4f, 0.4f, 6f), Rule("Bush_Wide", new Vector2(0.8f, 1.4f), 6f, 0.3f, 0.4f, 6f),
            };
            biome.scatter.AddRange(pines);
            biome.scatter.AddRange(rocks);
            biome.grassHealthy = new Color(0.55f, 0.6f, 0.3f);
            biome.grassDry = new Color(0.76f, 0.68f, 0.4f);
            // the sea's level, so nothing grows in it; the map brings its own water and nothing else of a venue
            var venue = biome.venue = new TrackVenue { enabled = true };
            venue.floodlights.enabled = venue.city.enabled = venue.fences.enabled = venue.atmosphere.enabled = venue.stands.curved = false;
            (venue.surroundings.water, venue.surroundings.waterSurface, venue.surroundings.waterLevel) = (true, false, SeaLevel);
            (venue.surroundings.skylineCount, venue.surroundings.yachtCount) = (0, 0);
            EditorUtility.SetDirty(biome);
            return biome;
        }
    }
}
