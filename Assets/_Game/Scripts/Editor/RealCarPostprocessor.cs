using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Straightens nested nodes, tones down chrome and fixes calipers on import (Art/RealCars)</summary>
    public class RealCarPostprocessor : AssetPostprocessor
    {
        static readonly Quaternion StrayTurn = Quaternion.Euler(270f, 0f, 0f);

        static bool IsRealCar(string path) => path.Replace('\\', '/').Contains("/Art/RealCars/");

        // bump to reimport every real car
        public override uint GetVersion() => 12;

        // exported chrome is a mirror and flares white under the party sun; rims flash the same
        const float ChromeMetallic = 0.8f, ChromeSmoothness = 0.45f;
        const float RimMetallic = 0.6f, RimSmoothness = 0.4f;

        void OnPostprocessMaterial(Material material)
        {
            if (!IsRealCar(assetPath)) return;
            LimitHighlights(material);
        }

        // a grille's mesh: the holes are in its texture's alpha. Clipped, not blended: it sorts and casts like anything solid
        static void CutHoles(Material material)
        {
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }

        const float PaintSmoothness = 0.62f;

        static void LimitHighlights(Material material)
        {
            if (material.name.StartsWith("LampMesh")) CutHoles(material);
            if (material.name.StartsWith("CarPaint"))
            {
                Shine(material);
                return;
            }
            if (material.name.StartsWith("GlassTail"))
            {
                Glaze(material);
                return;
            }
            if (material.HasProperty("_SpecularHighlights")) material.SetFloat("_SpecularHighlights", 0f);
            if (material.HasProperty("_EnvironmentReflections")) material.SetFloat("_EnvironmentReflections", 0f);
            if (material.HasProperty("_GlossyReflections")) material.SetFloat("_GlossyReflections", 0f);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            float metallic = 1f, smoothness;
            if (material.name.Contains("Chrome")) (metallic, smoothness) = (ChromeMetallic, ChromeSmoothness);
            else if (material.name.StartsWith("Rim")) (metallic, smoothness) = (RimMetallic, RimSmoothness);
            else if (material.name.StartsWith("Glass")) smoothness = 0.75f;
            else return;
            if (material.HasFloat("_Metallic")) material.SetFloat("_Metallic", Mathf.Min(material.GetFloat("_Metallic"), metallic));
            if (material.HasFloat("_Smoothness")) material.SetFloat("_Smoothness", Mathf.Min(material.GetFloat("_Smoothness"), smoothness));
            if (material.HasFloat("_Glossiness")) material.SetFloat("_Glossiness", Mathf.Min(material.GetFloat("_Glossiness"), smoothness));
            if (material.HasFloat("_GlossMapScale")) material.SetFloat("_GlossMapScale", Mathf.Min(material.GetFloat("_GlossMapScale"), smoothness));
        }

        const float PaneSmoothness = 0.82f;

        // a tail lamp's pane is there for its shine: it keeps sun and sky, at full strength however clear it is (premultiplied)
        static void Glaze(Material material)
        {
            Shine(material);
            if (material.HasFloat("_Smoothness")) material.SetFloat("_Smoothness", PaneSmoothness);
            if (material.HasFloat("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (!material.HasFloat("_Surface") || material.GetFloat("_Surface") < 0.5f) return;
            material.SetFloat("_BlendModePreserveSpecular", 1f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        }

        // paint keeps its highlights, an all-matte car looks like clay
        static void Shine(Material material)
        {
            if (material.HasProperty("_SpecularHighlights")) material.SetFloat("_SpecularHighlights", 1f);
            if (material.HasProperty("_EnvironmentReflections")) material.SetFloat("_EnvironmentReflections", 1f);
            if (material.HasProperty("_GlossyReflections")) material.SetFloat("_GlossyReflections", 1f);
            material.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.DisableKeyword("_GLOSSYREFLECTIONS_OFF");
            if (material.HasFloat("_Smoothness")) material.SetFloat("_Smoothness", Mathf.Min(material.GetFloat("_Smoothness"), PaintSmoothness));
            if (material.HasFloat("_Glossiness")) material.SetFloat("_Glossiness", Mathf.Min(material.GetFloat("_Glossiness"), PaintSmoothness));
            if (material.HasFloat("_GlossMapScale")) material.SetFloat("_GlossMapScale", Mathf.Min(material.GetFloat("_GlossMapScale"), PaintSmoothness));
        }

        // stray quarter turn only appears when the axis conversion is baked into the meshes
        void OnPreprocessModel()
        {
            if (!IsRealCar(assetPath) || assetImporter is not ModelImporter importer) return;
            if (!importer.bakeAxisConversion) importer.bakeAxisConversion = true;
            // no car has a normal map: a third of every corner that nothing reads (all the cars are always in memory)
            if (importer.importTangents != ModelImporterTangents.None) importer.importTangents = ModelImporterTangents.None;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!IsRealCar(assetPath)) return;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    if (material && !AssetDatabase.Contains(material)) LimitHighlights(material);
            CarTrimPalette.Merge(root, context);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                if (CarTrimPalette.ShadowUnseen(renderer.transform)) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            int fixedNodes = 0;
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            {
                if (node == root.transform || node.parent == root.transform) continue;
                if (Quaternion.Angle(node.localRotation, StrayTurn) > 0.5f) continue;
                // a caliper is modelled about the wheel centre, so it belongs there
                bool onWheel = node.parent.name.StartsWith("wheel-");
                if (!onWheel && node.localPosition.sqrMagnitude > 1e-6f) continue;
                node.localPosition = Vector3.zero;
                node.localRotation = Quaternion.identity;
                fixedNodes++;
            }
            var rig = root.transform.Find("LampRig");
            if (rig)
            {
                if (rig.TryGetComponent(out MeshRenderer placeholder)) Object.DestroyImmediate(placeholder);
                if (rig.TryGetComponent(out MeshFilter filter)) Object.DestroyImmediate(filter);
            }
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
                if (node.name.StartsWith("caliper") && node.parent && node.parent.name.StartsWith("wheel-")
                    && !node.TryGetComponent(out CarParty.Cars.WheelFixedPart _))
                    node.gameObject.AddComponent<CarParty.Cars.WheelFixedPart>();
            int lips = CarGapLips.On ? CarGapLips.Add(root, context) : 0;
            if (lips > 0) Debug.Log($"[CarParty] {assetPath}: {lips} triangles over the panel gaps");
            if (fixedNodes > 0) Debug.Log($"[CarParty] {assetPath}: {fixedNodes} nested nodes straightened");
            // library fit (facing, wheels, hull) was measured on the old import; the editor refits itself
            if (!PrototypeBuilder.BuildingCarLibrary && Application.isBatchMode)
                Debug.LogWarning($"[CarParty] {assetPath} was imported again: run Car Party → Cars → Rebuild Cars so the car " +
                                 "library's fit (facing, wheel anchors, hull) matches it.");
        }
    }
}
