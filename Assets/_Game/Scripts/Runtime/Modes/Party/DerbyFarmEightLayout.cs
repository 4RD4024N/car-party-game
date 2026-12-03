using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Figure-8 geometry for "Çiftlik Çamuru", relative to the arena centre (same numbers as ArtSource/Maps/_build/DerbyFarmEight.py).</summary>
    public static class DerbyFarmEightLayout
    {
        public const float RoadWidth = 18f;
        public const float HalfRoad = RoadWidth * 0.5f;
        public const float LobeX = 38f;
        // fence is 1.2 m thick
        public const float WallOffset = 0.6f;

        const float Sq = 0.70710678f;
        public const float Ring = LobeX * Sq;
        public const float Arm = Ring;
        public const float OuterWall = Ring + HalfRoad + WallOffset;
        public const float IslandWall = Ring - HalfRoad - WallOffset;
        public const float Corner = (HalfRoad + WallOffset) / Sq;

        public const float KeepInside = HalfRoad - 2.5f;

        // walls reach 74.5 and 36.5
        public const float FloorX = 80f, FloorZ = 44f;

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

        // wall runs keep the road on their left (the fence model's inner face)
        public static (Vector2 from, Vector2 to, bool straight)[] OuterRuns()
        {
            const int arc = 23, straight = 2;
            var runs = new (Vector2, Vector2, bool)[(arc + straight * 2) * 2];
            int n = 0;
            foreach (int sign in new[] { 1, -1 })
            {
                float start = sign > 0 ? -135f : 45f;
                Vector2 Point(float degrees) => new Vector2(sign * LobeX, 0f) + OuterWall * new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
                for (int i = 0; i < arc; i++)
                    runs[n++] = (Point(start + 270f * i / arc), Point(start + 270f * (i + 1) / arc), false);
                Vector2 end = Point(start + 270f);
                Vector2 waist = new(0f, sign * Corner);
                Vector2 next = new Vector2(-end.x, end.y);
                runs[n++] = (end, Vector2.Lerp(end, waist, 0.5f), true);
                runs[n++] = (Vector2.Lerp(end, waist, 0.5f), waist, true);
                runs[n++] = (waist, Vector2.Lerp(waist, next, 0.5f), true);
                runs[n++] = (Vector2.Lerp(waist, next, 0.5f), next, true);
            }
            return runs;
        }

        public static (Vector2 from, Vector2 to, bool straight)[] IslandRuns(int sign)
        {
            const int arc = 11, straight = 2;
            var runs = new (Vector2, Vector2, bool)[arc + straight * 2];
            int n = 0;
            Vector2 middle = new(sign * LobeX, 0f);
            Vector2 tip = new(sign * Corner, 0f);
            // clockwise on the right lobe; the left lobe walks the same points the other way
            Vector2 Arc(float degrees) => middle + IslandWall * new Vector2(sign * Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
            for (int i = 0; i < 2; i++)
                runs[n++] = (Vector2.Lerp(tip, Arc(135f), i * 0.5f), Vector2.Lerp(tip, Arc(135f), (i + 1) * 0.5f), true);
            for (int i = 0; i < arc; i++)
                runs[n++] = (Arc(135f - 270f * i / arc), Arc(135f - 270f * (i + 1) / arc), false);
            for (int i = 0; i < 2; i++)
                runs[n++] = (Vector2.Lerp(Arc(-135f), tip, i * 0.5f), Vector2.Lerp(Arc(-135f), tip, (i + 1) * 0.5f), true);
            if (sign < 0)
            {
                // mirroring flips the winding, so reverse each run
                System.Array.Reverse(runs);
                for (int i = 0; i < runs.Length; i++) runs[i] = (runs[i].Item2, runs[i].Item1, runs[i].Item3);
            }
            return runs;
        }

        // close enough to a wall that no car gets behind one, none near the crossing
        public static readonly (int sign, float degrees, float off)[] Bales =
        {
            (1, 120f, 6.6f), (1, 80f, -6.6f), (1, 40f, 6.6f), (1, 0f, -6.6f), (1, -40f, 6.6f), (1, -80f, -6.6f), (1, -120f, 6.6f),
            (-1, 90f, -6.6f), (-1, 50f, 6.6f), (-1, 10f, -6.6f), (-1, -30f, 6.6f), (-1, -70f, -6.6f), (-1, -115f, 6.6f),
        };

        public static readonly (int sign, float degrees, float off)[] Wrecks = { (1, -15f, 6.8f), (-1, 30f, -6.8f) };

        // alternating lobes, each car heading for the crossing
        static readonly (int sign, float degrees)[] Starts =
        {
            (1, 100f), (-1, -100f), (1, -60f), (-1, 60f), (1, 20f), (-1, -20f), (1, -100f), (-1, 100f), (1, 60f), (-1, -60f), (1, -20f), (-1, 20f),
        };

        public static (Vector2 at, Vector2 heading) Start(int slot)
        {
            var (sign, degrees) = Starts[Mathf.Abs(slot) % Starts.Length];
            float a = degrees * Mathf.Deg2Rad;
            Vector2 tangent = degrees >= 0f ? new Vector2(-Mathf.Sin(a) * sign, Mathf.Cos(a)) : new Vector2(Mathf.Sin(a) * sign, -Mathf.Cos(a));
            return (OnLoop(sign, degrees), tangent);
        }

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
