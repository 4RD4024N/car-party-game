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

        // m the slope takes to reach its steepness. From nothing to 26-58° on one line it came out as a row of teeth up to 80 cm high:
        // the land's points stand 1.3-2 m apart and the line runs across them at an angle
        const float Foot = 5f;

        // flat where it starts, then its full steepness, then eases into a rounded top at its height
        public float Height(float x, in EdgeParams p)
        {
            if (x <= 0f || p.height <= 0f) return 0f;
            return (Under(x, p) - Under(x - Foot, p)) / Foot;
        }

        // the sharp-footed slope h(1 - e^(-kx)) summed from its foot to x: its mean over the last Foot metres is the rounded one
        static float Under(float x, in EdgeParams p)
        {
            if (x <= 0f) return 0f;
            float k = p.steepness / p.height;
            return k > 1e-4f ? p.height * (x - (1f - Mathf.Exp(-k * x)) / k) : 0f;
        }

        public float Reach(in EdgeParams p) => Mathf.Min(30f, 2.2f * p.height / Mathf.Max(0.1f, p.steepness) + 0.5f * Foot);
    }

    /// <summary>A rounded earth bank past the verge that tips a hitting car back toward the road. Best on bend outsides.</summary>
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
