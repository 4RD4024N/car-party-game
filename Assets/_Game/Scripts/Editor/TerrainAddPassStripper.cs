using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;

namespace CarParty.EditorTools
{
    // the add pass only draws layers past the fourth and costs a whole shader to compile; kept if any terrain needs it
    class TerrainAddPassStripper : IPreprocessBuildWithReport, IPreprocessShaders
    {
        const string AddPassShader = "Hidden/Universal Render Pipeline/Terrain/Lit (Add Pass)";
        const int LayersInBasePass = 4;

        static bool? strip;

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report) => strip = null;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (shader.name != AddPassShader) return;
            strip ??= NoTerrainNeedsAddPass();
            if (strip.Value) data.Clear();
        }

        static bool NoTerrainNeedsAddPass()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:TerrainData", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var terrain = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
                if (!terrain || terrain.terrainLayers.Length <= LayersInBasePass) continue;
                Debug.LogWarning($"[CarParty] {path} has {terrain.terrainLayers.Length} layers: the terrain add pass stays in the build.");
                return false;
            }
            return true;
        }
    }
}
