using System;
using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// <b>Tuz Gölü</b> (the minefield's fourth map), built in code on every machine alike: a white salt lake at noon, flat
    /// cracked crust to the hazy hills, the course an S between walls of salt blocks. Heaps of salt and flamingos on the
    /// crust round it, heat shimmering over it. Where a mine blows the crust is gone (the mud under it shows, the mode's
    /// crater) and the flamingos nearby take off (<see cref="MineSaltRig"/>).
    /// <para>
    /// Layers over the floor mesh, whose top is y = 0 (the mode's height field, flat here, mud-coloured): the crust squares
    /// +0.02..+0.05, the aprons and lines +0.06, the tyre tracks <see cref="TrailLift"/>. Outside the floor mesh: the solid
    /// lake at -0.06, its larger crust plates -0.04..-0.01.
    /// </para>
    /// The layout is <see cref="MineSaltField"/>'s; the mode asks it for the rest.
    /// </summary>
    public sealed class MineSaltArena
    {
        /// <summary>How far over the floor the tyre tracks lie: above the crust (the strip's 3.5 cm is under it).</summary>
        public const float TrailLift = 0.07f;
        /// <summary>The mud under the crust, the mud at a crater's bottom (tints on the mode's sand material).</summary>
        public static readonly Color Mud = new(0.62f, 0.56f, 0.52f), MudDeep = new(0.62f, 0.56f, 0.5f);
        /// <summary>Tyre tracks on white crust: darker and stronger than on sand.</summary>
        public static readonly Color TrailColour = new(0.24f, 0.2f, 0.18f, 0.72f);
        /// <summary>The dust wheels throw up: salt.</summary>
        public static readonly Color DustColour = new(0.96f, 0.94f, 0.9f, 1f);

        const float TileHeight = 0.03f, TileBase = 0.02f, LakeTop = -0.06f, PlateBase = -0.04f;
        const float WallHalfDepth = 2.5f, WallTop = 2.6f, WallThick = 2f, WallGuard = 8f;
        const float LakeHalf = 1400f, BeltDepth = 200f;
        const int WallRibsPerSign = 5;

        static readonly Color SaltWhite = new(0.941f, 0.925f, 0.878f);   // #F0ECE0
        static readonly Color Apron = new(0.722f, 0.71f, 0.678f);        // #B8B5AD
        static readonly Color SignYellow = new(0.9f, 0.75f, 0.1f);
        static readonly Color StartRose = new(0.839f, 0.298f, 0.42f);    // #D64C6B

        public MineSaltField Field { get; } = new();

        readonly Transform root;
        readonly GameObject[] tiles = new GameObject[MineSaltField.Columns * MineSaltField.Rows];
        readonly HashSet<int> craters = new();
        MineSaltRig rig;

        public MineSaltArena(Transform root)
        {
            this.root = root;
            Field.CellState = i => PartyModeNet.Instance ? PartyModeNet.Instance.Cell(i) : (byte)0;
            Lake();
            Crust();
            Walls();
            Gates();
            Marks();
            Dressing();
            Atmosphere();
            rig = root.gameObject.AddComponent<MineSaltRig>();
            rig.Build(root);
        }

        // ================= The mode tells it =================

        /// <summary>
        /// Every machine, when squares have changed for blown or back: the crust gone round each new crater, the flamingos
        /// up; all of it back when the squares are reset for a new round.
        /// </summary>
        public void OnCells(byte[] shown, byte blownState, Func<int, Vector3> minePosition, Func<int, float> craterRadius)
        {
            bool cleared = false;
            foreach (int i in craters)
                if (shown[i] != blownState) cleared = true;
            if (cleared)
            {
                craters.Clear();
                foreach (var tile in tiles)
                    if (tile && !tile.activeSelf) tile.SetActive(true);
            }
            for (int i = 0; i < shown.Length; i++)
            {
                if (shown[i] != blownState || !craters.Add(i)) continue;
                Vector3 mine = minePosition(i);
                BreakCrust(mine, craterRadius(i));
                // After a reset the old craters come back one by one: only a new blast startles anyone.
                if (!cleared && rig) rig.Startle(mine);
            }
        }

        void BreakCrust(Vector3 mine, float radius)
        {
            float reach = radius * 1.1f + 2.5f;
            for (int i = 0; i < tiles.Length; i++)
            {
                if (!tiles[i] || !tiles[i].activeSelf) continue;
                Vector3 at = tiles[i].transform.position;
                float dx = at.x - mine.x, dz = at.z - mine.z;
                if (dx * dx + dz * dz < reach * reach) tiles[i].SetActive(false);
            }
        }

        // ================= The ground =================

        GameObject Solid(string name, Vector3 world, Vector3 size)
        {
            var go = ArenaKit.Box(root, name, world, size, Color.black);
            go.GetComponent<Renderer>().enabled = false;
            go.AddComponent<CameraPassThrough>();
            return go;
        }

        void LakeBox(float x0, float x1, float z0, float z1)
        {
            ArenaKit.Box(root, "Lake", MineSaltField.World((x0 + x1) * 0.5f, (z0 + z1) * 0.5f, LakeTop - 0.5f), new Vector3(x1 - x0, 1f, z1 - z0), SaltWhite);
        }

        // Solid salt everywhere the floor mesh has no quads: strips along the grid's rows in it, four big boxes round it.
        void Lake()
        {
            float halfX = MineSaltField.Columns * MineSaltField.CellSize * 0.5f, halfZ = MineSaltField.Rows * MineSaltField.CellSize * 0.5f;
            LakeBox(-LakeHalf, -halfX, -LakeHalf, LakeHalf);
            LakeBox(halfX, LakeHalf, -LakeHalf, LakeHalf);
            LakeBox(-halfX, halfX, -LakeHalf, -halfZ);
            LakeBox(-halfX, halfX, halfZ, LakeHalf);
            for (int r = 0; r < MineSaltField.Rows; r++)
            {
                int runStart = -1;
                for (int c = 0; c <= MineSaltField.Columns; c++)
                {
                    bool off = c < MineSaltField.Columns && !Field.IsFloor(r * MineSaltField.Columns + c);
                    if (off && runStart < 0) runStart = c;
                    if (off || runStart < 0) continue;
                    float x0 = runStart * MineSaltField.CellSize - halfX, x1 = c * MineSaltField.CellSize - halfX;
                    float z0 = r * MineSaltField.CellSize - halfZ;
                    LakeBox(x0, x1, z0, z0 + MineSaltField.CellSize);
                    runStart = -1;
                }
            }
        }

        // A crust square at scale (5 m x scale), its middle at local (x, z), its top the layer's.
        GameObject Tile(int seed, float x, float z, float baseY, float scale)
        {
            string key = (seed & 1) == 0 ? "MineSaltCell" : "MineSaltCellB";
            var tile = ArenaKit.Model(root, key);
            if (!tile) return null;
            tile.transform.SetPositionAndRotation(MineSaltField.World(x, z, baseY + TileHeight * 0.5f), Quaternion.Euler(0f, 90f * ((seed >> 1) & 3), 0f));
            if (scale != 1f) tile.transform.localScale = new Vector3(scale, 1f, scale);
            return tile;
        }

        static int Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 2654435761u ^ (uint)b * 40503u;
                h ^= h >> 13;
                h *= 2246822519u;
                h ^= h >> 16;
                return (int)(h & 0x7fffffff);
            }
        }

        // The crust: a square on every floor cell (cracks a car can read), larger plates beyond, larger still round the grid.
        void Crust()
        {
            float halfX = MineSaltField.Columns * MineSaltField.CellSize * 0.5f, halfZ = MineSaltField.Rows * MineSaltField.CellSize * 0.5f;
            for (int i = 0; i < tiles.Length; i++)
                if (Field.IsFloor(i))
                    tiles[i] = Tile(Hash(i, 3), MineSaltField.CellMiddleX(i), MineSaltField.CellMiddleZ(i), TileBase, 1f);

            // 20 m plates on the grid's blocks wholly off the floor.
            for (int bz = 0; bz + 4 <= MineSaltField.Rows; bz += 4)
            {
                for (int bx = 0; bx + 4 <= MineSaltField.Columns; bx += 4)
                {
                    bool clear = true;
                    for (int r = bz; r < bz + 4 && clear; r++)
                        for (int c = bx; c < bx + 4 && clear; c++)
                            clear = !Field.IsFloor(r * MineSaltField.Columns + c);
                    if (!clear) continue;
                    Tile(Hash(bx, bz), (bx + 2) * MineSaltField.CellSize - halfX, (bz + 2) * MineSaltField.CellSize - halfZ, PlateBase, 4f);
                }
            }

            // 40 m plates round the grid; past them the plain lake fades into the haze.
            const float Plate = 40f;
            int nx = Mathf.CeilToInt(BeltDepth / Plate);
            int spanX = Mathf.RoundToInt(halfX * 2f / Plate), spanZ = Mathf.RoundToInt(halfZ * 2f / Plate);
            for (int ix = -nx; ix < spanX + nx; ix++)
            {
                for (int iz = -nx; iz < spanZ + nx; iz++)
                {
                    if (ix >= 0 && ix < spanX && iz >= 0 && iz < spanZ) continue;
                    float x = -halfX + (ix + 0.5f) * Plate, z = -halfZ + (iz + 0.5f) * Plate;
                    // Only the 160 x 280 grid is a whole number of 40 m plates: no plate crosses into it.
                    Tile(Hash(ix + 1000, iz + 2000), x, z, PlateBase, 8f);
                }
            }
        }

        // ================= The walls =================

        void WallPiece(Vector3 world, Vector3 along, float length)
        {
            var go = ArenaKit.Box(root, "SaltWall", world + Vector3.up * ((WallTop - WallHalfDepth) * 0.5f), new Vector3(WallThick, WallTop + WallHalfDepth, length),
                SaltWhite, Quaternion.LookRotation(along), art: "MineSaltWall");
            // Over the blocks, unseen: a car thrown up stays in; the camera takes no notice of it.
            var guard = Solid("WallGuard", world + Vector3.up * (WallTop + WallGuard * 0.5f), new Vector3(WallThick, WallGuard, length));
            guard.transform.rotation = go.transform.rotation;
        }

        void StraightWall(float x0, float z0, float x1, float z1)
        {
            float length = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
            int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 10f));
            float piece = length / pieces;
            Vector3 along = new Vector3(x1 - x0, 0f, z1 - z0).normalized;
            for (int i = 0; i < pieces; i++)
            {
                float t = (i + 0.5f) / pieces;
                WallPiece(MineSaltField.World(Mathf.Lerp(x0, x1, t), Mathf.Lerp(z0, z1, t)), along, piece);
            }
        }

        // A curved wall in straight blocks, each touching the circle of its middle; long enough that the outer corners meet.
        void CurvedWall(float cz, float radius, float fromAngle, float toAngle, bool signs)
        {
            float span = Mathf.Abs(toAngle - fromAngle);
            int pieces = Mathf.Max(3, Mathf.RoundToInt(span * radius / 10f));
            float step = (toAngle - fromAngle) / pieces;
            float length = 2f * (radius + WallThick * 0.5f) * Mathf.Tan(Mathf.Abs(step) * 0.5f);
            for (int i = 0; i < pieces; i++)
            {
                float a = fromAngle + (i + 0.5f) * step;
                float x = radius * Mathf.Cos(a), z = cz + radius * Mathf.Sin(a);
                WallPiece(MineSaltField.World(x, z), new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)), length);
                if (signs && i % WallRibsPerSign == 2)
                {
                    // On the wall's top, its face to the course (the curve's middle).
                    ArenaKit.Box(root, "MineSign", MineSaltField.World(x, z, WallTop + 1.2f), new Vector3(1.4f, 3f, 0.2f), SignYellow,
                        Quaternion.LookRotation(new Vector3(-Mathf.Cos(a), 0f, -Mathf.Sin(a))), collider: false, art: "MineSign");
                }
            }
        }

        void Walls()
        {
            const float R = MineSaltField.Radius, Half = MineSaltField.HalfWidth, Mid = Half + WallThick * 0.5f, Pi = Mathf.PI;
            float startX = -MineSaltField.RunIn - MineSaltField.StartApron, endX = MineSaltField.RunIn + MineSaltField.FinishApron;
            // The start's two sides; the first bend's inside and outside, round (0, -R), east half.
            StraightWall(startX, -2f * R + Mid, 0f, -2f * R + Mid);
            StraightWall(startX, -2f * R - Mid, 0f, -2f * R - Mid);
            CurvedWall(-R, R - Mid, -Pi * 0.5f, Pi * 0.5f, false);
            CurvedWall(-R, R + Mid, -Pi * 0.5f, Pi * 0.5f, true);
            // The second bend's, round (0, R), west half; the finish's two sides.
            CurvedWall(R, R - Mid, Pi * 1.5f, Pi * 0.5f, false);
            CurvedWall(R, R + Mid, Pi * 1.5f, Pi * 0.5f, true);
            StraightWall(0f, 2f * R - Mid, endX, 2f * R - Mid);
            StraightWall(0f, 2f * R + Mid, endX, 2f * R + Mid);
            // The ends.
            StraightWall(startX - WallThick * 0.5f, -2f * R - Mid - WallThick * 0.5f, startX - WallThick * 0.5f, -2f * R + Mid + WallThick * 0.5f);
            StraightWall(endX + WallThick * 0.5f, 2f * R - Mid - WallThick * 0.5f, endX + WallThick * 0.5f, 2f * R + Mid + WallThick * 0.5f);

            // The invisible shell round all of it, and a lid.
            float halfX = MineSaltField.Columns * MineSaltField.CellSize * 0.5f + 8f, halfZ = MineSaltField.Rows * MineSaltField.CellSize * 0.5f + 8f;
            Solid("Shell", MineSaltField.World(-halfX - 1f, 0f, 6f), new Vector3(2f, 12f, halfZ * 2f + 4f));
            Solid("Shell", MineSaltField.World(halfX + 1f, 0f, 6f), new Vector3(2f, 12f, halfZ * 2f + 4f));
            Solid("Shell", MineSaltField.World(0f, -halfZ - 1f, 6f), new Vector3(halfX * 2f + 4f, 12f, 2f));
            Solid("Shell", MineSaltField.World(0f, halfZ + 1f, 6f), new Vector3(halfX * 2f + 4f, 12f, 2f));
            Solid("Lid", MineSaltField.World(0f, 0f, 26f), new Vector3(halfX * 2f + 4f, 2f, halfZ * 2f + 4f));
        }

        // ================= The start and the finish =================

        void Gates()
        {
            const float R = MineSaltField.Radius, Run = MineSaltField.RunIn;
            var across = Quaternion.Euler(0f, 90f, 0f); // the part's width (X) across a track that runs along x
            ArenaKit.Box(root, "StartGate", MineSaltField.World(-Run, -2f * R, 4.49f), new Vector3(48f, 8.98f, 2.4f), SaltWhite, across, collider: false, art: "MineSaltGateStart");
            ArenaKit.Box(root, "FinishGate", MineSaltField.World(Run, 2f * R, 4.49f), new Vector3(48f, 8.98f, 2.4f), SaltWhite, across, collider: false, art: "MineSaltGateFinish");
        }

        void Marks()
        {
            const float R = MineSaltField.Radius, Half = MineSaltField.HalfWidth, Run = MineSaltField.RunIn, Y = 0.06f;
            var flat = new FlatMarks();
            flat.Add(Apron, MineSaltField.World(-Run - MineSaltField.StartApron * 0.5f, -2f * R, Y), MineSaltField.StartApron, Half * 2f);
            flat.Add(Apron, MineSaltField.World(Run + MineSaltField.FinishApron * 0.5f, 2f * R, Y), MineSaltField.FinishApron, Half * 2f);
            flat.Add(StartRose, MineSaltField.World(-Run + 0.6f, -2f * R, Y), 1.2f, Half * 2f);
            const float Check = 2.5f;
            int squares = Mathf.RoundToInt(Half * 2f / Check);
            for (int k = 0; k < squares; k++)
                for (int row = 0; row < 2; row++)
                    flat.Add((k + row) % 2 == 0 ? Color.white : Color.black,
                        MineSaltField.World(Run - (row + 0.5f) * Check, 2f * R - Half + (k + 0.5f) * Check, Y), Check, Check);
            flat.Build(root);
        }

        // ================= What stands on the crust =================

        void Dressing()
        {
            // Heaps of harvested salt, in the bends' middles and off the course: no colliders, out of reach behind the walls.
            (float x, float z, float size, float yaw)[] heaps =
            {
                (12f, -72f, 1f, 30f), (-42f, -60f, 1.2f, 110f), (-12f, 72f, 1f, 200f), (44f, 58f, 1.3f, 75f),
                (118f, -40f, 1.5f, 160f), (-120f, -120f, 1.4f, 20f), (-125f, 70f, 1.6f, 250f), (120f, 90f, 1.3f, 320f), (90f, 170f, 1.5f, 60f),
                (-100f, 170f, 1.2f, 140f), (160f, -120f, 1.8f, 10f), (-170f, 10f, 1.7f, 280f),
            };
            foreach (var (x, z, size, yaw) in heaps)
            {
                float height = 6f * size;
                ArenaKit.Box(root, "SaltHeap", MineSaltField.World(x, z, height * 0.5f - 0.1f), new Vector3(16f * size, height, 12f * size), SaltWhite,
                    Quaternion.Euler(0f, yaw, 0f), collider: false, art: "MineSaltMound");
            }
            // The far shore, seen through the haze.
            var hills = ArenaKit.Model(root, "MineSaltFarHills");
            if (hills) hills.transform.position = MineSaltField.World(0f, 0f, 34.5f);
        }

        void Atmosphere()
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = MineSaltField.Center;
            // White-hot noon: the sun almost overhead, a pale sky, the air itself bright, little shadow side.
            at.AddComponent<DriftAtmosphere>().Within(1200f).ClearToSky().Configure(
                new Vector3(72f, -35f, 0f), new Color(1f, 0.97f, 0.9f), 1.3f,
                new Color(0.93f, 0.93f, 0.89f), 0.0016f, new Color(0.84f, 0.9f, 0.95f),
                new Color(0.82f, 0.88f, 1f), new Color(1f, 0.97f, 0.92f), new Color(0.98f, 0.93f, 0.88f), 1.05f);
        }
    }
}
