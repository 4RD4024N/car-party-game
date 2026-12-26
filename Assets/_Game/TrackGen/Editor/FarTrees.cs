using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>
    /// The pines' and spruces' far copies in one draw instead of two: trunk and needles in one submesh, on a copy of the needles'
    /// material that knows the trunk's colour (Map Foliage, _Trunk; the mesh marks the trunk in UV3). A race map shows a couple
    /// of thousand of these at once. Run again after the trees are made anew: Car Party/Maps/Far Trees In One Draw.
    /// </summary>
    static class FarTrees
    {
        const string Drift = "Assets/_Game/Art/Drift/";
        static readonly string[] Trees =
        {
            "PassGenerated/Vegetation/Pine0", "PassGenerated/Vegetation/Pine1", "PassGenerated/Vegetation/Pine2",
            "TeaGenerated/Vegetation/Spruce0", "TeaGenerated/Vegetation/Spruce1",
        };

        [MenuItem("Car Party/Maps/Far Trees In One Draw")]
        public static void Make()
        {
            foreach (string tree in Trees)
            {
                string path = Drift + tree + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var far = root.transform.Find("LOD1");
                    var renderer = far ? far.GetComponent<MeshRenderer>() : null;
                    var stock = AssetDatabase.LoadAssetAtPath<Mesh>(Drift + tree + "_LOD1.asset");
                    // the near model wears the same two, in the same order, whether or not the far one is joined already
                    var near = root.transform.Find("LOD0");
                    var materials = near && near.TryGetComponent(out MeshRenderer whole) ? whole.sharedMaterials : System.Array.Empty<Material>();
                    if (!renderer || !stock || stock.subMeshCount != 2 || materials.Length != 2)
                    {
                        Debug.Log($"[FarTrees] {tree}: nothing to join");
                        continue;
                    }
                    int leaves = System.Array.FindIndex(materials, m => m && m.shader.name == "CarParty/Map Foliage");
                    if (leaves < 0) continue;
                    far.GetComponent<MeshFilter>().sharedMesh = Join(stock, 1 - leaves, $"{Drift}{tree}_Far.asset");
                    renderer.sharedMaterials = new[] { FarMaterial(materials[leaves], materials[1 - leaves]) };
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    Debug.Log($"[FarTrees] {tree}: {stock.triangles.Length / 3} triangles in one draw");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            AssetDatabase.SaveAssets();
        }

        static Mesh Join(Mesh stock, int trunk, string path)
        {
            var marks = new Vector2[stock.vertexCount];
            foreach (int i in stock.GetTriangles(trunk)) marks[i].x = 1f;
            if (stock.GetTriangles(1 - trunk).Any(i => marks[i].x > 0f)) throw new System.InvalidOperationException($"{stock.name}: trunk and needles share points");
            var mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(path), indexFormat = stock.indexFormat };
            mesh.vertices = stock.vertices;
            mesh.normals = stock.normals;
            mesh.SetUVs(3, marks);
            mesh.triangles = stock.triangles;
            mesh.bounds = stock.bounds;
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!old)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, old);
            Object.DestroyImmediate(mesh);
            return old;
        }

        static Material FarMaterial(Material needles, Material bark)
        {
            string path = AssetDatabase.GetAssetPath(needles).Replace(".mat", "_Far.mat");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool made = !m;
            if (made) m = new Material(needles.shader) { enableInstancing = needles.enableInstancing, renderQueue = needles.renderQueue };
            // one by one: a whole copy of a material saved before _Trunk was there takes the property away again
            foreach (string name in needles.GetPropertyNames(MaterialPropertyType.Float))
                if (m.HasFloat(name)) m.SetFloat(name, needles.GetFloat(name));
            m.SetColor("_BaseColor", needles.GetColor("_BaseColor"));
            var colour = bark.GetColor("_BaseColor");
            colour.a = 1f;
            m.SetColor("_Trunk", colour);
            if (made) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }
    }
}
