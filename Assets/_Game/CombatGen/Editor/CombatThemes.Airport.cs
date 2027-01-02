using System.Linq;
using CarParty.CombatGen.Game;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using CarParty.TrackGen.Game.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.CombatGen.EditorTools
{
    // Havalimanı Geçidi: the drift airport's terminal, runways, aircraft and dusk round a level combat lap; its jumps and ramps are the only heights
    public static partial class CombatThemes
    {
        const int AirportSeed = 74;
        const string DriftMaterials = "Assets/_Game/TrackGen/Materials/Drift/M_Drift_Airport_";

        [MenuItem("Car Party/Combat Generator/Theme Maps/Airport (Havalimanı Geçidi)")]
        public static void Airport()
        {
            const string key = "Airport";
            Folder(key);
            var boxes = new[] { "Blue", "Orange", "Green", "Grey" }.Select(c => Model(Party + "BombContainer" + c + ".fbx")).ToArray();
            var skin = Skin(key,
                (CombatRoles.Cover, true, new[] { boxes[0], Model("Assets/_Game/Art/Drift/Prefabs/Individual/ConcreteBarrier.prefab"), boxes[1], boxes[3] }),
                (CombatRoles.ChokeGate, true, boxes));
            var style = Style(key, RoadSurfaceMode.Asphalt, CombatGenMenu.WornAsphalt("Light"), CombatGenMenu.DirtRoad(), CombatGenMenu.Shoulder(), 0f, 0f, 0.02f, 0.8f);
            var recipe = Recipe(key, new[]
            {
                ("combat-zone", 130f, 170f, true), ("crest-jump", 0f, 0f, true), ("chokepoint", 40f, 70f, true), ("ramp", 0f, 0f, true),
                ("combat-zone", 120f, 160f, true), ("crest-jump", 0f, 0f, true), ("chokepoint", 40f, 70f, true), ("combat-zone", 110f, 150f, true),
                ("ramp", 0f, 0f, false), ("crest-jump", 0f, 0f, false),
            });
            Map(key, "Havalimanı Geçidi", AirportLand(), skin, style, recipe, BridgeLook.Valley, null, 0,
                terrain: (7f, 420f, 34f, 1.5f), hills: (0f, 0f),
                // the drift airport's own evening: the sun just down, rose low in the sky, every lamp on
                light: (new Vector3(11f, 58f, 0f), new Color(1f, 0.62f, 0.46f), 0.72f, new Color(0.6f, 0.47f, 0.5f), 0.0009f,
                    new Color(0.28f, 0.36f, 0.56f), new Color(0.36f, 0.44f, 0.62f), new Color(0.56f, 0.5f, 0.52f), new Color(0.25f, 0.26f, 0.32f), 1f),
                place: d =>
                {
                    d.seed = AirportSeed;
                    d.atmosphere.skyStyle = (int)CarParty.Fx.SkyStyle.Dusk;
                    d.terrain.margin = 300f;
                    d.terrain.flatZones = RaceBiomes.CombatZones();
                });
            CombatLook.Apply(key);
            Furnish();
        }

        /// <summary>The airport's ground and what stands on it, into the map's scene.</summary>
        static void Furnish()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Maps/Map_Combat_Gen_Airport.unity", OpenSceneMode.Single);
            var generator = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<CombatTrackGenerator>(true)).First(g => g);
            var lap = CombatPlan.Make(generator.Definition);
            RaceBiomes.CombatGround(generator.gameObject, lap.samples, lap.sections);
            if (!generator.GetComponent<CombatAirfield>()) generator.gameObject.AddComponent<CombatAirfield>();
            var build = generator.Generate();
            RaceBiomes.CombatDress(scene, generator.gameObject, build.terrain, build.plan.samples, build.plan.sections, Themes + "/Airport/Props_Airport.asset");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
        }

        /// <summary>The airport's mown grass and trees, a little nearer the road than where wings pass; its city and stands stay with the circuits.</summary>
        static TrackBiome AirportLand()
        {
            var from = AssetDatabase.LoadAssetAtPath<TrackBiome>("Assets/_Game/TrackGen/Biomes/Biome_Airport.asset");
            var biome = Biome("Airport", from.terrainLayers, from.grassHealthy, from.grassDry, from.grassDensity, from.grassPatchiness,
                from.scatter.Where(r => r.prefab).Select(r =>
                {
                    var rule = JsonUtility.FromJson<ScatterRule>(JsonUtility.ToJson(r));
                    rule.prefab = r.prefab;
                    rule.density *= 0.5f;
                    return rule;
                }).ToArray());
            return biome;
        }
    }
}
