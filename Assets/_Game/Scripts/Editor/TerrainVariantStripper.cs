using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The terrain shaders are by far the slowest of the build to compile (some 5 s a variant), and the only terrains are
    /// on the drift maps. Takes out the variants those maps never draw, and writes what is left to
    /// Logs/TerrainVariants.txt, to see what else could go.
    /// <list type="bullet">
    /// <item>Linear fog: only the labyrinth sets it (Exp2 everywhere else), and it has no terrain.</item>
    /// </list>
    /// A missing variant is not a pink terrain: Unity draws the nearest one it has.
    /// </summary>
    class TerrainVariantStripper : IPreprocessBuildWithReport, IPostprocessBuildWithReport, IPreprocessShaders
    {
        static readonly string[] TerrainShaders =
        {
            "Universal Render Pipeline/Terrain/Lit",
            "Hidden/Universal Render Pipeline/Terrain/Lit (Base Pass)",
        };
        static readonly string[] NeverOnTerrain = { "FOG_LINEAR" };
        const string LogPath = "Logs/TerrainVariants.txt";

        // Last: what the log lists is what really goes to the compiler.
        public int callbackOrder => int.MaxValue;

        static readonly Dictionary<string, (int variants, Dictionary<string, int> keywords)> kept = new();
        static int stripped;

        public void OnPreprocessBuild(BuildReport report)
        {
            kept.Clear();
            stripped = 0;
        }

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (System.Array.IndexOf(TerrainShaders, shader.name) < 0) return;
            for (int i = data.Count - 1; i >= 0; i--)
            {
                var keywords = data[i].shaderKeywordSet.GetShaderKeywords();
                if (keywords.Any(k => System.Array.IndexOf(NeverOnTerrain, k.name) >= 0))
                {
                    data.RemoveAt(i);
                    stripped++;
                    continue;
                }
                string key = $"{shader.name} | {snippet.passName} ({snippet.shaderType})";
                if (!kept.TryGetValue(key, out var entry)) entry = (0, new Dictionary<string, int>());
                foreach (var k in keywords) entry.keywords[k.name] = entry.keywords.GetValueOrDefault(k.name) + 1;
                kept[key] = (entry.variants + 1, entry.keywords);
            }
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            var text = new StringBuilder($"Terrain variants stripped: {stripped}\n");
            foreach (var (pass, (variants, keywords)) in kept.OrderBy(p => p.Key))
            {
                text.AppendLine($"\n{pass}: {variants} variants");
                foreach (var (name, count) in keywords.OrderByDescending(k => k.Value))
                    text.AppendLine($"    {count,6}  {name}");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, text.ToString());
            Debug.Log($"[CarParty] Terrain shader variants: {stripped} stripped, the rest listed in {LogPath}");
        }
    }
}
