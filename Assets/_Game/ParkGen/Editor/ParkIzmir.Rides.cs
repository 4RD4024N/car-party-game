using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cities.EditorTools;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    // the train round the lot, and the rides outside the fence: they turn off the shared clock (ParkFairRig, DriftSpin, DriftWave)
    public static partial class ParkIzmir
    {
        static readonly Vector3 Hub = new(0f, 26f, -88f), Carousel = new(-72f, 0f, 0f), Ship = new(76f, 0f, -26f), Dodgems = new(-72f, 0f, -48f), Chairs = new(-62f, 0f, 54f), Parachutes = new(72f, 0f, 48f);
        const float WheelR = 21f;

        // ---------- the train ----------

        static ParkFairRig.Car[] Train(Transform root)
        {
            const float pitch = 5.2f;
            Shape engine = new(), wagon = new(), wheel = new();
            Color32 seat = new(150, 60, 46, 255), green = new(24, 110, 92, 255);
            void Chassis(Shape s)
            {
                s.Box(new Vector3(0f, 0.62f, 0f), new Vector3(1.9f, 0.26f, 4.5f), Coal, null, 0.4f);
                foreach (int z in new[] { -1, 1 })
                {
                    s.Box(new Vector3(0f, 0.62f, z * 2.28f), new Vector3(1.7f, 0.34f, 0.12f), Red, null, 0.4f);
                    foreach (int x in new[] { -1, 1 }) s.Bar(new Vector3(x * 0.6f, 0.62f, z * 2.3f), new Vector3(x * 0.6f, 0.62f, z * 2.52f), 0.14f, 0.16f, Steel, 8, 0.6f);
                }
            }
            // a little steam engine: a green boiler with brass bands, a big lamp, a cab
            Chassis(engine);
            var ahead = Quaternion.Euler(90f, 0f, 0f);
            engine.Turned(new Vector3(0f, 1.5f, -0.5f), ahead, 18, 0.6f, (0.72f, 0f, green), (0.72f, 2.35f, green), (0.76f, 2.35f, Coal), (0.76f, 2.62f, Coal), (0.5f, 2.72f, Brass), (0f, 2.74f, Brass));
            foreach (float z in new[] { 0.1f, 0.9f, 1.6f }) engine.Turned(new Vector3(0f, 1.5f, z), ahead, 18, 0.7f, (0.75f, 0f, Brass), (0.75f, 0.1f, Brass));
            engine.Turned(new Vector3(0f, 2.1f, 1.55f), Quaternion.identity, 14, 0.4f, (0.2f, 0f, Coal), (0.2f, 0.5f, Coal), (0.36f, 0.82f, Brass), (0.36f, 0.9f, Coal), (0.2f, 0.9f, Coal), (0f, 0.7f, Coal));
            engine.Turned(new Vector3(0f, 2.1f, 0.6f), Quaternion.identity, 14, 0.7f, (0.28f, 0f, Brass), (0.28f, 0.22f, Brass), (0.16f, 0.42f, Brass), (0f, 0.46f, Brass));
            engine.Turned(new Vector3(0f, 1.95f, 2.2f), ahead, 14, 0.6f, 4f, (0.24f, 0f, Glow), (0.24f, 0.06f, Glow), (0f, 0.1f, Glow));
            engine.Turned(new Vector3(0f, 1.95f, 1.85f), ahead, 14, 0.6f, (0f, 0f, Brass), (0.3f, 0.05f, Brass), (0.3f, 0.38f, Brass), (0.24f, 0.38f, Brass));
            foreach (int x in new[] { -1, 1 }) engine.Box(new Vector3(x * 0.82f, 1.06f, 0.5f), new Vector3(0.42f, 0.62f, 2.6f), Red, null, 0.45f, 0f, 0.12f);
            for (int i = -4; i <= 4; i++) engine.Bar(new Vector3(i * 0.2f, 0.62f, 2.3f), new Vector3(i * 0.1f, 0.2f, 2.3f), 0.05f, 0.05f, Red, 5);
            engine.Box(new Vector3(0f, 1.3f, -1.4f), new Vector3(1.96f, 1.2f, 1.6f), Red, null, 0.45f);
            foreach (int x in new[] { -1, 1 }) foreach (float z in new[] { -2.1f, -0.7f }) engine.Box(new Vector3(x * 0.92f, 2.3f, z), new Vector3(0.12f, 0.9f, 0.12f), Red, null, 0.45f);
            engine.Box(new Vector3(0f, 2.3f, -0.68f), new Vector3(1.7f, 0.7f, 0.05f), Glow, null, 0.6f, 1.2f);
            engine.Box(new Vector3(0f, 2.82f, -1.4f), new Vector3(2.16f, 0.14f, 2f), green, null, 0.45f);
            engine.Box(new Vector3(0f, 2.92f, -1.4f), new Vector3(1.6f, 0.1f, 1.7f), green, null, 0.45f);
            // open carriages: three benches, a striped roof on four posts
            Chassis(wagon);
            foreach (int x in new[] { -1, 1 })
            {
                wagon.Box(new Vector3(x * 0.98f, 1.12f, 0f), new Vector3(0.1f, 0.76f, 4.4f), Navy, null, 0.45f);
                wagon.Box(new Vector3(x * 1.04f, 1.2f, 0f), new Vector3(0.04f, 0.16f, 4.4f), Brass, null, 0.6f);
                foreach (float z in new[] { -2.1f, 2.1f }) wagon.Box(new Vector3(x * 0.95f, 2.1f, z), new Vector3(0.09f, 1.4f, 0.09f), Brass, null, 0.6f);
                for (int i = -5; i <= 5; i++) wagon.Box(new Vector3(x * 1.06f, 2.6f, i * 0.4f), new Vector3(0.12f, 0.12f, 0.12f), i % 2 == 0 ? Gold : Rose, null, 0.4f, 3f);
            }
            foreach (float z in new[] { -1.5f, 0f, 1.5f })
            {
                wagon.Box(new Vector3(0f, 1.06f, z), new Vector3(1.84f, 0.16f, 0.5f), seat, null, 0.3f);
                wagon.Box(new Vector3(0f, 1.4f, z - 0.28f), new Vector3(1.84f, 0.6f, 0.1f), seat, null, 0.3f);
            }
            for (int i = 0; i < 9; i++)
            {
                float z = (i - 4) * 0.52f;
                foreach (int x in new[] { -1, 1 }) wagon.Box(new Vector3(x * 0.55f, 2.84f, z), new Vector3(1.16f, 0.08f, 0.52f), i % 2 == 0 ? Red : Cream, Quaternion.Euler(0f, 0f, -x * 14f), 0.3f, 0.2f);
            }
            wheel.Turned(Vector3.zero, Quaternion.Euler(0f, 0f, 90f), 16, 0.5f, (0f, -1.02f, Brass), (0.12f, -1.02f, Red), (0.4f, -0.96f, Coal), (0.45f, -0.96f, Coal), (0.45f, -0.78f, Coal), (0.08f, -0.78f, Coal), (0.08f, 0.78f, Coal), (0.45f, 0.78f, Coal), (0.45f, 0.96f, Coal), (0.4f, 0.96f, Red), (0.12f, 1.02f, Brass), (0f, 1.02f, Brass));
            foreach (int x in new[] { -1, 1 }) for (int i = 0; i < 4; i++) wheel.Box(new Vector3(x * 0.99f, 0f, 0f) + Quaternion.Euler(i * 90f, 0f, 0f) * new Vector3(0f, 0.25f, 0f), new Vector3(0.05f, 0.3f, 0.08f), Brass, Quaternion.Euler(i * 90f, 0f, 0f), 0.6f);
            Mesh e = Keep(engine.Loose("Engine"), Assets), w = Keep(wagon.Loose("Wagon"), Assets), axle = Keep(wheel.Loose("Axle"), Assets);
            var coat = CoatBaker.Coat(true);
            var cars = new ParkFairRig.Car[4];
            for (int i = 0; i < cars.Length; i++)
            {
                // as ParkFairRig goes: from -X round by -Z
                float angle = -5f * Mathf.Deg2Rad - i * pitch / Rail;
                Vector3 u = Vector3.left, v = Vector3.back;
                var shell = new GameObject(i == 0 ? "Train engine" : "Train carriage " + i);
                shell.transform.SetParent(root, false);
                shell.transform.SetLocalPositionAndRotation((u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * Rail, Quaternion.LookRotation(v * Mathf.Cos(angle) - u * Mathf.Sin(angle)));
                Show(shell.transform, "Body", i == 0 ? e : w, true, coat);
                var wheels = new List<Transform>();
                foreach (float z in new[] { -1.45f, 1.45f })
                {
                    var go = Show(shell.transform, "Wheels", axle, false, coat).transform;
                    go.localPosition = new Vector3(0f, 0.53f, z);
                    wheels.Add(go);
                }
                foreach (var t in shell.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                var box = shell.AddComponent<BoxCollider>();
                (box.center, box.size) = (new Vector3(0f, 1.5f, 0f), new Vector3(2.2f, 3f, 4.6f));
                CarParty.Surfaces.DriveSurfaceTag.Set(shell, Surface("Metal"));
                var body = shell.AddComponent<Rigidbody>();
                (body.isKinematic, body.useGravity) = (true, false);
                cars[i] = new ParkFairRig.Car { body = body, wheels = wheels.ToArray() };
            }
            return cars;
        }

        // ---------- the rides ----------

        static (Transform[] wheel, Transform[] cabins, Transform[] carousel) Rides(Transform root)
        {
            var coat = CoatBaker.Coat(true);
            var still = new Shape();
            var wheel = Wheel(root, still, coat, out var cabins);
            var carousel = Roundabout(root, still, coat);
            Swinging(root, still, coat);
            Hall(still);
            Flying(root, still, coat);
            Tower(still);
            foreach (var (x, z, r, a) in new[] { (26f, 78f, 7f, Aqua), (46f, 74f, 5f, Gold), (-14f, 80f, 9f, Red), (-36f, 76f, 5f, Violet), (84f, 12f, 6f, Rose), (-84f, 24f, 5f, Gold), (-34f, -74f, 6f, Aqua), (38f, -76f, 7f, Violet) })
            {
                // round tents with a lit mouth toward the lot
                var at = new Vector3(x, 0f, z);
                float face = Quaternion.LookRotation(-at).eulerAngles.y;
                const int sides = 20;
                for (int i = 0; i < sides; i++)
                {
                    float t = i * 360f / sides, u = t + 360f / sides, m = (t + u) * 0.5f;
                    bool open = Mathf.Abs(Mathf.DeltaAngle(m, face)) < 20f;
                    Facing(still, open ? Glow : i % 2 == 0 ? a : Cream, 0.2f, open ? 1.6f : 0.22f, At(m, 1f), at + At(t, r * 0.94f), at + At(u, r * 0.94f), at + At(u, r * 0.94f, r * 0.42f), at + At(t, r * 0.94f, r * 0.42f));
                }
                Tent(still, at, r * 1.06f, r * 0.42f, r * 1.05f, sides, a, Cream, 0.3f, 0f, false);
            }
            Show(root, "Rides", Keep(still.Loose("Rides"), Assets), false, coat);
            return (wheel, cabins, carousel);
        }

        static Transform Part(Transform root, string name, Mesh mesh, Vector3 at, params Material[] materials)
        {
            var go = Show(root, name, Keep(mesh, Assets), false, materials);
            go.transform.localPosition = at;
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            return go.transform;
        }

        static Transform[] Wheel(Transform root, Shape still, Material coat, out Transform[] cabins)
        {
            var s = new Shape();
            var bulbs = new Cells();
            const int spokes = 16;
            Vector3 On(float t, float r, float z) => new(Mathf.Sin(t * Mathf.Deg2Rad) * r, Mathf.Cos(t * Mathf.Deg2Rad) * r, z);
            foreach (float z in new[] { -1.4f, 1.4f })
            {
                for (int i = 0; i < 48; i++)
                {
                    s.Bar(On(i * 7.5f, WheelR, z), On(i * 7.5f + 7.5f, WheelR, z), 0.17f, 0.17f, Cream, 6, 0.5f);
                    if (i % 2 == 0) s.Bar(On(i * 7.5f, WheelR * 0.62f, z), On(i * 7.5f + 15f, WheelR * 0.62f, z), 0.11f, 0.11f, Rose, 5, 0.5f);
                    Bulb(bulbs, On(i * 7.5f + 3.75f, WheelR, z * 1.15f), 0.42f, i / 3);
                }
                for (int i = 0; i < spokes; i++)
                {
                    s.Bar(On(i * 22.5f, 1f, z * 1.3f), On(i * 22.5f, WheelR, z), 0.14f, 0.1f, i % 2 == 0 ? Cream : Rose, 6, 0.5f);
                    s.Bar(On(i * 22.5f, WheelR * 0.62f, z), On(i * 22.5f + 11.25f, WheelR, z), 0.07f, 0.07f, Cream, 4, 0.5f);
                    for (float r = 3f; r < WheelR - 0.6f; r += 1.45f) Bulb(bulbs, On(i * 22.5f, r, z * 1.24f), 0.34f, i % 2 == 0 ? 0 : 1 + Mathf.FloorToInt(r / 6f));
                }
                Star(s, new Vector3(0f, 0f, z * 1.75f), Quaternion.identity, 2.6f, Gold, 2.4f);
            }
            for (int i = 0; i < spokes; i++) s.Bar(On(i * 22.5f, WheelR, -1.6f), On(i * 22.5f, WheelR, 1.6f), 0.12f, 0.12f, Steel, 6, 0.5f);
            s.Turned(new Vector3(0f, 0f, -2.1f), Quaternion.Euler(90f, 0f, 0f), 20, 0.6f, (0f, 0f, Navy), (1.3f, 0f, Navy), (1.3f, 4.2f, Navy), (0f, 4.2f, Navy));
            // what carries it: two legs either side, a boarding deck with steps
            foreach (float z in new[] { -3.2f, 3.2f })
            {
                foreach (int x in new[] { -1, 1 })
                {
                    still.Bar(Hub + new Vector3(x * 12.5f, -26f, z * 1.7f), Hub + new Vector3(0f, 0f, z), 0.62f, 0.4f, Cream, 10, 0.5f);
                    still.Bar(Hub + new Vector3(x * 6.3f, -13.1f, z * 1.35f), Hub + new Vector3(x * 1.2f, -13.1f, z * 1.35f), 0.2f, 0.2f, Rose, 6, 0.5f);
                    still.Box(Hub + new Vector3(x * 12.5f, -25.7f, z * 1.7f), new Vector3(2.4f, 0.9f, 2.4f), Grey, null, 0.2f);
                }
                still.Turned(Hub + new Vector3(0f, 0f, z), Quaternion.Euler(90f, 0f, 0f), 16, 0.6f, (0f, -0.5f, Brass), (0.8f, -0.5f, Brass), (0.8f, 0.5f, Brass), (0f, 0.5f, Brass));
            }
            still.Box(Hub + new Vector3(0f, -25.5f, 0f), new Vector3(15f, 1f, 9f), Navy, null, 0.35f);
            still.Box(Hub + new Vector3(0f, -24.95f, 0f), new Vector3(15.4f, 0.14f, 9.4f), Wood, null, 0.3f);
            for (float x = -7f; x <= 7.1f; x += 1f) still.Box(Hub + new Vector3(x, -25f, 4.75f), Vector3.one * 0.3f, Gold, null, 0.4f, 3f);

            // cabins with a roof each, hung by their tops
            Color32[] colours = { Red, Aqua, Gold, Violet };
            var meshes = colours.Select((c, k) =>
            {
                var g = new Shape();
                g.Bar(new Vector3(0f, 0f, -1.2f), new Vector3(0f, 0f, 1.2f), 0.12f, 0.12f, Steel, 6, 0.5f);
                foreach (int z in new[] { -1, 1 }) g.Bar(new Vector3(0f, 0f, z * 0.9f), new Vector3(0f, -0.7f, z * 0.9f), 0.07f, 0.07f, Steel, 5, 0.5f);
                g.Turned(new Vector3(0f, -2.9f, 0f), Quaternion.identity, 12, 0.5f, (0f, 0f, c), (0.9f, 0f, c), (1.2f, 0.3f, c), (1.25f, 1f, c), (1.1f, 1f, Cream), (1.1f, 1.02f, Cream));
                g.Turned(new Vector3(0f, -1.9f, 0f), Quaternion.identity, 12, 0.7f, 0.9f, (1.05f, 0f, Glow), (1.05f, 0.95f, Glow));
                for (int i = 0; i < 6; i++) g.Bar(new Vector3(0f, -1.9f, 0f) + At(i * 60f, 1.1f), new Vector3(0f, -0.95f, 0f) + At(i * 60f, 1.1f), 0.06f, 0.06f, Cream, 4, 0.5f);
                g.Turned(new Vector3(0f, -0.95f, 0f), Quaternion.identity, 12, 0.4f, (0f, 0f, c), (1.4f, 0f, c), (1.4f, 0.1f, c), (0f, 0.55f, c));
                return Keep(g.Loose("Cabin" + k), Assets);
            }).ToArray();
            cabins = Enumerable.Range(0, spokes).Select(i =>
            {
                var go = Show(root, "Cabin", meshes[i % meshes.Length], false, coat);
                go.transform.localPosition = Hub + On(i * 22.5f, WheelR, 0f);
                GameObjectUtility.SetStaticEditorFlags(go, 0);
                return go.transform;
            }).ToArray();
            return new[]
            {
                Part(root, "Wheel", s.Loose("Wheel"), Hub, coat),
                Part(root, "Wheel bulbs", bulbs.Loose("WheelBulbs"), Hub, Bulbs("Wheel", root.TransformPoint(Hub), Vector3.forward, 0.07f, 3f, 0.4f, 0.5f, 0.25f, 5f)),
            };
        }

        static Transform[] Roundabout(Transform root, Shape still, Material coat)
        {
            var s = new Shape();
            var bulbs = new Cells();
            still.Turned(Carousel, Quaternion.identity, 32, 0.3f, (9f, -0.1f, Navy), (9f, 0.7f, Cream), (9.1f, 0.7f, Cream), (9.1f, 0.85f, Wood), (0f, 0.85f, Wood));
            for (int i = 0; i < 32; i++) still.Box(Carousel + At(i * 11.25f, 9.05f, 0.4f), new Vector3(0.24f, 0.24f, 0.12f), Gold, Quaternion.Euler(0f, i * 11.25f, 0f), 0.4f, 3f);
            s.Turned(Vector3.zero, Quaternion.identity, 32, 0.35f, (8.4f, 0.86f, Red), (8.4f, 1.05f, Wood), (0f, 1.05f, Wood));
            // the drum in the middle: mirrors in gold
            for (int i = 0; i < 10; i++)
            {
                float a = i * 36f, b = a + 36f;
                Facing(s, i % 2 == 0 ? Glow : Rose, 0.7f, i % 2 == 0 ? 1.2f : 0.3f, At(a + 18f, 1f), At(a, 2.2f, 1.05f), At(b, 2.2f, 1.05f), At(b, 2.2f, 5.2f), At(a, 2.2f, 5.2f));
                s.Box(At(a, 2.24f, 3.1f), new Vector3(0.2f, 4.2f, 0.2f), Brass, Quaternion.Euler(0f, a, 0f), 0.7f);
            }
            Color32[] coats = { Cream, new(120, 74, 48, 255), new(60, 52, 60, 255), new(206, 170, 120, 255) };
            for (int i = 0; i < 16; i++)
            {
                float t = i * 22.5f, r = i % 2 == 0 ? 7f : 5f, y = 2.1f + (i % 3) * 0.28f;
                var turn = Quaternion.Euler(0f, t + 90f, 0f);
                Vector3 at = At(t, r, y);
                Vector3 P(float x, float h, float z) => at + turn * new Vector3(x, h, z);
                s.Bar(At(t, r, 1.05f), At(t, r, 5.2f), 0.05f, 0.05f, Brass, 6, 0.7f);
                var hide = coats[i % coats.Length];
                var trim = i % 2 == 0 ? Red : Aqua;
                // a horse at full stretch: barrel, neck, head, legs, tail, saddle
                s.Turned(P(0f, 0f, -0.75f), turn * Quaternion.Euler(90f, 0f, 0f), 8, 0.4f, (0f, 0f, hide), (0.3f, 0.12f, hide), (0.34f, 0.5f, hide), (0.3f, 0.95f, hide), (0.33f, 1.3f, hide), (0f, 1.5f, hide));
                s.Bar(P(0f, 0.1f, 0.55f), P(0f, 0.85f, 1f), 0.25f, 0.16f, hide, 7, 0.4f);
                s.Bar(P(0f, 0.86f, 0.92f), P(0f, 0.62f, 1.42f), 0.17f, 0.09f, hide, 7, 0.4f);
                s.Box(P(0f, 0.62f, 0.66f), new Vector3(0.1f, 0.8f, 0.2f), trim, turn * Quaternion.Euler(30f, 0f, 0f), 0.3f);
                foreach (int x in new[] { -1, 1 })
                {
                    s.Bar(P(x * 0.18f, -0.15f, 0.5f), P(x * 0.18f, -0.5f, 0.98f), 0.1f, 0.07f, hide, 5, 0.4f);
                    s.Bar(P(x * 0.18f, -0.5f, 0.98f), P(x * 0.18f, -0.85f, 0.8f), 0.07f, 0.07f, hide, 5, 0.4f);
                    s.Bar(P(x * 0.18f, -0.15f, -0.5f), P(x * 0.18f, -0.75f, -1.02f), 0.11f, 0.07f, hide, 5, 0.4f);
                }
                s.Bar(P(0f, 0.15f, -0.72f), P(0f, -0.35f, -1.2f), 0.1f, 0.04f, trim, 5, 0.3f);
                s.Box(P(0f, 0.32f, -0.05f), new Vector3(0.62f, 0.16f, 0.66f), trim, turn, 0.4f);
            }
            Tent(s, Vector3.zero, 9f, 5.7f, 8.8f, 28, Red, Cream, 0.4f);
            s.Turned(Vector3.up * 5.2f, Quaternion.identity, 28, 0.5f, (8.9f, 0f, Navy), (8.95f, 0.5f, Brass), (8.9f, 0.55f, Brass));
            for (int i = 0; i < 56; i++) Bulb(bulbs, At(i * 6.43f, 9.06f, 5.42f), 0.26f, i / 4);
            for (int i = 0; i < 14; i++) for (int k = 1; k < 5; k++) Bulb(bulbs, At(i * 25.7f, 9f - k * 1.7f, 5.95f + k * 0.52f), 0.22f, i);
            return new[]
            {
                Part(root, "Carousel", s.Loose("Carousel"), Carousel, coat),
                Part(root, "Carousel bulbs", bulbs.Loose("CarouselBulbs"), Carousel, Bulbs("Carousel", root.TransformPoint(Carousel), Vector3.up, 0f, 4f, 0.8f, 0.5f, 0.3f)),
            };
        }

        // a ship on an axle, rocking
        static void Swinging(Transform root, Shape still, Material coat)
        {
            const float high = 12.5f;
            foreach (int x in new[] { -1, 1 })
            {
                foreach (int z in new[] { -1, 1 }) still.Bar(Ship + new Vector3(x * 3.4f, 0f, z * 6f), Ship + new Vector3(x * 2.7f, high, 0f), 0.42f, 0.3f, Aqua, 10, 0.5f);
                still.Bar(Ship + new Vector3(x * 3f, 6.4f, -3f), Ship + new Vector3(x * 3f, 6.4f, 3f), 0.18f, 0.18f, Cream, 6, 0.5f);
                Star(still, Ship + new Vector3(x * 3.4f, high + 0.2f, 0f), Quaternion.Euler(0f, 90f, 0f), 1.7f, Gold, 2.6f);
                for (int i = 1; i < 9; i++) foreach (int z in new[] { -1, 1 }) still.Box(Vector3.Lerp(Ship + new Vector3(x * 3.85f, 0.4f, z * 6f), Ship + new Vector3(x * 3.1f, high, 0f), i / 9f), Vector3.one * 0.3f, i % 2 == 0 ? Rose : Gold, null, 0.4f, 3.2f);
            }
            still.Bar(Ship + new Vector3(-3f, high, 0f), Ship + new Vector3(3f, high, 0f), 0.34f, 0.34f, Steel, 10, 0.5f);
            still.Box(Ship + Vector3.up * 0.3f, new Vector3(9f, 0.6f, 15f), Navy, null, 0.3f);
            var s = new Shape();
            // hull: ribs from stern to bow, 0 at the axle
            (float z, float half, float keel, float rail)[] ribs = { (-6.6f, 1.1f, -7.2f, -5.2f), (-5f, 1.6f, -8.7f, -6.4f), (-2.5f, 1.9f, -9.7f, -7.4f), (0f, 2f, -10f, -7.7f), (2.5f, 1.9f, -9.7f, -7.4f), (5f, 1.4f, -8.8f, -6.3f), (7f, 0.3f, -7f, -4.6f) };
            for (int i = 0; i < ribs.Length - 1; i++)
            {
                var (p, q) = (ribs[i], ribs[i + 1]);
                foreach (int x in new[] { -1, 1 })
                {
                    Vector3 V((float z, float half, float keel, float rail) r, float t) => new(x * r.half * Mathf.Lerp(0.35f, 1f, Mathf.Sqrt(t)), Mathf.Lerp(r.keel, r.rail, t), r.z);
                    foreach (var (t0, t1, c, l) in new[] { (0f, 0.45f, new Color32(112, 60, 40, 255), 0f), (0.45f, 0.62f, Gold, 0.8f), (0.62f, 1f, new Color32(150, 78, 46, 255), 0f) })
                        Facing(s, c, 0.4f, l, new Vector3(x, 0f, 0f), V(p, t0), V(q, t0), V(q, t1), V(p, t1));
                    s.Bar(new Vector3(x * p.half, p.rail, p.z), new Vector3(x * q.half, q.rail, q.z), 0.12f, 0.12f, Brass, 6, 0.6f);
                    s.Box(Vector3.Lerp(new Vector3(x * p.half, p.rail + 0.2f, p.z), new Vector3(x * q.half, q.rail + 0.2f, q.z), 0.5f), Vector3.one * 0.26f, Rose, null, 0.4f, 3.2f);
                }
                Facing(s, new Color32(112, 60, 40, 255), 0.4f, 0f, Vector3.down, new Vector3(-p.half * 0.35f, p.keel, p.z), new Vector3(q.half * -0.35f, q.keel, q.z), new Vector3(q.half * 0.35f, q.keel, q.z), new Vector3(p.half * 0.35f, p.keel, p.z));
                Facing(s, Wood, 0.3f, 0f, Vector3.up, new Vector3(-p.half, p.rail - 0.6f, p.z), new Vector3(-q.half, q.rail - 0.6f, q.z), new Vector3(q.half, q.rail - 0.6f, q.z), new Vector3(p.half, p.rail - 0.6f, p.z));
                s.Box(new Vector3(0f, (p.rail + q.rail) * 0.5f - 0.15f, (p.z + q.z) * 0.5f), new Vector3(p.half + q.half - 0.5f, 0.7f, 0.2f), Red, null, 0.3f);
            }
            Facing(s, new Color32(150, 78, 46, 255), 0.4f, 0f, Vector3.back, new Vector3(-1.1f, -5.2f, -6.6f), new Vector3(1.1f, -5.2f, -6.6f), new Vector3(0.4f, -7.2f, -6.6f), new Vector3(-0.4f, -7.2f, -6.6f));
            foreach (int z in new[] { -1, 1 }) foreach (int x in new[] { -1, 1 }) s.Bar(new Vector3(x * 1.9f, 0f, 0f), new Vector3(x * 1.7f, -6.9f, z * 3.6f), 0.18f, 0.16f, Cream, 7, 0.5f);
            s.Bar(new Vector3(0f, -4.8f, 6.9f), new Vector3(0f, -3.4f, 8.4f), 0.16f, 0.08f, Gold, 6, 0.6f);
            Part(root, "Swinging ship", s.Loose("SwingingShip"), Ship + Vector3.up * high, coat).gameObject.AddComponent<DriftWave>().Configure(Vector3.right, 42f, 6.5f, 1.2f);
        }

        // dodgems: an open hall with a lit floor
        static void Hall(Shape s)
        {
            var at = Dodgems;
            const float w = 24f, d = 15f;
            var turn = Quaternion.Euler(0f, 55f, 0f);
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            s.Box(P(0f, 0.3f, 0f), new Vector3(w, 0.6f, d), Navy, turn, 0.3f);
            s.Box(P(0f, 0.63f, 0f), new Vector3(w - 1.4f, 0.08f, d - 1.4f), new Color32(70, 84, 120, 255), turn, 0.8f, 0.2f);
            for (int i = 0; i < 5; i++)
                foreach (int z in new[] { -1, 1 })
                {
                    s.Box(P((i - 2) * (w - 1f) / 4f, 2.9f, z * (d - 0.8f) * 0.5f), new Vector3(0.5f, 4.6f, 0.5f), i % 2 == 0 ? Rose : Aqua, turn, 0.45f);
                }
            s.Box(P(0f, 5.5f, 0f), new Vector3(w + 1.4f, 0.9f, d + 1.4f), Violet, turn, 0.4f);
            s.Box(P(0f, 6.1f, 0f), new Vector3(w + 0.6f, 0.4f, d + 0.6f), Cream, turn, 0.4f);
            for (int i = 0; i < 4; i++) s.Box(P((i - 1.5f) * 5.6f, 5f, 0f), new Vector3(4.6f, 0.1f, 0.6f), Glow, turn, 0.4f, 3.4f);
            for (int i = 0; i < 26; i++) foreach (int z in new[] { -1, 1 }) s.Box(P((i - 12.5f) * 0.97f, 5.5f, z * (d * 0.5f + 0.76f)), Vector3.one * 0.3f, i % 2 == 0 ? Gold : Rose, turn, 0.4f, 3.2f);
            for (int i = 0; i < 16; i++) foreach (int x in new[] { -1, 1 }) s.Box(P(x * (w * 0.5f + 0.76f), 5.5f, (i - 7.5f) * 1f), Vector3.one * 0.3f, i % 2 == 0 ? Gold : Rose, turn, 0.4f, 3.2f);
            // two of the cars on the roof's edge as a sign, the rest on the floor
            Color32[] paints = { Red, Aqua, Gold, Violet, Rose, Green, Amber };
            for (int i = 0; i < 9; i++)
            {
                bool sign = i > 6;
                var q = turn * Quaternion.Euler(sign ? -14f : 0f, i * 137f * (sign ? 0f : 1f) + (sign ? 90f * (i == 7 ? 1f : -1f) : 0f), 0f);
                var m = sign ? P(i == 7 ? -3f : 3f, 6.9f, d * 0.5f - 0.6f) : P(Mathf.Sin(i * 2.4f) * 8.4f, 0.7f, Mathf.Cos(i * 2.4f) * 4.4f);
                float size = sign ? 1.7f : 1f;
                Vector3 Q(float x, float y, float z) => m + q * new Vector3(x, y, z) * size;
                var paint = paints[i % paints.Length];
                if (sign) foreach (float z in new[] { -0.6f, 0.6f }) s.Bar(new Vector3(Q(0f, 0f, z).x, 6.2f, Q(0f, 0f, z).z), Q(0f, 0.2f, z), 0.16f, 0.16f, Steel, 6, 0.5f);
                s.Box(Q(0f, 0.18f, 0f), new Vector3(1.36f, 0.26f, 2.1f) * size, Coal, q, 0.3f);
                s.Box(Q(0f, 0.48f, 0.42f), new Vector3(1.16f, 0.46f, 1f) * size, paint, q, 0.7f, sign ? 0.3f : 0f, 0.2f);
                s.Box(Q(0f, 0.62f, -0.72f), new Vector3(1.16f, 0.76f, 0.44f) * size, paint, q, 0.7f, sign ? 0.3f : 0f, 0.2f);
                foreach (int x in new[] { -1, 1 }) s.Box(Q(x * 0.36f, 0.48f, 0.94f), new Vector3(0.2f, 0.2f, 0.08f) * size, Glow, q, 0.5f, 3f);
                if (!sign) s.Bar(Q(0f, 0.6f, -0.86f), new Vector3(Q(0f, 0f, -0.86f).x, 5f, Q(0f, 0f, -0.86f).z), 0.04f, 0.04f, Steel, 4, 0.5f);
            }
        }

        // chairs on chains, flung out as their crown turns
        static void Flying(Transform root, Shape still, Material coat)
        {
            still.Turned(Chairs, Quaternion.identity, 24, 0.3f, (6f, -0.1f, Navy), (6f, 0.5f, Cream), (0f, 0.5f, Wood));
            still.Turned(Chairs, Quaternion.identity, 14, 0.45f, (1.5f, 0.5f, Rose), (1f, 4f, Cream), (0.8f, 9.5f, Cream), (0f, 9.5f, Cream));
            for (int i = 0; i < 5; i++) for (int k = 0; k < 10; k++) still.Box(Chairs + At(k * 36f + i * 14f, 1.2f - i * 0.1f, 2.4f + i * 1.4f), Vector3.one * 0.26f, k % 2 == 0 ? Gold : Aqua, null, 0.4f, 3.2f);
            var s = new Shape();
            Tent(s, Vector3.zero, 6.2f, 0.4f, 2.8f, 20, Aqua, Cream, 0.45f);
            s.Turned(Vector3.zero, Quaternion.identity, 20, 0.5f, (1f, -0.5f, Brass), (6.1f, 0f, Navy), (6.1f, 0.4f, Navy));
            for (int i = 0; i < 40; i++) s.Box(At(i * 9f, 6.2f, 0.2f), Vector3.one * 0.26f, i % 2 == 0 ? Gold : Rose, null, 0.4f, 3.4f);
            for (int i = 0; i < 14; i++)
            {
                float t = i * 25.7f;
                Vector3 a = At(t, 5.8f, 0f), b = At(t, 8.6f, -5f);
                var turn = Quaternion.Euler(0f, t + 90f, 0f) * Quaternion.Euler(0f, 0f, -29f);
                foreach (int k in new[] { -1, 1 }) s.Bar(a, b + turn * new Vector3(0f, 0.7f, k * 0.26f), 0.03f, 0.03f, Steel, 3, 0.5f);
                s.Box(b, new Vector3(0.6f, 0.1f, 0.6f), i % 2 == 0 ? Red : Gold, turn, 0.5f);
                s.Box(b + turn * new Vector3(0f, 0.35f, -0.28f), new Vector3(0.6f, 0.7f, 0.08f), i % 2 == 0 ? Red : Gold, turn, 0.5f);
            }
            Part(root, "Flying chairs", s.Loose("FlyingChairs"), Chairs + Vector3.up * 9.6f, coat).gameObject.AddComponent<DriftSpin>().Configure(Vector3.up, 34f, 0f);
        }

        // the park's old parachute tower: a tapering shaft, a gallery on top, two canopies on their wires
        static void Tower(Shape s)
        {
            const float high = 46f;
            Color32 plaster = new(226, 220, 206, 255), shade = new(176, 170, 164, 255);
            Vector3 P(float x, float y, float z) => Parachutes + new Vector3(x, y, z);
            s.Box(P(0f, 1.6f, 0f), new Vector3(9f, 3.4f, 9f), shade, null, 0.2f);
            for (int i = 0; i < 8; i++)
            {
                float y = 3.2f + i * 5.2f, half = Mathf.Lerp(2.6f, 1.7f, i / 8f);
                s.Box(P(0f, y + 2.6f, 0f), new Vector3(half * 2f, 5.2f, half * 2f), plaster, null, 0.2f, 0f, 0.045f);
                s.Box(P(0f, y + 5.1f, 0f), new Vector3(half * 2f + 0.3f, 0.24f, half * 2f + 0.3f), shade, null, 0.2f);
                foreach (var d in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left }) s.Box(P(0f, y + 2.7f, 0f) + d * (half - 0.03f), new Vector3(0.7f, 3f, 0.7f) - new Vector3(Mathf.Abs(d.x), 0f, Mathf.Abs(d.z)) * 0.5f, Glow, null, 0.6f, 1.5f);
            }
            s.Turned(P(0f, high - 1.6f, 0f), Quaternion.identity, 20, 0.3f, (1.8f, 0f, shade), (4.6f, 1.6f, plaster), (4.6f, 2.8f, plaster), (4.3f, 2.8f, plaster), (4.3f, 1.8f, shade), (0f, 1.8f, shade));
            for (int i = 0; i < 20; i++) s.Box(P(0f, high + 0.5f, 0f) + At(i * 18f, 4.66f), Vector3.one * 0.34f, Gold, null, 0.4f, 3.2f);
            s.Turned(P(0f, high, 0f), Quaternion.identity, 12, 0.3f, (1.3f, 0f, plaster), (1.3f, 3.2f, plaster), (1.7f, 3.2f, shade), (0f, 4.6f, shade));
            s.Bar(P(0f, high + 4.4f, 0f), P(0f, high + 9f, 0f), 0.2f, 0.1f, Steel, 8, 0.5f);
            s.Turned(P(0f, high + 9.2f, 0f), Quaternion.identity, 10, 0.5f, 4f, (0f, -0.4f, Red), (0.4f, 0f, Red), (0f, 0.4f, Red));
            foreach (int k in new[] { -1, 1 })
            {
                var out1 = new Vector3(k, 0f, -0.6f * k).normalized;
                Vector3 tip = P(0f, high + 2.4f, 0f) + out1 * 10f;
                s.Bar(P(0f, high + 2.4f, 0f), tip, 0.26f, 0.18f, Steel, 6, 0.5f);
                s.Bar(P(0f, high + 4.6f, 0f), tip, 0.08f, 0.08f, Steel, 4, 0.5f);
                float y = k > 0 ? 24f : 33f;
                Vector3 c = new(tip.x, y, tip.z);
                s.Bar(tip, c + Vector3.up * 3f, 0.05f, 0.05f, Coal, 4, 0.3f);
                for (int i = 0; i < 16; i++)
                {
                    float t0 = i * 22.5f, t1 = t0 + 22.5f, m = t0 + 11.25f;
                    var colour = i % 2 == 0 ? (k > 0 ? Red : Aqua) : Cream;
                    (float r, float h)[] dome = { (3.4f, 0f), (3f, 1.5f), (1.8f, 2.6f), (0f, 3.05f) };
                    for (int j = 0; j < 3; j++)
                    {
                        var ring = j == 2 ? new[] { c + At(t0, dome[j].r, dome[j].h), c + At(t1, dome[j].r, dome[j].h), c + Vector3.up * dome[3].h } : new[] { c + At(t0, dome[j].r, dome[j].h), c + At(t1, dome[j].r, dome[j].h), c + At(t1, dome[j + 1].r, dome[j + 1].h), c + At(t0, dome[j + 1].r, dome[j + 1].h) };
                        Facing(s, colour, 0.2f, 0.45f, At(m, 1f) + Vector3.up, ring.ToArray());
                        Facing(s, colour, 0.2f, 0.7f, -At(m, 1f) - Vector3.up, ring.ToArray());
                    }
                    if (i % 4 == 0) s.Bar(c + At(t0, 3.4f), c + Vector3.down * 3.4f, 0.03f, 0.03f, Coal, 3, 0.3f);
                }
                s.Box(c + Vector3.down * 3.7f, new Vector3(1f, 0.5f, 0.5f), Navy, null, 0.4f);
            }
        }
    }
}
