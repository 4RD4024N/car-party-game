using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The paint war's "Çizgi Roman" floor: a comic book page. Four panels with a gutter wall between each two; every
    /// wall has two gaps, the only ways from panel to panel. The gutter's cells (two cells wide, down both middles of
    /// the floor) take no paint and count for nothing. <see cref="PaintMode"/> keeps the rules; this class knows the
    /// page: which cells are gutter, what the bare floor looks like, where cars start, how a bot gets to another panel,
    /// and it builds the walls, the rim and shell and the world round the page. Everything here follows from the floor's
    /// size alone, so every machine has the same page without anything being sent.
    /// </summary>
    public sealed class PaintComicArena
    {
        public const string DisplayName = "Çizgi Roman";

        const float GapWidth = 9f;
        const float WallHalf = 1.5f, PostHalf = 1.8f, HubHalf = 3.3f;
        const float WallHeight = 3.2f, PostHeight = 3.8f, RimArtHeight = 1.4f, RimColliderHeight = 3f;
        const float ModuleLength = 10f;
        // Gap middles along each wall from the hub, as parts of the half floor: every other wall has them further out,
        // so the page turns like a pinwheel rather than having one straight road across.
        static readonly float[][] GapsAt = { new[] { 0.30f, 0.68f }, new[] { 0.38f, 0.76f } };
        static readonly Vector3[] ArmDirections = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        static readonly Color Ink = new(0.07f, 0.07f, 0.08f);
        static readonly Color WallPaper = new(0.95f, 0.95f, 0.93f);
        static readonly Color PostYellow = new(0.98f, 0.85f, 0.25f);
        static readonly Color32 GutterPaper = new(247, 244, 233, 255);
        // The bare panels: pale, so every player's paint stands out on them.
        static readonly Color32[] PanelTint =
        {
            new(250, 240, 196, 255), // yellow
            new(205, 233, 244, 255), // blue
            new(248, 214, 222, 255), // pink
            new(214, 238, 208, 255), // green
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
            public Vector2 Middle, Normal; // on the floor, local; the normal is across the wall
        }

        struct Block
        {
            public Vector2 Min, Max;
        }

        /// <summary>The cells a player can paint (the gutter's are out).</summary>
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

        // ================= The page's cells =================

        /// <summary>A gutter cell: no paint, no score, no bombs.</summary>
        public bool IsGutter(int index) => index >= 0 && index < gutter.Length && gutter[index];

        /// <summary>A bomb can come down here: in a panel, two cells clear of the walls (a car can get round it).</summary>
        public bool IsBombSpot(int index)
        {
            int x = index % side, z = index / side;
            return Mathf.Abs(x + 0.5f - side * 0.5f) >= 2.5f && Mathf.Abs(z + 0.5f - side * 0.5f) >= 2.5f;
        }

        /// <summary>The bare floor's colour at this cell: its panel's tint, the gutter's paper.</summary>
        public Color32 BareColor(int x, int z)
        {
            if (gutter[z * side + x]) return GutterPaper;
            return PanelTint[(x >= side / 2 ? 1 : 0) + (z >= side / 2 ? 2 : 0)];
        }

        // ================= Cars and bots =================

        /// <summary>Where a car starts: the panels in turn (opposite ones first), at most two to a panel, facing the hub.</summary>
        public Pose SpawnPose(int rank, int count)
        {
            int panel = rank % 4, tier = rank / 4;
            float sx = panel is 0 or 2 ? 1f : -1f, sz = panel is 0 or 3 ? 1f : -1f;
            Vector3 local = new Vector3(sx, 0f, sz) * (half * 0.55f);
            if (tier % 2 == 1) local += new Vector3(sx, 0f, -sz) * 7f;
            Vector3 position = center + local + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(center - position));
        }

        /// <summary>The same panel: a straight drive with no wall in the way.</summary>
        public bool SamePanel(Vector3 a, Vector3 b) => PanelOf(Local(a)) == PanelOf(Local(b));

        /// <summary>What a plan to go to another panel costs against painting in this one.</summary>
        public float CrossPenalty(Vector3 from, Vector3 to)
        {
            Vector2Int a = PanelOf(Local(from)), b = PanelOf(Local(to));
            return a == b ? 0f : a.x != b.x && a.y != b.y ? 10f : 6f;
        }

        /// <summary>The middle of the panel this point is in (a goal that is never a wall).</summary>
        public Vector3 PanelMiddle(Vector3 position)
        {
            Vector2Int p = PanelOf(Local(position));
            return center + new Vector3(p.x, 0f, p.y) * (half * 0.5f);
        }

        /// <summary>
        /// The next point to drive at on the way to <paramref name="target"/> (the bots drive straight lines): the target
        /// when nothing is in the way, else the mouth of the best gap, then through it to the far side.
        /// </summary>
        public Vector3 Route(Vector3 position, Vector3 target)
        {
            Vector2 from = Local(position), to = Local(target);
            if (Clear(from, to)) return target;
            Vector2Int a = PanelOf(from), b = PanelOf(to);
            if (a == b) return World(LeaveGutter(from, a), position.y); // in a gap, its way out at an angle: out first

            // Which wall first: the one panel over; for the panel across the corner, whichever way is shorter.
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
                    // The second wall: its best gap.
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

        // A gap joins two panels when they are the ones either side of it.
        static bool Joins(Gap gap, Vector2Int a, Vector2Int b)
        {
            if (a == b) return false;
            bool acrossX = gap.Normal.x != 0f;
            if (acrossX ? a.y != b.y || a.x == b.x : a.x != b.x || a.y == b.y) return false;
            // Along the wall it is on: both panels on the gap's side of the floor.
            float along = acrossX ? gap.Middle.y : gap.Middle.x;
            return (acrossX ? a.y : a.x) == (along >= 0f ? 1 : -1);
        }

        // The point off the gap's mouth on this panel's side.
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

        // The gaps and, for the bots' straight-line checks, what stands between them: each wall's pieces, grown along the
        // wall by a car's half width and a bit (a gap is only clear down its middle).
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

        // ================= The page (every machine) =================

        /// <summary>
        /// Everything of the page but the painted floor itself: call it after the floor's box and paint quad. It brings
        /// its own rim (a 3 m collider behind low art), so <see cref="PaintMode"/>'s own rim and pots are left out here.
        /// </summary>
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
            float a = WallHalf; // from inside the hub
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

        // Modules laid end to end at exactly their length (no overlap, no end caps), running from one post's middle to
        // the next's: the ends are hidden in the posts, the hub and the rim.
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

        // The middle of the page: the walls' meeting post, and the POW! turning over it, seen from every panel.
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
                // Local X outward (the model's sheets), local Z along it.
                var turn = Quaternion.LookRotation(Vector3.Cross(normal, Vector3.up));
                Vector3 line = center + normal * (half + 0.6f);
                for (int i = 0; i < n; i++)
                    ArenaKit.Box(root, "Rim", line + along * (-half + (i + 0.5f) * each) + Vector3.up * (RimArtHeight * 0.5f - 0.01f),
                        new Vector3(1.2f, RimArtHeight, each), WallPaper, turn, collider: false, art: "PaintComicRim");
                Invisible(root, "RimWall", line + Vector3.up * (RimColliderHeight * 0.5f), new Vector3(1.2f, RimColliderHeight, span + 2.4f), turn);
                // The rim's corner.
                Vector3 c = center + (normal + along) * (half + 0.6f) + Vector3.up * 0.89f;
                ArenaKit.Box(root, "RimCorner", c, new Vector3(1.6f, 1.8f, 1.6f), Ink, collider: false, art: "PaintComicCorner");
                // The shell: whoever flies over the rim stops here, and drops to the mode's fall check.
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

        // Floating signs, no colliders: a speech bubble high over each panel's far corner, a burst over the middle of each
        // rim. Each faces the middle of the page (its text reads looking along its +Z, and from behind too).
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

        // The world under and round the page: the stack of sheets it is the top of, a flat yellow ground with big print
        // dots 45 m down, two rings of inked towers rising past the page's edge, clouds and a caped car going round.
        void World(Transform root, PaintComicAssets assets)
        {
            float span = half * 2f;
            ArenaKit.Box(root, "PageStack", center + Vector3.up * -5.02f, new Vector3(span + 1.6f, 8f, span + 1.6f), new Color(0.91f, 0.89f, 0.82f), collider: false);

            const float groundTop = -45.5f;
            ArenaKit.Box(root, "Ground", center + Vector3.up * (groundTop - 0.5f), new Vector3(1800f, 1f, 1800f), new Color(0.98f, 0.86f, 0.42f), collider: false);
            GroundDots(root, assets, groundTop + 0.1f, 1800f);

            var rng = new System.Random(3141);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // Blocks at least 100 m apart on their ring and 115 m between rings: 70 m squares turned by quarters never
            // overlap, so no two pavements share a plane.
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

            // Clouds drifting slowly round, far out; the caped car faster, nearer. Both on pivots at the page's middle.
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
            // The orbit turns clockwise from above: on +X the car is heading for -Z.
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
            // Hard noon light on flat print colours, a bright cyan sky, hardly any haze.
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            var air = at.AddComponent<DriftAtmosphere>();
            air.Configure(new Vector3(62f, 28f, 0f), new Color(1f, 0.98f, 0.92f), 1.25f, new Color(0.52f, 0.84f, 0.96f), 0.0018f,
                new Color(0.42f, 0.8f, 0.98f), new Color(0.82f, 0.92f, 1f), new Color(0.95f, 0.93f, 0.86f), new Color(0.8f, 0.72f, 0.5f), 1.25f);
            air.Within(600f).ClearToSky();
        }

        // ================= Printed on the floor =================

        // Over the paint, so it looks printed whatever colour is under it: ink borders round the panels, and each panel's
        // own screen (dots, speed lines, a sunburst, dots fading up). A see-through quad 5 cm up (the paint is at 2 cm, a
        // bomb's target ring at 6 cm).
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

        // One panel's print screen at this point: how much ink.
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
