using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// The aerial (CarKit.Topper): a rod that bends along its length like a fishing rod and whips back, the topper nodding and
    /// turning on its tip by itself, and the flag as cloth. Visual only, computed per machine.
    /// </summary>
    public class AerialSway : MonoBehaviour
    {
        // the rod's own swing and its quicker S-shaped second one (Hz); the topper's nod and turn on the tip (Hz); squash of a soft one
        struct Profile
        {
            public float rod, nod, nodReach, turn, turnReach, squash;
        }

        static Profile ProfileOf(int topper) => topper switch
        {
            0 => new Profile { rod = 2.9f, nod = 5.5f, nodReach = 0.5f, turn = 2f, turnReach = 0.3f, squash = 1f },    // foam ball
            1 => new Profile { rod = 3.1f, nod = 5.0f, nodReach = 0.7f, turn = 1.3f, turnReach = 1.6f, squash = 0f },  // star
            2 => new Profile { rod = 3.1f, nod = 4.6f, nodReach = 0.7f, turn = 1.3f, turnReach = 1.4f, squash = 0.25f }, // heart
            3 => new Profile { rod = 2.6f, nod = 3.6f, nodReach = 1f, turn = 1.7f, turnReach = 0.9f, squash = 0.8f },  // rubber duck
            4 => new Profile { rod = 3.6f, nod = 6f, nodReach = 0f, turn = 2f, turnReach = 0f, squash = 0f },          // flag
            _ => new Profile { rod = 2.7f, nod = 4.2f, nodReach = 0.8f, turn = 1.5f, turnReach = 1.3f, squash = 0f },  // dice
        };

        public const int Rings = 11, Sides = 6;
        const float RodDamping = 0.11f, WhipPace = 3.1f, WhipDamping = 0.09f, NodDamping = 0.13f, TurnDamping = 0.10f, SquashPace = 5f, SquashDamping = 0.16f;
        // tip lean (rad) per g, the air's share of a g per (m/s)², the most it leans; the S-swing per g
        const float LeanPerG = 0.26f, Air = 0.0009f, MaxLean = 1.15f, WhipPerG = 0.10f, MaxWhip = 0.35f, NodPerG = 0.22f, MaxNod = 0.6f, MaxTurn = 1.1f;
        const float Step = 1f / 240f, Far = 70f;

        Profile profile;
        Mesh rod, flag;
        Renderer rodLook;
        Transform tip;
        FlagCloth cloth;
        Transform flagAt;
        float length, foot, thick, thin;

        RideFeel feel;
        // about the car's own axes: x to its right, y ahead; radians at the tip
        Vector2 lean, leanRate, whip, whipRate, nod, nodRate;
        float turn, turnRate, squash, squashRate, clock, time, seed;

        readonly Vector3[] line = new Vector3[Rings];
        readonly Vector3[] rodPoints = new Vector3[Rings * Sides];
        readonly Vector3[] flagPoints = new Vector3[FlagCloth.Count * 2], flagNormals = new Vector3[FlagCloth.Count * 2];
        static int[] flagTriangles;

        /// <summary>rod: rings of Sides points up the rod (CarVisuals builds it with RodMesh); tip: what sits on its end; flag: null unless it flies one.</summary>
        public void Setup(int topper, Mesh rodMesh, Renderer look, Transform tipAt, float rodLength, float from, float baseRadius, float tipRadius, MeshFilter flagFilter)
        {
            profile = ProfileOf(topper);
            rod = rodMesh;
            rodLook = look;
            tip = tipAt;
            (length, foot, thick, thin) = (rodLength, from, baseRadius, tipRadius);
            seed = Random.Range(0f, 100f);
            if (flagFilter)
            {
                cloth = new FlagCloth();
                flagAt = flagFilter.transform;
                flag = flagFilter.sharedMesh;
                flag.MarkDynamic();
            }
            rod.MarkDynamic();
            Pose();
        }

        /// <summary>A flick, as when it has just been fitted.</summary>
        public void Flick()
        {
            leanRate += new Vector2(3.5f, -5f);
            turnRate += 6f;
            squashRate += 5f;
        }

        void LateUpdate() => Advance(Time.deltaTime);

        public void Advance(float dt)
        {
            if (dt < 1e-4f || !rod) return;
            if (!feel.Read(transform, dt))
            {
                lean = leanRate = whip = whipRate = nod = nodRate = Vector2.zero;
                turn = turnRate = squash = squashRate = 0f;
                Pose();
                return;
            }
            dt = Mathf.Min(dt, 0.1f);
            time += dt;

            // the air going by, with the day's own light breeze in it
            float round = 0.6f + 0.5f * RideFeel.Gust(time, 0.05f, seed);
            Vector3 breeze = new Vector3(Mathf.Cos(round), 0f, Mathf.Sin(round)) * (1.5f + 0.9f * RideFeel.Gust(time, 0.35f, seed + 7f));
            Vector3 wind = breeze - feel.velocity;
            float speed = wind.magnitude;
            Vector3 felt = transform.InverseTransformDirection(Physics.gravity - feel.accel) / RideFeel.Gravity;
            Vector3 air = transform.InverseTransformDirection(wind) * (speed * Air);
            // gusts shake it at speed, across more than along
            Vector3 across = Vector3.Cross(Vector3.up, air);
            air += air * (0.22f * RideFeel.Gust(time, 3.1f, seed + 13f)) + across * (0.30f * RideFeel.Gust(time, 4.3f, seed + 29f));
            Vector2 push = Vector2.ClampMagnitude(new Vector2(felt.x + air.x, felt.z + air.z), RideFeel.MaxG);
            float down = Mathf.Clamp(-felt.y - 1f, -3f, 5f);

            float w1 = Pace(profile.rod), w2 = Pace(profile.rod * WhipPace), w3 = Pace(profile.nod), w4 = Pace(profile.turn), w5 = Pace(SquashPace);
            Vector2 leanTo = Vector2.ClampMagnitude(push * LeanPerG, MaxLean), whipTo = push * WhipPerG;
            float turnPush = feel.yawAccel * (2.4f * profile.turnReach);
            clock += dt;
            while (clock >= Step)
            {
                clock -= Step;
                Vector2 tipPush = (leanTo - lean) * (w1 * w1) - leanRate * (2f * RodDamping * w1);
                leanRate += tipPush * Step;
                lean += leanRate * Step;
                whipRate += ((whipTo - whip) * (w2 * w2) - whipRate * (2f * WhipDamping * w2)) * Step;
                whip += whipRate * Step;
                // the topper is left behind by the tip it sits on
                nodRate += ((push * (NodPerG * profile.nodReach) - nod) * (w3 * w3) - nodRate * (2f * NodDamping * w3) - tipPush * (0.55f * profile.nodReach)) * Step;
                nod += nodRate * Step;
                turnRate += (-turn * (w4 * w4) - turnRate * (2f * TurnDamping * w4) - turnPush) * Step;
                turn += turnRate * Step;
                squashRate += ((-0.07f * down * profile.squash - squash) * (w5 * w5) - squashRate * (2f * SquashDamping * w5)) * Step;
                squash += squashRate * Step;
            }
            if (!RideFeel.Finite(lean) || !RideFeel.Finite(whip) || !RideFeel.Finite(nod) || !float.IsFinite(turn + squash))
            {
                lean = leanRate = whip = whipRate = nod = nodRate = Vector2.zero;
                turn = turnRate = squash = squashRate = 0f;
            }
            lean = Vector2.ClampMagnitude(lean, MaxLean);
            whip = Vector2.ClampMagnitude(whip, MaxWhip);
            nod = Vector2.ClampMagnitude(nod, MaxNod);
            turn = Mathf.Clamp(turn, -MaxTurn, MaxTurn);
            squash = Mathf.Clamp(squash, -0.25f, 0.25f);

            if (!Seen()) return;
            Pose();
            if (cloth != null) Fly(dt, wind);
        }

        static float Pace(float hz) => 2f * Mathf.PI * hz;

        bool Seen()
        {
            if (!Application.isPlaying) return true;
            if (rodLook && !rodLook.isVisible) return false;
            var cam = Camera.main;
            return !cam || (cam.transform.position - transform.position).sqrMagnitude < Far * Far;
        }

        // the rod's middle line, its length kept: the lean grows from the foot to the tip, the whip runs through it as an S
        void Pose()
        {
            Vector3 at = new(0f, foot, 0f), way = Vector3.up;
            float piece = length / (Rings - 1);
            for (int i = 0; i < Rings; i++)
            {
                line[i] = at;
                way = Way(Mathf.Min(1f, (i + 0.5f) / (Rings - 1)));
                Vector3 here = Way(i / (Rings - 1f));
                Quaternion turned = Quaternion.FromToRotation(Vector3.up, here);
                float radius = Mathf.Lerp(thick, thin, i / (Rings - 1f));
                for (int s = 0; s < Sides; s++)
                {
                    float a = s * 2f * Mathf.PI / Sides;
                    rodPoints[i * Sides + s] = line[i] + turned * new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                }
                at += way * piece;
            }
            rod.vertices = rodPoints;
            rod.RecalculateBounds();
            if (!tip) return;
            Quaternion up = Quaternion.FromToRotation(Vector3.up, Way(1f));
            Vector3 lay = Vector3.Cross(Vector3.up, new Vector3(nod.x, 0f, nod.y));
            tip.localPosition = line[Rings - 1];
            tip.localRotation = up * Quaternion.AngleAxis(nod.magnitude * Mathf.Rad2Deg, lay.sqrMagnitude > 1e-10f ? lay : Vector3.right) * Quaternion.AngleAxis(turn * Mathf.Rad2Deg, Vector3.up);
            float wide = 1f / Mathf.Sqrt(1f + squash);
            tip.localScale = new Vector3(wide, 1f + squash, wide);
        }

        Vector3 Way(float s)
        {
            Vector2 a = lean * (s * (2f - s)) + whip * Mathf.Sin(1.5f * Mathf.PI * s);
            float angle = a.magnitude;
            if (angle < 1e-5f) return Vector3.up;
            a *= Mathf.Sin(angle) / angle;
            return new Vector3(a.x, Mathf.Cos(angle), a.y);
        }

        void Fly(float dt, Vector3 wind)
        {
            // the hoist runs down the rod from just under its tip
            Vector3 top = Along(0.985f), bottom = Along(0.985f - FlagCloth.Height / length);
            cloth.Advance(dt, transform.TransformDirection(bottom - top), wind, feel.accel);
            flagAt.localPosition = top;
            // the cloth keeps world directions: turned back into the car's
            Quaternion back = Quaternion.Inverse(transform.rotation);
            flagAt.localRotation = Quaternion.identity;
            var points = cloth.Points;
            for (int j = 0; j < FlagCloth.Down; j++)
                for (int i = 0; i < FlagCloth.Across; i++)
                {
                    int k = j * FlagCloth.Across + i;
                    Vector3 n = back * cloth.Normal(i, j);
                    flagPoints[k] = flagPoints[k + FlagCloth.Count] = back * points[k];
                    flagNormals[k] = n;
                    flagNormals[k + FlagCloth.Count] = -n;
                }
            flag.vertices = flagPoints;
            flag.normals = flagNormals;
            flag.RecalculateBounds();
        }

        Vector3 Along(float s)
        {
            float x = Mathf.Clamp01(s) * (Rings - 1);
            int i = Mathf.Min((int)x, Rings - 2);
            return Vector3.Lerp(line[i], line[i + 1], x - i);
        }

        /// <summary>A straight rod, its points in the order Pose() fills.</summary>
        public static Mesh RodMesh(float length, float foot, float thick, float thin)
        {
            var points = new Vector3[Rings * Sides];
            var normals = new Vector3[points.Length];
            var triangles = new int[(Rings - 1) * Sides * 6];
            int t = 0;
            for (int i = 0; i < Rings; i++)
                for (int s = 0; s < Sides; s++)
                {
                    float a = s * 2f * Mathf.PI / Sides, r = Mathf.Lerp(thick, thin, i / (Rings - 1f));
                    int k = i * Sides + s, next = i * Sides + (s + 1) % Sides;
                    normals[k] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    points[k] = normals[k] * r + Vector3.up * (foot + length * i / (Rings - 1f));
                    if (i == Rings - 1) continue;
                    foreach (int v in new[] { k, k + Sides, next, next, k + Sides, next + Sides }) triangles[t++] = v;
                }
            var mesh = new Mesh { name = "Kit (Rod)", vertices = points, normals = normals, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Both sides of the flag, streaming back.</summary>
        public static Mesh FlagMesh()
        {
            const int n = FlagCloth.Count;
            var points = new Vector3[n * 2];
            var normals = new Vector3[n * 2];
            for (int k = 0; k < n * 2; k++)
            {
                int i = k % n % FlagCloth.Across, j = k % n / FlagCloth.Across;
                points[k] = new Vector3(0f, -FlagCloth.Height * j / (FlagCloth.Down - 1f), -FlagCloth.Width * i / (FlagCloth.Across - 1f));
                normals[k] = k < n ? Vector3.left : Vector3.right;
            }
            if (flagTriangles == null)
            {
                var list = new System.Collections.Generic.List<int>();
                for (int j = 0; j < FlagCloth.Down - 1; j++)
                    for (int i = 0; i < FlagCloth.Across - 1; i++)
                    {
                        int a = j * FlagCloth.Across + i, b = a + 1, c = a + FlagCloth.Across, d = c + 1;
                        // faces the way FlagCloth.Normal points: along the flag, then down
                        list.AddRange(new[] { a, b, c, c, b, d });
                        list.AddRange(new[] { a + n, c + n, b + n, c + n, d + n, b + n });
                    }
                flagTriangles = list.ToArray();
            }
            var mesh = new Mesh { name = "Kit (Flag)", vertices = points, normals = normals, triangles = flagTriangles };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
