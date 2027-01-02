using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>The sea along one side of a map: where it lies, and its surface out to the horizon. Only past the line where the land starts
    /// to fall (the terrain's coast), so a low spot inland stays dry.</summary>
    public readonly struct CombatSea
    {
        /// <summary>The surface runs on this far past the land (m): into the haze.</summary>
        const float Horizon = 2600f;
        const float Cell = 24f;
        /// <summary>The bed is never deeper than this (m): clear shallows, and the same depth on past the land's edge.</summary>
        const float Shelf = 7f;
        /// <summary>A car this far under the surface has gone into the sea (m).</summary>
        const float Under = 0.3f, FallDepth = 30f;

        public readonly bool exists;
        public readonly float level;
        readonly Vector2 centre, toward;
        readonly float shore, half;

        /// <param name="origin">The land's corner and size (local x/z): its coast is measured from the middle.</param>
        public CombatSea(CombatPlan plan, Vector2 origin, Vector2 size)
        {
            var definition = plan.definition;
            exists = definition.sea && definition.terrain.coastDrop > 0f;
            level = exists ? LevelFor(plan) : 0f;
            float a = definition.terrain.coastHeading * Mathf.Deg2Rad;
            toward = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            centre = origin + size * 0.5f;
            half = 0.5f * Mathf.Max(size.x, size.y);
            shore = definition.terrain.coastStart * half;
        }

        static float LevelFor(CombatPlan plan)
        {
            float low = float.MaxValue;
            foreach (var s in plan.samples) low = Mathf.Min(low, s.position.y);
            return low - plan.definition.seaBelowRoad;
        }

        /// <summary>A beach down from the road and a shallow shelf under the water, where the land alone would drop like a cliff. Null without a sea.</summary>
        public static ITerrainShaper Beach(CombatPlan plan)
        {
            var terrain = plan.definition.terrain;
            return plan.definition.sea && terrain.coastDrop > 0f ? new BeachShaper(plan, terrain.blend, LevelFor(plan)) : null;
        }

        sealed class BeachShaper : ITerrainShaper
        {
            const float Verge = 7f, Grade = 0.19f;
            readonly CombatPlan plan;
            readonly float reach, level;

            public BeachShaper(CombatPlan plan, float reach, float level) => (this.plan, this.reach, this.level) = (plan, reach, level);

            public void Shape(TrackDistanceField field, float[,] heights, System.Func<Vector2, float> hills)
            {
                var sea = new CombatSea(plan, field.origin, field.size);
                int res = field.resolution;
                Rows.Each(res, z =>
                {
                    for (int x = 0; x < res; x++)
                    {
                        float past = Vector2.Dot(field.PointOf(x, z) - sea.centre, sea.toward) - sea.shore;
                        if (past <= 0f) continue;
                        float h = heights[z, x];
                        ref var cell = ref field.At(x, z);
                        if (cell.segment >= 0 && cell.pastRoad > Verge)
                        {
                            float beach = cell.surfaceY - Grade * (cell.pastRoad - Verge);
                            float w = Mathf.SmoothStep(0f, 1f, past / 30f) * (1f - Mathf.SmoothStep(0f, 1f, (cell.pastRoad - reach * 0.6f) / (reach * 0.4f)));
                            if (beach > h) h = Mathf.Lerp(h, beach, w);
                        }
                        float deep = level - h;
                        if (deep > 0f) h = level - Shelf * (1f - Mathf.Exp(-deep / (Shelf * 2f)));
                        heights[z, x] = h;
                    }
                });
            }
        }

        /// <summary>Whether the sea, or the wet sand at its edge, covers ground of this height here.</summary>
        public bool Covers(Vector2 p, float ground, float margin = 0.5f) =>
            exists && ground < level + margin && Vector2.Dot(p - centre, toward) > shore;

        /// <summary>Along the lap's stretch by the sea its side stays open, so the water is in view: no bank, no belt of trees.</summary>
        public static void OpenToSea(CombatPlan plan)
        {
            const float Beside = 150f, Ends = 15f;
            var definition = plan.definition;
            if (!definition.sea || definition.terrain.coastDrop <= 0f) return;
            float a = definition.terrain.coastHeading * Mathf.Deg2Rad, line = float.MinValue;
            var toward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            foreach (var s in plan.samples) line = Mathf.Max(line, Vector3.Dot(s.position, toward));
            foreach (bool right in new[] { false, true })
            {
                float from = -1f, to = 0f;
                for (int i = 0; i < plan.samples.Length; i++)
                {
                    var s = plan.samples[i];
                    bool open = line - Vector3.Dot(s.position, toward) < Beside && Vector3.Dot(right ? s.right : -s.right, toward) > 0.35f;
                    if (open)
                    {
                        if (from < 0f) from = s.distance;
                        to = s.distance;
                    }
                    if (from < 0f || open && i < plan.samples.Length - 1) continue;
                    PieceTools.FixEdge(plan, "open", from - Ends, to + Ends, right, default, 7f);
                    from = -1f;
                }
            }
        }

        /// <summary>A box of water: a car in it goes back to its last gate.</summary>
        public FallZone Fall()
        {
            float deep = (half * 3f - shore) * 0.5f;
            var middle = centre + toward * (shore + deep);
            return new FallZone
            {
                centre = new Vector3(middle.x, level - Under - FallDepth * 0.5f, middle.y),
                halfSize = new Vector3(half * 3f, FallDepth * 0.5f, deep),
                forward = new Vector3(toward.x, 0f, toward.y),
            };
        }

        /// <summary>The surface: fine cells by the land, where waves are seen, and wide ones out to the horizon.</summary>
        public Mesh Surface()
        {
            var side = new Vector2(toward.y, -toward.x);
            var across = Marks(-half * 1.5f, half * 1.5f, -half - Horizon, half + Horizon);
            var along = Marks(shore, half * 1.5f, shore, half + Horizon);
            var vertices = new List<Vector3>(across.Count * along.Count);
            var normals = new List<Vector3>(vertices.Capacity);
            var uvs = new List<Vector2>(vertices.Capacity);
            foreach (float v in along)
                foreach (float u in across)
                {
                    var p = centre + side * u + toward * v;
                    vertices.Add(new Vector3(p.x, level, p.y));
                    normals.Add(Vector3.up);
                    uvs.Add(new Vector2(u, v));
                }
            var triangles = new List<int>(vertices.Capacity * 6);
            int row = across.Count;
            for (int z = 0; z < along.Count - 1; z++)
            for (int x = 0; x < row - 1; x++)
            {
                int a = z * row + x;
                triangles.AddRange(new[] { a, a + row, a + 1, a + 1, a + row, a + row + 1 });
            }
            var mesh = new Mesh { name = "Sea" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The bed on past the land's edge: without it the water's colour breaks where the land ends.</summary>
        public Mesh Bed()
        {
            var side = new Vector2(toward.y, -toward.x);
            float far = half + Horizon, y = level - Shelf - 0.3f;
            Vector2 middle = centre, seaward = toward;
            Vector3 At(float u, float v)
            {
                var p = middle + side * u + seaward * v;
                return new Vector3(p.x, y, p.y);
            }
            var mesh = new Mesh { name = "Sea bed", vertices = new[] { At(-far, shore), At(-far, far), At(far, far), At(far, shore) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static List<float> Marks(float from, float to, float first, float last)
        {
            var marks = new List<float>();
            if (first < from) marks.Add(first);
            int n = Mathf.Max(1, Mathf.CeilToInt((to - from) / Cell));
            for (int i = 0; i <= n; i++) marks.Add(Mathf.Lerp(from, to, i / (float)n));
            if (last > to) marks.Add(last);
            return marks;
        }
    }
}
