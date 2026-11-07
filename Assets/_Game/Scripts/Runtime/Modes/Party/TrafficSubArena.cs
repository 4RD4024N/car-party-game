using System;
using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Fx;
using UnityEngine;
using V = CarParty.Modes.TrafficSubLayout.V;

namespace CarParty.Modes
{
    /// <summary>
    /// Banliyö, the traffic hunt's American suburb on a sunny weekend, built on every machine alike from
    /// <see cref="TrafficSubLayout"/>: curving loop roads and walled cul-de-sacs (dead ends a hider can be trapped in), lawns
    /// with sprinklers, picket fences, a brick school with its bus and sports field, a little park, the sheriff's station.
    /// It fills an empty <see cref="TrafficCity"/> with its own road network: the street traffic and the bots then drive
    /// it as they do any other. Everything stands on one flat plane at the map's height, as the traffic sim requires.
    /// Height ladder of the flat layers (m): lawn 0, garden patches .004-.008, wet grass .01, drives and paths .012,
    /// pavement .016-.018, kerb .024-.026, asphalt .03-.033, paint .04.
    /// </summary>
    public static class TrafficSubArena
    {
        public const string DisplayName = "Banliyö";
        const string Key = "TrafficSub";

        static readonly Color Grass = new Color32(0x4C, 0x7A, 0x38, 255);
        static readonly Color[] Lawns = { new Color32(0x57, 0x99, 0x40, 255), new Color32(0x5B, 0x90, 0x40, 255), new Color32(0x4F, 0x8F, 0x45, 255) };
        static readonly float[] LawnY = { 0.004f, 0.006f, 0.008f };
        static readonly Color Wet = new Color32(0x3F, 0x7A, 0x3A, 255);
        static readonly Color FieldDark = new Color32(0x38, 0x85, 0x3D, 255);
        static readonly Color Asphalt = new Color32(0x33, 0x33, 0x39, 255);
        static readonly Color Pavement = new Color32(0xB8, 0xB5, 0xAD, 255);
        static readonly Color Kerb = new Color32(0xD9, 0xD9, 0xD3, 255);
        static readonly Color Drive = new Color32(0xC8, 0xC7, 0xC0, 255);
        static readonly Color Paving = new Color32(0x8E, 0x8D, 0x86, 255);
        static readonly Color Line = new Color32(0xE8, 0xC5, 0x47, 255);
        static readonly Color White = new Color32(0xE6, 0xE6, 0xE6, 255);
        static readonly Color Trunk = new Color32(0x6A, 0x4A, 0x28, 255);
        static readonly Color Metal = new Color32(0x5C, 0x60, 0x68, 255);
        static readonly Color Wood = new Color32(0x6E, 0x4A, 0x2A, 255);
        static readonly Color Brick = new Color32(0xB5, 0x55, 0x3C, 255);
        static readonly Color Concrete = new Color32(0xB9, 0xB8, 0xB0, 255);
        static readonly Color StationBlue = new Color32(0x2F, 0x44, 0x68, 255);
        static readonly Color FlagBlue = new Color32(0x24, 0x57, 0x9A, 255);
        static readonly Color[] HouseColor = { new Color32(0x8C, 0xBF, 0xE6, 255), new Color32(0xF4, 0xEC, 0xD8, 255), new Color32(0xC4, 0x6A, 0x45, 255) };

