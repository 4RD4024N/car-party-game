using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Car shown through everything (hunters' view of a given-away hider): see-through shell per visible body part. Local, never networked</summary>
    public static class RevealShells
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int OutlineId = Shader.PropertyToID("_Outline");
        static Material template;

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

        /// <summary>Shells over the car's visible body parts; a body swapped later needs a rebuild</summary>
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
