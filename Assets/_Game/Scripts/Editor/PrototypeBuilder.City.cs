using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    public static partial class PrototypeBuilder
    {
        const string CityFolder = Root + "/Art/City";
        const string CityPalettePath = CityFolder + "/city_palette.png";
        const string SumoModelPath = Root + "/Art/Arenas/SumoArenas.fbx";

        // kg per breakable type (BRK_<type>_nn); cars are ~800-1900 kg
        static readonly Dictionary<string, float> BreakableMass = new()
        {
            ["lamp"] = 120f, ["trafficlight"] = 150f, ["sign"] = 40f, ["hydrant"] = 70f, ["bench"] = 60f,
            ["trash"] = 25f, ["mailbox"] = 40f, ["bollard"] = 50f, ["phonebooth"] = 120f, ["fence"] = 30f,
            ["barrier"] = 25f, ["cone"] = 4f, ["tree_small"] = 80f, ["crate"] = 30f, ["planter"] = 60f,
            ["newsstand"] = 50f, ["rail"] = 25f, ["crossing_arm"] = 20f, ["piece"] = 30f, ["spraycan"] = 15f,
        };

        /// <summary>The Playground's Hırsız Polis mode, empty: every map hands it its starts, loot and hideout through MapLinks
        /// (the generated city's CityCops); the modelled city it was first built around is gone.</summary>
        static CopsAndRobbersMode AddCopsAndRobbers(GameObject systems)
        {
            var lootState = systems.AddComponent<LootState>();
            var none = System.Array.Empty<Transform>();
            return AddMode<CopsAndRobbersMode>(systems, none,
                ("copSpawns", none), ("robberSpawns", none), ("lootPoints", none), ("dropZones", none), ("respawnPoints", none),
                ("lootState", lootState), ("fallHeight", -5f), ("roundTimeLimit", 180f), ("policeCarModel", 0));
        }

        /// <summary>prefix rules: ROAD_/SOLID_ mesh colliders, COL_ invisible colliders, BLD_/DECO_/WATER_ visual only, BRK_ networked props, ROT_<deg/s>_ turning obstacles, MK_ markers</summary>
        static void SetupPrefixedObjects(GameObject root, Material material)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true).ToList())
            {
                if (t == root.transform) continue;
                var go = t.gameObject;
                foreach (var c in go.GetComponents<Collider>()) Object.DestroyImmediate(c);
                if (go.TryGetComponent(out Renderer renderer)) renderer.sharedMaterial = material;
                string name = go.name;

                if (name.StartsWith("ROAD_") || name.StartsWith("SOLID_"))
                {
                    AddMeshCollider(go);
                    MakeStatic(go);
                }
                else if (name.StartsWith("COL_"))
                {
                    AddMeshCollider(go);
                    if (renderer) Object.DestroyImmediate(renderer);
                    MakeStatic(go);
                }
                else if (name.StartsWith("BLD_") || name.StartsWith("DECO_") || name.StartsWith("WATER_"))
                {
                    MakeStatic(go);
                    // cloud shadows would blot the ground
                    if (renderer && name.Contains("cloud")) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (name.StartsWith("BRK_") && go.GetComponent<MeshFilter>())
                {
                    go.AddComponent<BoxCollider>();
                    AddBody(go, BreakableMass.TryGetValue(BreakableType(name), out float mass) ? mass : 40f);
                    MakeNetworked(go);
                }
                else if (name.StartsWith("ROT_"))
                {
                    // ROT_35_sweeper: 35 deg/s about the vertical through its origin
                    AddMeshCollider(go);
                    var body = go.AddComponent<Rigidbody>();
                    body.isKinematic = true;
                    var parts = name.Split('_');
                    float speed = parts.Length > 1 && float.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out float parsed) ? parsed : 30f;
                    go.AddComponent<CarParty.Modes.Rotator>().DegreesPerSecond = speed;
                }
                else if (name.StartsWith("MK_") && renderer)
                {
                    Object.DestroyImmediate(renderer);
                }
            }
        }

        static void AddMeshCollider(GameObject go)
        {
            if (!go.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) return;
            go.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        }

        static void MakeStatic(GameObject go) =>
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

        static void ConfigurePrefixedImport(string modelPath)
        {
            if (AssetImporter.GetAtPath(modelPath) is ModelImporter model)
            {
                bool changed = model.materialImportMode != ModelImporterMaterialImportMode.None || model.addCollider
                               || model.importAnimation || model.importCameras || model.importLights;
                model.materialImportMode = ModelImporterMaterialImportMode.None;
                model.addCollider = false;
                model.importAnimation = false;
                model.importCameras = false;
                model.importLights = false;
                model.animationType = ModelImporterAnimationType.None;
                if (changed) model.SaveAndReimport();
            }
            if (AssetImporter.GetAtPath(CityPalettePath) is TextureImporter palette)
            {
                bool changed = palette.filterMode != FilterMode.Point || palette.mipmapEnabled
                               || palette.textureCompression != TextureImporterCompression.Uncompressed;
                palette.filterMode = FilterMode.Point;
                palette.mipmapEnabled = false;
                palette.textureCompression = TextureImporterCompression.Uncompressed;
                palette.wrapMode = TextureWrapMode.Clamp;
                if (changed) palette.SaveAndReimport();
            }
        }


        public static void ReportArenas()
        {
            foreach (var map in FootballMaps) ReportPrefixedModel(FootballMapModel(map.theme));
            ReportPrefixedModel(SumoModelPath);
        }

        static void ReportPrefixedModel(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset)
            {
                Debug.LogError($"[CityReport] No model at {path}");
                return;
            }
            var all = asset.GetComponentsInChildren<Transform>(true).Where(t => t != asset.transform).ToList();
            string Prefix(string name) => name.Contains('_') ? name.Substring(0, name.IndexOf('_') + 1) : name;
            var lines = new List<string> { $"[CityReport] {path}: {all.Count} objects; root rot {asset.transform.localEulerAngles} scale {asset.transform.localScale}" };
            foreach (var group in all.GroupBy(t => Prefix(t.name)).OrderBy(g => g.Key))
            {
                int tris = group.Sum(t => t.TryGetComponent(out MeshFilter f) && f.sharedMesh ? f.sharedMesh.triangles.Length / 3 : 0);
                lines.Add($"  {group.Key}: {group.Count()} objects, {tris} tris");
            }
            var bounds = new Bounds();
            bool first = true;
            foreach (var r in asset.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            lines.Add($"  bounds {bounds.center:F1} size {bounds.size:F1}");
            var breakables = all.Where(t => t.name.StartsWith("BRK_"));
            lines.Add("  BRK types: " + string.Join(", ", breakables.GroupBy(t => BreakableType(t.name)).Select(g => $"{g.Key}×{g.Count()}")));
            lines.Add("  BRKSET: " + string.Join(", ", all.Where(t => t.name.StartsWith("BRKSET_")).Select(t => $"{t.name}({t.childCount})")));
            foreach (var t in all.Where(t => t.name.StartsWith("MK_") || t.name.StartsWith("ARENA_") || t.name.StartsWith("ROT_")).OrderBy(t => t.name))
                lines.Add($"  {t.name}: parent {t.parent.name} pos {t.position:F1} fwd {t.forward:F2} up {t.up:F2} scale {t.lossyScale:F1}");
            foreach (var t in all.Where(t => t.name.StartsWith("BRK_")).Take(6))
            {
                var r = t.GetComponent<Renderer>();
                lines.Add($"  sample {t.name}: pos {t.position:F2} parent {t.parent.name} bounds min {(r ? r.bounds.min : Vector3.zero):F2} max {(r ? r.bounds.max : Vector3.zero):F2}");
            }
            Debug.Log(string.Join("\n", lines));
        }

        /// <summary>"BRK_lamp_014" → "lamp", "BRK_tree_small_3" → "tree_small", "BRK_piece_2" → "piece".</summary>
        static string BreakableType(string name)
        {
            var parts = name.Split('_');
            int end = parts.Length;
            while (end > 2 && int.TryParse(parts[end - 1].Split('.')[0], out _)) end--;
            return string.Join("_", parts.Skip(1).Take(end - 1));
        }
    }
}