        /// <summary>
        /// Fills the city (its generated grid is thrown away). <paramref name="root"/> is the city's Root;
        /// <paramref name="addNav"/> takes a point of the bots' road map, a world position.
        /// </summary>
        public static void Build(TrafficCity city, Transform root, Action<Vector3> addNav, CarModelLibrary library)
        {
            var layout = new TrafficSubLayout();
            Vector3 center = city.Center;

            if (city.Out.Length < layout.Nodes.Count)
            {
                Debug.LogError($"[Banliyö] TrafficCity.Out holds {city.Out.Length} nodes, the map has {layout.Nodes.Count}: see the integration note.");
                return;
            }
            Network(city, layout, center);
            foreach (var p in layout.NavPoints) addNav(World(center, p));

            var motion = new GameObject("BanliyoMotion").AddComponent<TrafficSubMotion>();
            motion.transform.SetParent(root, false);

            // The flat things are relative to the map's middle: the surfaces and the depth stay exact.
            var groundRoot = new GameObject("BanliyoGround").transform;
            groundRoot.SetParent(root, false);
            groundRoot.position = center;
            var flat = new FlatMarks();
            var strips = new Strips();

            // One lawn out to the hills: nobody reaches its edge, the sound wall is far inside it.
            ArenaKit.Box(root, "Ground", center + Vector3.down * 0.5f, new Vector3(1640f, 1f, 1640f), Grass);

            Roads(layout, flat, strips);
            Rings(root, center, layout, strips);
            Houses(root, center, layout, flat, motion, library);
            Greenery(root, center, layout, strips, motion);
            Street(root, center, layout, flat);
            School(root, center, flat, motion);
            Station(root, center, flat);
            ParkGround(root, center, flat);
            Edge(root, center);
            Neighbours(root, center, layout);
            Sky(root, center, motion);

            flat.Build(groundRoot);
            strips.Build(groundRoot);
        }

        static Vector3 World(Vector3 center, V p, float y = 0f) => center + new Vector3(p.x, y, p.z);
        static Vector3 Local(V p, float y) => new(p.x, y, p.z);
        static Quaternion Facing(V f) => Quaternion.LookRotation(new Vector3(f.x, 0f, f.z));

        // ================= The road network =================

        static void Network(TrafficCity city, TrafficSubLayout layout, Vector3 center)
        {
            city.Nodes.Clear();
            city.Lanes.Clear();
            foreach (var list in city.Out) list.Clear();
            city.HiderSpawns.Clear();
            city.HunterSpawns.Clear();

            foreach (var node in layout.Nodes) city.Nodes.Add(World(center, node));
            for (int i = 0; i < layout.Lanes.Count; i++)
            {
                var source = layout.Lanes[i];
                V d = source.Dir;
                var lane = new TrafficCity.Lane
                {
                    index = i,
                    from = source.from,
                    to = source.to,
                    start = World(center, source.start),
                    end = World(center, source.end),
                    dir = new Vector3(d.x, 0f, d.z),
                    right = new Vector3(d.z, 0f, -d.x),
                    length = source.Length,
                };
                if (source.detour != null)
                {
                    lane.detour = new Vector3[source.detour.Length];
                    for (int k = 0; k < source.detour.Length; k++) lane.detour[k] = World(center, source.detour[k]);
                }
                city.Lanes.Add(lane);
            }
            for (int n = 0; n < layout.Out.Count; n++) city.Out[n].AddRange(layout.Out[n]);

            foreach (var (at, dir) in layout.HiderSpawns) city.HiderSpawns.Add(new Pose(World(center, at), Facing(dir)));
            foreach (var (at, dir) in layout.HunterSpawns) city.HunterSpawns.Add(new Pose(World(center, at), Facing(dir)));
        }

        static void Roads(TrafficSubLayout layout, FlatMarks flat, Strips strips)
        {
            const float half = TrafficSubLayout.RoadHalf, kerb = half + TrafficSubLayout.KerbWidth, pave = TrafficSubLayout.Corridor;
            foreach (var road in layout.Roads)
            {
                float yA = road.branch ? 0.033f : 0.03f, yK = road.branch ? 0.026f : 0.024f, yP = road.branch ? 0.018f : 0.016f;
                strips.Along(road, -half, half, road.asphalt0, road.asphalt1, Asphalt, yA);
                foreach (int s in new[] { -1, 1 })
                {
                    strips.Along(road, s * half, s * kerb, road.kerb0, road.kerb1, Kerb, yK);
                    strips.Along(road, s * kerb, s * pave, road.pave0, road.pave1, Pavement, yP);
                }
                // The dashed middle line, clear of the crossings.
                float length = road.Length;
                for (float a = TrafficSubLayout.StopBack + 2f; a < length - TrafficSubLayout.StopBack - 2f; a += 6f)
                {
                    int i = (int)(a / TrafficSubLayout.Road.Step), j = Mathf.Min(road.c.Length - 1, i + 6);
                    V t = road.c[j] - road.c[i];
                    flat.Add(Line, Local(road.c[i] + t * 0.5f, 0.04f), 0.18f, 3f, t.Yaw);
                }
            }
            // The widened corners where a branch leaves a through road.
            foreach (var (at, arm) in layout.Mouths)
            {
                V m = at + arm * half;
                V t = arm.Right;
                foreach (int s in new[] { -1, 1 })
                    strips.Triangle(Asphalt, 0.033f, m + t * (s * half), m + t * (s * (half + 3.5f)), m + t * (s * half) + arm * 3.5f);
            }
            foreach (var (at, dir) in layout.StopBars)
                flat.Add(White, Local(at, 0.04f), half - 0.4f, 0.45f, dir.Yaw);
        }

