using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cities.Game
{
    /// <summary>A city worked out as plain numbers, on any thread: its plan, the ground's meshes, the grass on them, and Hırsız Polis' places in it.</summary>
    public sealed class CityWork
    {
        const int MostClumps = 1400;

        public CityPlan plan;
        public List<CityMeshBuilder.Piece> pieces;
        /// <summary>By piece; null where nothing grows.</summary>
        public Grass[] grass;
        public CityCopsPlan cops;

        /// <summary>The grass clump's own mesh, read on the main thread.</summary>
        public sealed class Clump
        {
            public Vector3[] vertices;
            public int[][] parts;

            public static Clump Of(CityKit kit) => kit.grassClump && kit.grassMaterials.Length >= 2 && kit.grassDensity > 0f
                ? new Clump { vertices = kit.grassClump.vertices, parts = new[] { kit.grassClump.GetTriangles(0), kit.grassClump.GetTriangles(1) } } : null;
        }

        public sealed class Grass
        {
            public List<Vector3> vertices;
            public List<int>[] triangles;
        }

        public static CityWork Make(CityDefinition definition, Clump clump, bool check, bool withCops)
        {
            var work = new CityWork { plan = CityPlanner.Plan(definition, check) };
            if (withCops) work.cops = new CityCopsPlan(work.plan, definition.seed);
            work.pieces = CityMeshBuilder.Build(work.plan);
            work.grass = new Grass[work.pieces.Count];
            if (clump == null) return work;
            for (int i = 0; i < work.grass.Length; i++)
                if (work.pieces[i].collider && work.pieces[i].ground == CityGround.Grass) work.grass[i] = GrassOn(work.pieces[i], clump, definition);
            return work;
        }

        /// <summary>Grass clumps dotted over a piece of grass, in one mesh (light and deep blades): the same on every machine (seeded by the piece).</summary>
        static Grass GrassOn(CityMeshBuilder.Piece piece, Clump clump, CityDefinition definition)
        {
            var v = piece.vertices;
            var t = piece.triangles;
            var area = new float[t.Count / 3];
            float total = 0f;
            for (int i = 0; i < area.Length; i++)
            {
                Vector3 a = v[t[i * 3]], b = v[t[i * 3 + 1]], c = v[t[i * 3 + 2]];
                // only what faces up: the kerb's sides and the slope's steps take none
                var n = Vector3.Cross(b - a, c - a);
                area[i] = n.y > 0f && n.normalized.y > 0.85f ? n.magnitude * 0.5f : 0f;
                total += area[i];
            }
            int count = Mathf.Min(MostClumps, Mathf.RoundToInt(total * definition.kit.grassDensity));
            if (count == 0) return null;
            var vertices = new List<Vector3>(count * clump.vertices.Length);
            var tris = new[] { new List<int>(count * clump.parts[0].Length), new List<int>(count * clump.parts[1].Length) };
            var random = new System.Random(piece.name.GetHashCode() ^ definition.seed);
            float pick = 0f;
            int tri = 0;
            float step = total / count;
            float next = step * (float)random.NextDouble();
            for (int k = 0; k < count; k++, next += step)
            {
                // spread by area along the triangles, then at random inside the one reached
                while (tri < area.Length - 1 && pick + area[tri] < next) pick += area[tri++];
                float r1 = (float)random.NextDouble(), r2 = (float)random.NextDouble();
                if (r1 + r2 > 1f) { r1 = 1f - r1; r2 = 1f - r2; }
                Vector3 a = v[t[tri * 3]], b = v[t[tri * 3 + 1]], c = v[t[tri * 3 + 2]];
                Vector3 at = a + (b - a) * r1 + (c - a) * r2;
                var turn = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                float size = 0.75f + 0.6f * (float)random.NextDouble();
                int first = vertices.Count;
                foreach (var p in clump.vertices) vertices.Add(at + turn * (p * size));
                for (int s = 0; s < 2; s++)
                    foreach (int i in clump.parts[s]) tris[s].Add(first + i);
            }
            return new Grass { vertices = vertices, triangles = tris };
        }
    }
}
