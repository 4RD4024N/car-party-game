using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// TRON's "Retrowave Gün Batımı": an abstract 80s vector world at sunset. A hexagon of triangle-grid floor on an endless
    /// scrolling neon plain, a huge striped sun behind a valley of purple wireframe mountains, palm silhouettes beyond the
    /// wall, six neon pillars on an inner ring. The deadly edge closes in as a hexagon, flat side toward the sun.
    /// <para>
    /// Built on every machine alike and owns all it makes (materials and meshes go with the root). The rules stay
    /// <see cref="TronMode"/>'s: it asks this class where the edge is (<see cref="Outside"/>), whether a nose has hit a
    /// pillar (<see cref="HitsPillar"/>) and how far a bot's ray runs free (<see cref="RayToEdge"/>, <see cref="RayToPillar"/>).
    /// Positions in those calls are relative to the arena's middle, as (x, z). "Edge" is the hexagon's apothem: the distance
    /// from the middle to the middle of a side, the same meaning as the square's half.
    /// </para>
    /// </summary>
    public sealed class TronRetroArena : MonoBehaviour
    {
        public const string DisplayName = "Retrowave Gün Batımı";

        /// <summary>The ring the pillars stand on (m). At the hexagon's corners, so they stay in play until the edge is ~31 m.</summary>
        const float PillarRing = 36f;
        const float PillarRadius = 2.5f;
        const float PillarHeight = 14f;
        /// <summary>Bots keep a car's half width and a little more off a pillar.</summary>
        const float PillarClearance = 1.7f;
        /// <summary>A nose this far outside the pillar's surface counts as touching (the collider stops it just after).</summary>
        const float PillarTouch = 0.6f;
        /// <summary>Spawn heading turned this far off the middle: the best of the turns tried (0-45 by 5) for clearing the pillars.</summary>
        const float SpawnTurn = 45f;

        const float DeckY = -0.6f;
        const float DeckRadius = 1080f;
        const float DeckCell = 30f;
        const float DeckScroll = 0f;       // m/s: the plain's grid stays still; a moving one tires the eyes
        const float SkyRadius = 1150f;
        const float FloorCell = 20f;
        const float SunDistance = 640f;
        const float SunHeight = 125f;
        const float SunSink = 0.1f;        // m/s: it really is setting

        // Hexagon sides' bearings (degrees clockwise from +Z, seen from above) and their outward normals (x, z). Three axes:
        // the opposite sides are the same line through the middle with the sign flipped.
        static readonly Vector2[] Axes = { Normal(0f), Normal(60f), Normal(120f) };
        static readonly Vector2[] Pillars = MakePillars();

        static readonly Color FloorColor = new(0.05f, 0.028f, 0.115f);
        static readonly Color GridColor = new(0.32f, 0.34f, 1f);
        static readonly Color DeckGridColor = new(1f, 0.14f, 0.82f);
        static readonly Color EndZoneColor = new(1f, 0.2f, 0.75f);
        static readonly Color EdgeColor = new(1f, 0.25f, 0.85f);
        static readonly Color EdgeWarn = new(1f, 0.25f, 0.15f);

        /// <summary>Warm and hot: magenta-shifted, saturated, the sun and the neon burning.</summary>
        public static ScreenGrade Grade => new()
        {
            Temperature = 6f, Tint = 7f, Saturation = 6f, Contrast = 6f, Exposure = -0.05f, Vignette = 0.2f,
            Filter = new Color(1.05f, 0.94f, 1.06f),
        };

        Vector3 center;
        float wallHeight;
        float shownEdge = -1f;
        Material edgeGlow, haloGlow, pulseGlow, pillarMaterial, sunMaterial;
        readonly Transform[] edgeWalls = new Transform[6];
        readonly List<(Transform pivot, float phase, float amount)> palms = new();
        readonly List<Object> owned = new();
        Transform sun, deckLines, pulse;
        Vector3 sunStart;
        float maxEdge, builtAt;

        static Vector2 Normal(float bearing)
        {
            float r = bearing * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(r), Mathf.Cos(r));
        }

        static Vector2[] MakePillars()
        {
            var at = new Vector2[6];
            for (int i = 0; i < 6; i++) at[i] = Normal(30f + i * 60f) * PillarRing;
            return at;
        }

        // ================= The rules' geometry (every machine; pure) =================

        /// <summary>How far past the middle p is, measured the hexagon's way: it is on a hexagon of this apothem.</summary>
        public static float HexDistance(Vector2 p)
        {
            float most = 0f;
            foreach (var axis in Axes) most = Mathf.Max(most, Mathf.Abs(Vector2.Dot(p, axis)));
            return most;
        }

        /// <summary>Past a hexagonal edge at this apothem.</summary>
        public static bool Outside(Vector2 p, float edge) => HexDistance(p) > edge;

        /// <summary>Metres inward from the edge at this apothem to p (negative: outside it).</summary>
        public static float Room(Vector2 p, float edge) => edge - HexDistance(p);

        /// <summary>How far along a ray (d normalised) from p until a hexagon of this apothem, from inside it. Zero if outside.</summary>
        public static float RayToEdge(Vector2 p, Vector2 d, float edge)
        {
            float best = float.PositiveInfinity;
            foreach (var axis in Axes)
            {
                float along = Vector2.Dot(d, axis), at = Vector2.Dot(p, axis);
                if (along > 1e-4f) best = Mathf.Min(best, (edge - at) / along);
                else if (along < -1e-4f) best = Mathf.Min(best, (-edge - at) / along);
            }
            return Mathf.Max(0f, best);
        }

        /// <summary>This point has touched a pillar.</summary>
        public static bool HitsPillar(Vector2 p)
        {
            float reach = PillarRadius + PillarTouch;
            foreach (var pillar in Pillars)
                if ((p - pillar).sqrMagnitude < reach * reach) return true;
            return false;
        }

        /// <summary>How far along a ray (d normalised) from p until a pillar with a car's clearance round it: infinity for none.</summary>
        public static float RayToPillar(Vector2 p, Vector2 d)
        {
            float reach = PillarRadius + PillarClearance, best = float.PositiveInfinity;
            foreach (var pillar in Pillars)
            {
                Vector2 to = pillar - p;
                float c = to.sqrMagnitude - reach * reach;
                float along = Vector2.Dot(to, d);
                if (along <= 0f) continue; // behind: a bot already too close can still drive away from it
                if (c <= 0f) return 0f; // already too close, and heading further in
                float disc = along * along - c;
                if (disc < 0f) continue;
                best = Mathf.Min(best, along - Mathf.Sqrt(disc));
            }
            return best;
        }

        /// <summary>
        /// A start on the same ring as the square's (ring = half x 0.62), turned so that the straight run from the start
        /// keeps its line 3.5 m or more from every pillar's middle for its first 45 m, for 2 to 8 players (worked out, not played).
        /// </summary>
        public static Pose SpawnPose(Vector3 center, float half, int rank, int count)
        {
            float angle = rank / (float)Mathf.Max(1, count) * Mathf.PI * 2f;
            Vector3 outward = new(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Vector3 position = center + outward * (count <= 1 ? 0f : half * 0.62f) + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(Quaternion.Euler(0f, SpawnTurn, 0f) * -outward));
        }

        // ================= Building (every machine) =================

        /// <summary>Builds the arena under the mode's root; the component stays on it and is its ambient life.</summary>
        public static TronRetroArena Build(Transform root, Vector3 center, float half, float minHalf, float wallHeight)
        {
            var arena = root.gameObject.AddComponent<TronRetroArena>();
            arena.Construct(root, center, half, minHalf, wallHeight);
            return arena;
        }

        void Construct(Transform root, Vector3 middle, float half, float minHalf, float height)
        {
            center = middle;
            wallHeight = height;
            maxEdge = half;
            builtAt = Time.time;
            Air(root);
            Sky(root);
            Stars(root);
            Ground(root, half, minHalf);
            Walls(root, half);
            PillarsUp(root);
            Backdrop(root);
            PalmsUp(root);
            Pulse(root);
        }

        void Air(Transform root)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            var air = at.AddComponent<DriftAtmosphere>().Sky(Fx.SkyStyle.Night).OwnSun();
            // The sun low over the mountains on the +Z side, shining toward -Z.
            air.Configure(new Vector3(14f, 180f, 0f), new Color(1f, 0.56f, 0.46f), 0.95f,
                new Color(0.42f, 0.16f, 0.42f), 0.0007f, new Color(0.075f, 0.03f, 0.17f),
                new Color(0.42f, 0.22f, 0.62f), new Color(0.75f, 0.35f, 0.55f), new Color(0.18f, 0.1f, 0.3f), 1f);
            air.Within(500f).ClearToSky();
        }

        // The sky's gradient: a tall ring round the world, hot at the horizon, fading into the camera's clear colour at its
        // top (fog touches the ring and not the clear, so a hard top would show a seam). Drawn before the other see-through
        // things whatever its distance: its middle is the arena's, so the usual back-to-front order would put it last.
        void Sky(Transform root)
        {
            float[] heights = { -2f, 70f, 170f, 330f, 560f };
            Color[] colors =
            {
                new(1f, 0.42f, 0.42f, 1f), new(0.95f, 0.26f, 0.55f, 1f), new(0.55f, 0.13f, 0.6f, 1f),
                new(0.2f, 0.06f, 0.36f, 0.85f), new(0.075f, 0.03f, 0.17f, 0f),
            };
            const int sides = 48;
            var vertices = new List<Vector3>();
            var tint = new List<Color>();
            var triangles = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                Vector2 n = Normal(i * 360f / sides);
                for (int h = 0; h < heights.Length; h++)
                {
                    vertices.Add(center + new Vector3(n.x * SkyRadius, heights[h], n.y * SkyRadius));
                    tint.Add(colors[h]);
                }
            }
            int rows = heights.Length;
            for (int i = 0; i < sides; i++)
                for (int h = 0; h < rows - 1; h++)
                {
                    int a = i * rows + h, b = a + rows;
                    // Clockwise from inside, looking outward (toward growing bearing): faces the world's middle.
                    triangles.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
                }
            var material = Own(ArenaKit.Fade(Color.white));
            material.renderQueue = 2900;
            MeshObject(root, "RetroSky", vertices, triangles, tint, material);
        }

        // Small far points in the dark part of the sky.
        void Stars(Transform root)
        {
            var random = new System.Random(1984);
            var vertices = new List<Vector3>();
            var tint = new List<Color>();
            var triangles = new List<int>();
            for (int n = 0; n < 140; n++)
            {
                float bearing = (float)random.NextDouble() * 360f;
                float climb = Mathf.Lerp(16f, 62f, (float)random.NextDouble()) * Mathf.Deg2Rad;
                Vector2 flat = Normal(bearing);
                Vector3 direction = new Vector3(flat.x * Mathf.Cos(climb), Mathf.Sin(climb), flat.y * Mathf.Cos(climb));
                Vector3 at = center + direction * 1250f;
                float size = Mathf.Lerp(1.4f, 3.2f, (float)random.NextDouble());
                Vector3 right = Vector3.Cross(Vector3.up, direction).normalized * size;
                Vector3 up = Vector3.Cross(direction, right).normalized * size;
                int v = vertices.Count;
                vertices.Add(at - right - up);
                vertices.Add(at - right + up);
                vertices.Add(at + right + up);
                vertices.Add(at + right - up);
                for (int c = 0; c < 4; c++) tint.Add(new Color(1f, 0.92f, 1f, 0.9f));
                // Both windings: which way round a star is seen is not worth working out.
                triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3, v, v + 2, v + 1, v, v + 3, v + 2 });
            }
            var material = Own(ArenaKit.Glow(Color.white, 2.2f));
            material.renderQueue = 2910;
            MeshObject(root, "RetroStars", vertices, triangles, tint, material);
        }

        void Ground(Transform root, float half, float minHalf)
        {
            // What the cars drive on. The box is wider than the hexagon; the wall and shell stop anything before its corners.
            var body = ArenaKit.Box(root, "Floor", center - Vector3.up * 0.5f, new Vector3((half + 6f) * 2.45f, 1f, (half + 6f) * 2.1f), FloorColor);
            body.GetComponent<Renderer>().enabled = false;

            // Under the wall's outer face, so no gap shows between the floor and the plain.
            float floorRadius = (half + 4f) / Mathf.Cos(30f * Mathf.Deg2Rad);
            var floor = Own(SolidNeon(FloorColor, Color.black, 0.62f));
            Fan(root, "RetroFloor", 0f, floorRadius, 6, 30f, floor, true);

            var plain = Own(SolidNeon(new Color(0.035f, 0.016f, 0.08f), Color.black, 0.45f));
            Fan(root, "RetroPlain", DeckY, DeckRadius, 64, 0f, plain, false);

            // The arena's floor: lines along the hexagon's three directions make triangles, each direction at its own height.
            var grid = new FlatMarks();
            for (int k = 0; k < 3; k++)
            {
                float bearing = k * 60f;
                Vector2 n = Normal(bearing), tangent = Normal(bearing + 90f);
                for (float o = -half; o <= half + 0.01f; o += FloorCell)
                {
                    if (!SpanAlong(n * o, tangent, half, out float t0, out float t1)) continue;
                    Vector2 mid = n * o + tangent * ((t0 + t1) * 0.5f);
                    grid.Add(GridColor, center + new Vector3(mid.x, 0.02f + k * 0.004f, mid.y), 0.16f, t1 - t0, bearing + 90f);
                }
            }
            Glowing(root, "RetroFloorGrid", grid, GridColor * 0.45f);

            // Where the edge stops: a hexagon line round the last stand.
            var endZone = new FlatMarks();
            float side = 2f * minHalf * Mathf.Tan(30f * Mathf.Deg2Rad);
            for (int k = 0; k < 6; k++)
            {
                Vector2 n = Normal(k * 60f) * minHalf;
                endZone.Add(EndZoneColor, center + new Vector3(n.x, 0.04f, n.y), side, 0.4f, k * 60f);
            }
            Glowing(root, "RetroEndZone", endZone, EndZoneColor * 1.3f);

            // The plain's grid, far past the wall. It scrolls by up to a cell; its far ends are lost in the fog well before that shows.
            var plainGrid = new FlatMarks();
            for (float t = -DeckRadius; t <= DeckRadius + 0.01f; t += DeckCell)
            {
                float reach = Mathf.Sqrt(Mathf.Max(0f, DeckRadius * DeckRadius - t * t));
                if (reach < 1f) continue;
                plainGrid.Add(DeckGridColor, center + new Vector3(t, DeckY + 0.15f, 0f), 0.6f, reach * 2f);
                plainGrid.Add(DeckGridColor, center + new Vector3(0f, DeckY + 0.17f, t), reach * 2f, 0.6f);
            }
            deckLines = new GameObject("RetroPlainLines").transform;
            deckLines.SetParent(root, false);
            Glowing(deckLines, "RetroPlainGrid", plainGrid, DeckGridColor * 0.5f);
        }

        // The stretch of the line (from + tangent * t) inside the hexagon.
        static bool SpanAlong(Vector2 from, Vector2 tangent, float edge, out float t0, out float t1)
        {
            t0 = float.NegativeInfinity;
            t1 = float.PositiveInfinity;
            foreach (var axis in Axes)
            {
                float along = Vector2.Dot(tangent, axis), at = Vector2.Dot(from, axis);
                if (Mathf.Abs(along) < 1e-4f) continue; // runs along this pair of sides
                float a = (-edge - at) / along, b = (edge - at) / along;
                if (a > b) (a, b) = (b, a);
                t0 = Mathf.Max(t0, a);
                t1 = Mathf.Min(t1, b);
            }
            return t1 - t0 > 0.5f;
        }

        void Walls(Transform root, float half)
        {
            edgeGlow = Own(ArenaKit.Fade(new Color(EdgeColor.r, EdgeColor.g, EdgeColor.b, 0.75f)));
            pillarMaterial = Own(ModelGlow(1.2f));
            const float wallLength = 107.4f; // the model's own length: the side of a hexagon at the wall's outer face, half = 90
            float scale = half / 90f;
            float wallAt = half + 2.5f;
            float shellAt = half + 4f;
            float shellSide = 2f * shellAt * Mathf.Tan(30f * Mathf.Deg2Rad) + 4f;
            for (int k = 0; k < 6; k++)
            {
                float bearing = k * 60f;
                Vector2 n = Normal(bearing);
                Vector3 outward = new(n.x, 0f, n.y);
                // The deadly light: moved in ShowEdge.
                var light = ArenaKit.Box(root, "EdgeLight", center + outward * half + Vector3.up * wallHeight * 0.5f,
                    new Vector3(2f * half * Mathf.Tan(30f * Mathf.Deg2Rad), wallHeight, 0.25f), EdgeColor, Quaternion.Euler(0f, bearing, 0f), collider: false);
                light.GetComponent<Renderer>().sharedMaterial = edgeGlow;
                edgeWalls[k] = light.transform;
                // The solid wall: 3 m (the model's no-floor face sits a centimetre in), and its length along local Z.
                var wall = ArenaKit.Box(root, "EdgeWall", center + outward * wallAt + Vector3.up * 1.49f,
                    new Vector3(1.16f, 3f, wallLength * scale), FloorColor, Quaternion.Euler(0f, bearing + 90f, 0f), art: "TronRetroWall");
                UseMaterial(wall, pillarMaterial);
                // The shell: 12 m, no look.
                var shell = ArenaKit.Box(root, "Shell", center + outward * shellAt + Vector3.up * 6f, new Vector3(shellSide, 12f, 1f), FloorColor, Quaternion.Euler(0f, bearing, 0f));
                shell.GetComponent<Renderer>().enabled = false;
            }
        }

        void PillarsUp(Transform root)
        {
            haloGlow = Own(ArenaKit.Glow(new Color(1f, 0.2f, 0.8f, 0.3f), 1.2f));
            for (int i = 0; i < Pillars.Length; i++)
            {
                Vector3 at = center + new Vector3(Pillars[i].x, 0f, Pillars[i].y);
                var pillar = ArenaKit.Cylinder(root, "Pillar", at + Vector3.up * (PillarHeight * 0.5f - 0.01f), PillarRadius * 2f, PillarHeight, FloorColor, collider: true, art: "TronRetroPillar");
                pillar.transform.rotation = Quaternion.Euler(0f, 30f + i * 60f, 0f);
                // The primitive's capsule would round off at the floor; run it well below so a car meets its full width.
                if (pillar.TryGetComponent<CapsuleCollider>(out var capsule))
                {
                    capsule.height = 3f;
                    capsule.center = new Vector3(0f, -0.5f, 0f);
                }
                UseMaterial(pillar, pillarMaterial);
                // A warning glow on the floor round it.
                var halo = ArenaKit.Cylinder(root, "PillarHalo", at + Vector3.up * 0.05f, 9f, 0.02f, EdgeColor);
                var renderer = halo.GetComponent<Renderer>();
                renderer.sharedMaterial = haloGlow;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // The sun behind the middle of the mountains on the +Z side, then the range all the way round the plain. Both
        // models are closed from both sides and centred, so only their size and their place matter here.
        void Backdrop(Transform root)
        {
            sunMaterial = Own(ModelGlow(1.6f));
            sunStart = center + new Vector3(0f, SunHeight, SunDistance);
            var body = ArenaKit.Box(root, "Sun", sunStart, new Vector3(300f, 297f, 3f), EdgeColor, collider: false, art: "TronRetroSun");
            if (ArenaKit.HasModel("TronRetroSun"))
            {
                UseMaterial(body, sunMaterial);
                sun = body.transform;
                body.GetComponentInChildren<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            else body.SetActive(false);

            var rock = Own(ModelGlow(0.95f));
            (float bearing, float distance, float height, float width)[] ranges =
            {
                (0f, 470f, 96f, 600f), (52f, 500f, 78f, 640f), (-52f, 500f, 86f, 620f),
                (104f, 520f, 104f, 680f), (-104f, 520f, 92f, 700f), (180f, 530f, 110f, 760f),
            };
            foreach (var (bearing, distance, height, width) in ranges)
            {
                Vector2 n = Normal(bearing);
                // Sunk half a metre into the plain, whose top the open underside would otherwise only just meet.
                Vector3 at = center + new Vector3(n.x * distance, DeckY - 0.5f + height * 0.5f, n.y * distance);
                var range = ArenaKit.Box(root, "Mountains", at, new Vector3(width, height, 110f), EdgeColor, Quaternion.Euler(0f, bearing, 0f), collider: false, art: "TronRetroMountains");
                if (!ArenaKit.HasModel("TronRetroMountains"))
                {
                    range.SetActive(false);
                    continue;
                }
                UseMaterial(range, rock);
                foreach (var r in range.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // Palm silhouettes outside the wall (the hexagon's corners reach 104 m): one to every 15 degrees, some against the sun.
        void PalmsUp(Transform root)
        {
            if (!ArenaKit.HasModel("TronRetroPalm")) return;
            var random = new System.Random(80085);
            for (int i = 0; i < 28; i++)
            {
                float bearing = i < 24 ? i * 15f + (float)random.NextDouble() * 8f : 345f + (i - 24) * 10f; // the last four: toward the sun
                float distance = Mathf.Lerp(124f, 190f, (float)random.NextDouble());
                float size = Mathf.Lerp(0.85f, 1.3f, (float)random.NextDouble());
                Vector2 n = Normal(bearing);
                var pivot = new GameObject("PalmPivot").transform;
                pivot.SetParent(root, false);
                pivot.position = center + new Vector3(n.x * distance, DeckY - 0.02f, n.y * distance);
                Vector3 dims = new Vector3(8.54f, 12.58f, 8f) * size;
                var palm = ArenaKit.Box(pivot, "Palm", pivot.position + Vector3.up * dims.y * 0.5f, dims, FloorColor,
                    Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), collider: false, art: "TronRetroPalm");
                foreach (var r in palm.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                palms.Add((pivot, (float)random.NextDouble() * 6.28f, Mathf.Lerp(1.4f, 2.8f, (float)random.NextDouble())));
            }
        }

        // A thin hexagon line that runs out from the middle to the edge, over and over: the floor's slow heartbeat.
        void Pulse(Transform root)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float corner = 1f / Mathf.Cos(30f * Mathf.Deg2Rad);
            for (int k = 0; k < 6; k++)
            {
                Vector2 a = Normal(30f + k * 60f), b = Normal(90f + k * 60f);
                int v = vertices.Count;
                vertices.Add(new Vector3(a.x * corner * 0.985f, 0f, a.y * corner * 0.985f));
                vertices.Add(new Vector3(a.x * corner, 0f, a.y * corner));
                vertices.Add(new Vector3(b.x * corner, 0f, b.y * corner));
                vertices.Add(new Vector3(b.x * corner * 0.985f, 0f, b.y * corner * 0.985f));
                triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            }
            pulseGlow = Own(ArenaKit.Glow(new Color(1f, 0.3f, 0.9f, 0f), 1.5f));
            var go = MeshObject(root, "RetroPulse", vertices, triangles, null, pulseGlow);
            pulse = go.transform;
            pulse.position = center + Vector3.up * 0.045f;
            pulse.localScale = Vector3.one * 12f;
        }

        // ================= Life (every machine; only looks) =================

        void Update()
        {
            float t = Time.time - builtAt;
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f);
            if (pillarMaterial) pillarMaterial.SetColor("_EmissionColor", Color.white * Mathf.Lerp(1f, 1.15f, beat));
            if (haloGlow) ArenaKit.SetGlow(haloGlow, new Color(1f, 0.2f, 0.8f, Mathf.Lerp(0.18f, 0.24f, beat)), 1.2f);
            if (sunMaterial) sunMaterial.SetColor("_EmissionColor", Color.white * (1.55f + 0.1f * Mathf.Sin(Time.time * 0.7f)));
            if (sun) sun.position = sunStart + Vector3.down * Mathf.Min(t * SunSink, 40f);
            if (deckLines) deckLines.position = Vector3.back * Mathf.Repeat(t * DeckScroll, DeckCell);
            foreach (var (pivot, phase, amount) in palms)
                if (pivot) pivot.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 0.9f + phase) * amount, 0f, Mathf.Sin(Time.time * 0.6f + phase * 1.7f) * amount * 0.7f);
            if (pulse && pulseGlow)
            {
                float edge = shownEdge > 0f ? shownEdge : maxEdge;
                float run = Mathf.Repeat(t / 5f, 1f);
                pulse.localScale = new Vector3(1f, 1f, 1f) * Mathf.Lerp(10f, edge, run);
                ArenaKit.SetGlow(pulseGlow, new Color(1f, 0.3f, 0.9f, 0.16f * (1f - run) * Mathf.Clamp01(run * 8f)), 1.5f);
            }
        }

        /// <summary>The glowing deadly edge where it is now, at this apothem; while it closes in it pulses to a warning red.</summary>
        public void ShowEdge(float edge, bool closing)
        {
            if (!Mathf.Approximately(edge, shownEdge))
            {
                shownEdge = edge;
                float side = 2f * edge * Mathf.Tan(30f * Mathf.Deg2Rad);
                for (int k = 0; k < 6; k++)
                {
                    if (!edgeWalls[k]) continue;
                    Vector2 n = Normal(k * 60f);
                    edgeWalls[k].position = center + new Vector3(n.x * edge, wallHeight * 0.5f, n.y * edge);
                    edgeWalls[k].localScale = new Vector3(side, wallHeight, 0.25f);
                }
            }
            if (!edgeGlow) return;
            float warn = closing ? 0.5f + 0.5f * Mathf.Sin(Time.time * 3f) : 0f;
            var color = Color.Lerp(EdgeColor, EdgeWarn, warn);
            ArenaKit.SetGlow(edgeGlow, new Color(color.r, color.g, color.b, 0.75f), 1.2f);
        }

        // ================= Parts =================

        T Own<T>(T thing) where T : Object
        {
            owned.Add(thing);
            return thing;
        }

        void OnDestroy()
        {
            foreach (var thing in owned)
                if (thing) Destroy(thing);
            owned.Clear();
        }

        // The city palette's colours, shining as themselves: the dark cells stay dark, the neon cells glow past full for the
        // bloom. Plain Lit, as the map scenes' glow materials: the palette's own triplanar shader has no emission.
        static Material ModelGlow(float strength)
        {
            var material = NewLit();
            var source = PartyArt.Instance ? PartyArt.Instance.Palette : null;
            var texture = source ? source.GetTexture("_BaseMap") : null;
            if (texture)
            {
                material.SetTexture("_BaseMap", texture);
                material.SetTexture("_EmissionMap", texture);
            }
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_EmissionColor", Color.white * strength);
            material.SetFloat("_Smoothness", 0.3f);
            return material;
        }

        // One colour, its own glow.
        static Material SolidNeon(Color color, Color glow, float smoothness)
        {
            var material = NewLit();
            material.SetColor("_BaseColor", color);
            material.SetColor("_EmissionColor", glow);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        static Material NewLit()
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = "TronRetro" };
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return material;
        }

        static void UseMaterial(GameObject shape, Material material)
        {
            var own = shape.GetComponent<Renderer>();
            foreach (var r in shape.GetComponentsInChildren<Renderer>())
                if (r != own)
                {
                    var materials = r.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++) materials[i] = material;
                    r.sharedMaterials = materials;
                }
        }

        void Glowing(Transform parent, string name, FlatMarks marks, Color glow)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            marks.Build(holder);
            var material = Own(SolidNeon(glow * 0.25f, glow, 0.2f));
            foreach (var r in holder.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = material;
                owned.Add(r.GetComponent<MeshFilter>().sharedMesh);
            }
        }

        // A flat regular polygon facing up, at this height over the middle.
        void Fan(Transform root, string name, float y, float radius, int sides, float startBearing, Material material, bool receiveShadows)
        {
            var vertices = new List<Vector3> { center + Vector3.up * y };
            var triangles = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                Vector2 n = Normal(startBearing + i * 360f / sides);
                vertices.Add(center + new Vector3(n.x * radius, y, n.y * radius));
                // A growing bearing runs clockwise seen from above: the winding that faces up.
                triangles.AddRange(new[] { 0, i + 1, (i + 1) % sides + 1 });
            }
            var go = MeshObject(root, name, vertices, triangles, null, material);
            go.GetComponent<Renderer>().receiveShadows = receiveShadows;
        }

        GameObject MeshObject(Transform parent, string name, List<Vector3> vertices, List<int> triangles, List<Color> colors, Material material)
        {
            var mesh = Own(new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 });
            mesh.SetVertices(vertices);
            if (colors != null) mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