        static void Rings(Transform root, Vector3 center, TrafficSubLayout layout, Strips strips)
        {
            foreach (var (at, u) in layout.Rings)
            {
                strips.Annulus(at, TrafficSubLayout.RingIsland, TrafficSubLayout.RingOuter, Asphalt, 0.03f);
                strips.Annulus(at, TrafficSubLayout.RingOuter, TrafficSubLayout.RingOuter + TrafficSubLayout.KerbWidth, Kerb, 0.024f);
                strips.Annulus(at, TrafficSubLayout.RingOuter + TrafficSubLayout.KerbWidth, TrafficSubLayout.RingCorridor, Pavement, 0.016f);

                // The island: a kerb, grass, a big tree; solid and higher than it looks, so nobody cuts across.
                Vector3 c = World(center, at);
                ArenaKit.Cylinder(root, "IslandKerb", c + Vector3.up * 0.2f, TrafficSubLayout.RingIsland * 2f - 0.2f, 0.4f, Kerb);
                ArenaKit.Cylinder(root, "IslandGrass", c + Vector3.up * 0.23f, TrafficSubLayout.RingIsland * 2f - 1f, 0.46f, Lawns[0]);
                float s = TrafficSubLayout.RingIsland * 2f - 0.8f;
                Hidden(root, "Island", c + Vector3.up * 0.6f, new Vector3(s, 1.2f, s), Quaternion.identity);
                Hidden(root, "Island", c + Vector3.up * 0.6f, new Vector3(s, 1.2f, s), Quaternion.Euler(0f, 45f, 0f));
                TreeAt(root, c, 9.5f, Quaternion.Euler(0f, at.x * 7f + at.z * 3f, 0f));
            }
        }

        // ================= Lots =================

        static void Houses(Transform root, Vector3 center, TrafficSubLayout layout, FlatMarks flat, TrafficSubMotion motion, CarModelLibrary library)
        {
            string[] keys = { Key + "HouseA", Key + "HouseB", Key + "HouseC" };
            var random = new System.Random(4711);
            foreach (var lot in layout.Lots)
            {
                var turn = Facing(lot.facing);
                float yaw = lot.facing.Yaw;
                ArenaKit.Box(root, keys[lot.variant], World(center, lot.at, lot.h * 0.5f - 0.01f), new Vector3(lot.w, lot.h, lot.d), HouseColor[lot.variant], turn, art: keys[lot.variant]);

                // Its front lawn, a shade of its own; the drive across it.
                float lawnDepth = lot.driveLength - 1f;
                V lawn = lot.at + lot.facing * (lot.d * 0.5f + lawnDepth * 0.5f);
                flat.Add(Lawns[lot.lawn], Local(lawn, LawnY[lot.lawn]), lot.w + 3f, lawnDepth, yaw);
                flat.Add(Drive, Local(lot.driveMiddle, 0.012f), 3.6f, lot.driveLength, yaw);

                var box = ArenaKit.Box(root, Key + "Mailbox", World(center, lot.mailbox, 0.64f), new Vector3(0.5f, 1.3f, 0.7f), Metal, turn, art: Key + "Mailbox");
                var collider = box.GetComponent<BoxCollider>();
                if (collider) collider.size = new Vector3(0.6f, 1f, 0.6f);

                if (lot.car) ParkedCar(root, World(center, lot.carAt), yaw + (random.NextDouble() < 0.5 ? 0f : 180f), library, random, motion);

                if (lot.yard)
                {
                    const float w = TrafficSubLayout.YardWidth, d = TrafficSubLayout.YardDepth;
                    V at = lot.at - lot.facing * (lot.d * 0.5f + d * 0.5f);
                    ArenaKit.Box(root, Key + "Yard", World(center, at, 0.565f), new Vector3(w, 1.15f, d), White, turn, collider: false, art: Key + "Yard");
                    V r = lot.facing.Right;
                    // A garden's fence: solid higher than it looks, nobody jumps it.
                    Hidden(root, "YardFence", World(center, at + r * (w * 0.5f - 0.1f), 1.2f), new Vector3(0.4f, 2.4f, d), turn);
                    Hidden(root, "YardFence", World(center, at - r * (w * 0.5f - 0.1f), 1.2f), new Vector3(0.4f, 2.4f, d), turn);
                    Hidden(root, "YardFence", World(center, at - lot.facing * (d * 0.5f - 0.1f), 1.2f), new Vector3(w, 2.4f, 0.4f), turn);
                }
            }

            foreach (var (a, b) in layout.Fences) FenceRun(root, center, a, b);
        }

