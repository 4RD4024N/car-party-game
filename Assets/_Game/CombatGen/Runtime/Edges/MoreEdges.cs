using System.Collections.Generic;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>Something an edge kind stands past the verge (a tree, a rock), as a point on the ground with a footprint.</summary>
    public struct EdgeThing
    {
        public Vector2 position;  // local x/z
        public float radius;      // keeps the scatter off it, and its collider
        public bool right;
    }

    /// <summary>An edge kind that puts things on the ground as well as shaping it.</summary>
    public interface IEdgeScatter
    {
        void Scatter(CombatPlan plan, EdgeRun run, System.Random random, List<EdgeThing> into);
    }

    /// <summary>
    /// No shape: the verge runs out into the land as it is. Open ground, the slow way out; the off-course check is what
    /// brings a car back. Fine on straights, poor on the outside of bends.
    /// </summary>
    [EdgeKind("open")]
    public class OpenEdge : IEdgeKind
    {
        public float Weight(in EdgeContext context) => context.outsideOfBend ? 0.9f - 0.7f * context.bendness : 0.9f;
        public EdgeParams Roll(System.Random random, in EdgeContext context) => default;
        public float Height(float x, in EdgeParams p) => 0f;
        public float Reach(in EdgeParams p) => 2f;
    }

    /// <summary>A dry creek bed past the verge: in is easy, out is a slow climb. Loses a car time, never traps it.</summary>
    [EdgeKind("ditch")]
    public class DitchEdge : IEdgeKind
    {
        public float Weight(in EdgeContext context) => context.outsideOfBend ? 0.6f - 0.5f * context.bendness : 0.6f;

        public EdgeParams Roll(System.Random random, in EdgeContext context) => new()
        {
            height = random.Range(1.8f, 3.2f),
            width = random.Range(10f, 14f),
        };

        public float Height(float x, in EdgeParams p)
        {
            if (x <= 0f || x >= p.width) return 0f;
            return -p.height * 0.5f * (1f - Mathf.Cos(2f * Mathf.PI * x / p.width));
        }

        public float Reach(in EdgeParams p) => p.width + 3f;
    }

    /// <summary>
    /// A belt of trees past the verge, two staggered rows close enough that no car fits between the trunks, thinner rows
    /// behind: from the road a forest edge, to a car a wall that gives (each trunk a round collider).
    /// </summary>
    [EdgeKind("trees")]
    public class TreeEdge : IEdgeKind, IEdgeScatter
    {
        const float RowStep = 3.1f;
        static readonly float[] Rows = { 1.6f, 4.2f, 8f, 12f };

        public float Weight(in EdgeContext context) => 1f;

        public EdgeParams Roll(System.Random random, in EdgeContext context) => new() { height = random.Range(0.2f, 0.6f) };

        // the ground lifts a little into the trees
        public float Height(float x, in EdgeParams p) => p.height * Mathf.SmoothStep(0f, 1f, x / 6f);
        public float Reach(in EdgeParams p) => 14f;

        public void Scatter(CombatPlan plan, EdgeRun run, System.Random random, List<EdgeThing> into)
        {
            var profiles = run.right ? plan.right : plan.left;
            for (int row = 0; row < Rows.Length; row++)
            {
                bool wall = row < 2;
                float step = wall ? RowStep : RowStep * 1.8f;
                float stagger = row % 2 == 1 ? step * 0.5f : 0f;
                for (float along = run.from + 3f + stagger; along < run.to - 3f; along += step)
                {
                    float jitter = random.Range(-0.4f, 0.4f) * (wall ? 1f : 2f);
                    float keep = (float)random.NextDouble();
                    if (!wall && keep < 0.35f) continue;
                    int i = plan.SampleAt(along + jitter);
                    var s = plan.samples[i];
                    var e = profiles[i];
                    float lateral = (run.right ? s.widthRight : s.widthLeft) + e.shoulder + e.verge + Rows[row] + random.Range(-0.4f, 0.4f);
                    var p = s.PointAt(run.right ? lateral : -lateral);
                    into.Add(new EdgeThing { position = new Vector2(p.x, p.z), radius = 0.55f, right = run.right });
                }
            }
        }
    }
}
