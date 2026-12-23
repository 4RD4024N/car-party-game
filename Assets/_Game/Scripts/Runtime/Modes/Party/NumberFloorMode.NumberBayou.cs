using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>"Bataklık Nilüferleri": rafts bobbing on a misty bayou; the water has no collider, so a car through a hole sinks to the fall line.</summary>
    public partial class NumberFloorMode
    {
        // dx, dz (cm), size (cm), yaw (tenths of a degree); made and checked by ArtSource/Maps/_build/NumberBayouLayout.py
        static readonly short[] BayouRaftTable =
        {
            -16,-16,458,2, -17,-5,477,-6, -22,-10,465,8, -11,0,486,7, -16,-7,470,11, -1,11,497,-13, 0,-6,478,3, -13,-6,469,14, -11,-10,472,0, 3,-9,472,-1,
            6,-16,474,8, -10,2,467,-7, -15,-16,495,9, -13,-5,469,-16, -12,-9,479,11, -4,15,474,13, 8,-9,489,-10, 24,-6,500,5, 19,2,469,1, 4,-23,480,5,
            -4,-6,477,-7, -15,5,472,12, 0,3,499,15, 17,-2,473,-10, 7,-16,470,-10, 7,-3,460,-7, -11,-10,472,-16, -7,11,480,0, -6,-4,482,-4, -19,-19,464,12,
            1,14,489,-6, -2,10,485,0, -5,6,476,-3, 12,-6,487,11, 16,-11,471,-6, -5,-13,466,-3, 4,-16,482,-2, 3,6,497,0, 11,-17,473,0, 0,-7,489,2,
            11,18,475,-3, -9,-7,465,4, -5,-1,489,5, -5,-2,481,13, -3,-8,469,15, -10,-15,492,0, -13,9,485,1, -8,-2,469,5, 4,-1,484,-8, 1,11,478,14,
            13,0,463,11, -4,3,478,-2, -18,-14,465,2, -10,12,480,-7, 6,12,502,3, 10,12,483,-8, 7,-6,464,-9, -9,6,475,9, -18,9,474,9, -24,17,469,3,
            -8,2,471,-5, -5,-9,467,9, -12,-1,496,-2, 5,4,483,1, 4,24,476,-17, -5,10,471,9, 3,-2,475,8, -13,-9,469,5, -17,1,489,0, -13,8,469,-11,
            16,-13,471,-11, 6,-3,477,-8, -3,-4,481,0, 13,-11,471,2, 17,8,456,3, 7,7,491,-10, 14,15,495,6, 23,-8,466,-16, 15,-9,469,7, 3,-3,484,-1,
            6,-12,490,12, 11,5,464,-2, -12,13,474,0, -16,-8,498,0, 6,-12,474,15, -2,7,470,10, 5,11,472,-6, 9,-24,465,-11, -10,-17,471,4, -16,-1,490,-10,
            2,-7,496,0, -12,-23,462,0, -19,11,463,9, -17,-13,471,8, -14,-12,480,11, -16,0,486,7, -18,1,487,1, 3,-4,499,1, 6,1,488,-3, -5,-9,471,0,
        };

        const float BayouWater = -0.72f;
        const float BayouFlare = 0.3f;
        const float BayouFlareDrop = 0.18f;

        // moss hooks on the tree models, off the middle of the box bottom (x, y, z; NumberBayou_report.json)
        static readonly Vector3[] BayouCypressHooks = { new(3.22f, 11.74f, 0.45f), new(-2.3f, 13.07f, 3.03f), new(-3.25f, 12.42f, -2.86f), new(1.43f, 14.91f, -3.7f) };
        static readonly Vector3[] BayouLeanHooks = { new(-3.42f, 9.57f, 2.1f), new(3.99f, 10.98f, 0.83f), new(0.05f, 12.16f, -3.2f), new(1.4f, 13.74f, 3.53f) };
        static readonly Vector3[] BayouGiantHooks =
        {
            new(8.22f, 25.81f, 1.47f), new(0.58f, 27.14f, 8.85f), new(-8.39f, 26.49f, 4.71f), new(-8.51f, 27.64f, -4.78f), new(-0.12f, 26.81f, -9.03f),
            new(7.33f, 28.64f, -3.59f), new(3.65f, 33.99f, 5.04f), new(-7.39f, 34.81f, 1.71f), new(0.36f, 34.49f, -6.82f),
        };

        float BayouCellSize(int index) => Floor is RaftFloor rafts ? rafts.Size(index) : Floor.Flat;

        float BayouCellYaw(int index) => (Floor is RaftFloor rafts ? rafts.Yaw(index) : 0f) + (((uint)index * 2654435761u) >> 30) * 90f;

        /// <summary>Squares drifted a little off their places, each its own size; between two rafts a point belongs to the nearer</summary>
        sealed class RaftFloor : SquareFloor
        {
            readonly bool drifted;

            public RaftFloor(int across, float pitch) : base(across, pitch) => drifted = across == 10 && Mathf.Approximately(pitch, 5f);

            public float Size(int index) => drifted ? BayouRaftTable[index * 4 + 2] * 0.01f : Flat;
            public float Yaw(int index) => drifted ? BayouRaftTable[index * 4 + 3] * 0.1f : 0f;

            public override Vector3 Middle(int index) =>
                base.Middle(index) + (drifted ? new Vector3(BayouRaftTable[index * 4] * 0.01f, 0f, BayouRaftTable[index * 4 + 1] * 0.01f) : Vector3.zero);

            public override int At(Vector3 local) => Contains(local) ? Nearest(local) : -1;

            public override int Nearest(Vector3 local)
            {
                int best = base.Nearest(local);
                var (gx, gz) = Spot(best);
                float nearest = float.MaxValue;
                for (int z = Mathf.Max(0, gz - 1); z <= Mathf.Min(Across - 1, gz + 1); z++)
                for (int x = Mathf.Max(0, gx - 1); x <= Mathf.Min(Across - 1, gx + 1); x++)
                {
                    int index = Index(x, z);
                    Vector3 offset = local - Middle(index);
                    float half = Size(index) * 0.5f;
                    float outX = Mathf.Max(0f, Mathf.Abs(offset.x) - half), outZ = Mathf.Max(0f, Mathf.Abs(offset.z) - half);
                    float distance = outX * outX + outZ * outZ;
                    if (distance >= nearest) continue;
                    nearest = distance;
                    best = index;
                }
                return best;
            }
        }

        void BayouScenery()
        {
            var rigObject = new GameObject("BayouRig");
            rigObject.transform.SetParent(root, false);
            rigObject.transform.position = center;
            var rig = rigObject.AddComponent<NumberBayouRig>();
            rig.Init(center, Half, center.y + BayouWater);
            var random = new System.Random(61);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Vector3 Ring(float near, float far)
            {
                float a = R(0f, Mathf.PI * 2f);
                Vector3 dir = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                return center + dir * (R(near, far) / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z)));
            }

            BayouRafts(rig);
            BayouWaterBody();

            Vector3 giantFoot = center + new Vector3(-8f, BayouWater - 1f, Half + 24f);
            float giantYaw = Mathf.Atan2(center.x - giantFoot.x, center.z - giantFoot.z) * Mathf.Rad2Deg;
            Prop("GiantCypress", giantFoot, new Vector3(31.4f, 48f, 29.7f), new Color(0.35f, 0.27f, 0.17f), giantYaw, "NumberBayouGiant");
            var giantTurn = Quaternion.Euler(0f, giantYaw, 0f);
            foreach (var hook in BayouGiantHooks) BayouMoss(rig, giantFoot + giantTurn * hook, R(1f, 1.5f), R(0f, 360f));
            BayouLamp(rig, giantFoot + giantTurn * new Vector3(-0.71f, 19.4f, 8.6f), 30f, 110f);
            // lanterns on the tree house rail posts (deck corners at z = 17.15 in the model)
            foreach (var (x, z) in new[] { (7.68f, 4.43f), (4.43f, 7.68f), (-4.43f, 7.68f), (-7.68f, 4.43f) })
                BayouLantern(rig, giantFoot + giantTurn * new Vector3(x - 0.71f, 17.16f, z - 0.14f), 0f);

            Vector3 shackMiddle = center + new Vector3(Half + 16.7f, 0f, 7f);
            Vector3 shackFoot = shackMiddle + Vector3.up * (BayouWater - 0.5f);
            var shackTurn = Quaternion.Euler(0f, -90f, 0f);
            Prop("Shack", shackFoot, new Vector3(10.1f, 9.4f, 27.4f), new Color(0.37f, 0.29f, 0.21f), -90f, "NumberBayouShack");
            BayouLamp(rig, shackFoot + shackTurn * new Vector3(0f, 4.9f, -4.3f), 22f, 55f);
            foreach (float side in new[] { -1.4f, 1.4f })
                BayouLantern(rig, shackFoot + shackTurn * new Vector3(side, 3.06f, 10.53f), 0f);
            var boat = Prop("Pirogue", shackFoot + shackTurn * new Vector3(4.2f, 0.27f, 6.5f), new Vector3(1.44f, 0.85f, 6.2f), new Color(0.37f, 0.29f, 0.21f), -82f,
                "NumberBayouPirogue");
            rig.AddBobber(boat.transform, 0.05f, 4f, 7f);

            // mooring poles mark the floor edge at dusk; four are lit
            for (int k = 0; k < 8; k++)
            {
                Vector3 dir = Quaternion.Euler(0f, 45f + k * 45f, 0f) * Vector3.forward;
                Vector3 foot = center + dir * ((Half + 2.3f) / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z))) + Vector3.up * (BayouWater - 0.5f);
                Vector3 inward = center - foot;
                inward.y = 0f;
                inward.Normalize();
                float yaw = Mathf.Atan2(-inward.z, inward.x) * Mathf.Rad2Deg;
                Prop("Mooring", foot, new Vector3(2f, 6.66f, 0.58f), new Color(0.37f, 0.29f, 0.21f), yaw, "NumberBayouPost");
                Vector3 hook = foot + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.92f, 6.16f, 0f);
                BayouLantern(rig, hook, 1f);
                if (k % 2 == 0) BayouLamp(rig, hook + Vector3.down * 0.9f, 15f, 16f);
            }

            for (int i = 0; i < 8; i++)
            {
                float k = R(0.9f, 1.5f);
                Vector3 at = Ring(Half + 42f, Half + 110f);
                at.y = center.y + BayouWater - 0.6f;
                Prop("Bank", at, new Vector3(46.3f, 4.9f, 30.5f) * k, new Color(0.22f, 0.25f, 0.18f), R(0f, 360f), "NumberBayouBank");
            }

            // none within reach of a camera behind a car at the edge, none on the set pieces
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

            // flat things on the water never overlap (pads, duckweed)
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

            var flyColours = new[] { new Color(0.75f, 1f, 0.3f), new Color(1f, 0.92f, 0.35f), new Color(0.6f, 1f, 0.45f), new Color(0.85f, 1f, 0.3f) };
            var flyMaterials = new Material[4];
            for (int g = 0; g < 4; g++)
            {
                flyMaterials[g] = Glow(flyColours[g], 1.3f);
                rig.AddPulse(flyMaterials[g], flyColours[g], g * 1.37f);
            }
            for (int i = 0; i < 64; i++)
            {
                Vector3 at = i < 22 ? center + new Vector3(R(-Half, Half), 0f, R(-Half, Half)) : Ring(Half + 1f, Half + 30f);
                at.y = center.y + R(1.4f, i < 22 ? 5.5f : 7f);
                var fly = Prop("Firefly", at, Vector3.one * (0.2f * R(1f, 1.6f)), Color.white, 0f, "NumberBayouFirefly");
                if (!fly.activeSelf) continue;
                NumberBayouRig.Paint(fly, flyMaterials[i % 4]);
                rig.AddFly(fly.transform, fly.transform.position, i);
            }

            for (int i = 0; i < 8; i++)
            {
                var ring = Prop("Ripple", center + Vector3.up * BayouWater, new Vector3(2f, 0.02f, 2f), Color.white, 0f, "NumberBayouRipple");
                if (!ring.activeSelf) continue;
                var material = ArenaKit.Fade(new Color(1f, 0.85f, 0.65f, 0f));
                sceneryMaterials.Add(material);
                NumberBayouRig.Paint(ring, material);
                rig.AddRipple(ring.transform, material);
            }
            var sunAngles = new Vector3(19f, 235f, 0f);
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

            Air(sunAngles, new Color(1f, 0.72f, 0.48f), 1.45f, new Color(0.47f, 0.4f, 0.33f), 0.0085f,
                new Color(0.5f, 0.38f, 0.33f), new Color(0.52f, 0.52f, 0.6f), new Color(0.7f, 0.6f, 0.46f), new Color(0.23f, 0.29f, 0.2f), 1f);
            // the same wood on the trees, the shack and the poles
            var paletteLook = PartyArt.Instance ? PartyArt.Instance.Palette : null;
            if (bayouWood && paletteLook)
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    if (r.sharedMaterial == paletteLook) r.sharedMaterial = bayouWood;
        }

        // an unseen bed a little under the raft's top over its whole grid square: wheels rolled into the water between rafts (it goes with its raft)
        void BayouSeamBed(GameObject cell, int index, float size)
        {
            int x = index % cellsPerSide, z = index / cellsPerSide;
            Vector3 square = center + new Vector3((x + 0.5f) * cellSize - Half, 0f, (z + 0.5f) * cellSize - Half);
            Vector3 local = Quaternion.Inverse(cell.transform.rotation) * (square - cell.transform.position);
            var bed = cell.AddComponent<BoxCollider>();
            // 2 cm under the top; the square and a little over, so turned rafts leave no slit at the corners
            bed.center = new Vector3(local.x / size, 0.5f - BayouBedDepth - 0.05f, local.z / size);
            float across = (cellSize + BayouBedOverlap) / size;
            bed.size = new Vector3(across, 0.1f, across);
        }

        Material bayouWood;
        const float BayouBedDepth = 0.02f, BayouBedOverlap = 0.3f;

        // kinematic rafts; the collider slopes out under the edge so a slow wheel crosses a gap, but a missing raft still swallows a car
        void BayouRafts(NumberBayouRig rig)
        {
            Material planks = null;
            if (PartyArt.Instance && PartyArt.Instance.Palette is { } palette && palette.HasProperty("_BaseColor"))
            {
                // silvered cypress: the palette's red-brown wood stood out of the swamp like new brick
                planks = new Material(palette) { name = "BayouPlanks" };
                planks.SetColor("_BaseColor", new Color(0.86f, 1f, 1.12f));
                sceneryMaterials.Add(planks);
                bayouWood = planks;
            }
            for (int i = 0; i < CellCount; i++)
            {
                var cell = cellObjects[i];
                if (planks) cellRenderers[i].sharedMaterial = cellMaterials[i] = planks;
                Vector3 top = CellCenter(i);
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
                BayouSeamBed(cell, i, size);
                var body = cell.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                var label = cellLabels[i];
                label.transform.position = top + Vector3.up * 0.06f;
                label.characterSize = 0.19f * size / 5f;
                // long swell across the floor, each raft a little off it (whole numbers only)
                int x = i % cellsPerSide, z = i / cellsPerSide;
                double phase = x * 0.11 + z * 0.17 + (((uint)i * 2654435761u) >> 24) / 255.0 * 0.12;
                rig.AddRaft(cell.transform, body, label.transform, top, phase);
            }
        }

        void BayouWaterBody()
        {
            float width = Half * 2f + 460f;
            var water = ArenaKit.Box(root, "Water", center + Vector3.up * (BayouWater - 0.1f), new Vector3(width, 0.2f, width), Color.white, collider: false);
            var material = Glow(new Color(0.1f, 0.2f, 0.16f, 0.95f), 1f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10;
            var renderer = water.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ArenaKit.Box(root, "Bed", center - Vector3.up * 9f, new Vector3(width, 1f, width), new Color(0.1f, 0.1f, 0.07f), collider: false);
        }

        void BayouTree(NumberBayouRig rig, Vector3 flat, float k, float yaw, int seed, bool moss, bool shadows)
        {
            int kind = seed % 10;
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

        void BayouMoss(NumberBayouRig rig, Vector3 hook, float k, float yaw)
        {
            var pivot = new GameObject("MossHook").transform;
            pivot.SetParent(root, false);
            pivot.position = hook;
            var curtain = Prop("Moss", hook - Vector3.up * (5.6f * k), new Vector3(3.12f, 5.6f, 1f) * k, new Color(0.5f, 0.56f, 0.45f), yaw, "NumberBayouMoss");
            curtain.transform.SetParent(pivot, true);
            rig.AddSway(pivot, 3.5f, 0.55f, hook.x * 0.37f + hook.z * 0.21f);
        }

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

        void BayouLilies(NumberBayouRig rig, System.Func<float, float, float> R, System.Func<float, float, Vector3> Ring, System.Func<Vector3, float, bool> clear,
            System.Func<Vector3, float, bool> free)
        {
            float padBase = center.y + BayouWater - 0.01f;
            Vector3 Lily(Vector3 flat, float k, float yaw)
            {
                flat.y = padBase;
                Prop("Lily", flat, new Vector3(3f * k, 0.6f, 3f * k), new Color(0.3f, 0.55f, 0.25f), yaw, "NumberPondLily");
                // the model's second pad (0.82, -0.3, 0.68 across): where a frog sits
                return flat + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.82f * k, 0f, -0.3f * k) + Vector3.up * 0.06f;
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 flat = Ring(Half + 2.5f, Half + 9f);
                float a = R(0f, 360f), yaw = R(0f, 360f), other = R(0f, 360f);
                Vector3 away = flat + Quaternion.Euler(0f, a, 0f) * Vector3.forward * R(4.8f, 6f);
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