        // Pickets from a to b: pieces a touch stretched to fill it exactly, end to end (no end caps, no overlap).
        static void FenceRun(Transform root, Vector3 center, V a, V b)
        {
            V span = b - a;
            float length = span.Length;
            if (length < 0.5f) return;
            V dir = span.Unit;
            bool small = length < 8f;
            int count = small ? 1 : Mathf.Max(1, Mathf.RoundToInt(length / 12f));
            float each = length / count;
            string art = small ? Key + "Fence" : Key + "FenceLong";
            const float height = 1.15f;
            for (int k = 0; k < count; k++)
            {
                V at = a + dir * ((k + 0.5f) * each);
                var piece = ArenaKit.Box(root, art, World(center, at, height * 0.5f - 0.01f), new Vector3(0.16f, height, each), White, Facing(dir), art: art);
                // Thicker and higher than the pickets: a car stops at it and never climbs over.
                var collider = piece.GetComponent<BoxCollider>();
                if (collider)
                {
                    const float solid = 2.4f;
                    collider.size = new Vector3(0.6f / 0.16f, solid / height, 1f);
                    collider.center = new Vector3(0f, (solid / height - 1f) * 0.5f, 0f);
                }
            }
        }

        // A parked car of the game's own on a drive, fixed as a wall is.
        static void ParkedCar(Transform root, Vector3 at, float yaw, CarModelLibrary library, System.Random random, TrafficSubMotion motion)
        {
            if (!library || library.Count == 0) return;
            int model = library.Selectable(random.Next(library.Count));
            var paint = TrafficSim.Palette[random.Next(TrafficSim.Palette.Length)];
            var car = new GameObject("ParkedCar").transform;
            car.SetParent(root, false);
            car.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var bounds = TrafficCar.Dress(car, library, model, paint, out _, out var material);
            if (material) motion.Owned.Add(material);
            var box = car.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }

        // ================= Trees, lamps, signs =================

        static void Greenery(Transform root, Vector3 center, TrafficSubLayout layout, Strips strips, TrafficSubMotion motion)
        {
            int i = 0;
            foreach (var (at, height) in layout.Trees) TreeAt(root, World(center, at), height, Quaternion.Euler(0f, (i++ * 53) % 360, 0f));
            foreach (var at in layout.Sprinklers)
            {
                strips.Disc(at, 4.2f, Wet, 0.01f);
                var head = ArenaKit.Box(root, Key + "Sprinkler", World(center, at, 0.22f), new Vector3(0.6f, 0.45f, 0.2f), Metal, collider: false, art: Key + "Sprinkler");
                motion.Sprinklers.Add(head.transform);
            }
        }

        static void TreeAt(Transform root, Vector3 foot, float height, Quaternion turn)
        {
            var trunk = ArenaKit.Box(root, "Tree", foot + Vector3.up * (height * 0.5f - 0.01f), new Vector3(0.6f, height, 0.6f), Trunk, turn);
            float k = height / 9f;
            if (ArenaKit.Dress(trunk, Key + "Tree")) FitArt(trunk, new Vector3(5.85f * k, height, 5.35f * k));
        }

