using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.ParkGen.EditorTools
{
    /// <summary>
    /// PARK USTASI's Map_Park_Arizona: a drive-in cinema beside an old desert highway as the sun goes down behind the buttes. Same bays, starts, rows, ramps
    /// and solid shapes as Map_Park_Cinema, and its film, speaker posts and reels (ParkCinemaRig).
    /// </summary>
    public static partial class ParkArizona
    {
        public const string Scene = "Map_Park_Arizona";
        const string ScenePath = "Assets/_Game/Scenes/Maps/" + Scene + ".unity", Folder = "Assets/_Game/ParkGen/Arizona", Desert = "Assets/_Game/TrackGen/Materials/Drift/M_Drift_Desert_";
        // ParkingMode.center
        static readonly Vector3 Origin = new(-1200f, 300f, 2400f);
        const float RoadHalf = 5f;

        [MenuItem("Car Party/Maps/Parking/Build Map_Park_Arizona (drive-in)")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var definition = Highway();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);

            var go = new GameObject("Land");
            go.transform.position = Origin;
            var generator = go.AddComponent<TrackGenerator>();
            generator.Definition = definition;
            generator.BuildOnLoad = true;
            // the drift desert's road and sand
            Material From(string name) => AssetDatabase.LoadAssetAtPath<Material>(Desert + name + ".mat");
            var land = Copy("M_Park_Arizona_Land", From("Land"));
            generator.SetBandMaterial(BandType.Asphalt, From("Asphalt"));
            generator.SetBandMaterial(BandType.EdgeLine, From("EdgeLine"));
            generator.SetBandMaterial(BandType.Kerb, From("Kerb"));
            foreach (var band in new[] { BandType.Grass, BandType.Gravel, BandType.Runoff }) generator.SetBandMaterial(band, land);
            generator.TerrainMaterial = land;
            generator.SetBarrierMaterial(BarrierType.Concrete, From("Concrete"));
            generator.GrassTufts = System.Array.Empty<GameObject>();
            TrackGenMenu.FillMissingMaterials(generator);
            generator.Dressing = null;
            go.AddComponent<ParkCanyon>().Set(Outline(), Enumerable.Range(1, 3).Select(k => Row(k) - Band - Ramp).ToArray(), Mesas);
            var result = generator.Generate();
            var bad = Lot(result);

            Light(new GameObject("Atmosphere"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            return $"[ParkArizona] {result.length:0} m of road, {result.scatterCount} scattered, {result.milliseconds:0} ms" +
                   string.Concat(result.stageTimes.OrderByDescending(s => s.ms).Take(5).Select(s => $", {s.stage} {s.ms:0}")) +
                   string.Concat(result.issues.Select(i => $"\n  {i.severity}: {i.message}")) + string.Concat(bad.Select(b => "\n  " + b));
        }

        static void Light(GameObject go)
        {
            go.transform.position = Origin;
            // the sun nearly down beside the screen: long shadows up the lot, the sky burning behind the buttes, enough of it left to park by
            go.AddComponent<DriftAtmosphere>().Within(1300f).ClearToSky().Sky(SkyStyle.Dusk).Configure(new Vector3(13f, 38f, 0f), new Color(1f, 0.66f, 0.4f), 1.35f,
                new Color(0.93f, 0.56f, 0.42f), 0.0008f, new Color(0.2f, 0.24f, 0.56f), new Color(0.56f, 0.5f, 0.6f), new Color(0.82f, 0.6f, 0.52f), new Color(0.36f, 0.26f, 0.25f), 1f);
        }

        static Material Copy(string file, Material source)
        {
            string path = $"{Folder}/{file}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(source), path);
            else m.CopyPropertiesFromMaterial(source);
            EditorUtility.SetDirty(m);
            return m;
        }

        static ParkCanyon.Mesa Mesa(float x, float z, float halfX, float halfZ, float high, float yaw) => new() { at = new Vector2(x, z), half = new Vector2(halfX, halfZ), high = high, yaw = yaw };

        // the motel and the fuel stop either side of the lot: where, and which way their fronts look
        static readonly (float x, float z, float yaw) Inn = (-100f, 12f, 104f), Fuel = (92f, -8f, 206f);

        // two buttes and a needle either side of the screen, long tables beyond them and behind the diner
        static readonly ParkCanyon.Mesa[] Mesas =
        {
            Mesa(-150f, -300f, 40f, 32f, 84f, 14f), Mesa(-84f, -330f, 9f, 11f, 66f, 0f), Mesa(158f, -318f, 52f, 34f, 74f, -20f), Mesa(-330f, -300f, 96f, 46f, 52f, 12f), Mesa(330f, -330f, 90f, 40f, 58f, -8f),
            Mesa(20f, -430f, 120f, 40f, 62f, 4f), Mesa(-150f, 292f, 78f, 34f, 54f, -14f), Mesa(118f, 306f, 110f, 34f, 46f, 8f), Mesa(-10f, 330f, 26f, 22f, 68f, 0f), Mesa(-392f, 130f, 48f, 92f, 50f, 8f), Mesa(386f, 118f, 46f, 88f, 56f, -10f),
        };

        // the highway behind the screen, a little above the lot, so what drives by is seen past its sides
        static TrackDefinition Highway()
        {
            var definition = ParkRoad.Definition(Folder + "/Park_Arizona.asset", RoadHalf, "Drift_Desert",
                new(-430f, 9f, -168f), new(-330f, 6.5f, -112f), new(-210f, 3.6f, -70f), new(-90f, 1.6f, -50f), new(40f, 1.4f, -47f), new(160f, 2.4f, -58f), new(280f, 5.5f, -102f), new(400f, 10f, -186f));
            var land = definition.terrain;
            (land.margin, land.resolution, land.seed, land.amplitude, land.scale, land.heightOffset, land.erosion) = (420f, HeightmapResolution._1025, 20, 7f, 240f, 1f, 0.2f);
            (land.platform, land.blend, land.maxSlope) = (4f, 50f, 0.5f);
            // nothing grows in the lot or through what stands about it; the lot's heights are ParkCanyon's
            land.flatZones = new List<TerrainFlatZone>
            {
                new() { center = new Vector2(0f, 54f), size = new Vector2(76f, 134f), height = 0f, blend = 6f, sink = 0f },
                new() { center = new Vector2(38f, 48f), size = new Vector2(46f, 100f), height = 0f, blend = 6f, sink = 0f, yaw = 23.4f },
                new() { center = new Vector2(-38f, 48f), size = new Vector2(46f, 100f), height = 0f, blend = 6f, sink = 0f, yaw = -23.4f },
                new() { center = new Vector2(0f, -20f), size = new Vector2(74f, 40f), height = 0.4f, blend = 10f, sink = 0f },
                new() { center = new Vector2(Inn.x, Inn.z), size = new Vector2(78f, 34f), height = 2f, blend = 14f, sink = 0f, yaw = Inn.yaw },
                new() { center = new Vector2(Fuel.x, Fuel.z), size = new Vector2(46f, 34f), height = 2f, blend = 14f, sink = 0f, yaw = Fuel.yaw },
            };
            definition.biome = Scrub();
            EditorUtility.SetDirty(definition);
            return definition;
        }

        // the drift desert's saguaros, boulders and scrub, in prefabs of the park's own
        static TrackBiome Scrub()
        {
            const string path = Folder + "/Biome_Park_Arizona.asset";
            var source = AssetDatabase.LoadAssetAtPath<TrackBiome>("Assets/_Game/CombatGen/Themes/Military/Biome_Military.asset");
            var biome = ParkBolu.Asset<TrackBiome>(path);
            EditorUtility.CopySerialized(source, biome);
            biome.name = Path.GetFileNameWithoutExtension(path);
            (biome.grassDensity, biome.grassTexture) = (0, null);
            foreach (var r in biome.scatter)
            {
                r.prefab = ParkThings.Plant(r.prefab);
                r.keepOutOfSightlines = false;
                if (r.name.StartsWith("Boulder")) r.density *= 0.6f;
                if (r.name == "Saguaro") (r.density, r.spacing) = (0.55f, 17f);
            }
            biome.venue = new TrackVenue { enabled = false };
            EditorUtility.SetDirty(biome);
            return biome;
        }
    }
}
