using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A car shown through everything (the hunters' view of a hider given away): a see-through shell over every
    /// visible part of its body, in the Reveal shader (Resources/Shaders/Reveal). Each machine's own, never networked.
    /// </summary>
    public static class RevealShells
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int OutlineId = Shader.PropertyToID("_Outline");
        static Material template;

        /// <summary>A new Reveal material (one per user: its colour is animated), or null without the shader.</summary>
        public static Material Material(Color color, float outline)
        {
            if (!template)
            {
                var shader = Resources.Load<Shader>("Shaders/Reveal");
                if (!shader) return null;
                template = new Material(shader) { name = "Reveal" };
            }
            var material = new Material(template);
            material.SetColor(ColorId, color);
            material.SetFloat(OutlineId, outline);
            return material;
        }

        public static void SetColor(Material material, Color color)
        {
            if (material) material.SetColor(ColorId, color);
        }

        /// <summary>
        /// A shell over every visible part of <paramref name="car"/>'s body (a body swapped later keeps none: build it
        /// again), all in one new material that <see cref="Destroy"/> takes away with them.
        /// </summary>
        public static (List<GameObject> shells, Material material) Build(Transform car, Color color, float outline = 0.07f)
        {
            var shells = new List<GameObject>();
            var material = Material(color, outline);
            if (!material || !car) return (shells, material);
            var body = car.Find("Body");
            var root = body ? body : car;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!filter.sharedMesh || !renderer || !renderer.enabled) continue;
                var copy = new GameObject("RevealShell");
                copy.transform.SetParent(filter.transform, false);
                copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var shell = copy.AddComponent<MeshRenderer>();
                shell.sharedMaterial = material;
                shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shell.receiveShadows = false;
                shells.Add(copy);
            }
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.sharedMesh || !skin.enabled) continue;
                var copy = new GameObject("RevealShell");
                copy.transform.SetParent(skin.transform, false);
                var shell = copy.AddComponent<SkinnedMeshRenderer>();
                shell.sharedMesh = skin.sharedMesh;
                shell.bones = skin.bones;
                shell.rootBone = skin.rootBone;
                var mats = new Material[skin.sharedMesh.subMeshCount];
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                shell.sharedMaterials = mats;
                shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shell.receiveShadows = false;
                shells.Add(copy);
            }
            return (shells, material);
        }

        public static void Destroy((List<GameObject> shells, Material material) outline)
        {
            if (outline.shells != null)
                foreach (var shell in outline.shells) if (shell) Object.Destroy(shell);
            if (outline.material) Object.Destroy(outline.material);
        }
    }
}