        // A dressed thin collider whose model is wider than it (as TrafficCity's posts and trees).
        static void FitArt(GameObject post, Vector3 look)
        {
            Transform model = null;
            foreach (Transform child in post.transform) model = child;
            if (!model) return;
            Vector3 size = post.transform.localScale;
            Vector3 ratio = new(look.x / size.x, look.y / size.y, look.z / size.z);
            model.localScale = Vector3.Scale(model.localScale, ratio);
            model.localPosition = Vector3.Scale(model.localPosition, ratio);
        }

        static void Street(Transform root, Vector3 center, TrafficSubLayout layout, FlatMarks flat)
        {
            foreach (var (at, facing) in layout.Lamps)
            {
                // The arm (the model's width) across the road's edge.
                var turn = Facing(facing.Right);
                var post = ArenaKit.Box(root, "StreetLamp", World(center, at, 3.5f), new Vector3(0.3f, 7f, 0.3f), Metal, turn);
                if (ArenaKit.Dress(post, "TrafficStreetLamp")) FitArt(post, new Vector3(1.6f, 7f, 0.4f));
            }
            foreach (var (at, dir) in layout.StopSigns)
            {
                var sign = ArenaKit.Box(root, Key + "StopSign", World(center, at, 1.33f), new Vector3(0.12f, 2.67f, 0.12f), Metal, Facing(dir * -1f));
                if (ArenaKit.Dress(sign, Key + "StopSign")) FitArt(sign, new Vector3(0.74f, 2.67f, 0.1f));
            }
        }

        // ================= The school, the station, the park =================

        static void School(Transform root, Vector3 center, FlatMarks flat, TrafficSubMotion motion)
        {
            Vector3 At(float x, float y, float z) => center + new Vector3(x, y, z);
            var south = Quaternion.LookRotation(Vector3.back);
            var west = Quaternion.LookRotation(Vector3.left);

            // The building, its front to the street across the drop-off.
            ArenaKit.Box(root, Key + "School", At(0f, 6.24f, 52f), new Vector3(46.26f, 12.5f, 22.13f), Brick, south, art: Key + "School");
            ArenaKit.Label(root, "SchoolName", At(0f, 5.2f, 44.8f), Quaternion.identity, "BANLİYÖ OKULU", 0.14f, new Color(0.18f, 0.2f, 0.28f));

            // The drop-off's asphalt and its kerb line, a walk to the door, the bus on its pad.
            flat.Add(Asphalt, new Vector3(0f, 0.033f, 30f), 40f, 12f);
            flat.Add(Kerb, new Vector3(0f, 0.012f, 37f), 42f, 2f);
            flat.Add(Line, new Vector3(0f, 0.04f, 35.6f), 40f, 0.3f);
            flat.Add(Drive, new Vector3(0f, 0.012f, 39.5f), 14f, 3f);
            for (float x = -14f; x <= 14f; x += 7f)
                flat.Add(White, new Vector3(x, 0.04f, 34f), 0.15f, 3f);
            flat.Add(Drive, new Vector3(33f, 0.012f, 31f), 15f, 6f);
            ArenaKit.Box(root, Key + "Bus", At(33f, 1.53f, 31f), new Vector3(2.76f, 3.08f, 10.55f), new Color32(0xF5, 0xCC, 0x1A, 255), west, art: Key + "Bus");

            // The flagpole by the door, its flag moving in the breeze.
            ArenaKit.Box(root, "Flagpole", At(-28f, 6f, 38f), new Vector3(0.2f, 12f, 0.2f), White);
            var flag = new GameObject("Flag").transform;
            flag.SetParent(root, false);
            flag.position = At(-28f, 11f, 38f);
            ArenaKit.Box(flag, "FlagCloth", At(-26.7f, 11f, 38f), new Vector3(2.5f, 1.5f, 0.05f), FlagBlue, collider: false);
            ArenaKit.Box(flag, "FlagBand", At(-26.7f, 11f, 38f), new Vector3(2.5f, 0.3f, 0.08f), White, collider: false);
            motion.Flag = flag;

            // The sports field behind: a lighter pitch, mown stripes, white lines, a stand along it; the swings at the side.
            flat.Add(Lawns[0], new Vector3(0f, 0.005f, 91f), 80f, 46f);
            for (int k = 0; k < 8; k += 2)
                flat.Add(FieldDark, new Vector3(-35f + k * 10f, 0.008f, 91f), 10f, 46f);
            foreach (float z in new[] { 69.5f, 112.5f }) flat.Add(White, new Vector3(0f, 0.02f, z), 76f, 0.2f);
            foreach (float x in new[] { -38f, 0f, 38f }) flat.Add(White, new Vector3(x, 0.02f, 91f), 0.2f, 43f);
            ArenaKit.Box(root, Key + "Bleacher", At(0f, 1.61f, 117f), new Vector3(20f, 3.24f, 5f), Wood, south, art: Key + "Bleacher");
            foreach (float x in new[] { -38f, 38f })
            {
                ArenaKit.Box(root, "Goalpost", At(x, 1.5f, 87.5f), new Vector3(0.15f, 3f, 0.15f), White);
                ArenaKit.Box(root, "Goalpost", At(x, 1.5f, 94.5f), new Vector3(0.15f, 3f, 0.15f), White);
                ArenaKit.Box(root, "Crossbar", At(x, 3f, 91f), new Vector3(0.15f, 0.15f, 7.15f), White, collider: false);
            }
            Playground(root, At(33f, 0f, 52f), Quaternion.identity);
            flat.Add(new Color32(0xB8, 0xA5, 0x6A, 255), new Vector3(33f, 0.012f, 52f), 15f, 10f);
        }

