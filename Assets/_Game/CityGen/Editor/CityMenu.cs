using System.Linq;
using CarParty.Cities.Game;
using CarParty.Dev;
using CarParty.EditorTools;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.Cities.EditorTools
{
    /// <summary>The city lab: the drive lab's car and panel in a generated city. Open it and press Play to drive.</summary>
    public static class CityMenu
    {
        const string Menu = "Car Party/City Generator/";
        const string DriveLab = "Assets/_Game/Scenes/Dev/DriveLab.unity", Lab = "Assets/_Game/Scenes/Dev/CityLab.unity";

        [MenuItem(Menu + "1. Open City Lab", priority = 50)]
        static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (System.IO.File.Exists(Lab)) EditorSceneManager.OpenScene(Lab);
            else BuildLab();
        }

        [MenuItem(Menu + "2. Next Seed", priority = 51)]
        static void Next() => Seed(1);

        [MenuItem(Menu + "3. Previous Seed", priority = 52)]
        static void Previous() => Seed(-1);

        static void Seed(int step)
        {
            var map = Object.FindAnyObjectByType<CityMap>();
            if (!map || !map.Definition || Application.isPlaying)
            {
                Debug.Log("[City] Open the city lab first (not in play mode).");
                return;
            }
            map.Definition.seed += step;
            EditorUtility.SetDirty(map.Definition);
            AssetDatabase.SaveAssetIfDirty(map.Definition);
            Report(map.Build());
        }

        [MenuItem(Menu + "Rebuild City Lab Scene", priority = 63)]
        static void Rebuild()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildLab();
        }

        static void Report(CityPlan plan) => Debug.Log($"[City] {plan.blocks.Count(b => !b.outside)} blocks played, {plan.roads.Count(r => !r.outside)} roads, " +
                                                       $"{plan.buildings.Count} buildings, plan {plan.milliseconds:0} ms, {plan.problems.Count} problems.");

        static void Sky(CityMap map) =>
            map.gameObject.AddComponent<DriftAtmosphere>().ClearToSky().Sky(SkyStyle.Day).Configure(new Vector3(47f, -35f, 0f), new Color(1f, 0.95f, 0.86f), 1.6f,
                new Color(0.74f, 0.86f, 0.95f), 0.0012f, new Color(0.45f, 0.7f, 0.95f), new Color(0.56f, 0.72f, 0.92f), new Color(0.82f, 0.82f, 0.78f), new Color(0.36f, 0.38f, 0.36f), 1f);

        public const string CopsScene = PrototypeBuilder.GeneratedCopsPrefix + "Kiyi";
        const string CopsPath = "Assets/_Game/Scenes/Maps/" + CopsScene + ".unity";

        /// <summary>The city as a Hırsız Polis map: a scene holding only its definition, on the mode's list and in the build. Its name is in the language tables ("map." + the scene).</summary>
        [MenuItem(Menu + "4. Put Shore City In Hırsız Polis", priority = 54)]
        static void Cops()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) PutInCops();
        }

        public static void PutInCops()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var go = new GameObject("City");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            // far from the Playground's own ground, as the other map scenes are
            go.transform.position = new Vector3(4000f, 0f, 4000f);
            var map = go.AddComponent<CityMap>();
            map.Definition = CityAssets.Shore();
            go.AddComponent<CityCops>().SetLootBag(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Props/LootBag.fbx"), PrototypeBuilder.CityPaletteMaterial());
            Sky(map);
            EditorSceneManager.SaveScene(scene, CopsPath);
            EditorSceneManager.CloseScene(scene, true);
            PrototypeBuilder.RegisterCopsMapsNow();
        }

        public static void BuildLab()
        {
            AssetDatabase.DeleteAsset(Lab);
            if (!AssetDatabase.CopyAsset(DriveLab, Lab)) throw new System.InvalidOperationException("Could not copy " + DriveLab);
            var scene = EditorSceneManager.OpenScene(Lab, OpenSceneMode.Single);
            var park = GameObject.Find("DriveLabPark");
            if (park) Object.DestroyImmediate(park);

            var map = new GameObject("City").AddComponent<CityMap>();
            // loaded only now: opening a scene lets go of assets nothing holds
            map.Definition = CityAssets.Shore();
            Sky(map);
            var plan = map.Build();

            var lab = Object.FindAnyObjectByType<DriveLab>();
            var so = new SerializedObject(lab);
            var spots = so.FindProperty("spots");
            var list = new (string name, Vector2 at, Vector2 towards)[]
            {
                ("Sahil yolu", new Vector2(-104f, -30f), new Vector2(-105f, 0f)),
                ("Moda Caddesi", new Vector2(-6f, -18f), new Vector2(-20f, -62f)),
                ("Dönel kavşak", new Vector2(80f, 94f), new Vector2(118f, 112f)),
                ("Sahil parkı", new Vector2(-147f, 149f), new Vector2(-176f, 150f)),
                ("Dere Caddesi", new Vector2(236f, -60f), new Vector2(226f, -118f)),
                ("Güney", new Vector2(95f, -182f), new Vector2(130f, -190f)),
            };
            spots.arraySize = list.Length;
            var parent = new GameObject("Spots").transform;
            for (int i = 0; i < list.Length; i++)
            {
                // onto the nearest road, on its right-hand side
                var road = plan.roads.Where(r => RoadSizes.Drivable(r.kind) && !r.outside).OrderBy(r => CityGeometry.Distance(list[i].at, r.line)).First();
                int k = Enumerable.Range(0, road.line.Count).OrderBy(n => Vector2.Distance(road.line[n], list[i].at)).First();
                k = Mathf.Clamp(k, 1, road.line.Count - 2);
                Vector2 dir = (road.line[k + 1] - road.line[k - 1]).normalized;
                if (Vector2.Dot(dir, list[i].towards - list[i].at) < 0f) dir = -dir;
                Vector2 at = road.line[k] - CityGeometry.Left(dir) * (road.Half * 0.5f);
                var spot = new GameObject($"Spot_{i + 1}").transform;
                spot.SetParent(parent, false);
                spot.SetPositionAndRotation(new Vector3(at.x, plan.Height(at) + 0.6f, at.y), Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y)));
                var item = spots.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("name").stringValue = list[i].name;
                item.FindPropertyRelative("at").objectReferenceValue = spot;
                item.FindPropertyRelative("speed").floatValue = 0f;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            var first = parent.GetChild(0);
            GameObject.Find("Player").transform.SetPositionAndRotation(first.position, first.rotation);
            GameObject.Find("Main Camera").transform.SetPositionAndRotation(first.position - first.forward * 9f + Vector3.up * 4f, first.rotation);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Report(plan);
        }
    }
}
