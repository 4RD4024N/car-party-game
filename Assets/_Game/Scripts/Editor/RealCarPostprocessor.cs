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

        void OnPreprocessModel()
        {
            if (!IsRealCar(assetPath) || assetImporter is not ModelImporter importer) return;
            if (!importer.bakeAxisConversion) importer.bakeAxisConversion = true;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!IsRealCar(assetPath)) return;
            int fixedNodes = 0;
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            {
                if (node == root.transform || node.parent == root.transform) continue;
                if (node.localPosition.sqrMagnitude > 1e-6f || Quaternion.Angle(node.localRotation, StrayTurn) > 0.5f) continue;
                node.localRotation = Quaternion.identity;
                fixedNodes++;
            }
            var rig = root.transform.Find("LampRig");
            if (rig)
            {
                if (rig.TryGetComponent(out MeshRenderer placeholder)) Object.DestroyImmediate(placeholder);
                if (rig.TryGetComponent(out MeshFilter filter)) Object.DestroyImmediate(filter);
            }
            if (fixedNodes > 0) Debug.Log($"[CarParty] {assetPath}: {fixedNodes} nested nodes straightened");
            // The car library holds this model's fit - which way it faces, its wheel anchors, its hull - measured on
            // the import before. A model imported anew (a new file, other settings) can face the other way now: until
            // the library is fitted again its body drives backwards on its own physics.
            // In the editor the project upkeep (PrototypeBuilder.Auto) fits it again by itself; in batch mode, say so.
            if (!PrototypeBuilder.BuildingCarLibrary && Application.isBatchMode)
                Debug.LogWarning($"[CarParty] {assetPath} was imported again: run Car Party → Rebuild Cars so the car " +
                                 "library's fit (facing, wheel anchors, hull) matches it.");
        }
    }
}
