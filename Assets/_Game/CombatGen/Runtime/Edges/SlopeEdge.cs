using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>The land rises away from the road: a car that runs up it slides back down. Cuttings, valley sides.</summary>
    [EdgeKind("slope")]
    public class SlopeEdge : IEdgeKind
    {
        public float Weight(in EdgeContext context) => context.outsideOfBend ? 0.8f : 1.2f;

        public EdgeParams Roll(System.Random random, in EdgeContext context) => new()
        {
            height = random.Range(6f, 15f),
            steepness = Mathf.Tan(random.Range(26f, 38f) * Mathf.Deg2Rad),
        };

        // starts at its full steepness and eases into a rounded top at its height
        public float Height(float x, in EdgeParams p)
        {
            if (x <= 0f || p.height <= 0f) return 0f;
            return p.height * (1f - Mathf.Exp(-p.steepness * x / p.height));
        }

        public float Reach(in EdgeParams p) => Mathf.Min(30f, 2.2f * p.height / Mathf.Max(0.1f, p.steepness));
    }

    /// <summary>
    /// A rounded bank of earth past the verge: a car that hits it is tipped back towards the road. Beyond it the ground
    /// drops back and meets the land. Best on the outside of bends.
    /// </summary>
    [EdgeKind("berm")]
    public class BermEdge : IEdgeKind
    {
        public float Weight(in EdgeContext context) => context.outsideOfBend ? 0.8f + 1.4f * context.bendness : 0.7f;

        public EdgeParams Roll(System.Random random, in EdgeContext context) => new()
        {
            height = random.Range(1.7f, 2.6f) * (context.outsideOfBend ? 1f + 0.2f * context.bendness : 1f),
            width = random.Range(7f, 10f),
        };

        // a raised cosine: flat where it starts and ends, so nothing catches a wheel; steepest about π·h/w
        public float Height(float x, in EdgeParams p)
        {
            if (x <= 0f || x >= p.width) return 0f;
            return p.height * 0.5f * (1f - Mathf.Cos(2f * Mathf.PI * x / p.width));
        }

        public float Reach(in EdgeParams p) => p.width + 4f;
    }
}
