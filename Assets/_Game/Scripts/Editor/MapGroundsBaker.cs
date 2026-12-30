using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Surfaces;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Writes <see cref="MapGrounds"/>: which palette colour of a modelled map is which ground, looked up for every triangle.
    /// What a colour stands for is in the model's script (ArtSource/Maps/_build). docs/SURFACES.md</summary>
    public static class MapGroundsBaker
    {
        const string AssetPath = "Assets/_Game/Resources/DriveSurfaces/MapGrounds.asset";
        const string PalettePath = "Assets/_Game/Art/City/city_palette.png";
        const string Arenas = "Assets/_Game/Art/Arenas/";
        const int Cells = 16;
        // triangles steeper than this are walls: an unlisted colour there is not worth a warning
        const float Drivable = 0.6f;

        /// <summary>The meshes (a name, or a start of one ending in *) of a model that share a table. A ground with no colours is the whole mesh.</summary>
        class Floor
        {
            public string model;
            public string[] meshes;
            // off: only sound, dust and marks, the grip stays asphalt's (the mode was balanced on it)
            public bool drives;
            public (string ground, string colours)[] grounds;
        }


        static readonly Floor[] Floors =
        {
            // the hill's lighthouse
            new()
            {
                model = Arenas + "HillLighthouse.fbx",
                meshes = new[] { "ROAD_HillLighthouseIsle", "ROAD_HillLighthousePlateau", "ROAD_HillLighthousePools" },
                grounds = new[]
                {
                    ("Grass", "579940 3F7A3A 6EAD4D"), ("Sand", "E6D3A8 D9C79E"), ("Gravel", "8C7F6B"),
                    ("Stone", "7D746A 8D8478 5B5146 9E9C94 585C54 3F4D33 2F3A27 B5AD98 9E9E98 D8D1BE 8A8A85 5A4332 6E5640"),
                },
            },
        };

        // a listed model that comes in again has other triangles
        class Watch : AssetPostprocessor
        {
            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                if (Application.isBatchMode || !imported.Any(path => Floors.Any(f => f.model == path))) return;
                EditorApplication.delayCall -= Bake;
                EditorApplication.delayCall += Bake;
            }
        }

        [MenuItem("Car Party/Surfaces/Bake Map Grounds")]
        public static void Bake()
        {
            var registry = AssetDatabase.LoadAssetAtPath<DriveSurfaceRegistry>($"Assets/_Game/Resources/{DriveSurfaceRegistry.ResourcePath}.asset");
            if (!registry)
            {
                Debug.LogError("[CarParty] Map grounds: no drive surface registry.");
                return;
            }
            var palette = ReadPalette();
            var entries = new List<MapGrounds.Entry>();
            foreach (var floor in Floors)
            {
                var all = AssetDatabase.LoadAllAssetsAtPath(floor.model).OfType<Mesh>().ToArray();
                foreach (string wanted in floor.meshes)
                {
                    var found = all.Where(m => wanted.EndsWith("*") ? m.name.StartsWith(wanted[..^1]) : m.name == wanted)
                        .OrderBy(m => m.name, System.StringComparer.Ordinal).ToArray();
                    if (found.Length == 0) Debug.LogError($"[CarParty] Map grounds: no mesh {wanted} in {floor.model}.");
                    foreach (var mesh in found)
                    {
                        var entry = BakeMesh(floor, mesh, registry, palette);
                        if (entry != null) entries.Add(entry);
                    }
                }
            }

            var asset = AssetDatabase.LoadAssetAtPath<MapGrounds>(AssetPath);
            if (!asset)
            {
                asset = ScriptableObject.CreateInstance<MapGrounds>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }
            asset.entries = entries;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            MapGrounds.ResetCache();
            DriveSurfaces.Forget();
            Debug.Log($"[CarParty] Map grounds: {entries.Count} floors baked into {AssetPath}.");
        }

        static MapGrounds.Entry BakeMesh(Floor floor, Mesh mesh, DriveSurfaceRegistry registry, string[] palette)
        {
            var grounds = new DriveSurface[floor.grounds.Length];
            var byColour = new Dictionary<string, byte>();
            for (int i = 0; i < grounds.Length; i++)
            {
                grounds[i] = registry.Find(floor.grounds[i].ground);
                if (!grounds[i])
                {
                    Debug.LogError($"[CarParty] Map grounds: no drive surface {floor.grounds[i].ground} ({mesh.name}).");
                    return null;
                }
                foreach (string colour in floor.grounds[i].colours.Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
                    byColour.Add(colour, (byte)i);
            }
            var entry = new MapGrounds.Entry
            {
                mesh = mesh.name, triangles = MapGrounds.Triangles(mesh), handling = floor.drives, grounds = grounds, perTriangle = new byte[0],
            };
            if (byColour.Count == 0) return entry;

            entry.perTriangle = new byte[entry.triangles];
            var unlisted = new Dictionary<string, float>();
            // the models are not readable in the game; the editor still hands out their data
            using (var read = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                var data = read[0];
                using var uvs = new NativeArray<Vector2>(data.vertexCount, Allocator.Temp);
                using var points = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
                data.GetUVs(0, uvs);
                data.GetVertices(points);
                int triangle = 0;
                for (int s = 0; s < data.subMeshCount; s++)
                {
                    using var indices = new NativeArray<int>((int)mesh.GetIndexCount(s), Allocator.Temp);
                    data.GetIndices(indices, s);
                    for (int i = 0; i + 2 < indices.Length; i += 3, triangle++)
                    {
                        int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                        var uv = (uvs[a] + uvs[b] + uvs[c]) / 3f;
                        string colour = palette[Cell(uv.y) * Cells + Cell(uv.x)];
                        if (byColour.TryGetValue(colour, out byte ground))
                        {
                            entry.perTriangle[triangle] = ground;
                            continue;
                        }
                        entry.perTriangle[triangle] = MapGrounds.Unknown;
                        var cross = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                        // the model's own up may be y or z (the importer turns the object): the floor is thin along it
                        var size = mesh.bounds.size;
                        float up = size.y <= size.z ? cross.normalized.y : cross.normalized.z;
                        if (Mathf.Abs(up) < Drivable) continue;
                        unlisted[colour] = unlisted.GetValueOrDefault(colour) + cross.magnitude * 0.5f;
                    }
                }
            }
            if (unlisted.Count > 0)
                Debug.LogWarning($"[CarParty] Map grounds: {mesh.name} has colours with no ground, driven as asphalt: "
                                 + string.Join(", ", unlisted.OrderByDescending(u => u.Value).Select(u => u.Key)));
            return entry;
        }

        static int Cell(float at) => Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(at, 1f) * Cells), 0, Cells - 1);

        /// <summary>The palette's cells as hex, read from the file: the imported texture is not readable.</summary>
        static string[] ReadPalette()
        {
            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(PalettePath));
            var cells = new string[Cells * Cells];
            for (int y = 0; y < Cells; y++)
            for (int x = 0; x < Cells; x++)
                cells[y * Cells + x] = ColorUtility.ToHtmlStringRGB(texture.GetPixel(
                    (int)((x + 0.5f) / Cells * texture.width), (int)((y + 0.5f) / Cells * texture.height)));
            Object.DestroyImmediate(texture);
            return cells;
        }
    }
}
