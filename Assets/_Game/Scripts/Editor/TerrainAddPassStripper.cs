using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Keeps the terrain's add pass out of builds: it only draws layers past the fourth, the drift maps' terrains have
    /// four, and it costs about as long to compile as a whole shader. While any terrain has more than four layers the
    /// pass is built as usual (without it that terrain would turn pink).
    /// </summary>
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
