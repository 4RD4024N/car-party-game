using System;

namespace CarParty.CombatGen
{
    /// <summary>
    /// One side of the road at one sample, outwards: the shoulder (a road band), the verge (drivable, slow, a little
    /// bumpy), then the edge's shape, a mix of two kinds where one stretch hands over to the next.
    /// </summary>
    [Serializable]
    public struct EdgeProfile
    {
        public float shoulder;
        public float verge;
        public int kindA, kindB;  // EdgeKinds indices
        public EdgeParams a, b;
        public float blend;       // share of B, 0..0.5
        public float roughness;   // bumps on the verge, 0..1

        public float Height(float x)
        {
            var ka = EdgeKinds.At(kindA);
            float h = ka != null ? ka.Height(x, a) : 0f;
            if (blend <= 0f || kindB < 0) return h;
            var kb = EdgeKinds.At(kindB);
            float hb = kb != null ? kb.Height(x, b) : 0f;
            return h + (hb - h) * blend;
        }

        public float Reach()
        {
            var ka = EdgeKinds.At(kindA);
            float r = ka != null ? ka.Reach(a) : 0f;
            if (blend <= 0f || kindB < 0) return r;
            var kb = EdgeKinds.At(kindB);
            float rb = kb != null ? kb.Reach(b) : 0f;
            return r + (rb - r) * blend;
        }
    }

    /// <summary>A planned stretch of one edge kind on one side.</summary>
    [Serializable]
    public struct EdgeRun
    {
        public bool right;
        public float from, to;    // m along the lap
        public int kind;
        public EdgeParams p;
        public bool byPiece;      // set by a piece: kept as it is, may be longer than the planner's stretches
        public bool hasVerge;     // the piece sets the verge's width too
        public float verge;
    }
}
