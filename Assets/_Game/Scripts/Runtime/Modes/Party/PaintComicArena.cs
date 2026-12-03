using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The paint war's "Çizgi Roman" floor: four panels with gutter walls (two gaps each) and gutter cells that take no paint; it all follows from the floor size, so nothing is sent.</summary>
    public sealed class PaintComicArena
    {
        public const string DisplayName = "Çizgi Roman";

        const float GapWidth = 9f;
        const float WallHalf = 1.5f, PostHalf = 1.8f, HubHalf = 3.3f;
        const float WallHeight = 3.2f, PostHeight = 3.8f, RimArtHeight = 1.4f, RimColliderHeight = 3f;
        const float ModuleLength = 10f;
        // gap middles along each wall as parts of the half floor; alternate walls push them out so the page turns like a pinwheel
        static readonly float[][] GapsAt = { new[] { 0.30f, 0.68f }, new[] { 0.38f, 0.76f } };
        static readonly Vector3[] ArmDirections = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        static readonly Color Ink = new(0.07f, 0.07f, 0.08f);
        static readonly Color WallPaper = new(0.95f, 0.95f, 0.93f);
        static readonly Color PostYellow = new(0.98f, 0.85f, 0.25f);
        static readonly Color32 GutterPaper = new(247, 244, 233, 255);
        static readonly Color32[] PanelTint =
        {
            new(250, 240, 196, 255),
            new(205, 233, 244, 255),
            new(248, 214, 222, 255),
            new(214, 238, 208, 255),
        };
        static readonly Color32 OverlayInk = new(18, 18, 24, 255);

        readonly Vector3 center;
        readonly int side;
        readonly float cellSize, half, gutterHalf;
        readonly bool[] gutter;
        readonly List<Gap> gaps = new();
        readonly List<Block> blocks = new();

        struct Gap
        {
            public Vector2 Middle, Normal;
        }

        struct Block
        {
            public Vector2 Min, Max;
        }

        public int PlayableCells { get; }

        public PaintComicArena(Vector3 center, int side, float cellSize)
        {
            this.center = center;
            this.side = side;
            this.cellSize = cellSize;
            half = side * cellSize * 0.5f;
            gutterHalf = cellSize;
            gutter = new bool[side * side];
            int playable = 0;
            for (int z = 0; z < side; z++)
            for (int x = 0; x < side; x++)
            {
                bool g = x == side / 2 - 1 || x == side / 2 || z == side / 2 - 1 || z == side / 2;
                gutter[z * side + x] = g;
                if (!g) playable++;
            }
            PlayableCells = playable;
            LayOutWalls();
        }

        /// <summary>A gutter cell: no paint, no score, no bombs.</summary>
        public bool IsGutter(int index) => index >= 0 && index < gutter.Length && gutter[index];

        /// <summary>A bomb can come down here: in a panel, two cells clear of the walls (a car can get round it).</summary>
        public bool IsBombSpot(int index)
        {
            int x = index % side, z = index / side;
            return Mathf.Abs(x + 0.5f - side * 0.5f) >= 2.5f && Mathf.Abs(z + 0.5f - side * 0.5f) >= 2.5f;
        }

        public Color32 BareColor(int x, int z)
        {
            if (gutter[z * side + x]) return GutterPaper;
            return PanelTint[(x >= side / 2 ? 1 : 0) + (z >= side / 2 ? 2 : 0)];
        }

        /// <summary>Panels in turn (opposite first), at most two a panel, facing the hub.</summary>
        public Pose SpawnPose(int rank, int count)
        {
            int panel = rank % 4, tier = rank / 4;
            float sx = panel is 0 or 2 ? 1f : -1f, sz = panel is 0 or 3 ? 1f : -1f;
            Vector3 local = new Vector3(sx, 0f, sz) * (half * 0.55f);
            if (tier % 2 == 1) local += new Vector3(sx, 0f, -sz) * 7f;
            Vector3 position = center + local + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(center - position));
        }

        public bool SamePanel(Vector3 a, Vector3 b) => PanelOf(Local(a)) == PanelOf(Local(b));

        public float CrossPenalty(Vector3 from, Vector3 to)
        {
            Vector2Int a = PanelOf(Local(from)), b = PanelOf(Local(to));
            return a == b ? 0f : a.x != b.x && a.y != b.y ? 10f : 6f;
        }

        public Vector3 PanelMiddle(Vector3 position)
        {
            Vector2Int p = PanelOf(Local(position));
            return center + new Vector3(p.x, 0f, p.y) * (half * 0.5f);
        }

        /// <summary>Next point to drive at towards <paramref name="target"/>: the target if clear, else the best gap's mouth, then through it.</summary>
        public Vector3 Route(Vector3 position, Vector3 target)
        {
            Vector2 from = Local(position), to = Local(target);
            if (Clear(from, to)) return target;
            Vector2Int a = PanelOf(from), b = PanelOf(to);
            if (a == b) return World(LeaveGutter(from, a), position.y);

            Vector2 near = from, far = to;
            float best = float.MaxValue;
            if (a.x != b.x) Consider(new Vector2Int(b.x, a.y), ref best, ref near, ref far, from, to, a, b);
            if (a.y != b.y) Consider(new Vector2Int(a.x, b.y), ref best, ref near, ref far, from, to, a, b);
            return World(Clear(from, far) ? far : near, position.y);
        }

        void Consider(Vector2Int next, ref float best, ref Vector2 near, ref Vector2 far, Vector2 from, Vector2 to, Vector2Int a, Vector2Int b)
        {
            foreach (var gap in gaps)
            {
                if (!Joins(gap, a, next)) continue;
                Vector2 n = OnSide(gap, a), f = OnSide(gap, next);
                float cost = (n - from).magnitude + (f - n).magnitude;
                if (next == b)
                {
                    cost += (to - f).magnitude;
                }
                else
                {
                    float rest = float.MaxValue;
                    foreach (var second in gaps)
                    {
                        if (!Joins(second, next, b)) continue;
                        rest = Mathf.Min(rest, (OnSide(second, next) - f).magnitude + (to - OnSide(second, b)).magnitude);
                    }
                    cost += rest;
                }
                if (cost >= best) continue;
                best = cost;
                near = n;
                far = f;
            }
        }

        Vector2 LeaveGutter(Vector2 from, Vector2Int panel)
        {
            Vector2 best = from;
            float bestDistance = float.MaxValue;
            foreach (var gap in gaps)
            {
                float toGap = (gap.Middle - from).sqrMagnitude;
                if (toGap >= bestDistance) continue;
                bestDistance = toGap;
                best = OnSide(gap, panel);
            }
            return best;
        }

        static bool Joins(Gap gap, Vector2Int a, Vector2Int b)
        {
            if (a == b) return false;
            bool acrossX = gap.Normal.x != 0f;
            if (acrossX ? a.y != b.y || a.x == b.x : a.x != b.x || a.y == b.y) return false;
            float along = acrossX ? gap.Middle.y : gap.Middle.x;
            return (acrossX ? a.y : a.x) == (along >= 0f ? 1 : -1);
        }

        Vector2 OnSide(Gap gap, Vector2Int panel)
        {
            float sign = gap.Normal.x != 0f ? panel.x : panel.y;
            return gap.Middle + gap.Normal * (sign * (gutterHalf + 4f));
        }

        Vector2 Local(Vector3 world) => new(world.x - center.x, world.z - center.z);
        Vector3 World(Vector2 local, float y) => new(center.x + local.x, y, center.z + local.y);
        static Vector2Int PanelOf(Vector2 local) => new(local.x >= 0f ? 1 : -1, local.y >= 0f ? 1 : -1);

        bool Clear(Vector2 a, Vector2 b)
        {
            foreach (var block in blocks)
                if (SegmentHits(a, b, block)) return false;
            return true;
        }

        static bool SegmentHits(Vector2 a, Vector2 b, Block box)
        {
            float t0 = 0f, t1 = 1f;
            for (int axis = 0; axis < 2; axis++)
            {
                float d = b[axis] - a[axis];
                if (Mathf.Abs(d) < 1e-5f)
                {
                    if (a[axis] < box.Min[axis] || a[axis] > box.Max[axis]) return false;
                    continue;
                }
                float near = (box.Min[axis] - a[axis]) / d, far = (box.Max[axis] - a[axis]) / d;
                if (near > far) (near, far) = (far, near);
                t0 = Mathf.Max(t0, near);
                t1 = Mathf.Min(t1, far);
                if (t0 > t1) return false;
            }
            return true;
        }

        // the gaps and, for bots' straight-line checks, the wall pieces grown by a car's half width
        void LayOutWalls()
        {
            const float carHalf = 1.6f, thick = PostHalf + 0.4f;
            for (int arm = 0; arm < 4; arm++)
            {
                bool alongZ = arm % 2 == 0;
                float sign = arm < 2 ? 1f : -1f;
                float[] at = GapsAt[arm % 2];
                float s = 0f;
                for (int i = 0; i <= at.Length; i++)
                {
                    float end = i < at.Length ? at[i] * half - GapWidth * 0.5f + carHalf : half + 2f;
                    AddBlock(alongZ, sign, s, end, thick);
                    if (i == at.Length) break;
                    float mid = at[i] * half;
                    gaps.Add(new Gap
                    {
                        Middle = alongZ ? new Vector2(0f, sign * mid) : new Vector2(sign * mid, 0f),
                        Normal = alongZ ? Vector2.right : Vector2.up,
                    });
                    s = mid + GapWidth * 0.5f - carHalf;
                }
            }
            blocks.Add(new Block { Min = Vector2.one * -(HubHalf + carHalf), Max = Vector2.one * (HubHalf + carHalf) });
        }

        void AddBlock(bool alongZ, float sign, float from, float to, float thick)
        {
            float lo = Mathf.Min(sign * from, sign * to), hi = Mathf.Max(sign * from, sign * to);
            blocks.Add(alongZ
                ? new Block { Min = new Vector2(-thick, lo), Max = new Vector2(thick, hi) }
                : new Block { Min = new Vector2(lo, -thick), Max = new Vector2(hi, thick) });
        }

        /// <summary>Everything but the painted floor: call after its box and paint quad. Brings its own rim (3 m collider behind low art), so PaintMode's rim and pots are left out.</summary>
        public void Build(Transform root)
        {
            var assets = root.gameObject.AddComponent<PaintComicAssets>();
            Overlay(root, assets);
            for (int arm = 0; arm < 4; arm++) Arm(root, arm);
            Hub(root);
            RimAndShell(root);
            Signs(root);
            World(root, assets);
            Atmosphere(root);
        }

        void Arm(Transform root, int arm)
        {
            Vector3 dir = ArmDirections[arm];
            float[] at = GapsAt[arm % 2];
            float a = WallHalf;
            for (int i = 0; i < at.Length; i++)
            {
                float mid = at[i] * half;
                float nearPost = mid - GapWidth * 0.5f - PostHalf, farPost = mid + GapWidth * 0.5f + PostHalf;
                WallRun(root, dir, a, nearPost);
                Post(root, dir * nearPost);
                Post(root, dir * farPost);
                a = farPost;
            }
            WallRun(root, dir, a, half);
        }

        // modules laid end to end at exact length, ends hidden in the posts, hub and rim
        void WallRun(Transform root, Vector3 dir, float from, float to)
        {
            float length = to - from;
            int n = Mathf.Max(1, Mathf.RoundToInt(length / ModuleLength));
            float each = length / n;
            var turn = Quaternion.LookRotation(dir);
            for (int i = 0; i < n; i++)
            {
                Vector3 mid = center + dir * (from + (i + 0.5f) * each) + Vector3.up * (WallHeight * 0.5f - 0.01f);
                ArenaKit.Box(root, "Gutter", mid, new Vector3(WallHalf * 2f, WallHeight, each), WallPaper, turn, art: "PaintComicGutter");
            }
        }

        void Post(Transform root, Vector3 local) =>
            ArenaKit.Box(root, "GutterPost", center + local + Vector3.up * (PostHeight * 0.5f - 0.01f),
                new Vector3(PostHalf * 2f, PostHeight, PostHalf * 2f), PostYellow, art: "PaintComicPost");

        void Hub(Transform root)
        {
            ArenaKit.Box(root, "Hub", center + Vector3.up * (PostHeight * 0.5f - 0.01f), new Vector3(HubHalf * 2f, PostHeight, HubHalf * 2f), PostYellow,
                art: "PaintComicPost");
            ArenaKit.Cylinder(root, "PowPole", center + Vector3.up * 7.2f, 0.9f, 8f, Ink);
            var pow = ArenaKit.Box(root, "Pow", center + Vector3.up * 14.8f, new Vector3(20f, 15f, 3f), new Color(0.98f, 0.85f, 0.25f), collider: false, art: "PaintComicPow");
            PaintComicMotion.Spin(pow, 18f, 0.04f);
        }

        void RimAndShell(Transform root)
        {
            float span = half * 2f;
            int n = Mathf.Max(1, Mathf.RoundToInt(span / ModuleLength));
            float each = span / n;
            for (int k = 0; k < 4; k++)
            {
                Vector3 normal = ArmDirections[k];
                Vector3 along = Vector3.Cross(Vector3.up, normal);
                var turn = Quaternion.LookRotation(Vector3.Cross(normal, Vector3.up));
                Vector3 line = center + normal * (half + 0.6f);
                for (int i = 0; i < n; i++)
                    ArenaKit.Box(root, "Rim", line + along * (-half + (i + 0.5f) * each) + Vector3.up * (RimArtHeight * 0.5f - 0.01f),
                        new Vector3(1.2f, RimArtHeight, each), WallPaper, turn, collider: false, art: "PaintComicRim");
                Invisible(root, "RimWall", line + Vector3.up * (RimColliderHeight * 0.5f), new Vector3(1.2f, RimColliderHeight, span + 2.4f), turn);
                Vector3 c = center + (normal + along) * (half + 0.6f) + Vector3.up * 0.89f;
                ArenaKit.Box(root, "RimCorner", c, new Vector3(1.6f, 1.8f, 1.6f), Ink, collider: false, art: "PaintComicCorner");
                // shell: whoever flies over the rim stops here and drops to the fall check
                Invisible(root, "Shell", center + normal * (half + 9f) + Vector3.up * 5f, new Vector3(2f, 14f, span + 20f), turn);
            }
            Invisible(root, "ShellLid", center + Vector3.up * 26f, new Vector3(span + 20f, 2f, span + 20f), Quaternion.identity);
        }

        static void Invisible(Transform root, string name, Vector3 at, Vector3 size, Quaternion turn)
        {
            var go = ArenaKit.Box(root, name, at, size, Color.white, turn);
            go.GetComponent<Renderer>().enabled = false;
            go.AddComponent<CameraPassThrough>();
        }

        // floating signs, no colliders, each facing the page middle (text reads from behind too)
        void Signs(Transform root)
        {
            for (int k = 0; k < 4; k++)
            {
                float sx = k is 0 or 3 ? 1f : -1f, sz = k < 2 ? 1f : -1f;
                Vector3 local = new Vector3(sx, 0f, sz) * (half * 0.72f);
                bool big = k % 2 == 0;
                var bubble = ArenaKit.Box(root, "Bubble", center + local + Vector3.up * (big ? 12.5f : 12f),
                    big ? new Vector3(14f, 9f, 1.6f) : new Vector3(10f, 8f, 1.6f), WallPaper,
                    ArenaKit.Flat(local), collider: false, art: big ? "PaintComicBubble" : "PaintComicHey");
                PaintComicMotion.Bob(bubble, 0.5f, 4f, k * 1.3f);

                Vector3 normal = ArmDirections[k];
                var sign = ArenaKit.Box(root, "Burst", center + normal * (half + 13f) + Vector3.up * 7f, new Vector3(14f, 10f, 2f), PostYellow,
                    ArenaKit.Flat(normal), collider: false, art: k % 2 == 0 ? "PaintComicBam" : "PaintComicPat");
                PaintComicMotion.Bob(sign, 0.7f, 7f, k * 2.1f);
            }
        }

        void World(Transform root, PaintComicAssets assets)
        {
            float span = half * 2f;
            ArenaKit.Box(root, "PageStack", center + Vector3.up * -5.02f, new Vector3(span + 1.6f, 8f, span + 1.6f), new Color(0.91f, 0.89f, 0.82f), collider: false);

            const float groundTop = -45.5f;
            ArenaKit.Box(root, "Ground", center + Vector3.up * (groundTop - 0.5f), new Vector3(1800f, 1f, 1800f), new Color(0.98f, 0.86f, 0.42f), collider: false);
            GroundDots(root, assets, groundTop + 0.1f, 1800f);

            var rng = new System.Random(3141);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // 70 m squares turned by quarters never overlap at these spacings, so no pavements share a plane
            foreach (var (radius, low, high) in new[] { (half + 75f, 0.75f, 1.05f), (half + 190f, 1f, 1.35f) })
            {
                int count = Mathf.FloorToInt(Mathf.PI * 2f * radius / 100f);
                float phase = R(0f, 360f);
                for (int i = 0; i < count; i++)
                {
                    Vector3 at = Quaternion.Euler(0f, phase + i * 360f / count, 0f) * Vector3.forward * radius;
                    float tall = 60f * R(low, high);
                    ArenaKit.Box(root, "CityBlock", center + at + Vector3.up * (groundTop + tall * 0.5f - 0.3f), new Vector3(70f, tall, 70f),
                        new Color(0.2f, 0.4f, 0.7f), Quaternion.Euler(0f, rng.Next(4) * 90f, 0f), collider: false, art: "PaintComicCity");
                }
            }

            var clouds = Pivot(root, "CloudOrbit");
            PaintComicMotion.Orbit(clouds.gameObject, 0.9f);
            for (int i = 0; i < 7; i++)
            {
                Vector3 at = Quaternion.Euler(0f, i * 360f / 7f + R(-15f, 15f), 0f) * Vector3.forward * R(half + 110f, half + 300f);
                float scale = R(0.8f, 1.5f);
                ArenaKit.Box(clouds, "Cloud", center + at + Vector3.up * R(32f, 62f), new Vector3(30f, 12f, 4f) * scale, Color.white,
                    ArenaKit.Flat(at), collider: false, art: "PaintComicCloud");
            }
            var heroes = Pivot(root, "HeroOrbit");
            PaintComicMotion.Orbit(heroes.gameObject, 11f);
            // orbit turns clockwise from above: on +X the car heads for -Z
            ArenaKit.Box(heroes, "Hero", center + Vector3.right * (half + 40f) + Vector3.up * 30f, new Vector3(8f, 4f, 12f), new Color(0.9f, 0.2f, 0.15f),
                Quaternion.LookRotation(Vector3.back), collider: false, art: "PaintComicHero");
        }

        Transform Pivot(Transform root, string name)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(root, false);
            pivot.position = center;
            return pivot;
        }

        void Atmosphere(Transform root)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            var air = at.AddComponent<DriftAtmosphere>();
            air.Configure(new Vector3(62f, 28f, 0f), new Color(1f, 0.98f, 0.92f), 1.25f, new Color(0.52f, 0.84f, 0.96f), 0.0018f,
                new Color(0.42f, 0.8f, 0.98f), new Color(0.82f, 0.92f, 1f), new Color(0.95f, 0.93f, 0.86f), new Color(0.8f, 0.72f, 0.5f), 1.25f);
            air.Within(600f).ClearToSky();
        }

        // over the paint so it reads as printed on any colour; see-through quad 5 cm up (paint 2 cm, bomb ring 6 cm)
        void Overlay(Transform root, PaintComicAssets assets)
        {
            const int size = 1024;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "PaintComicPrint", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            var pixels = new Color32[size * size];
            float metresPerPixel = half * 2f / size;
            float gutterEdge = gutterHalf, frame = 0.8f;
            for (int py = 0; py < size; py++)
            {
                float z = (py + 0.5f) * metresPerPixel - half;
                float az = Mathf.Abs(z);
                for (int px = 0; px < size; px++)
                {
                    float x = (px + 0.5f) * metresPerPixel - half;
                    float ax = Mathf.Abs(x);
                    float alpha;
                    if (ax < gutterEdge || az < gutterEdge) alpha = 0f;
                    else if (ax < gutterEdge + frame || az < gutterEdge + frame || ax > half - frame || az > half - frame) alpha = 1f;
                    else alpha = Screen(x, z, ax, az, metresPerPixel);
                    pixels[py * size + px] = new Color32(OverlayInk.r, OverlayInk.g, OverlayInk.b, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            Sheet(root, assets, "PaintComicPrint", texture, center + Vector3.up * 0.05f, half, 1f);
            assets.Add(texture);
        }

        float Screen(float x, float z, float ax, float az, float pixel)
        {
            int panel = (x >= 0f ? 1 : 0) + (z >= 0f ? 2 : 0);
            switch (panel)
            {
                case 0: // Ben-Day dots
                    return 0.2f * Dot(x, z, 3f, 0.62f, pixel);
                case 1: // speed lines, on the slant
                {
                    float t = Mathf.Repeat((x + z) / 5f, 1f);
                    return 0.13f * Mathf.Clamp01((0.16f - Mathf.Abs(t - 0.5f)) * 5f / pixel + 0.5f);
                }
                case 2: // a sunburst from the panel's middle
                {
                    float mid = (half + gutterHalf) * 0.5f;
                    float dx = ax - mid, dz = az - mid;
                    if (dx * dx + dz * dz < 64f) return 0f;
                    float rays = Mathf.Repeat(Mathf.Atan2(dz, dx) / (Mathf.PI * 2f) * 24f, 1f);
                    return rays < 0.42f ? 0.14f : 0f;
                }
                default: // dots swelling toward the page's corner
                {
                    float grow = Mathf.Clamp01((ax + az - gutterHalf * 2f) / (half * 2f - gutterHalf * 2f));
                    return 0.22f * Dot(x, z, 3.4f, Mathf.Lerp(0.25f, 1.25f, grow), pixel);
                }
            }
        }

        static float Dot(float x, float z, float pitch, float radius, float pixel)
        {
            float row = Mathf.Floor(z / pitch);
            float cx = Mathf.Repeat(x + (Mathf.Repeat(row, 2f) > 0.5f ? pitch * 0.5f : 0f), pitch) - pitch * 0.5f;
            float cz = Mathf.Repeat(z, pitch) - pitch * 0.5f;
            return Mathf.Clamp01((radius - Mathf.Sqrt(cx * cx + cz * cz)) / pixel + 0.5f);
        }

        void GroundDots(Transform root, PaintComicAssets assets, float y, float span)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "PaintComicGroundDots", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color32[size * size];
            for (int py = 0; py < size; py++)
            for (int px = 0; px < size; px++)
            {
                float dx = px + 0.5f - size * 0.5f, dz = py + 0.5f - size * 0.5f;
                float ink = Mathf.Clamp01(size * 0.3f - Mathf.Sqrt(dx * dx + dz * dz) + 0.5f);
                pixels[py * size + px] = new Color32(230, 96, 40, (byte)(ink * 170f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            Sheet(root, assets, "PaintComicGroundDots", texture, center + Vector3.up * y, span * 0.5f, span / 16f);
            assets.Add(texture);
        }

        static void Sheet(Transform root, PaintComicAssets assets, string name, Texture2D texture, Vector3 at, float half, float tiles)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(new[] { new Vector3(-half, 0f, -half), new Vector3(-half, 0f, half), new Vector3(half, 0f, half), new Vector3(half, 0f, -half) });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(0f, tiles), new Vector2(tiles, tiles), new Vector2(tiles, 0f) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.RecalculateBounds();
            var material = ArenaKit.Fade(Color.white);
            material.name = name;
            material.SetTexture("_BaseMap", texture);
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            assets.Add(mesh);
            assets.Add(material);
        }
    }
}
