using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen.EditorTools
{
    // terrain trees without a LODGroup are drawn whole out to treeDistance (1.5 km) and all cast shadows:
    // every biome's scatter prefab gets a cull-only LODGroup, and the small ones stop casting shadows
    [InitializeOnLoad]
    static class ScatterLods
    {
        // gone by this far (m) at the default Detail (lodBias 2, 60 degree view)
        const float TreeFar = 1500f, BushFar = 350f, TuftFar = 150f, LodBias = 2f, ViewHeight = 1.155f;
        // tallest size the biomes plant it at (m)
        const float TreeTall = 4f, TuftTall = 1.2f, ShadowTall = 2f;

        static ScatterLods()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += Run;
        }

        static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += Run;
                return;
            }
            var tallest = new Dictionary<GameObject, (float tall, float scale)>();
            foreach (string guid in AssetDatabase.FindAssets("t:TrackBiome"))
            {
                var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(AssetDatabase.GUIDToAssetPath(guid));
                if (!biome || biome.scatter == null) continue;
                foreach (var rule in biome.scatter)
                {
                    if (rule == null || !rule.prefab) continue;
                    // ours have one level only; a prefab with its own LODs is left alone
                    var own = rule.prefab.GetComponent<LODGroup>();
                    if (own && own.lodCount != 1) continue;
                    float scale = Mathf.Max(rule.scale.x, rule.scale.y);
                    float tall = ScatterPlanner.Footprint.Of(rule.prefab).height * scale * Mathf.Max(1f, rule.heightVariation) * (1f - rule.bury);
                    tallest[rule.prefab] = tallest.TryGetValue(rule.prefab, out var had)
                        ? (Mathf.Max(had.tall, tall), Mathf.Max(had.scale, scale)) : (tall, scale);
                }
            }
            int done = 0;
            foreach (var pair in tallest)
                if (Cull(pair.Key, pair.Value.tall, pair.Value.scale)) done++;
            if (done > 0) Debug.Log($"[TrackGen] {done} scatter prefabs given a cull distance (small ones shadowless).");
        }

        static bool Cull(GameObject prefab, float tall, float scale)
        {
            string path = AssetDatabase.GetAssetPath(prefab);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab") || PrefabUtility.IsPartOfImmutablePrefab(prefab)) return false;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
                if (renderers.Length == 0) return false;
                bool shadows = tall >= ShadowTall;
                var group = root.GetComponent<LODGroup>();
                bool added = !group;
                if (added) group = root.AddComponent<LODGroup>();
                group.RecalculateBounds();
                // the group's size grows with the terrain's scale of the instance
                float far = tall >= TreeTall ? TreeFar : tall >= TuftTall ? BushFar : TuftFar;
                float cull = Mathf.Clamp(group.size * scale / (ViewHeight * far * LodBias), 0.001f, 0.2f);
                var lods = group.GetLODs();
                bool same = !added && lods.Length == 1 && Mathf.Abs(lods[0].screenRelativeTransitionHeight - cull) < 1e-5f;
                foreach (var r in renderers)
                    if ((r.shadowCastingMode != ShadowCastingMode.Off) != shadows) same = false;
                if (same) return false;
                foreach (var r in renderers) r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                group.SetLODs(new[] { new LOD(cull, renderers) });
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
