using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cars;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    // the car models as street cars (CarLodTable): parts joined by material, thinned by distance; remade whenever the library's models change
    public static partial class PrototypeBuilder
    {
        const string CarLodFolder = Root + "/Resources/" + CarLodTable.ResourceFolder;
        const string CarLodCoatPath = CarLodFolder + "/_Coat.mat";
        // levels below the model; each about half the triangles of the one before
        const int CarLodLevels = 4;
        const int CarFarTriangles = 9000;
        // a player's car from far (CarFar) is looked at: under this a door or a window begins to go
        const int PlayerFarTriangles = 26000, PlayerFarWheelTriangles = 10000;
        // the shadow shape is drawn in by this much (m), so it never darkens the body it stands in for
        const float CarShadowInset = 0.02f;
        const int CarLodsVersion = 10;

        static string CarLodStamp(CarModelLibrary.Entry entry)
        {
            var parts = new List<string>();
            parts.Add($"{entry.localPosition:F4}{entry.localRotation:F4}{entry.scale:F4}{entry.paintMaterial}");
            foreach (var filter in entry.model.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = filter.sharedMesh;
                if (m) parts.Add(AssetDatabase.GetAssetPath(m) + ":" + m.name + ":" + m.vertexCount + ":" + m.GetIndexCount(0));
            }
            return "v" + CarLodsVersion + "|" + Hash128.Compute(string.Join(";", parts));
        }

        [MenuItem("Car Party/Cars/Rebuild Parked Car LODs")]
        public static void BuildCarLods() => BuildCarLods(force: true);

        public static void BuildCarLodsIfOutOfDate() => BuildCarLods(force: false);

        static void BuildCarLods(bool force)
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library) return;
            if (!AssetDatabase.IsValidFolder(CarLodFolder)) AssetDatabase.CreateFolder(Root + "/Resources", CarLodTable.ResourceFolder);
            // one file for all of them, as it was: every model in memory for the sake of one
            AssetDatabase.DeleteAsset(CarLodFolder + ".asset");
            var coat = AssetDatabase.LoadAssetAtPath<Material>(CarLodCoatPath);
            if (!coat)
            {
                // no shade laid over the world: it would crawl over a car that drives
                coat = new Material(Shader.Find("CarParty/Map Coat")) { name = "StreetCarCoat", enableInstancing = true };
                coat.SetFloat("_Mottle", 0f);
                coat.SetFloat("_Wear", 0f);
                AssetDatabase.CreateAsset(coat, CarLodCoatPath);
            }
            var made = new List<string>();
            var wanted = new HashSet<string> { CarLodCoatPath };
            var pictures = new Dictionary<Texture, Texture2D>();
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                if (!entry.model || !entry.ownMaterials || entry.model.GetComponentInChildren<SkinnedMeshRenderer>(true)) continue;
                string path = CarLodFolder + "/" + entry.model.name + ".asset", stamp = CarLodStamp(entry);
                wanted.Add(path);
                var table = AssetDatabase.LoadAssetAtPath<CarLodTable>(path);
                if (!force && table && table.stamp == stamp) continue;
                if (!table) AssetDatabase.CreateAsset(table = ScriptableObject.CreateInstance<CarLodTable>(), path);
                foreach (var old in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (old is Mesh) Object.DestroyImmediate(old, true);
                var street = StreetCar(library, i, table, coat, pictures);
                table.street = street ?? new CarLodTable.Street();
                table.stamp = stamp;
                EditorUtility.SetDirty(table);
                if (street == null) continue;
                made.Add($"{entry.model.name} {street.body.materials.Length}+{street.wheels.Sum(w => w.materials.Length)} draws {Triangles(street.body.mesh) + street.wheels.Sum(w => Triangles(w.mesh))} tris, far {Triangles(street.far.mesh)}, player {Triangles(street.player)}");
                foreach (var mesh in street.wheels.Select(w => w.mesh).Append(street.body.mesh).Append(street.far.mesh).Append(street.player).Append(street.shadow)) DrawnOnly(mesh);
            }
            foreach (var p in pictures.Values) if (p) Object.DestroyImmediate(p);
            foreach (string guid in AssetDatabase.FindAssets("t:CarLodTable", new[] { CarLodFolder }))
                if (AssetDatabase.GUIDToAssetPath(guid) is var gone && !wanted.Contains(gone)) AssetDatabase.DeleteAsset(gone);
            if (made.Count == 0) return;
            AssetDatabase.SaveAssets();
            Debug.Log($"[CarParty] Street cars made: {made.Count}. " + string.Join(", ", made));
        }

        // nobody reads a street car's corners back in play: no second copy beside the graphics card's
        static void DrawnOnly(Mesh mesh)
        {
            var fields = new SerializedObject(mesh);
            fields.FindProperty("m_IsReadable").boolValue = false;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        static int Triangles(Mesh mesh) => Enumerable.Range(0, mesh.subMeshCount).Sum(s => (int)mesh.GetIndexCount(s)) / 3;

        static CarLodTable.Street StreetCar(CarModelLibrary library, int index, CarLodTable table, Material coat, Dictionary<Texture, Texture2D> pictures)
        {
            var holder = new GameObject("StreetCar").transform;
            try
            {
                CarVisuals.SpawnShowBody(library, index, Color.white, holder, out var wheelNodes, out var paint);
                if (wheelNodes.Length != 4 || wheelNodes.Any(w => !w)) return null;
                bool split = holder.GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith(CarDamage.PanelPrefix, System.StringComparison.OrdinalIgnoreCase));
                // under the panels, which never come off here
                bool Inner(Transform t)
                {
                    for (; t && t != holder; t = t.parent)
                        if (t.name.StartsWith(CarDamage.InnerPrefix, System.StringComparison.OrdinalIgnoreCase)) return true;
                    return false;
                }
                int WheelOf(Transform t)
                {
                    // a caliper stands still beside its wheel
                    if (t.GetComponentInParent<WheelFixedPart>()) return -1;
                    for (; t && t != holder; t = t.parent)
                    {
                        int w = System.Array.IndexOf(wheelNodes, t);
                        if (w >= 0) return w;
                    }
                    return -1;
                }
                var shown = holder.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.TryGetComponent(out MeshFilter f) && f.sharedMesh
                    && !(split && Inner(r.transform))).ToList();
                string name = library[index].model.name;
                var street = new CarLodTable.Street();
                var source = library[index].model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                    .FirstOrDefault(m => m && m.name.StartsWith(string.IsNullOrEmpty(library[index].paintMaterial) ? CarVisuals.DefaultPaintMaterial : library[index].paintMaterial));
                if (!source) return null;
                street.paintSource = source;

                CarLodTable.Part Keep(string part, IEnumerable<MeshRenderer> of, Transform frame)
                {
                    var joined = Join(of, frame.worldToLocalMatrix, out var materials);
                    joined.name = name + "_" + part;
                    int slot = materials.IndexOf(paint);
                    if (slot >= 0) materials[slot] = source;
                    if (!materials.Any(m => m && m.IsKeywordEnabled("_NORMALMAP"))) joined.tangents = null;
                    MeshLodUtility.GenerateMeshLods(joined, CarLodLevels);
                    AssetDatabase.AddObjectToAsset(joined, table);
                    return new CarLodTable.Part { mesh = joined, materials = materials.ToArray(), paint = slot };
                }
                street.body = Keep("Body", shown.Where(r => WheelOf(r.transform) < 0), holder);
                street.wheels = new CarLodTable.Part[4];
                for (int w = 0; w < 4; w++)
                {
                    // at its hub, square to the car, so it turns about the car's own axes
                    var hub = new GameObject("Hub").transform;
                    hub.SetParent(holder, false);
                    hub.position = wheelNodes[w].position;
                    int mine = w;
                    street.wheels[w] = Keep("Wheel" + w, shown.Where(r => WheelOf(r.transform) == mine), hub);
                    street.wheels[w].position = hub.localPosition;
                }
                var all = shown[0].bounds;
                foreach (var r in shown) all.Encapsulate(r.bounds);
                street.bounds = all;

                var far = FarCar(shown, holder, paint, pictures, CarFarTriangles);
                far.name = name + "_Far";
                var shade = new Mesh { name = name + "_Shadow", indexFormat = far.indexFormat };
                var normals = far.normals;
                shade.vertices = far.vertices.Select((v, i) => v - normals[i] * CarShadowInset).ToArray();
                shade.triangles = Enumerable.Range(0, far.subMeshCount).SelectMany(s => far.GetTriangles(s)).ToArray();
                shade.RecalculateBounds();
                MeshLodUtility.GenerateMeshLods(far, 2);
                AssetDatabase.AddObjectToAsset(far, table);
                AssetDatabase.AddObjectToAsset(shade, table);
                street.far = new CarLodTable.Part { mesh = far, materials = new[] { source, coat }, paint = 0 };
                street.shadow = shade;
                var hull = FarCar(shown.Where(r => WheelOf(r.transform) < 0).ToList(), holder, paint, pictures, PlayerFarTriangles);
                var wheels = FarCar(shown.Where(r => WheelOf(r.transform) >= 0).ToList(), holder, paint, pictures, PlayerFarWheelTriangles);
                street.player = Beside(hull, wheels);
                street.player.name = name + "_Player";
                Object.DestroyImmediate(hull);
                Object.DestroyImmediate(wheels);
                AssetDatabase.AddObjectToAsset(street.player, table);
                Object.DestroyImmediate(paint);
                return street;
            }
            finally
            {
                Object.DestroyImmediate(holder.gameObject);
            }
        }

        /// <summary>The parts as one mesh in a frame, a submesh to a material; a mirrored part is turned the right way out.</summary>
        static Mesh Join(IEnumerable<MeshRenderer> parts, Matrix4x4 toFrame, out List<Material> materials)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uvs = new List<Vector2>();
            materials = new List<Material>();
            var triangles = new List<List<int>>();
            foreach (var r in parts)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var matrix = toFrame * r.localToWorldMatrix;
                var turned = matrix.inverse.transpose;
                bool mirrored = matrix.determinant < 0f;
                int first = vertices.Count;
                var n = mesh.normals;
                var t = mesh.tangents;
                var uv = mesh.uv;
                vertices.AddRange(mesh.vertices.Select(v => matrix.MultiplyPoint3x4(v)));
                normals.AddRange(n.Select(v => turned.MultiplyVector(v).normalized));
                tangents.AddRange(t.Length == n.Length ? t.Select(v =>
                {
                    Vector3 along = matrix.MultiplyVector(v).normalized;
                    return new Vector4(along.x, along.y, along.z, mirrored ? -v.w : v.w);
                }) : Enumerable.Repeat(new Vector4(1f, 0f, 0f, 1f), n.Length));
                uvs.AddRange(uv.Length == n.Length ? uv : new Vector2[n.Length]);
                var own = r.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount && own.Length > 0; s++)
                {
                    var material = own[Mathf.Min(s, own.Length - 1)];
                    if (!material || mesh.GetIndexCount(s) == 0) continue;
                    int slot = materials.IndexOf(material);
                    if (slot < 0)
                    {
                        slot = materials.Count;
                        materials.Add(material);
                        triangles.Add(new List<int>());
                    }
                    var list = mesh.GetTriangles(s);
                    for (int i = 0; i < list.Length; i += 3)
                    {
                        triangles[slot].Add(first + list[i]);
                        triangles[slot].Add(first + list[mirrored ? i + 2 : i + 1]);
                        triangles[slot].Add(first + list[mirrored ? i + 1 : i + 2]);
                    }
                }
            }
            var joined = new Mesh { indexFormat = vertices.Count < 65536 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
            joined.SetVertices(vertices);
            joined.SetNormals(normals);
            joined.SetTangents(tangents);
            joined.SetUVs(0, uvs);
            joined.subMeshCount = triangles.Count;
            for (int s = 0; s < triangles.Count; s++) joined.SetTriangles(triangles[s], s);
            joined.RecalculateBounds();
            return joined;
        }

        // the whole car in two draws: its paint, and everything else with its colour in the corners (CarParty/Map Coat)
        static Mesh FarCar(List<MeshRenderer> shown, Transform holder, Material paint, Dictionary<Texture, Texture2D> pictures, int most)
        {
            var whole = Join(shown, holder.worldToLocalMatrix, out var materials);
            Vector3[] v = whole.vertices, n = whole.normals;
            var uv = whole.uv;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colours = new List<Color32>();
            var lists = new[] { new List<int>(), new List<int>() };
            var place = new Dictionary<(Vector3Int, Vector3Int, int), int>();
            for (int s = 0; s < materials.Count; s++)
            {
                bool body = materials[s] == paint;
                var tris = whole.GetTriangles(s);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    // one colour to a triangle, in few steps, so neighbours still join
                    var colour = body ? new Color32(255, 255, 255, 255)
                        : FarColour(materials[s], (uv[tris[i]] + uv[tris[i + 1]] + uv[tris[i + 2]]) / 3f, pictures);
                    var corner = new int[3];
                    for (int k = 0; k < 3; k++)
                    {
                        int at = tris[i + k];
                        var key = (Vector3Int.RoundToInt(v[at] * 500f), Vector3Int.RoundToInt(n[at] * 5f), colour.r << 24 | colour.g << 16 | colour.b << 8 | colour.a);
                        if (!place.TryGetValue(key, out corner[k]))
                        {
                            place[key] = corner[k] = vertices.Count;
                            vertices.Add(v[at]);
                            normals.Add(n[at]);
                            colours.Add(colour);
                        }
                    }
                    if (corner[0] == corner[1] || corner[1] == corner[2] || corner[0] == corner[2]) continue;
                    lists[body ? 0 : 1].AddRange(corner);
                }
            }
            Object.DestroyImmediate(whole);
            var joined = new Mesh { indexFormat = IndexFormat.UInt32 };
            joined.SetVertices(vertices);
            joined.SetNormals(normals);
            joined.SetColors(colours);
            // Unity itself crashes on an empty submesh here (wheels wear no paint)
            var filled = Enumerable.Range(0, 2).Where(s => lists[s].Count > 0).ToArray();
            joined.subMeshCount = filled.Length;
            for (int s = 0; s < filled.Length; s++) joined.SetTriangles(lists[filled[s]], s);
            MeshLodUtility.GenerateMeshLods(joined, -1);
            int level = 0;
            while (level < joined.lodCount - 1 && Enumerable.Range(0, filled.Length).Sum(s => (int)joined.GetLod(s, level).indexCount) / 3 > most) level++;
            var kept = Enumerable.Range(0, 2).Select(s => System.Array.IndexOf(filled, s) is var at && at >= 0 ? joined.GetTriangles(at, level, true) : System.Array.Empty<int>()).ToArray();
            var used = kept.SelectMany(t => t).Distinct().ToList();
            var moved = new Dictionary<int, int>();
            foreach (int at in used) moved[at] = moved.Count;
            var light = new Mesh { indexFormat = used.Count < 65536 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
            light.SetVertices(used.Select(at => vertices[at]).ToArray());
            light.SetNormals(used.Select(at => normals[at]).ToArray());
            light.SetColors(used.Select(at => colours[at]).ToArray());
            light.subMeshCount = 2;
            for (int s = 0; s < 2; s++) light.SetTriangles(kept[s].Select(at => moved[at]).ToArray(), s);
            light.RecalculateBounds();
            Object.DestroyImmediate(joined);
            return light;
        }

        // the hull's submeshes, then the wheels in one of their own
        static Mesh Beside(Mesh hull, Mesh wheels)
        {
            int first = hull.vertexCount;
            var both = new Mesh { indexFormat = first + wheels.vertexCount < 65536 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
            both.SetVertices(hull.vertices.Concat(wheels.vertices).ToArray());
            both.SetNormals(hull.normals.Concat(wheels.normals).ToArray());
            both.SetColors(hull.colors32.Concat(wheels.colors32).ToArray());
            both.subMeshCount = 3;
            both.SetTriangles(hull.GetTriangles(0), 0);
            both.SetTriangles(hull.GetTriangles(1), 1);
            both.SetTriangles(wheels.GetTriangles(0).Concat(wheels.GetTriangles(1)).Select(i => i + first).ToArray(), 2);
            both.RecalculateBounds();
            return both;
        }

        static Color32 FarColour(Material m, Vector2 uv, Dictionary<Texture, Texture2D> pictures)
        {
            string name = m.name;
            bool Has(string word) => name.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0;
            Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.color : Color.grey;
            float smooth = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.3f;
            // see-through glass as it reads from the street: lamps by their lens, windows dark
            if (m.renderQueue >= (int)RenderQueue.Transparent || Has("Glass"))
            {
                c = Has("Tail") ? new Color(0.45f, 0.03f, 0.03f) : Has("Lamp") || Has("Head") ? new Color(0.62f, 0.64f, 0.66f) : new Color(0.05f, 0.06f, 0.07f);
                smooth = 0.85f;
            }
            else if (CarTrimPalette.Is(m)) (c, smooth) = CarTrimPalette.Look(m, uv);
            else
            {
                var map = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                var picture = Picture(map, pictures);
                if (picture)
                {
                    var at = Vector2.Scale(uv, m.GetTextureScale("_BaseMap")) + m.GetTextureOffset("_BaseMap");
                    c *= picture.GetPixelBilinear(at.x, at.y, Mathf.Min(3, picture.mipmapCount - 1));
                }
            }
            byte Step(float x) => (byte)Mathf.Clamp(Mathf.RoundToInt(x * 10f) * 25 + 3, 0, 255);
            return new Color32(Step(c.r), Step(c.g), Step(c.b), (byte)Mathf.RoundToInt(Mathf.Clamp(Mathf.Round(smooth * 4f) / 4f, 0f, 0.95f) * 127f));
        }

        // read from its file: the imported one is not readable, and the upkeep may run without a graphics device
        static Texture2D Picture(Texture map, Dictionary<Texture, Texture2D> pictures)
        {
            if (!map) return null;
            if (pictures.TryGetValue(map, out var picture)) return picture;
            string path = AssetDatabase.GetAssetPath(map);
            if (File.Exists(path) && Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg")
            {
                picture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!picture.LoadImage(File.ReadAllBytes(path)))
                {
                    Object.DestroyImmediate(picture);
                    picture = null;
                }
            }
            return pictures[map] = picture;
        }
    }
}