        static void Playground(Transform root, Vector3 foot, Quaternion turn)
        {
            ArenaKit.Box(root, Key + "Playground", foot + Vector3.up * 2.1f, new Vector3(14f, 4.22f, 9f), Metal, turn, collider: false, art: Key + "Playground");
            Hidden(root, "PlaygroundBody", foot + Vector3.up * 1.5f, new Vector3(13f, 3f, 8f), turn);
        }

        static void Station(Transform root, Vector3 center, FlatMarks flat)
        {
            Vector3 At(float x, float y, float z) => center + new Vector3(x, y, z);
            ArenaKit.Box(root, "PoliceStation", At(0f, 6f, -21f), new Vector3(44f, 12f, 18f), StationBlue, Quaternion.identity, art: "TrafficPoliceStation");
            ArenaKit.Box(root, "StationWall", At(23.7f, 1f, -1.5f), new Vector3(0.6f, 2f, 21f), Concrete, art: "TrafficWall");
            ArenaKit.Box(root, "StationWall", At(-23.7f, 1f, -1.5f), new Vector3(0.6f, 2f, 21f), Concrete, art: "TrafficWall");
            flat.Add(Paving, new Vector3(0f, 0.012f, -1.35f), 46.8f, 21.3f);
            for (int k = 0; k <= 6; k++)
                flat.Add(White, new Vector3(-15f + k * 5f, 0.04f, -2f), 0.15f, 6f);
        }

        static void ParkGround(Transform root, Vector3 center, FlatMarks flat)
        {
            Vector3 middle = center + new Vector3(0f, 0f, -96f);
            flat.Add(Lawns[1], new Vector3(0f, 0.005f, -96f), 54f, 44f);
            flat.Add(Paving, new Vector3(0f, 0.012f, -96f), 3f, 44f);
            flat.Add(Paving, new Vector3(0f, 0.014f, -96f), 54f, 3f);
            ArenaKit.Box(root, Key + "Gazebo", middle + Vector3.up * 2.79f, new Vector3(7.95f, 5.6f, 7.95f), White, collider: false, art: Key + "Gazebo");
            Hidden(root, "GazeboBody", middle + Vector3.up * 1.5f, new Vector3(7f, 3f, 7f), Quaternion.identity);
            Hidden(root, "GazeboBody", middle + Vector3.up * 1.5f, new Vector3(7f, 3f, 7f), Quaternion.Euler(0f, 45f, 0f));
            Playground(root, center + new Vector3(16f, 0f, -110f), Quaternion.identity);
            for (int s = 0; s < 4; s++)
            {
                var turn = Quaternion.Euler(0f, s * 90f + 45f, 0f);
                ArenaKit.Box(root, "Bench", middle + turn * new Vector3(0f, 0.44f, -8f), new Vector3(2f, 0.9f, 0.7f), Wood, turn, art: "TrafficBench");
            }
            foreach (var (x, z) in new[] { (-18f, -84f), (-20f, -106f), (-9f, -113f), (18f, -82f), (10f, -84f), (-12f, -83f), (21f, -98f) })
                TreeAt(root, center + new Vector3(x, 0f, z), 8f + Mathf.Abs(x) % 3f, Quaternion.Euler(0f, x * 11f, 0f));
        }

