using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The paint war's <b>Holi Festivali</b>, built in code on every machine alike: a festival street at late afternoon, a
    /// long 2:1 floor (X the long way) between rows of painted havelis, a temple gate at each end.
    /// <list type="bullet">
    /// <item>A market island of stalls down the middle, in groups with cross alleys, a great drum on a stage at each end:
    /// solid and unpaintable (<see cref="Blocked"/>), so the street is two lanes joined round the ends and through the
    /// alleys. All its edges lie on cell edges, so no paintable cell is half under a stall.</item>
    /// <item>The bombs come down as powder clouds (<see cref="DressBomb"/>), and burst in a tall cloud of colour
    /// (<see cref="PaintHoliRig"/>): the same mechanic, its own look.</item>
    /// <item>The edge is a wall: a low painted rim with an invisible collider 2.4 m high over it, an invisible shell
    /// round that and a ceiling at +25 m. The mode's own fall check is under it all.</item>
    /// </list>
    /// Everything about the floor's cells is worked out from the cell counts alone, so that host and clients agree.
    /// </summary>
    public static class PaintHoliArena
    {
        // In cells, which keeps every edge on a cell edge: a stall column, a cross alley, a drum stage, half the island's depth.
        const int ColumnCells = 4, AlleyCells = 4, StageCells = 2, IslandHalfCells = 3;
        const float SolidHeight = 7f, RimCollider = 2.4f, ShellHeight = 24f, CeilingAt = 25f;
        const float GarlandTop = 8.4f, GarlandDrop = 3.9f, GateDepth = 9.4f;

        static readonly Color Sandstone = new(0.74f, 0.62f, 0.46f);
        static readonly Color Spine = new(0.94f, 0.9f, 0.82f);
        static readonly Color Pole = new(0.43f, 0.26f, 0.19f);
        static readonly Color Brass = new(0.71f, 0.54f, 0.13f);
        static readonly Color Dusk = new(0.72f, 0.5f, 0.33f);

        static readonly Color[] FestivalColours =
        {
            new(0.95f, 0.15f, 0.55f), new(0.98f, 0.85f, 0.25f), new(0.2f, 0.5f, 0.75f), new(0.24f, 0.54f, 0.28f), new(1f, 0.45f, 0.1f), new(0.48f, 0.31f, 0.79f),
        };

        // Floor sizes by the number of players: the same cell budgets as the square floor's (32², 40², 48²).
        static readonly (int x, int z, int[] groups)[] Sizes =
        {
            (44, 22, new[] { 3, 3 }),
            (56, 28, new[] { 2, 4, 2 }),
            (68, 34, new[] { 3, 4, 3 }),
        };

        /// <summary>The floor for this many players (cells along X and along Z).</summary>
        public static void SizeFor(int players, out int cellsX, out int cellsZ)
        {
            var size = Sizes[players <= 2 ? 0 : players <= 4 ? 1 : 2];
            cellsX = size.x;
            cellsZ = size.z;
        }

        /// <summary>A client following the host: the floor with this many cells, if it is one of ours.</summary>
        public static bool SizeFromCount(int cellCount, out int cellsX, out int cellsZ)
        {
            foreach (var size in Sizes)
                if (size.x * size.z == cellCount)
                {
                    cellsX = size.x;
                    cellsZ = size.z;
                    return true;
                }
            cellsX = cellsZ = 0;
            return false;
        }

        /// <summary>Whether these cell counts are a floor of ours (any other is corrected to the biggest before building).</summary>
        public static bool IsSize(int cellsX, int cellsZ) => SizeFromCount(cellsX * cellsZ, out int x, out int z) && x == cellsX && z == cellsZ;

        static int[] GroupsFor(int cellsX)
        {
            foreach (var size in Sizes)
                if (size.x == cellsX) return size.groups;
            return Sizes[Sizes.Length - 1].groups;
        }

        // The stalls' groups along X in cells from the middle, without the stages.
        static int IslandHalfX(int[] groups)
        {
            int cells = (groups.Length - 1) * AlleyCells;
            foreach (int g in groups) cells += g * ColumnCells;
            return cells / 2;
        }

        /// <summary>
        /// Solid and unpaintable: this cell lies under the market island. Cell (x, z) of a floor of
        /// <paramref name="cellsX"/> by <paramref name="cellsZ"/>.
        /// </summary>
        public static bool Blocked(int x, int z, int cellsX, int cellsZ)
        {
            // Cells either side of the middle line: -1 and 0 are the two next to it.
            int cz = z - cellsZ / 2;
            if (cz < -IslandHalfCells || cz >= IslandHalfCells) return false;
            int cx = x - cellsX / 2;
            var groups = GroupsFor(cellsX);
            int half = IslandHalfX(groups);
            if (cx < -half - StageCells || cx >= half + StageCells) return false;
            // In an alley?
            int at = -half;
            for (int g = 0; g < groups.Length - 1; g++)
            {
                at += groups[g] * ColumnCells;
                if (cx >= at && cx < at + AlleyCells) return false;
                at += AlleyCells;
            }
            return true;
        }

        /// <summary>
        /// A bare cell's colour: sandstone paving, a darker kerb along the rim, and a rangoli in dusty colours worked
        /// into the stone in each lane and at each end, so that the bare street says what it is.
        /// </summary>
        public static Color32 Bare(int x, int z, int cellsX, int cellsZ)
        {
            Color stone = (x + z) % 2 == 0 ? new Color(0.80f, 0.70f, 0.55f) : new Color(0.75f, 0.65f, 0.50f);
            if (x == 0 || z == 0 || x == cellsX - 1 || z == cellsZ - 1) return (Color)stone * 0.86f;
            int laneZ = (cellsZ / 2 + IslandHalfCells) / 2; // a lane's middle from the centre line
            int quarter = cellsX / 4;
            int endX = (IslandHalfX(GroupsFor(cellsX)) + StageCells + cellsX / 2) / 2; // the open end's middle from the centre
            float best = float.MaxValue, angle = 0f;
            void Near(int mx, int mz)
            {
                float dx = x + 0.5f - (cellsX / 2f + mx), dz = z + 0.5f - (cellsZ / 2f + mz);
                float d = dx * dx + dz * dz;
                if (d >= best) return;
                best = d;
                angle = Mathf.Atan2(dz, dx);
            }
            foreach (int sx in new[] { -1, 1 })
            {
                foreach (int sz in new[] { -1, 1 }) Near(sx * quarter, sz * laneZ);
                Near(sx * endX, 0);
            }
            // The motif fits the narrowest lane: on the smallest floor it is drawn smaller.
            float r = Mathf.Sqrt(best) * Mathf.Max(1f, 5.4f / Mathf.Max(1f, (cellsZ / 2 - IslandHalfCells) * 0.5f));
            Color tint = default;
            bool drawn = true;
            if (r < 1.4f) tint = new Color(0.86f, 0.55f, 0.2f);
            else if (r < 2.6f) tint = new Color(0.72f, 0.36f, 0.42f);
            else if (r < 4.2f && Mathf.Cos(angle * 8f) > 0f) tint = new Color(0.32f, 0.55f, 0.52f);
            else if (r >= 4.2f && r < 5.2f) tint = new Color(0.64f, 0.5f, 0.2f);
            else drawn = false;
            return drawn ? Color.Lerp(stone, tint, 0.5f) : stone;
        }

        /// <summary>
        /// A car's start: half the cars in each lane, facing along it, the two lanes opposite ways round the island,
        /// everyone with a clear road ahead.
        /// </summary>
        public static Pose SpawnPose(Vector3 center, int cellsX, int cellsZ, float cellSize, int rank, int count)
        {
            float halfX = cellsX * cellSize * 0.5f, halfZ = cellsZ * cellSize * 0.5f, island = IslandHalfCells * cellSize;
            int lane = rank % 2, perLane = Mathf.Max(1, (count + 1) / 2), k = rank / 2;
            float side = lane == 0 ? 1f : -1f;
            float x = ((k + 0.5f) / perLane - 0.5f) * 2f * halfX * 0.7f;
            float z = side * (island + (halfZ - island) * 0.5f);
            return new Pose(center + new Vector3(x, 0.6f, z), Quaternion.LookRotation(side > 0f ? Vector3.right : Vector3.left));
        }

        /// <summary>The late afternoon's own screen grade.</summary>
        public static ScreenGrade Grade => new()
        {
            Temperature = 14f, Tint = 4f, Saturation = 16f, Contrast = 8f, Exposure = 0.05f, Vignette = 0.14f,
            Filter = new Color(1.04f, 0.99f, 0.93f),
        };

        // ================= Building it (every machine) =================

        /// <summary>
        /// Everything of the arena but the painted layer: floor slab, island, rim, shell, the street's houses, the town,
        /// the light and the animations. <paramref name="root"/> is the mode's map root.
        /// </summary>
        public static void Build(Transform root, Vector3 center, int cellsX, int cellsZ, float cellSize)
        {
            float halfX = cellsX * cellSize * 0.5f, halfZ = cellsZ * cellSize * 0.5f;
            var rig = root.gameObject.AddComponent<PaintHoliRig>();
            rig.Begin(center, halfX, halfZ);

            // The slab of the street, to under the houses (one top, y = 0: the painted layer lies over it).
            ArenaKit.Box(root, "Floor", center + new Vector3(0f, -3f, 0f), new Vector3((halfX + 16f) * 2f, 6f, (halfZ + 12f) * 2f), Sandstone);

            Island(root, rig, center, cellsX, cellsZ, cellSize);
            Garlands(root, rig, center, cellsX, cellsZ, cellSize);
            Rim(root, center, halfX, halfZ);
            Shell(root, center, halfX, halfZ);
            Street(root, center, halfX, halfZ);
            Town(root, center, halfX, halfZ);
            Kites(root, rig, center, halfZ);

            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            // Late afternoon: a low gold sun down the length of the street, a peach sky and haze, warm ambient light.
            at.AddComponent<Fx.DriftAtmosphere>().Within(600f).ClearToSky()
                .Configure(new Vector3(26f, 62f, 0f), new Color(1f, 0.74f, 0.48f), 1.35f, new Color(0.96f, 0.74f, 0.56f), 0.0032f,
                    new Color(0.98f, 0.73f, 0.52f), new Color(0.78f, 0.64f, 0.62f), new Color(0.95f, 0.74f, 0.56f), new Color(0.5f, 0.38f, 0.3f), 1.05f);
        }

        static GameObject Solid(Transform root, string name, Vector3 world, Vector3 size)
        {
            var go = ArenaKit.Box(root, name, world, size, Color.black);
            go.GetComponent<Renderer>().enabled = false;
            return go;
        }

        static void Island(Transform root, PaintHoliRig rig, Vector3 center, int cellsX, int cellsZ, float cellSize)
        {
            var groups = GroupsFor(cellsX);
            int half = IslandHalfX(groups);
            float depth = IslandHalfCells * cellSize, column = ColumnCells * cellSize, alley = AlleyCells * cellSize, stage = StageCells * cellSize;
            float x = -half * cellSize;
            int stallCount = 0;
            for (int g = 0; g < groups.Length; g++)
            {
                float length = groups[g] * column;
                // The group's collider, with the stage of the end groups: exactly the cells that are blocked.
                float x0 = x - (g == 0 ? stage : 0f), x1 = x + length + (g == groups.Length - 1 ? stage : 0f);
                Solid(root, "IslandSolid", center + new Vector3((x0 + x1) * 0.5f, SolidHeight * 0.5f, 0f), new Vector3(x1 - x0, SolidHeight, depth * 2f));
                // The wall the two rows of stalls stand back to back against.
                ArenaKit.Box(root, "IslandSpine", center + new Vector3(x + length * 0.5f, 2.49f, 0f), new Vector3(length - 0.1f, 5f, 2f), Spine, collider: false);
                for (int c = 0; c < groups[g]; c++)
                {
                    float cx = x + (c + 0.5f) * column;
                    float rowZ = depth - 4f; // the 8 m stall against the island's edge
                    foreach (int row in new[] { 1, -1 })
                    {
                        // Front to the lane: north row +Z, south row -Z. Its 12 x 8 plan fits one column by the row's depth.
                        var turn = row > 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                        string art = (stallCount++ + (row > 0 ? 0 : 1)) % 2 == 0 ? "PaintHoliStall" : "PaintHoliStallB";
                        var stall = ArenaKit.Box(root, "Stall", center + new Vector3(cx, 3.25f - 0.01f, row * rowZ), new Vector3(column, 6.5f, 8f), FestivalColours[stallCount % FestivalColours.Length], turn, false, art);
                        rig.AddPuffSpot(stall.transform.position + new Vector3(0f, -0.6f, row * 3f));
                    }
                }
                x += length + alley;
            }
            // The drum stages at both ends.
            float end = half * cellSize + stage * 0.5f;
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 mid = center + new Vector3(s * end, 0f, 0f);
                ArenaKit.Box(root, "DrumStage", mid + Vector3.up * 0.115f, new Vector3(stage, 0.25f, depth * 2f), new Color(0.59f, 0.19f, 0.16f), collider: false);
                // The barrel across the street, a hide toward each lane.
                var drum = ArenaKit.Box(root, "Drum", mid + Vector3.up * (0.235f + 2.475f), new Vector3(5f, 4.95f, 5f), new Color(0.8f, 0.25f, 0.2f), Quaternion.Euler(0f, 90f, 0f), false, "PaintHoliDrum");
                rig.AddDrum(drum.transform);
                foreach (int r in new[] { 1, -1 })
                {
                    Vector3 urn = mid + new Vector3(0f, 0f, r * (depth - 1.5f));
                    ArenaKit.Cylinder(root, "Urn", urn + Vector3.up * 0.84f, 1.5f, 1.2f, Brass);
                    ArenaKit.Cylinder(root, "UrnPowder", urn + Vector3.up * 1.54f, 1.15f, 0.2f, FestivalColours[(r + 1) / 2 + (s + 1)]);
                }
            }
        }

        // Ropes of marigolds over both lanes, from masts at the stalls' fronts to masts on the rim: they swing, no colliders.
        static void Garlands(Transform root, PaintHoliRig rig, Vector3 center, int cellsX, int cellsZ, float cellSize)
        {
            float halfX = cellsX * cellSize * 0.5f, halfZ = cellsZ * cellSize * 0.5f, depth = IslandHalfCells * cellSize;
            var groups = GroupsFor(cellsX);
            int half = IslandHalfX(groups);
            float inner = depth - 0.3f, outer = halfZ + 0.6f, span = outer - inner, midZ = (inner + outer) * 0.5f;
            float start = -half * cellSize;
            foreach (int g in groups)
            {
                // Masts only at stall fronts, never in an alley: at each group's ends, and in the middle of a long one.
                float length = g * ColumnCells * cellSize;
                var along = length > 40f ? new[] { 1f, length * 0.5f, length - 1f } : new[] { 1f, length - 1f };
                foreach (float a in along)
                foreach (int s in new[] { -1, 1 })
                {
                    float x = start + a;
                    foreach (float z in new[] { inner, outer })
                        Off(ArenaKit.Cylinder(root, "GarlandMast", center + new Vector3(x, (GarlandTop + 0.3f) * 0.5f, s * z), 0.26f, GarlandTop + 0.3f, Pole));
                    // The holder at the rope's ends' height: it turns about the line through the ends, the rope swinging under it.
                    var holder = new GameObject("GarlandSwing").transform;
                    holder.SetParent(root, false);
                    holder.position = center + new Vector3(x, GarlandTop, s * midZ);
                    Off(ArenaKit.Box(holder, "Garland", holder.position + Vector3.down * (GarlandDrop * 0.5f), new Vector3(1f, GarlandDrop, span),
                        FestivalColours[4], collider: false, art: "PaintHoliGarland"));
                    rig.AddGarland(holder);
                }
                start += length + AlleyCells * cellSize;
            }
        }

        static void Rim(Transform root, Vector3 center, float halfX, float halfZ)
        {
            const float thick = 1.2f, art = 1.98f;
            Color colour = new(0.77f, 0.42f, 0.27f);
            // Long sides corner to corner; the short sides between them, laid at exactly their length (the pieces have no end caps).
            foreach (int s in new[] { -1, 1 })
            {
                float zAt = s * (halfZ + thick * 0.5f), xAt = s * (halfX + thick * 0.5f);
                float longRun = halfX * 2f + thick * 2f;
                int n = Mathf.Max(1, Mathf.RoundToInt(longRun / 12f));
                float each = longRun / n;
                for (int k = 0; k < n; k++)
                    ArenaKit.Box(root, "Rim", center + new Vector3((k + 0.5f) * each - longRun * 0.5f, art * 0.5f - 0.01f, zAt), new Vector3(thick, art, each), colour,
                        Quaternion.Euler(0f, 90f, 0f), false, "PaintHoliRim");
                float shortRun = halfZ * 2f;
                n = Mathf.Max(1, Mathf.RoundToInt(shortRun / 12f));
                each = shortRun / n;
                for (int k = 0; k < n; k++)
                    ArenaKit.Box(root, "Rim", center + new Vector3(xAt, art * 0.5f - 0.01f, (k + 0.5f) * each - shortRun * 0.5f), new Vector3(thick, art, each), colour,
                        null, false, "PaintHoliRim");
                // The collider over it all: 2.4 m though the art is low.
                Solid(root, "RimSolid", center + new Vector3(0f, RimCollider * 0.5f, zAt), new Vector3(longRun, RimCollider, thick));
                Solid(root, "RimSolid", center + new Vector3(xAt, RimCollider * 0.5f, 0f), new Vector3(thick, RimCollider, shortRun));
                // A pillar and an urn of powder on each corner.
                foreach (int t in new[] { -1, 1 })
                {
                    Vector3 corner = center + new Vector3(t * (halfX + thick * 0.5f), 0f, s * (halfZ + thick * 0.5f));
                    ArenaKit.Box(root, "RimPillar", corner + Vector3.up * 1.49f, new Vector3(2.4f, 3f, 2.4f), new Color(0.94f, 0.9f, 0.82f));
                    ArenaKit.Cylinder(root, "Urn", corner + Vector3.up * 3.5f, 1.7f, 1f, Brass);
                    ArenaKit.Cylinder(root, "UrnPowder", corner + Vector3.up * 4.1f, 1.3f, 0.2f, FestivalColours[(s + 1) + (t + 1) / 2]);
                }
            }
        }

        static void Shell(Transform root, Vector3 center, float halfX, float halfZ)
        {
            float wide = halfX * 2f + 7f, deep = halfZ * 2f + 7f, offset = 2.4f, mid = ShellHeight * 0.5f - 4f;
            foreach (int s in new[] { -1, 1 })
            {
                Solid(root, "Shell", center + new Vector3(s * (halfX + offset), mid, 0f), new Vector3(2f, ShellHeight, deep));
                Solid(root, "Shell", center + new Vector3(0f, mid, s * (halfZ + offset)), new Vector3(wide, ShellHeight, 2f));
            }
            Solid(root, "Ceiling", center + Vector3.up * (CeilingAt + 0.5f), new Vector3(wide, 1f, deep));
        }

        // The rows of houses behind the rims, and the gates with more houses either side of them. Looks only.
        static void Street(Transform root, Vector3 center, float halfX, float halfZ)
        {
            const float width = 24f, height = 18f, thick = 7f, gap = 1.5f;
            int kind = 0;
            foreach (int s in new[] { -1, 1 })
            {
                // A long row: its fronts to the street.
                var turn = s > 0 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
                int n = Mathf.CeilToInt((halfX + 8f) * 2f / width);
                for (int k = 0; k < n; k++)
                {
                    float x = (k + 0.5f - n * 0.5f) * width;
                    House(root, center + new Vector3(x, height * 0.5f - 0.01f, s * (halfZ + gap + thick * 0.5f)), turn, kind++, width, height, thick);
                }
                // An end: its front (+Z in the model) turned to face back along the street.
                var inward = Quaternion.Euler(0f, s > 0 ? -90f : 90f, 0f);
                var gate = ArenaKit.Box(root, "Gate", center + new Vector3(s * (halfX + gap + GateDepth * 0.5f), 15f - 0.01f, 0f), new Vector3(32f, 30f, GateDepth),
                    new Color(0.85f, 0.8f, 0.7f), inward, false, "PaintHoliGate");
                gate.name = "TempleGate";
                for (float z = 16f + width * 0.5f; z - width * 0.5f < halfZ + gap; z += width)
                    foreach (int t in new[] { -1, 1 })
                        House(root, center + new Vector3(s * (halfX + gap + thick * 0.5f), height * 0.5f - 0.01f, t * z), inward, kind++, width, height, thick);
            }
        }

        static void House(Transform root, Vector3 at, Quaternion turn, int kind, float width, float height, float thick) =>
            ArenaKit.Box(root, "House", at, new Vector3(width, height, thick), kind % 2 == 0 ? new Color(0.77f, 0.42f, 0.27f) : new Color(0.31f, 0.5f, 0.69f),
                turn, false, kind % 2 == 0 ? "PaintHoliHouse" : "PaintHoliHouseB");

        // The town far below and around, under the haze: one ground, roofs rising toward the far distance, temple towers on the skyline.
        static void Town(Transform root, Vector3 center, float halfX, float halfZ)
        {
            const float ground = -36f;
            Off(ArenaKit.Box(root, "TownGround", center + Vector3.up * (ground - 1f), new Vector3(1800f, 2f, 1800f), Dusk, collider: false));
            var random = new System.Random(6511);
            Color[] roofs =
            {
                new(0.77f, 0.42f, 0.27f), new(0.61f, 0.31f, 0.2f), new(0.31f, 0.5f, 0.69f), new(0.94f, 0.9f, 0.82f), new(0.84f, 0.3f, 0.42f), new(0.9f, 0.77f, 0.45f),
            };
            for (int i = 0; i < 32; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f, far = Mathf.Lerp(150f, 520f, (float)random.NextDouble());
                Vector3 p = new(Mathf.Cos(a) * far, 0f, Mathf.Sin(a) * far);
                if (Mathf.Abs(p.x) < halfX + 34f && Mathf.Abs(p.z) < halfZ + 34f) continue;
                float top = Mathf.Lerp(-6f, 22f, Mathf.InverseLerp(150f, 520f, far)) + (float)random.NextDouble() * 12f;
                float tall = top - ground, wide = 18f + (float)random.NextDouble() * 26f, deep = 18f + (float)random.NextDouble() * 26f;
                Off(ArenaKit.Box(root, "TownBlock", center + p + Vector3.up * (ground + tall * 0.5f), new Vector3(wide, tall, deep), roofs[random.Next(roofs.Length)],
                    Quaternion.Euler(0f, (float)random.NextDouble() * 40f - 20f, 0f), false));
            }
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.3f) / 6f * Mathf.PI * 2f, far = 330f + i * 34f;
                Vector3 p = new(Mathf.Cos(a) * far, 0f, Mathf.Sin(a) * far);
                const float tall = 92f;
                Off(ArenaKit.Box(root, "FarGate", center + p + Vector3.up * (ground + tall * 0.5f), new Vector3(48f, tall, 14f), new Color(0.85f, 0.8f, 0.7f),
                    Quaternion.LookRotation(-p.normalized), false, "PaintHoliGate"));
            }
        }

        static void Off(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        // Kites over the rooftops, drifting on the wind.
        static void Kites(Transform root, PaintHoliRig rig, Vector3 center, float halfZ)
        {
            var random = new System.Random(2207);
            for (int i = 0; i < 9; i++)
            {
                Vector3 at = center + new Vector3(Mathf.Lerp(-130f, 130f, (float)random.NextDouble()), 30f + (float)random.NextDouble() * 24f,
                    (i % 2 == 0 ? 1f : -1f) * (halfZ + 14f + (float)random.NextDouble() * 50f));
                var holder = new GameObject("Kite").transform;
                holder.SetParent(root, false);
                holder.position = at;
                var body = ArenaKit.Box(holder, "KiteBody", at, new Vector3(2.2f, 2.2f, 0.06f), FestivalColours[i % FestivalColours.Length], Quaternion.Euler(0f, 0f, 45f), false);
                Off(body);
                var tail = ArenaKit.Box(holder, "KiteTail", at + Vector3.down * 2.4f, new Vector3(0.14f, 2.6f, 0.03f), FestivalColours[(i + 3) % FestivalColours.Length], null, false);
                Off(tail);
                rig.AddKite(holder);
            }
        }

        // ================= The bombs as clouds =================

        /// <summary>
        /// Every machine: a falling bomb becomes a powder cloud: the ball and its cap hidden, soft lumps in its place in
        /// the bomb's own shifting <paramref name="material"/>, trailing powder as it comes down.
        /// </summary>
        public static void DressBomb(Transform bomb, Material material)
        {
            foreach (var r in bomb.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var cloud = new GameObject("PowderCloud").AddComponent<PaintHoliCloud>();
            cloud.transform.SetParent(bomb, false);
            cloud.Begin(material);
        }
    }
}
