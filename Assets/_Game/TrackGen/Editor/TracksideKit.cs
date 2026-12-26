using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>Prefabs of Art/Trackside (ArtSource/Maps/_build/TracksideKit.py) and the dressing of each race and combat track.</summary>
    public static class TracksideKit
    {
        const string Folder = "Assets/_Game/Art/Trackside", DressingFolder = Folder + "/Dressing";
        const string PaletteMaterial = "Assets/_Game/Art/Arenas/Palette_Track.mat";
        const string Arenas = "Assets/_Game/Art/Arenas/";

        /// <summary>A kit model as a prefab: one renderer on the track palette, gone when it is a speck; its own shape as collider if cars reach it.</summary>
        static GameObject Kit(string model, bool solid = false, string from = null)
        {
            string source = from ?? $"{Folder}/{model}.fbx", path = $"{Folder}/Prefabs/{model}{(solid ? "_Solid" : "")}.prefab";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(source);
            var filter = asset ? asset.GetComponentInChildren<MeshFilter>(true) : null;
            if (!filter)
            {
                Debug.LogError($"[TracksideKit] no model at {source}.");
                return null;
            }
            Directory.CreateDirectory($"{Folder}/Prefabs");
            // DriftTeaKit's models have their pivot in the middle
            var mesh = filter.sharedMesh;
            var go = new GameObject(model);
            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            if (from != null) body.transform.localPosition = new Vector3(0f, -mesh.bounds.min.y, 0f);
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = body.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = Enumerable.Repeat(AssetDatabase.LoadAssetAtPath<Material>(PaletteMaterial), mesh.subMeshCount).ToArray();
            float size = mesh.bounds.size.magnitude;
            var group = go.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(size > 25f ? 0.004f : 0.011f, new Renderer[] { renderer }) });
            group.RecalculateBounds();
            if (solid) body.AddComponent<MeshCollider>().sharedMesh = mesh;
            foreach (var t in go.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.OccludeeStatic);
            var saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return saved;
        }

        static GameObject Tea(string part) => Kit("DriftTeaKit" + part, true, $"{Arenas}DriftTeaKit{part}.fbx");

        static DressingRule Rule(string name, DressingPlace place, float every, float near, float far, int most, params GameObject[] prefabs) =>
            new() { name = name, place = place, every = every, gap = new Vector2(near, far), most = most, prefabs = prefabs.Where(p => p).ToArray() };

        static DressingRule Rough(DressingRule rule, float unevenness, float turn = 25f)
        {
            rule.unevenness = unevenness;
            rule.turn = turn;
            return rule;
        }

        public static TrackDressing For(string key)
        {
            const DressingPlace any = DressingPlace.Anywhere, straight = DressingPlace.Straight, corner = DressingPlace.CornerOutside, start = DressingPlace.StartStraight;
            List<DressingRule> rules = key switch
            {
                "Race_Meadow" => new()
                {
                    Rule("Screen", start, 2000f, 3f, 8f, 1, Kit("TK_BigScreen")),
                    Rule("Paddock", start, 700f, 4f, 14f, 2, Kit("TK_Transporters"), Kit("TK_Tents")),
                    Rule("Tents", corner, 700f, 3f, 8f, 2, Kit("TK_Tents"), Kit("TK_Stalls")),
                    Rule("Crowd", corner, 240f, 0.8f, 1.6f, 7, Kit("TK_Crowd")),
                    Rule("Crowd", straight, 420f, 0.8f, 1.6f, 4, Kit("TK_Crowd")),
                    Rule("Service", any, 800f, 2f, 4f, 2, Kit("TK_Service")),
                    Rule("Marshals", any, 420f, 1.6f, 2.4f, 0, Kit("TK_MarshalTower"), Kit("TK_CameraTower")),
                    Rule("Camp", any, 260f, 5f, 20f, 0, Kit("TK_Campsite")),
                    Rule("Flags", any, 260f, 1f, 1.6f, 0, Kit("TK_Feathers")),
                    Rule("Bales", any, 300f, 1f, 3f, 0, Kit("TK_HayBales")),
                    Rough(Rule("Farm", any, 900f, 40f, 90f, 3, Kit("TK_Barn")), 2.2f, 60f),
                    Rough(Rule("Balloons", any, 600f, 25f, 70f, 4, Kit("TK_BalloonA"), Kit("TK_BalloonB")), 1.5f, 60f),
                    Rough(Rule("Turbines", any, 500f, 80f, 170f, 5, Kit("TK_WindTurbine")), 4f, 20f),
                },
                "Race_Valley" => new()
                {
                    Rule("Screen", start, 2000f, 3f, 8f, 1, Kit("TK_BigScreen")),
                    Rule("Paddock", start, 700f, 4f, 14f, 2, Kit("TK_Transporters"), Kit("TK_Stalls")),
                    Rule("Crowd", corner, 300f, 0.8f, 1.6f, 6, Kit("TK_Crowd")),
                    Rule("Service", any, 900f, 2f, 4f, 2, Kit("TK_Service")),
                    Rule("Marshals", any, 420f, 1.6f, 2.4f, 0, Kit("TK_MarshalTower"), Kit("TK_CameraTower")),
                    Rule("Camp", any, 330f, 4f, 18f, 0, Kit("TK_Campsite")),
                    Rule("Flags", any, 300f, 1f, 1.6f, 0, Kit("TK_Feathers")),
                    Rule("Logs", any, 260f, 2f, 8f, 0, Tea("Logs"), Kit("TK_HayBales")),
                    Rough(Rule("Chalets", any, 380f, 14f, 50f, 6, Kit("TK_Chalet")), 1.6f, 40f),
                    Rough(Rule("Balloons", any, 900f, 25f, 70f, 2, Kit("TK_BalloonB"), Kit("TK_BalloonA")), 1.5f, 60f),
                },
                "Race_Summit" => new()
                {
                    Rule("Paddock", start, 900f, 3f, 12f, 1, Kit("TK_Tents")),
                    Rule("Crowd", corner, 380f, 0.8f, 1.6f, 6, Kit("TK_Crowd")),
                    Rule("Marshals", any, 420f, 1.6f, 2.4f, 0, Kit("TK_CameraTower"), Kit("TK_MarshalTower")),
                    Rule("Camp", any, 450f, 3f, 16f, 0, Kit("TK_Campsite")),
                    Rule("Flags", any, 330f, 1f, 1.6f, 0, Kit("TK_Feathers")),
                    Rule("Logs", any, 300f, 2f, 8f, 0, Tea("Logs")),
                    Rough(Rule("Chalets", any, 330f, 8f, 50f, 8, Kit("TK_Chalet")), 2f, 40f),
                },
                "Race_Marina" => new()
                {
                    Rule("Screen", start, 2000f, 3f, 10f, 1, Kit("TK_BigScreen")),
                    Rule("Paddock", any, 700f, 4f, 16f, 3, Kit("TK_Tents"), Kit("TK_Transporters"), Kit("TK_Stalls")),
                    Rule("Crowd", any, 240f, 0.8f, 1.6f, 8, Kit("TK_Crowd")),
                    Rule("Service", any, 900f, 2f, 4f, 2, Kit("TK_Service")),
                    Rule("Marshals", any, 420f, 1.6f, 2.4f, 0, Kit("TK_MarshalTower"), Kit("TK_CameraTower")),
                    Rule("Flags", any, 200f, 1f, 1.6f, 0, Kit("TK_Feathers")),
                },
                "Combat_Meadow" => new()
                {
                    Rough(Rule("Farm", any, 700f, 22f, 60f, 5, Kit("TK_Barn", true)), 1.8f, 50f),
                    Rule("Bales", any, 170f, 3f, 12f, 0, Kit("TK_HayBales", true), Tea("Hay")),
                    Rule("Yard", any, 380f, 3f, 9f, 0, Tea("Logs"), Tea("CrateStack")),
                    Rough(Rule("Wrecks", any, 700f, 3f, 9f, 4, Kit("TK_WreckTruck", true)), 0.9f, 60f),
                    Rough(Rule("Turbines", any, 450f, 80f, 170f, 7, Kit("TK_WindTurbine")), 4f, 20f),
                },
                "Combat_Summit" => new()
                {
                    Rough(Rule("Chalets", any, 480f, 14f, 50f, 8, Kit("TK_Chalet", true)), 1.8f, 40f),
                    Rule("Logs", any, 220f, 3f, 10f, 0, Tea("Logs"), Kit("TK_FallenTrunk", true)),
                    Rough(Rule("Wrecks", any, 900f, 3f, 9f, 3, Kit("TK_WreckTruck", true)), 0.9f, 60f),
                },
                "Combat_Jungle" => new()
                {
                    Rough(Rule("Ruins", any, 330f, 6f, 24f, 0, Kit("TK_Ruin", true)), 1.2f, 30f),
                    Rough(Rule("Nests", any, 300f, 4f, 14f, 0, Kit("TK_Nest", true)), 0.8f, 180f),
                    Rough(Rule("Pens", straight, 330f, 3f, 6f, 0, Kit("TK_ParkFence", true)), 0.9f, 8f),
                    Rough(Rule("Trunks", any, 200f, 3f, 12f, 0, Kit("TK_FallenTrunk", true)), 0.9f, 40f),
                },
                "Combat_Military" => new()
                {
                    Rough(Rule("Buttes", any, 230f, 70f, 190f, 0, Kit("TK_Mesa")), 14f, 180f),
                    Rough(Rule("Arches", any, 600f, 10f, 40f, 6, Kit("TK_Arch", true)), 2f, 60f),
                    Rule("Camps", any, 600f, 5f, 16f, 6, Kit("TK_TentCamp", true)),
                    Rule("Posts", any, 330f, 3f, 6f, 0, Kit("TK_SandbagPost", true), Kit("TK_Watchtower", true)),
                    Rule("Dumps", any, 300f, 3f, 8f, 0, Kit("TK_Dump", true), Kit("TK_Hedgehogs", true)),
                    Rough(Rule("Wrecks", any, 420f, 3f, 10f, 0, Kit("TK_WreckTruck", true)), 0.9f, 60f),
                    Rough(Rule("Rocks", any, 120f, 4f, 18f, 0, Kit("TK_SandRocks", true)), 1.4f, 180f),
                },
                _ => null,
            };
            if (rules == null) return null;
            Directory.CreateDirectory(DressingFolder);
            string path = $"{DressingFolder}/Dressing_{key}.asset";
            var dressing = AssetDatabase.LoadAssetAtPath<TrackDressing>(path);
            if (!dressing)
            {
                dressing = ScriptableObject.CreateInstance<TrackDressing>();
                AssetDatabase.CreateAsset(dressing, path);
            }
            dressing.rules = rules;
            EditorUtility.SetDirty(dressing);
            return dressing;
        }

        /// <summary>The kit's import: no materials or animation of its own, readable only where a collider needs none of it.</summary>
        class Import : AssetPostprocessor
        {
            void OnPreprocessModel()
            {
                if (!assetPath.StartsWith(Folder)) return;
                var importer = (ModelImporter)assetImporter;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importCameras = importer.importLights = false;
                importer.meshCompression = ModelImporterMeshCompression.Off;
            }
        }
    }
}
