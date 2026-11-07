using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    // Everything around the road: gates, canes that hold it up, the giant hose, the lawn, flowers, fence, house, air.
    public sealed partial class StuntGardenTrack
    {
        const float LawnBelowLowest = 20f; // below where the mode's kill plane can reach (at most 18.6 under the lowest road)
        const float HoseRadius = 7f;
        const float LawnMargin = 230f;

        Vector3 potCentre;
        float lawnY;
        Vector3 boundsMin, boundsMax;
        readonly List<Vector2> groundTaken = new();

        void Dress(Frame[] rideA, Frame[] rideB, Frame[] coil, Frame[] bend, int leafFrom, int slalomFrom, int snailsFrom)
        {
            lawnY = track.LowestY - LawnBelowLowest;
            boundsMin = Vector3.one * float.MaxValue;
            boundsMax = Vector3.one * float.MinValue;
            foreach (var q in line)
            {
                boundsMin = Vector3.Min(boundsMin, q);
                boundsMax = Vector3.Max(boundsMax, q);
            }
            Gates();
            Canes();
            Lawn();
            Vector3 tap = FenceAndHouse();
            Hoses(tap, rideA, rideB, coil, bend);
            LeafDress(leafFrom);
            Pot();
            SlalomFlowers(slalomFrom);
            SetPieces(snailsFrom);
            Scatter();
            Air();
        }

        // ================= On the road =================

        void Gates()
        {
            var checkpoints = track.Checkpoints;
            var gateColor = new Color(0.15f, 0.92f, 1f);
            var accentColor = new Color(1f, 0.85f, 0.2f);
            var start = checkpoints[0];
            Vector3 sPos = start.position - Vector3.up * 0.6f + (start.rotation * Vector3.forward) * 28f;
            Vector3 sRight = start.rotation * Vector3.right;
            for (int side = -1; side <= 1; side += 2)
                ArenaKit.Box(root, "StartPost", sPos + sRight * (side * (HalfWidth + 1.2f)) + Vector3.up * 3f,
                    new Vector3(0.7f, 6f, 0.7f), gateColor, start.rotation, collider: false, art: "StuntStartPost");
            ArenaKit.Box(root, "StartBanner", sPos + Vector3.up * 6.2f, new Vector3(HalfWidth * 2f + 3.1f, 1f, 0.4f),
                accentColor, start.rotation, collider: false, art: "StuntStartBanner");
            ArenaKit.Box(root, "StartLine", sPos + Vector3.up * 0.03f, new Vector3(HalfWidth * 2f - 0.2f, 0.04f, 0.7f),
                Color.white, start.rotation, collider: false);

            for (int c = 1; c < checkpoints.Count - 1; c++)
            {
                var cp = checkpoints[c];
                Vector3 cpPos = cp.position - Vector3.up * 0.6f;
                Vector3 cpRight = cp.rotation * Vector3.right;
                for (int side = -1; side <= 1; side += 2)
                    ArenaKit.Box(root, $"CheckpointCane_{c}", cpPos + cpRight * (side * (HalfWidth + 1.05f)) + Vector3.up * 1.8f,
                        new Vector3(1.33f, 5.6f, 1.21f), Hex(0xB8A56A), cp.rotation, collider: false, art: "StuntGardenCane");
                ArenaKit.Box(root, $"CheckpointLine_{c}", cpPos + Vector3.up * 0.03f, new Vector3(HalfWidth * 2f - 0.4f, 0.04f, 0.55f),
                    Hex(0xFAD940), cp.rotation, collider: false);
            }

            // The finish, as on the other tracks.
            var colour = new Color(0.1f, 0.1f, 0.12f);
            Vector3 p = position;
            var turn = Quaternion.LookRotation(heading);
            for (int side = -1; side <= 1; side += 2)
                ArenaKit.Box(root, "FinishPost", p + Right * (side * (HalfWidth + 1.2f)) + Vector3.up * 3f, new Vector3(0.8f, 6f, 0.8f), colour, turn, art: "StuntFinishPost");
            ArenaKit.Box(root, "FinishBanner", p + Vector3.up * 6.2f, new Vector3(HalfWidth * 2f + 3.2f, 1.2f, 0.4f), Color.white, turn, collider: false, art: "StuntFinishBanner");
            for (int i = -5; i <= 5; i++)
                ArenaKit.Box(root, "Chequer", p + Right * (i * 1.1f) + Vector3.up * 0.03f, new Vector3(1.096f, 0.04f, 1.1f), i % 2 == 0 ? Color.white : colour, turn, collider: false);
        }

        /// <summary>
        /// What holds the road up: bamboo canes from under the flat road down into the lawn, none where other road is
        /// underneath, none under loops and wall rides.
        /// </summary>
        void Canes()
        {
            var bamboo = Hex(0xB8A56A);
            var joint = Hex(0x8E7F4C);
            var twine = Hex(0xDBB85C);
            float groundY = track.LowestY - LawnBelowLowest;
            float since = 16f;
            for (int i = 1; i < line.Count; i++)
            {
                Vector3 p = line[i];
                since += Vector3.Distance(p, line[i - 1]);
                if (since < 30f || lineUp[i].y < 0.97f) continue;
                if (RoadBelow(i)) continue;
                since = 0f;
                Vector3 under = p - Vector3.up * (Thickness + 0.05f);
                float height = under.y - groundY + 0.5f;
                var cane = ArenaKit.Cylinder(root, "Cane", under + Vector3.down * (height * 0.5f + 0.1f), 1.5f, height - 0.2f, bamboo); // its top inside the cap
                cane.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ArenaKit.Box(root, "CaneCap", under + Vector3.down * 0.4f, new Vector3(3.2f, 0.8f, 2.2f), joint,
                    Quaternion.LookRotation(Flat(line[i] - line[i - 1])), collider: false);
                ArenaKit.Box(root, "CaneTwine", under + Vector3.down * 2.4f, new Vector3(1.7f, 0.5f, 1.7f), twine, collider: false)
                    .GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        bool RoadBelow(int index)
        {
            Vector3 p = line[index];
            for (int j = 0; j < line.Count; j += 3)
            {
                if (Mathf.Abs(j - index) < 30) continue;
                Vector3 q = line[j];
                if (q.y >= p.y - 0.5f) continue;
                float dx = q.x - p.x, dz = q.z - p.z;
                if (dx * dx + dz * dz < 9.5f * 9.5f) return true;
            }
            return false;
        }

        // ================= The giant hose =================

        void Hoses(Vector3 tap, Frame[] rideA, Frame[] rideB, Frame[] coil, Frame[] bend)
        {
            float groundCentre = lawnY + HoseRadius * 0.72f;

            // One hose from the tap on the house, along the lawn, up under the first wall, on under the second, down to
            // the lawn and away.
            var main = new List<Vector3>();
            Vector3 tapDir = Vector3.back;
            main.Add(tap - tapDir * 3f);
            Vector3 a0 = RideCentre(rideA[0]);
            Vector3 aDir = Flat(rideA[0].f);
            Vector3 lawnA = new(a0.x - aDir.x * 75f, groundCentre, a0.z - aDir.z * 75f);
            Vector3 tapDown = new(tap.x, groundCentre, tap.z - 70f);
            Cubic(main, tap, tap + tapDir * 30f, tapDown - tapDir * 30f, tapDown, 6);
            Cubic(main, tapDown, tapDown + tapDir * 180f, lawnA - aDir * 110f, lawnA, 40);
            Cubic(main, lawnA, lawnA + aDir * 35f, a0 - aDir * 28f + Vector3.down * 6f, a0, 12);
            AddRide(main, rideA);
            Vector3 aEnd = RideCentre(rideA[^1]), aEndDir = Flat(rideA[^1].f);
            Vector3 b0 = RideCentre(rideB[0]), bDir = Flat(rideB[0].f);
            Cubic(main, aEnd, aEnd + aEndDir * 26f + Vector3.down * 16f, b0 - bDir * 26f + Vector3.down * 16f, b0, 14);
            AddRide(main, rideB);
            Vector3 bEnd = RideCentre(rideB[^1]), bEndDir = Flat(rideB[^1].f);
            Vector3 bSide = Vector3.Cross(Vector3.up, bEndDir);
            Vector3 lawnB = new(bEnd.x + bEndDir.x * 80f + bSide.x * 50f, groundCentre, bEnd.z + bEndDir.z * 80f + bSide.z * 50f);
            Cubic(main, bEnd, bEnd + bEndDir * 26f + Vector3.down * 8f, lawnB - bEndDir * 36f, lawnB, 14);
            Tube("HoseMain", main, flaredStart: true);
            Coupling(lawnB, (lawnB - main[^3]).normalized);

            // The coil's and the bend's own lengths, each rising from the lawn and back down to it.
            RisingHose("HoseCoil", coil, groundCentre, -1f);
            RisingHose("HoseBend", bend, groundCentre, -1f);
        }

        void RisingHose(string name, Frame[] ride, float groundCentre, float sideSign)
        {
            var points = new List<Vector3>();
            Vector3 c0 = RideCentre(ride[0]), d0 = Flat(ride[0].f), s0 = Vector3.Cross(Vector3.up, d0) * -sideSign;
            Vector3 c1 = RideCentre(ride[^1]), d1 = Flat(ride[^1].f), s1 = Vector3.Cross(Vector3.up, d1) * -sideSign;
            Vector3 from = new(c0.x - d0.x * 80f + s0.x * 45f, groundCentre, c0.z - d0.z * 80f + s0.z * 45f);
            Vector3 to = new(c1.x + d1.x * 80f + s1.x * 45f, groundCentre, c1.z + d1.z * 80f + s1.z * 45f);
            points.Add(from);
            Cubic(points, from, from + d0 * 30f, c0 - d0 * 26f + Vector3.down * 8f, c0, 14);
            AddRide(points, ride);
            Cubic(points, c1, c1 + d1 * 26f + Vector3.down * 8f, to - d1 * 30f, to, 14);
            Tube(name, points, flaredStart: false);
            Coupling(from, -d0);
            Coupling(to, d1);
        }

        Vector3 RideCentre(Frame frame) => frame.p - frame.u * (HoseRadius + 0.3f); // its top inside the road's slab

        void AddRide(List<Vector3> points, Frame[] ride)
        {
            for (int i = 2; i < ride.Length; i += 2) points.Add(RideCentre(ride[i]));
            points.Add(RideCentre(ride[^1]));
        }

        void Cubic(List<Vector3> points, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int steps)
        {
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps, u = 1f - t;
                Vector3 q = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                points.Add(q);
                if (q.y < lawnY + HoseRadius * 1.5f) groundTaken.Add(new Vector2(q.x, q.z));
            }
        }

        /// <summary>A ribbed round tube along the points, with a yellow tracer band every so often. Nothing to hit.</summary>
        void Tube(string name, List<Vector3> points, bool flaredStart)
        {
            const int Sides = 16;
            var vertices = new List<Vector3>((points.Count) * Sides);
            var green = new List<int>();
            var yellow = new List<int>();
            Vector3 tangent = (points[1] - points[0]).normalized;
            Vector3 u = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 next = points[Mathf.Min(i + 1, points.Count - 1)], previous = points[Mathf.Max(i - 1, 0)];
                Vector3 t = (next - previous).normalized;
                u = (Quaternion.FromToRotation(tangent, t) * u).normalized;
                u = (u - t * Vector3.Dot(u, t)).normalized;
                tangent = t;
                Vector3 v = Vector3.Cross(t, u);
                float radius = HoseRadius + (i % 3 == 0 ? 0.22f : 0f);
                if (flaredStart && i < 2) radius = 6.4f; // its first rings go inside the tap's pipe
                for (int k = 0; k < Sides; k++)
                {
                    float a = 2f * Mathf.PI * k / Sides;
                    vertices.Add(points[i] + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius);
                }
            }
            for (int i = 0; i < points.Count - 1; i++)
            {
                var list = i % 12 < 2 ? yellow : green;
                for (int k = 0; k < Sides; k++)
                {
                    int j = (k + 1) % Sides;
                    int a = i * Sides + k, b = i * Sides + j, c = (i + 1) * Sides + j, d = (i + 1) * Sides + k;
                    // A triangle's normal is (b - a) x (c - a) here: round the ring, then on along the tube, faces outward.
                    list.Add(a); list.Add(b); list.Add(c);
                    list.Add(a); list.Add(c); list.Add(d);
                }
            }
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(green, 0);
            mesh.SetTriangles(yellow, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            cleanup.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { ArenaKit.Lit(Hex(0x3E8A48)), ArenaKit.Lit(Hex(0xFAD940)) };
        }

        /// <summary>The brass end on a hose lying on the lawn: <paramref name="outward"/> is the way the hose ends.</summary>
        void Coupling(Vector3 at, Vector3 outward)
        {
            outward = Flat(outward);
            // The model's closed end is its -Y (-Z in the box): that end outward; the hose enters at the other.
            ArenaKit.Box(root, "HoseCoupling", at + outward * 3f, new Vector3(15.6f, 16f, 12f), Hex(0xB58A20), Quaternion.LookRotation(-outward), collider: false, art: "StuntGardenHose");
        }

        // ================= The garden =================

        void Lawn()
        {
            // Mown stripes side by side, one box each: same height, not one over another.
            float x0 = boundsMin.x - LawnMargin, x1 = boundsMax.x + LawnMargin;
            float z0 = boundsMin.z - LawnMargin, z1 = boundsMax.z + LawnMargin + 40f;
            const float Width = 60f;
            int stripes = Mathf.CeilToInt((x1 - x0) / Width);
            var light = Hex(0x5B9040);
            var dark = Hex(0x4C7A38);
            for (int i = 0; i < stripes; i++)
                ArenaKit.Box(root, "LawnStripe", new Vector3(x0 + (i + 0.5f) * Width, lawnY - 2f, (z0 + z1) * 0.5f), new Vector3(Width, 4f, z1 - z0), i % 2 == 0 ? light : dark);
        }

        /// <summary>Fences on three sides, the house on the fourth. Gives back the tap's outlet, where the hose starts.</summary>
        Vector3 FenceAndHouse()
        {
            const float Bay = 60f, Tall = 110f;
            float x0 = boundsMin.x - LawnMargin, x1 = x0 + Mathf.CeilToInt((boundsMax.x + LawnMargin - x0) / Bay) * Bay;
            float z0 = boundsMin.z - LawnMargin, z1 = boundsMax.z + LawnMargin;
            float houseX = (x0 + x1) * 0.5f;
            const float HouseWidth = 700f;
            var white = Hex(0xF0ECE0);
            void Fence(Vector3 at, float yaw) => ArenaKit.Box(root, "Fence", at + Vector3.up * (Tall * 0.5f - 1f), new Vector3(Bay, Tall, 3f), white, Quaternion.Euler(0f, yaw, 0f), collider: false, art: "StuntGardenFence");
            for (float x = x0 + Bay * 0.5f; x < x1; x += Bay)
            {
                Fence(new Vector3(x, lawnY, z0), 180f);
                // Along the far side only beside the house.
                if (Mathf.Abs(x - houseX) > HouseWidth * 0.5f + Bay * 0.5f) Fence(new Vector3(x, lawnY, z1 + 26f), 0f);
            }
            for (float z = z0 + Bay * 0.5f; z < z1 + 26f; z += Bay)
            {
                Fence(new Vector3(x0, lawnY, z), -90f);
                Fence(new Vector3(x1, lawnY, z), 90f);
            }
            // The model's Y runs from -30 (the tap's outlet) to 5, its middle at -12.5: the outlet is at the box's z - 17.5.
            var house = new Vector3(houseX, lawnY + 159f, z1 + 17.5f);
            ArenaKit.Box(root, "House", house, new Vector3(HouseWidth, 322f, 35f), Hex(0x8F4230), collider: false, art: "StuntGardenHouse");
            return new Vector3(houseX + 240f, lawnY + 34f, z1);
        }

        void LeafDress(int from)
        {
            // The big leaf the bridge lies on, its point along the road, under the slab; two more beside it.
            Vector3 middle = line[from + 45];
            Vector3 f = Flat(line[from + 46] - line[from + 44]);
            Vector3 side = Vector3.Cross(Vector3.up, f);
            var turn = Quaternion.LookRotation(f);
            ArenaKit.Box(root, "BridgeLeaf", middle + Vector3.up * -3.6f, new Vector3(30f, 5f, 112f), Hex(0x4F8F45), turn, collider: false, art: "StuntGardenLeaf");
            for (int s = -1; s <= 1; s += 2)
            {
                var skew = Quaternion.LookRotation(f + side * (s * 0.8f));
                ArenaKit.Box(root, "BridgeLeaf", middle + side * (s * 22f) + f * (s * 12f) + Vector3.up * -7f, new Vector3(20f, 4f, 52f), Hex(0x4F8F45), skew, collider: false, art: "StuntGardenLeaf");
            }
            // Its stalk down to the lawn, behind the bridge's start.
            Vector3 stalk = line[from];
            float h = stalk.y - 4f - lawnY;
            ArenaKit.Cylinder(root, "BridgeStalk", new Vector3(middle.x, lawnY + h * 0.5f - 0.5f, middle.z), 3.2f, h, Hex(0x4F8F45));
            Take(middle, 20f);
        }

        void Pot()
        {
            // Round the spiral's middle: the road's inside edge is 21 m from it there, the rim 19.
            Vector3 foot = new(potCentre.x, lawnY, potCentre.z);
            Prop("StuntGardenPot", foot, new Vector3(38f, 48f, 38f), 0f, Hex(0xC66A3D), 0.5f, Vector3.zero, 0f);
            // The stalk stands at the model's (0, 0): the model's bounds run 3.37 further to -Y (box -Z). Facing the start.
            Vector3 soil = foot + Vector3.up * 44.5f;
            Prop("StuntGardenSunflower", soil, new Vector3(55.6f, 122.2f, 54.5f), 0f, Hex(0xF5CC1A), 0f, new Vector3(0f, 0f, -3.37f), 0.7f);
            Take(foot, 40f);
        }

        void SlalomFlowers(int from)
        {
            // A stalk on the inside of each swing, about 10 m from the middle of the road there, its head well over the road.
            const float Length = 280f;
            Vector3 entry = line[from];
            Vector3 f = Flat(line[from + Mathf.RoundToInt(Length)] - line[from]); // its end is back on the axis
            Vector3 right = Vector3.Cross(Vector3.up, f);
            float[] apex = { 1f / 8f, 3f / 8f, 5f / 8f, 7f / 8f };
            float[] swing = { 7.25f, -10f, 10f, -7.25f };
            for (int i = 0; i < 4; i++)
            {
                Vector3 road = entry + f * (Length * apex[i]) + right * swing[i];
                Vector3 foot = road - right * (Mathf.Sign(swing[i]) * 10.5f);
                foot.y = lawnY;
                bool daisy = i % 2 == 0;
                float roadHeight = entry.y - lawnY;
                float tall = (roadHeight + 16f) / (daisy ? 68f : 60f);
                var size = daisy ? new Vector3(27.5f * tall * 0.7f, 68f * tall, 27.5f * tall * 0.7f) : new Vector3(14.7f * tall, 60f * tall, 16.6f * tall);
                Prop(daisy ? "StuntGardenFlower" : "StuntGardenTulip", foot, size, i * 70f, daisy ? Hex(0xF2F2ED) : Hex(0xD62828), 0.5f, Vector3.zero, 0.9f);
                Take(foot, 16f);
            }
        }

        void SetPieces(int snailsFrom)
        {
            // Big things to look at, standing clear of the road: checked, and moved further out if a track comes near.
            Vector3 start = track.Checkpoints[0].position;
            StandClear("StuntGardenCan", new Vector3(start.x - 85f, lawnY, start.z + 30f), new Vector3(55f, 80f, 137f), 120f, Hex(0x337342), Vector3.left, 72f);
            Vector3 end = position;
            StandClear("StuntGardenGnome", new Vector3(end.x + 70f, lawnY, end.z + 60f), new Vector3(37f, 75f, 35f), 205f, Hex(0x2A5FA8), Vector3.forward, 34f);
            StandClear("StuntGardenMushroom", new Vector3(end.x + 25f, lawnY, end.z + 120f), new Vector3(36f, 46f, 36f), 40f, Hex(0xD62828), Vector3.forward, 30f);
            Vector3 row = line[snailsFrom + 40];
            StandClear("StuntGardenMushroom", new Vector3(row.x - 70f, lawnY, row.z), new Vector3(24f, 32f, 24f), 10f, Hex(0xD62828), Vector3.left, 24f);

            // A big snail going along the lawn beside the first straight (seen from the road, no collider).
            Vector3 big = new(start.x + 60f, lawnY + 0.05f, start.z + 20f);
            SnailOn(big, big + Vector3.forward * 70f, 0.7f, 3.2f, 0.2f, false);
            Take(big + Vector3.forward * 35f, 50f);
        }

        void StandClear(string key, Vector3 at, Vector3 size, float yaw, Color color, Vector3 away, float clear)
        {
            for (int i = 0; i < 12 && (RoadWithin(at, clear) || GroundTaken(at, clear * 0.6f)); i++) at += away * 25f;
            Prop(key, at, size, yaw, color, 0.5f, Vector3.zero, 0f);
            Take(at, clear);
        }

        void Scatter()
        {
            var random = new System.Random(20261107);
            float x0 = boundsMin.x - LawnMargin + 20f, x1 = boundsMax.x + LawnMargin - 20f;
            float z0 = boundsMin.z - LawnMargin + 20f, z1 = boundsMax.z + LawnMargin - 25f;
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Vector3 Spot() => new(R(x0, x1), lawnY, R(z0, z1));

            // Flower beds: dark soil a little over the lawn, each clear of the others, the plants on them.
            var beds = new List<Vector3>();
            for (int tries = 0; tries < 120 && beds.Count < 9; tries++)
            {
                Vector3 at = Spot();
                if (RoadWithin(at, 44f) || GroundTaken(at, 42f)) continue;
                bool apart = true;
                foreach (var b in beds) apart &= (b - at).sqrMagnitude > 90f * 90f;
                if (!apart) continue;
                beds.Add(at);
                ArenaKit.Cylinder(root, "FlowerBed", at + Vector3.down * 0.9f, 72f, 3f, Hex(0x403326)); // its top 0.6 m over the lawn
            }
            foreach (var bed in beds)
                for (int k = 0; k < 6; k++)
                {
                    float a = R(0f, 6.28f), r = R(6f, 30f);
                    Vector3 at = bed + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    Plant(at, k % 2 == 0, random);
                }
            Take(beds);

            // Loose flowers and grass over the rest of the lawn, near the road to brush the view, never on it.
            for (int k = 0; k < 16; k++)
            {
                Vector3 at = Spot();
                if (!GroundTaken(at, 24f)) Plant(at, k % 2 == 0, random);
            }
            for (int k = 0; k < 90; k++)
            {
                Vector3 at = Spot();
                float scale = R(0.7f, 1.3f);
                if (RoadWithin(at, 16f * scale + 6f) || GroundTaken(at, 18f)) continue;
                Prop("StuntGardenTuft", at, new Vector3(29f * scale, 26.4f * scale, 30f * scale), R(0f, 360f), Hex(0x4F8F45), 0.2f, Vector3.zero, 0f);
            }
            for (int k = 0; k < 12; k++)
            {
                Vector3 at = Spot();
                float scale = R(0.6f, 1.6f);
                if (RoadWithin(at, 20f * scale) || GroundTaken(at, 24f)) continue;
                Prop("StuntGardenPebble", at, new Vector3(28.9f * scale, 12f * scale, 29.2f * scale), R(0f, 360f), Hex(0x7D746A), 0.5f, Vector3.zero, 0f);
                Take(at, 20f * scale);
            }
            Butterflies(random);
        }

        readonly List<Vector3> flowerHeads = new();

        void Plant(Vector3 at, bool daisy, System.Random random)
        {
            float scale = 0.75f + (float)random.NextDouble() * 0.5f;
            float clear = (daisy ? 15f : 9f) * scale + 8f;
            if (RoadWithin(at, clear)) return;
            float yaw = (float)random.NextDouble() * 360f;
            float period = 3f + (float)random.NextDouble() * 2f;
            var size = daisy ? new Vector3(27.5f * scale, 68f * scale, 27.5f * scale) : new Vector3(14.7f * scale, 60f * scale, 16.6f * scale);
            Prop(daisy ? "StuntGardenFlower" : "StuntGardenTulip", at, size, yaw, daisy ? Hex(0xF2F2ED) : Hex(0xD62828), 0.5f, Vector3.zero, 0.8f, period);
            flowerHeads.Add(at + Vector3.up * size.y);
        }

        void Butterflies(System.Random random)
        {
            for (int k = 0; k < 8 && flowerHeads.Count > 0; k++)
            {
                Vector3 over = flowerHeads[(k * 3) % flowerHeads.Count] + Vector3.up * 9f;
                var go = new GameObject("Butterfly");
                go.transform.SetParent(root, false);
                go.transform.position = over;
                // A little dark body, a pivot on each side of it holding a wing out along the pivot's +X.
                ArenaKit.Box(go.transform, "Body", over, new Vector3(0.5f, 0.5f, 3.4f), Hex(0x2A2A2A), collider: false);
                Transform Wing(string name)
                {
                    var pivot = new GameObject(name).transform;
                    pivot.SetParent(go.transform, false);
                    pivot.localPosition = Vector3.zero;
                    var wing = ArenaKit.Box(pivot, "Wing", over + new Vector3(3f, 0f, 0f), new Vector3(6f, 0.28f, 5.2f), Hex(0xFF731A), collider: false, art: "StuntGardenWing");
                    wing.transform.localPosition = new Vector3(3f, 0f, 0f);
                    return pivot;
                }
                var left = Wing("WingLeft");
                var right = Wing("WingRight");
                go.AddComponent<StuntGardenButterfly>().Configure(over, 9f + (float)random.NextDouble() * 10f, (k % 2 == 0 ? 1f : -1f) * (0.5f + (float)random.NextDouble() * 0.4f),
                    (float)random.NextDouble() * 6.28f, left, right);
            }
        }

        void Air()
        {
            var air = new GameObject("Sky");
            air.transform.SetParent(root, false);
            Vector3 middle = (boundsMin + boundsMax) * 0.5f;
            air.transform.position = middle;
            float radius = 0f;
            foreach (var q in line) radius = Mathf.Max(radius, Vector3.Distance(new Vector3(q.x, middle.y, q.z), middle));
            // A warm clear summer's morning. Reaches past the fence, not as far as the next map (900 m away on X, and all
            // of this track is on the far side of its start).
            air.AddComponent<CarParty.Fx.DriftAtmosphere>()
                .Within(Mathf.Min(radius + 240f, 660f))
                .ClearToSky()
                .Configure(new Vector3(52f, -35f, 0f), new Color(1f, 0.95f, 0.82f), 1.55f, new Color(0.8f, 0.92f, 0.86f), 0.0013f,
                    new Color(0.55f, 0.8f, 0.98f), new Color(0.62f, 0.8f, 1f), new Color(0.95f, 0.95f, 0.8f), new Color(0.55f, 0.72f, 0.42f), 1.1f);
        }

        // ================= Placing =================

        /// <summary>
        /// A model standing at <paramref name="foot"/> on a pivot of its own (which leans if <paramref name="sway"/> &gt; 0).
        /// <paramref name="size"/> is (width, height, depth); <paramref name="sink"/> how far it goes into the ground;
        /// <paramref name="offset"/> moves the box from the pivot (a model whose stalk is not at its bounds' middle).
        /// </summary>
        void Prop(string key, Vector3 foot, Vector3 size, float yaw, Color color, float sink, Vector3 offset, float sway, float period = 4f)
        {
            var pivot = new GameObject(key).transform;
            pivot.SetParent(root, false);
            var turn = Quaternion.Euler(0f, yaw, 0f);
            pivot.SetPositionAndRotation(foot, turn);
            ArenaKit.Box(pivot, key, foot + turn * (offset + Vector3.up * (size.y * 0.5f - sink)), size, color, turn, collider: false, art: key);
            if (sway > 0f) pivot.gameObject.AddComponent<StuntGardenSway>().Lean(sway, period, foot.x * 0.13f + foot.z * 0.07f);
        }

        void SnailOn(Vector3 a, Vector3 b, float speed, float scale, float phase, bool solid)
        {
            var go = new GameObject("Snail");
            go.transform.SetParent(root, false);
            // The model at (5 x 6.5 x 11) times scale, its foot at the object's origin, 2 cm over the ground.
            var size = new Vector3(5f, 6.5f, 11f) * scale;
            var look = ArenaKit.Box(go.transform, "SnailLook", a + Vector3.up * (size.y * 0.5f + 0.02f), size, Hex(0x9A5A3C), collider: false, art: "StuntGardenSnail");
            look.transform.localPosition = new Vector3(0f, size.y * 0.5f + 0.02f, 0f);
            go.AddComponent<StuntGardenSnail>().Configure(a, b, speed, phase, look.transform, solid, 2.1f * scale);
        }

        bool RoadWithin(Vector3 at, float distance)
        {
            float limit = distance * distance;
            for (int i = 0; i < line.Count; i += 3)
            {
                float dx = line[i].x - at.x, dz = line[i].z - at.z;
                if (dx * dx + dz * dz < limit) return true;
            }
            return false;
        }

        bool GroundTaken(Vector3 at, float distance)
        {
            float limit = distance * distance;
            foreach (var q in groundTaken)
            {
                float dx = q.x - at.x, dz = q.y - at.z;
                if (dx * dx + dz * dz < limit) return true;
            }
            return false;
        }

        void Take(Vector3 at, float radius)
        {
            // Marks a round piece of ground as used, by a few points around it (the checks add their own distance).
            groundTaken.Add(new Vector2(at.x, at.z));
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                groundTaken.Add(new Vector2(at.x + Mathf.Cos(a) * radius * 0.7f, at.z + Mathf.Sin(a) * radius * 0.7f));
            }
        }

        void Take(List<Vector3> places)
        {
            foreach (var at in places) Take(at, 36f);
        }
    }
}
