using System.Collections.Generic;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace CarParty.Tests
{
    public class MineSandTests
    {
        static readonly Vector3 Corner = new(-2820f, 300f, -250f);

        static float Dune(float x, float z) => Mathf.PerlinNoise(x * 0.035f + 117.2f, z * 0.035f + 41.7f) + 0.2f * Mathf.PerlinNoise(x * 0.095f + 363f, z * 0.095f + 12f);

        static MineSandChunk Chunk(int k = 0) => new(Corner + new Vector3(0f, 0f, k * 50f), 40f, 50f, 40, 50, Dune);

        static SandCrater Crater(System.Random rng, float length)
        {
            float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            float turn = R(0f, 6.28f);
            return new SandCrater
            {
                middle = Corner + new Vector3(R(0f, 40f), 0f, R(0f, length)), radius = R(2.6f, 5.2f), depth = R(0.7f, 2.1f), cos = Mathf.Cos(turn), sin = Mathf.Sin(turn),
                aspect = R(0.72f, 1.18f), phase = R(0f, 6.28f), roughness = R(0.02f, 0.18f),
            };
        }

        // the way the mode hands them over: only the craters that can matter round the spot
        static void Dig(MineSandChunk[] chunks, List<SandCrater> all, Vector3 spot)
        {
            var near = all.FindAll(c => Mathf.Max(Mathf.Abs(c.middle.x - spot.x), Mathf.Abs(c.middle.z - spot.z)) < 2f * SandCrater.Reach);
            foreach (var chunk in chunks) chunk.Redraw(spot, near);
        }

        static void AssertWhole(MineSandChunk chunk, List<SandCrater> craters)
        {
            for (int v = 0; v < chunk.vertices.Length; v++)
            {
                float x = chunk.corner.x + chunk.vertices[v].x, z = chunk.corner.z + chunk.vertices[v].z, height = Dune(x, z), deepest = 0f;
                foreach (var c in craters)
                {
                    float d = c.Depression(x - c.middle.x, z - c.middle.z);
                    height -= c.depth * d;
                    deepest = Mathf.Max(deepest, d);
                }
                Assert.That(chunk.vertices[v].y, Is.EqualTo(height).Within(2e-3f), $"height of {v}");
                Assert.That(chunk.colors[v].r, Is.EqualTo(deepest).Within(2e-3f), $"colour of {v}");
            }
        }

        [Test]
        public void DugOneByOneItIsTheGroundWorkedOutWhole()
        {
            var rng = new System.Random(7);
            var chunks = new[] { Chunk(), Chunk(1) };
            var craters = new List<SandCrater>();
            for (int i = 0; i < 40; i++)
            {
                craters.Add(Crater(rng, 100f));
                Dig(chunks, craters, craters[i].middle);
            }
            foreach (var chunk in chunks) AssertWhole(chunk, craters);
            // filled in again in another order
            while (craters.Count > 0)
            {
                int i = rng.Next(craters.Count);
                var spot = craters[i].middle;
                craters.RemoveAt(i);
                Dig(chunks, craters, spot);
                if (craters.Count % 10 == 0) foreach (var chunk in chunks) AssertWhole(chunk, craters);
            }
        }

        [Test]
        public void ChunksMeetWithoutAStep()
        {
            var chunks = new[] { Chunk(), Chunk(1) };
            var crater = Crater(new System.Random(3), 50f);
            crater.middle = Corner + new Vector3(20f, 0f, 49f);
            Dig(chunks, new List<SandCrater> { crater }, crater.middle);
            for (int x = 0; x <= 40; x++)
                Assert.That(chunks[0].vertices[50 * 41 + x].y, Is.EqualTo(chunks[1].vertices[x].y).Within(1e-4f));
        }

        [Test]
        public void AFarBlastLeavesAChunkAlone()
        {
            Assert.That(Chunk().Redraw(Corner + new Vector3(20f, 0f, 58f), new List<SandCrater>()), Is.False);
            Assert.That(Chunk().Redraw(Corner + new Vector3(20f, 0f, 56f), new List<SandCrater>()), Is.True);
        }

        [Test]
        public void ABlastIsCheap()
        {
            var rng = new System.Random(5);
            var chunks = new[] { Chunk(), Chunk(1) };
            var craters = new List<SandCrater>();
            for (int i = 0; i < 30; i++) craters.Add(Crater(rng, 100f));
            foreach (var c in craters) Dig(chunks, craters, c.middle);
            var mesh = new Mesh { vertices = chunks[0].vertices };
            var triangles = new List<int>();
            for (int z = 0; z < 50; z++)
            for (int x = 0; x < 40; x++)
            {
                int v = z * 41 + x;
                triangles.AddRange(new[] { v, v + 41, v + 1, v + 1, v + 41, v + 42 });
            }
            mesh.SetTriangles(triangles, 0);
            var go = new GameObject("Sand", typeof(MeshCollider));
            try
            {
                var watch = new Stopwatch();
                double whole = 0, dig = 0, normals = 0;
                var cook = new double[2];
                var collider = go.GetComponent<MeshCollider>();
                var full = collider.cookingOptions;
                const int Runs = 40;
                for (int i = 0; i < Runs; i++)
                {
                    watch.Restart(); Chunk(); whole += watch.Elapsed.TotalMilliseconds;
                    watch.Restart(); Dig(chunks, craters, craters[i % 30].middle); dig += watch.Elapsed.TotalMilliseconds;
                    watch.Restart(); mesh.vertices = chunks[0].vertices; mesh.colors = chunks[0].colors; mesh.RecalculateNormals(); mesh.RecalculateBounds(); normals += watch.Elapsed.TotalMilliseconds;
                    for (int k = 0; k < 2; k++)
                    {
                        collider.sharedMesh = null;
                        collider.cookingOptions = k == 0 ? full : full & ~(MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices);
                        watch.Restart(); collider.sharedMesh = mesh; cook[k] += watch.Elapsed.TotalMilliseconds;
                    }
                }
                Debug.Log($"[MineSand] ms: whole chunk's heights {whole / Runs:0.000}, a blast's {dig / Runs:0.000}, normals {normals / Runs:0.000}, collider {cook[0] / Runs:0.000} -> {cook[1] / Runs:0.000}");
                Assert.That(dig / Runs, Is.LessThan(2.0));
                // the cooked ground is where the mesh is
                Physics.SyncTransforms();
                for (int v = 45; v < chunks[0].vertices.Length - 45; v += 97)
                {
                    var p = chunks[0].vertices[v];
                    if (p.x < 0.5f || p.x > 39.5f) continue;
                    Assert.That(collider.Raycast(new Ray(p + new Vector3(0.01f, 20f, 0.01f), Vector3.down), out var hit, 60f));
                    Assert.That(hit.point.y, Is.EqualTo(p.y).Within(0.05f));
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(mesh);
            }
        }
    }
}
