using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The numbers of the derby's figure-8 "Çiftlik Çamuru" (ArtSource/Maps/_build/DerbyFarmEight.py has the same ones), all
    /// relative to the arena's centre, (x, z). The road is every point within <see cref="HalfRoad"/> of a centre line: two
    /// straight lines crossing at the middle at right angles, each end running on tangent into a 270 degree arc round a
    /// lobe's middle at (+-<see cref="LobeX"/>, 0). Its edges are that line's parallels, so the walls, the islands and the
    /// bots' idea of the road are one shape, and <see cref="OnRoad"/> needs only one quadrant to work on.
    /// </summary>
    public static class DerbyFarmEightLayout
    {
        public const float RoadWidth = 18f;
        public const float HalfRoad = RoadWidth * 0.5f;
        public const float LobeX = 38f;
        /// <summary>The fence's middle line stands this far off the road's edge (the fence is 1.2 m thick).</summary>
        public const float WallOffset = 0.6f;

        const float Sq = 0.70710678f;
        /// <summary>The centre line's radius round a lobe's middle; a road's straight part is as long, crossing to arc.</summary>
        public const float Ring = LobeX * Sq;
        public const float Arm = Ring;
        public const float OuterWall = Ring + HalfRoad + WallOffset; // round the lobes
        public const float IslandWall = Ring - HalfRoad - WallOffset; // round the islands
        /// <summary>How far from the crossing's middle the walls' corners stand (the island tips on X, the waist on Z).</summary>
        public const float Corner = (HalfRoad + WallOffset) / Sq;

        /// <summary>How much of the road a bot's target or a car put back keeps to: clear of a car's width from the walls.</summary>
        public const float KeepInside = HalfRoad - 2.5f;

        /// <summary>Half the floor's size. The walls reach 74.5 and 36.5.</summary>
        public const float FloorX = 80f, FloorZ = 44f;

        /// <summary>A point on a lobe's arc: <paramref name="sign"/> +1 the right (silo) lobe, -1 the left (barn); off + outward.</summary>
        public static Vector2 OnLoop(int sign, float degrees, float off = 0f)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(sign * (LobeX + (Ring + off) * Mathf.Cos(a)), (Ring + off) * Mathf.Sin(a));
        }

        /// <summary>The nearest point of the centre line.</summary>
        public static Vector2 NearestCentre(Vector2 p)
        {
            float signX = p.x < 0f ? -1f : 1f, signZ = p.y < 0f ? -1f : 1f;
            Vector2 q = new(Mathf.Abs(p.x), Mathf.Abs(p.y));
            // In this quadrant only its own straight and its own arc can be nearest.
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

        /// <summary><paramref name="p"/> itself when it is on the road and <paramref name="keep"/> from its centre line at most, else the closest such point.</summary>
        public static Vector2 OnRoad(Vector2 p, float keep = KeepInside)
        {
            Vector2 near = NearestCentre(p);
            Vector2 off = p - near;
            return off.sqrMagnitude <= keep * keep ? p : near + off.normalized * keep;
        }

        // ================= The walls: each line keeps the road on its left, as the fence model's inner face wants =================

        /// <summary>The outer wall's line, closed: a corner point then the arcs in steps of about 7.5 m.</summary>
        public static (Vector2 from, Vector2 to, bool straight)[] OuterRuns()
        {
            const int arc = 23, straight = 2;
            var runs = new (Vector2, Vector2, bool)[(arc + straight * 2) * 2];
            int n = 0;
            foreach (int sign in new[] { 1, -1 })
            {
                // Round the far end of this lobe, counter-clockwise seen from above, then in to the waist and out to the other lobe's start.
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

        /// <summary>An island's wall, closed, clockwise seen from above (the road outside it, on the left).</summary>
        public static (Vector2 from, Vector2 to, bool straight)[] IslandRuns(int sign)
        {
            const int arc = 11, straight = 2;
            var runs = new (Vector2, Vector2, bool)[arc + straight * 2];
            int n = 0;
            Vector2 middle = new(sign * LobeX, 0f);
            Vector2 tip = new(sign * Corner, 0f);
            // From the tip along the upper side, round the arc, back along the lower side: clockwise on the right lobe, so
            // the left lobe (its mirror) walks the same points the other way round.
            Vector2 Arc(float degrees) => middle + IslandWall * new Vector2(sign * Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
            for (int i = 0; i < 2; i++)
                runs[n++] = (Vector2.Lerp(tip, Arc(135f), i * 0.5f), Vector2.Lerp(tip, Arc(135f), (i + 1) * 0.5f), true);
            for (int i = 0; i < arc; i++)
                runs[n++] = (Arc(135f - 270f * i / arc), Arc(135f - 270f * (i + 1) / arc), false);
            for (int i = 0; i < 2; i++)
                runs[n++] = (Vector2.Lerp(Arc(-135f), tip, i * 0.5f), Vector2.Lerp(Arc(-135f), tip, (i + 1) * 0.5f), true);
            if (sign < 0)
            {
                // Mirrored in x it would run counter-clockwise: the same lines, each walked backward, in reverse.
                System.Array.Reverse(runs);
                for (int i = 0; i < runs.Length; i++) runs[i] = (runs[i].Item2, runs[i].Item1, runs[i].Item3);
            }
            return runs;
        }

        // ================= What lies on the road =================

        // Bales, close enough to a wall that no car gets behind one, none on the crossing or its arms: (lobe, degrees, off).
        public static readonly (int sign, float degrees, float off)[] Bales =
        {
            (1, 120f, 6.6f), (1, 80f, -6.6f), (1, 40f, 6.6f), (1, 0f, -6.6f), (1, -40f, 6.6f), (1, -80f, -6.6f), (1, -120f, 6.6f),
            (-1, 90f, -6.6f), (-1, 50f, 6.6f), (-1, 10f, -6.6f), (-1, -30f, 6.6f), (-1, -70f, -6.6f), (-1, -115f, 6.6f),
        };

        // The two wrecks: one in each loop, against the wall, lengthways on the road.
        public static readonly (int sign, float degrees, float off)[] Wrecks = { (1, -15f, 6.8f), (-1, 30f, -6.8f) };

        // Twelve starts, one lobe then the other, each car running toward the crossing: the two loops' traffic meets in it.
        static readonly (int sign, float degrees)[] Starts =
        {
            (1, 100f), (-1, -100f), (1, -60f), (-1, 60f), (1, 20f), (-1, -20f), (1, -100f), (-1, 100f), (1, 60f), (-1, -60f), (1, -20f), (-1, 20f),
        };

        /// <summary>A start: where on the road (on its centre line) and which way along it.</summary>
        public static (Vector2 at, Vector2 heading) Start(int slot)
        {
            var (sign, degrees) = Starts[Mathf.Abs(slot) % Starts.Length];
            float a = degrees * Mathf.Deg2Rad;
            // Upper half: the angle grows to 135 at the upper straight; lower half: it falls to -135. Mirrored in x on the left.
            Vector2 tangent = degrees >= 0f ? new Vector2(-Mathf.Sin(a) * sign, Mathf.Cos(a)) : new Vector2(Mathf.Sin(a) * sign, -Mathf.Cos(a));
            return (OnLoop(sign, degrees), tangent);
        }

        /// <summary>The bots' road: along both loops' centre lines, through the crossing's middle once.</summary>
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
