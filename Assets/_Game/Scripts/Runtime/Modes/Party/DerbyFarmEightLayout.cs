using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Figure-8 geometry for "Çiftlik Çamuru", relative to the arena centre (same numbers as ArtSource/Maps/_build/PartyDerby.py).</summary>
    public static class DerbyFarmEightLayout
    {
        public const float RoadWidth = 18f;
        public const float HalfRoad = RoadWidth * 0.5f;
        public const float LobeX = 38f;

        const float Sq = 0.70710678f;
        public const float Ring = LobeX * Sq;
        public const float Arm = Ring;

        public const float KeepInside = HalfRoad - 2.5f;


        /// <summary>Point on a lobe's arc: sign +1 right (silo) lobe, -1 left (barn); off is positive outward.</summary>
        public static Vector2 OnLoop(int sign, float degrees, float off = 0f)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(sign * (LobeX + (Ring + off) * Mathf.Cos(a)), (Ring + off) * Mathf.Sin(a));
        }

        public static Vector2 NearestCentre(Vector2 p)
        {
            float signX = p.x < 0f ? -1f : 1f, signZ = p.y < 0f ? -1f : 1f;
            Vector2 q = new(Mathf.Abs(p.x), Mathf.Abs(p.y));
            // per quadrant only its own straight and arc can be nearest
            float along = Mathf.Clamp((q.x + q.y) * Sq, 0f, Arm);
            Vector2 near = new(along * Sq, along * Sq);
            float best = (q - near).sqrMagnitude;
            Vector2 fromLobe = q - new Vector2(LobeX, 0f);
            float length = fromLobe.magnitude;
            if (length > 0.01f && Mathf.Atan2(fromLobe.y, fromLobe.x) <= 135f * Mathf.Deg2Rad)
            {
                Vector2 arc = new Vector2(LobeX, 0f) + fromLobe / length * Ring;
                if ((q - arc).sqrMagnitude < best) near = arc;
            }
            else if (length <= 0.01f) near = new Vector2(LobeX + Ring, 0f);
            return new Vector2(near.x * signX, near.y * signZ);
        }

        public static Vector2 OnRoad(Vector2 p, float keep = KeepInside)
        {
            Vector2 near = NearestCentre(p);
            Vector2 off = p - near;
            return off.sqrMagnitude <= keep * keep ? p : near + off.normalized * keep;
        }

        // close enough to a wall that no car gets behind one, none near the crossing
        public static readonly (int sign, float degrees, float off)[] Bales =
        {
            (1, 120f, 6.6f), (1, 80f, -6.6f), (1, 40f, 6.6f), (1, 0f, -6.6f), (1, -40f, 6.6f), (1, -80f, -6.6f), (1, -120f, 6.6f),
            (-1, 90f, -6.6f), (-1, 50f, 6.6f), (-1, 10f, -6.6f), (-1, -30f, 6.6f), (-1, -70f, -6.6f), (-1, -115f, 6.6f),
        };

        public static readonly (int sign, float degrees, float off)[] Wrecks = { (1, -15f, 6.8f), (-1, 30f, -6.8f) };

        public static Vector2[] RoadPoints()
        {
            var points = new System.Collections.Generic.List<Vector2> { Vector2.zero };
            foreach (int sign in new[] { 1, -1 })
            {
                for (int i = 0; i <= 12; i++) points.Add(OnLoop(sign, 135f - 22.5f * i));
                foreach (float s in new[] { -1f, 1f })
                    foreach (float along in new[] { 9f, 18f })
                        points.Add(new Vector2(sign * along * Sq, s * along * Sq));
            }
            return points.ToArray();
        }
    }
}
