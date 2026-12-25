using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// The garage's rims and tyres, turned in code like ArtSource/RealCars/carwheels.py: axle along X, centred on the
    /// origin, outboard +X, sizes in the wheel mesh's own units. Everything is in proportion to the tyre radius, so the
    /// small Kenney wheels and the real-size ones come out alike.
    /// </summary>
    public static class KitWheels
    {
        public const int TyreSlot = 0, RimSlot = 1, DarkSlot = 2, DiscSlot = 3, StripeSlot = 4, ChromeSlot = 5, SlotCount = 6;

        /// <summary>Rim radius over tyre radius for each tyre when the rim is ours too (road, whitewall, off-road, slick, red line).</summary>
        static readonly float[] RimShare = { 0.66f, 0.62f, 0.58f, 0.78f, 0.66f };

        public static float RimRadiusFor(int tyre, float tyreRadius) => tyreRadius * RimShare[Mathf.Clamp(tyre, 0, RimShare.Length - 1)];

        /// <summary>The brake caliper in wheel space: u along the axle (outboard +), radial reach. has false when there is none.</summary>
        public struct Caliper
        {
            public bool has;
            public float uMin, uMax, rMin, rMax;
        }

        /// <summary>
        /// A tyre (tyre &gt;= 0) and/or a rim (rimStyle &gt;= 0) for one wheel, outboard +X. R tyre radius, W tyre width,
        /// rimR the radius where tyre and rim meet. A rim leaves room for the caliper and brings its own disc for it.
        /// </summary>
        public static KitMesh Build(int rimStyle, int tyre, float R, float W, float rimR, Caliper caliper)
        {
            var g = new KitMesh(SlotCount);
            if (tyre >= 0) Tyre(g, tyre, R, W, rimR);
            if (rimStyle >= 0) Rim(g, rimStyle, R, W, rimR, caliper);
            return g;
        }

        // ---- tyres ----

        static void Tyre(KitMesh g, int style, float R, float W, float rimR)
        {
            if (style == 2)
            {
                OffRoadTyre(g, R, W, rimR);
                return;
            }
            float k = R / 0.33f;
            float hw = W * 0.5f, H = Mathf.Max(R - rimR, 0.02f * k);
            bool slick = style == 3;
            float bulge = (slick ? 0.004f : 0.010f) * k;
            float shoulder = slick ? 0.05f : 0.10f;
            // one side, from the bead up to the shoulder (a negative: the inner side)
            var side = new List<Vector2>
            {
                new(-0.80f * hw, rimR - 0.012f * k),
                new(-0.86f * hw, rimR + 0.10f * H),
                new(-hw - bulge * 0.4f, rimR + 0.32f * H),
                new(-hw - bulge, rimR + 0.55f * H),
                new(-hw - bulge * 0.3f, rimR + 0.80f * H),
                new(-0.93f * hw, R - shoulder * H * 0.6f),
            };
            var prof = new List<Vector2>(side);
            float tw = 0.86f * hw;
            // tread: grooves across, as dips in the running surface
            int grooves = slick ? 0 : 3;
            float gw = 0.010f * k, gd = 0.006f * k;
            prof.Add(new Vector2(-tw, R));
            for (int i = 0; i < grooves; i++)
            {
                float x = -tw + (i + 1) * 2f * tw / (grooves + 1);
                prof.Add(new Vector2(x - gw * 0.5f, R));
                prof.Add(new Vector2(x - gw * 0.5f + 0.001f * k, R - gd));
                prof.Add(new Vector2(x + gw * 0.5f - 0.001f * k, R - gd));
                prof.Add(new Vector2(x + gw * 0.5f, R));
            }
            prof.Add(new Vector2(tw, R));
            for (int i = side.Count - 1; i >= 0; i--) prof.Add(new Vector2(-side[i].x, side[i].y));

            g.Lathe(TyreSlot, prof, 40, Vector3.zero, false);

            // a painted band on the outer wall: white wall, red line
            if (style == 1 || style == 4)
            {
                float from = style == 1 ? 0.12f : 0.40f, to = style == 1 ? 0.55f : 0.50f;
                var band = new List<Vector2>();
                for (int i = 0; i <= 4; i++)
                {
                    float r = rimR + Mathf.Lerp(to, from, i / 4f) * H;
                    band.Add(new Vector2(WallA(side, r) + 0.0015f * k, r));
                }
                g.Lathe(StripeSlot, band, 40, Vector3.zero, false);
            }
        }

        /// <summary>Shoulder blocks round an off-road tyre, each side; the same in carwheels.py and in the drawn tread.</summary>
        public const int Blocks = 20;
        // half the gap between two blocks, of their pitch
        const float LugGap = 0.12f;

        // carwheels.py's _lug_tyre: a round carcass with square blocks over the shoulders, the sides half a pitch apart
        static void OffRoadTyre(KitMesh g, float R, float W, float rimR)
        {
            float k = R / 0.33f, hw = W * 0.5f, H = Mathf.Max(R - rimR, 0.02f * k);
            float bulge = 0.014f * k, d = 0.011f * k, crown = 0.004f * k, wide = hw + bulge;
            Vector2[] carcass =
            {
                new(0.80f * hw, rimR - 0.012f * k), new(0.86f * hw, rimR + 0.10f * H), new(hw + bulge * 0.2f, rimR + 0.30f * H),
                new(wide, rimR + 0.55f * H),
            };
            // from the wall over the shoulder to the tread: on a block, and in the gap
            (Vector2 block, Vector2 gap)[] lug =
            {
                (new(hw + 0.85f * bulge, rimR + 0.68f * H), new(hw + 0.85f * bulge, rimR + 0.68f * H)),
                (new(hw + 0.75f * bulge, rimR + 0.72f * H), new(hw + 0.55f * bulge, rimR + 0.72f * H)),
                (new(0.99f * hw, R - 0.016f * k), new(0.93f * hw, R - 0.016f * k - 0.6f * d)),
                (new(0.93f * hw, R - 0.004f * k), new(0.86f * hw, R - 0.004f * k - d)),
                (new(0.66f * wide, R - 0.4f * crown), new(0.68f * wide, R - 0.4f * crown - d)),
                (new(0.61f * wide, R - 0.35f * crown), new(0.61f * wide, R - 0.35f * crown)),
            };
            var points = new List<Vector3>();
            var triangles = new List<int>();
            List<(float turn, int point)> last = null;

            void Ring(List<(float turn, Vector2 at)> ring)
            {
                var now = new List<(float turn, int point)>();
                foreach (var (turn, at) in ring)
                {
                    float angle = turn * 2f * Mathf.PI;
                    now.Add((turn, points.Count));
                    points.Add(new Vector3(at.x, at.y * Mathf.Cos(angle), at.y * Mathf.Sin(angle)));
                }
                if (last != null) Join(last, now, triangles);
                last = now;
            }

            List<(float, Vector2)> Even(float a, float r)
            {
                var ring = new List<(float, Vector2)>();
                for (int i = 0; i < Blocks * 2; i++) ring.Add((i / (Blocks * 2f), new Vector2(a, r)));
                return ring;
            }

            List<(float, Vector2)> Cut(Vector2 block, Vector2 gap, int side)
            {
                block.x *= side;
                gap.x *= side;
                var ring = new List<(float, Vector2)>();
                for (int i = 0; i < Blocks; i++)
                {
                    // a block's edge lies on angle 0, so the tyre's box is its full diameter
                    float middle = i + LugGap + (side < 0 ? 0.5f : 0f);
                    ring.Add(((middle - LugGap) / Blocks, block));
                    ring.Add(((middle - 0.8f * LugGap) / Blocks, gap));
                    ring.Add(((middle + 0.8f * LugGap) / Blocks, gap));
                    ring.Add(((middle + LugGap) / Blocks, block));
                }
                return ring;
            }

            foreach (var p in carcass) Ring(Even(-p.x, p.y));
            foreach (var (block, gap) in lug) Ring(Cut(block, gap, -1));
            Ring(Even(0f, R));
            for (int i = lug.Length - 1; i >= 0; i--) Ring(Cut(lug[i].block, lug[i].gap, 1));
            for (int i = carcass.Length - 1; i >= 0; i--) Ring(Even(carcass[i].x, carcass[i].y));
            g.Shell(TyreSlot, points, triangles, 0.77f);
        }

        // triangles between two closed rings of points in order of their angle (turns), each starting within half a pitch of 0
        static void Join(List<(float turn, int point)> a, List<(float turn, int point)> b, List<int> triangles)
        {
            int i = 0, j = 0;
            while (i < a.Count || j < b.Count)
            {
                float nextA = i < a.Count ? a[(i + 1) % a.Count].turn + (i + 1) / a.Count : float.MaxValue;
                float nextB = j < b.Count ? b[(j + 1) % b.Count].turn + (j + 1) / b.Count : float.MaxValue;
                int pa = a[i % a.Count].point, pb = b[j % b.Count].point;
                bool stepA = nextA <= nextB;
                triangles.Add(pa);
                triangles.Add(stepA ? a[(i + 1) % a.Count].point : b[(j + 1) % b.Count].point);
                triangles.Add(pb);
                if (stepA) i++;
                else j++;
            }
        }

        // the outer wall's a at radius r (the inner side's points mirrored)
        static float WallA(List<Vector2> side, float r)
        {
            for (int i = 0; i < side.Count - 1; i++)
            {
                if (r < side[i].y || r > side[i + 1].y) continue;
                float t = Mathf.InverseLerp(side[i].y, side[i + 1].y, r);
                return -Mathf.Lerp(side[i].x, side[i + 1].x, t);
            }
            return -side[side.Count - 1].x;
        }

        // ---- rims ----

        static void Rim(KitMesh g, int style, float R, float W, float rimR, Caliper cal)
        {
            float k = R / 0.33f;
            float hw = W * 0.5f, af = 0.80f * hw;
            if (KitRims.Has(style))
            {
                float back = KitRims.Fit(g, style, k, af, rimR, cal);
                Backing(g, k, af, back, cal);
                return;
            }
            float lip = 0.012f * k, drop = 0.026f * k;
            // barrel: outer lip, the well, the inner lip (carwheels._rim)
            var barrel = new List<Vector2>
            {
                new(af - 0.007f * k, rimR + lip), new(af + 0.003f * k, rimR + lip), new(af + 0.007f * k, rimR + lip - 0.005f * k),
                new(af + 0.006f * k, rimR + 0.004f * k), new(af - 0.002f * k, rimR - 0.008f * k), new(af - 0.03f * k, rimR - 0.014f * k),
                new(af * 0.3f, rimR - drop), new(-af + 0.03f * k, rimR - drop), new(-af + 0.002f * k, rimR - 0.010f * k),
                new(-af - 0.006f * k, rimR + 0.004f * k), new(-af - 0.007f * k, rimR + lip - 0.005f * k), new(-af - 0.003f * k, rimR + lip),
                new(-af + 0.007f * k, rimR + lip),
            };
            g.Lathe(RimSlot, barrel, 40, Vector3.zero, true);

            float inner = rimR - drop; // the well, behind the face
            // the face reaches the barrel just inside the outer lip, so no ring of gap shows round it
            float faceR = rimR - 0.010f * k;
            float t = 0.028f * k, dish = style == 3 ? 0.07f * k : 0.012f * k;
            float margin = 0.006f * k;
            // the face's front: just inside the lip, or further out when the caliper needs the room behind it
            float front = af - 0.008f * k;
            if (cal.has) front = Mathf.Max(front, cal.uMax + margin + dish + t);
            Backing(g, k, af, inner, cal);

            float hub = 0.22f * inner;
            switch (style)
            {
                case 0: // five spokes
                    Spokes(g, 5, hub * 0.85f, faceR, 0f, 0.15f * R, 0.10f * R, front, dish, t);
                    break;
                case 1: // multi-spoke
                    Spokes(g, 10, hub * 0.85f, faceR, 0f, 0.07f * R, 0.05f * R, front, dish, t * 0.85f);
                    break;
                case 2: // mesh: crossing spokes
                {
                    float d = Mathf.PI / 10f;
                    Spokes(g, 10, hub * 0.85f, faceR * 0.92f, d, 0.045f * R, 0.035f * R, front, dish, t * 0.7f);
                    Spokes(g, 10, hub * 0.85f, faceR * 0.92f, -d, 0.045f * R, 0.035f * R, front - 0.004f * k, dish, t * 0.7f);
                    // the outer ring they meet
                    g.Lathe(RimSlot, new List<Vector2> { new(front, faceR), new(front, faceR * 0.9f), new(front - t, faceR * 0.9f) }, 40, Vector3.zero, true);
                    break;
                }
                case 3: // deep dish: a wide flat lip, the spokes far back
                {
                    float rIn = faceR * 0.66f;
                    float lipFront = Mathf.Max(front, af);
                    g.Lathe(RimSlot, new List<Vector2>
                    {
                        new(lipFront, rimR + lip * 0.5f), new(lipFront, rIn), new(lipFront - dish, rIn), new(lipFront - dish, rIn * 0.96f),
                    }, 40, Vector3.zero, true);
                    Spokes(g, 8, hub * 0.85f, rIn * 0.98f, 0f, 0.06f * R, 0.05f * R, lipFront - dish, 0f, t * 0.8f);
                    Lugs(g, 8, hub * 0.75f, lipFront - dish + 0.004f * k, 0.008f * k);
                    break;
                }
                case 4: // steel: a pressed disc with round holes
                {
                    var face = new List<Vector2>
                    {
                        new(front - 0.004f * k, faceR), new(front, faceR * 0.88f), new(front - 0.014f * k, faceR * 0.74f),
                        new(front - 0.014f * k, faceR * 0.44f), new(front + 0.004f * k, faceR * 0.34f), new(front + 0.004f * k, 0f),
                    };
                    g.Lathe(RimSlot, face, 40, Vector3.zero, true);
                    // its back, so it is solid from inside the barrel too
                    g.Lathe(RimSlot, new List<Vector2> { new(front - t, 0f), new(front - t, faceR) }, 40, Vector3.zero, true);
                    float holeR = faceR * 0.59f, holeSize = faceR * 0.075f;
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = i * Mathf.PI * 2f / 6f + Mathf.PI / 6f;
                        var at = new Vector3(front - 0.0135f * k, Mathf.Cos(ang) * holeR, Mathf.Sin(ang) * holeR);
                        g.Tube(DarkSlot, at - Vector3.right * 0.002f * k, at + Vector3.right * 0.001f * k, holeSize, holeSize, 12);
                    }
                    Lugs(g, 5, faceR * 0.24f, front + 0.004f * k, 0.008f * k);
                    break;
                }
                case 5: // turbine: swept blades over a dark disc
                {
                    float sweep = 0.5f;
                    for (int i = 0; i < 14; i++)
                    {
                        float a0 = i * Mathf.PI * 2f / 14f;
                        Beam(g, RimSlot, hub * 0.9f, a0, faceR * 0.98f, a0 + sweep, 0.045f * R, 0.045f * R, front - dish, front, t * 0.6f);
                    }
                    g.Lathe(DarkSlot, new List<Vector2> { new(front - t * 0.6f - 0.002f * k, faceR), new(front - t * 0.6f - 0.002f * k, 0f) }, 32, Vector3.zero, true);
                    break;
                }
                default: // aero disc: flat, a few small vents
                {
                    var face = new List<Vector2>
                    {
                        new(front - 0.006f * k, faceR), new(front, faceR * 0.9f), new(front + 0.006f * k, faceR * 0.5f), new(front + 0.008f * k, 0f),
                    };
                    g.Lathe(RimSlot, face, 40, Vector3.zero, false);
                    g.Lathe(RimSlot, new List<Vector2> { new(front - t, 0f), new(front - t, faceR) }, 40, Vector3.zero, true);
                    float ventR = faceR * 0.78f, ventSize = faceR * 0.06f;
                    for (int i = 0; i < 5; i++)
                    {
                        float ang = i * Mathf.PI * 2f / 5f;
                        float a = front - 0.0005f * k;
                        var at = new Vector3(a, Mathf.Cos(ang) * ventR, Mathf.Sin(ang) * ventR);
                        g.Tube(DarkSlot, at - Vector3.right * 0.002f * k, at + Vector3.right * 0.0015f * k, ventSize, ventSize, 10);
                    }
                    break;
                }
            }
            // hub and centre cap
            float hubFront = style == 3 ? Mathf.Max(front, af) - dish : style == 4 ? front + 0.004f * k : front;
            g.Lathe(RimSlot, new List<Vector2> { new(hubFront - t, hub), new(hubFront + 0.004f * k, hub), new(hubFront + 0.004f * k, 0f) }, 24, Vector3.zero, true);
            var cap = new List<Vector2>();
            float capR = hub * 0.62f, capH = 0.014f * k;
            for (int i = 0; i <= 5; i++)
            {
                float ang = i / 5f * Mathf.PI * 0.5f;
                cap.Add(new Vector2(hubFront + 0.004f * k + Mathf.Sin(ang) * capH, Mathf.Cos(ang) * capR));
            }
            g.Lathe(ChromeSlot, cap, 20, Vector3.zero, false);
        }

        // a dark wall behind the face so nothing shows through, clear of the caliper, and the caliper's disc
        static void Backing(KitMesh g, float k, float af, float inner, Caliper cal)
        {
            float backA = -0.5f * af;
            if (cal.has) backA = Mathf.Max(-af + 0.004f * k, Mathf.Min(backA, cal.uMin - 0.008f * k));
            g.Lathe(DarkSlot, new List<Vector2> { new(backA, inner), new(backA, 0f) }, 28, Vector3.zero, true);
            if (cal.has) Disc(g, cal, k, inner);
        }

        // a spoke between (r0, ang0) and (r1, ang1) in the face, its front at a0 (inner end) to a1 (outer end), t deep
        static void Beam(KitMesh g, int slot, float r0, float ang0, float r1, float ang1, float w0, float w1, float a0, float a1, float t)
        {
            Vector3 Dir(float ang) => new(0f, Mathf.Cos(ang), Mathf.Sin(ang));
            Vector3 p0 = Dir(ang0) * r0, p1 = Dir(ang1) * r1;
            Vector3 along = p1 - p0;
            Vector3 across = Vector3.Cross(Vector3.right, along).normalized;
            Vector3 s0 = across * (w0 * 0.5f), s1 = across * (w1 * 0.5f);
            Vector3 f0 = Vector3.right * a0, f1 = Vector3.right * a1, b0 = Vector3.right * (a0 - t), b1 = Vector3.right * (a1 - t);
            // rounded front: the middle of the face stands a little proud of the edges
            g.Hexa(slot, new[]
            {
                p0 - s0 + b0, p0 + s0 + b0, p1 + s1 + b1, p1 - s1 + b1,
                p0 - s0 + f0, p0 + s0 + f0, p1 + s1 + f1, p1 - s1 + f1,
            });
        }

        // n spokes from the hub to the well; twist turns the outer end (mesh); dish sinks the inner end
        static void Spokes(KitMesh g, int n, float r0, float r1, float twist, float w0, float w1, float front, float dish, float t)
        {
            for (int i = 0; i < n; i++)
            {
                float ang = i * Mathf.PI * 2f / n + Mathf.PI * 0.5f;
                Beam(g, RimSlot, r0, ang, r1 * 0.99f, ang + twist, w0, w1, front - dish, front, t);
            }
        }

        static void Lugs(KitMesh g, int n, float r, float a, float size)
        {
            for (int i = 0; i < n; i++)
            {
                float ang = i * Mathf.PI * 2f / n;
                var at = new Vector3(a, Mathf.Cos(ang) * r, Mathf.Sin(ang) * r);
                g.Tube(ChromeSlot, at, at + Vector3.right * size * 1.4f, size, size * 0.7f, 6);
            }
        }

        // a brake disc held in the caliper's middle (BrakeGlow finds it by the "BrakeDisc" material)
        static void Disc(KitMesh g, Caliper cal, float k, float inner)
        {
            float th = 0.024f * k;
            float u = (cal.uMin + cal.uMax) * 0.5f;
            float r = Mathf.Min(cal.rMax - 0.014f * k, inner * 0.92f);
            if (r <= 0.02f * k) return;
            float rIn = r * 0.52f;
            g.Lathe(DiscSlot, new List<Vector2>
            {
                new(u - th * 0.5f, rIn), new(u - th * 0.5f, r), new(u + th * 0.5f, r), new(u + th * 0.5f, rIn),
            }, 28, Vector3.zero, true);
            // the hat joining it to the hub
            g.Lathe(DarkSlot, new List<Vector2> { new(u + th * 0.5f, rIn), new(u + th * 0.5f + 0.02f * k, rIn * 0.8f), new(u + th * 0.5f + 0.02f * k, 0f) }, 20, Vector3.zero, true);
        }
    }
}
