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
    /// PARK USTASI's Map_Park_Istanbul: the open-sided car park of a shopping mall by day, two decks with a sunlit street between them, streets of old houses
    /// about it and a mosque on the hill the street looks at. Same bays, starts, columns and walls as Map_Parking.
    /// </summary>
    public static partial class ParkIstanbul
    {
        public const string Scene = "Map_Park_Istanbul";
        const string ScenePath = "Assets/_Game/Scenes/Maps/" + Scene + ".unity", Folder = "Assets/_Game/ParkGen/Istanbul";
        // ParkingMode.center; the land's own middle is the lot's
        static readonly Vector3 Origin = new(-1200f, 300f, 2400f), Middle = new(22.5f, 0f, -23f);
        const float RoadHalf = 6.6f;

        [MenuItem("Car Party/Maps/Parking/Build Map_Park_Istanbul (mall)")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var definition = Street();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);

            var go = new GameObject("Land");
            go.transform.position = Origin + Middle;
            var generator = go.AddComponent<TrackGenerator>();
            generator.Definition = definition;
            generator.BuildOnLoad = true;
            RaceLook.Apply(generator, "Meadow");
            TrackGenMenu.FillMissingMaterials(generator);
            generator.Dressing = null;
            var land = Copy("M_Park_Istanbul_Land", generator.TerrainMaterial, ("_GrassLush", "6F9440"), ("_GrassDry", "A9A562"), ("_GrassDark", "557A34"));
            generator.TerrainMaterial = land;
            generator.SetBandMaterial(BandType.Grass, land);
            var shaper = go.AddComponent<ParkShaper>();
            shaper.Set(new Vector2(HalfX + 2f, HalfZ + 2f), 0f, 52f, 0.3f, System.Array.Empty<ParkShaper.Tunnel>(), 46f);
            shaper.Range(new Vector4(-95f, -100f, 130f, 175f), 0f, 230f, new Vector2(-0.35f, -0.6f), 0.1f);
            var result = generator.Generate();
            var bad = Lot(result);

            Light(new GameObject("Atmosphere"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            return $"[ParkIstanbul] {result.length:0} m of road, {result.scatterCount} scattered, {result.milliseconds:0} ms" +
                   string.Concat(result.stageTimes.OrderByDescending(s => s.ms).Take(5).Select(s => $", {s.stage} {s.ms:0}")) +
                   string.Concat(result.issues.Select(i => $"\n  {i.severity}: {i.message}")) + string.Concat(bad.Select(b => "\n  " + b));
        }

        static void Light(GameObject go)
        {
            go.transform.position = Origin;
            var light = MapSky.Alpine;
            // a clear morning: the sun comes in under the decks from the south, fills the street and stands on the mall's front
            go.AddComponent<DriftAtmosphere>().Within(1300f).ClearToSky().Sky(SkyStyle.Day).Configure(new Vector3(37f, 334f, 0f), new Color(1f, 0.945f, 0.85f), 1.5f,
                new Color(0.78f, 0.86f, 0.93f), 0.0009f, light.zenith, light.ambientSky * 1.12f, light.ambientEquator * 1.15f, light.ambientGround * 1.5f, 1f);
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

        // down the lot's east side, round its corner and off along its south
        static TrackDefinition Street()
        {
            var line = new Vector3[] { new(190f, 9f, 330f), new(112f, 5f, 262f), new(90f, 1.5f, 170f), new(86f, 0f, 70f), new(86f, 0f, -20f), new(80f, 0f, -72f), new(48f, 0f, -98f), new(-10f, 0f, -102f), new(-100f, 0.5f, -102f), new(-196f, 3f, -124f), new(-262f, 7f, -206f) };
            var definition = ParkRoad.Definition(Folder + "/Park_Istanbul.asset", RoadHalf, "Race_Meadow", line.Select(p => p - Middle).ToArray());
            var land = definition.terrain;
            (land.margin, land.resolution, land.seed, land.amplitude, land.scale, land.heightOffset, land.erosion) = (420f, HeightmapResolution._1025, 47, 6f, 230f, 0.3f, 0f);
            (land.platform, land.blend, land.maxSlope) = (4f, 24f, 0.7f);
            foreach (var row in Rows)
            {
                var mid = (row.from + row.to) * 0.5f;
                bool along = row.yaw == 180f;
                land.flatZones.Add(new TerrainFlatZone { center = new Vector2(mid.x - Middle.x, mid.y - Middle.z), size = along ? new Vector2(row.to.x - row.from.x + 16f, 17f) : new Vector2(17f, row.to.y - row.from.y + 16f), height = 0f, blend = 11f, sink = 0f });
            }
            land.flatZones.Add(new TerrainFlatZone { center = new Vector2(MosqueAt.x - Middle.x, MosqueAt.z - Middle.z), size = new Vector2(66f, 62f), height = 0f, blend = 16f, sink = 0f });
            // the lot and the mall
            land.flatZones.Add(new TerrainFlatZone { center = new Vector2(0f, 26f), size = new Vector2(96f, 150f), height = 0f, blend = 3f, sink = 0.4f });
            definition.biome = Country(definition.biome);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        // planes, umbrella pines and cypresses between the houses, thicker on the hills behind
        static TrackBiome Country(TrackBiome source)
        {
            const string path = Folder + "/Biome_Park_Istanbul.asset";
            var biome = ParkBolu.Asset<TrackBiome>(path);
            EditorUtility.CopySerialized(source, biome);
            biome.name = Path.GetFileNameWithoutExtension(path);
            var pines = biome.scatter.Where(r => r.name.StartsWith("Pine")).ToList();
            foreach (var r in pines) (r.spacing, r.density, r.patchiness, r.minBeyondBarrier, r.keepOutOfSightlines) = (10f, 0.35f, 0.4f, 90f, false);
            ScatterRule Rule(string name, Vector2 scale, float spacing, float density, float patch, float beyond) => new()
            {
                name = name, prefab = ParkThings.Plant(name), scale = scale, spacing = spacing, density = density, patchiness = patch, minBeyondBarrier = beyond,
                keepOutOfSightlines = false, maxSlope = 36f, maxRock = 0.4f,
            };
            biome.scatter = new List<ScatterRule>
            {
                Rule("StreetTree_Umbrella", new Vector2(0.9f, 1.5f), 11f, 0.5f, 0.36f, 7f), Rule("StreetTree_Tall", new Vector2(0.9f, 1.4f), 9f, 0.35f, 0.4f, 7f),
                Rule("StreetTree_Round", new Vector2(0.8f, 1.2f), 8f, 0.4f, 0.3f, 7f), Rule("Bush_Round", new Vector2(0.8f, 1.5f), 5f, 0.35f, 0.4f, 5f), Rule("Bush_Flowering", new Vector2(0.8f, 1.3f), 6f, 0.3f, 0.4f, 5f),
            };
            biome.scatter.AddRange(pines);
            biome.grassHealthy = new Color(0.46f, 0.62f, 0.28f);
            biome.grassDry = new Color(0.66f, 0.65f, 0.38f);
            EditorUtility.SetDirty(biome);
            return biome;
        }
    }
}
