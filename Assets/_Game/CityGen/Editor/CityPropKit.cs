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
        const string FenceWire = "Assets/_Game/Art/TrackKit/Materials/M_Kit_Fence.mat";

        // paints (sRGB)
        static readonly Color32 Steel = new(74, 84, 92, 255), Pale = new(176, 184, 188, 255), Dark = new(34, 38, 44, 255), White = new(236, 234, 226, 255), Red = new(206, 52, 42, 255),
            Yellow = new(246, 190, 44, 255), Blue = new(34, 92, 178, 255), Concrete = new(168, 166, 158, 255), Cream = new(232, 216, 184, 255), Glass = new(58, 88, 108, 255),
            Orange = new(236, 104, 34, 255), SandTone = new(206, 170, 112, 255), SandShade = new(184, 146, 92, 255), Warm = new(255, 196, 112, 255), Teal = new(38, 122, 132, 255);

        [MenuItem("Car Party/City Generator/Build Street Props (lamps, signals, gates, fences)", priority = 60)]
        public static void BuildAndUse()
        {
            Build();
            var city = CityAssets.Shore();
            Use(city.kit);
            EditorUtility.SetDirty(city.kit);
            AssetDatabase.SaveAssets();
        }

        // ---------- shapes ----------

        /// <summary>One mesh in corner colours; faces outwards, hard edges.</summary>
        sealed class Shape
        {
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<Color32> colours = new();
            readonly List<Vector2> uvs = new();
            readonly List<int> coat = new(), wire = new();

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

            public Mesh Mesh(string name)
            {
                var mesh = new Mesh { name = name, vertices = vertices.ToArray(), normals = normals.ToArray(), colors32 = colours.ToArray(), uv = uvs.ToArray(), subMeshCount = wire.Count > 0 ? 2 : 1 };
                mesh.SetTriangles(coat, 0);
                if (wire.Count > 0) mesh.SetTriangles(wire, 1);
                mesh.RecalculateBounds();
                return CoatBaker.Store(mesh, Meshes);
            }
        }

        static GameObject Part(Transform parent, string name, Shape shape, bool lit = false, bool shadow = true)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            var mesh = shape.Mesh(parent ? parent.root.name + "_" + name : name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var coat = CoatBaker.Coat(lit);
            renderer.sharedMaterials = mesh.subMeshCount > 1 ? new[] { coat, AssetDatabase.LoadAssetAtPath<Material>(FenceWire) } : new[] { coat };
            renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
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
            Lamp("CityLamp", false);
            Lamp("CityLampDouble", true);
            Signal();
            Gate();
            Booth();
            ParkingSign();
            PayMachine();
            WorkSign();
            Sand();
            Jersey();
            Cone();
            Goal();
            Fences();
            Beacon();
            Bollard();
            GardenGate();
            MenuBoard();
            Bin();
            AssetDatabase.SaveAssets();
        }

        const float LampHeight = 7.4f, Reach = 2.3f;

        static void Lamp(string name, bool both)
        {
            var s = new Shape();
            s.Bar(Vector3.zero, Vector3.up * 0.9f, 0.24f, 0.19f, Steel);
            s.Bar(Vector3.up * 0.9f, Vector3.up * (LampHeight - 0.5f), 0.15f, 0.1f, Steel);
            foreach (float z in both ? new[] { 1f, -1f } : new[] { 1f })
            {
                // the neck bends over the road
                var bend = new Vector3(0f, LampHeight - 0.05f, z * 0.55f);
                s.Bar(Vector3.up * (LampHeight - 0.5f), bend, 0.1f, 0.09f, Steel, 6);
                s.Bar(bend, new Vector3(0f, LampHeight + 0.12f, z * (Reach - 0.5f)), 0.09f, 0.08f, Steel, 6);
                s.Box(new Vector3(0f, LampHeight + 0.13f, z * Reach), new Vector3(0.46f, 0.2f, 1.15f), Steel, taper: 0.25f);
                s.Box(new Vector3(0f, LampHeight + 0.01f, z * Reach), new Vector3(0.36f, 0.05f, 0.95f), Warm, lamp: 1.7f);
            }
            var go = Part(null, name, s);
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
            Save(go);
        }

        static readonly Color32[] LensOn = { new(255, 24, 14, 255), new(255, 150, 10, 255), new(6, 226, 70, 255) }, LensOff = { new(84, 24, 22, 255), new(88, 62, 20, 255), new(18, 74, 46, 255) };

        // the pole at the kerb, one head low on it and one over the lane; the drivers it speaks to look at its front
        static void Signal()
        {
            const float arm = 4.3f;
            var heads = new[] { new Vector3(0f, 3.1f, 0.3f), new Vector3(arm, 5.9f, 0.16f) };
            var s = new Shape();
            s.Bar(Vector3.zero, Vector3.up * 0.7f, 0.24f, 0.19f, Steel);
            s.Bar(Vector3.up * 0.7f, Vector3.up * 6.1f, 0.14f, 0.12f, Steel);
            s.Bar(new Vector3(0f, 5.9f, 0f), new Vector3(arm + 0.3f, 6.1f, 0f), 0.1f, 0.08f, Steel);
            s.Box(new Vector3(0f, 1.25f, 0.2f), new Vector3(0.3f, 0.42f, 0.18f), Yellow);
            foreach (var head in heads)
            {
                // a pale rim makes the head stand out against the houses
                s.Box(head - Vector3.forward * 0.03f, new Vector3(0.86f, 1.78f, 0.03f), White);
                s.Box(head, new Vector3(0.76f, 1.68f, 0.05f), Dark);
                s.Box(head + Vector3.forward * 0.1f, new Vector3(0.48f, 1.44f, 0.2f), Dark);
                for (int i = 0; i < 3; i++)
                {
                    var at = head + new Vector3(0f, 0.46f - 0.46f * i, 0.205f);
                    s.Disc(at, 0.17f, LensOff[i]);
                    s.Box(at + new Vector3(0f, 0.19f, 0.1f), new Vector3(0.38f, 0.03f, 0.22f), Dark);
                }
            }
            var go = Part(null, "CitySignal", s);
            var lit = new GameObject[3];
            for (int i = 0; i < 3; i++)
            {
                var lens = new Shape();
                foreach (var head in heads) lens.Disc(head + new Vector3(0f, 0.46f - 0.46f * i, 0.225f), 0.18f, LensOn[i], i == 0 ? 0.9f : 0.6f);
                lit[i] = Part(go.transform, new[] { "Red", "Amber", "Green" }[i], lens, true, false);
                lit[i].SetActive(i == 0);
            }
            go.AddComponent<CitySignal>().Lenses(lit[0], lit[1], lit[2]);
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
            s.Box(new Vector3(0f, 1.75f, 0f), new Vector3(1.66f, 1f, 1.86f), Glass, smooth: 0.88f);
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f }) s.Box(new Vector3(x * 0.83f, 1.75f, z * 0.93f), new Vector3(0.14f, 1f, 0.14f), White);
            foreach (float x in new[] { -1f, 1f }) s.Box(new Vector3(x * 0.84f, 1.75f, 0.1f), new Vector3(0.06f, 1f, 0.08f), White);
            // the lamp under the eaves shows who is in at night
            s.Box(new Vector3(0f, 2.22f, 0f), new Vector3(1.72f, 0.07f, 1.92f), Warm, lamp: 1.5f);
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

        static void Sand()
        {
            var s = new Shape();
            var random = new System.Random(3);
            const int sides = 11;
            var rings = new[] { (r: 1.7f, y: 0f), (r: 1.15f, y: 0.62f), (r: 0.45f, y: 1.12f) }.Select(k => Enumerable.Range(0, sides).Select(i =>
            {
                float a = i * Mathf.PI * 2f / sides, r = k.r * (0.86f + 0.28f * (float)random.NextDouble());
                return new Vector3(Mathf.Cos(a) * r, k.y * (0.9f + 0.2f * (float)random.NextDouble()), Mathf.Sin(a) * r * 0.9f);
            }).ToArray()).ToArray();
            for (int k = 0; k < 2; k++)
                for (int i = 0; i < sides; i++)
                    s.Face((i + k) % 3 == 0 ? SandShade : SandTone, 0.05f, 0f, rings[k][i], rings[k + 1][i], rings[k + 1][(i + 1) % sides], rings[k][(i + 1) % sides]);
            for (int i = 0; i < sides; i++) s.Face(SandTone, 0.05f, 0f, rings[2][i], new Vector3(0f, 1.24f, 0f), rings[2][(i + 1) % sides]);
            Save(Part(null, "CitySand", s));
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

            Own(PropKind.Lamp, "CityLamp", V(0.5f, 7.6f, 5f), V(0.36f, 7f, 0.36f));
            Own(PropKind.LampDouble, "CityLampDouble", V(0.5f, 7.6f, 5.8f), V(0.36f, 7f, 0.36f));
            Own(PropKind.Signal, "CitySignal", V(5f, 6.6f, 0.6f), V(0.36f, 6f, 0.36f));
            Own(PropKind.Gate, "CityGate", V(3.6f, 1.2f, 0.6f), V(0.36f, 1.2f, 0.42f));
            Own(PropKind.Booth, "CityBooth", V(2.4f, 2.6f, 2.6f), V(1.8f, 2.5f, 2f));
            Own(PropKind.ParkingSign, "CityParkingSign", V(1.6f, 4.5f, 0.3f), V(0.3f, 4.5f, 0.3f), 6f, 60f);
            Own(PropKind.PayMachine, "CityPayMachine", V(0.8f, 1.7f, 0.6f), V(0.66f, 1.7f, 0.5f), 5f, 90f);
            Own(PropKind.WorkSign, "CityWorkSign", V(1.6f, 2.7f, 0.5f), V(1.3f, 2.4f, 0.4f), 2.5f, 20f);
            Own(PropKind.Sand, "CitySand", V(3.4f, 1.3f, 3.2f), V(2.3f, 1f, 2.1f), sound: 3);
            Own(PropKind.Jersey, "CityJersey", V(0.8f, 1f, 5.9f), V(0.5f, 1f, 5.9f), sound: 3);
            Own(PropKind.Cone, "CityCone", V(0.5f, 0.85f, 0.5f), V(0.4f, 0.85f, 0.4f), 0.6f, 3f, 1);
            Own(PropKind.Bollard, "CityBollard", V(0.3f, 0.94f, 0.3f), V(0.26f, 0.94f, 0.26f), 3f, 22f);
            // taller than it looks, as the garden edge beside it: nobody lands between a house and its hedge
            Own(PropKind.GardenGate, "CityGardenGate", V(2f, 1.3f, 0.45f), V(1.9f, 3.2f, 0.36f));
            Own(PropKind.MenuBoard, "CityMenuBoard", V(0.7f, 1.05f, 0.6f), V(0.66f, 1f, 0.5f), 1.5f, 9f, 1);
            Own(PropKind.Bin, "CityBin", V(0.76f, 1.16f, 0.5f), V(0.7f, 1.1f, 0.5f), 3f, 25f);
            Own(PropKind.Goal, "CityGoal", V(5.2f, 2.2f, 1.1f), V(5.1f, 2.1f, 0.6f), 5f, 70f);
            Own(PropKind.Floodlight, FloodlightKit.StandPath, V(1.6f, 7f, 1f), V(0.4f, 6.5f, 0.4f));
            Old(PropKind.StopSign, "TrafficSubStopSign", V(0.74f, 2.67f, 0.1f), V(0.3f, 2.67f, 0.2f), 4f, 25f);
            Old(PropKind.Billboard, "CityGenBillboard", V(8f, 9f, 1f), V(8f, 9f, 1f));
            Old(PropKind.Excavator, "QuarryExcavator", V(4.5f, 5f, 9f), V(4f, 4f, 7f));
            Old(PropKind.Crane, "RedLightSiteCrane", V(24f, 60f, 24f), V(5.9f, 60f, 5.9f));
            // its tower is not in the middle of its box: the jib is long on one side
            kit.Find(PropKind.Crane).centre = new Vector2(4.72f, 4.71f);
            Old(PropKind.SiteFrame, "RedLightSiteScaffold", V(20f, 20f, 6f), V(20f, 20f, 6f));
            kit.fences = new[] { Prefab("CityFenceChain"), Prefab("CityFenceHigh"), Prefab("CityHoarding") };
            kit.beacon = Prefab("CityBeacon");
        }
    }
}
