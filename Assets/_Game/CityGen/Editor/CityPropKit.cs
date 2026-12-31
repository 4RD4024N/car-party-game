using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cities.Game;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Cities.EditorTools
{
    /// <summary>
    /// The generated city's own street things as finished prefabs (pivot at the foot, front along +Z), each one mesh in the maps' shared coat
    /// (<see cref="CoatBaker"/>): street lamps that light the road once the map's sun is weak (<see cref="TrackFloodlight"/>), traffic lights,
    /// a car park's gate, booth and signs, fence panels, road works. Shapes are drawn here in code; run the menu after a change.
    /// </summary>
    public static class CityPropKit
    {
        const string Folder = "Assets/_Game/CityGen/Props", Meshes = Folder + "/CityProps.asset";
        const string Models = "Assets/_Game/Art/Resources/Party/";
        const string Cities = "Assets/_Game/CityGen/Cities", PanePath = Cities + "/City_Pane.mat";
        const string FenceWire = "Assets/_Game/Art/TrackKit/Materials/M_Kit_Fence.mat";

        // paints (sRGB)
        static readonly Color32 Steel = new(74, 84, 92, 255), Pale = new(176, 184, 188, 255), Dark = new(34, 38, 44, 255), White = new(236, 234, 226, 255), Red = new(206, 52, 42, 255),
            Yellow = new(246, 190, 44, 255), Blue = new(34, 92, 178, 255), Concrete = new(168, 166, 158, 255), Cream = new(232, 216, 184, 255), Glass = new(58, 88, 108, 255),
            Orange = new(236, 104, 34, 255), SandTone = new(206, 170, 112, 255), SandShade = new(184, 146, 92, 255), Warm = new(255, 196, 112, 255), Teal = new(38, 122, 132, 255),
            Stone = new(188, 180, 164, 255), StonePale = new(214, 207, 192, 255), Soil = new(92, 68, 50, 255);

        [MenuItem("Car Party/City Generator/Build Street Props (lamps, signals, gates, fences)", priority = 60)]
        public static void BuildAndUse()
        {
            Build();
            var city = CityAssets.Shore();
            Use(city.kit);
            EditorUtility.SetDirty(city.kit);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Only the lamps and traffic lights; the other props' files and the rest of the kit are left as they are.</summary>
        [MenuItem("Car Party/City Generator/Build Street Poles Only (lamps, traffic lights)", priority = 60)]
        public static void BuildPoles()
        {
            Poles();
            var kit = CityAssets.Shore().kit;
            var fresh = ScriptableObject.CreateInstance<CityKit>();
            Use(fresh);
            foreach (var kind in new[] { PropKind.Lamp, PropKind.LampDouble, PropKind.Signal }) kit.things[kit.things.FindIndex(t => t.kind == kind)] = fresh.Find(kind);
            Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssetIfDirty(kit);
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadMainAssetAtPath(Meshes));
        }

        static void Poles()
        {
            Lamp("CityLamp", false);
            Lamp("CityLampDouble", true);
            Signal();
        }

        // ---------- shapes ----------

        /// <summary>One mesh in corner colours; faces outwards, hard edges.</summary>
        public sealed class Shape
        {
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<Color32> colours = new();
            readonly List<Vector2> uvs = new();
            readonly List<int> coat = new(), wire = new(), pane = new();
            public bool Wired => wire.Count > 0;

            /// <summary>Smoothness (0..1), or a lamp's brightness (0..4) as the coat reads it.</summary>
            static Color32 As(Color32 c, float smooth, float lamp)
            {
                c.a = (byte)Mathf.RoundToInt(255f * (lamp > 0f ? 0.51f + 0.49f * Mathf.Clamp01(lamp / 4f) : Mathf.Clamp(smooth, 0f, 0.96f) * 0.5f));
                return c;
            }

            public void Face(Color32 colour, float smooth, float lamp, params Vector3[] p)
            {
                var normal = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
                int from = vertices.Count;
                foreach (var v in p)
                {
                    vertices.Add(v);
                    normals.Add(normal);
                    colours.Add(As(colour, smooth, lamp));
                    uvs.Add(Vector2.zero);
                }
                for (int i = 1; i < p.Length - 1; i++) coat.AddRange(new[] { from, from + i, from + i + 1 });
            }

            /// <summary>A box, narrower at the top by <paramref name="taper"/> (0..1).</summary>
            public void Box(Vector3 middle, Vector3 size, Color32 colour, Quaternion? turn = null, float smooth = 0.3f, float lamp = 0f, float taper = 0f)
            {
                var q = turn ?? Quaternion.identity;
                Vector3 P(float x, float y, float z) => middle + q * Vector3.Scale(new Vector3(y > 0f ? x * (1f - taper) : x, y, y > 0f ? z * (1f - taper) : z), size * 0.5f);
                Vector3 a = P(-1, -1, -1), b = P(1, -1, -1), c = P(1, -1, 1), d = P(-1, -1, 1), e = P(-1, 1, -1), f = P(1, 1, -1), g = P(1, 1, 1), h = P(-1, 1, 1);
                Face(colour, smooth, lamp, a, e, f, b);
                Face(colour, smooth, lamp, b, f, g, c);
                Face(colour, smooth, lamp, c, g, h, d);
                Face(colour, smooth, lamp, d, h, e, a);
                Face(colour, smooth, lamp, e, h, g, f);
                Face(colour, smooth, lamp, a, b, c, d);
            }

            /// <summary>A round bar from <paramref name="a"/> to <paramref name="b"/>, its far end closed.</summary>
            public void Bar(Vector3 a, Vector3 b, float ra, float rb, Color32 colour, int sides = 8, float smooth = 0.35f, float lamp = 0f)
            {
                var q = Quaternion.LookRotation(b - a, Mathf.Abs((b - a).normalized.y) > 0.9f ? Vector3.forward : Vector3.up);
                Vector3 On(int i, float r) => q * new Vector3(Mathf.Cos(i * Mathf.PI * 2f / sides), Mathf.Sin(i * Mathf.PI * 2f / sides), 0f) * r;
                var cap = new Vector3[sides];
                for (int i = 0; i < sides; i++)
                {
                    if (rb > 0.001f) Face(colour, smooth, lamp, a + On(i, ra), a + On(i + 1, ra), b + On(i + 1, rb), b + On(i, rb));
                    else Face(colour, smooth, lamp, a + On(i, ra), a + On(i + 1, ra), b);
                    cap[i] = b + On(i, rb);
                }
                if (rb > 0.001f) Face(colour, smooth, lamp, cap);
            }

            /// <summary>A shape turned about its own +Y: (radius, height, colour from here on), up its outside, over the top and down its inside. Round to the
            /// light all about, hard edges between the steps.</summary>
            public void Turned(Vector3 at, Quaternion turn, int sides, float smooth, params (float r, float y, Color32 colour)[] line) => Turned(at, turn, sides, smooth, 0f, line);

            public void Turned(Vector3 at, Quaternion turn, int sides, float smooth, float lamp, params (float r, float y, Color32 colour)[] line)
            {
                for (int k = 0; k < line.Length - 1; k++)
                {
                    var (a, b) = (line[k], line[k + 1]);
                    var lean = new Vector2(b.y - a.y, a.r - b.r).normalized;
                    int from = vertices.Count;
                    for (int i = 0; i <= sides; i++)
                    {
                        float angle = i * Mathf.PI * 2f / sides;
                        var out1 = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                        foreach (var (r, y, _) in new[] { a, b })
                        {
                            vertices.Add(at + turn * (out1 * r + Vector3.up * y));
                            normals.Add(turn * (out1 * lean.x + Vector3.up * lean.y));
                            colours.Add(As(a.colour, smooth, lamp));
                            uvs.Add(Vector2.zero);
                        }
                        if (i < sides) coat.AddRange(new[] { from + i * 2, from + i * 2 + 1, from + i * 2 + 2, from + i * 2 + 2, from + i * 2 + 1, from + i * 2 + 3 });
                    }
                }
            }

            /// <summary>A pipe along a line, round to the light all about and round its bends; closed at the far end.</summary>
            public void Tube(IReadOnlyList<Vector3> line, float r0, float r1, Color32 colour, int sides, float smooth = 0.42f)
            {
                int from = vertices.Count, n = line.Count;
                var across = Vector3.zero;
                for (int k = 0; k < n; k++)
                {
                    Vector3 along = (line[Mathf.Min(k + 1, n - 1)] - line[Mathf.Max(k - 1, 0)]).normalized;
                    // carried on from ring to ring: it never twists
                    if (k == 0) across = Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up;
                    across = Vector3.ProjectOnPlane(across, along).normalized;
                    Vector3 up = Vector3.Cross(along, across);
                    float r = Mathf.Lerp(r0, r1, k / (n - 1f));
                    for (int i = 0; i <= sides; i++)
                    {
                        float angle = i * Mathf.PI * 2f / sides;
                        var out1 = across * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                        vertices.Add(line[k] + out1 * r);
                        normals.Add(out1);
                        colours.Add(As(colour, smooth, 0f));
                        uvs.Add(Vector2.zero);
                        if (k == 0 || i == sides) continue;
                        int a = from + (k - 1) * (sides + 1) + i, b = a + sides + 1;
                        coat.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                    }
                }
                int last = vertices.Count - sides - 1;
                var end = new Vector3[sides];
                for (int i = 0; i < sides; i++) end[i] = vertices[last + i];
                Face(colour, smooth, 0f, end);
            }

            /// <summary>A slab with rounded corners looking along its own +Z: at each step (depth, how far its rim is drawn in), its rim round to the light, its front
            /// and back flat.</summary>
            public void Rounded(Vector3 middle, Quaternion turn, Vector2 size, float corner, int cuts, Color32 colour, float smooth, float lamp, params (float z, float inset)[] steps)
            {
                int n = 4 * (cuts + 1);
                (Vector3 p, Vector3 out1) On(int i, float z, float inset)
                {
                    int c = i % n / (cuts + 1);
                    float angle = (c + i % n % (cuts + 1) / (float)cuts) * Mathf.PI * 0.5f, r = Mathf.Max(0.001f, corner - inset);
                    var dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    var centre = new Vector3((c is 0 or 3 ? 1f : -1f) * (size.x * 0.5f - corner), (c < 2 ? 1f : -1f) * (size.y * 0.5f - corner), z);
                    return (centre + dir * r, dir);
                }
                for (int k = 0; k + 1 < steps.Length; k++)
                {
                    var (a, b) = (steps[k], steps[k + 1]);
                    var lean = new Vector2(b.z - a.z, b.inset - a.inset).normalized;
                    int from = vertices.Count;
                    for (int i = 0; i <= n; i++)
                    {
                        foreach (var (z, inset) in new[] { a, b })
                        {
                            var (p, out1) = On(i, z, inset);
                            vertices.Add(middle + turn * p);
                            normals.Add(turn * (out1 * lean.x + Vector3.forward * lean.y));
                            colours.Add(As(colour, smooth, lamp));
                            uvs.Add(Vector2.zero);
                        }
                        if (i < n) coat.AddRange(new[] { from + i * 2, from + i * 2 + 2, from + i * 2 + 1, from + i * 2 + 1, from + i * 2 + 2, from + i * 2 + 3 });
                    }
                }
                var (first, end) = (steps[0], steps[^1]);
                Face(colour, smooth, lamp, Enumerable.Range(0, n).Select(i => middle + turn * On(i, end.z, end.inset).p).ToArray());
                Face(colour, smooth, lamp, Enumerable.Range(0, n).Select(i => middle + turn * On(n - i, first.z, first.inset).p).ToArray());
            }

            /// <summary>A sun hood over a round lens: the upper part of a pipe along +Z, seen from both sides, shorter towards its ends.</summary>
            public void Hood(Vector3 middle, float radius, float length, Color32 colour, int cuts)
            {
                const float from = -0.1f, to = 1.1f;
                Vector3 On(int i, bool front, float r)
                {
                    float t = i / (float)cuts, angle = Mathf.Lerp(from, to, t) * Mathf.PI, z = front ? length * (0.45f + 0.55f * Mathf.Sin(t * Mathf.PI)) : 0f;
                    return middle + new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, z);
                }
                foreach (bool outside in new[] { true, false })
                {
                    int first = vertices.Count;
                    float r = outside ? radius : radius - 0.012f;
                    for (int i = 0; i <= cuts; i++)
                    {
                        float angle = Mathf.Lerp(from, to, i / (float)cuts) * Mathf.PI;
                        var normal = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * (outside ? 1f : -1f);
                        foreach (bool front in new[] { false, true })
                        {
                            vertices.Add(On(i, front, r));
                            normals.Add(normal);
                            colours.Add(As(colour, 0.3f, 0f));
                            uvs.Add(Vector2.zero);
                        }
                        if (i == cuts) continue;
                        int a = first + i * 2;
                        coat.AddRange(outside ? new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 } : new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
                    }
                }
            }

            /// <summary>A flat disc looking along +Z.</summary>
            public void Disc(Vector3 middle, float radius, Color32 colour, float lamp = 0f, int sides = 12)
            {
                var ring = new Vector3[sides];
                for (int i = 0; i < sides; i++) ring[i] = middle + new Vector3(Mathf.Cos(i * Mathf.PI * 2f / sides), Mathf.Sin(i * Mathf.PI * 2f / sides), 0f) * radius;
                Face(colour, 0.6f, lamp, ring);
            }

            /// <summary>Wire netting in the YZ plane, its uvs in metres.</summary>
            public void Net(Vector3 a, Vector3 b, float height)
            {
                int from = vertices.Count;
                float length = Vector3.Distance(a, b);
                var normal = Vector3.Cross(Vector3.up, b - a).normalized;
                foreach (var (p, uv) in new[] { (a, new Vector2(0f, 0f)), (a + Vector3.up * height, new Vector2(0f, height)), (b + Vector3.up * height, new Vector2(length, height)), (b, new Vector2(length, 0f)) })
                {
                    vertices.Add(p);
                    normals.Add(normal);
                    colours.Add(new Color32(255, 255, 255, 80));
                    uvs.Add(uv);
                }
                wire.AddRange(new[] { from, from + 1, from + 2, from, from + 2, from + 3 });
            }

            /// <summary>A see-through pane.</summary>
            public void Pane(params Vector3[] p)
            {
                int from = coat.Count;
                Face(White, 0.9f, 0f, p);
                pane.AddRange(coat.GetRange(from, coat.Count - from));
                coat.RemoveRange(from, coat.Count - from);
            }

            /// <summary>A flat shape (corners in x, y seen from +Z, counter-clockwise, no hollows) as thick as <paramref name="depth"/>, turned by <paramref name="turn"/> about <paramref name="middle"/>.</summary>
            public void Slab(Vector3 middle, Vector2[] shape, float depth, Color32 colour, Quaternion? turn = null, float smooth = 0.3f)
            {
                var q = turn ?? Quaternion.identity;
                Vector3 P(int i, float z) => middle + q * new Vector3(shape[i % shape.Length].x, shape[i % shape.Length].y, z);
                int n = shape.Length;
                Face(colour, smooth, 0f, Enumerable.Range(0, n).Select(i => P(i, depth * 0.5f)).ToArray());
                Face(colour, smooth, 0f, Enumerable.Range(0, n).Select(i => P(n - i, -depth * 0.5f)).ToArray());
                for (int i = 0; i < n; i++) Face(colour, smooth, 0f, P(i + 1, depth * 0.5f), P(i, depth * 0.5f), P(i, -depth * 0.5f), P(i + 1, -depth * 0.5f));
            }

            /// <summary>The mesh, not kept anywhere: for kits that keep their own (the car parks').</summary>
            public Mesh Loose(string name)
            {
                var second = wire.Count > 0 ? wire : pane;
                var mesh = new Mesh { name = name, vertices = vertices.ToArray(), normals = normals.ToArray(), colors32 = colours.ToArray(), uv = uvs.ToArray(),
                    indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16, subMeshCount = second.Count > 0 ? 2 : 1 };
                mesh.SetTriangles(coat, 0);
                if (second.Count > 0) mesh.SetTriangles(second, 1);
                mesh.RecalculateBounds();
                return mesh;
            }

            public Mesh Mesh(string name) => Store(Loose(name));
        }

        static GameObject Part(Transform parent, string name, Shape shape, bool lit = false, bool shadow = true)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            var mesh = shape.Mesh(parent ? parent.root.name + "_" + name : name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var coat = CoatBaker.Coat(lit);
            renderer.sharedMaterials = mesh.subMeshCount > 1 ? new[] { coat, AssetDatabase.LoadAssetAtPath<Material>(shape.Wired ? FenceWire : PanePath) } : new[] { coat };
            renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>A mesh into the props' file under its name. One there already is filled again through the mesh's own calls and keeps its identity: copied over
        /// as an asset, it would go on being drawn with its old shape until the editor is started anew.</summary>
        static Mesh Store(Mesh mesh)
        {
            var old = AssetDatabase.LoadAllAssetsAtPath(Meshes).OfType<Mesh>().FirstOrDefault(m => m.name == mesh.name);
            if (!old) return CoatBaker.Store(mesh, Meshes);
            old.Clear();
            old.indexFormat = mesh.indexFormat;
            old.vertices = mesh.vertices;
            old.normals = mesh.normals;
            old.tangents = mesh.tangents;
            old.colors32 = mesh.colors32;
            old.uv = mesh.uv;
            old.uv3 = mesh.uv3;
            old.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) old.SetTriangles(mesh.GetTriangles(i), i);
            old.RecalculateBounds();
            old.UploadMeshData(false);
            EditorUtility.SetDirty(old);
            Object.DestroyImmediate(mesh);
            return old;
        }

        static void Save(GameObject go)
        {
            PrefabUtility.SaveAsPrefabAsset(go, $"{Folder}/{go.name}.prefab");
            Object.DestroyImmediate(go);
        }

        // ---------- the things ----------

        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            // the booth's and the digger's glass
            CityDress.Materials(CityAssets.Shore().kit);
            Poles();
            Gate();
            Booth();
            ParkingSign();
            PayMachine();
            WorkSign();
            Sand();
            Spoil();
            Bricks();
            Pipes();
            Fountain();
            Jersey();
            Cone();
            Goal();
            Fences();
            Beacon();
            Bollard();
            StopSign();
            Excavator();
            Planter();
            GardenGate();
            MenuBoard();
            Bin();
            PoliceSign();
            Flag();
            AssetDatabase.SaveAssets();
        }

        const float LampHeight = 7.4f, Reach = 2.3f;
        /// <summary>Street poles are as thin as this from the ground up (m): what a car runs down looks it.</summary>
        const float PoleRadius = 0.07f;

        /// <summary>The fine model near, the plain one far off (CityMap sets how far); what tells it from afar, its light and colours, is in both.
        /// The plain one goes by <paramref name="shared"/> renderers too.</summary>
        static void Steps(GameObject go, Shape far, params Renderer[] shared)
        {
            var plain = Part(go.transform, "Far", far);
            var group = go.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.15f, shared.Prepend(go.GetComponent<Renderer>()).ToArray()), new LOD(0.02f, shared.Prepend(plain.GetComponent<Renderer>()).ToArray()) });
            group.RecalculateBounds();
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
        }

        // straight up, then over in one round bend
        static List<Vector3> Bent(float straight, Vector3 towards, float rise, float reach, int cuts)
        {
            var line = new List<Vector3> { Vector3.zero, Vector3.up * straight };
            for (int i = 1; i <= cuts; i++)
            {
                float angle = i * Mathf.PI * 0.5f / cuts;
                line.Add(Vector3.up * (straight + Mathf.Sin(angle) * rise) + towards * ((1f - Mathf.Cos(angle)) * reach));
            }
            return line;
        }

        static void Lamp(string name, bool both)
        {
            Shape Draw(bool near)
            {
                var s = new Shape();
                int sides = near ? 10 : 4;
                foreach (float z in both ? new[] { 1f, -1f } : new[] { 1f })
                {
                    // a little into the head, which lies level on it
                    var line = Bent(LampHeight - 1.35f, Vector3.forward * z, 1.45f, Reach - 0.75f, near ? 7 : 3);
                    line.Add(line[^1] + Vector3.forward * (z * 0.4f));
                    // the second arm leaves the pole where it begins to bend
                    if (z < 0f) line.RemoveAt(0);
                    s.Tube(line, PoleRadius, 0.05f, Steel, sides);
                    var head = new Vector3(0f, LampHeight + 0.06f, z * Reach);
                    if (near)
                    {
                        s.Rounded(head, Quaternion.Euler(-90f, 0f, 0f), new Vector2(0.44f, 1.16f), 0.2f, 3, Steel, 0.42f, 0f, (0f, 0.02f), (0.03f, 0f), (0.09f, 0.015f), (0.14f, 0.06f), (0.165f, 0.13f));
                        s.Rounded(head, Quaternion.Euler(90f, 0f, 0f), new Vector2(0.34f, 0.92f), 0.16f, 3, Warm, 0.6f, 1.7f, (-0.005f, 0f), (0.02f, 0.015f), (0.035f, 0.06f));
                    }
                    else
                    {
                        s.Box(head + Vector3.up * 0.075f, new Vector3(0.42f, 0.15f, 1.12f), Steel, taper: 0.3f);
                        s.Face(Warm, 0.6f, 1.7f, head + new Vector3(-0.17f, -0.03f, -0.46f), head + new Vector3(0.17f, -0.03f, -0.46f), head + new Vector3(0.17f, -0.03f, 0.46f), head + new Vector3(-0.17f, -0.03f, 0.46f));
                    }
                }
                Band(s, near ? 10 : 4);
                return s;
            }
            var go = Part(null, name, Draw(true));
            Steps(go, Draw(false));
            var light = new GameObject("Lamp").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.transform.SetLocalPositionAndRotation(new Vector3(0f, LampHeight - 0.1f, both ? 0f : Reach), Quaternion.Euler(both ? 90f : 80f, 0f, 0f));
            light.type = LightType.Spot;
            light.color = new Color(1f, 0.83f, 0.58f);
            light.spotAngle = both ? 146f : 132f;
            light.innerSpotAngle = 60f;
            float intensity = both ? 95f : 70f, range = both ? 24f : 20f;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.enabled = false; // TrackFloodlight's, once it is dark
            go.AddComponent<TrackFloodlight>().Set(light, intensity, range, 120f);
            var lies = new List<(Vector3, Vector3)> { (new Vector3(0f, LampHeight + 0.06f, Reach), new Vector3(0.44f, 0.2f, 1.16f)) };
            if (both) lies.Add((new Vector3(0f, LampHeight + 0.06f, -Reach), new Vector3(0.44f, 0.2f, 1.16f)));
            Falls(go, lies.ToArray());
            Save(go);
        }

        // one a car can run down, and the boxes its heads lie on then
        static void Falls(GameObject go, params (Vector3 middle, Vector3 size)[] heads)
        {
            var lies = new GameObject("Fallen");
            lies.transform.SetParent(go.transform, false);
            foreach (var (middle, size) in heads)
            {
                var box = lies.AddComponent<BoxCollider>();
                (box.center, box.size) = (middle, size);
            }
            lies.SetActive(false);
            go.AddComponent<CityPole>().Set(lies);
        }

        /// <summary>The yellow sleeve at bumper height that all poles share which a car can run down.</summary>
        static void Band(Shape s, int sides)
        {
            const float r = PoleRadius + 0.006f;
            if (sides > 4) s.Turned(Vector3.zero, Quaternion.identity, sides, 0.35f, (PoleRadius, 0.62f, Yellow), (r, 0.63f, Yellow), (r, 0.87f, Yellow), (PoleRadius, 0.88f, Yellow));
            // far off just its colour
            else s.Turned(Vector3.zero, Quaternion.identity, sides, 0.35f, (r + 0.004f, 0.62f, Yellow), (r + 0.004f, 0.88f, Yellow));
        }

        static readonly Color32[] LensOn = { new(255, 24, 14, 255), new(255, 150, 10, 255), new(6, 226, 70, 255) }, LensOff = { new(84, 24, 22, 255), new(88, 62, 20, 255), new(18, 74, 46, 255) };

        // the pole at the kerb, one head low on it and one over the lane; the drivers it speaks to look at its front
        static void Signal()
        {
            const float arm = 4.3f, lens = 0.17f, gap = 0.46f;
            var heads = new[] { new Vector3(0f, 3.1f, 0.22f), new Vector3(arm, 5.9f, 0.16f) };
            Vector3 Lens(Vector3 head, int i) => head + new Vector3(0f, gap - gap * i, 0f);
            Shape Draw(bool near)
            {
                var s = new Shape();
                int sides = near ? 10 : 4;
                var line = Bent(5.1f, Vector3.right, 0.9f, 0.9f, near ? 7 : 3);
                line.Add(new Vector3(arm + 0.25f, 6.08f, 0f));
                s.Tube(line, PoleRadius, 0.055f, Steel, sides);
                Band(s, sides);
                foreach (var head in heads)
                {
                    if (!near)
                    {
                        // a pale rim makes the head stand out against the houses
                        s.Box(head - Vector3.forward * 0.03f, new Vector3(0.84f, 1.76f, 0.03f), White);
                        s.Box(head + Vector3.forward * 0.09f, new Vector3(0.74f, 1.66f, 0.2f), Dark);
                        for (int i = 0; i < 3; i++) s.Disc(Lens(head, i) + Vector3.forward * 0.195f, lens, LensOff[i], 0f, 6);
                        continue;
                    }
                    s.Rounded(head - Vector3.forward * 0.045f, Quaternion.identity, new Vector2(0.84f, 1.76f), 0.16f, 4, White, 0.35f, 0f, (0f, 0f), (0.03f, 0f));
                    s.Rounded(head - Vector3.forward * 0.015f, Quaternion.identity, new Vector2(0.75f, 1.67f), 0.13f, 4, Dark, 0.35f, 0f, (0f, 0f), (0.03f, 0f));
                    s.Rounded(head, Quaternion.identity, new Vector2(0.46f, 1.44f), 0.12f, 4, Dark, 0.4f, 0f, (0f, 0f), (0.15f, 0f), (0.185f, 0.012f), (0.2f, 0.04f));
                    // what holds it to the pole
                    s.Box(head + new Vector3(0f, 0.1f, -0.1f), new Vector3(0.09f, 0.12f, 0.16f), Steel);
                    for (int i = 0; i < 3; i++)
                    {
                        var at = Lens(head, i) + Vector3.forward * 0.2f;
                        s.Turned(at, Quaternion.Euler(90f, 0f, 0f), 14, 0.6f, (lens, 0f, LensOff[i]), (lens * 0.8f, 0.018f, LensOff[i]), (lens * 0.45f, 0.03f, LensOff[i]), (0f, 0.034f, LensOff[i]));
                        s.Hood(at, lens + 0.03f, 0.24f, Dark, 8);
                    }
                }
                return s;
            }
            var go = Part(null, "CitySignal", Draw(true));
            var lit = new GameObject[3];
            for (int i = 0; i < 3; i++)
            {
                var glass = new Shape();
                float shine = i == 0 ? 0.9f : 0.6f;
                foreach (var head in heads)
                    glass.Turned(Lens(head, i) + Vector3.forward * 0.206f, Quaternion.Euler(90f, 0f, 0f), 14, 0.6f, shine, (lens + 0.004f, 0f, LensOn[i]), (lens * 0.8f, 0.02f, LensOn[i]), (0f, 0.038f, LensOn[i]));
                lit[i] = Part(go.transform, new[] { "Red", "Amber", "Green" }[i], glass, true, false);
            }
            // the lights themselves are the same near and far
            Steps(go, Draw(false), lit.Select(l => (Renderer)l.GetComponent<MeshRenderer>()).ToArray());
            for (int i = 0; i < 3; i++) lit[i].SetActive(i == 0);
            go.AddComponent<CitySignal>().Lenses(lit[0], lit[1], lit[2]);
            Falls(go, heads.Select(h => (h + Vector3.forward * 0.08f, new Vector3(0.84f, 1.76f, 0.26f))).ToArray());
            Save(go);
        }

        const float ArmLength = 3.3f;

        static void Gate()
        {
            var s = new Shape();
            s.Box(new Vector3(0f, 0.55f, 0f), new Vector3(0.36f, 1.1f, 0.42f), Yellow);
            s.Box(new Vector3(0f, 1.14f, 0f), new Vector3(0.42f, 0.1f, 0.48f), Dark);
            s.Box(new Vector3(0f, 0.7f, 0.215f), new Vector3(0.22f, 0.28f, 0.02f), Dark);
            s.Disc(new Vector3(0f, 0.72f, 0.23f), 0.07f, LensOn[2], 2.2f, 8);
            var go = Part(null, "CityGate", s);
            var pivot = new GameObject("Arm").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0f, 0.95f, 0.28f);
            // along its own +Z, laid along the pivot's +X
            var bar = new Shape();
            const int bands = 6;
            for (int i = 0; i < bands; i++) bar.Box(new Vector3(0f, 0f, ArmLength * ((i + 0.5f) / bands - 0.5f)), new Vector3(0.07f, 0.15f, ArmLength / bands), i % 2 == 0 ? Red : White);
            var arm = Part(go.transform, "Bar", bar);
            arm.transform.SetParent(pivot, false);
            arm.transform.SetLocalPositionAndRotation(new Vector3(ArmLength * 0.5f + 0.1f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
            arm.AddComponent<BoxCollider>().size = new Vector3(0.12f, 0.3f, ArmLength);
            var knock = arm.AddComponent<CityKnockable>();
            knock.Setup(4.5f, 9f, Audio.ImpactSound.Wood, null, null, true);
            go.AddComponent<CityGate>().Set(pivot, knock);
            Save(go);
        }

        static void Booth()
        {
            var s = new Shape();
            // on an island of its own, its ends striped
            s.Box(new Vector3(0f, 0.08f, -0.6f), new Vector3(2.1f, 0.16f, 5f), Concrete);
            for (int i = 0; i < 6; i++) s.Box(new Vector3(-0.875f + 0.35f * i, 0.1f, 1.92f), new Vector3(0.35f, 0.18f, 0.1f), i % 2 == 0 ? Yellow : Dark);
            s.Box(new Vector3(0f, 0.65f, 0f), new Vector3(1.8f, 1f, 2f), Blue);
            s.Box(new Vector3(0f, 1.2f, 0f), new Vector3(1.88f, 0.12f, 2.08f), White);
            // glass all round; inside a counter, a till and a chair
            foreach (float m in new[] { 1f, -1f })
            {
                Vector3 G(float x, float y, float z) => new(x * m, y, z * m);
                s.Pane(G(-0.83f, 1.25f, 0.93f), G(0.83f, 1.25f, 0.93f), G(0.83f, 2.2f, 0.93f), G(-0.83f, 2.2f, 0.93f));
                s.Pane(G(0.83f, 1.25f, 0.93f), G(0.83f, 1.25f, -0.93f), G(0.83f, 2.2f, -0.93f), G(0.83f, 2.2f, 0.93f));
            }
            s.Box(new Vector3(0f, 1.27f, 0f), new Vector3(1.64f, 0.02f, 1.84f), Warm, lamp: 0.5f);
            s.Box(new Vector3(0.35f, 1.34f, 0.55f), new Vector3(0.9f, 0.14f, 0.5f), Cream);
            s.Box(new Vector3(0.4f, 1.55f, 0.55f), new Vector3(0.42f, 0.32f, 0.1f), Dark);
            s.Box(new Vector3(-0.2f, 1.6f, -0.45f), new Vector3(0.5f, 0.66f, 0.12f), Red);
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f }) s.Box(new Vector3(x * 0.83f, 1.75f, z * 0.93f), new Vector3(0.14f, 1f, 0.14f), White);
            foreach (float x in new[] { -1f, 1f }) s.Box(new Vector3(x * 0.84f, 1.75f, 0.1f), new Vector3(0.06f, 1f, 0.08f), White);
            // the lamp under the eaves shows who is in at night
            s.Box(new Vector3(0f, 2.22f, 0f), new Vector3(1.72f, 0.07f, 1.92f), Warm, lamp: 2.6f);
            s.Box(new Vector3(0f, 2.36f, 0f), new Vector3(2.4f, 0.22f, 2.6f), White, taper: 0.06f);
            s.Box(new Vector3(0f, 2.5f, 0f), new Vector3(1.6f, 0.1f, 1.8f), Blue);
            Save(Part(null, "CityBooth", s));
        }

        static void ParkingSign()
        {
            var s = new Shape();
            s.Bar(Vector3.zero, Vector3.up * 3f, 0.11f, 0.09f, Steel);
            s.Box(new Vector3(0f, 3.7f, 0f), new Vector3(1.6f, 1.6f, 0.16f), White);
            foreach (float z in new[] { 1f, -1f })
            {
                s.Box(new Vector3(0f, 3.7f, z * 0.06f), new Vector3(1.46f, 1.46f, 0.07f), Blue);
                // a P, read from its own side
                void Bit(float x, float y, float w, float h) => s.Box(new Vector3(-z * x, 3.7f + y, z * 0.1f), new Vector3(w, h, 0.03f), White, lamp: 1.6f);
                Bit(-0.26f, 0f, 0.22f, 1.1f);
                Bit(0.08f, 0.45f, 0.5f, 0.2f);
                Bit(0.08f, 0f, 0.5f, 0.2f);
                Bit(0.34f, 0.225f, 0.2f, 0.45f);
            }
            Save(Part(null, "CityParkingSign", s));
        }

        static void PayMachine()
        {
            var s = new Shape();
            s.Box(new Vector3(0f, 0.8f, 0f), new Vector3(0.66f, 1.6f, 0.5f), Teal);
            s.Box(new Vector3(0f, 1.66f, 0f), new Vector3(0.76f, 0.12f, 0.6f), White);
            s.Box(new Vector3(0f, 1.3f, 0.25f), new Vector3(0.44f, 0.3f, 0.03f), new Color32(150, 220, 255, 255), lamp: 1.6f);
            s.Box(new Vector3(0f, 0.95f, 0.25f), new Vector3(0.44f, 0.2f, 0.03f), Dark);
            Save(Part(null, "CityPayMachine", s));
        }

        static void WorkSign()
        {
            var s = new Shape();
            // a triangle, its point up, on two legs and a weight
            void Triangle(float size, float z, float depth, Color32 colour)
            {
                Vector3 a = new(-size * 0.5f, 1.35f - size * 0.29f, z), b = new(size * 0.5f, 1.35f - size * 0.29f, z), c = new(0f, 1.35f + size * 0.577f, z), back = Vector3.back * depth;
                s.Face(colour, 0.4f, 0f, a, b, c);
                if (depth <= 0f) return;
                s.Face(Steel, 0.3f, 0f, b + back, a + back, c + back);
                s.Face(colour, 0.4f, 0f, b, a, a + back, b + back);
                s.Face(colour, 0.4f, 0f, c, b, b + back, c + back);
                s.Face(colour, 0.4f, 0f, a, c, c + back, a + back);
            }
            Triangle(1.6f, 0.04f, 0.08f, Red);
            Triangle(1.12f, 0.05f, 0f, Yellow);
            s.Box(new Vector3(0f, 1.52f, 0.055f), new Vector3(0.12f, 0.46f, 0.02f), Dark);
            s.Box(new Vector3(0f, 1.17f, 0.055f), new Vector3(0.13f, 0.13f, 0.02f), Dark);
            foreach (float x in new[] { -0.45f, 0.45f }) s.Bar(new Vector3(x, 0f, -0.05f), new Vector3(x, 1.1f, -0.05f), 0.05f, 0.05f, Steel, 6);
            s.Box(new Vector3(0f, 0.09f, -0.05f), new Vector3(1.3f, 0.18f, 0.45f), Orange);
            s.Box(new Vector3(0f, 2.36f, -0.02f), new Vector3(0.2f, 0.16f, 0.14f), Dark);
            var go = Part(null, "CityWorkSign", s);
            var lens = new Shape();
            lens.Box(new Vector3(0f, 2.53f, -0.02f), new Vector3(0.26f, 0.24f, 0.18f), LensOn[1], lamp: 3f, taper: 0.2f);
            var off = new Shape();
            off.Box(new Vector3(0f, 2.53f, -0.02f), new Vector3(0.26f, 0.24f, 0.18f), LensOff[1], smooth: 0.7f, taper: 0.2f);
            var on = Part(go.transform, "On", lens, true, false);
            var dead = Part(go.transform, "Off", off, false, false);
            dead.SetActive(false);
            go.AddComponent<CityBlink>().Set(on, dead, 1.1f);
            Save(go);
        }

        static void Sand() => Heap("CitySand", "City_Sand", 1.75f, 1.3f, 3);
        static void Spoil() => Heap("CitySpoil", "City_Site", 2.3f, 1.55f, 8);

        /// <summary>A tipped heap at the slope loose ground rests at, in the ground's own material; its collider is a steep-sided block of the same outline.</summary>
        static void Heap(string name, string material, float radius, float height, int seed)
        {
            const int sides = 26, rings = 8;
            List<Vector3> v = new() { };
            var t = new List<int>();
            float Out(float a) => 0.86f + 0.24f * Mathf.PerlinNoise(seed + Mathf.Cos(a) * 1.1f + 5f, seed + Mathf.Sin(a) * 1.1f + 5f);
            // tipped twice: a second, lower top beside the first
            var second = new Vector2(Mathf.Cos(seed), Mathf.Sin(seed)) * (radius * 0.42f);
            float High(Vector2 p, float share)
            {
                float one = Mathf.Max(0f, 1f - share), two = Mathf.Max(0f, 0.72f - Vector2.Distance(p, second) / radius);
                float top = Mathf.Max(one, two) + 0.35f * Mathf.Min(one, two);
                // blunt on top, running out at the foot
                top = top > 0.78f ? 0.78f + (top - 0.78f) * 0.45f : top;
                return height * (top * 1.12f + 0.13f * (Mathf.PerlinNoise(p.x * 1.9f + seed + 9f, p.y * 1.9f + 9f) - 0.5f) * Mathf.Clamp01((1f - share) * 4f));
            }
            for (int k = 0; k <= rings; k++)
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides, share = k / (float)rings;
                    var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius * share * Out(a));
                    v.Add(new Vector3(p.x, k == rings ? -0.16f : High(p, share), p.y));
                }
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < sides; i++)
                {
                    int a = k * sides + i, b = k * sides + (i + 1) % sides, c = a + sides, e = b + sides;
                    if (k > 0) t.AddRange(new[] { a, b, c });
                    t.AddRange(new[] { b, e, c });
                }
            // all the first ring's corners are the top itself
            for (int i = 0; i < t.Count; i++) if (t[i] < sides) t[i] = 0;
            var mesh = new Mesh { name = name, vertices = v.ToArray(), triangles = t.ToArray(), colors32 = v.Select(_ => new Color32(255, 255, 255, 255)).ToArray(),
                uv = v.Select(p => new Vector2(50f, p.x + p.z)).ToArray(), uv3 = v.Select(_ => new Vector2(2.4f, 50f)).ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh = Store(mesh);
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{Cities}/{material}.mat");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            // the ground's material casts no shadow: the coat does it
            var shadow = new GameObject("Shadow");
            shadow.transform.SetParent(go.transform, false);
            shadow.AddComponent<MeshFilter>().sharedMesh = mesh;
            var dark = shadow.AddComponent<MeshRenderer>();
            dark.sharedMaterial = CoatBaker.Coat();
            dark.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            Round(go, name + "_Solid", 12, (radius * 0.74f, -0.3f), (radius * 0.66f, height * 0.62f));
            Save(go);
        }

        /// <summary>A convex collider turned about the middle: (radius, height) from the bottom up.</summary>
        static void Round(GameObject go, string name, int sides, params (float r, float y)[] rings)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            foreach (var (r, y) in rings)
                for (int i = 0; i < sides; i++) v.Add(new Vector3(Mathf.Cos(i * Mathf.PI * 2f / sides) * r, y, Mathf.Sin(i * Mathf.PI * 2f / sides) * r));
            for (int k = 0; k < rings.Length - 1; k++)
                for (int i = 0; i < sides; i++)
                {
                    int a = k * sides + i, b = k * sides + (i + 1) % sides;
                    t.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
                }
            int top = (rings.Length - 1) * sides;
            for (int i = 1; i < sides - 1; i++) t.AddRange(new[] { 0, i, i + 1, top, top + i + 1, top + i });
            var mesh = new Mesh { name = name, vertices = v.ToArray(), triangles = t.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var c = go.AddComponent<MeshCollider>();
            c.convex = true;
            c.sharedMesh = Store(mesh);
        }

        static void Bricks()
        {
            var s = new Shape();
            var random = new System.Random(5);
            Color32 one = new(178, 84, 58, 255), two = new(160, 70, 48, 255), three = new(194, 102, 72, 255), wood = new(176, 134, 86, 255);
            foreach (var (x, courses) in new[] { (-0.68f, 6), (0.68f, 4) })
            {
                foreach (float z in new[] { -0.45f, 0f, 0.45f }) s.Box(new Vector3(x, 0.05f, z), new Vector3(1.2f, 0.1f, 0.12f), wood);
                foreach (float bx in new[] { -0.48f, -0.16f, 0.16f, 0.48f }) s.Box(new Vector3(x + bx, 0.12f, 0f), new Vector3(0.24f, 0.05f, 1.08f), wood);
                for (int k = 0; k < courses; k++)
                    for (int i = 0; i < 4; i++)
                        for (int j = 0; j < 2; j++)
                        {
                            bool turned = k % 2 == 1;
                            float u = (i - 1.5f) * 0.27f, w = (j - 0.5f) * 0.52f;
                            s.Box(new Vector3(x + (turned ? w : u), 0.24f + k * 0.165f, turned ? u : w), turned ? new Vector3(0.5f, 0.15f, 0.25f) : new Vector3(0.25f, 0.15f, 0.5f),
                                random.Next(3) switch { 0 => one, 1 => two, _ => three }, smooth: 0.08f);
                        }
            }
            Save(Part(null, "CityBricks", s));
        }

        // three concrete pipes, wedged
        static void Pipes()
        {
            var s = new Shape();
            Color32 inside = new(104, 104, 100, 255), wood = new(176, 134, 86, 255);
            foreach (var (x, y) in new[] { (-0.52f, 0.6f), (0.52f, 0.6f), (0f, 1.5f) })
                s.Turned(new Vector3(x, y, -1.2f), Quaternion.Euler(90f, 0f, 0f), 18, 0.12f, (0.5f, 0f, Concrete), (0.5f, 2.1f, Concrete), (0.58f, 2.12f, Concrete), (0.58f, 2.4f, Concrete), (0.4f, 2.4f, inside), (0.4f, 0f, Concrete), (0.5f, 0f, Concrete));
            foreach (float z in new[] { -0.8f, 0.8f }) s.Box(new Vector3(0f, 0.05f, z), new Vector3(2.3f, 0.1f, 0.16f), wood);
            foreach (float x in new[] { -1.1f, 1.1f })
                foreach (float z in new[] { -0.8f, 0.8f }) s.Box(new Vector3(x, 0.18f, z), new Vector3(0.16f, 0.2f, 0.16f), wood);
            Save(Part(null, "CityPipes", s));
        }

        /// <summary>The town's fountain: a round pool with a tiled band, two bowls on a turned stem, water spilling from each into the one below and eight jets.
        /// Stone in the maps' painted stone, tiles and lamps in the coat, all water in one mesh (CarParty/City Fountain). As round to drive into as it looks.</summary>
        static void Fountain()
        {
            var go = new GameObject("CityFountain");
            var near = Fountain(go.transform, "Near", 28, true);
            // from down the street: its outline and the falling water
            var far = Fountain(go.transform, "Far", 12, false);
            var lods = go.AddComponent<LODGroup>();
            // CityMap sets the distances: they hang on the player's detail setting
            lods.SetLODs(new[] { new LOD(0.15f, near), new LOD(0.025f, far) });
            lods.fadeMode = LODFadeMode.CrossFade;
            lods.animateCrossFading = true;
            lods.RecalculateBounds();
            Round(go, "CityFountain_Pool", 20, (3.62f, -0.6f), (3.62f, 0.8f));
            Round(go, "CityFountain_Stem", 12, (1.6f, 0.5f), (1.62f, 1.95f), (0.9f, 2.95f), (0.2f, 3.35f));
            Save(go);
        }

        static Renderer[] Fountain(Transform parent, string name, int sides, bool near)
        {
            const float level = 0.62f, bowl1 = 1.86f, bowl2 = 2.86f;
            int stem = near ? 14 : 8;
            var stone = new Shape();
            var none = White;
            // sunk, so a sloping island shows no gap under it
            stone.Turned(Vector3.zero, Quaternion.identity, sides, 0.3f, (3.78f, -0.6f, none), (3.78f, 0.12f, none), (3.72f, 0.18f, none), (3.4f, 0.18f, none), (3.36f, 0.3f, none), (3.28f, 0.34f, none));
            stone.Turned(Vector3.zero, Quaternion.identity, sides, 0.3f, (3.28f, 0.58f, none), (3.36f, 0.62f, none), (3.54f, 0.68f, none), (3.58f, 0.74f, none), (3.54f, 0.82f, none), (3.12f, 0.82f, none), (3.06f, 0.78f, none), (3.04f, 0.3f, none));
            // stem, bowl, stem, bowl, finial
            stone.Turned(Vector3.zero, Quaternion.identity, stem, 0.3f, (0.86f, 0.3f, none), (0.86f, 0.78f, none), (0.7f, 0.86f, none), (0.44f, 1f, none), (0.36f, 1.2f, none), (0.46f, 1.4f, none), (0.62f, 1.5f, none));
            stone.Turned(Vector3.zero, Quaternion.identity, sides, 0.3f, (0.62f, 1.5f, none), (1.1f, 1.58f, none), (1.46f, 1.74f, none), (1.66f, 1.92f, none), (1.62f, 1.97f, none), (1.52f, 1.93f, none), (1.3f, 1.78f, none), (0.4f, 1.72f, none));
            stone.Turned(Vector3.zero, Quaternion.identity, near ? 18 : 10, 0.3f, (0.36f, 1.72f, none), (0.34f, 1.98f, none), (0.2f, 2.12f, none), (0.18f, 2.34f, none), (0.3f, 2.52f, none), (0.6f, 2.62f, none), (0.84f, 2.78f, none), (0.92f, 2.92f, none), (0.88f, 2.96f, none), (0.8f, 2.92f, none), (0.68f, 2.8f, none), (0.18f, 2.76f, none));
            stone.Turned(Vector3.zero, Quaternion.identity, near ? 10 : 6, 0.3f, (0.16f, 2.76f, none), (0.12f, 3.02f, none), (0.2f, 3.14f, none), (0.16f, 3.28f, none), (0.05f, 3.36f, none));
            for (int i = 0; near && i < 16; i++)
            {
                // piers between the tiles
                var turn = Quaternion.Euler(0f, i * 22.5f, 0f);
                stone.Box(turn * new Vector3(0f, 0.46f, 3.3f), new Vector3(0.24f, 0.28f, 0.16f), none, turn);
            }
            var go = Part(parent, name, stone);
            go.GetComponent<MeshRenderer>().sharedMaterials = new[] { AssetDatabase.LoadAssetAtPath<Material>(Cities + "/City_Marble.mat") };

            var tiles = new Shape();
            Color32 blue = new(38, 96, 164, 255), aqua = new(60, 158, 172, 255);
            int band = near ? 56 : 12;
            for (int i = 0; i < band; i++)
            {
                float a0 = i * Mathf.PI * 2f / band, a1 = (i + 1) * Mathf.PI * 2f / band;
                Vector3 P(float a, float r, float y) => new(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                tiles.Face(i % 2 == 0 ? blue : aqua, 0.7f, 0f, P(a1, 3.285f, 0.33f), P(a0, 3.285f, 0.33f), P(a0, 3.285f, 0.6f), P(a1, 3.285f, 0.6f));
            }
            // the pool's floor, and lamps under the jets
            tiles.Turned(Vector3.zero, Quaternion.identity, sides, 0.4f, (3.05f, 0.34f, aqua), (0.8f, 0.34f, aqua));
            for (int i = 0; near && i < 8; i++)
            {
                var at = Quaternion.Euler(0f, i * 45f, 0f) * new Vector3(0f, 0f, 2.78f);
                tiles.Bar(at + Vector3.up * 0.34f, at + Vector3.up * (level + 0.08f), 0.07f, 0.05f, new Color32(150, 116, 62, 255), 8, 0.6f);
                tiles.Turned(at, Quaternion.identity, 10, 0f, 1.5f, (0.17f, level + 0.012f, Warm), (0.07f, level + 0.012f, Warm));
            }
            var tiled = Part(go.transform, "Tiles" + name, tiles, false, false);

            var water = new Water();
            water.Pool(level, 0.84f, 3.05f, 1.98f, sides);
            water.Pool(bowl1, 0.36f, 1.5f, 1.08f, sides);
            water.Pool(bowl2, 0.17f, 0.78f, 0.4f, near ? 16 : 8);
            water.Fall(0.05f, 3.62f, 0.44f, bowl2, near ? 14 : 8, 0.35f);
            water.Fall(0.9f, 2.96f, 1.12f, bowl1, near ? 24 : 12, 0.22f);
            water.Fall(1.64f, 1.97f, 1.98f, level, sides, 0.12f);
            for (int i = 0; near && i < 8; i++) water.Jet(Quaternion.Euler(0f, i * 45f, 0f), 2.78f, 2.08f, level, 0.85f);
            var wet = new GameObject("Water");
            wet.transform.SetParent(go.transform, false);
            wet.AddComponent<MeshFilter>().sharedMesh = Store(water.Mesh("CityFountain_Water" + name));
            var r = wet.AddComponent<MeshRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Cities + "/City_Fountain.mat");
            r.shadowCastingMode = ShadowCastingMode.Off;
            return new Renderer[] { go.GetComponent<MeshRenderer>(), tiled.GetComponent<MeshRenderer>(), r };
        }

        /// <summary>What CarParty/City Fountain draws: see its head for what the corners carry.</summary>
        sealed class Water
        {
            readonly List<Vector3> v = new(), n = new();
            readonly List<Vector2> uv = new();
            readonly List<Color32> c = new();
            readonly List<int> t = new();

            int Corner(Vector3 at, Vector3 normal, Vector2 map, bool falls, float foam, float solid)
            {
                v.Add(at);
                n.Add(normal);
                uv.Add(map);
                c.Add(new Color(falls ? 1f : 0f, Mathf.Clamp01(foam), 0f, Mathf.Clamp01(solid)));
                return v.Count - 1;
            }

            void Grid(int from, int around, int down)
            {
                for (int k = 0; k < down; k++)
                    for (int i = 0; i < around; i++)
                    {
                        int a = from + k * (around + 1) + i, b = a + around + 1;
                        t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    }
            }

            /// <summary>A round surface, white where water comes down on it.</summary>
            public void Pool(float y, float inner, float outer, float falls, int sides)
            {
                int from = v.Count;
                var rings = new[] { inner, Mathf.Max(inner + 0.05f, falls - (outer - inner) * 0.16f), falls, falls + (outer - inner) * 0.16f, outer };
                var foam = new[] { 0.35f, 0.45f, 1f, 0.35f, 0.12f };
                for (int k = 0; k < rings.Length; k++)
                    for (int i = 0; i <= sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / sides;
                        var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rings[k];
                        Corner(new Vector3(p.x, y, p.y), Vector3.up, p, false, foam[k], 0.86f);
                    }
                Grid(from, sides, rings.Length - 1);
            }

            /// <summary>A sheet over a round lip (r0, y0) down to (r1, y1).</summary>
            public void Fall(float r0, float y0, float r1, float y1, int sides, float foam)
            {
                const int down = 6;
                int from = v.Count;
                for (int k = 0; k <= down; k++)
                    for (int i = 0; i <= sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / sides, s = k / (float)down, r = Mathf.Lerp(r0, r1, s), y = Mathf.Lerp(y0, y1, s * s);
                        var out1 = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        // whole turns of the noise do not meet: the seam is one streak's edge
                        Corner(out1 * r + Vector3.up * y, out1, new Vector2(a * r1, y0 - y), true, foam + 0.5f * s * s, k == 0 ? 0.75f : 1f);
                    }
                Grid(from, sides, down);
            }

            /// <summary>An arc from the rim inwards, two ribbons crossed.</summary>
            public void Jet(Quaternion turn, float r0, float r1, float y, float high)
            {
                const int steps = 9;
                Vector3 On(float s) => new(0f, y + 0.06f * (1f - s) + 4f * high * s * (1f - s), Mathf.Lerp(r0, r1, s));
                foreach (bool flat in new[] { true, false })
                {
                    int from = v.Count;
                    for (int k = 0; k <= steps; k++)
                    {
                        float s = k / (float)steps, wide = Mathf.Lerp(0.035f, 0.1f, s);
                        Vector3 p = On(s), along = (On(s + 0.01f) - On(s - 0.01f)).normalized, side = flat ? Vector3.right : Vector3.Cross(along, Vector3.right).normalized;
                        foreach (float e in new[] { -1f, 1f }) Corner(turn * (p + side * (wide * e)), turn * Vector3.up, new Vector2(e * 0.12f + r0, s * 1.6f), true, 0.7f, 0.95f);
                    }
                    Grid(from, 1, steps);
                }
            }

            public Mesh Mesh(string name)
            {
                var mesh = new Mesh { name = name, vertices = v.ToArray(), normals = n.ToArray(), uv = uv.ToArray(), colors32 = c.ToArray(), triangles = t.ToArray() };
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // a row of them closes a street: concrete, with bands a headlight picks out
        static void Jersey()
        {
            var s = new Shape();
            const float half = 2.92f;
            var side = new[] { (x: 0.4f, y: 0f), (x: 0.4f, y: 0.12f), (x: 0.2f, y: 0.42f), (x: 0.13f, y: 1f) };
            for (int i = 0; i < side.Length - 1; i++)
                foreach (float m in new[] { 1f, -1f })
                {
                    Vector3 a = new(m * side[i].x, side[i].y, -half * m), b = new(m * side[i].x, side[i].y, half * m), c = new(m * side[i + 1].x, side[i + 1].y, half * m), d = new(m * side[i + 1].x, side[i + 1].y, -half * m);
                    s.Face(Concrete, 0.15f, 0f, a, d, c, b);
                }
            s.Face(Concrete, 0.15f, 0f, new Vector3(-0.13f, 1f, -half), new Vector3(-0.13f, 1f, half), new Vector3(0.13f, 1f, half), new Vector3(0.13f, 1f, -half));
            foreach (float m in new[] { 1f, -1f })
            {
                var ring = side.Select(p => new Vector3(p.x * m, p.y, half * m)).Concat(side.Reverse().Select(p => new Vector3(-p.x * m, p.y, half * m))).ToArray();
                s.Face(Concrete, 0.15f, 0f, ring);
                for (int i = 0; i < 6; i++)
                {
                    float z = -half + (i + 0.5f) * half / 3f;
                    var lean = Quaternion.Euler(0f, 0f, m * 6.9f);
                    s.Box(new Vector3(m * 0.165f, 0.74f, z), new Vector3(0.03f, 0.24f, half / 3f - 0.02f), i % 2 == 0 ? Red : White, lean, 0.5f);
                }
            }
            Save(Part(null, "CityJersey", s));
        }

        static void Cone()
        {
            var s = new Shape();
            s.Box(new Vector3(0f, 0.03f, 0f), new Vector3(0.5f, 0.06f, 0.5f), Dark);
            s.Bar(Vector3.up * 0.06f, Vector3.up * 0.3f, 0.19f, 0.145f, Orange, 10);
            s.Bar(Vector3.up * 0.3f, Vector3.up * 0.5f, 0.145f, 0.105f, White, 10, 0.5f);
            s.Bar(Vector3.up * 0.5f, Vector3.up * 0.85f, 0.105f, 0.035f, Orange, 10);
            Save(Part(null, "CityCone", s));
        }

        static void Goal()
        {
            var s = new Shape();
            const float w = 2.5f, h = 2.1f, deep = -1f;
            foreach (float x in new[] { -w, w })
            {
                s.Bar(new Vector3(x, 0f, 0f), new Vector3(x, h, 0f), 0.08f, 0.08f, White);
                s.Bar(new Vector3(x, h, 0f), new Vector3(x, 0.05f, deep), 0.05f, 0.05f, White, 6);
            }
            s.Bar(new Vector3(-w - 0.08f, h, 0f), new Vector3(w + 0.08f, h, 0f), 0.08f, 0.08f, White);
            s.Bar(new Vector3(-w, 0.06f, deep), new Vector3(w, 0.06f, deep), 0.05f, 0.05f, White, 6);
            s.Net(new Vector3(-w, 0f, deep * 0.55f), new Vector3(w, 0f, deep * 0.55f), h * 0.92f);
            Save(Part(null, "CityGoal", s));
        }

        static void Fences()
        {
            const float half = CityKit.FencePanel * 0.5f;
            foreach (var (name, height, bar) in new[] { ("CityFenceChain", 1.9f, 0.055f), ("CityFenceHigh", 4.2f, 0.075f) })
            {
                var s = new Shape();
                foreach (float z in new[] { -half, half }) s.Bar(new Vector3(0f, -0.2f, z), new Vector3(0f, height + 0.04f, z), bar, bar, Pale, 6);
                s.Bar(new Vector3(0f, height - 0.05f, -half), new Vector3(0f, height - 0.05f, half), 0.035f, 0.035f, Pale, 6);
                s.Box(new Vector3(0f, 0.02f, 0f), new Vector3(0.12f, 0.24f, CityKit.FencePanel), Concrete);
                if (height > 3f) s.Bar(new Vector3(0f, 2.1f, -half), new Vector3(0f, 2.1f, half), 0.035f, 0.035f, Pale, 6);
                s.Net(new Vector3(0f, 0.1f, -half), new Vector3(0f, 0.1f, half), height - 0.15f);
                Save(Part(null, name, s));
            }
            var board = new Shape();
            const int ribs = 6;
            for (int i = 0; i < ribs; i++)
                board.Box(new Vector3(i % 2 == 0 ? 0f : 0.03f, 1f, half * ((i * 2f + 1f) / ribs - 1f)), new Vector3(0.07f, 2.3f, CityKit.FencePanel / ribs), i < 3 ? Teal : White);
            board.Box(new Vector3(0.015f, 2.16f, 0f), new Vector3(0.14f, 0.12f, CityKit.FencePanel), Yellow);
            foreach (float z in new[] { -half * 0.6f, half * 0.6f }) board.Box(new Vector3(-0.09f, 1f, z), new Vector3(0.1f, 2.2f, 0.1f), Steel);
            Save(Part(null, "CityHoarding", board));
        }

        static void Beacon()
        {
            var go = new GameObject("CityBeacon");
            var sides = new GameObject[2];
            for (int i = 0; i < 2; i++)
            {
                var lens = new Shape();
                lens.Box(new Vector3(i == 0 ? -0.32f : 0.32f, 0.04f, 0f), new Vector3(0.5f, 0.11f, 0.24f), i == 0 ? LensOn[0] : new Color32(40, 110, 255, 255), lamp: 3.6f, taper: 0.15f);
                sides[i] = Part(go.transform, i == 0 ? "Red" : "Blue", lens, true, false);
                sides[i].SetActive(i == 0);
            }
            go.AddComponent<CityBlink>().Set(sides[0], sides[1], 0.7f);
            Save(go);
        }

        // cast iron with a pale collar, as along Moda's market streets
        static void Bollard()
        {
            var s = new Shape();
            s.Bar(Vector3.zero, Vector3.up * 0.14f, 0.15f, 0.13f, Dark, 8);
            s.Bar(Vector3.up * 0.14f, Vector3.up * 0.68f, 0.09f, 0.085f, Dark, 8);
            s.Bar(Vector3.up * 0.68f, Vector3.up * 0.76f, 0.1f, 0.1f, White, 8);
            s.Bar(Vector3.up * 0.76f, Vector3.up * 0.94f, 0.12f, 0.05f, Dark, 8);
            Save(Part(null, "CityBollard", s));
        }

        // Turkey's stop sign on a post as thick as the other posts
        static void StopSign()
        {
            var s = new Shape();
            const float y = 2.45f;
            s.Bar(Vector3.zero, Vector3.up * 0.12f, 0.13f, 0.11f, Dark);
            s.Bar(Vector3.up * 0.12f, Vector3.up * 2.75f, 0.07f, 0.07f, Pale);
            Vector2[] Octagon(float r) => Enumerable.Range(0, 8).Select(i => new Vector2(Mathf.Cos((i + 0.5f) * Mathf.PI / 4f), Mathf.Sin((i + 0.5f) * Mathf.PI / 4f)) * r).ToArray();
            s.Slab(new Vector3(0f, y, 0.09f), Octagon(0.52f), 0.05f, White);
            s.Slab(new Vector3(0f, y, 0.115f), Octagon(0.46f), 0.03f, Red, smooth: 0.5f);
            s.Slab(new Vector3(0f, y, 0.06f), Octagon(0.46f), 0.03f, Steel);
            // DUR, as read from the front (+X is on the reader's left)
            void Stroke(float letter, float x, float up, float w, float h, float lean = 0f) =>
                s.Box(new Vector3(-(letter + x), y + up, 0.135f), new Vector3(w, h, 0.02f), White, Quaternion.Euler(0f, 0f, lean));
            const float t = 0.055f, half = 0.14f, side = 0.075f;
            Stroke(-0.25f, -side, 0f, t, half * 2f);
            Stroke(-0.25f, side, 0f, t, half * 1.35f);
            foreach (float m in new[] { 1f, -1f }) Stroke(-0.25f, -0.015f, m * (half - t * 0.5f), 0.15f, t);
            foreach (float m in new[] { 1f, -1f }) Stroke(0f, m * side, 0.01f, t, half * 2f - 0.02f);
            Stroke(0f, 0f, -half + t * 0.5f, 0.15f, t);
            Stroke(0.25f, -side, 0f, t, half * 2f);
            Stroke(0.25f, side, half * 0.5f, t, half * 0.8f);
            Stroke(0.25f, -0.01f, half - t * 0.5f, 0.15f, t);
            Stroke(0.25f, -0.01f, -0.005f, 0.15f, t);
            Stroke(0.25f, 0.045f, -half * 0.55f, t, half * 0.95f, -28f);
            Save(Part(null, "CityStopSign", s));
        }

        // a tracked digger at rest, its bucket on the ground ahead
        static void Excavator()
        {
            var s = new Shape();
            var across = Quaternion.Euler(0f, 90f, 0f);
            // seen from its side: x runs back to front once turned
            Vector2[] Oval(float length, float height, float cut) => new[]
            {
                new Vector2(-length + cut, 0f), new Vector2(length - cut, 0f), new Vector2(length, height * 0.35f), new Vector2(length, height * 0.7f),
                new Vector2(length - cut * 0.8f, height), new Vector2(-length + cut * 0.8f, height), new Vector2(-length, height * 0.7f), new Vector2(-length, height * 0.35f),
            };
            foreach (float x in new[] { -1.15f, 1.15f })
            {
                float o = Mathf.Sign(x);
                s.Slab(new Vector3(x, 0f, 0f), Oval(2.05f, 1f, 0.42f), 0.62f, Dark, across, 0.15f);
                s.Slab(new Vector3(x + o * 0.02f, 0.14f, 0f), Oval(1.82f, 0.72f, 0.36f), 0.62f, Steel, across);
                foreach (float z in new[] { -1.45f, 1.45f }) s.Bar(new Vector3(x + o * 0.3f, 0.5f, z), new Vector3(x + o * 0.4f, 0.5f, z), 0.29f, 0.24f, Yellow);
                for (int i = -2; i <= 2; i++) s.Bar(new Vector3(x + o * 0.3f, 0.3f, i * 0.48f), new Vector3(x + o * 0.38f, 0.3f, i * 0.48f), 0.16f, 0.13f, Dark, 6);
                for (int i = -4; i <= 4; i++) s.Box(new Vector3(x, 1.01f, i * 0.36f), new Vector3(0.66f, 0.07f, 0.14f), Steel);
            }
            s.Box(new Vector3(0f, 0.62f, 0f), new Vector3(1.8f, 0.5f, 1.7f), Steel);
            s.Bar(Vector3.up * 0.85f, Vector3.up * 1.2f, 0.8f, 0.8f, Dark, 12);
            // the house: engine and counterweight behind, the cab at the front left
            s.Box(new Vector3(0f, 1.32f, -0.35f), new Vector3(2.7f, 0.26f, 3.7f), Dark);
            s.Box(new Vector3(0f, 1.98f, -1.15f), new Vector3(2.66f, 1.08f, 1.9f), Yellow, taper: 0.05f);
            s.Slab(new Vector3(0f, 1.42f, -2.1f), new[] { new Vector2(-0.1f, 0f), new Vector2(0.32f, 0.08f), new Vector2(0.46f, 0.5f), new Vector2(0.32f, 1f), new Vector2(-0.1f, 1.04f) }, 2.62f, Dark, Quaternion.Euler(0f, 90f, 0f));
            s.Box(new Vector3(0.75f, 1.9f, 0.55f), new Vector3(1.1f, 0.92f, 1.55f), Yellow, taper: 0.04f);
            foreach (float x in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++) s.Box(new Vector3(x * 1.325f, 1.72f + i * 0.16f, -1.2f), new Vector3(0.06f, 0.08f, 1f), Dark);
            s.Bar(new Vector3(0.8f, 2.5f, -1.5f), new Vector3(0.8f, 3f, -1.5f), 0.08f, 0.08f, Dark, 6);
            const float l = -1.32f, r = -0.32f, b = -0.2f, f = 1.4f, sill = 1.95f, top = 3.05f;
            s.Box(new Vector3((l + r) * 0.5f, 1.7f, (b + f) * 0.5f), new Vector3(r - l, 0.52f, f - b), Yellow);
            s.Box(new Vector3((l + r) * 0.5f, top + 0.08f, (b + f) * 0.5f), new Vector3(r - l + 0.1f, 0.16f, f - b + 0.14f), Yellow, taper: 0.08f);
            foreach (float x in new[] { l + 0.05f, r - 0.05f })
                foreach (float z in new[] { b + 0.05f, f - 0.05f }) s.Box(new Vector3(x, (sill + top) * 0.5f, z), new Vector3(0.1f, top - sill, 0.1f), Dark);
            s.Box(new Vector3((l + r) * 0.5f, 2.2f, 0.25f), new Vector3(0.5f, 0.75f, 0.16f), Dark);
            s.Box(new Vector3((l + r) * 0.5f, 2.02f, 0.5f), new Vector3(0.5f, 0.16f, 0.5f), Dark);
            s.Pane(new Vector3(l, sill, f), new Vector3(r, sill, f), new Vector3(r, top, f), new Vector3(l, top, f));
            s.Pane(new Vector3(r, sill, b), new Vector3(l, sill, b), new Vector3(l, top, b), new Vector3(r, top, b));
            s.Pane(new Vector3(l, sill, b), new Vector3(l, sill, f), new Vector3(l, top, f), new Vector3(l, top, b));
            s.Pane(new Vector3(r, sill, f), new Vector3(r, sill, b), new Vector3(r, top, b), new Vector3(r, top, f));
            // boom, arm and bucket in the machine's middle
            void Beam(Vector3 a, Vector3 c, float thick, float wide, float taper, Color32 colour)
            {
                var turn = Quaternion.LookRotation(Vector3.right, c - a);
                s.Box((a + c) * 0.5f, new Vector3(thick, Vector3.Distance(a, c), wide), colour, turn, taper: taper);
            }
            const float mid = 0.05f;
            Vector3 At(float y, float z) => new(mid, y, z);
            Vector3 root = At(1.75f, 0.9f), bend = At(4.1f, 2.6f), tip = At(3.75f, 4.7f), wrist = At(1.15f, 4.35f);
            Beam(root, bend + new Vector3(0f, 0.12f, 0.08f), 0.62f, 0.44f, 0.05f, Yellow);
            Beam(bend, tip, 0.55f, 0.42f, 0.25f, Yellow);
            Beam(tip + new Vector3(0f, 0.55f, 0.12f), wrist, 0.44f, 0.34f, 0.3f, Yellow);
            foreach (var pin in new[] { root, bend, tip, wrist }) s.Bar(pin + Vector3.left * 0.3f, pin + Vector3.right * 0.3f, 0.13f, 0.13f, Dark);
            foreach (float x in new[] { -0.32f, 0.32f })
            {
                s.Bar(new Vector3(mid + x, 1.6f, 1.45f), new Vector3(mid + x, 2.5f, 2.05f), 0.11f, 0.11f, Dark, 6);
                s.Bar(new Vector3(mid + x, 2.5f, 2.05f), new Vector3(mid + x, 3.25f, 2.45f), 0.06f, 0.06f, Pale, 6);
            }
            s.Bar(At(4.5f, 2.9f), At(4.5f, 3.9f), 0.12f, 0.12f, Dark, 6);
            s.Bar(At(4.5f, 3.9f), At(4.25f, 4.75f), 0.07f, 0.07f, Pale, 6);
            // the bucket curls towards the machine, open at the back
            var bowl = new[] { new Vector2(4.6f, 1.25f), new Vector2(4.75f, 0.7f), new Vector2(4.45f, 0.18f), new Vector2(3.85f, 0.06f), new Vector2(3.4f, 0.25f) };
            for (int i = 1; i < bowl.Length; i++)
            {
                Vector3 a = At(bowl[i - 1].y, bowl[i - 1].x), c = At(bowl[i].y, bowl[i].x);
                Beam(a, c, 0.08f, 1.2f, 0f, Dark);
            }
            foreach (float x in new[] { -0.58f, 0.58f })
                s.Slab(new Vector3(mid + x, 0f, 0f), bowl.Reverse().Append(new Vector2(4.15f, 1.2f)).Select(p => new Vector2(-p.x, p.y)).Reverse().ToArray(), 0.07f, Steel, across);
            for (int i = 0; i < 5; i++) s.Box(new Vector3(mid - 0.48f + i * 0.24f, 0.27f, 3.32f), new Vector3(0.12f, 0.1f, 0.26f), Pale);
            Save(Part(null, "CityExcavator", s));
        }

        // a stone trough of the bushes that grow in the gardens; from afar the bushes' far shapes
        static void Planter()
        {
            Shape Trough()
            {
                var s = new Shape();
                foreach (float x in new[] { -1f, 1f }) s.Box(new Vector3(x, 0.05f, 0f), new Vector3(0.3f, 0.1f, 0.8f), Steel);
                // wider at the top
                Vector2[] Side(float bottom, float top) => new[] { new Vector2(-bottom, 0.1f), new Vector2(bottom, 0.1f), new Vector2(top, 0.6f), new Vector2(-top, 0.6f) };
                s.Slab(Vector3.zero, Side(1.3f, 1.44f), 1f, Stone);
                s.Box(new Vector3(0f, 0.65f, 0f), new Vector3(3f, 0.12f, 1.2f), StonePale);
                s.Box(new Vector3(0f, 0.69f, 0f), new Vector3(2.76f, 0.06f, 0.96f), Soil);
                return s;
            }
            var go = new GameObject("CityPlanter");
            var levels = new List<LOD>();
            var bushes = new[] { "Bush_Round", "Bush_Flowering", "Bush_Wide" }.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{CityFlora.Folder}/{n}.prefab")).ToArray();
            var leaves = bushes[0].GetComponentInChildren<MeshRenderer>().sharedMaterial;
            foreach (int level in new[] { 0, 1 })
            {
                var trough = Trough().Mesh("CityPlanter_Trough" + level);
                var green = new Mesh();
                green.CombineMeshes(Enumerable.Range(0, 3).Select(i => new CombineInstance
                {
                    mesh = bushes[i].transform.Find("LOD" + level).GetComponent<MeshFilter>().sharedMesh,
                    transform = Matrix4x4.TRS(new Vector3((i - 1) * 0.92f, 0.62f, 0f), Quaternion.Euler(0f, i * 70f, 0f), new Vector3(0.62f, 0.62f + 0.06f * (i % 2), 0.56f)),
                }).ToArray(), true);
                var mesh = new Mesh { name = "CityPlanter_" + level };
                mesh.CombineMeshes(new[] { new CombineInstance { mesh = trough, transform = Matrix4x4.identity }, new CombineInstance { mesh = green, transform = Matrix4x4.identity } }, false);
                mesh.name = "CityPlanter_" + level;
                Object.DestroyImmediate(green);
                var part = new GameObject("LOD" + level);
                part.transform.SetParent(go.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = Store(mesh);
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = new[] { CoatBaker.Coat(), leaves };
                levels.Add(new LOD(level == 0 ? 0.2f : 0.05f, new Renderer[] { renderer }));
            }
            var group = go.AddComponent<LODGroup>();
            group.SetLODs(levels.ToArray());
            group.RecalculateBounds();
            Save(go);
        }

        // a leaf of iron between two plastered posts, one of them with the house's letter box
        static void GardenGate()
        {
            var s = new Shape();
            foreach (float x in new[] { -0.78f, 0.78f })
            {
                s.Box(new Vector3(x, 0.55f, 0f), new Vector3(0.3f, 1.3f, 0.34f), Cream);
                s.Box(new Vector3(x, 1.24f, 0f), new Vector3(0.4f, 0.1f, 0.44f), White, taper: 0.15f);
            }
            s.Box(new Vector3(0.78f, 0.86f, 0.19f), new Vector3(0.2f, 0.26f, 0.06f), Red);
            s.Box(new Vector3(0f, 0.95f, 0f), new Vector3(1.26f, 0.07f, 0.07f), Dark);
            s.Box(new Vector3(0f, 0.2f, 0f), new Vector3(1.26f, 0.07f, 0.07f), Dark);
            for (int i = 0; i < 6; i++) s.Box(new Vector3(-0.5f + i * 0.2f, 0.6f, 0f), new Vector3(0.06f, 0.95f, 0.05f), Dark);
            Save(Part(null, "CityGardenGate", s));
        }

        // a café's folding board, chalked on both sides
        static void MenuBoard()
        {
            var s = new Shape();
            foreach (float z in new[] { 1f, -1f })
            {
                var lean = Quaternion.Euler(z * -12f, 0f, 0f);
                Vector3 On(float x, float y, float o) => new Vector3(0f, 0.52f, z * 0.13f) + lean * new Vector3(x, y, z * o);
                s.Box(On(0f, 0f, 0f), new Vector3(0.68f, 1.04f, 0.05f), new Color32(150, 98, 52, 255), lean);
                s.Box(On(0f, 0.05f, 0.03f), new Vector3(0.56f, 0.82f, 0.02f), Dark, lean);
                for (int i = 0; i < 4; i++) s.Box(On(i % 2 == 0 ? -0.03f : -0.08f, 0.32f - i * 0.17f, 0.045f), new Vector3(i == 0 ? 0.34f : 0.4f - 0.08f * (i % 2), i == 0 ? 0.08f : 0.045f, 0.01f), i == 0 ? Yellow : White, lean);
            }
            Save(Part(null, "CityMenuBoard", s));
        }

        static void Bin()
        {
            var s = new Shape();
            foreach (float x in new[] { -0.3f, 0.3f }) s.Box(new Vector3(x, 0.55f, 0f), new Vector3(0.08f, 1.1f, 0.08f), Dark);
            s.Bar(Vector3.up * 0.28f, Vector3.up * 0.95f, 0.2f, 0.25f, Teal, 8);
            s.Box(new Vector3(0f, 1.12f, 0f), new Vector3(0.74f, 0.07f, 0.5f), Dark);
            Save(Part(null, "CityBin", s));
        }

        // the station's blue board, its letters lit at night
        static void PoliceSign()
        {
            var s = new Shape();
            s.Box(new Vector3(0f, 0.2f, 0f), new Vector3(3.6f, 0.4f, 0.9f), Concrete, taper: 0.06f);
            foreach (float x in new[] { -1.3f, 1.3f }) s.Box(new Vector3(x, 0.7f, 0f), new Vector3(0.22f, 0.7f, 0.22f), Steel);
            s.Box(new Vector3(0f, 1.65f, 0f), new Vector3(3.4f, 1.3f, 0.26f), White);
            foreach (float z in new[] { 1f, -1f })
            {
                s.Box(new Vector3(0f, 1.65f, z * 0.11f), new Vector3(3.24f, 1.14f, 0.08f), Blue, smooth: 0.5f);
                const float t = 0.12f, h = 0.36f, w = 0.17f;
                // read from its own side: +x is on that reader's left
                void Bit(float letter, float x, float y, float wide, float high) => s.Box(new Vector3(-z * (letter + x), 1.62f + y, z * 0.165f), new Vector3(wide, high, 0.03f), White, lamp: 1.6f);
                void P(float at)
                {
                    Bit(at, -w, 0f, t, h * 2f);
                    Bit(at, w, h * 0.5f, t, h);
                    Bit(at, 0f, h - t * 0.5f, w * 2f, t);
                    Bit(at, 0f, 0f, w * 2f, t);
                }
                P(-1.14f);
                foreach (float x in new[] { -w, w }) Bit(-0.52f, x, 0f, t, h * 2f);
                foreach (float y in new[] { -1f, 1f }) Bit(-0.52f, 0f, y * (h - t * 0.5f), w * 2f, t);
                Bit(0.1f, -w, 0f, t, h * 2f);
                Bit(0.1f, 0f, -h + t * 0.5f, w * 2f, t);
                Bit(0.58f, 0f, -0.05f, t, h * 2f - 0.1f);
                // the dot of the capital I
                Bit(0.58f, 0f, h + 0.05f, t, 0.09f);
                foreach (float y in new[] { -h + t * 0.5f, 0f, h - t * 0.5f }) Bit(1.1f, 0f, y, w * 2f + t, t);
                Bit(1.1f, -w, h * 0.5f, t, h);
                Bit(1.1f, w, -h * 0.5f, t, h);
            }
            Save(Part(null, "CityPoliceSign", s));
        }

        // the flag of Turkey, a little wind in it
        static void Flag()
        {
            var s = new Shape();
            s.Bar(Vector3.zero, Vector3.up * 0.3f, 0.24f, 0.2f, Concrete);
            s.Bar(Vector3.up * 0.3f, Vector3.up * 8.6f, 0.09f, 0.06f, Pale);
            s.Bar(Vector3.up * 8.6f, Vector3.up * 8.78f, 0.1f, 0.05f, Yellow);
            const float g = 1.8f, low = 6.6f;
            Vector3 On(float x, float y, float off)
            {
                float a = x * 2.3f;
                var normal = new Vector3(-Mathf.Cos(a) * 0.3f, 0f, 1f).normalized;
                return new Vector3(0.08f + x, low + y - x * 0.05f, Mathf.Sin(a) * 0.13f) + normal * off;
            }
            const int steps = 9;
            for (int i = 0; i < steps; i++)
            {
                float x0 = g * 1.5f * i / steps, x1 = g * 1.5f * (i + 1) / steps;
                s.Face(Red, 0.2f, 0f, On(x0, 0f, 0f), On(x1, 0f, 0f), On(x1, g, 0f), On(x0, g, 0f));
                s.Face(Red, 0.2f, 0f, On(x1, 0f, 0f), On(x0, 0f, 0f), On(x0, g, 0f), On(x1, g, 0f));
            }
            // crescent and star by the law's measures, on both faces
            foreach (float face in new[] { 1f, -1f })
            {
                void Tri(Vector2 a, Vector2 b, Vector2 c)
                {
                    float o = face * 0.02f;
                    bool turn = ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) * face < 0f;
                    if (turn) (b, c) = (c, b);
                    s.Face(White, 0.2f, 0f, On(a.x, a.y, o), On(b.x, b.y, o), On(c.x, c.y, o));
                }
                Vector2 big = new(g * 0.5f, g * 0.5f), small = big + Vector2.right * (g * 0.0625f);
                float r1 = g * 0.25f, r2 = g * 0.2f;
                // from one horn to the other round the hoist side: where the two circles meet
                float d = g * 0.0625f, horn = Mathf.Acos((d * d + r1 * r1 - r2 * r2) / (2f * d * r1));
                Vector2 meet = big + new Vector2(Mathf.Cos(horn), Mathf.Sin(horn)) * r1;
                float inner = Mathf.Atan2(meet.y - small.y, meet.x - small.x);
                const int n = 16;
                Vector2 Outer(int i) { float a = Mathf.Lerp(horn, 2f * Mathf.PI - horn, i / (float)n); return big + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r1; }
                Vector2 Inner(int i) { float a = Mathf.Lerp(inner, 2f * Mathf.PI - inner, i / (float)n); return small + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r2; }
                for (int i = 0; i < n; i++)
                {
                    Tri(Outer(i), Outer(i + 1), Inner(i + 1));
                    Tri(Outer(i), Inner(i + 1), Inner(i));
                }
                // one point of the star to the crescent
                Vector2 star = new(g * (0.5f + 0.0625f - 0.2f + 1f / 3f + 0.125f), g * 0.5f);
                Vector2 Point(int i)
                {
                    float a = Mathf.PI + i * Mathf.PI / 5f, r = g * 0.125f * (i % 2 == 0 ? 1f : 0.382f);
                    return star + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                }
                for (int i = 0; i < 10; i++) Tri(star, Point(i), Point((i + 1) % 10));
            }
            Save(Part(null, "CityFlag", s));
        }

        // ---------- into the kit ----------

        /// <summary>The kit's street things, fence panels and beacon; houses, cars and flora are left as they are.</summary>
        public static void Use(CityKit kit)
        {
            GameObject Prefab(string name)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(name.Contains('/') ? name : $"{Folder}/{name}.prefab");
                if (!prefab) Debug.LogError("[City] No prefab " + name);
                return prefab;
            }
            void Put(CityKit.Thing thing, float speed, float kg, int sound)
            {
                (thing.breakSpeed, thing.mass, thing.sound) = (speed, kg, sound);
                int at = kit.things.FindIndex(t => t.kind == thing.kind);
                if (at < 0) kit.things.Add(thing);
                else kit.things[at] = thing;
            }
            void Own(PropKind kind, string name, Vector3 size, Vector3 solid, float speed = 0f, float kg = 60f, int sound = 5) =>
                Put(new CityKit.Thing { kind = kind, model = Prefab(name), prefab = true, size = size, solid = solid }, speed, kg, sound);
            void Old(PropKind kind, string model, Vector3 size, Vector3 solid, float speed = 0f, float kg = 60f, int sound = 5) =>
                Put(new CityKit.Thing { kind = kind, model = Prefab(Models + model + ".fbx"), size = size, solid = solid }, speed, kg, sound);
            Vector3 V(float x, float y, float z) => new(x, y, z);

            // thin, and down at a touch: lamps and lights never stop a chase
            Own(PropKind.Lamp, "CityLamp", V(0.5f, 7.6f, 5f), V(0.2f, 7f, 0.2f), 3.2f, 70f);
            Own(PropKind.LampDouble, "CityLampDouble", V(0.5f, 7.6f, 5.8f), V(0.2f, 7f, 0.2f), 3.2f, 80f);
            Own(PropKind.Signal, "CitySignal", V(5f, 6.6f, 0.6f), V(0.2f, 6f, 0.2f), 3.2f, 80f);
            Own(PropKind.Gate, "CityGate", V(3.6f, 1.2f, 0.6f), V(0.36f, 1.2f, 0.42f));
            Own(PropKind.Booth, "CityBooth", V(2.4f, 2.6f, 2.6f), V(1.8f, 2.5f, 2f));
            Own(PropKind.ParkingSign, "CityParkingSign", V(1.6f, 4.5f, 0.3f), V(0.3f, 4.5f, 0.3f), 6f, 60f);
            Own(PropKind.PayMachine, "CityPayMachine", V(0.8f, 1.7f, 0.6f), V(0.66f, 1.7f, 0.5f), 5f, 90f);
            Own(PropKind.WorkSign, "CityWorkSign", V(1.6f, 2.7f, 0.5f), V(1.3f, 2.4f, 0.4f), 2.5f, 20f);
            // round things: their prefabs' own colliders
            Own(PropKind.Sand, "CitySand", V(3.4f, 1.3f, 3.4f), Vector3.zero);
            Own(PropKind.Spoil, "CitySpoil", V(4.4f, 1.6f, 4.4f), Vector3.zero);
            Own(PropKind.Fountain, "CityFountain", V(7.6f, 4.1f, 7.6f), Vector3.zero);
            Own(PropKind.Bricks, "CityBricks", V(2.6f, 1.2f, 1.2f), V(2.5f, 1.05f, 1.1f), 5f, 320f, 3);
            Own(PropKind.Pipes, "CityPipes", V(2.4f, 2.1f, 2.4f), V(2.2f, 1.9f, 2.4f), sound: 3);
            Own(PropKind.Jersey, "CityJersey", V(0.8f, 1f, 5.9f), V(0.5f, 1f, 5.9f), sound: 3);
            Own(PropKind.Cone, "CityCone", V(0.5f, 0.85f, 0.5f), V(0.4f, 0.85f, 0.4f), 0.6f, 3f, 1);
            Own(PropKind.Bollard, "CityBollard", V(0.3f, 0.94f, 0.3f), V(0.26f, 0.94f, 0.26f), 3f, 22f);
            // taller than it looks, as the garden edge beside it: nobody lands between a house and its hedge
            Own(PropKind.GardenGate, "CityGardenGate", V(2f, 1.3f, 0.45f), V(1.9f, 3.2f, 0.36f));
            Own(PropKind.MenuBoard, "CityMenuBoard", V(0.7f, 1.05f, 0.6f), V(0.66f, 1f, 0.5f), 1.5f, 9f, 1);
            Own(PropKind.Bin, "CityBin", V(0.76f, 1.16f, 0.5f), V(0.7f, 1.1f, 0.5f), 3f, 25f);
            Own(PropKind.PoliceSign, "CityPoliceSign", V(3.6f, 2.3f, 0.9f), V(3.6f, 2.3f, 0.7f), sound: 3);
            Own(PropKind.Flag, "CityFlag", V(2.8f, 8.8f, 0.5f), V(0.4f, 8f, 0.4f));
            Own(PropKind.Goal, "CityGoal", V(5.2f, 2.2f, 1.1f), V(5.1f, 2.1f, 0.6f), 5f, 70f);
            Own(PropKind.Floodlight, FloodlightKit.StandPath, V(1.6f, 7f, 1f), V(0.4f, 6.5f, 0.4f));
            Own(PropKind.StopSign, "CityStopSign", V(0.96f, 2.95f, 0.2f), V(0.3f, 2.9f, 0.2f), 4f, 25f);
            Own(PropKind.Planter, "CityPlanter", V(3f, 1.1f, 1.2f), V(3f, 0.7f, 1.2f), 4f, 80f, 3);
            Old(PropKind.Billboard, "CityGenBillboard", V(8f, 9f, 1f), V(8f, 9f, 1f));
            Own(PropKind.Excavator, "CityExcavator", V(4.5f, 5f, 9f), V(3.2f, 4f, 7f));
            Old(PropKind.Crane, "RedLightSiteCrane", V(24f, 60f, 24f), V(5.9f, 60f, 5.9f));
            // its tower is not in the middle of its box: the jib is long on one side
            kit.Find(PropKind.Crane).centre = new Vector2(4.72f, 4.71f);
            Old(PropKind.SiteFrame, "RedLightSiteScaffold", V(20f, 20f, 6f), V(20f, 20f, 6f));
            kit.fences = new[] { Prefab("CityFenceChain"), Prefab("CityFenceHigh"), Prefab("CityHoarding") };
            kit.beacon = Prefab("CityBeacon");
        }
    }
}
