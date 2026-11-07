using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// GECE AVI "Dev Mantar Ormanı": a fantasy forest of giant glowing mushrooms, built in code on every machine. Twisty
    /// trails run between thickets (<see cref="HauntShroomLayout"/>), two giants have spiral ramps up to their flat caps
    /// (lookouts), spore clouds hide a car, and every mushroom's pool of light gives away a hider who stays in it
    /// (<see cref="HauntShroomRig"/>). Art keys HauntShroom*, ArtSource/Maps/_build/HauntShroom.py.
    /// <para>
    /// Edge: a root wall 5 m tall, the thickets inside it, and an invisible shell 40 m tall with a ceiling at 38 m (the
    /// caps stand 14 m up and their rails reach 17.5 m). The ramps and landings have invisible walls 3.5 m over the deck;
    /// the rails shown are lower. Anything that still falls is caught by the mode's fall check.
    /// </para>
    /// </summary>
    public static class HauntShroomArena
    {
        public sealed class Result
        {
            public Transform Root;
            public HauntShroomRig Rig;
            public readonly List<Vector3> HiderSpots = new();
            public readonly List<Vector3> HunterSpots = new();
            public readonly List<Vector3> HidingPlaces = new();
            public readonly List<Vector3> Patrol = new();
        }

        // The ramp, as in HauntShroom.py (there 5 cm lower: the cap's top and the landing never share a plane).
        public const float RampRise = 14f;
        const float RampInner = 6f, RampOuter = 13.4f, LandingInner = 4.5f, LandingDegrees = 100f, ArchFrom = 300f;
        const float RailWall = 3.5f;
        const float RampBoxHeight = 15.6f;

        static readonly Color Moss = new(0.16f, 0.2f, 0.14f);
        static readonly Color Bark = new(0.16f, 0.11f, 0.08f);
        static readonly Color Deep = new(0.05f, 0.04f, 0.09f);

        static readonly Color Cyan = new(0.25f, 0.9f, 1f);
        static readonly Color Violet = new(0.62f, 0.36f, 1f);
        static readonly Color Pink = new(1f, 0.36f, 0.72f);
        static readonly Color Teal = new(0.28f, 1f, 0.72f);
        static readonly Color Amber = new(1f, 0.8f, 0.4f);

        // Worked out by the layout's checker: stems beside the trails, away from the starts, the clouds and each other.
        static readonly float[] Giants =
        {
            89.3f,-17.7f, 81.7f,72.2f, -17.7f,89.3f, -90.4f,42.1f, -102.1f,-9.3f, -83.9f,-82.4f, 28.6f,-23.7f, 50.5f,46.6f,
            6.9f,45.1f, -56.1f,13.5f, -54.2f,-41.9f, -16.7f,-30f, 54.9f,-84f,
        };
        static readonly float[] Smalls =
        {
            -47.9f,-101.6f, -14.7f,-104f, 22.9f,-95.6f, 73.5f,-83.1f, 85f,-55.5f, 97.3f,-32.5f, 97.8f,5f, 92.9f,41.2f,
            99.6f,83.1f, 51.8f,101.1f, 11.9f,87.3f, -67.4f,82.3f, -92.9f,19.8f, -97f,-34.1f, 51.6f,-18f, 58f,20.8f,
            29f,51.7f, -18.7f,54.2f, -41.3f,23.7f, -68f,-13.3f, -37f,-54.3f, 8.7f,-43.6f, 1.4f,-70.6f, -37.8f,1.3f,
        };
        // Spore clouds: x, z, radius. The glades at the trails' ends, then two across the inner loop.
        static readonly float[] Clouds =
        {
            -64,-106,10,  68,-106,10,  106,-68,10,  106,66,10,  68,106,10,  -66,106,10,  -106,66,10,  -106,-68,10,
            76,34,12,  -76,-30,12,
        };
        // Fallen hollow stems: on the trail nearest these points.
        static readonly float[] Logs = { -46,2,  48,-2,  2,-64,  6,66 };
        // The two ramped giants: x, z, the ramp's yaw. A car goes up from the ramp's (9.7, -14) heading its +z.
        static readonly float[] Plateaus = { -52,46,0,  54,-46,180 };

        public static Result Build(Vector3 center)
        {
            var result = new Result { Root = ArenaKit.Root("ShroomForest") };
            Transform root = result.Root;
            var rig = root.gameObject.AddComponent<HauntShroomRig>();
            result.Rig = rig;
            rig.Init(center, HauntShroomLayout.Half);
            Vector3 At(float x, float z, float y = 0f) => center + new Vector3(x, y, z);

            float half = HauntShroomLayout.Half, span = half * 2f + 4f;
            ArenaKit.Box(root, "Ground", At(0f, 0f, -0.5f), new Vector3(span, 1f, span), Moss, art: "HauntShroomFloor");
            // Far under everything and beyond the walls: what the lookouts see through the fog.
            ArenaKit.Box(root, "Skirt", At(0f, 0f, -3f), new Vector3(1100f, 1f, 1100f), Deep, collider: false);
            Walls(root, center, half);
            Shell(root, center, half);
            Thicket(root, rig, center);

            // The den: the mother mushroom, hunters at her foot looking south down the trail.
            Mushroom(root, rig, At(0f, 8f), 18f, 25.2f, Violet, teal: false, pool: 14f, always: true, seed: 0);
            foreach (var (x, z) in new[] { (-5f, -12f), (5f, -12f), (-5f, -5f), (5f, -5f) })
                result.HunterSpots.Add(At(x, z));

            // Giants beside the trails: each a pool of light.
            var colors = new[] { Cyan, Violet, Pink, Teal };
            for (int i = 0; i + 1 < Giants.Length; i += 2)
            {
                int n = i / 2;
                Color color = colors[n % colors.Length];
                float dia = 8.6f + (n * 7 % 5) * 0.35f, height = 11.5f + (n * 3 % 4) * 0.8f;
                Mushroom(root, rig, At(Giants[i], Giants[i + 1]), dia, height, color, color == Cyan || color == Teal, 10f, false, n + 1);
            }

            // Small ones, leaving the hollow stems' mouths free.
            var logs = new List<(Vector3 at, Vector3 along)>();
            for (int i = 0; i + 1 < Logs.Length; i += 2)
            {
                var (point, along) = HauntShroomLayout.NearestOnRoad(Logs[i], Logs[i + 1]);
                logs.Add((At(point.x, point.y), new Vector3(along.x, 0f, along.y)));
            }
            for (int i = 0; i + 1 < Smalls.Length; i += 2)
            {
                Vector3 foot = At(Smalls[i], Smalls[i + 1]);
                bool clear = true;
                foreach (var (at, _) in logs) clear &= Vector3.Distance(at, foot) > 13f;
                if (clear) SmallMushroom(root, rig, foot, colors[(i / 2) % colors.Length], i);
            }

            foreach (var (at, along) in logs)
            {
                Log(root, at, along);
                result.HidingPlaces.Add(at);
            }

            for (int i = 0; i + 2 < Plateaus.Length; i += 3)
                Plateau(root, rig, At(Plateaus[i], Plateaus[i + 1]), Plateaus[i + 2], i == 0 ? Violet : Teal, i);

            for (int i = 0; i + 2 < Clouds.Length; i += 3)
            {
                Vector3 middle = At(Clouds[i], Clouds[i + 1]);
                Cloud(root, rig, center, middle, Clouds[i + 2], i);
                // A car's place in it: its middle, or the trail through it where that is off the trail.
                if (HauntShroomLayout.Distance(Clouds[i], Clouds[i + 1]) > -1.5f)
                {
                    var (road, _) = HauntShroomLayout.NearestOnRoad(Clouds[i], Clouds[i + 1]);
                    middle = At(road.x, road.y);
                }
                result.HidingPlaces.Add(middle);
            }

            FarGiants(root, center);

            // Hiders start round the edge, each on a trail.
            foreach (var (x, z) in new[]
                     {
                         (-100f, -100f), (100f, 100f), (100f, -100f), (-100f, 100f), (0f, -84f), (0f, 84f), (-84f, 0f), (84f, 0f),
                         (-30f, -108f), (30f, 110f), (110f, -30f), (-110f, 30f), (30f, -110f), (-30f, 110f), (-110f, -30f), (110f, 30f),
                     })
            {
                var (point, _) = HauntShroomLayout.NearestOnRoad(x, z);
                result.HiderSpots.Add(At(point.x, point.y));
            }

            // The bots walk the inner loop and every other bend of the outer one.
            for (int line = 0; line < HauntShroomLayout.ClosedRoads; line++)
            {
                var raw = HauntShroomLayout.Roads[line];
                for (int k = 0; k + 1 < raw.Length; k += line == 0 ? 4 : 2)
                {
                    var (point, _) = HauntShroomLayout.NearestOnRoad(raw[k], raw[k + 1]);
                    result.Patrol.Add(At(point.x, point.y));
                }
            }

            rig.Finish();
            return result;
        }

        // ================= The edge =================

        static void Walls(Transform root, Vector3 center, float half)
        {
            const float piece = 20f, thick = 1.2f, height = 5f;
            int count = Mathf.RoundToInt(half * 2f / piece);
            for (int side = 0; side < 4; side++)
            {
                Vector3 normal = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                Vector3 along = Vector3.Cross(Vector3.up, normal);
                for (int i = 0; i < count; i++)
                {
                    Vector3 middle = center + normal * (half + thick * 0.5f) + along * (-half + piece * (i + 0.5f)) + Vector3.up * height * 0.5f;
                    // Built along its own Z (the model's length), at exactly its length: the pieces have no end caps.
                    ArenaKit.Box(root, "Wall", middle, new Vector3(thick, height, piece), Bark, Quaternion.LookRotation(along), art: "HauntShroomWall");
                }
            }
        }

        // No renderer: only stops a car. Clears the 14 m caps, their rails and anything launched off them.
        static void Shell(Transform root, Vector3 center, float half)
        {
            const float thick = 2f, height = 40f;
            float inner = half + 1.2f, length = (inner + thick) * 2f;
            for (int side = 0; side < 4; side++)
            {
                Vector3 normal = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                Solid(root, "Shell", center + normal * (inner + thick * 0.5f) + Vector3.up * (height * 0.5f - 2f),
                    new Vector3(length, height, thick), Quaternion.LookRotation(normal));
            }
            Solid(root, "Ceiling", center + Vector3.up * (height - 2f + 0.5f), new Vector3(length, 1f, length), Quaternion.identity);
        }

        static void Solid(Transform parent, string name, Vector3 middle, Vector3 size, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(middle, rotation);
            go.AddComponent<BoxCollider>().size = size;
        }

        // ================= The thickets =================

        // Every cell of a grid off the trails is thicket. The ones at its edge get a round solid, overlapping their
        // neighbours (no gap a car fits through), a car slides along them. The look is one baked model per 80 m tile.
        static void Thicket(Transform root, HauntShroomRig rig, Vector3 center)
        {
            float pitch = HauntShroomLayout.BlockPitch;
            int n = (int)((HauntShroomLayout.Half - pitch) / pitch);
            int side = n * 2 + 1;
            var blocked = new bool[side, side];
            for (int ix = -n; ix <= n; ix++)
                for (int iz = -n; iz <= n; iz++)
                    blocked[ix + n, iz + n] = HauntShroomLayout.Distance(ix * pitch, iz * pitch) > HauntShroomLayout.BlockClear;

            // Static colliders by chunks of 40 m: one object per chunk, not one per cell.
            var chunks = new Dictionary<(int, int), GameObject>();
            for (int ix = -n; ix <= n; ix++)
                for (int iz = -n; iz <= n; iz++)
                {
                    if (!blocked[ix + n, iz + n]) continue;
                    bool edge = false;
                    for (int a = -1; a <= 1 && !edge; a++)
                        for (int b = -1; b <= 1 && !edge; b++)
                        {
                            int x = ix + n + a, z = iz + n + b;
                            edge = x >= 0 && z >= 0 && x < side && z < side && !blocked[x, z];
                        }
                    if (!edge) continue;
                    var key = (Mathf.FloorToInt(ix * pitch / 40f), Mathf.FloorToInt(iz * pitch / 40f));
                    if (!chunks.TryGetValue(key, out var chunk))
                    {
                        chunk = new GameObject("ThicketSolid");
                        chunk.transform.SetParent(root, false);
                        chunk.transform.position = center;
                        chunks[key] = chunk;
                    }
                    var capsule = chunk.AddComponent<CapsuleCollider>();
                    capsule.direction = 1;
                    capsule.radius = HauntShroomLayout.BlockRadius;
                    capsule.height = 24f;
                    capsule.center = new Vector3(ix * pitch, 4f, iz * pitch);
                }

            // The looks, same box for body and glow: a tile is 80 m with 4.6 m of overhang, 13 m tall.
            const float tile = 80f, box = 89.2f, height = 13f;
            for (int tz = -1; tz <= 1; tz++)
                for (int tx = -1; tx <= 1; tx++)
                {
                    int index = (tz + 1) * 3 + (tx + 1);
                    Vector3 middle = center + new Vector3(tx * tile, height * 0.5f, tz * tile);
                    Scenery(root, "Thicket", middle, new Vector3(box, height, box), Quaternion.identity, "HauntShroomThicket" + index);
                    var glow = Scenery(root, "ThicketGlow", middle, new Vector3(box, height, box), Quaternion.identity, "HauntShroomThicketGlow" + index);
                    rig.AddThicketGlow(glow, index % 2 == 0 ? Cyan : Violet);
                }
        }

        /// <summary>A model with no collider, or nothing without one.</summary>
        static GameObject Scenery(Transform parent, string name, Vector3 middle, Vector3 size, Quaternion rotation, string key)
        {
            var shape = ArenaKit.Box(parent, name, middle, size, Color.black, rotation, collider: false, art: key);
            if (ArenaKit.HasModel(key)) return shape;
            Object.Destroy(shape);
            return null;
        }

        // ================= Mushrooms =================

        static Quaternion Yaw(float degrees) => Quaternion.Euler(0f, degrees, 0f);

        // A stem to bump into, a cap far overhead, its pool of light. Height scales the model: the stem's radius goes with
        // the width.
        static void Mushroom(Transform root, HauntShroomRig rig, Vector3 foot, float dia, float height, Color color, bool teal,
            float pool, bool always, int seed)
        {
            Quaternion yaw = Yaw(seed * 47f);
            string key = teal ? "HauntShroomGiantTeal" : "HauntShroomGiant";
            Scenery(root, "Giant", foot + Vector3.up * height * 0.5f, new Vector3(dia, height, dia), yaw, key);
            float glowHeight = height * 14.02f / 14f;
            var glow = Scenery(root, "GiantGlow", foot + Vector3.up * glowHeight * 0.5f, new Vector3(dia, glowHeight, dia), yaw, "HauntShroomGiantGlow");
            StemSolid(root, foot, dia * 0.24f);
            // Under the cap, shining down: its edge is the pool's.
            float lightY = height * 0.72f;
            rig.AddShroom(foot, pool, foot + Vector3.up * lightY, lightY, color, glow, always, seed, big: true);
        }

        static void StemSolid(Transform root, Vector3 foot, float radius)
        {
            var go = new GameObject("Stem");
            go.transform.SetParent(root, false);
            go.transform.position = foot;
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = radius;
            capsule.height = 24f;
            capsule.center = new Vector3(0f, 4f, 0f);
        }

        static void SmallMushroom(Transform root, HauntShroomRig rig, Vector3 foot, Color color, int seed)
        {
            // Stands with its base 1 cm in the ground.
            Quaternion yaw = Yaw(seed * 61f);
            float scale = 1.2f + (seed * 13 % 5) * 0.16f;
            float height = 3.4f * scale, glowHeight = 3.51f * scale, width = 2.8f * scale;
            var pivot = new GameObject("Small").transform;
            pivot.SetParent(root, false);
            pivot.SetPositionAndRotation(foot - Vector3.up * 0.01f, yaw);
            Scenery(pivot, "Body", pivot.position + Vector3.up * height * 0.5f, new Vector3(width, height, width), yaw, "HauntShroomSmall");
            var glow = Scenery(pivot, "Glow", pivot.position + Vector3.up * glowHeight * 0.5f, new Vector3(width, glowHeight, width), yaw, "HauntShroomSmallGlow");
            StemSolid(root, foot, 0.55f * scale);
            rig.AddShroom(foot, 5f, foot + Vector3.up * height * 0.62f, height * 0.62f, color, glow, false, seed, big: false, sway: pivot);
        }

        // A hollow fallen stem across the trail's line: drive through it or round it. Its sides and back are solid.
        static void Log(Transform root, Vector3 at, Vector3 along)
        {
            Quaternion turn = Quaternion.LookRotation(along);
            Vector3 right = turn * Vector3.right;
            Scenery(root, "Log", at + Vector3.up * 2.8f, new Vector3(8f, 5.6f, 18f), turn, "HauntShroomLog");
            foreach (int s in new[] { -1, 1 })
                Solid(root, "LogSide", at + right * (s * 3.4f) + Vector3.up * 2.8f, new Vector3(1.2f, 5.6f, 18f), turn);
            Solid(root, "LogBack", at + Vector3.up * 5f, new Vector3(8f, 1.2f, 18f), turn);
        }

        // ================= The two lookouts =================

        // A giant with a spiral ramp round it: up from the ground one whole turn to a landing level with the cap, walled so
        // nobody goes over. Everything is built round a pivot, turned as a whole; numbers as in HauntShroom.py.
        static void Plateau(Transform root, HauntShroomRig rig, Vector3 foot, float yawDegrees, Color color, int seed)
        {
            var pivot = new GameObject("Plateau").transform;
            pivot.SetParent(root, false);
            pivot.SetPositionAndRotation(foot, Yaw(yawDegrees));
            Quaternion yaw = pivot.rotation;
            bool teal = color == Teal || color == Cyan;
            Scenery(pivot, "Giant", foot + Vector3.up * 7f, new Vector3(10f, 14f, 10f), yaw, teal ? "HauntShroomGiantTeal" : "HauntShroomGiant");
            var glow = Scenery(pivot, "GiantGlow", foot + Vector3.up * 7.01f, new Vector3(10f, 14.02f, 10f), yaw, "HauntShroomGiantGlow");
            float boxSide = RampOuter * 2f;
            Vector3 boxSize = new(boxSide, RampBoxHeight, boxSide), boxAt = foot + Vector3.up * RampBoxHeight * 0.5f;
            Scenery(pivot, "Ramp", boxAt, boxSize, yaw, "HauntShroomRamp");
            var rampGlow = Scenery(pivot, "RampGlow", boxAt, boxSize, yaw, "HauntShroomRampGlow");

            rig.Own(Deck(pivot));
            for (float d = 8f; d < 360f; d += 7.5f)
            {
                float h = Rise(d + 3.75f);
                float low = d < ArchFrom ? 0f : Rise(d) - 0.5f;
                Rail(pivot, 13.6f, d, 7.5f, low, h + RailWall);
            }
            for (float d = 0f; d < LandingDegrees; d += 7.5f) Rail(pivot, 13.6f, d, 7.5f, RampRise - 0.6f, RampRise + RailWall);
            for (float d = 0f; d < 360f; d += 7.5f) Rail(pivot, 5.6f, d, 7.5f, 0f, Rise(d + 3.75f) + RailWall);
            for (float d = LandingDegrees; d < 360f; d += 7.5f) Rail(pivot, 5.4f, d, 7.5f, RampRise - 0.6f, RampRise + RailWall);
            // The landing's far end, from the cap to the outer wall.
            Vector2 endIn = Polar(4.6f, LandingDegrees + 2.6f), endOut = Polar(13.8f, LandingDegrees + 2.6f);
            Vector3 endMiddle = Local(pivot, (endIn.x + endOut.x) * 0.5f, RampRise + (RailWall - 0.6f) * 0.5f, (endIn.y + endOut.y) * 0.5f);
            Vector2 endRun = endOut - endIn;
            Solid(pivot, "RampEnd", endMiddle, new Vector3(0.8f, RailWall + 0.6f, endRun.magnitude),
                yaw * Quaternion.LookRotation(new Vector3(endRun.x, 0f, endRun.y)));
            // The arch's two root columns.
            foreach (float d in new[] { 302f, 356f })
            {
                Vector2 p = Polar(12.9f, d);
                float top = Rise(d) - 0.6f;
                Solid(pivot, "RampColumn", Local(pivot, p.x, top * 0.5f, p.y), new Vector3(0.85f, top, 0.85f), yaw);
            }

            float lightY = 21f;
            rig.AddShroom(foot, 16f, foot + Vector3.up * lightY, lightY, color, glow, false, seed + 40, big: true, orb: true);
            rig.AddRampGlow(rampGlow, color);
            rig.AddPlateau(foot, pivot.rotation);
        }

        /// <summary>The height of the ramp's deck at this bearing (0 at the ground, a level start and end).</summary>
        public static float Rise(float degrees, float top = RampRise)
        {
            float t = Mathf.Clamp01(degrees / 360f);
            return top * (t - 0.3f * Mathf.Sin(2f * Mathf.PI * t) / (2f * Mathf.PI));
        }

        /// <summary>On a ramp's plan: bearing from local +x towards local +z.</summary>
        public static Vector2 Polar(float radius, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(radius * Mathf.Cos(a), radius * Mathf.Sin(a));
        }

        static Vector3 Local(Transform pivot, float x, float y, float z) => pivot.TransformPoint(new Vector3(x, y, z));

        // One straight piece of a wall round the ramp, standing from low to high.
        static void Rail(Transform pivot, float radius, float degrees, float step, float low, float high)
        {
            float mid = degrees + step * 0.5f, length = 2f * radius * Mathf.Tan(step * 0.5f * Mathf.Deg2Rad) + 0.25f;
            Vector2 at = Polar(radius, mid), run = Polar(1f, mid + 90f);
            Solid(pivot, "RampWall", Local(pivot, at.x, (low + high) * 0.5f, at.y), new Vector3(0.8f, high - low, length),
                pivot.rotation * Quaternion.LookRotation(new Vector3(run.x, 0f, run.y)));
        }

        // What a car drives on: one smooth mesh from the ground round to the landing and over the cap.
        static Mesh Deck(Transform pivot)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            void Band(float r0, float r1, float d0, float d1, System.Func<float, float> height)
            {
                int start = vertices.Count;
                const float step = 5f;
                int count = Mathf.CeilToInt((d1 - d0) / step);
                float mid = (r0 + r1) * 0.5f;
                for (int i = 0; i <= count; i++)
                {
                    float d = Mathf.Lerp(d0, d1, i / (float)count), y = height(d);
                    foreach (float r in new[] { r0, mid, r1 })
                    {
                        Vector2 p = Polar(r, d);
                        vertices.Add(new Vector3(p.x, y, p.y));
                    }
                }
                for (int i = 0; i < count; i++)
                    for (int j = 0; j < 2; j++)
                    {
                        int a = start + i * 3 + j, b = a + 1, d = a + 3, c = d + 1;
                        triangles.AddRange(new[] { a, c, b, a, d, c }); // facing up
                    }
            }

            Band(RampInner - 0.3f, RampOuter + 0.4f, 0f, 360f, d => Rise(d));
            Band(LandingInner, RampOuter + 0.4f, 0f, LandingDegrees, _ => RampRise);
            // The cap: a fan.
            int middle = vertices.Count;
            vertices.Add(new Vector3(0f, RampRise, 0f));
            const int sides = 32;
            for (int i = 0; i < sides; i++)
            {
                Vector2 p = Polar(5f, i * 360f / sides);
                vertices.Add(new Vector3(p.x, RampRise, p.y));
            }
            for (int i = 0; i < sides; i++)
                triangles.AddRange(new[] { middle, middle + 1 + (i + 1) % sides, middle + 1 + i });

            var mesh = new Mesh { name = "ShroomRampDeck" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            var go = new GameObject("RampDeck");
            go.transform.SetParent(pivot, false);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return mesh;
        }

        // ================= Spore clouds =================

        // A puffball breathing out a dense pocket of fog: see-through lumps, drifting motes. A car drives in and is gone:
        // the fog thickens for whoever's inside, and no mushroom's light finds it there.
        static void Cloud(Transform root, HauntShroomRig rig, Vector3 center, Vector3 middle, float radius, int seed)
        {
            var random = new System.Random(4100 + seed);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

            // The puffball: to the far side of a glade, off the trail on a trail's cloud.
            Vector3 local = middle - center;
            var (road, along) = HauntShroomLayout.NearestOnRoad(local.x, local.z);
            Vector3 away = new Vector3(local.x, 0f, local.z).normalized;
            Vector3 foot = middle + away * 5.2f;
            if (HauntShroomLayout.Distance(foot.x - center.x, foot.z - center.z) > -1f)
                foot = center + new Vector3(road.x, 0f, road.y) + new Vector3(-along.y, 0f, along.x) * 6.3f;
            Scenery(root, "SporeBall", foot + Vector3.up * 1.24f, new Vector3(5f, 2.5f, 5f), Yaw(seed * 53f), "HauntShroomSpore");
            StemSolid(root, foot, 1.5f);

            rig.AddCloud(middle, radius);
            var puffs = new List<Transform>();
            int count = 7;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count + R(-0.3f, 0.3f), d = i == 0 ? 0f : radius * R(0.35f, 0.72f);
                Vector3 at = middle + new Vector3(Mathf.Cos(a) * d, R(1.6f, 3.6f), Mathf.Sin(a) * d);
                float size = radius * R(0.75f, 1.05f);
                var puff = Scenery(root, "SporePuff", at, new Vector3(size, size * 0.62f, size), Yaw(R(0f, 360f)), "HauntShroomSporePuff");
                if (puff) puffs.Add(puff.transform);
            }
            rig.AddPuffs(puffs, new Color(0.5f, 0.86f, 0.74f, 0.13f));
            rig.AddMotes(middle + Vector3.up * 2.5f, radius * 0.9f, Teal);
        }

        // Beyond the walls, seen through the fog from the lookouts.
        static void FarGiants(Transform root, Vector3 center)
        {
            var random = new System.Random(7341);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int i = 0; i < 22; i++)
            {
                float a = i * Mathf.PI * 2f / 22f + R(-0.1f, 0.1f), d = R(150f, 215f), scale = R(1.6f, 2.6f);
                Vector3 foot = center + new Vector3(Mathf.Cos(a) * d, -2.5f, Mathf.Sin(a) * d);
                Scenery(root, "FarGiant", foot + Vector3.up * 7f * scale, new Vector3(10f, 14f, 10f) * scale, Yaw(R(0f, 360f)),
                    i % 2 == 0 ? "HauntShroomGiant" : "HauntShroomGiantTeal");
            }
        }
    }
}
