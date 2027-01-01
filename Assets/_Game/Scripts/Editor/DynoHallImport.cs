using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The dyno halls' models: they stay readable, as <see cref="Modes.DynoHall"/> joins their bays when it knows how many there are, and what
    /// repeats in them is shaded round where it is round (the recipe draws every face by itself).
    /// </summary>
    class DynoHallImport : AssetPostprocessor
    {
        // faces meeting at less than this are one curve: an eight sided bar is, a box is not
        const float Curve = 47f;

        bool Ours => assetPath.Contains("/Arenas/Party/dyno_");

        void OnPreprocessModel()
        {
            if (Ours) ((ModelImporter)assetImporter).isReadable = true;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!Ours) return;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
                if (f.name.StartsWith("HUB_") || f.name.StartsWith("DECO_lamps") || f.name.StartsWith("DECO_tyre") || f.name.StartsWith("DECO_cactus")) Round(f.sharedMesh);
        }

        static void Round(Mesh mesh)
        {
            var at = mesh.vertices;
            var flat = mesh.normals;
            if (flat.Length != at.Length) return;
            var corners = new Dictionary<Vector3Int, List<Vector3>>();
            Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 2000f);
            for (int i = 0; i < at.Length; i++)
            {
                if (!corners.TryGetValue(Key(at[i]), out var here)) corners[Key(at[i])] = here = new List<Vector3>();
                // a face cut in two counts once
                if (!here.Any(n => Vector3.Dot(n, flat[i]) > 0.9995f)) here.Add(flat[i]);
            }
            float least = Mathf.Cos(Curve * Mathf.Deg2Rad);
            var round = new Vector3[flat.Length];
            for (int i = 0; i < at.Length; i++)
            {
                var sum = Vector3.zero;
                foreach (var n in corners[Key(at[i])])
                    if (Vector3.Dot(n, flat[i]) > least) sum += n;
                round[i] = sum.normalized;
            }
            mesh.normals = round;
        }
    }
}