        // ================= The edge and the world round it =================

        static void Edge(Transform root, Vector3 center)
        {
            // The wooden sound wall on all four sides (its inner face at 222 m), the corners not overlapping: two sides reach
            // past the other two's ends.
            const int pieces = 18;
            const float thick = 0.52f, height = 3.2f, inner = 222f;
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                bool longSide = side % 2 == 0;
                float span = longSide ? (inner + thick) * 2f : inner * 2f;
                float each = span / pieces;
                for (int k = 0; k < pieces; k++)
                {
                    float along = -span * 0.5f + (k + 0.5f) * each;
                    Vector3 at = turn * new Vector3(along, height * 0.5f - 0.01f, inner + thick * 0.5f);
                    ArenaKit.Box(root, Key + "Wall", center + at, new Vector3(thick, height, each), new Color32(0x6E, 0x4A, 0x2A, 255), turn * Quaternion.Euler(0f, 90f, 0f), art: Key + "Wall");
                }
                // The shell above it, unseen.
                Hidden(root, "Shell", center + turn * new Vector3(0f, 9f, inner + thick + 0.5f), new Vector3(span + 4f, 18f, 1f), turn);
            }
            Hidden(root, "Ceiling", center + Vector3.up * 26f, new Vector3(460f, 1f, 460f), Quaternion.identity);
        }

