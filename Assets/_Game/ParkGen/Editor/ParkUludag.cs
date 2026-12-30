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
    /// PARK USTASI's Map_Park_Uludag: the hotels' car park on Uludağ on a clear morning after snow, two ploughed terraces under the chairlift. Same bays, starts,
    /// ramp, ice and solid shapes as Map_Park_Ski; the mountain, its road and its firs come from the race tracks' generator.
    /// </summary>
    public static partial class ParkUludag
    {
        public const string Scene = "Map_Park_Uludag";
        const string ScenePath = "Assets/_Game/Scenes/Maps/" + Scene + ".unity", Folder = "Assets/_Game/ParkGen/Uludag";
        // ParkingMode.center
        static readonly Vector3 Origin = new(-1200f, 300f, 2400f);
        const float RoadHalf = 5.2f;

        [MenuItem("Car Party/Maps/Parking/Build Map_Park_Uludag (ski resort)")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var definition = Road();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);

            var go = new GameObject("Land");
            go.transform.position = Origin;
            var generator = go.AddComponent<TrackGenerator>();
            generator.Definition = definition;
            generator.BuildOnLoad = true;
            RaceLook.Apply(generator, "Summit");
            TrackGenMenu.FillMissingMaterials(generator);
            generator.Dressing = null;
            // snow from the valley up, no grass through it
            var land = Copy("M_Park_Uludag_Land", generator.TerrainMaterial);
            land.SetFloat("_Snow", 1f);
            land.SetFloat("_SnowLine", 120f);
            // grey rock without the bands that turn to stripes far off
            land.SetFloat("_Strata", 0.15f);
            land.SetFloat("_Lichen", 0.1f);
            land.SetColor("_RockColor", new Color(0.56f, 0.58f, 0.63f));
            land.SetColor("_RockDark", new Color(0.27f, 0.29f, 0.35f));
            generator.TerrainMaterial = land;
            generator.SetBandMaterial(BandType.Grass, land);
            generator.SetBandMaterial(BandType.Gravel, land);
            generator.SetBandMaterial(BandType.Runoff, land);
            generator.GrassTufts = System.Array.Empty<GameObject>();
            definition.biome = Woods(definition.biome);
            var shaper = go.AddComponent<ParkShaper>();
            shaper.Set(new Vector2(LowerX + 0.8f, 52f), 0f, 5f, 0.5f, System.Array.Empty<ParkShaper.Tunnel>(), 165f);
            shaper.Terrace(-2f, Rise, LowerX - UpperX);
            shaper.Range(new Vector4(-105f, -80f, 230f, 210f), 0f, 330f, new Vector2(-0.42f, -0.62f), 0.72f);
            shaper.Valley(-392f, 250f, 170f);
            var result = generator.Generate();
            var bad = Lot(result);

            Light(new GameObject("Atmosphere"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            return $"[ParkUludag] {result.length:0} m of road, {result.scatterCount} scattered, {result.milliseconds:0} ms" +
                   string.Concat(result.stageTimes.OrderByDescending(s => s.ms).Take(5).Select(s => $", {s.stage} {s.ms:0}")) +
                   string.Concat(result.issues.Select(i => $"\n  {i.severity}: {i.message}")) + string.Concat(bad.Select(b => "\n  " + b));
        }

        static void Light(GameObject go)
        {
            go.transform.position = Origin;
            var light = MapSky.Alpine;
            // a low sun over the drivers' shoulders, on the hotel's front; the shade on the snow is blue
            go.AddComponent<DriftAtmosphere>().Within(1300f).ClearToSky().Sky(SkyStyle.Day).Configure(new Vector3(31f, -146f, 0f), new Color(1f, 0.93f, 0.82f), 1.25f,
                new Color(0.76f, 0.86f, 0.97f), 0.0008f, new Color(0.2f, 0.45f, 0.85f), light.ambientSky * 0.95f, light.ambientEquator * 0.95f, new Color(0.5f, 0.58f, 0.74f), 1f);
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

        // the mountain road past the lot's gate, coming up from the valley and going on to the upper hotels
        static TrackDefinition Road()
        {
            var definition = ParkRoad.Definition(Folder + "/Park_Uludag.asset", RoadHalf, "Race_Summit",
                new(-392f, -26f, 250f), new(-300f, -17f, 204f), new(-214f, -8f, 142f), new(-120f, -1.5f, 92f), new(-45f, 0f, 74f), new(45f, 0f, 74f), new(118f, 2.5f, 86f), new(200f, 9f, 140f), new(270f, 17f, 222f), new(352f, 27f, 300f));
            var land = definition.terrain;
            (land.margin, land.resolution, land.seed, land.amplitude, land.scale, land.heightOffset) = (420f, HeightmapResolution._1025, 23, 30f, 300f, 4f);
            (land.platform, land.blend, land.maxSlope) = (3f, 84f, 0.9f);
            land.flatZones = new List<TerrainFlatZone> { new() { center = new Vector2(0f, 6f), size = new Vector2(152f, 132f), height = 0f, blend = 40f, sink = 0.05f } };
            foreach (var h in Houses) land.flatZones.Add(new TerrainFlatZone { center = new Vector2(h.x, h.z), size = new Vector2(30f, 26f), height = 0f, blend = 16f, sink = 0f });
            // the piste under the lift
            land.flatZones.Add(new TerrainFlatZone { center = new Vector2(-100f, -43f), size = new Vector2(56f, 24f), height = 0f, blend = 20f, sink = 0f });
            // its own copy before the race look adds bushes to it
            definition.biome = Woods(definition.biome);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        // firs and pines under snow, bare rock between them, nothing green in leaf
        static TrackBiome Woods(TrackBiome source)
        {
            const string path = Folder + "/Biome_Park_Uludag.asset";
            var biome = ParkBolu.Asset<TrackBiome>(path);
            if (source != biome) EditorUtility.CopySerialized(source, biome);
            (biome.grassDensity, biome.grassTexture) = (0, null);
            biome.name = Path.GetFileNameWithoutExtension(path);
            biome.scatter = biome.scatter.Where(r => !r.name.StartsWith("Kit") && !r.name.Contains("Moss") && !r.name.Contains("small")).ToList();
            foreach (var r in biome.scatter)
            {
                if (source == biome) break;
                r.keepOutOfSightlines = false;
                if (r.name.StartsWith("Rock")) { r.density *= 0.35f; continue; }
                r.prefab = ParkThings.Snowed(r.prefab);
                (r.density, r.patchiness, r.minBeyondBarrier) = (0.85f, 0.42f, 9f);
            }
            EditorUtility.SetDirty(biome);
            return biome;
        }
    }
}
