using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Tidies the realistic car models (Art/RealCars) as they import. Blender's FBX export, baking its axes
    /// (ArtSource/RealCars/export_realcar.py), turns the meshes of every node below the model's direct children right
    /// but leaves a stray quarter turn about X on those nodes (body > body_cabin, LampRig > Headlight_L...), which
    /// would stand them on end. Here that turn goes. The LampRig is exported as a mesh object holding one zero-area
    /// triangle (an empty there keeps its lamps' meshes from being turned at all); its placeholder mesh goes too.
    /// The models' Chrome materials (bumpers, grille frames, mouldings) are toned down from mirror to brushed metal
    /// as they import, so they stop flaring white under the party sun; only the paint keeps a moderate sheen.
    /// A brake caliper modelled under a wheel node ("caliper...") gets a WheelFixedPart, which keeps it from spinning
    /// with the wheel.
    /// <para>
    /// The turn takes that form only when Unity bakes the axis conversion into the meshes (Bake Axis Conversion, set
    /// here before every import). Left off, the conversion lands in the nodes' rotations instead, the stray turn is not
    /// recognised, and the nested parts stand on end, floating over the car.
    /// </para>
    /// </summary>
    public class RealCarPostprocessor : AssetPostprocessor
    {
        static readonly Quaternion StrayTurn = Quaternion.Euler(270f, 0f, 0f);

        static bool IsRealCar(string path) => path.Replace('\\', '/').Contains("/Art/RealCars/");

        // Bumped so every real car imports again when this postprocessor changes what it does to them.
        public override uint GetVersion() => 8;

        /// <summary>
        /// The chrome the models are exported with (metallic 1, roughness 0.18-0.25) is a mirror: under the party sun,
        /// the skybox and bloom, a bumper seen a little from the side is a white glare. Brought down to a brushed,
        /// slightly worn chrome that still reads as metal but keeps its grey. The rims (metallic 0.6, smoothness
        /// 0.65) are the next brightest surface and flash the same way as the wheel turns; they get the same treatment.
        /// </summary>
        const float ChromeMetallic = 0.8f, ChromeSmoothness = 0.45f;
        const float RimMetallic = 0.6f, RimSmoothness = 0.4f;

        void OnPostprocessMaterial(Material material)
        {
            if (!IsRealCar(assetPath)) return;
            LimitHighlights(material);
        }

        /// <summary>The paint's sheen: a soft highlight and the sky in it, no mirror.</summary>
        const float PaintSmoothness = 0.62f;

        static void LimitHighlights(Material material)
        {
            if (material.name.StartsWith("CarPaint"))
            {
                Shine(material);
                return;
            }
            // No view-dependent glints on the other car surfaces (chrome, rims, lenses, glass, trim).
            // Keep diffuse lighting and lamp emission; disable direct specular and reflection probes.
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
            // FBX materials can still use Standard properties before URP material conversion.
            if (material.HasFloat("_Glossiness")) material.SetFloat("_Glossiness", Mathf.Min(material.GetFloat("_Glossiness"), smoothness));
            if (material.HasFloat("_GlossMapScale")) material.SetFloat("_GlossMapScale", Mathf.Min(material.GetFloat("_GlossMapScale"), smoothness));
        }

        // The paint alone keeps its highlights and reflections (a car all matte looks like clay), at a moderate gloss.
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

        void OnPreprocessModel()
        {
            if (!IsRealCar(assetPath) || assetImporter is not ModelImporter importer) return;
            if (!importer.bakeAxisConversion) importer.bakeAxisConversion = true;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!IsRealCar(assetPath)) return;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    if (material && !AssetDatabase.Contains(material)) LimitHighlights(material);
            int fixedNodes = 0;
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            {
                if (node == root.transform || node.parent == root.transform) continue;
                if (Quaternion.Angle(node.localRotation, StrayTurn) > 0.5f) continue;
                // Under a wheel node (a caliper) the export also leaves a stray offset, made of the wheel's own place:
                // such a part is modelled about the wheel's centre and belongs at it.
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
            // A brake caliper under a wheel node rides with the wheel but does not spin with it.
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
                if (node.name.StartsWith("caliper") && node.parent && node.parent.name.StartsWith("wheel-")
                    && !node.TryGetComponent(out CarParty.Cars.WheelFixedPart _))
                    node.gameObject.AddComponent<CarParty.Cars.WheelFixedPart>();
            if (fixedNodes > 0) Debug.Log($"[CarParty] {assetPath}: {fixedNodes} nested nodes straightened");
            // The car library holds this model's fit - which way it faces, its wheel anchors, its hull - measured on
            // the import before. A model imported anew (a new file, other settings) can face the other way now: until
            // the library is fitted again its body drives backwards on its own physics.
            // In the editor the project upkeep (PrototypeBuilder.Auto) fits it again by itself; in batch mode, say so.
            if (!PrototypeBuilder.BuildingCarLibrary && Application.isBatchMode)
                Debug.LogWarning($"[CarParty] {assetPath} was imported again: run Car Party → Cars → Rebuild Cars so the car " +
                                 "library's fit (facing, wheel anchors, hull) matches it.");
        }
    }
}
