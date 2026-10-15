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
    /// </summary>
    public class RealCarPostprocessor : AssetPostprocessor
    {
        static readonly Quaternion StrayTurn = Quaternion.Euler(270f, 0f, 0f);

        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.Replace('\\', '/').Contains("/Art/RealCars/")) return;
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
        }
    }
}
