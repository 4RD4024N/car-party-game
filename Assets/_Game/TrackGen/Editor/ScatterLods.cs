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

        internal static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += Run;
                return;
            }
            var tallest = new Dictionary<GameObject, (float tall, float scale)>();
            var levelled = new Dictionary<GameObject, (float tall, float scale)>();
            // the tea rows are laid by TeaTerraces, not by a biome's rule
            var all = new HashSet<GameObject> { AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Drift/TeaGenerated/Vegetation/TeaRow.prefab") };
            foreach (string guid in AssetDatabase.FindAssets("t:TrackBiome"))
            {
                var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(AssetDatabase.GUIDToAssetPath(guid));
                if (!biome || biome.scatter == null) continue;
                foreach (var rule in biome.scatter)
                {
                    if (rule == null || !rule.prefab) continue;
                    all.Add(rule.prefab);
                    var own = rule.prefab.GetComponent<LODGroup>();
                    // a model and its light copy (the pines, the rocks) get their distances; three levels or a theme's
                    // pictured plants (TreeLook, in a Trees folder) are set where they are made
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
            int faded = 0;
            foreach (var prefab in all)
                if (prefab && FadePrefab(prefab)) faded++;
            if (faded > 0) Debug.Log($"[TrackGen] {faded} scatter prefabs melt between their levels over distance.");
        }

        // the model as far as its shadow matters, its light copy (shadowless) out to where it is a speck, then nothing;
        // for the tallest the biomes plant: smaller ones (a pebble from the same rock) switch and go sooner, as they should
        const float TreeNear = 55f, TreeGone = 750f, RockShadowTall = 1f;

        // a switch is over at this share of the distance where it began: 55 m to 40 m
        const float FadeEnds = 0.72f;

        /// <summary>One level melts into the next over distance. The terrain does not play a timed fade on its trees (they jump
        /// from one level to the other in a frame), so the fade hangs on how far the tree is. True if anything changed.</summary>
        internal static bool Fade(LODGroup group)
        {
            var lods = group.GetLODs();
            bool changed = group.fadeMode != LODFadeMode.CrossFade || group.animateCrossFading;
            for (int i = 0; i < lods.Length; i++)
            {
                // the width is a share of the level's own span of heights
                float ends = lods[i].screenRelativeTransitionHeight, starts = i == 0 ? 1f : lods[i - 1].screenRelativeTransitionHeight;
                float width = Mathf.Clamp01(ends * (1f / FadeEnds - 1f) / Mathf.Max(1e-4f, starts - ends));
                if (Mathf.Abs(lods[i].fadeTransitionWidth - width) > 1e-4f) changed = true;
                lods[i].fadeTransitionWidth = width;
            }
            if (!changed) return false;
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = false;
            group.SetLODs(lods);
            return true;
        }

        static bool FadePrefab(GameObject prefab)
        {
            string path = AssetDatabase.GetAssetPath(prefab);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab") || PrefabUtility.IsPartOfImmutablePrefab(prefab)) return false;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (!root.TryGetComponent(out LODGroup group) || !Fade(group)) return false;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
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
