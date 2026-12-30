using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using CarParty.TrackGen.Game;
using CarParty.TrackGen.Game.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.ParkGen.EditorTools
{
    /// <summary>
    /// PARK USTASI's Map_Park_Antalya: the car park before Antalya's international terminal on a clear morning, aircraft on the apron either side of it, a palm
    /// boulevard behind, the mountains across the plain. Same bays, starts, gates and solid shapes as Map_Park_Airport.
    /// </summary>
    public static partial class ParkAntalya
    {
        public const string Scene = "Map_Park_Antalya";
        const string ScenePath = "Assets/_Game/Scenes/Maps/" + Scene + ".unity", Folder = "Assets/_Game/ParkGen/Antalya";
        const string KitMaterials = "Assets/_Game/TrackGen/Biomes/GulfNight/Materials/", DriftMaterials = "Assets/_Game/TrackGen/Materials/Drift/";
        // ParkingMode.center
        static readonly Vector3 Origin = new(-1200f, 300f, 2400f);
        const float RoadHalf = 10.5f, RunwayZ = -236f, TaxiZ = -188f, ApronZ = -166f;

        [MenuItem("Car Party/Maps/Parking/Build Map_Park_Antalya (airport)")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var definition = Boulevard();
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
            shaper.Set(new Vector2(HalfX, SouthZ), Cut, 9f, 0.6f, System.Array.Empty<ParkShaper.Tunnel>(), 185f);
            shaper.Range(new Vector4(-430f, -285f, 430f, 270f), 45f, 300f, new Vector2(-0.8f, -0.25f), 0.85f);
            Airfield(go.AddComponent<AirfieldGround>());
            var result = generator.Generate();
            var bad = Lot(result);

            Light(new GameObject("Atmosphere"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            return $"[ParkAntalya] {result.length:0} m of road, {result.scatterCount} scattered, {result.milliseconds:0} ms" +
                   string.Concat(result.stageTimes.OrderByDescending(s => s.ms).Take(5).Select(s => $", {s.stage} {s.ms:0}")) +
                   string.Concat(result.issues.Select(i => $"\n  {i.severity}: {i.message}")) + string.Concat(bad.Select(b => "\n  " + b));
        }

        static void Light(GameObject go)
        {
            go.transform.position = Origin;
            var light = MapSky.Alpine;
            // the morning sun on the terminal's front, over the lot's shoulder
            go.AddComponent<DriftAtmosphere>().Within(1300f).ClearToSky().Sky(SkyStyle.Day).Configure(new Vector3(43f, 214f, 0f), new Color(1f, 0.955f, 0.87f), 1.5f,
                new Color(0.76f, 0.86f, 0.94f), 0.0008f, light.zenith, light.ambientSky, light.ambientEquator, light.ambientGround * 1.15f, 1f);
        }

        // sun-dried grass and pale limestone in the meadow's own shader
        static Material Land(Material source)
        {
            const string path = Folder + "/M_Park_Antalya_Land.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(source), path);
            else m.CopyPropertiesFromMaterial(source);
            void Set(string name, string hex)
            {
                if (m.HasProperty(name) && ColorUtility.TryParseHtmlString("#" + hex, out var c)) m.SetColor(name, c);
            }
            Set("_GrassLush", "8A9348");
            Set("_GrassDry", "C2AE6C");
            Set("_GrassDark", "6C7A3E");
            Set("_RockColor", "B9B0A0");
            Set("_RockDark", "857D72");
            EditorUtility.SetDirty(m);
            return m;
        }

        // the boulevard past the car park
        static TrackDefinition Boulevard()
        {
            var definition = ParkRoad.Definition(Folder + "/Park_Antalya.asset", RoadHalf, "Race_Meadow", new(-418f, 2f, 330f), new(-404f, 1.5f, 210f), new(-318f, 0.6f, 130f), new(-170f, 0f, 102f), new(0f, 0f, 97f),
                new(170f, 0f, 102f), new(318f, 0.6f, 130f), new(404f, 1.5f, 210f), new(418f, 2f, 330f));
            var land = definition.terrain;
            (land.margin, land.resolution, land.seed, land.amplitude, land.scale, land.heightOffset, land.erosion) = (560f, HeightmapResolution._1025, 23, 5f, 260f, 0.3f, 0f);
            (land.platform, land.blend, land.maxSlope) = (4f, 40f, 0.8f);
            TerrainFlatZone Zone(float x0, float x1, float z0, float z1, float blend) =>
                new() { center = new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f), size = new Vector2(x1 - x0, z1 - z0), height = 0f, blend = blend, sink = 0.05f };
            land.flatZones.Add(Zone(-104f, 104f, -104f, 72f, 30f));
            // the way in from the boulevard; where houses stand
            land.flatZones.Add(Zone(-168f, -88f, 14f, 90f, 10f));
            land.flatZones.Add(Zone(-216f, 216f, 108f, 186f, 20f));
            foreach (var slab in Slabs) land.flatZones.Add(AirfieldGround.Zone(slab, 24f));
            definition.biome = Country(definition.biome);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        // the coast's own trees: umbrella pines and cypresses in loose groves, scrub, stones
        static TrackBiome Country(TrackBiome source)
        {
            const string path = Folder + "/Biome_Park_Antalya.asset";
            var biome = ParkBolu.Asset<TrackBiome>(path);
            EditorUtility.CopySerialized(source, biome);
            biome.name = Path.GetFileNameWithoutExtension(path);
            var rocks = biome.scatter.Where(r => r.name.StartsWith("Rock") && !r.name.Contains("Moss")).ToList();
            foreach (var r in rocks) (r.density, r.minBeyondBarrier) = (r.density * 0.45f, 14f);
            var pines = biome.scatter.Where(r => r.name.StartsWith("Pine")).ToList();
            foreach (var r in pines) (r.spacing, r.density, r.patchiness, r.minBeyondBarrier, r.keepOutOfSightlines) = (11f, 0.4f, 0.42f, 34f, false);
            ScatterRule Rule(string name, Vector2 scale, float spacing, float density, float patch, float beyond) => new()
            {
                name = name, prefab = ParkThings.Plant(name), scale = scale, spacing = spacing, density = density, patchiness = patch, minBeyondBarrier = beyond,
                keepOutOfSightlines = false, maxSlope = 34f, maxRock = 0.35f,
            };
            biome.scatter = new List<ScatterRule>
            {
                Rule("StreetTree_Umbrella", new Vector2(0.95f, 1.5f), 12f, 0.5f, 0.44f, 8f), Rule("StreetTree_Tall", new Vector2(0.9f, 1.4f), 9f, 0.3f, 0.5f, 8f),
                Rule("Bush_Round", new Vector2(0.8f, 1.5f), 5f, 0.35f, 0.4f, 5f), Rule("Bush_Flowering", new Vector2(0.8f, 1.3f), 6f, 0.25f, 0.4f, 4f),
            };
            biome.scatter.AddRange(pines);
            biome.scatter.AddRange(rocks);
            biome.grassHealthy = new Color(0.55f, 0.62f, 0.3f);
            biome.grassDry = new Color(0.72f, 0.66f, 0.38f);
            EditorUtility.SetDirty(biome);
            return biome;
        }

        // ---------- the airfield ----------

        static AirfieldGround.Slab Slab(float x0, float x1, float z0, float z1, bool asphalt = false) => new()
        {
            centre = new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f), size = new Vector2(x1 - x0, z1 - z0), height = 0f, asphalt = asphalt,
        };

        static readonly AirfieldGround.Slab[] Slabs =
        {
            Slab(-232f, 232f, ApronZ, -100f), Slab(100f, 232f, -100f, -24f), Slab(-232f, -100f, -100f, -24f),
            Slab(-560f, 560f, TaxiZ - 10f, TaxiZ + 10f, true), Slab(-560f, 560f, RunwayZ - 24f, RunwayZ + 24f, true),
            Slab(-200f, -176f, TaxiZ + 10f, ApronZ, true), Slab(176f, 200f, TaxiZ + 10f, ApronZ, true), Slab(-560f, -536f, RunwayZ + 24f, TaxiZ - 10f, true), Slab(536f, 560f, RunwayZ + 24f, TaxiZ - 10f, true),
        };

        // nose to the terminal behind it, on the open stands either side
        static readonly (float x, float z, float yaw, string plane)[] Planes =
        {
            (124f, -66f, -14f, "GV_AirlinerB"), (176f, -70f, -14f, "GV_AirlinerA"), (-124f, -66f, 14f, "GV_AirlinerC"), (-176f, -70f, 14f, "GV_AirlinerB"),
            (-48f, -128f, 0f, "GV_AirlinerA"), (4f, -128f, 0f, "GV_AirlinerC"), (152f, -132f, 0f, "GV_AirlinerC"), (-152f, -132f, 0f, "GV_AirlinerA"),
        };

        static void Airfield(AirfieldGround ground)
        {
            Color white = new(0.92f, 0.92f, 0.9f), yellow = new(0.98f, 0.74f, 0.1f), red = new(0.85f, 0.16f, 0.12f);
            var strokes = new List<AirfieldGround.Stroke>();
            void Line(float x0, float z0, float x1, float z1, float width, Color colour) =>
                strokes.Add(new AirfieldGround.Stroke { from = new Vector2(x0, z0), to = new Vector2(x1, z1), width = width, height = 0f, colour = colour });
            foreach (float s in new[] { -1f, 1f })
            {
                Line(-550f, RunwayZ + s * 21f, 550f, RunwayZ + s * 21f, 0.9f, white);
                for (float o = 2.2f; o < 19f; o += 3.6f)
                    foreach (float t in new[] { -1f, 1f }) Line(s * 540f, RunwayZ + t * o, s * 512f, RunwayZ + t * o, 1.8f, white);
            }
            for (float x = -480f; x < 480f; x += 50f) Line(x, RunwayZ, x + 30f, RunwayZ, 0.9f, white);
            Line(-548f, TaxiZ, 548f, TaxiZ, 0.4f, yellow);
            foreach (float x in new[] { -188f, 188f }) Line(x, TaxiZ, x, -152f, 0.4f, yellow);
            Line(-224f, -156f, 224f, -156f, 0.4f, yellow);
            foreach (var (x, z, yaw, _) in Planes)
            {
                Vector2 ahead = new(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)), side = new(ahead.y, -ahead.x), at = new(x, z);
                Vector2 a = at - ahead * 22f, b = at + ahead * 15f;
                Line(a.x, a.y, b.x, b.y, 0.4f, yellow);
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector2 c = at + side * (s * 20.5f) - ahead * 20f, d = at + side * (s * 20.5f) + ahead * 20f;
                    Line(c.x, c.y, d.x, d.y, 0.25f, red);
                }
                Vector2 e = b - side * 2.5f, f = b + side * 2.5f;
                Line(e.x, e.y, f.x, f.y, 0.5f, white);
            }
            Material Own(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);
            ground.Set(Slabs.ToList(), strokes, new List<AirfieldGround.Lamp>(), Own(DriftMaterials + "M_Drift_Airport_Apron.mat"), Own(DriftMaterials + "M_Drift_Airport_Runway.mat"),
                new Material[0], Own(KitMaterials + "GV_Housing.mat"));
        }
    }
}
