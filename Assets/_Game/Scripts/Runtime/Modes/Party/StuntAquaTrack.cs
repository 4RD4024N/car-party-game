using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// AKROBASİ YARIŞI's "Aquapark Kaydırakları": Duvar Ustası's wall rides, hairpin, long jump and loop re-themed as a
    /// water park and run on down a hillside of three terraced pools: rollers, a funnel round a fountain, a corkscrew, a
    /// long slalom, a drop over the last waterfall and a jump into the lagoon. Blue road, yellow and blue tube lips along
    /// the rails, swim rings to dodge. The road's art and colliders are the <see cref="StuntTrack"/>'s; everything else is
    /// looks with no colliders, but for the sliding rings. Falling in a pool is <see cref="StuntAquaRig"/>'s.
    /// Numbers in metres from the start point, x across and z along the first straight.
    /// </summary>
    public static class StuntAquaTrack
    {
        // The pools' surfaces and the lawn, from the start's height. The road stays 10 m or more above the pool it crosses.
        const float SurfaceA = -17f, SurfaceB = -37f, SurfaceC = -60f, Lawn = -62f;
        const float RimAbove = 1.5f;   // the wall's coping over the water
        const float WallThick = 4f;
        const float WallLength = 40f;  // a pool wall model's length: longer sides take more of them

        static readonly Color32 RoadA = new(0x33, 0x80, 0xBF, 0xFF), RoadB = new(0x58, 0xA6, 0xB8, 0xFF), RailYellow = new(0xFA, 0xD9, 0x40, 0xFF),
            Stripe = new(0xF2, 0xF2, 0xED, 0xFF), LipBlue = new(0x2A, 0x5F, 0xA8, 0xFF), PillarWhite = new(0xE6, 0xE6, 0xEA, 0xFF),
            WallBody = new(0xC8, 0xC7, 0xC0, 0xFF), Bed = new(0x2A, 0x5F, 0xA8, 0xFF), Grass = new(0x57, 0x99, 0x40, 0xFF), Foam = new(0xF2, 0xF2, 0xED, 0xFF);

        // Water sheets: (minX, maxX, minZ, maxZ, surface). Sheets of one level meet on a line; the 0.2 keeps them off a wall's face.
        static readonly (float x0, float x1, float z0, float z1, float y)[] Sheets =
        {
            (-49.8f, 129.8f, 30.2f, 289.8f, SurfaceA), (-49.8f, 57.8f, -54.8f, 30.2f, SurfaceA),
            (58.2f, 159.8f, -55.2f, 29.8f, SurfaceB), (-49.8f, 159.8f, -469.8f, -55.2f, SurfaceB),
            (-59.8f, 299.8f, -799.8f, -470.2f, SurfaceC),
        };

        // Wall chains, the pool on their left going along them. Walls between two levels belong to the upper pool and run to the lawn.
        static readonly (float rim, Vector2[] points, bool closed)[] WallChains =
        {
            (SurfaceA + RimAbove, new Vector2[] { new(-50f, -55f), new(58f, -55f), new(58f, 30f), new(130f, 30f), new(130f, 290f), new(-50f, 290f) }, true),
            (SurfaceB + RimAbove, new Vector2[] { new(-50f, -55f), new(-50f, -470f), new(160f, -470f), new(160f, 30f), new(130f, 30f) }, false),
            (SurfaceC + RimAbove, new Vector2[] { new(-50f, -470f), new(-60f, -470f), new(-60f, -800f), new(300f, -800f), new(300f, -470f), new(160f, -470f) }, false),
        };

        // Waterfalls down the upper pools' walls: where along the wall, its width, the way it faces, from and to.
        static readonly (float x, float z, float width, Vector3 facing, float from, float to)[] Falls =
        {
            (95f, 30f, 40f, Vector3.back, SurfaceA, SurfaceB),
            (0f, -55f, 40f, Vector3.back, SurfaceA, SurfaceB),
            (58f, 10f, 36f, Vector3.right, SurfaceA, SurfaceB),
            (10f, -470f, 50f, Vector3.back, SurfaceB, SurfaceC),
            (125f, -470f, 50f, Vector3.back, SurfaceB, SurfaceC),
        };

        public static StuntTrack Build(Vector3 start)
        {
            var track = new StuntTrack("StuntMap_Walls", start, Vector3.forward);

            // The top pool: Duvar Ustası's opening, rides on both walls and the steep hairpin, then the jump and the loop.
            track.Straight(50f).WallRide(60f, 85f, -1f).Straight(20f).WallRide(60f, 85f, 1f).Straight(20f)
                .Turn(180f, 30f, 60f).Straight(40f, sweepers: 2).Jump(16f, 24f, 24f, 6f, 34f).Straight(24f).Loop(15f)
                .BoostStraight(30f).Waves(84f, 3, 1.6f);

            // The middle pool: the funnel round the fountain, then under its own first turn and into the giant tube.
            Vector3 funnelEntry = track.Line[^1];
            Vector3 entryHeading = Vector3.ProjectOnPlane(track.Line[^1] - track.Line[^2], Vector3.up).normalized;
            Vector3 fountain = funnelEntry - Vector3.Cross(Vector3.up, entryHeading) * 46f;
            track.Funnel(-360f, 46f, 24f, 50f, -16f).Straight(16f);
            int hoopsA = track.Line.Count;
            track.BoostStraight(34f);
            int hoopsAEnd = track.Line.Count;
            track.Corkscrew(110f, 12f, 1f);
            int bumpersA = track.Line.Count;
            track.Straight(24f);
            int bumpersAEnd = track.Line.Count;
            track.Slalom(220f, 11f, 2, 35f);

            // Down the last waterfall, over the jump into the lagoon, the last wall ride and home.
            int hoopsB = track.Line.Count;
            track.Hill(80f, -20f);
            int hoopsBEnd = track.Line.Count;
            track.BoostStraight(36f).Jump(18f, 22f, 30f, 6f, 36f).Straight(44f).Turn(-90f, 30f, 45f).WallRide(80f, 88f, -1f);
            int bumpersB = track.Line.Count;
            track.Straight(24f);
            int bumpersBEnd = track.Line.Count;
            track.BoostStraight(36f).Finish();

            var root = track.Root;
            Reskin(track);
            Lips(track, root);
            Collars(track, root);
            for (int i = 0; i < 3; i++) Hoop(track, root, Mathf.RoundToInt(Mathf.Lerp(hoopsA + 4, hoopsAEnd - 4, i / 2f)));
            for (int i = 0; i < 4; i++) Hoop(track, root, Mathf.RoundToInt(Mathf.Lerp(hoopsB + 8, hoopsBEnd - 8, i / 3f)));
            Bumpers(track, root, bumpersA, bumpersAEnd);
            Bumpers(track, root, bumpersB, bumpersBEnd);
            Park(track, root, start, fountain);
            return track;
        }

        // ================= The road =================

        /// <summary>The track's own road and pillars in the park's colours, and no cloud under it.</summary>
        static void Reskin(StuntTrack track)
        {
            var root = track.Root;
            int piece = 0;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i);
                string name = child.name;
                if (name == "CloudSea" || name == "CloudPuff")
                {
                    child.gameObject.SetActive(false);
                    Object.Destroy(child.gameObject);
                }
                else if (name.StartsWith("Piece_"))
                {
                    var look = child.GetComponent<MeshRenderer>();
                    if (look)
                        look.sharedMaterials = new[]
                        {
                            ArenaKit.Lit(piece++ % 2 == 0 ? RoadA : RoadB), ArenaKit.Lit(RailYellow), ArenaKit.Lit(Stripe),
                        };
                }
                else if (name == "Pillar" || name == "PillarCap")
                {
                    var look = child.GetComponent<Renderer>();
                    if (look) look.sharedMaterial = ArenaKit.Lit(PillarWhite);
                }
                else if (name == "PillarBand")
                {
                    var look = child.GetComponent<Renderer>();
                    if (look) look.sharedMaterial = ArenaKit.Lit(RailYellow);
                }
            }
        }

        static IEnumerable<(int from, int to)> Runs(StuntTrack track)
        {
            var line = track.Line;
            int from = 0;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                if (Vector3.Distance(line[i], line[i + 1]) <= 4f) continue;
                yield return (from, i);
                from = i + 1;
            }
            yield return (from, line.Count - 1);
        }

        static (Vector3 f, Vector3 u, Vector3 r) Frame(StuntTrack track, int i)
        {
            var line = track.Line;
            int a = Mathf.Max(0, i - 1), b = Mathf.Min(line.Count - 1, i + 1);
            Vector3 f = line[b] - line[a];
            f = f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
            Vector3 u = i < track.LineUp.Count ? track.LineUp[i] : Vector3.up;
            u = (u - f * Vector3.Dot(u, f)).normalized;
            return (f, u, Vector3.Cross(u, f));
        }

        /// <summary>The fat tube along the top of each rail, in yellow and blue lengths: all one mesh for the track.</summary>
        static void Lips(StuntTrack track, Transform root)
        {
            const int Sides = 6, Stride = 3;
            const float Radius = 0.42f, Out = 6.3f, Up = 1.05f, BandLength = 12f;
            var vertices = new List<Vector3>();
            var yellow = new List<int>();
            var blue = new List<int>();
            var line = track.Line;
            foreach (var (from, to) in Runs(track))
            {
                if (to - from < 2) continue;
                for (int side = -1; side <= 1; side += 2)
                {
                    float along = 0f;
                    int first = vertices.Count, rings = 0, previous = from;
                    for (int i = from; ; i = Mathf.Min(to, i + Stride))
                    {
                        var (_, u, r) = Frame(track, i);
                        along += Vector3.Distance(line[previous], line[i]);
                        previous = i;
                        Vector3 centre = line[i] + r * (side * Out) + u * Up;
                        for (int k = 0; k < Sides; k++)
                        {
                            float a = Mathf.PI * (1f / 6f + k / 3f);
                            vertices.Add(centre + r * (Mathf.Cos(a) * Radius) + u * (Mathf.Sin(a) * Radius));
                        }
                        if (rings > 0)
                        {
                            var band = Mathf.FloorToInt(along / BandLength) % 2 == 0 ? yellow : blue;
                            int here = first + rings * Sides, back = here - Sides;
                            for (int k = 0; k < Sides; k++)
                            {
                                int n = (k + 1) % Sides;
                                band.Add(back + k); band.Add(back + n); band.Add(here + k);
                                band.Add(back + n); band.Add(here + n); band.Add(here + k);
                            }
                        }
                        rings++;
                        if (i >= to) break;
                    }
                    // The ends over a jump's gap, closed.
                    int last = first + (rings - 1) * Sides;
                    for (int k = 1; k + 1 < Sides; k++)
                    {
                        blue.Add(first); blue.Add(first + k + 1); blue.Add(first + k);
                        blue.Add(last); blue.Add(last + k); blue.Add(last + k + 1);
                    }
                }
            }
            var mesh = new Mesh { name = "StuntAquaLips", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(yellow, 0);
            mesh.SetTriangles(blue, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("AquaLips");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterials = new[] { ArenaKit.Lit(RailYellow), ArenaKit.Lit(LipBlue) };
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>The flanges clamped round the rails, every so often: the joints of a slide's tube.</summary>
        static void Collars(StuntTrack track, Transform root)
        {
            const float Every = 18f;
            var line = track.Line;
            foreach (var (from, to) in Runs(track))
            {
                float since = Every * 0.5f;
                for (int i = from + 1; i < to - 2; i++)
                {
                    since += Vector3.Distance(line[i], line[i - 1]);
                    if (since < Every) continue;
                    since = 0f;
                    var (f, u, r) = Frame(track, i);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // Its bolts outward: the left one turned about the road's up.
                        var turn = Quaternion.LookRotation(f * side, u);
                        ArenaKit.Box(root, "AquaCollar", line[i] + r * (side * 6.4f) + u * 0.5f, new Vector3(0.9f, 2.4f, 1f), LipBlue, turn,
                            collider: false, art: "StuntAquaRail");
                    }
                }
            }
        }

        static void Hoop(StuntTrack track, Transform root, int i)
        {
            i = Mathf.Clamp(i, 0, track.Line.Count - 1);
            var (f, u, _) = Frame(track, i);
            ArenaKit.Box(root, "AquaHoop", track.Line[i] + u, new Vector3(19f, 19f, 2.5f), RailYellow, Quaternion.LookRotation(f, u),
                collider: false, art: "StuntAquaHoop");
        }

        /// <summary>Two swim rings sliding across a stretch of road, a quarter out of step, with always a way past them.</summary>
        static void Bumpers(StuntTrack track, Transform root, int from, int to)
        {
            for (int k = 0; k < 2; k++)
            {
                int i = Mathf.RoundToInt(Mathf.Lerp(from, to - 1, k == 0 ? 0.2f : 0.8f));
                var (f, _, r) = Frame(track, i);
                Vector3 at = track.Line[i] + Vector3.up * 0.7f;
                var ring = ArenaKit.Box(root, "AquaBumper", at, new Vector3(4.6f, 1.3f, 4.6f), new Color32(0xE6, 0x33, 0x26, 0xFF),
                    Quaternion.LookRotation(f), art: "StuntAquaFloatie");
                ring.AddComponent<Rigidbody>().isKinematic = true;
                ring.AddComponent<StuntAquaBumper>().Configure(at, r, 3.2f, 1.1f, k * Mathf.PI * 0.5f);
            }
        }

        // ================= The park =================

        static void Park(StuntTrack track, Transform root, Vector3 start, Vector3 fountain)
        {
            Vector3 At(float x, float y, float z) => start + new Vector3(x, y, z);

            var rig = root.gameObject.AddComponent<StuntAquaRig>();
            Vector3 middle = At(120f, Lawn, -255f);
            float reach = 0f;
            foreach (var p in track.Line) reach = Mathf.Max(reach, Vector3.Distance(new Vector3(p.x, middle.y, p.z), middle));
            rig.Configure(new StuntAquaRig.Pool
            {
                minX = start.x - 560f, maxX = start.x + 800f, minZ = start.z - 1200f, maxZ = start.z + 600f, surface = start.y + Lawn - 1.5f,
            }, middle, reach + 300f);

            // The lawn, with no collider: under it the rig puts a car back.
            var lawn = ArenaKit.Box(root, "AquaLawn", At(120f, Lawn - 0.1f, -300f), new Vector3(1360f, 0.2f, 1800f), Grass, collider: false);
            lawn.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The water: faceted sheets, a blue bed under them so a crack between two sheets shows blue.
            foreach (var s in Sheets)
            {
                Vector3 centre = At((s.x0 + s.x1) * 0.5f, s.y, (s.z0 + s.z1) * 0.5f);
                var size = new Vector3(s.x1 - s.x0, 0.5f, s.z1 - s.z0);
                var sheet = ArenaKit.Box(root, "AquaWater", centre, size, new Color32(0x79, 0xC3, 0xE8, 0xFF), collider: false, art: "StuntAquaWater");
                foreach (var r in sheet.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var bed = ArenaKit.Box(root, "AquaBed", centre + Vector3.down * 1f, new Vector3(size.x, 0.2f, size.z), Bed, collider: false);
                bed.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rig.AddPool(new StuntAquaRig.Pool
                {
                    minX = start.x + s.x0, maxX = start.x + s.x1, minZ = start.z + s.z0, maxZ = start.z + s.z1, surface = start.y + s.y,
                });
            }

            foreach (var (rim, points, closed) in WallChains) Walls(root, start, rim, points, closed);
            foreach (var f in Falls) Fall(rig, root, At(f.x, 0f, f.z), start.y, f.width, f.facing, f.from, f.to);

            // The tower behind the start, its deck over the road; the sign over the hairpin, facing the coming cars.
            ArenaKit.Box(root, "AquaTower", At(0f, Lawn + 41f, -26f), new Vector3(31f, 82f, 27f), PillarWhite, collider: false, art: "StuntAquaTower");
            Vector3 sign = At(30f, 13f, 270f);
            ArenaKit.Box(root, "AquaSign", sign, new Vector3(48f, 18f, 3f), LipBlue, collider: false, art: "StuntAquaSign");
            for (int side = -1; side <= 1; side += 2)
            {
                float bottom = SurfaceA - 1f, top = 6f;
                ArenaKit.Box(root, "AquaSignPost", At(30f + side * 17f, (bottom + top) * 0.5f, 270f), new Vector3(1f, top - bottom, 1f), RailYellow, collider: false);
            }
            ArenaKit.Label(root, "AquaSignText", sign + new Vector3(0f, 3f, -1.0f), Quaternion.identity, "AQUAPARK", 0.9f, Color.white);

            // The fountain in the funnel's eye.
            var spout = ArenaKit.Box(root, "AquaSpout", new Vector3(fountain.x, start.y + SurfaceB - 0.5f + 23f, fountain.z), new Vector3(22f, 46f, 22f), LipBlue,
                collider: false, art: "StuntAquaSpout");
            rig.AddSpinner(spout.transform);

            // Slides coiling down into the pools, clear of the road.
            foreach (var (x, y, z) in new[]
            {
                (110f, SurfaceA, 120f), (110f, SurfaceA, 240f), (-32f, SurfaceA, 10f),
                (130f, SurfaceB, -160f), (-20f, SurfaceB, -200f), (-20f, SurfaceB, -340f), (135f, SurfaceB, -390f),
                (200f, SurfaceC, -560f), (140f, SurfaceC, -775f),
            })
                ArenaKit.Box(root, "AquaSlide", At(x, y - 0.2f + 22f, z), new Vector3(32f, 44f, 32f), RailYellow, collider: false, art: "StuntAquaSlide");

            // Islands: 1 m of their foot under the water.
            foreach (var (x, y, z) in new[]
            {
                (105f, SurfaceA, 180f), (-30f, SurfaceA, 145f),
                (130f, SurfaceB, -260f), (-20f, SurfaceB, -110f), (-22f, SurfaceB, -420f),
                (0f, SurfaceC, -540f), (250f, SurfaceC, -600f), (30f, SurfaceC, -770f), (260f, SurfaceC, -770f),
            })
                ArenaKit.Box(root, "AquaIsland", At(x, y - 1f + 7.15f, z), new Vector3(34f, 14.3f, 33.5f), new Color32(0xE6, 0xD3, 0xA8, 0xFF), collider: false, art: "StuntAquaIsland");

            Inflatables(track, rig, root, start);
            Palms(root, start);
            Weather(root, middle, reach);
        }

        static void Walls(Transform root, Vector3 start, float rim, Vector2[] points, bool closed)
        {
            int edges = closed ? points.Length : points.Length - 1;
            for (int e = 0; e < edges; e++)
            {
                Vector2 a = points[e], b = points[(e + 1) % points.Length];
                Vector2 d2 = (b - a).normalized;
                // A corner the wall turns left round: the wall before it has the corner, so this one starts past it.
                bool hasBefore = closed || e > 0;
                if (hasBefore)
                {
                    Vector2 before = (points[(e - 1 + points.Length) % points.Length] - a).normalized * -1f;
                    float cross = before.x * d2.y - before.y * d2.x;
                    if (cross > 0.5f) a += d2 * WallThick;
                }
                float length = Vector2.Distance(a, b);
                if (length < 0.5f) continue;
                Vector3 d = new(d2.x, 0f, d2.y);
                Vector3 outward = Vector3.Cross(Vector3.up, d);
                var rotation = Quaternion.LookRotation(d);
                int count = Mathf.Max(1, Mathf.CeilToInt(length / WallLength));
                float each = length / count;
                Vector3 inner = start + new Vector3(a.x, 0f, a.y) - outward * (WallThick * 0.5f);
                // A model's coping tops out at 12 of its 12.8: the box's centre is 5.6 under the coping.
                for (int i = 0; i < count; i++)
                    ArenaKit.Box(root, "AquaWall", inner + d * (each * (i + 0.5f)) + Vector3.up * (rim - 5.6f),
                        new Vector3(WallThick, 12.8f, each), PillarWhite, rotation, collider: false, art: "StuntAquaPool");
                // What it stands on, down into the lawn; a little in from the wall's face.
                float top = rim - 11.8f, bottom = Lawn - 1f;
                if (top - bottom > 0.5f)
                {
                    Vector3 mid = inner + d * (length * 0.5f) + Vector3.up * ((top + bottom) * 0.5f);
                    ArenaKit.Box(root, "AquaWallBody", mid, new Vector3(WallThick - 0.6f, top - bottom, Mathf.Max(0.1f, length - 0.02f)), WallBody, rotation, collider: false);
                }
            }
        }

        static void Fall(StuntAquaRig rig, Transform root, Vector3 onWall, float baseY, float width, Vector3 facing, float from, float to)
        {
            float top = baseY + from + 0.3f, bottom = baseY + to;
            float height = top - bottom;
            var rotation = Quaternion.LookRotation(facing);
            Vector3 centre = new(onWall.x, (top + bottom) * 0.5f, onWall.z);
            Vector3 front = centre + facing * 0.85f;
            ArenaKit.Box(root, "AquaFall", centre + facing * 0.05f, new Vector3(width, height, 1.6f), new Color32(0x79, 0xC3, 0xE8, 0xFF), rotation, collider: false, art: "StuntAquaFall");
            // White streaks running down it, in front of it.
            Vector3 across = Vector3.Cross(Vector3.up, facing);
            var random = new System.Random(Mathf.RoundToInt(onWall.x * 7f + onWall.z * 3f));
            int count = Mathf.RoundToInt(width / 6f);
            for (int k = 0; k < count; k++)
            {
                float along = (k + 0.5f) / count * width - width * 0.5f;
                Vector3 start = front + across * along + facing * 0.05f;
                start.y = top;
                var streak = ArenaKit.Box(root, "AquaStreak", start + Vector3.down * 1.5f, new Vector3(0.5f, 3f, 0.08f), Foam, rotation, collider: false);
                streak.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rig.AddStreak(streak.transform, start, height, (float)random.NextDouble() * 30f);
            }
        }

        static void Inflatables(StuntTrack track, StuntAquaRig rig, Transform root, Vector3 start)
        {
            var random = new System.Random(1923);
            float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
            // Not under the road, where a car flying by would have nothing to see of it.
            bool Clear(Vector3 p)
            {
                for (int i = 0; i < track.Line.Count; i += 6)
                {
                    Vector3 q = track.Line[i];
                    if ((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z) < 14f * 14f) return false;
                }
                return true;
            }
            foreach (var s in Sheets)
            {
                float area = (s.x1 - s.x0) * (s.z1 - s.z0);
                int count = Mathf.Clamp(Mathf.RoundToInt(area / 3500f), 3, 22);
                for (int k = 0; k < count; k++)
                {
                    Vector3 at = start + new Vector3(Range(s.x0 + 8f, s.x1 - 8f), s.y + 0.15f, Range(s.z0 + 8f, s.z1 - 8f));
                    if (!Clear(at)) continue;
                    bool duck = k % 4 == 3;
                    var shape = duck
                        ? ArenaKit.Box(root, "AquaDuck", at + Vector3.up * 2.1f, new Vector3(4.2f, 5.2f, 6.4f), RailYellow,
                            Quaternion.Euler(0f, Range(0f, 360f), 0f), collider: false, art: "StuntAquaDuck")
                        : ArenaKit.Box(root, "AquaFloatie", at, new Vector3(5f, 1.3f, 5f), new Color32(0xE6, 0x33, 0x26, 0xFF),
                            Quaternion.Euler(0f, Range(0f, 360f), 0f), collider: false, art: "StuntAquaFloatie");
                    rig.AddFloater(shape.transform, Range(0f, 6.28f), Range(-14f, 14f), duck ? 0.18f : 0.28f);
                }
            }
        }

        static void Palms(Transform root, Vector3 start)
        {
            var random = new System.Random(77);
            float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int k = 0; k < 40; k++)
            {
                float z = Range(-880f, 360f), x;
                if (k % 2 == 0) x = Range(-180f, -72f); // the west side, all the way down
                else x = z > -450f ? Range(172f, 300f) : Range(312f, 420f); // the east, round the lagoon
                float scale = Range(0.9f, 1.5f);
                ArenaKit.Box(root, "AquaPalm", start + new Vector3(x, Lawn + 8f * scale, z), new Vector3(12f, 16f, 12.2f) * scale,
                    new Color32(0x4F, 0x8F, 0x45, 0xFF), Quaternion.Euler(0f, Range(0f, 360f), 0f), collider: false, art: "StuntAquaPalm");
            }
        }

        /// <summary>A bright holiday sky over the park, in place of the high air the track's own atmosphere brought.</summary>
        static void Weather(Transform root, Vector3 middle, float reach)
        {
            var sky = root.Find("Sky");
            var air = sky ? sky.GetComponent<DriftAtmosphere>() : null;
            if (!air) return;
            sky.position = middle;
            air.Within(Mathf.Min(reach + 170f, 700f)).ClearToSky().Configure(new Vector3(52f, -35f, 0f), new Color(1f, 0.96f, 0.86f), 1.6f,
                new Color(0.72f, 0.88f, 1f), 0.0022f, new Color(0.48f, 0.76f, 1f), new Color(0.6f, 0.8f, 1f), new Color(0.95f, 0.92f, 0.85f),
                new Color(0.55f, 0.75f, 0.85f), 1.15f);
        }
    }
}
