using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    public partial class TronMode
    {
        /// <summary>The caldera's edge: a ring of fire, and the melt that follows it in over the floor; embers in the air</summary>
        sealed class CalderaMap : Map
        {
            const int Steps = 128;
            const float WallSolid = 1.3f, WallTop = 1.9f, WallFlame = 0.9f;
            // the floor ends here and the lake begins; the melt lies this high on the floor
            const float FloorRim = 92f, FloodLift = 0.07f;
            static readonly float[] Flood = { 0f, 0.04f, 0.12f, 0.3f, 0.6f, 1f };
            static readonly Color Alarm = new(1f, 0.13f, 0.05f);
            static readonly int HotId = Shader.PropertyToID("_Hot"), GlowId = Shader.PropertyToID("_Glow"), CenterId = Shader.PropertyToID("_Center");

            readonly List<Vector3> points = new();
            readonly float[] flame = new float[Steps];
            Mesh ring;
            Material lava;
            float shown = -1f;

            public CalderaMap(string id, int sides) : base(id, sides) { }

            public override void Build()
            {
                base.Build();
                Dispose();
                shown = -1f;
                var shader = Shader.Find("CarParty/Tron Caldera Edge");
                if (!shader) return;
                lava = new Material(shader) { name = "CalderaEdge" };
                lava.SetVector(CenterId, Mode.center);

                // uv: x 1 wall / 0 floor, y share of open melt (all at the wall, crusting further out)
                var colours = new List<Color>();
                var uvs = new List<Vector2>();
                var triangles = new List<int>();
                var random = new System.Random(4242);
                for (int i = 0; i < Steps; i++)
                {
                    flame[i] = WallTop + (float)random.NextDouble() * WallFlame;
                    colours.Add(Color.white);
                    colours.Add(new Color(1f, 1f, 1f, 0.9f));
                    colours.Add(new Color(1f, 0.8f, 0.6f, 0f));
                    for (int n = 0; n < 3; n++) uvs.Add(Vector2.one);
                    int a = i * 3, b = (i + 1) % Steps * 3;
                    for (int k = 0; k < 2; k++)
                    {
                        Quad(triangles, a + k, a + k + 1, b + k + 1, b + k);
                        Quad(triangles, b + k, b + k + 1, a + k + 1, a + k);
                    }
                }
                int first = Steps * 3;
                for (int row = 0; row < Flood.Length; row++)
                    for (int i = 0; i < Steps; i++)
                    {
                        float heat = row < 2 ? 1f : Mathf.Lerp(0.6f, 0.4f, Flood[row]) * (0.7f + 0.3f * (float)random.NextDouble());
                        colours.Add(new Color(heat, heat * 0.85f, heat * 0.75f, 0.94f));
                        uvs.Add(new Vector2(0f, row < 2 ? 1f : heat * 1.3f));
                        if (row + 1 == Flood.Length) continue;
                        int a = first + row * Steps + i, b = first + row * Steps + (i + 1) % Steps;
                        Quad(triangles, a, a + Steps, b + Steps, b);
                    }
                ring = new Mesh { name = "CalderaEdge" };
                ring.MarkDynamic();
                Lay(Mode.half);
                ring.SetColors(colours);
                ring.SetUVs(0, uvs);
                ring.SetTriangles(triangles, 0);
                ring.bounds = new Bounds(Vector3.zero, new Vector3(FloorRim * 2f, 8f, FloorRim * 2f));
                var go = new GameObject("EdgeLight");
                go.transform.SetParent(Mode.root, false);
                go.transform.position = Mode.center;
                go.AddComponent<MeshFilter>().sharedMesh = ring;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = lava;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sortingOrder = -10;

                var rim = ArenaWeather.Embers(Mode.root, Mode.center + Vector3.up, Vector3.one, 60f);
                if (rim && rim.TryGetComponent(out ParticleSystem ps))
                {
                    var main = ps.main;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1f);
                    var shape = ps.shape;
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.rotation = new Vector3(90f, 0f, 0f);
                    shape.radius = 112f;
                    shape.radiusThickness = 0.18f;
                    ps.Clear();
                    ps.Simulate(main.duration, true, true);
                    ps.Play();
                }
                ArenaWeather.Embers(Mode.root, Mode.center + Vector3.up * 0.3f, new Vector3(150f, 0.2f, 150f), 6f);
            }

            static void Quad(List<int> t, int a, int b, int c, int d)
            {
                t.Add(a); t.Add(b); t.Add(c);
                t.Add(a); t.Add(c); t.Add(d);
            }

            void Lay(float edge)
            {
                points.Clear();
                static Vector3 Way(int i) => new(Mathf.Sin(i * Mathf.PI * 2f / Steps), 0f, Mathf.Cos(i * Mathf.PI * 2f / Steps));
                for (int i = 0; i < Steps; i++)
                {
                    Vector3 foot = Way(i) * edge;
                    points.Add(foot);
                    points.Add(foot + Vector3.up * WallSolid);
                    points.Add(foot + Vector3.up * flame[i]);
                }
                foreach (float share in Flood)
                    for (int i = 0; i < Steps; i++)
                        points.Add(Way(i) * Mathf.Lerp(edge, FloorRim, share) + Vector3.up * FloodLift);
                ring.SetVertices(points);
            }

            public override void ShowEdge(float edge, float warn)
            {
                if (!ring || !lava) return;
                if (!Mathf.Approximately(edge, shown))
                {
                    shown = edge;
                    Lay(edge);
                }
                lava.SetColor(HotId, Color.Lerp(EdgeColor, Alarm, warn));
                lava.SetFloat(GlowId, Mathf.Lerp(2f, 2.8f, warn));
            }

            public override void Dispose()
            {
                foreach (var thing in new Object[] { ring, lava })
                    if (thing && Application.isPlaying) Destroy(thing);
                    else if (thing) DestroyImmediate(thing);
                ring = null;
                lava = null;
            }
        }
    }
}
