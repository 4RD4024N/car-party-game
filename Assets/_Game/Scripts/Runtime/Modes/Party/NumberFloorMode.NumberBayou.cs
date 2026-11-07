using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// "Bataklık Nilüferleri": rafts afloat on a misty bayou at dusk. The logic stays a 10 x 10 grid, only each raft's
    /// place and size change: a fixed table (ArtSource/Maps/_build/NumberBayouLayout.py works it out and checks it) puts
    /// each within 0.8 m of its grid point at 85-107 % of a cell, never overlapping a neighbour, never more than 1.4 m
    /// from one and never past the floor's square, so <see cref="Half"/> still bounds the floor. The rafts bob ±8 cm on
    /// the shared clock (<see cref="NumberBayouRig"/>), the same on every machine.
    /// The water lies across the rafts' logs and has no collider: a car through a hole sinks to the fall line (fallDepth).
    /// Round about: cypresses standing in the water, moss, the giant cypress with its tree house (north), a stilt shack
    /// and dock (east), lilies and frogs, fireflies, mist, and a low sun in the haze.
    /// </summary>
    public partial class NumberFloorMode
    {
        // dx, dz (cm off the grid point), size (cm), yaw (tenths of a degree off its quarter turn), row by row.
        static readonly short[] BayouRaftTable =
        {
            -33,-33,425,1, -45,-5,475,-9, -77,-28,425,14, -17,1,492,2, -32,-19,442,15, 25,74,426,-21, -8,-8,474,3, -42,-26,425,19, -45,-27,437,0, 22,-33,425,-1,
            24,-30,442,9, -21,-33,434,-15, -31,-43,513,6, -40,-23,427,-21, -57,-23,432,14, -4,37,425,18, 15,-17,482,-8, 43,-29,533,8, 34,40,425,0, 0,-63,487,6,
            -15,42,448,-17, -38,33,446,14, 40,49,469,26, 56,26,427,-17, 49,-74,427,-19, 8,-21,425,-8, -42,-38,436,-23, -23,29,441,0, 30,29,425,-11, -28,-63,425,14,
            -29,68,425,-14, 9,13,485,0, -21,38,436,-3, 51,-18,445,12, 26,-43,425,-10, -33,-40,430,-5, 24,-58,445,-3, 44,-4,477,0, 37,-33,427,0, 2,-31,487,1,
            32,41,435,-3, -27,-23,425,4, -47,16,500,3, -49,-49,452,21, 17,-59,442,22, -1,-58,489,0, -27,18,439,4, -42,-39,429,8, 33,44,467,-16, 14,59,444,27,
            14,-15,425,12, -37,16,444,-3, -55,-12,425,1, -40,15,425,-8, 42,45,511,0, 39,47,457,-13, 19,-33,433,-9, -36,16,425,14, -67,26,442,12, -64,49,430,5,
            -29,37,425,-10, 4,-36,425,11, -16,-6,510,0, 28,-11,499,2, 20,67,442,-25, -25,49,425,14, 16,25,425,13, -43,-44,425,6, -26,-3,473,-1, -29,31,425,-17,
            40,-22,425,-12, -9,-28,442,-14, -36,-22,443,1, 33,-38,426,3, 58,28,425,4, 26,21,483,-9, 39,56,512,7, 67,-35,429,-25, 28,-42,425,10, 0,4,491,-1,
            51,-16,508,19, 34,37,425,0, -29,45,432,0, -46,18,451,0, 27,-23,438,21, -19,16,426,14, 35,49,429,-13, 23,-57,425,-15, -34,-67,430,5, -47,34,425,-16,
            -1,-1,489,0, -36,-29,425,0, -55,29,425,12, -38,-32,425,12, -42,-41,450,18, -50,-6,497,8, -53,11,469,0, 11,-2,496,0, 8,5,480,-2, -26,-24,432,0,
        };

        const float BayouWater = -0.72f;      // the water's top, off the rafts' tops: across their logs
        const float BayouFlare = 0.3f;        // m the raft's collider slopes out below its edge
        const float BayouFlareDrop = 0.18f;

        // Moss hooks on the tree models, off the middle of their box's bottom (x, height, z; NumberBayou_report.json).
        static readonly Vector3[] BayouCypressHooks = { new(3.22f, 11.74f, 0.45f), new(-2.3f, 13.07f, 3.03f), new(-3.25f, 12.42f, -2.86f), new(1.43f, 14.91f, -3.7f) };
        static readonly Vector3[] BayouLeanHooks = { new(-3.42f, 9.57f, 2.1f), new(3.99f, 10.98f, 0.83f), new(0.05f, 12.16f, -3.2f), new(1.4f, 13.74f, 3.53f) };
        static readonly Vector3[] BayouGiantHooks =
        {
            new(8.22f, 25.81f, 1.47f), new(0.58f, 27.14f, 8.85f), new(-8.39f, 26.49f, 4.71f), new(-8.51f, 27.64f, -4.78f), new(-0.12f, 26.81f, -9.03f),
            new(7.33f, 28.64f, -3.59f), new(3.65f, 33.99f, 5.04f), new(-7.39f, 34.81f, 1.71f), new(0.36f, 34.49f, -6.82f),
        };

        bool BayouGridFits => cellsPerSide == 10 && Mathf.Approximately(cellSize, 5f);

        Vector3 BayouCellPosition(int x, int z)
        {
            Vector3 grid = center + new Vector3((x + 0.5f) * cellSize - Half, 0f, (z + 0.5f) * cellSize - Half);
            if (!BayouGridFits) return grid;
            int row = (z * cellsPerSide + x) * 4;
            return grid + new Vector3(BayouRaftTable[row] * 0.01f, 0f, BayouRaftTable[row + 1] * 0.01f);
        }

        Vector3 BayouCellCenter(int index) => BayouCellPosition(index % cellsPerSide, index / cellsPerSide);

        float BayouCellSize(int index) => BayouGridFits ? BayouRaftTable[index * 4 + 2] * 0.01f : cellSize - 0.08f;

        // Off its quarter turn (the planks run either way), a touch askew.
        float BayouCellYaw(int index) => (BayouGridFits ? BayouRaftTable[index * 4 + 3] * 0.1f : 0f) + (((uint)index * 2654435761u) >> 30) * 90f;

        /// <summary>The raft under (or nearest) a place: the raft's own square, not the grid's.</summary>
        int BayouCellAt(Vector3 position)
        {
            Vector3 local = position - center;
            int gx = Mathf.Clamp(Mathf.FloorToInt((local.x + Half) / cellSize), 0, cellsPerSide - 1);
            int gz = Mathf.Clamp(Mathf.FloorToInt((local.z + Half) / cellSize), 0, cellsPerSide - 1);
            int best = gz * cellsPerSide + gx;
            float nearest = float.MaxValue;
            for (int z = Mathf.Max(0, gz - 1); z <= Mathf.Min(cellsPerSide - 1, gz + 1); z++)
            for (int x = Mathf.Max(0, gx - 1); x <= Mathf.Min(cellsPerSide - 1, gx + 1); x++)
            {
                int index = z * cellsPerSide + x;
                Vector3 offset = position - BayouCellPosition(x, z);
                float half = BayouCellSize(index) * 0.5f;
                float outX = Mathf.Max(0f, Mathf.Abs(offset.x) - half), outZ = Mathf.Max(0f, Mathf.Abs(offset.z) - half);
                float distance = outX * outX + outZ * outZ;
                if (distance < nearest)
                {
                    nearest = distance;
                    best = index;
                }
            }
            return best;
        }

        /// <summary>The whole setting, called in the lake's place: takes the cells as BuildFloor made them and sets them adrift.</summary>
        void BayouScenery()
        {
            var rigObject = new GameObject("BayouRig");
            rigObject.transform.SetParent(root, false);
            rigObject.transform.position = center;
            var rig = rigObject.AddComponent<NumberBayouRig>();
            rig.Init(center, Half, center.y + BayouWater);
            var random = new System.Random(61);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            // A place on a square ring round the floor, this far from the middle along the nearer axis.
            Vector3 Ring(float near, float far)
            {
                float a = R(0f, Mathf.PI * 2f);
                Vector3 dir = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                return center + dir * (R(near, far) / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z)));
            }

            BayouRafts(rig);
            BayouWaterBody();

            // The set pieces: the giant to the north, the shack and dock to the east, both turned to the floor.
            Vector3 giantFoot = center + new Vector3(-8f, BayouWater - 1f, Half + 24f);
            float giantYaw = Mathf.Atan2(center.x - giantFoot.x, center.z - giantFoot.z) * Mathf.Rad2Deg;
            Prop("GiantCypress", giantFoot, new Vector3(31.4f, 48f, 29.7f), new Color(0.35f, 0.27f, 0.17f), giantYaw, "NumberBayouGiant");
            var giantTurn = Quaternion.Euler(0f, giantYaw, 0f);
            foreach (var hook in BayouGiantHooks) BayouMoss(rig, giantFoot + giantTurn * hook, R(1f, 1.5f), R(0f, 360f));
            BayouLamp(rig, giantFoot + giantTurn * new Vector3(-0.71f, 19.4f, 8.6f), 30f, 110f);
            // Lanterns standing on the tree house's rail posts (the deck's corners in the model, at z = 17.15).
            foreach (var (x, z) in new[] { (7.68f, 4.43f), (4.43f, 7.68f), (-4.43f, 7.68f), (-7.68f, 4.43f) })
                BayouLantern(rig, giantFoot + giantTurn * new Vector3(x - 0.71f, 17.16f, z - 0.14f), 0f);

            Vector3 shackMiddle = center + new Vector3(Half + 16.7f, 0f, 7f);
            Vector3 shackFoot = shackMiddle + Vector3.up * (BayouWater - 0.5f);
            var shackTurn = Quaternion.Euler(0f, -90f, 0f);
            Prop("Shack", shackFoot, new Vector3(10.1f, 9.4f, 27.4f), new Color(0.37f, 0.29f, 0.21f), -90f, "NumberBayouShack");
            BayouLamp(rig, shackFoot + shackTurn * new Vector3(0f, 4.9f, -4.3f), 22f, 55f);
            foreach (float side in new[] { -1.4f, 1.4f })
                BayouLantern(rig, shackFoot + shackTurn * new Vector3(side, 3.06f, 10.53f), 0f); // on the dock's last tall posts
            var boat = Prop("Pirogue", shackFoot + shackTurn * new Vector3(4.2f, 0.27f, 6.5f), new Vector3(1.44f, 0.85f, 6.2f), new Color(0.37f, 0.29f, 0.21f), -82f,
                "NumberBayouPirogue");
            rig.AddBobber(boat.transform, 0.05f, 4f, 7f);

            // Mooring poles round the floor: its edge can be read at dusk. Each arm reaches in over the water; four light it.
            for (int k = 0; k < 8; k++)
            {
                Vector3 dir = Quaternion.Euler(0f, 45f + k * 45f, 0f) * Vector3.forward;
                Vector3 foot = center + dir * ((Half + 2.3f) / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z))) + Vector3.up * (BayouWater - 0.5f);
                Vector3 inward = center - foot;
                inward.y = 0f;
                inward.Normalize();
                float yaw = Mathf.Atan2(-inward.z, inward.x) * Mathf.Rad2Deg; // the arm is the model's +X
                Prop("Mooring", foot, new Vector3(2f, 6.66f, 0.58f), new Color(0.37f, 0.29f, 0.21f), yaw, "NumberBayouPost");
                Vector3 hook = foot + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.92f, 6.16f, 0f);
                BayouLantern(rig, hook, 1f);
                if (k % 2 == 0) BayouLamp(rig, hook + Vector3.down * 0.9f, 15f, 16f);
            }

            // Low islands far out.
            for (int i = 0; i < 8; i++)
            {
                float k = R(0.9f, 1.5f);
                Vector3 at = Ring(Half + 42f, Half + 110f);
                at.y = center.y + BayouWater - 0.6f;
                Prop("Bank", at, new Vector3(46.3f, 4.9f, 30.5f) * k, new Color(0.22f, 0.25f, 0.18f), R(0f, 360f), "NumberBayouBank");
            }

            // The cypresses: a close ring with swaying moss, a thicker wood behind, silhouettes in the haze. None within
            // reach of a camera behind a car at the floor's edge, none on the set pieces.
            bool Clear(Vector3 at, float needed)
            {
                Vector3 toGiant = at - giantFoot, toShack = at - shackMiddle;
                toGiant.y = toShack.y = 0f;
                return toGiant.magnitude > 19f + needed && (Mathf.Abs(toShack.x) > 15f + needed || Mathf.Abs(toShack.z) > 7f + needed);
            }
            void Trees(int count, float near, float far, float smallest, float biggest, bool moss, bool shadows)
            {
                for (int i = 0; i < count; i++)
                {
                    Vector3 at = Ring(near, far);
                    for (int tries = 0; tries < 6 && !Clear(at, 3f); tries++) at = Ring(near, far);
                    if (Clear(at, 3f)) BayouTree(rig, at, R(smallest, biggest), R(0f, 360f), i, moss, shadows);
                }
            }
            Trees(18, Half + 12f, Half + 26f, 0.85f, 1.2f, true, true);
            Trees(26, Half + 28f, Half + 72f, 1f, 1.4f, false, true);
            Trees(26, Half + 74f, Half + 165f, 1.2f, 1.7f, false, false);

            // In the shallows: knees, reeds, sunk logs.
            for (int i = 0; i < 16; i++)
            {
                Vector3 at = Ring(Half + 3.5f, Half + 13f);
                if (!Clear(at, 0f)) continue;
                at.y = center.y + BayouWater - 0.7f;
                Prop("Knees", at, new Vector3(3.9f, 2f, 3.9f) * R(0.8f, 1.3f), new Color(0.35f, 0.27f, 0.17f), R(0f, 360f), "NumberBayouKnees");
            }
            for (int i = 0; i < 14; i++)
            {
                Vector3 at = Ring(Half + 3f, Half + 12f);
                if (!Clear(at, 0f)) continue;
                at.y = center.y + BayouWater - 0.1f;
                Prop("Reeds", at, new Vector3(4f, 3f, 4f) * R(0.8f, 1.2f), new Color(0.3f, 0.5f, 0.25f), R(0f, 360f), "NumberPondReeds");
            }
            for (int i = 0; i < 5; i++)
            {
                Vector3 at = Ring(Half + 8f, Half + 24f);
                if (!Clear(at, 2f)) continue;
                at.y = center.y + BayouWater - 0.8f;
                Prop("SunkLog", at, new Vector3(14.3f, 2.24f, 3.7f), new Color(0.35f, 0.27f, 0.17f), R(0f, 360f), "NumberBayouLog");
            }

            // What lies flat on the water never overlaps another such thing: lily pads and duckweed all lie within a few cm.
            var flats = new List<(Vector3 at, float radius)>();
            bool Free(Vector3 at, float radius)
            {
                foreach (var (other, reach) in flats)
                    if (new Vector2(at.x - other.x, at.z - other.z).magnitude < radius + reach) return false;
                flats.Add((at, radius));
                return true;
            }
            BayouLilies(rig, R, Ring, Clear, Free);
            for (int i = 0; i < 24; i++)
            {
                float k = R(0.7f, 1.6f);
                Vector3 at = i < 6 ? center + new Vector3(R(-Half, Half), 0f, R(-Half, Half)) : Ring(Half + 4f, Half + 40f);
                if (!Free(at, 7.5f * k)) continue;
                at.y = center.y + BayouWater + 0.015f;
                Prop("Duckweed", at, new Vector3(12f * k, 0.12f, 9f * k), new Color(0.34f, 0.6f, 0.25f), R(0f, 360f), "NumberBayouWeed");
            }

            // Fireflies, some over the floor, most round it, in four groups that pulse apart.
            var flyColours = new[] { new Color(0.75f, 1f, 0.3f), new Color(1f, 0.92f, 0.35f), new Color(0.6f, 1f, 0.45f), new Color(0.85f, 1f, 0.3f) };
            var flyMaterials = new Material[4];
            for (int g = 0; g < 4; g++)
            {
                flyMaterials[g] = Glow(flyColours[g], 3f);
                rig.AddPulse(flyMaterials[g], flyColours[g], g * 1.37f);
            }
            for (int i = 0; i < 64; i++)
            {
                Vector3 at = i < 22 ? center + new Vector3(R(-Half, Half), 0f, R(-Half, Half)) : Ring(Half + 1f, Half + 30f);
                at.y = center.y + R(1.4f, i < 22 ? 5.5f : 7f);
                var fly = Prop("Firefly", at, Vector3.one * (0.3f * R(1f, 1.6f)), Color.white, 0f, "NumberBayouFirefly");
                if (!fly.activeSelf) continue;
                NumberBayouRig.Paint(fly, flyMaterials[i % 4]);
                rig.AddFly(fly.transform, fly.transform.position, i);
            }

            // Ripples, and the low sun far off in the haze with its path on the water.
            for (int i = 0; i < 8; i++)
            {
                var ring = Prop("Ripple", center + Vector3.up * BayouWater, new Vector3(2f, 0.02f, 2f), Color.white, 0f, "NumberBayouRipple");
                if (!ring.activeSelf) continue;
                var material = ArenaKit.Fade(new Color(1f, 0.85f, 0.65f, 0f));
                sceneryMaterials.Add(material);
                NumberBayouRig.Paint(ring, material);
                rig.AddRipple(ring.transform, material);
            }
            var sunAngles = new Vector3(13f, 235f, 0f);
            Vector3 toSun = -(Quaternion.Euler(sunAngles) * Vector3.forward);
            var sun = ArenaKit.Cylinder(root, "DuskSun", center + toSun * 135f, 44f, 0.2f, Color.white);
            sun.transform.rotation = Quaternion.FromToRotation(Vector3.up, -toSun);
            var sunRenderer = sun.GetComponent<Renderer>();
            sunRenderer.sharedMaterial = Glow(new Color(1f, 0.55f, 0.3f), 3f);
            sunRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Vector3 flatSun = new Vector3(toSun.x, 0f, toSun.z).normalized;
            var path = ArenaKit.Box(root, "SunPath", center + flatSun * (Half + 125f) + Vector3.up * (BayouWater + 0.16f), new Vector3(30f, 0.01f, 220f), Color.white,
                Quaternion.LookRotation(flatSun), collider: false);
            var pathRenderer = path.GetComponent<Renderer>();
            pathRenderer.sharedMaterial = Glow(new Color(1f, 0.58f, 0.34f, 0.14f), 1.2f);
            pathRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            rig.Finish();

            // Dusk: a low orange sun, a mauve haze thick enough to swallow the far trees, still enough light to read by.
            Air(sunAngles, new Color(1f, 0.64f, 0.4f), 1.15f, new Color(0.5f, 0.4f, 0.37f), 0.0095f,
                new Color(0.46f, 0.35f, 0.36f), new Color(0.42f, 0.36f, 0.47f), new Color(0.64f, 0.48f, 0.4f), new Color(0.18f, 0.19f, 0.13f), 1f);
        }

        // The cells as rafts: moved, sized and turned to the table, each with a kinematic body (they bob under the cars) and
        // a collider that slopes out a little under its edge, so a slow front wheel over a gap is carried onto the next raft
        // and does not catch on its side. Only a little: the hole a missing raft leaves still swallows a car.
        void BayouRafts(NumberBayouRig rig)
        {
            for (int i = 0; i < CellCount; i++)
            {
                var cell = cellObjects[i];
                Vector3 top = BayouCellCenter(i);
                float size = BayouCellSize(i);
                cell.transform.SetPositionAndRotation(top - Vector3.up * 0.5f, Quaternion.Euler(0f, BayouCellYaw(i), 0f));
                cell.transform.localScale = new Vector3(size, 1f, size);
                var box = cell.GetComponent<BoxCollider>();
                if (box) box.enabled = false;
                var hull = cell.AddComponent<MeshCollider>();
                var mesh = NumberBayouRig.RaftHull(BayouFlare / size, BayouFlareDrop);
                rig.Own(mesh);
                hull.convex = true;
                hull.sharedMesh = mesh;
                var body = cell.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                var label = cellLabels[i];
                label.transform.position = top + Vector3.up * 0.06f;
                label.characterSize = 0.19f * size / 5f;
                // A long swell across the floor (neighbours close in height), each raft a little off it. Whole numbers only.
                int x = i % cellsPerSide, z = i / cellsPerSide;
                double phase = x * 0.11 + z * 0.17 + (((uint)i * 2654435761u) >> 24) / 255.0 * 0.12;
                rig.AddRaft(cell.transform, body, label.transform, top, phase);
            }
        }

        void BayouWaterBody()
        {
            float width = Half * 2f + 460f;
            var water = ArenaKit.Box(root, "Water", center + Vector3.up * (BayouWater - 0.1f), new Vector3(width, 0.2f, width), Color.white, collider: false);
            var material = Glow(new Color(0.2f, 0.22f, 0.17f, 0.95f), 1f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10; // under every other see-through thing
            var renderer = water.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ArenaKit.Box(root, "Bed", center - Vector3.up * 9f, new Vector3(width, 1f, width), new Color(0.1f, 0.1f, 0.07f), collider: false);
        }

        void BayouTree(NumberBayouRig rig, Vector3 flat, float k, float yaw, int seed, bool moss, bool shadows)
        {
            int kind = seed % 10; // 6 straight, 3 leaning, 1 dead
            string key = kind < 6 ? "NumberBayouCypress" : kind < 9 ? "NumberBayouCypressLean" : "NumberBayouSnag";
            Vector3 size = (kind < 6 ? new Vector3(12.7f, 23.7f, 12.9f) : kind < 9 ? new Vector3(13.7f, 20.3f, 12.7f) : new Vector3(7f, 15.5f, 6.4f)) * k;
            Vector3 foot = new(flat.x, center.y + BayouWater - 0.6f * k, flat.z);
            var tree = Prop("Cypress", foot, size, new Color(0.2f, 0.3f, 0.18f), yaw, key);
            if (!shadows)
                foreach (var r in tree.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!moss || kind == 9) return;
            var hooks = kind < 6 ? BayouCypressHooks : BayouLeanHooks;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            for (int h = seed % 2; h < hooks.Length; h += 2)
                BayouMoss(rig, foot + turn * (hooks[h] * k), 0.7f + 0.1f * (seed % 5), yaw + 40f * h);
        }

        // A curtain of moss hanging from a hook, swaying about it.
        void BayouMoss(NumberBayouRig rig, Vector3 hook, float k, float yaw)
        {
            var pivot = new GameObject("MossHook").transform;
            pivot.SetParent(root, false);
            pivot.position = hook;
            var curtain = Prop("Moss", hook - Vector3.up * (5.6f * k), new Vector3(3.12f, 5.6f, 1f) * k, new Color(0.5f, 0.56f, 0.45f), yaw, "NumberBayouMoss");
            curtain.transform.SetParent(pivot, true);
            rig.AddSway(pivot, 3.5f, 0.55f, hook.x * 0.37f + hook.z * 0.21f);
        }

        // A lit lantern hung from a hook (swing > 0) or standing on a post (swing 0: its bottom at the place).
        void BayouLantern(NumberBayouRig rig, Vector3 at, float swing)
        {
            bool hung = swing > 0f;
            Vector3 hook = hung ? at : at + Vector3.up * 1.2f;
            var pivot = new GameObject("LanternHook").transform;
            pivot.SetParent(root, false);
            pivot.position = hook;
            var cage = Prop("Lantern", hook - Vector3.up * 1.2f, new Vector3(0.67f, 1.2f, 0.67f), new Color(0.16f, 0.16f, 0.18f), 0f, "NumberBayouLantern");
            cage.transform.SetParent(pivot, true);
            if (!cage.activeSelf) return;
            var core = ArenaKit.Box(root, "LanternFlame", hook - Vector3.up * 0.8f, new Vector3(0.3f, 0.46f, 0.3f), Color.white, collider: false);
            core.transform.SetParent(pivot, true);
            var flame = new Color(1f, 0.72f, 0.32f);
            var material = Glow(flame, 3.2f);
            var renderer = core.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rig.AddFlicker(material, flame, 3.2f, hook.x + hook.z * 1.7f);
            if (hung) rig.AddSway(pivot, 4f * swing, 0.8f, hook.x * 0.53f + hook.z * 0.31f);
        }

        void BayouLamp(NumberBayouRig rig, Vector3 at, float range, float intensity)
        {
            var lamp = new GameObject("BayouLamp").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.position = at;
            lamp.type = LightType.Point;
            lamp.range = range;
            lamp.intensity = intensity;
            lamp.color = new Color(1f, 0.72f, 0.38f);
            lamp.shadows = LightShadows.None;
            rig.AddLamp(lamp, intensity, at.x + at.z);
        }

        // Lily pads round the floor, frogs on some; four frogs hop to a pad of their own and back.
        void BayouLilies(NumberBayouRig rig, System.Func<float, float, float> R, System.Func<float, float, Vector3> Ring, System.Func<Vector3, float, bool> clear,
            System.Func<Vector3, float, bool> free)
        {
            float padBase = center.y + BayouWater - 0.01f; // the pads' tops a few cm clear of the water's plane
            Vector3 Lily(Vector3 flat, float k, float yaw)
            {
                flat.y = padBase;
                Prop("Lily", flat, new Vector3(3f * k, 0.6f, 3f * k), new Color(0.3f, 0.55f, 0.25f), yaw, "NumberPondLily");
                // The model's second pad (at 0.82, -0.3 in it, 0.68 across): where a frog sits, just on its top.
                return flat + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.82f * k, 0f, -0.3f * k) + Vector3.up * 0.06f;
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 flat = Ring(Half + 2.5f, Half + 9f);
                float a = R(0f, 360f), yaw = R(0f, 360f), other = R(0f, 360f);
                Vector3 away = flat + Quaternion.Euler(0f, a, 0f) * Vector3.forward * R(4.8f, 6f);
                // Never out over the rafts.
                if (Mathf.Max(Mathf.Abs(away.x - center.x), Mathf.Abs(away.z - center.z)) < Half + 2.5f) away = flat + (flat - away);
                if (!clear(flat, 0f) || !clear(away, 0f) || !free(flat, 2.5f) || !free(away, 2.3f)) continue;
                Vector3 seat = Lily(flat, 1.2f, yaw), seat2 = Lily(away, 1.1f, other);
                var frog = Prop("Frog", seat, new Vector3(0.9f, 0.72f, 0.9f), new Color(0.35f, 0.6f, 0.25f), a, "NumberPondFrog");
                if (frog.activeSelf) rig.AddFrog(frog.transform, seat, seat2, 50 + i);
            }
            for (int i = 0; i < 44; i++)
            {
                Vector3 flat = Ring(Half + 2.2f, Half + 14f);
                float k = R(0.8f, 1.35f), yaw = R(0f, 360f);
                if (!clear(flat, 0f) || !free(flat, 2.1f * k)) continue;
                Vector3 seat = Lily(flat, k, yaw);
                if (i % 3 != 0) continue;
                var frog = Prop("Frog", seat, new Vector3(0.85f, 0.68f, 0.85f), new Color(0.35f, 0.6f, 0.25f), R(0f, 360f), "NumberPondFrog");
                if (frog.activeSelf) rig.AddFrog(frog.transform, seat, seat, i);
            }
        }
    }
}
