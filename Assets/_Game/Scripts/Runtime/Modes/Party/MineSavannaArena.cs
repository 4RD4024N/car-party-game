using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Fx;
using CarParty.Localization;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Savana, built on every machine alike: the fence round the Y of <see cref="MineSavannaLayout"/>, the great kopje
    /// between the lanes, acacias, giraffes and zebras outside the fence, vultures over the rocks, dust on the wind, a
    /// low sun ahead. Everything but the sand and the tyre tracks, which stay the mode's own (they are laid on the mask).
    /// </summary>
    public static class MineSavannaArena
    {
        const string Key = "MineSavanna";
        const float FenceHalf = 0.8f;       // The plinth's half width: the collider's as well.
        const float FenceBase = -3f;        // Deeper than a crater, all the way along.
        const float FenceTop = 2.6f;        // The solid part (the model's top is 2.4).
        const float ShellTop = 15f;         // Above it, unseen: nobody is thrown over; the camera passes through.
        const float PlainY = -0.06f;        // The plain's flat, a little under the sand's average.
        const float FillY = -0.05f;         // What the code lays inside the plain's hole (they never overlap).

        static readonly Color Hay = new Color32(0xB8, 0xA5, 0x6A, 255);
        static readonly Color HayDry = new Color32(0x8E, 0x7F, 0x4C, 255);
        static readonly Color Earth = new Color32(0x8C, 0x7F, 0x6B, 255);
        static readonly Color Rock = new Color32(0x8D, 0x84, 0x78, 255);
        static readonly Color Wood = new Color32(0x6B, 0x4A, 0x2E, 255);
        static readonly Color Leaf = new Color32(0x55, 0x7A, 0x48, 255);
        static readonly Color SkinColor = new Color32(0xE8, 0xC5, 0x47, 255);
        static readonly Color SignGreen = new Color32(0x2F, 0x6A, 0x32, 255);
        static readonly Color SignRed = new Color32(0x9E, 0x2E, 0x24, 255);
        static readonly Color Cream = new Color32(0xF4, 0xEC, 0xD8, 255);

        public static Pose SpawnPose(Vector3 center, int slot)
        {
            var (x, z) = MineSavannaLayout.Spawn(slot);
            return new Pose(center + new Vector3(x, 0.6f, z), Quaternion.identity);
        }

        public static Vector3 ParkingSpot(Vector3 center, int slot)
        {
            var (x, z) = MineSavannaLayout.Parking(slot);
            return center + new Vector3(x, 0f, z);
        }

        /// <summary>The mode's sand, warmed for the sunset (no-op without its material).</summary>
        public static void TintSand(Material sand)
        {
            if (!sand) return;
            sand.SetColor("_SandColor", new Color(1f, 0.87f, 0.64f));
            sand.SetColor("_DeepColor", new Color(0.62f, 0.45f, 0.3f));
        }

        public static void Build(Transform root, Vector3 center)
        {
            var motion = new GameObject("SavannaMotion").AddComponent<MineSavannaMotion>();
            motion.transform.SetParent(root, false);
            motion.Center = center;

            Floors(root, center);
            Plain(root, center);
            Fences(root, center);
            Rocks(root, center);
            Trees(root, center, motion);
            Tufts(root, center);
            Gates(root, center);
            Signs(root, center);
            Animals(root, center, motion);
            Birds(root, center, motion);
            Sky(root, center, motion);
        }

        // ================= Ground =================

        static void Floors(Transform root, Vector3 center)
        {
            const float mid = MineSavannaLayout.StemMiddle;
            float end = MineSavannaLayout.HalfLength;
            ArenaKit.Box(root, "StartFloor", center + new Vector3(mid, -0.5f, -end - 15f), new Vector3(44f, 1f, 30f), Earth);
            ArenaKit.Box(root, "FinishFloor", center + new Vector3(mid, -0.5f, end + 20f), new Vector3(44f, 1f, 40f), Earth);
            var flat = new FlatMarks();
            // The packed middle of the track, then the lines on it: one rung of the ladder each.
            flat.Add(HayDry, center + new Vector3(mid, 0.015f, -end - 15f), 40f - FenceHalf * 2f, 30f - FenceHalf * 2f);
            flat.Add(HayDry, center + new Vector3(mid, 0.015f, end + 20f), 40f - FenceHalf * 2f, 40f - FenceHalf * 2f);
            flat.Add(Cream, center + new Vector3(mid, 0.03f, -end - 2.5f), 40f - FenceHalf * 2f, 1f);
            for (int k = 0; k < 16; k++)
                for (int row = 0; row < 2; row++)
                    flat.Add((k + row) % 2 == 0 ? Color.white : Color.black,
                        center + new Vector3(MineSavannaLayout.StemLeft + (k + 0.5f) * 2.5f, 0.03f, end + (row + 0.5f) * 1.25f), 2.5f, 1.25f);
            flat.Build(root);
        }

        // The plain's model, with a 90 x 450 hole in the middle; in the hole, whatever the sand and the floors leave
        // uncovered gets dry grass, in strips one metre deep so the edge follows the sand's.
        static void Plain(Transform root, Vector3 center)
        {
            const float height = 60f;
            ArenaKit.Box(root, "Plain", center + new Vector3(0f, PlainY + height * 0.5f, 0f), new Vector3(1400f, height, 1600f), Hay, collider: false, art: Key + "Ground");
            const int hw = (int)MineSavannaLayout.HalfWidth, hl = 225, block = 20;
            var flat = new FlatMarks();
            for (int iz = -hl; iz < hl; iz++)
            {
                float z = iz + 0.5f;
                int x = -hw;
                while (x < hw)
                {
                    int next = Mathf.Min(hw, x + block - ((x % block) + block) % block);
                    // One run within a block: split where the sand or a floor starts or ends.
                    int run = x;
                    while (run < next)
                    {
                        bool open = Open(run + 0.5f, z);
                        int stop = run + 1;
                        while (stop < next && Open(stop + 0.5f, z) == open) stop++;
                        if (open)
                        {
                            float noise = Mathf.PerlinNoise((x + 400) * 0.021f, Mathf.Floor((iz + 400) / (float)block) * block * 0.021f);
                            flat.Add(noise > 0.62f ? HayDry : Hay, center + new Vector3((run + stop) * 0.5f, FillY, z), stop - run, 1f);
                        }
                        run = stop;
                    }
                    x = next;
                }
            }
            flat.Build(root);
        }

        static bool Open(float x, float z)
        {
            float end = MineSavannaLayout.HalfLength;
            bool onFloor = Mathf.Abs(x - MineSavannaLayout.StemMiddle) < 22f && z > -end - 30f && z < end + 40f && (z < -end || z > end);
            return !onFloor && !MineSavannaLayout.SandAt(x, z);
        }

        // ================= Fences =================

        static void Fences(Transform root, Vector3 center)
        {
            var corners = new HashSet<(float, float)>();
            foreach (var line in MineSavannaLayout.FenceLines)
                for (int i = 0; i < line.Length; i++)
                {
                    corners.Add(line[i]);
                    if (i + 1 < line.Length) FenceRun(root, center, line[i], line[i + 1]);
                }
            foreach (var (x, z) in corners)
                ArenaKit.Box(root, "FenceCorner", center + new Vector3(x, 0.7f, z), new Vector3(2.5f, 2.8f, 2.5f), Rock,
                    Quaternion.Euler(0f, Mathf.Repeat(x * 37f + z * 11f, 360f), 0f), art: Key + "Boulder");
        }

        static void FenceRun(Transform root, Vector3 center, (float x, float z) a, (float x, float z) b)
        {
            Vector3 from = center + new Vector3(a.x, 0f, a.z), to = center + new Vector3(b.x, 0f, b.z);
            Vector3 along = to - from;
            float length = along.magnitude;
            var turn = Quaternion.LookRotation(along / length);
            // Laid end to end at exactly their length (the pieces have no end caps).
            int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 20f));
            float each = length / pieces;
            for (int i = 0; i < pieces; i++)
                ArenaKit.Box(root, "Fence", from + along / length * ((i + 0.5f) * each) + Vector3.up * ((FenceBase + 2.4f) * 0.5f),
                    new Vector3(FenceHalf * 2f, 2.4f - FenceBase, each), Hay, turn, collider: false, art: Key + "Fence");
            Vector3 middle = (from + to) * 0.5f;
            Unseen(root, "FenceSolid", middle + Vector3.up * ((FenceBase + FenceTop) * 0.5f), new Vector3(FenceHalf * 2f, FenceTop - FenceBase, length), turn, false);
            Unseen(root, "FenceShell", middle + Vector3.up * ((FenceTop + ShellTop) * 0.5f), new Vector3(FenceHalf * 2f, ShellTop - FenceTop, length), turn, true);
        }

        static void Unseen(Transform root, string name, Vector3 at, Vector3 size, Quaternion turn, bool passCamera)
        {
            var go = ArenaKit.Box(root, name, at, size, Rock, turn);
            go.GetComponent<Renderer>().enabled = false;
            if (passCamera) go.AddComponent<CameraPassThrough>();
        }

        // ================= Dressing =================

        // A model standing on the ground; its parent decides where. No colliders: all of it is behind the fence.
        static GameObject Stand(Transform parent, string name, string part, Vector3 at, float baseY, Vector3 size, float yaw, Color color) =>
            ArenaKit.Box(parent, name, at + Vector3.up * (baseY + size.y * 0.5f), size, color, Quaternion.Euler(0f, yaw, 0f), collider: false, art: Key + part);

        static void Rocks(Transform root, Vector3 center)
        {
            foreach (var (x, z, yaw, s) in MineSavannaLayout.Kopjes)
                Stand(root, "Kopje", "Kopje", center + new Vector3(x, 0f, z), -0.3f, new Vector3(20f, 8f, 40f) * s, yaw, Rock);
        }

        static void Trees(Transform root, Vector3 center, MineSavannaMotion motion)
        {
            foreach (var (x, z, yaw, s) in MineSavannaLayout.Acacias)
            {
                // Under a pivot at its foot: the wind leans it from there.
                var pivot = new GameObject("AcaciaPivot").transform;
                pivot.SetParent(root, false);
                pivot.position = center + new Vector3(x, PlainY, z);
                Stand(pivot, "Acacia", "Acacia", pivot.position, -0.05f, new Vector3(12.5f, 8.5f, 12.2f) * s, yaw, Leaf);
                motion.Trees.Add(pivot);
            }
        }

        static void Tufts(Transform root, Vector3 center)
        {
            var random = new System.Random(771);
            int placed = 0;
            for (int attempt = 0; attempt < 400 && placed < 36; attempt++)
            {
                float x = -90f + (float)random.NextDouble() * 165f, z = -205f + (float)random.NextDouble() * 420f;
                const float r = 3f;
                if (MineSavannaLayout.SandAt(x, z) || MineSavannaLayout.SandAt(x - r, z - r) || MineSavannaLayout.SandAt(x + r, z - r)
                    || MineSavannaLayout.SandAt(x - r, z + r) || MineSavannaLayout.SandAt(x + r, z + r)) continue;
                if (Mathf.Abs(x - MineSavannaLayout.StemMiddle) < 25f && Mathf.Abs(z) > MineSavannaLayout.HalfLength - 3f) continue; // The floors.
                float s = 0.7f + (float)random.NextDouble() * 0.6f;
                Stand(root, "Tuft", "Tussock", center + new Vector3(x, 0f, z), PlainY - 0.01f, new Vector3(3f, 1.26f, 3f) * s, placed * 53f, Hay);
                placed++;
            }
        }

        static void Gates(Transform root, Vector3 center)
        {
            float end = MineSavannaLayout.HalfLength;
            const float mid = MineSavannaLayout.StemMiddle;
            foreach (var (z, text) in new[] { (-end, Loc.T("mode.mine.sign.start")), (end, Loc.T("mode.mine.sign.finish")) })
            {
                Stand(root, "Gate", "Gate", center + new Vector3(mid, 0f, z), -0.02f, new Vector3(46f, 11f, 3.44f), 0f, Wood);
                // On the side the cars come from: the board's face is 0.22 m out.
                ArenaKit.Label(root, "GateText", center + new Vector3(mid, 6.72f, z - 0.3f), Quaternion.identity, text, 0.5f, Cream);
            }
        }

        // At the fork: which way is which. The warning signs line the short lane.
        static void Signs(Transform root, Vector3 center)
        {
            const float x = MineSavannaLayout.RiskLeft, z = -99f;
            foreach (float px in new[] { x - 3f, x - 1f })
                ArenaKit.Box(root, "ForkPost", center + new Vector3(px, 3.3f, z + 0.3f), new Vector3(0.5f, 6.8f, 0.3f), Wood, collider: false);
            ArenaKit.Box(root, "ForkLeft", center + new Vector3(x - 5.6f, 6.2f, z), new Vector3(11f, 3f, 0.25f), SignGreen, collider: false);
            ArenaKit.Box(root, "ForkRight", center + new Vector3(x + 5.6f, 6.2f, z), new Vector3(11f, 3f, 0.25f), SignRed, collider: false);
            ArenaKit.Label(root, "ForkLeftText", center + new Vector3(x - 5.6f, 6.2f, z - 0.16f), Quaternion.identity, Loc.T("mode.mine.sign.long"), 0.2f, Cream);
            ArenaKit.Label(root, "ForkRightText", center + new Vector3(x + 5.6f, 6.2f, z - 0.16f), Quaternion.identity, Loc.T("mode.mine.sign.short"), 0.2f, Cream);
            for (float at = -85f; at <= 55f; at += 35f)
            {
                ArenaKit.Box(root, "MineSign", center + new Vector3(MineSavannaLayout.StemRight + 1.6f, 1.5f, at), new Vector3(1.4f, 3f, 0.2f), Color.yellow,
                    Quaternion.LookRotation(Vector3.left), collider: false, art: "MineSign");
                if (at + 17f < 60f) // Still along the island, not out in the stem past its north tip.
                    ArenaKit.Box(root, "MineSign", center + new Vector3(x - 1.6f, 1.5f, at + 17f), new Vector3(1.4f, 3f, 0.2f), Color.yellow,
                        Quaternion.LookRotation(Vector3.right), collider: false, art: "MineSign");
            }
        }

        // ================= What moves =================

        static void Animals(Transform root, Vector3 center, MineSavannaMotion motion)
        {
            Vector3 giraffe = new(0.9f, 5.4f, 3.3f), zebra = new(0.62f, 1.7f, 2.5f);
            foreach (var w in MineSavannaLayout.GiraffeWalks)
                for (int i = 0; i < w.count; i++)
                    Herd(root, center, motion, "Giraffe", "Giraffe", giraffe * (i == w.count - 1 && w.count > 2 ? 0.62f : 1f), SkinColor, w, i, 7f, 1.6f, 0.9f);
            foreach (var w in MineSavannaLayout.ZebraWalks)
                for (int i = 0; i < w.count; i++)
                    Herd(root, center, motion, "Zebra", "Zebra", zebra, Color.white, w, i, 3.4f, 1.6f, 2.8f);
        }

        static void Herd(Transform root, Vector3 center, MineSavannaMotion motion, string name, string part, Vector3 size, Color color,
            (float x0, float z0, float x1, float z1, float speed, int count) walk, int index, float behind, float aside, float stride)
        {
            var go = Stand(root, name, part, center + new Vector3(walk.x0, 0f, walk.z0), PlainY, size, 0f, color);
            motion.Walkers.Add(new MineSavannaMotion.Walker
            {
                body = go.transform,
                from = center + new Vector3(walk.x0, PlainY + size.y * 0.5f, walk.z0),
                to = center + new Vector3(walk.x1, PlainY + size.y * 0.5f, walk.z1),
                speed = walk.speed,
                phase = index * behind + Mathf.Abs(walk.x0) * 0.7f,
                aside = (index % 2 == 0 ? -1f : 1f) * aside * ((index + 1) / 2),
                stride = stride,
                bob = size.y * 0.012f,
            });
        }

        static void Birds(Transform root, Vector3 center, MineSavannaMotion motion)
        {
            var flock = new GameObject("Vultures").transform;
            flock.SetParent(root, false);
            flock.position = center + new Vector3(MineSavannaLayout.Kopjes[0].x, 0f, MineSavannaLayout.Kopjes[0].z);
            motion.Flock = flock;
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 1.37f, radius = 22f + i * 6f, height = 24f + (i * 7) % 11;
                Vector3 local = new(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
                // Round the turn of the flock (a positive yaw takes +z towards +x), banking in.
                var heading = Quaternion.LookRotation(new Vector3(local.z, 0f, -local.x)) * Quaternion.Euler(0f, 0f, 16f);
                ArenaKit.Box(flock, "Vulture", flock.position + local, new Vector3(3f, 0.24f, 1.16f) * 1.5f, Color.black, heading, collider: false, art: Key + "Bird");
            }
        }

        // The light, the low sun ahead (the way the cars go), its haze, bars of cloud across it.
        static void Sky(Transform root, Vector3 center, MineSavannaMotion motion)
        {
            var air = new GameObject("SavannaAir");
            air.transform.SetParent(root, false);
            air.transform.position = center;
            var atmosphere = air.AddComponent<DriftAtmosphere>().Within(650f).ClearToSky().OwnSun();
            atmosphere.Configure(new Vector3(15f, 155f, 0f), new Color(1f, 0.64f, 0.34f), 1.85f,
                new Color(0.93f, 0.58f, 0.33f), 0.0016f, new Color(0.93f, 0.58f, 0.33f),
                new Color(0.72f, 0.54f, 0.5f), new Color(1f, 0.68f, 0.42f), new Color(0.44f, 0.31f, 0.2f), 1f);

            // The sun goes with the camera: it keeps its place in the sky. Lower than the light comes from, to show.
            Vector3 toSun = new Vector3(-0.42f, 0.11f, 0.9f).normalized;
            var sky = new GameObject("SavannaSun").transform;
            sky.SetParent(root, false);
            motion.Sun = sky;
            motion.SunOffset = toSun * 520f;
            sky.position = center + motion.SunOffset;
            sky.rotation = Quaternion.LookRotation(toSun);

            Material disc = ArenaKit.Glow(new Color(1f, 0.78f, 0.38f), 3.6f), halo = ArenaKit.Glow(new Color(1f, 0.55f, 0.25f, 0.28f), 1.4f), cloud = ArenaKit.Fade(new Color(0.62f, 0.3f, 0.32f, 0.7f));
            motion.Materials.Add(disc);
            motion.Materials.Add(halo);
            motion.Materials.Add(cloud);
            Glow(sky, "SunDisc", Vector3.zero, new Vector3(70f, 70f, 0.2f), disc, true);
            Glow(sky, "SunHalo", Vector3.forward * 12f, new Vector3(125f, 125f, 0.2f), halo, true);
            Glow(sky, "Cloud", new Vector3(-85f, 16f, -9f), new Vector3(240f, 7f, 0.2f), cloud, false);
            Glow(sky, "Cloud", new Vector3(90f, -9f, -7f), new Vector3(300f, 5f, 0.2f), cloud, false);
            Glow(sky, "Cloud", new Vector3(-35f, 37f, -5f), new Vector3(190f, 4f, 0.2f), cloud, false);
        }

        static void Glow(Transform sky, string name, Vector3 local, Vector3 size, Material material, bool round)
        {
            var go = round ? ArenaKit.Cylinder(sky, name, sky.position, size.x, size.z, Color.white)
                           : ArenaKit.Box(sky, name, sky.position, size, Color.white, collider: false);
            go.transform.localPosition = local;
            // The cylinder's axis is its Y: along the view.
            go.transform.localRotation = round ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