        // Beyond the wall: more of the same roofs and trees (nothing to touch), the water tower over them, far hills.
        static void Neighbours(Transform root, Vector3 center, TrafficSubLayout layout)
        {
            string[] keys = { Key + "HouseA", Key + "HouseB", Key + "HouseC" };
            int n = 0;
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                for (float along = -216f; along <= 216f; along += 54f)
                {
                    int v = n++ % 3;
                    var (w, d, h) = TrafficSubLayout.Houses[v];
                    Vector3 at = turn * new Vector3(along, h * 0.5f - 0.01f, 240f + (n % 2) * 8f);
                    ArenaKit.Box(root, keys[v], center + at, new Vector3(w, h, d), HouseColor[v], turn * Quaternion.Euler(0f, 180f, 0f), collider: false, art: keys[v]);
                    TreeOut(root, center + turn * new Vector3(along + 27f, 0f, 236f + (n % 3) * 7f), 9f + (n % 4));
                }
            }
            ArenaKit.Box(root, Key + "WaterTower", center + new Vector3(262f, 17f, 96f), new Vector3(16.08f, 34.05f, 16.08f), new Color32(0x8C, 0xBF, 0xE6, 255), collider: false, art: Key + "WaterTower");
            ArenaKit.Box(root, Key + "Hills", center + Vector3.up * 38.8f, new Vector3(1600f, 77.6f, 1600f), Grass, collider: false, art: Key + "Hills");
        }

        static void TreeOut(Transform root, Vector3 foot, float height)
        {
            float k = height / 9f;
            ArenaKit.Box(root, "FarTree", foot + Vector3.up * (height * 0.5f - 0.01f), new Vector3(5.85f * k, height, 5.35f * k), Lawns[2], collider: false, art: Key + "Tree");
        }

        static void Sky(Transform root, Vector3 center, TrafficSubMotion motion)
        {
            var air = new GameObject("BanliyoAir");
            air.transform.SetParent(root, false);
            air.transform.position = center;
            // A high bright midday: a warm white sun, a clean blue sky, the air just hazy at the hills.
            air.AddComponent<DriftAtmosphere>().Within(650f).ClearToSky().Configure(new Vector3(58f, -32f, 0f), new Color(1f, 0.96f, 0.86f), 1.55f,
                new Color(0.66f, 0.82f, 0.96f), 0.0007f, new Color(0.46f, 0.72f, 0.97f),
                new Color(0.62f, 0.78f, 0.98f), new Color(0.92f, 0.92f, 0.82f), new Color(0.45f, 0.52f, 0.36f), 1f);

            for (int k = 0; k < 7; k++)
            {
                float x = -480f + k * 150f, z = -360f + (k * 241f) % 720f, y = 120f + (k % 3) * 22f;
                float scale = 1.2f + (k % 3) * 0.35f;
                var cloud = ArenaKit.Box(root, Key + "Cloud", center + new Vector3(x, y, z), new Vector3(39.5f * scale, 9f * scale, 21.8f * scale), new Color32(0xED, 0xED, 0xEB, 255), collider: false, art: Key + "Cloud");
                motion.Clouds.Add(cloud.transform);
            }
            motion.Center = center;
        }

        // ================= Helpers =================

        // A collider nobody sees.
        static void Hidden(Transform root, string name, Vector3 at, Vector3 size, Quaternion turn)
        {
            var box = ArenaKit.Box(root, name, at, size, Color.gray, turn);
            var renderer = box.GetComponent<Renderer>();
            if (renderer) renderer.enabled = false;
        }

        // Flat strips and discs, one mesh per colour, as FlatMarks is for rectangles.
        sealed class Strips
        {
            readonly Dictionary<Color32, (List<Vector3> vertices, List<int> triangles)> byColor = new();

            (List<Vector3> vertices, List<int> triangles) Mesh(Color color)
            {
                if (!byColor.TryGetValue(color, out var mesh)) byColor[color] = mesh = (new List<Vector3>(), new List<int>());
                return mesh;
            }

            void Quad(Color color, float y, V a, V b, V c, V d)
            {
                var mesh = Mesh(color);
                int first = mesh.vertices.Count;
                mesh.vertices.Add(Local(a, y));
                mesh.vertices.Add(Local(b, y));
                mesh.vertices.Add(Local(c, y));
                mesh.vertices.Add(Local(d, y));
                // Clockwise from above, the way a face looks up in Unity (whichever way round the corners came).
                float area = (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
                if (area <= 0f) mesh.triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                else mesh.triangles.AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
            }

            public void Triangle(Color color, float y, V a, V b, V c) => Quad(color, y, a, b, c, c);

            /// <summary>A band along a road, between two distances right of its middle, leaving metres free at each end.</summary>
            public void Along(TrafficSubLayout.Road road, float from, float to, float skip0, float skip1, Color color, float y)
            {
                float step = TrafficSubLayout.Road.Step;
                int first = Mathf.Clamp(Mathf.RoundToInt(skip0 / step), 0, road.c.Length - 1);
                int last = Mathf.Clamp(road.c.Length - 1 - Mathf.RoundToInt(skip1 / step), 0, road.c.Length - 1);
                int i = first;
                while (i < last)
                {
                    int j = Mathf.Min(last, i + 6);
                    Quad(color, y, road.c[i] + road.n[i] * from, road.c[j] + road.n[j] * from, road.c[j] + road.n[j] * to, road.c[i] + road.n[i] * to);
                    i = j;
                }
            }

            public void Annulus(V at, float inner, float outer, Color color, float y)
            {
                const int n = 40;
                for (int k = 0; k < n; k++)
                {
                    float a0 = k * Mathf.PI * 2f / n, a1 = (k + 1) * Mathf.PI * 2f / n;
                    V d0 = new(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), Mathf.Sin(a1));
                    Quad(color, y, at + d0 * inner, at + d1 * inner, at + d1 * outer, at + d0 * outer);
                }
            }

            public void Disc(V at, float radius, Color color, float y)
            {
                const int n = 18;
                for (int k = 0; k < n; k++)
                {
                    float a0 = k * Mathf.PI * 2f / n, a1 = (k + 1) * Mathf.PI * 2f / n;
                    Triangle(color, y, at, at + new V(Mathf.Cos(a0), Mathf.Sin(a0)) * radius, at + new V(Mathf.Cos(a1), Mathf.Sin(a1)) * radius);
                }
            }

            public void Build(Transform parent)
            {
                foreach (var (color, (vertices, triangles)) in byColor)
                {
                    var mesh = new UnityEngine.Mesh { name = "BanliyoStrips", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    mesh.SetVertices(vertices);
                    mesh.SetTriangles(triangles, 0);
                    var normals = new Vector3[vertices.Count];
                    for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
                    mesh.normals = normals;
                    mesh.RecalculateBounds();
                    var go = new GameObject("BanliyoStrips");
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = ArenaKit.Lit(color);
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }
    }
}
