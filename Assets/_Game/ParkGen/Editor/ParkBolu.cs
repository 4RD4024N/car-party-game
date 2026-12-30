using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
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
    /// PARK USTASI's Map_Park_Bolu: a rest stop on the motorway over Bolu Dağı, in its pine woods in the golden hour. Same bays, starts, lane and solid
    /// shapes as Map_Park_Stop; the land, the motorway and the woods come from the race tracks' generator.
    /// </summary>
    public static partial class ParkBolu
    {
        public const string Scene = "Map_Park_Bolu";
        const string ScenePath = "Assets/_Game/Scenes/Maps/" + Scene + ".unity", Folder = "Assets/_Game/ParkGen/Bolu";
        const string DefinitionPath = Folder + "/Park_Bolu.asset", BiomePath = Folder + "/Biome_Park_Bolu.asset";
        // ParkingMode.center
        static readonly Vector3 Origin = new(-1200f, 300f, 2400f);
        const float LaneZ = -8f, RoadHalf = 10.5f;
        static readonly ParkShaper.Tunnel[] Tunnels = { new() { mouth = TunnelMouth, end = TunnelEnd, z = LaneZ }, new() { mouth = -TunnelMouth, end = -TunnelEnd, z = LaneZ } };

        [MenuItem("Car Party/Maps/Parking/Build Map_Park_Bolu (rest stop)")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var definition = Motorway();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);

            var go = new GameObject("Land");
            go.transform.position = Origin;
            var generator = go.AddComponent<TrackGenerator>();
            generator.Definition = definition;
            generator.BuildOnLoad = true;
            RaceLook.Apply(generator, "Valley");
            TrackGenMenu.FillMissingMaterials(generator);
            generator.Dressing = null;
            go.AddComponent<ParkShaper>().Set(new Vector2(84.7f, 54.7f), 12f, 7f, 0.42f, Tunnels, 34f);
            var result = generator.Generate();
            var bad = Lot(result);

            Light(new GameObject("Atmosphere"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            return $"[ParkBolu] {result.length:0} m of motorway, {result.scatterCount} scattered, {result.milliseconds:0} ms" +
                   string.Concat(result.stageTimes.OrderByDescending(s => s.ms).Take(4).Select(s => $", {s.stage} {s.ms:0}")) +
                   string.Concat(result.issues.Select(i => $"\n  {i.severity}: {i.message}")) + string.Concat(bad.Select(b => "\n  " + b));
        }

        static void Light(GameObject go)
        {
            go.transform.position = Origin;
            var light = MapSky.GoldenHour;
            go.AddComponent<DriftAtmosphere>().Within(1100f).ClearToSky().Sky(SkyStyle.GoldenHour).Configure(new Vector3(34f, -52f, 0f), light.sunColour, light.sunIntensity * 1.3f,
                light.fog, 0.0007f, light.zenith, light.ambientSky * 1.25f, light.ambientEquator * 1.2f, light.ambientGround * 1.25f, 1f);
        }

        // the motorway along the lot's south side, curving away into the woods at both ends
        static TrackDefinition Motorway()
        {
            var definition = Asset<TrackDefinition>(DefinitionPath);
            definition.closed = false;
            definition.controlPoints = new List<TrackControlPoint>();
            foreach (var (x, y, z) in new[] { (-365f, -7f, -290f), (-312f, -5.5f, -206f), (-230f, -4f, -146f), (-125f, -2f, -116f), (0f, -1f, -110f), (125f, 0f, -116f), (230f, 1.5f, -146f), (312f, 3.5f, -206f), (365f, 6f, -290f) })
                definition.controlPoints.Add(new TrackControlPoint { position = new Vector3(x, y, z), widthLeft = RoadHalf, widthRight = RoadHalf });
            definition.bands = new TrackBandSettings { kerbMinTurn = 180f, grassWidth = 2f, runoffMin = 1f, runoffMax = 1f, runoffPerSpeedSquared = 0f, asphaltRunoffAboveSpeed = 1000f };
            definition.barriers = new TrackBarrierSettings { concreteAroundStart = 0f, tyreWallMinRunoff = 1000f };
            definition.trackside = new TracksideSettings { enabled = false };
            definition.pit = new TrackPitSettings { enabled = false };
            definition.debris = new TrackDebrisSettings { enabled = false };
            var valley = AssetDatabase.LoadAssetAtPath<TrackDefinition>("Assets/_Game/TrackGen/Tracks/Race_Valley.asset");
            var land = JsonUtility.FromJson<TrackTerrainSettings>(JsonUtility.ToJson(valley.terrain));
            (land.margin, land.resolution, land.seed, land.amplitude, land.scale, land.heightOffset) = (300f, HeightmapResolution._513, 41, 46f, 330f, 16f);
            (land.platform, land.blend, land.maxSlope) = (3f, 70f, 0.55f);
            land.flatZones = new List<TerrainFlatZone> { new() { center = Vector2.zero, size = new Vector2(182f, 122f), height = 0f, blend = 60f, sink = 0.05f } };
            // nothing grows on the lane outside the lot, nor on the tunnels
            foreach (var t in Tunnels)
                land.flatZones.Add(new TerrainFlatZone { center = new Vector2((t.end + Mathf.Sign(t.end) * 84f) * 0.5f, t.z), size = new Vector2(Mathf.Abs(t.end) - 84f + 4f, 17f), height = 0f, blend = 2f, sink = 0.05f });
            definition.terrain = land;
            definition.biome = Woods(valley.biome);
            definition.circuit = null;
            // no race here: only so the generator has nothing to say about its gates
            (definition.race.minGateSpacing, definition.race.maxGateSpacing) = (60f, 220f);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        // the pine hills' own woods, coming closer to the lot and thicker
        static TrackBiome Woods(TrackBiome source)
        {
            var biome = Asset<TrackBiome>(BiomePath);
            EditorUtility.CopySerialized(source, biome);
            biome.name = Path.GetFileNameWithoutExtension(BiomePath);
            foreach (var rule in biome.scatter)
            {
                rule.keepOutOfSightlines = false;
                bool broad = rule.name.StartsWith("Kit");
                if (!broad && !rule.name.StartsWith("Pine") && !rule.name.StartsWith("Spruce")) continue;
                (rule.spacing, rule.density, rule.patchiness) = broad ? (rule.spacing, 0.3f, 0.5f) : (rule.spacing * 0.8f, 1f, 0.36f);
            }
            EditorUtility.SetDirty(biome);
            return biome;
        }

        internal static T Asset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
