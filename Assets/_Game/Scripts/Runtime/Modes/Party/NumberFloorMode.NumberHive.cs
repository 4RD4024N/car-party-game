using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>
    /// Arı Kovanı: the ten by ten floor as a honeycomb inside a giant hive. Each row is half a cell along from the last,
    /// and the cells are real hexagons (flats across X, points along Z) of about the same area as the other maps' 5 m
    /// squares, so they tile with no holes. The neighbours the bots' route search knows, (x±1, z) and (x, z±1), all share
    /// an edge in this layout, so the route search works here unchanged.
    /// Round about: a hexagonal chamber of wax comb, a dome, combs hanging from it (the set piece), a glowing honey pool
    /// 10 m down, bees and a slow queen, honey dripping (see <see cref="NumberHiveRig"/>).
    /// Edge: a drop. A car over the edge meets the invisible chamber wall at the worst and falls to the honey.
    /// </summary>
    public partial class NumberFloorMode
    {
        const int HiveArena = 3;

        // A cell from flat to flat, with its share of the seam, and from row to row: a true honeycomb of this width.
        const float HiveCellWide = 5.4f;
        const float HiveRowStep = HiveCellWide * 0.8660254f;
        const float HiveSeam = 0.08f;
        const float HivePoolDrop = 10f;
        /// <summary>The kill plane here: just under the honey's top, so a car goes out as it goes in.</summary>
        const float HiveKillDepth = HivePoolDrop + 0.2f;
        const float HiveWallFace = 62f, HiveWallFoot = -13f;

        static Mesh hiveHexMesh;
        Material hiveHoney;

        bool IsHive => Arena == HiveArena;

        /// <summary>The fading colour of this map's cells: honey, not the plain tile's white.</summary>
        static readonly Color HiveFadeColor = new(1f, 0.72f, 0.2f);

        /// <summary>From the middle to the furthest cell side, along X (the widest way); Z is shorter and stays within it.</summary>
        float HiveHalf => (cellsPerSide * 0.5f + 0.25f) * HiveCellWide;

        // Odd rows a quarter cell one way, even rows a quarter the other: half a cell between rows, the floor still centred.
        Vector3 HiveCellPosition(int x, int z)
        {
            float shift = (z % 2 == 0 ? -0.25f : 0.25f) * HiveCellWide;
            return center + new Vector3((x - (cellsPerSide - 1) * 0.5f) * HiveCellWide + shift, 0f, (z - (cellsPerSide - 1) * 0.5f) * HiveRowStep);
        }

        // The cell whose hexagon holds the point, which is the nearest centre; only the two rows either side can have it.
        int HiveCellAt(Vector3 position)
        {
            Vector3 local = position - center;
            float row = local.z / HiveRowStep + (cellsPerSide - 1) * 0.5f;
            int low = Mathf.Clamp(Mathf.FloorToInt(row), 0, cellsPerSide - 1), high = Mathf.Min(low + 1, cellsPerSide - 1);
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int z = low; z <= high; z++)
            {
                float shift = (z % 2 == 0 ? -0.25f : 0.25f) * HiveCellWide;
                int x = Mathf.Clamp(Mathf.RoundToInt((local.x - shift) / HiveCellWide + (cellsPerSide - 1) * 0.5f), 0, cellsPerSide - 1);
                Vector3 toCell = HiveCellPosition(x, z) - position;
                float distance = toCell.x * toCell.x + toCell.z * toCell.z;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = z * cellsPerSide + x;
            }
            return best;
        }

        void Hive()
        {
            HiveCells();
            var rig = root.gameObject.AddComponent<NumberHiveRig>();
            rig.Begin(center, center.y - HivePoolDrop);
            HiveChamber();
            HiveCombs(rig);
            HivePool(rig);
            HiveDrips(rig);
            HiveBees(rig);

            // Warm light from everywhere, the honey's from below. The dome and walls throw no shadow (see Backdrop), so the
            // sun can stand for the glow overhead.
            Air(new Vector3(58f, 25f, 0f), new Color(1f, 0.78f, 0.42f), 1.15f, new Color(0.42f, 0.25f, 0.07f), 0.008f,
                new Color(0.2f, 0.11f, 0.03f), new Color(0.62f, 0.42f, 0.18f), new Color(0.72f, 0.48f, 0.18f), new Color(0.85f, 0.52f, 0.12f), 1.05f);
            HiveLight(new Vector3(0f, -6f, 0f), new Color(1f, 0.6f, 0.15f), 70f, 500f);
            HiveLight(new Vector3(36f, -5f, 30f), new Color(1f, 0.55f, 0.12f), 55f, 320f);
            HiveLight(new Vector3(-36f, -5f, -30f), new Color(1f, 0.55f, 0.12f), 55f, 320f);
        }

        void HiveLight(Vector3 offset, Color colour, float range, float intensity)
        {
            var light = new GameObject("HiveLight").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.position = center + offset;
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = colour;
            light.shadows = LightShadows.None;
        }

        // The floor's boxes as hexagons: stretched to a hexagon's box, each with a hexagonal collider in place of the box's,
        // so the corners a car stands on are the corners it sees. Top still at the floor's height.
        void HiveCells()
        {
            float flat = HiveCellWide - HiveSeam, along = flat * 1.1547005f;
            var mesh = HiveHexMesh();
            foreach (var cell in cellObjects)
            {
                cell.transform.localScale = new Vector3(flat, 1f, along);
                var box = cell.GetComponent<BoxCollider>();
                if (box)
                {
#if UNITY_EDITOR
                    if (!Application.isPlaying) DestroyImmediate(box);
                    else
#endif
                    Destroy(box);
                }
                var collider = cell.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                collider.convex = true;
            }
        }

        // A hexagonal prism inside the unit cube the cell's box is made of (points along Z, flats across X).
        static Mesh HiveHexMesh()
        {
            if (hiveHexMesh) return hiveHexMesh;
            var ring = new[]
            {
                new Vector3(0f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.25f), new Vector3(0.5f, 0f, -0.25f),
                new Vector3(0f, 0f, -0.5f), new Vector3(-0.5f, 0f, -0.25f), new Vector3(-0.5f, 0f, 0.25f),
            };
            var vertices = new Vector3[12];
            for (int i = 0; i < 6; i++)
            {
                vertices[i] = ring[i] + Vector3.up * 0.5f;
                vertices[i + 6] = ring[i] - Vector3.up * 0.5f;
            }
            var triangles = new List<int>();
            for (int i = 1; i < 5; i++)
            {
                triangles.AddRange(new[] { 0, i, i + 1 }); // top: clockwise from above
                triangles.AddRange(new[] { 6, 6 + i + 1, 6 + i }); // bottom
            }
            for (int i = 0; i < 6; i++)
            {
                int j = (i + 1) % 6;
                triangles.AddRange(new[] { i, i + 6, j + 6, i, j + 6, j });
            }
            hiveHexMesh = new Mesh { name = "NumberHiveHex", vertices = vertices, triangles = triangles.ToArray() };
            hiveHexMesh.RecalculateBounds();
            hiveHexMesh.RecalculateNormals();
            return hiveHexMesh;
        }

        // Shows only: no shadow from it. A dome over the whole map must not put the floor in the dark.
        GameObject Backdrop(string name, Vector3 offset, Vector3 size, float yaw, string art)
        {
            var go = Prop(name, center + offset, size, new Color(0.7f, 0.5f, 0.15f), yaw, art);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        void HiveChamber()
        {
            // Six sides of two panels each (a regular hexagon 62 m to its flats has sides of 71.6 m), the comb's rim plane on
            // the hexagon; a panel's face looks to its -X, so its +X is outward.
            Vector3 panel = new(1.756f, 60f, 35.8f);
            float wallHeight = panel.y;
            for (int side = 0; side < 6; side++)
            {
                float yaw = side * 60f;
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 outward = turn * Vector3.right, along = turn * Vector3.forward;
                for (int part = 0; part < 2; part++)
                {
                    float offset = part == 0 ? -panel.z * 0.5f : panel.z * 0.5f;
                    // The panel's box runs from 0.056 m in front of the rim plane to 1.7 m behind it.
                    Vector3 at = outward * (HiveWallFace + panel.x * 0.5f - 0.056f) + along * offset + Vector3.up * HiveWallFoot;
                    Backdrop("HiveWall", at, panel, yaw, (side + part) % 2 == 0 ? "NumberHiveWall" : "NumberHiveWallB");
                }
                // A car launched off the floor stops here and drops to the honey, rather than leaving through the wax.
                var stop = ArenaKit.Box(root, "HiveWallStop", center + outward * (HiveWallFace + 2f) + Vector3.up * (HiveWallFoot + wallHeight * 0.5f),
                    new Vector3(4f, wallHeight, 76f), Color.white, turn);
                stop.GetComponent<Renderer>().enabled = false;
            }
            // The dome starts just under the walls' top and behind their rim plane; its flats are on X, like the walls'.
            Backdrop("HiveDome", new Vector3(0f, HiveWallFoot + wallHeight - 0.2f, 0f), new Vector3(126.4f, 31f, 145.954f), 0f, "NumberHiveDome");
            // Columns of old wax out of the honey beyond the floor's edge: looks only, so nothing can come to rest on them.
            Vector3 column = new(8.66f, 10.4f, 10f);
            for (int k = 0; k < 6; k++)
            {
                Vector3 dir = Quaternion.Euler(0f, k * 60f, 0f) * Vector3.forward;
                Backdrop("HivePillar", dir * 44f + Vector3.up * HiveWallFoot, column, k * 37f, "NumberHivePillar");
            }
        }

        void HiveCombs(NumberHiveRig rig)
        {
            hiveHoney = Glow(new Color(1f, 0.62f, 0.12f), 1.4f);
            hiveHoney.renderQueue = (int)RenderQueue.Transparent + 1;
            // Comb sheets hanging in rows, as a real hive's do, all above the height a car or a camera reaches; each runs on
            // up through the dome. The strand of honey hanging from each tip swells and thins.
            void Comb(Vector3 at, Vector3 size, float yaw, float strand)
            {
                Backdrop("HiveComb", at, size, yaw, "NumberHiveComb");
                var hang = Backdrop("HiveStrand", at, new Vector3(0.6f, strand, 0.6f), 0f, "NumberHiveDrip");
                ArenaKit.Look(hang).sharedMaterial = hiveHoney;
                rig.AddStrand(hang.transform, center + at, strand);
            }
            Comb(new Vector3(0f, 16f, 0f), new Vector3(30f, 64f, 3f), 0f, 6f);
            Comb(new Vector3(0f, 22f, 24f), new Vector3(24f, 54f, 3f), 0f, 7f);
            Comb(new Vector3(0f, 22f, -24f), new Vector3(24f, 54f, 3f), 0f, 5f);
            for (int k = 0; k < 6; k++)
            {
                float yaw = k * 60f;
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Comb(dir * 52f + Vector3.up * 10f, new Vector3(26f, 54f, 3f), yaw, 4f + k % 3);
            }
        }

        void HivePool(NumberHiveRig rig)
        {
            // Its facets in honey colours from the palette, lit from within: unlit, a little past full. Drawn before the
            // other see-through things (a fading cell over it, a ripple on it), whatever the distance sorting says.
            Vector3 size = new(132f, 0.5f, 152.42f);
            var pool = Backdrop("HiveHoneyPool", new Vector3(0f, -HivePoolDrop - size.y, 0f), size, 0f, "NumberHiveHoneyPool");
            var palette = PartyArt.Instance ? PartyArt.Instance.Palette : null;
            Texture map = palette ? palette.HasProperty("_BaseMap") ? palette.GetTexture("_BaseMap") : palette.mainTexture : null;
            Color tint = map ? new Color(1.2f, 1.08f, 0.92f) : new Color(1.25f, 0.72f, 0.16f);
            var material = Glow(tint, 1f);
            if (map) material.SetTexture("_BaseMap", map);
            material.renderQueue = (int)RenderQueue.Transparent - 1;
            ArenaKit.Look(pool).sharedMaterial = material;
            rig.SetPool(material, tint);

            // Rings on the honey where a drop or a car goes in. Each has a rung of its own above the surface, so two
            // overlapping never share a plane.
            for (int i = 0; i < NumberHiveRig.Ripples; i++)
            {
                var ring = Backdrop("HiveRipple", new Vector3(0f, -HivePoolDrop + 0.05f + i * 0.02f, 0f), new Vector3(2f, 0.03f, 2f), 0f, "NumberHiveRipple");
                var look = Glow(new Color(1f, 0.85f, 0.45f), 1.5f);
                look.renderQueue = (int)RenderQueue.Transparent + 1;
                ArenaKit.Look(ring).sharedMaterial = look;
                rig.AddRipple(ring.transform, look);
            }
        }

        void HiveDrips(NumberHiveRig rig)
        {
            // All beyond the floor's corners (37 m from the middle): the drops fall to the honey in plain sight, never
            // through a cell. Under the outer combs' tips, and off the walls here and there.
            Vector3 size = new Vector3(0.88f, 2.2f, 0.88f) * 0.75f;
            var random = new System.Random(41);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            void Drop(Vector3 from)
            {
                var drop = Backdrop("HiveDrip", from, size, 0f, "NumberHiveDrip");
                ArenaKit.Look(drop).sharedMaterial = hiveHoney;
                rig.AddDrop(drop.transform, center + from, R(0f, 4f), R(1.5f, 5f));
            }
            for (int k = 0; k < 6; k++)
                Drop(Quaternion.Euler(0f, k * 60f, 0f) * Vector3.forward * 52f + Vector3.up * 5f);
            for (int i = 0; i < 10; i++)
                Drop(Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward * R(47f, 58f) + Vector3.up * R(12f, 34f));
        }

        void HiveBees(NumberHiveRig rig)
        {
            // Under the combs (their tips are at 16 m and up over the floor) and above the cars; within 42 m of the middle,
            // short of the outer combs. Looks only.
            var random = new System.Random(77);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int i = 0; i < 16; i++)
            {
                float speed = R(0.18f, 0.42f) * (i % 2 == 0 ? 1f : -1f);
                rig.AddBee(HiveBee(1f), R(10f, 38f), R(5f, 12.5f), speed, R(0f, 6.3f), R(0.5f, 1.5f), 60f);
            }
            // The queen, three times the size, on a slow round of her own.
            rig.AddBee(HiveBee(3f), 30f, 9.5f, 0.1f, 1f, 0.8f, 26f);
        }

        NumberHiveRig.BeeParts HiveBee(float scale)
        {
            var pivot = new GameObject("HiveBee").transform;
            pivot.SetParent(root, false);
            pivot.position = center + Vector3.up * 8f;
            pivot.localScale = Vector3.one * scale;
            var body = Backdrop("Body", Vector3.zero, new Vector3(2.047f, 1.288f, 3.036f), 0f, "NumberHiveBee");
            body.transform.SetParent(pivot, false);
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;
            Transform Wing(float side)
            {
                var hinge = new GameObject("Hinge").transform;
                hinge.SetParent(pivot, false);
                hinge.localPosition = new Vector3(side * 0.28f, 0.42f, 0.22f);
                var wing = Backdrop("Wing", Vector3.zero, new Vector3(1.55f, 0.04f, 0.64f), 0f, "NumberHiveBeeWing");
                wing.transform.SetParent(hinge, false);
                wing.transform.localPosition = Vector3.right * 0.775f; // the wing's own +X runs out from its root
                wing.transform.localRotation = Quaternion.identity;
                return hinge;
            }
            return new NumberHiveRig.BeeParts { Pivot = pivot, Right = Wing(1f), Left = Wing(-1f) };
        }
    }
}
