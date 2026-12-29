using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;

namespace CarParty.EditorTools
{
    /// <summary>What textures, meshes and sounds the game cannot help loading: all the start scene points at, and what each map scene adds.
    /// Sizes as built for Windows (a readable one counts twice: its main memory copy). -> output/perf/memory-audit.txt
    /// -batchmode -executeMethod CarParty.EditorTools.MemoryAudit.Batch</summary>
    static class MemoryAudit
    {
        static readonly Dictionary<string, (float card, float ram, string note)> Known = new();

        static (float card, float ram, string note) Size(string path)
        {
            if (Known.TryGetValue(path, out var had)) return had;
            float card = 0f, ram = 0f;
            string note = "";
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Texture2D t)
                {
                    long bytes = 0;
                    for (int m = 0, w = t.width, h = t.height; m < t.mipmapCount; m++, w = Mathf.Max(1, w / 2), h = Mathf.Max(1, h / 2))
                        bytes += UnityEngine.Experimental.Rendering.GraphicsFormatUtility.ComputeMipmapSize(w, h, t.graphicsFormat);
                    card += bytes / 1048576f;
                    if (t.isReadable) ram += bytes / 1048576f;
                    note = $"{t.width}x{t.height} {t.graphicsFormat}{(t.isReadable ? " READABLE" : "")}{(t.streamingMipmaps ? " streamed" : "")}";
                }
                else if (asset is Mesh mesh)
                {
                    float mb = 0f;
                    for (int s = 0; s < mesh.vertexBufferCount; s++) mb += mesh.GetVertexBufferStride(s) * (float)mesh.vertexCount / 1048576f;
                    for (int s = 0; s < mesh.subMeshCount; s++) mb += mesh.GetIndexCount(s) * (mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32 ? 4f : 2f) / 1048576f;
                    card += mb;
                    if (mesh.isReadable) ram += mb;
                    note = "mesh" + (mesh.isReadable ? " READABLE" : "");
                }
                else if (asset is AudioClip clip)
                {
                    ram += clip.loadType == AudioClipLoadType.DecompressOnLoad ? clip.samples * clip.channels * 2f / 1048576f : new FileInfo(path).Length / 1048576f * (clip.loadType == AudioClipLoadType.Streaming ? 0f : 1f);
                    note = $"sound {clip.loadType}";
                }
            }
            return Known[path] = (card, ram, note);
        }

        static void Batch()
        {
            var text = new StringBuilder();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var start = new HashSet<string>(AssetDatabase.GetDependencies(scenes[0], true));
            void Tell(string label, IEnumerable<string> paths, int lines)
            {
                var all = paths.Select(p => (p, s: Size(p))).Where(x => x.s.card + x.s.ram > 0f).ToList();
                text.AppendLine($"== {label}: card {all.Sum(x => x.s.card):0} MB, main memory {all.Sum(x => x.s.ram):0} MB, {all.Count} files");
                foreach (var g in all.GroupBy(x => (Path.GetExtension(x.p).ToLowerInvariant(), string.Join("/", x.p.Split('/').Skip(2).Take(3)))).OrderByDescending(g => g.Sum(x => x.s.card + x.s.ram)).Take(lines))
                    text.AppendLine($"   {g.Sum(x => x.s.card),6:0.0} card {g.Sum(x => x.s.ram),6:0.0} ram  {g.Count(),4} {g.Key.Item1,-6} {g.Key.Item2}");
                if (lines > 10)
                    foreach (var x in all.OrderByDescending(x => x.s.card + x.s.ram).Take(45)) text.AppendLine($"      {x.s.card,6:0.0} {x.s.ram,6:0.0}  {x.s.note}  {x.p}");
            }
            text.AppendLine("start scene " + scenes[0]);
            Tell("always (start scene)", start, 45);
            foreach (string scene in scenes.Skip(1))
                Tell(Path.GetFileNameWithoutExtension(scene) + " adds", AssetDatabase.GetDependencies(scene, true).Where(p => !start.Contains(p)), 4);
            var resources = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/") && p.Contains("/Resources/")).ToArray();
            Tell("Resources, only when asked for", resources.Where(p => !start.Contains(p)), 12);
            Directory.CreateDirectory("output/perf");
            File.WriteAllText("output/perf/memory-audit.txt", text.ToString());
        }
    }
}
