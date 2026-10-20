using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CarParty.EditorTools
{
    public static partial class PrototypeBuilder
    {
        const string DynoLightingSettingsPath = MapsFolder + "/DynoLightingSettings.lighting";
        const string DynoBakeReportFolder = "output/validation/dyno-lighting";

        [MenuItem("Car Party/Dyno/Enable Shadows and Bake Lighting", priority = 20)]
        public static void BakeDynoLighting()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
            {
                Debug.LogWarning("[CarParty] Stop play or wait for the current bake first.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(DynoMapPath, OpenSceneMode.Single);
            var hall = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DynoHallView>(true)).Single();
            if (hall.IsModular)
            {
                Debug.LogWarning("[CarParty] This workshop changes layout at runtime and uses realtime lighting. The legacy fixed-hall bake does not apply.");
                return;
            }
            Directory.CreateDirectory(DynoBakeReportFolder);
            if (!File.Exists(DynoBakeReportFolder + "/before.png")) CaptureDynoLighting(hall, "before");

            // UV0 carries the colour palette; generate independent non-overlapping lightmap UVs in UV1.
            var staticRenderers = hall.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.enabled && !IsDynoAnimated(r, hall)).ToArray();
            var modelPaths = staticRenderers.Select(r => r.GetComponent<MeshFilter>())
                .Where(f => f && f.sharedMesh).Select(f => AssetDatabase.GetAssetPath(f.sharedMesh))
                .Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).Distinct().ToArray();
            foreach (string path in modelPaths)
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                if (importer.generateSecondaryUV) continue;
                importer.generateSecondaryUV = true;
                importer.secondaryUVMinLightmapResolution = 12f;
                importer.secondaryUVMinObjectScale = 0.1f;
                importer.SaveAndReimport();
            }

            foreach (var renderer in hall.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool animated = IsDynoAnimated(renderer, hall);
                bool text = renderer.GetComponent<TextMesh>();
                renderer.shadowCastingMode = text ? ShadowCastingMode.Off : ShadowCastingMode.On;
                renderer.receiveShadows = !text;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                var flags = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
                flags &= ~(StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
                if (renderer.enabled && !animated)
                    flags |= StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic;
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags);
                renderer.receiveGI = !animated && renderer.enabled ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
                renderer.scaleInLightmap = renderer.name.Contains("Truss") ? 0.35f : 1f;
                if (PrefabUtility.IsPartOfPrefabInstance(renderer))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.gameObject);
                }
            }

            // Existing workshop lights remain the two realtime shadow sources. Indirect bounce is baked.
            foreach (var light in hall.GetComponentsInChildren<Light>(true))
            {
                light.lightmapBakeType = LightmapBakeType.Mixed;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.85f;
                light.shadowBias = 0.035f;
                light.shadowNormalBias = 0.15f;
                light.shadowNearPlane = 0.2f;
                light.shadowResolution = LightShadowResolution.High;
                light.intensity = 12f;
                light.bounceIntensity = 1f;
                EditorUtility.SetDirty(light);
            }

            // Broad baked ceiling fixtures keep the enclosed room readable after its roof starts casting shadows.
            var rig = hall.transform.Find("BakedLighting");
            if (!rig)
            {
                rig = new GameObject("BakedLighting").transform;
                rig.SetParent(hall.transform, false);
            }
            for (int i = 0; i < 4; i++)
            {
                string name = $"CeilingArea_{i + 1}";
                var node = rig.Find(name);
                if (!node) { node = new GameObject(name).transform; node.SetParent(rig, false); }
                node.localPosition = new Vector3(i % 2 == 0 ? -11f : 11f, 10.8f, i < 2 ? -7f : 6f);
                node.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var light = node.GetComponent<Light>();
                if (!light) light = node.gameObject.AddComponent<Light>();
                light.type = LightType.Rectangle;
                light.areaSize = new Vector2(8f, 4f);
                light.color = new Color(1f, 0.94f, 0.82f);
                light.intensity = 6f;
                light.range = 32f;
                light.lightmapBakeType = LightmapBakeType.Baked;
                light.shadows = LightShadows.Soft;
                light.bounceIntensity = 1f;
            }

            var probeNode = rig.Find("CarLightProbes");
            if (!probeNode) { probeNode = new GameObject("CarLightProbes").transform; probeNode.SetParent(rig, false); }
            var group = probeNode.GetComponent<LightProbeGroup>();
            if (!group) group = probeNode.gameObject.AddComponent<LightProbeGroup>();
            var positions = new List<Vector3>();
            for (int x = -20; x <= 20; x += 4)
            for (int z = -18; z <= 6; z += 6)
            foreach (float y in new[] { 0.75f, 2f, 5f, 10f }) positions.Add(new Vector3(x, y, z));
            group.probePositions = positions.ToArray();

            var reflectionNode = rig.Find("GarageReflection");
            if (!reflectionNode) { reflectionNode = new GameObject("GarageReflection").transform; reflectionNode.SetParent(rig, false); }
            reflectionNode.localPosition = new Vector3(0f, 5f, -3f);
            var reflection = reflectionNode.GetComponent<ReflectionProbe>();
            if (!reflection) reflection = reflectionNode.gameObject.AddComponent<ReflectionProbe>();
            reflection.mode = ReflectionProbeMode.Baked;
            reflection.resolution = 256;
            reflection.size = new Vector3(49f, 13f, 35f);
            reflection.center = new Vector3(0f, 1f, -2f);
            reflection.boxProjection = true;
            reflection.blendDistance = 2f;
            reflection.hdr = true;

            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(DynoLightingSettingsPath);
            if (!settings)
            {
                settings = new LightingSettings { name = "DynoLightingSettings" };
                AssetDatabase.CreateAsset(settings, DynoLightingSettingsPath);
            }
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.directionalityMode = LightmapsMode.CombinedDirectional;
            settings.lightmapResolution = 12f;
            settings.lightmapMaxSize = 2048;
            settings.lightmapPadding = 4;
            settings.directSampleCount = 64;
            settings.indirectSampleCount = 256;
            settings.environmentSampleCount = 128;
            settings.maxBounces = 3;
            settings.ao = true;
            settings.aoMaxDistance = 0.6f;
            settings.aoExponentIndirect = 0.7f;
            settings.aoExponentDirect = 0f;
            settings.filteringMode = LightingSettings.FilterMode.Auto;
            Lightmapping.lightingSettings = settings;
            Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand;
            // Match the persistent game's ambient palette while baking this map on its own.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.44f, 0.72f, 1f);
            RenderSettings.ambientEquatorColor = new Color(1f, 0.91f, 0.8f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.40f, 0.62f);
            EditorUtility.SetDirty(settings);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Lightmapping.bakeCompleted -= OnDynoBakeCompleted;
            Lightmapping.bakeCompleted += OnDynoBakeCompleted;
            if (!Lightmapping.BakeAsync())
            {
                Lightmapping.bakeCompleted -= OnDynoBakeCompleted;
                throw new InvalidOperationException("Unity could not start the Dyno lighting bake.");
            }
            Debug.Log($"[CarParty] Dyno bake started: {staticRenderers.Length} static renderers, {positions.Count} probes; stations remain dynamic.");
        }

        static bool IsDynoAnimated(MeshRenderer renderer, DynoHallView hall) =>
            renderer.GetComponentInParent<DynoBayView>() || renderer.GetComponent<TextMesh>() ||
            renderer.transform == hall.TimerFill || renderer.name.StartsWith("Qte") ||
            hall.Dividers.Contains(renderer.transform);

        static void OnDynoBakeCompleted()
        {
            Lightmapping.bakeCompleted -= OnDynoBakeCompleted;
            EditorApplication.delayCall += SaveDynoBake;
        }

        static void SaveDynoBake()
        {
            var scene = SceneManager.GetSceneByPath(DynoMapPath);
            if (!scene.IsValid() || !scene.isLoaded) return;
            SceneManager.SetActiveScene(scene);
            var hall = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DynoHallView>(true)).Single();
            var maps = LightmapSettings.lightmaps;
            var data = Lightmapping.lightingDataAsset;
            if (!data || maps.Length == 0)
            {
                Debug.LogError("[CarParty] Dyno bake ended without lightmaps; inspect the Lighting window.");
                return;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            string report = $"Completed {DateTime.UtcNow:O}\nLighting data: {AssetDatabase.GetAssetPath(data)}\n" +
                $"Lightmaps: {maps.Length}\nProbes: {LightmapSettings.lightProbes?.count ?? 0}\n" +
                string.Join("\n", maps.Select(m => AssetDatabase.GetAssetPath(m.lightmapColor)));
            Directory.CreateDirectory(DynoBakeReportFolder);
            File.WriteAllText(DynoBakeReportFolder + "/bake-report.txt", report);
            CaptureDynoLighting(hall, "after");
            Debug.Log("[CarParty] Dyno bake saved. " + report);
        }

        static void CaptureDynoLighting(DynoHallView hall, string name)
        {
            var go = new GameObject("DynoLightingPreview") { hideFlags = HideFlags.HideAndDontSave };
            var camera = go.AddComponent<Camera>();
            camera.transform.position = hall.transform.position + new Vector3(0f, 5.5f, -21f);
            camera.transform.rotation = Quaternion.LookRotation(hall.transform.position + new Vector3(0f, 5.15f, 8.2f) - camera.transform.position);
            camera.fieldOfView = 52f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 150f;
            var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
            var old = RenderTexture.active;
            var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                texture.Apply();
                File.WriteAllBytes(DynoBakeReportFolder + "/" + name + ".png", texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(go);
            }
        }
    }
}
