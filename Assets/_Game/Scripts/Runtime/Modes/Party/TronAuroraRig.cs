using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Sinking stones, rune pulse, aurora curtains and marsh lights at the stone circle.</summary>
    public sealed class TronAuroraRig : MonoBehaviour
    {
        // an edge 1.8 m (half diagonal) inside a stone's centre clears it; further on it is gone, so no car sees it give way
        const float SinkStart = 2f;
        const float SinkSpan = 4f;

        const float CurtainRate = 1f / 15f;
        const int CurtainColumns = 40;
        static readonly float[] RowHeight = { 0f, 0.16f, 0.55f, 1f };
        static readonly float[] RowAlpha = { 0f, 0.8f, 0.34f, 0f };
        static readonly Color[] RowColor =
        {
            new(0.3f, 1f, 0.55f), new(0.25f, 1f, 0.5f), new(0.15f, 0.8f, 0.6f), new(0.5f, 0.2f, 0.9f),
        };
        // degrees for bearing and span, metres otherwise
        static readonly (float bearing, float span, float radius, float bottom, float height)[] Curtains =
        {
            (20f, 70f, 380f, 70f, 170f), (110f, 60f, 340f, 90f, 150f), (190f, 80f, 420f, 60f, 190f),
            (285f, 55f, 360f, 85f, 160f), (345f, 40f, 300f, 100f, 120f),
        };

        Func<float> edgeHalf;
        Transform[] stones;
        float[] reach, heights;
        float stoneHeight;
        float[] shown;

        Material runeGlow, curtainGlow, wispGlow;
        Mesh curtainMesh;
        readonly List<Vector3> vertices = new();
        readonly List<Color> colors = new();
        float nextCurtain;

        struct Wisp
        {
            public Transform transform;
            public Vector3 home;
            public float phase;
        }
        Wisp[] wisps;

        public void Setup(Func<float> edge, Transform[] ringStones, float[] stoneReach, float[] stoneHeights, float tallest, List<Renderer> runes)
        {
            edgeHalf = edge;
            stones = ringStones;
            reach = stoneReach;
            heights = stoneHeights;
            stoneHeight = tallest;
            shown = new float[ringStones.Length];

            runeGlow = ArenaKit.Glow(new Color(0.35f, 1f, 0.6f, 1f), 1.6f);
            foreach (var r in runes) r.sharedMaterial = runeGlow;

            BuildCurtains();
            BuildWisps();
        }

        void Update()
        {
            ShowStones();
            float t = Time.time;
            ArenaKit.SetGlow(runeGlow, new Color(0.35f, 1f, 0.6f, 1f), 1.5f + 0.6f * Mathf.Sin(t * 0.9f));
            if (t >= nextCurtain)
            {
                nextCurtain = t + CurtainRate;
                WaveCurtains(t);
            }
            for (int i = 0; i < wisps.Length; i++)
            {
                float phase = wisps[i].phase + t;
                wisps[i].transform.position = wisps[i].home + new Vector3(
                    Mathf.Sin(phase * 0.23f) * 6f, Mathf.Sin(phase * 0.71f) * 0.9f, Mathf.Cos(phase * 0.19f) * 6f);
            }
        }

        void ShowStones()
        {
            if (edgeHalf == null) return;
            float edge = edgeHalf();
            for (int i = 0; i < stones.Length; i++)
            {
                var stone = stones[i];
                if (!stone) continue;
                float sink = Mathf.Clamp01((reach[i] - SinkStart - edge) / SinkSpan);
                if (Mathf.Approximately(sink, shown[i])) continue;
                // slow at first, then drops fast; a new round's edge puts it back
                float depth = sink * sink * (stoneHeight * heights[i] + 0.3f);
                Vector3 at = stone.position;
                float floor = transform.position.y;
                stone.position = new Vector3(at.x, floor - depth, at.z);
                stone.gameObject.SetActive(sink < 1f);
                shown[i] = sink;
            }
        }

        void BuildCurtains()
        {
            var go = new GameObject("AuroraCurtains");
            go.transform.SetParent(transform, false);
            curtainMesh = new Mesh { name = "AuroraCurtains" };
            curtainMesh.MarkDynamic();
            var triangles = new List<int>();
            int rows = RowHeight.Length, columns = CurtainColumns + 1;
            for (int c = 0; c < Curtains.Length; c++)
            {
                int start = c * rows * columns;
                for (int k = 0; k < CurtainColumns; k++)
                    for (int r = 0; r < rows - 1; r++)
                    {
                        int a = start + k * rows + r, b = a + rows;
                        triangles.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                    }
            }
            WaveCurtains(0f);
            curtainMesh.SetTriangles(triangles, 0);
            curtainMesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = curtainMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            curtainGlow = ArenaKit.Glow(Color.white, 1.5f);
            // additive, and visible from both sides of a sheet
            curtainGlow.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            curtainGlow.SetFloat("_Cull", 0f);
            renderer.sharedMaterial = curtainGlow;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // sheets fold slowly with rays running through; sines only, so it stays cheap
        void WaveCurtains(float t)
        {
            vertices.Clear();
            colors.Clear();
            for (int c = 0; c < Curtains.Length; c++)
            {
                var (bearing, span, radius, bottom, height) = Curtains[c];
                for (int k = 0; k <= CurtainColumns; k++)
                {
                    float along = k / (float)CurtainColumns;
                    float angle = (bearing + span * along + 4f * Mathf.Sin(k * 0.21f + t * 0.17f + c)) * Mathf.Deg2Rad;
                    float r = radius + 16f * Mathf.Sin(k * 0.37f + t * 0.26f + c * 2f);
                    float low = bottom + 10f * Mathf.Sin(k * 0.19f - t * 0.21f + c);
                    float rays = 0.55f + 0.45f * Mathf.Sin(k * 0.9f + t * 0.7f + c) * Mathf.Sin(k * 0.23f - t * 0.31f);
                    float ends = Mathf.Sin(along * Mathf.PI);
                    float sinA = Mathf.Sin(angle), cosA = Mathf.Cos(angle);
                    for (int row = 0; row < RowHeight.Length; row++)
                    {
                        vertices.Add(new Vector3(sinA * r, low + height * RowHeight[row] * (0.8f + 0.2f * rays), cosA * r));
                        Color color = RowColor[row];
                        color.a = RowAlpha[row] * rays * ends;
                        colors.Add(color);
                    }
                }
            }
            curtainMesh.SetVertices(vertices);
            curtainMesh.SetColors(colors);
        }

        void BuildWisps()
        {
            wispGlow = ArenaKit.Glow(new Color(0.55f, 1f, 0.75f, 0.9f), 2.2f);
            var rng = new System.Random(29);
            wisps = new Wisp[12];
            for (int i = 0; i < wisps.Length; i++)
            {
                // a ring out on the moor past the wall, high enough for its low rise
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                float side = 108f + (float)rng.NextDouble() * 40f;
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                float toSquare = side / Mathf.Max(Mathf.Abs(c), Mathf.Abs(s));
                Vector3 home = transform.position + new Vector3(c * toSquare, 6f + (float)rng.NextDouble() * 4f, s * toSquare);
                var box = ArenaKit.Box(transform, "MarshLight", home, Vector3.one * 0.55f, Color.white, Quaternion.Euler(45f, 0f, 35f), collider: false);
                var renderer = box.GetComponent<Renderer>();
                renderer.sharedMaterial = wispGlow;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                wisps[i] = new Wisp { transform = box.transform, home = home, phase = (float)rng.NextDouble() * 40f };
            }
        }

        void OnDestroy()
        {
            if (runeGlow) Destroy(runeGlow);
            if (curtainGlow) Destroy(curtainGlow);
            if (wispGlow) Destroy(wispGlow);
            if (curtainMesh) Destroy(curtainMesh);
        }
    }
}
