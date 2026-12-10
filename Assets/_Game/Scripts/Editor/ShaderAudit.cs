using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    // Compiles every pass of the game's shaders, logs their errors, and which ones the SRP Batcher refuses.
    public static class ShaderAudit
    {
        [MenuItem("Car Party/Debug/Shader Audit")]
        public static void Run()
        {
            var code = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityCode", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            var reason = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityIssueReason", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            int errors = 0, refused = 0, total = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/_Game" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (!shader) continue;
                total++;
                var mat = new Material(shader);
                for (int p = 0; p < mat.passCount; p++) ShaderUtil.CompilePass(mat, p, true);
                Object.DestroyImmediate(mat);
                foreach (var m in ShaderUtil.GetShaderMessages(shader))
                {
                    if (m.severity != UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) continue;
                    errors++;
                    Debug.Log($"[ShaderAudit] ERROR {shader.name}: {m.message} ({m.file}:{m.line})");
                }
                if (code == null) continue;
                int c = (int)code.Invoke(null, new object[] { shader, 0 });
                if (c == 0) continue;
                refused++;
                string why = reason != null ? (string)reason.Invoke(null, new object[] { shader, 0, c }) : c.ToString();
                Debug.Log($"[ShaderAudit] not SRP-batchable: {shader.name}: {why}");
            }
            Debug.Log($"[ShaderAudit] {total} shaders, {errors} errors, {refused} not SRP-batchable");
        }
    }
}
