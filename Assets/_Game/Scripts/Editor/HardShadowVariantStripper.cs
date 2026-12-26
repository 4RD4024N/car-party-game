using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    // Lit pixel variants take ~5 s each to compile and come twice, with and without soft shadows. The soft one draws a hard
    // shadow (or none) by the same code when the light asks for it (Shadows.hlsl, shadowParams.y), and Unity picks it when the
    // hard one is missing, so only the soft one is built.
    // Not to be stripped the same way: _MAIN_LIGHT_SHADOWS (URP turns it on where the sun casts none), FOG_LINEAR (the maze)
    class HardShadowVariantStripper : IPreprocessBuildWithReport, IPostprocessBuildWithReport, IPreprocessShaders
    {
        const string Soft = "_SHADOWS_SOFT";

        static int stripped, left;

        public int callbackOrder => 1000;

        public void OnPreprocessBuild(BuildReport report) => stripped = left = 0;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (snippet.shaderType != ShaderType.Fragment) return;
            int soft = 0;
            foreach (var d in data)
                if (IsSoft(d)) soft++;
            // only where every hard variant has its soft twin
            if (soft * 2 != data.Count) return;
            for (int i = data.Count - 1; i >= 0; i--)
                if (!IsSoft(data[i])) data.RemoveAt(i);
            stripped += soft;
            left += soft;
        }

        static bool IsSoft(ShaderCompilerData data)
        {
            foreach (var keyword in data.shaderKeywordSet.GetShaderKeywords())
                if (keyword.name == Soft) return true;
            return false;
        }

        public void OnPostprocessBuild(BuildReport report) =>
            Debug.Log($"[CarParty] Hard shadow shader variants: {stripped} stripped, {left} soft ones built");
    }
}
