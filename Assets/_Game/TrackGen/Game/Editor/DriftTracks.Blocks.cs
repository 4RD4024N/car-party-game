using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CarParty.TrackGen.Game.EditorTools
{
    // a yard of hundreds of the same box: each its own renderer and shadow was most of the map's draws. The stacks are drawn
    // a block at a time, one mesh, a submesh to a paint; they look the same and collide as before (not at all). The block's
    // corners are its own (the boxes no longer share one mesh), so they are kept lean: no tangents, half-size UVs, no CPU copy
    public static partial class DriftTracks
    {
        /// <summary>Groups whose things are merged into blocks: their children are all the same kind of box with its two levels.</summary>
        static readonly string[] BlockGroups = { "Containers" };

        // a stack and its neighbours: culled as one, so not much larger
        const float BlockCell = 40f;

        static string Blocks(Map map, Transform dressing)
        {
            int before = 0, made = 0;
            foreach (var group in dressing.GetComponentsInChildren<Transform>(true).Where(t => BlockGroups.Contains(t.name)).ToList())
            {
                var things = new List<(Transform root, MeshRenderer near)>();
                foreach (Transform t in group)
                {
                    // only the plain ones: a box with its far copy and nothing else on it
                    if (!t.TryGetComponent(out LODGroup lod) || !t.TryGetComponent(out MeshRenderer near) || t.GetComponentsInChildren<Collider>(true).Length > 0
                        || t.GetComponentsInChildren<MonoBehaviour>(true).Length > 0) continue;
                    var levels = lod.GetLODs();
                    if (levels.Length != 2 || levels[1].renderers.Length != 1 || levels[1].renderers[0] is not MeshRenderer) continue;
                    things.Add((t, near));
                }
                if (things.Count < 2) continue;
                before += things.Count;

                int n = 0;
                foreach (var cell in things.GroupBy(x => (Mathf.FloorToInt(x.root.position.x / BlockCell), Mathf.FloorToInt(x.root.position.z / BlockCell)))
                             .OrderBy(c => c.Key.Item1).ThenBy(c => c.Key.Item2))
                {
                    var list = cell.ToList();
                    var centre = list.Aggregate(Vector3.zero, (s, x) => s + x.root.position) / list.Count;
                    centre.y = list.Min(x => x.root.position.y);
                    var block = new GameObject($"{group.name} block {n}");
                    block.transform.SetParent(group, false);
                    block.transform.position = centre;
                    GameObjectUtility.SetStaticEditorFlags(block, GameObjectUtility.GetStaticEditorFlags(list[0].root.gameObject) & ~StaticEditorFlags.BatchingStatic);
                    // no far copy: a block's light level kept nearly every paint (13 draws to 12) and doubled the memory;
                    // the boxes' own never went out of sight either
                    Piece(block.transform, block, $"{group.name}Block_{n}", list.Select(x => x.near), map.PropsPath, list[0].near);
                    foreach (var x in list) Object.DestroyImmediate(x.root.gameObject);
                    n++;
                    made++;
                }
            }
            return before == 0 ? "" : $" {before} boxes drawn in {made} blocks.";
        }

        /// <summary>The renderers' meshes in one, under <paramref name="into"/>'s frame, a submesh to a material; the mesh kept in the map's props.</summary>
        static MeshRenderer Piece(Transform frame, GameObject into, string name, IEnumerable<MeshRenderer> parts, string asset, MeshRenderer like)
        {
            var byMaterial = new Dictionary<Material, List<CombineInstance>>();
            var toBlock = frame.worldToLocalMatrix;
            foreach (var part in parts)
            {
                var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                var materials = part.sharedMaterials;
                for (int i = 0; i < mesh.subMeshCount && materials.Length > 0; i++)
                {
                    var material = materials[Mathf.Min(i, materials.Length - 1)];
                    if (!material || mesh.GetIndexCount(i) == 0) continue;
                    if (!byMaterial.TryGetValue(material, out var list)) byMaterial[material] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = toBlock * part.transform.localToWorldMatrix });
                }
            }
            var pieces = new List<CombineInstance>();
            foreach (var list in byMaterial.Values)
            {
                var piece = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                piece.CombineMeshes(list.ToArray(), true, true);
                pieces.Add(new CombineInstance { mesh = piece });
            }
            // a mesh of this name left from an earlier run goes: the scene that used it is being made again
            foreach (var old in AssetDatabase.LoadAllAssetsAtPath(asset).OfType<Mesh>().Where(m => m.name == name).ToList())
                Object.DestroyImmediate(old, true);
            var combined = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            combined.CombineMeshes(pieces.ToArray(), false, false);
            foreach (var piece in pieces) Object.DestroyImmediate(piece.mesh);
            var whole = Lean(combined, name);
            Object.DestroyImmediate(combined);
            AssetDatabase.AddObjectToAsset(whole, asset);
            // the game only draws it: no copy kept in main memory
            var so = new SerializedObject(whole);
            so.FindProperty("m_IsReadable").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            into.AddComponent<MeshFilter>().sharedMesh = whole;
            var renderer = into.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = byMaterial.Keys.ToArray();
            renderer.shadowCastingMode = like.shadowCastingMode;
            renderer.receiveShadows = like.receiveShadows;
            renderer.lightProbeUsage = like.lightProbeUsage;
            renderer.reflectionProbeUsage = like.reflectionProbeUsage;
            return renderer;
        }

        // props only: a crane or a ship is a landmark of thin lattice that the light copy (a thousand triangles) cannot keep,
        // and a thing this big is culled better part by part
        const float OnePieceMaxSize = 20f;

        /// <summary>
        /// Plain things of many parts (a sign of fourteen, a cone of six) as one mesh, a submesh to a material; things built the
        /// same share it. Only what nothing reads part by part: no collider, script, animation or levels under it.
        /// </summary>
        static string OnePieces(Map map, Transform dressing)
        {
            var shared = new Dictionary<string, (Mesh mesh, Material[] materials, bool shadows)>();
            int things = 0, parts = 0;
            var found = new List<Transform>();
            void Look(Transform t)
            {
                // a script moves or reads what is under it (the gulls' wings, a forklift's mast): nothing below is touched
                if (t.GetComponent<MonoBehaviour>()) return;
                foreach (Transform child in t)
                {
                    if (Plain(child)) found.Add(child);
                    else Look(child);
                }
            }
            // what any script in the scene holds (a lamp's glow, the sea) stays as it is
            var held = new HashSet<Object>();
            foreach (var behaviour in dressing.gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true)))
            {
                if (!behaviour) continue;
                var property = new SerializedObject(behaviour).GetIterator();
                while (property.Next(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue)
                        held.Add(property.objectReferenceValue);
            }
            bool Plain(Transform t) => PlainThing(t) && !t.GetComponentsInChildren<Component>(true).Any(c => held.Contains(c) || held.Contains(c.gameObject));
            // the dressing's own children are its groups
            foreach (Transform group in dressing) Look(group);

            foreach (var thing in found)
            {
                var renderers = thing.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToList();
                var toThing = thing.worldToLocalMatrix;
                // the same parts in the same places under the same paint: the same mesh
                string key = string.Join(";", renderers.Select(r =>
                {
                    var m = toThing * r.transform.localToWorldMatrix;
                    return r.GetComponent<MeshFilter>().sharedMesh.GetEntityId() + ":" + string.Join(",", r.sharedMaterials.Select(x => x ? x.GetEntityId().ToString() : "-"))
                           + ":" + string.Join(",", Enumerable.Range(0, 12).Select(i => Mathf.Round(m[i] * 1000f)));
                }).OrderBy(s => s));
                if (!shared.TryGetValue(key, out var look))
                {
                    var byMaterial = new Dictionary<Material, List<CombineInstance>>();
                    foreach (var r in renderers)
                    {
                        var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                        var materials = r.sharedMaterials;
                        for (int i = 0; i < mesh.subMeshCount && materials.Length > 0; i++)
                        {
                            var material = materials[Mathf.Min(i, materials.Length - 1)];
                            if (!material || mesh.GetIndexCount(i) == 0) continue;
                            if (!byMaterial.TryGetValue(material, out var list)) byMaterial[material] = list = new List<CombineInstance>();
                            list.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = toThing * r.transform.localToWorldMatrix });
                        }
                    }
                    var pieces = byMaterial.Values.Select(list =>
                    {
                        var piece = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                        piece.CombineMeshes(list.ToArray(), true, true);
                        return new CombineInstance { mesh = piece };
                    }).ToArray();
                    string name = $"{thing.name}_One{shared.Count}";
                    foreach (var old in AssetDatabase.LoadAllAssetsAtPath(map.PropsPath).OfType<Mesh>().Where(m => m.name == name).ToList())
                        Object.DestroyImmediate(old, true);
                    var whole = new Mesh
                    {
                        name = name,
                        indexFormat = pieces.Sum(p => p.mesh.vertexCount) < 65536 ? UnityEngine.Rendering.IndexFormat.UInt16 : UnityEngine.Rendering.IndexFormat.UInt32,
                    };
                    whole.CombineMeshes(pieces, false, false);
                    foreach (var piece in pieces) Object.DestroyImmediate(piece.mesh);
                    whole.RecalculateBounds();
                    // kept readable: the levels step thins it and makes its far copy
                    AssetDatabase.AddObjectToAsset(whole, map.PropsPath);
                    // shadows as most of its parts had them
                    bool shadows = renderers.Count(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) * 2 >= renderers.Count;
                    shared[key] = look = (whole, byMaterial.Keys.ToArray(), shadows);
                }

                var first = renderers[0];
                var flags = GameObjectUtility.GetStaticEditorFlags(first.gameObject);
                var probes = first.lightProbeUsage;
                var reflections = first.reflectionProbeUsage;
                // the parts go, and the nodes that only held them
                foreach (var child in thing.Cast<Transform>().ToList()) Object.DestroyImmediate(child.gameObject);
                foreach (var c in new Component[] { thing.GetComponent<MeshRenderer>(), thing.GetComponent<MeshFilter>() })
                    if (c) Object.DestroyImmediate(c);
                thing.gameObject.AddComponent<MeshFilter>().sharedMesh = look.mesh;
                var renderer = thing.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = look.materials;
                renderer.shadowCastingMode = look.shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.lightProbeUsage = probes;
                renderer.reflectionProbeUsage = reflections;
                GameObjectUtility.SetStaticEditorFlags(thing.gameObject, flags);
                things++;
                parts += renderers.Count;
            }
            return things == 0 ? "" : $" {parts} parts of {things} things made one piece ({shared.Count} meshes).";
        }

        /// <summary>A thing of at least two parts that nothing reads part by part, and not so large that it is a group.</summary>
        static bool PlainThing(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length < 2 || renderers.Any(r => r is not MeshRenderer || !r.TryGetComponent(out MeshFilter f) || !f.sharedMesh)) return false;
            if (t.GetComponentsInChildren<Collider>(true).Length > 0 || t.GetComponentsInChildren<MonoBehaviour>(true).Length > 0
                || t.GetComponentsInChildren<LODGroup>(true).Length > 0 || t.GetComponentsInChildren<Animator>(true).Length > 0
                || t.GetComponentsInChildren<Light>(true).Length > 0 || t.GetComponentsInChildren<ParticleSystem>(true).Length > 0) return false;
            // a part switched off is switched on by something: leave it be
            if (renderers.Any(r => !r.enabled || !r.gameObject.activeSelf)) return false;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) <= OnePieceMaxSize;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct LeanVertex
        {
            public Vector3 position, normal;
            public ushort u, v;
        }

        /// <summary>The mesh with only what the map's shaders read: position, normal and a half-size UV.</summary>
        static Mesh Lean(Mesh source, string name)
        {
            var positions = source.vertices;
            var normals = source.normals;
            var uvs = source.uv;
            var vertices = new LeanVertex[positions.Length];
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = new LeanVertex
                {
                    position = positions[i], normal = normals.Length > 0 ? normals[i] : Vector3.up,
                    u = uvs.Length > 0 ? Mathf.FloatToHalf(uvs[i].x) : (ushort)0, v = uvs.Length > 0 ? Mathf.FloatToHalf(uvs[i].y) : (ushort)0,
                };
            var mesh = new Mesh
            {
                name = name,
                indexFormat = vertices.Length < 65536 ? UnityEngine.Rendering.IndexFormat.UInt16 : UnityEngine.Rendering.IndexFormat.UInt32,
            };
            mesh.SetVertexBufferParams(vertices.Length,
                new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.Position, UnityEngine.Rendering.VertexAttributeFormat.Float32, 3),
                new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.Normal, UnityEngine.Rendering.VertexAttributeFormat.Float32, 3),
                new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.TexCoord0, UnityEngine.Rendering.VertexAttributeFormat.Float16, 2));
            mesh.SetVertexBufferData(vertices, 0, 0, vertices.Length);
            mesh.subMeshCount = source.subMeshCount;
            for (int s = 0; s < source.subMeshCount; s++) mesh.SetTriangles(source.GetTriangles(s), s, false);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
