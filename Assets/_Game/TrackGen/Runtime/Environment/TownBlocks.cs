using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen
{
    /// <summary>
    /// A town of many buildings in few materials, drawn a block at a time: the same corners in the same paint, a submesh to a
    /// material. It rings the circuit, so a block is a slice of the ring and a camera sees a few of them. The windows' lights
    /// go by where a wall stands (CarParty/Building Facade), so they are the same merged or not, by day and by night.
    /// </summary>
    public static class TownBlocks
    {
        public const string NamePrefix = "TownBlock_";
        const int PerBlock = 12;

        /// <summary>Only to be looked at: anything that is hit, moves or lights is placed as it is.</summary>
        public static bool Plain(GameObject model) =>
            model.GetComponentsInChildren<Component>(true).All(c => c is Transform or MeshFilter or MeshRenderer)
            && model.GetComponentsInChildren<MeshFilter>(true).All(f => f.sharedMesh && f.sharedMesh.isReadable);

        /// <summary>The blocks' meshes and materials for these buildings, in the space of their positions.</summary>
        public static List<(Mesh mesh, Material[] materials)> Build(IReadOnlyList<(GameObject model, Vector3 position, Quaternion rotation)> buildings)
        {
            var blocks = new List<(Mesh mesh, Material[] materials)>();
            if (buildings.Count == 0) return blocks;
            var centre = Vector3.zero;
            foreach (var b in buildings) centre += b.position;
            centre /= buildings.Count;
            int slices = Mathf.Clamp(Mathf.CeilToInt((float)buildings.Count / PerBlock), 1, 16);
            foreach (var slice in buildings.GroupBy(b =>
                     {
                         var d = b.position - centre;
                         return Mathf.Min(slices - 1, (int)((Mathf.Atan2(d.z, d.x) / (Mathf.PI * 2f) + 0.5f) * slices));
                     }).OrderBy(g => g.Key))
            {
                var byMaterial = new Dictionary<Material, List<CombineInstance>>();
                foreach (var (model, position, rotation) in slice)
                {
                    // where the model's parts stand once it is placed there
                    var place = Matrix4x4.TRS(position, rotation, model.transform.localScale) * model.transform.worldToLocalMatrix;
                    foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
                    {
                        if (!filter.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled) continue;
                        var materials = renderer.sharedMaterials;
                        for (int s = 0; s < filter.sharedMesh.subMeshCount && materials.Length > 0; s++)
                        {
                            var material = materials[Mathf.Min(s, materials.Length - 1)];
                            if (!material || filter.sharedMesh.GetIndexCount(s) == 0) continue;
                            if (!byMaterial.TryGetValue(material, out var list)) byMaterial[material] = list = new List<CombineInstance>();
                            list.Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = s, transform = place * filter.transform.localToWorldMatrix });
                        }
                    }
                }
                var pieces = byMaterial.Values.Select(list =>
                {
                    var piece = new Mesh { indexFormat = IndexFormat.UInt32 };
                    piece.CombineMeshes(list.ToArray(), true, true);
                    return new CombineInstance { mesh = piece };
                }).ToArray();
                if (pieces.Length == 0) continue;
                var mesh = new Mesh
                {
                    name = NamePrefix + slice.Key.ToString("00"),
                    indexFormat = pieces.Sum(p => p.mesh.vertexCount) < 65536 ? IndexFormat.UInt16 : IndexFormat.UInt32,
                };
                mesh.CombineMeshes(pieces, false, false);
                foreach (var piece in pieces)
                    if (Application.isPlaying) Object.Destroy(piece.mesh);
                    else Object.DestroyImmediate(piece.mesh);
                mesh.RecalculateBounds();
                blocks.Add((mesh, byMaterial.Keys.ToArray()));
            }
            return blocks;
        }
    }
}
