using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen.EditorTools
{
    // terrain trees without a LODGroup are drawn whole out to treeDistance (1.5 km) and all cast shadows:
    // every biome's scatter prefab gets a cull-only LODGroup, and the small ones stop casting shadows; one with a light copy
    // of its own (pines, rocks) gets where it switches to it and where it goes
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
            var levelled = new Dictionary<GameObject, (float tall, float scale)>();
            foreach (string guid in AssetDatabase.FindAssets("t:TrackBiome"))
            {
                var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(AssetDatabase.GUIDToAssetPath(guid));
                if (!biome || biome.scatter == null) continue;
                foreach (var rule in biome.scatter)
                {
                    if (rule == null || !rule.prefab) continue;
                    var own = rule.prefab.GetComponent<LODGroup>();
                    // a model and its light copy (the pines, the rocks) get their distances; three levels or a theme's
                    // pictured plants (CombatGen TreeLook, in a Trees folder) are set where they are made
                    if (own && (own.lodCount > 2 || AssetDatabase.GetAssetPath(rule.prefab).Contains("/Trees/"))) continue;
                    float scale = Mathf.Max(rule.scale.x, rule.scale.y);
                    float tall = ScatterPlanner.Footprint.Of(rule.prefab).height * scale * Mathf.Max(1f, rule.heightVariation) * (1f - rule.bury);
                    var into = own && own.lodCount == 2 ? levelled : tallest;
                    into[rule.prefab] = into.TryGetValue(rule.prefab, out var had)
                        ? (Mathf.Max(had.tall, tall), Mathf.Max(had.scale, scale)) : (tall, scale);
                }
            }
            int done = 0;
            foreach (var pair in tallest)
                if (Cull(pair.Key, pair.Value.tall, pair.Value.scale)) done++;
            if (done > 0) Debug.Log($"[TrackGen] {done} scatter prefabs given a cull distance (small ones shadowless).");
            int levels = 0;
            foreach (var pair in levelled)
                if (Levels(pair.Key, pair.Value.tall, pair.Value.scale)) levels++;
            if (levels > 0) Debug.Log($"[TrackGen] {levels} two-level scatter prefabs given their switch and cull distances.");
        }

        // the model as far as its shadow matters, its light copy (shadowless) out to where it is a speck, then nothing;
        // for the tallest the biomes plant: smaller ones (a pebble from the same rock) switch and go sooner, as they should
        const float TreeNear = 110f, TreeGone = 750f, RockShadowTall = 1f;

        // terrain trees are no scene objects: Fx.LodFade's sweep never meets them, so the prefab itself asks to dither
        static void Fade(LODGroup group)
        {
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
        }

        static bool Levels(GameObject prefab, float tall, float scale)
        {
            string path = AssetDatabase.GetAssetPath(prefab);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab") || PrefabUtility.IsPartOfImmutablePrefab(prefab)) return false;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var group = root.GetComponent<LODGroup>();
                if (!group || group.lodCount != 2) return false;
                var lods = group.GetLODs();
                bool tree = tall >= TreeTall;
                float size = group.size * scale;
                // a rock is seen as far as it is big: a 2 m boulder to 200 m, a pebble kept for the near verge
                float nearM = tree ? TreeNear : Mathf.Clamp(tall * 20f, 10f, 50f), goneM = tree ? TreeGone : Mathf.Clamp(tall * 80f, 40f, 200f);
                float near = Mathf.Clamp(size * LodBias / (ViewHeight * nearM), 0.002f, 0.9f);
                float gone = Mathf.Min(near * 0.9f, Mathf.Clamp(size * LodBias / (ViewHeight * goneM), 0.001f, 0.5f));
                // a tree and a rock that sits on the ground keep their shadow near; a pebble's is lost in the grass
                bool shadows = tree || tall >= RockShadowTall;
                bool same = group.fadeMode == LODFadeMode.CrossFade && Mathf.Abs(lods[0].screenRelativeTransitionHeight - near) < 1e-5f && Mathf.Abs(lods[1].screenRelativeTransitionHeight - gone) < 1e-5f;
                foreach (var r in lods[0].renderers) if (r && (r.shadowCastingMode != ShadowCastingMode.Off) != shadows) same = false;
                foreach (var r in lods[1].renderers) if (r && r.shadowCastingMode != ShadowCastingMode.Off) same = false;
                if (same) return false;
                lods[0].screenRelativeTransitionHeight = near;
                lods[1].screenRelativeTransitionHeight = gone;
                foreach (var r in lods[0].renderers) if (r) r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                foreach (var r in lods[1].renderers) if (r) r.shadowCastingMode = ShadowCastingMode.Off;
                group.SetLODs(lods);
                Fade(group);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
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
                // a higher bias keeps things longer: the share at the far distance grows with it (FarLook.At)
                float cull = Mathf.Clamp(group.size * scale * LodBias / (ViewHeight * far), 0.001f, 0.2f);
                var lods = group.GetLODs();
                bool same = !added && group.fadeMode == LODFadeMode.CrossFade && lods.Length == 1 && Mathf.Abs(lods[0].screenRelativeTransitionHeight - cull) < 1e-5f;
                foreach (var r in renderers)
                    if ((r.shadowCastingMode != ShadowCastingMode.Off) != shadows) same = false;
                if (same) return false;
                foreach (var r in renderers) r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                group.SetLODs(new[] { new LOD(cull, renderers) });
                Fade(group);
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
