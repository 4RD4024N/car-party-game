using System.Collections.Generic;
using System.IO;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    /// <summary>Articulated trucks at real size (16 m, the front along +Z, the ground at 0) in the maps' shared coat: a box trailer and a tanker. The body is one
    /// mesh, each axle another, named as <see cref="CarParty.Modes.ParkStopRig"/> turns them.</summary>
    public static class ParkTrucks
    {
        const string Folder = "Assets/_Game/ParkGen/Kit", Meshes = Folder + "/ParkTrucks.asset";
        const float Radius = 0.52f;
        static readonly float[] Axles = { 6.3f, 2.8f, -3.9f, -5.2f, -6.5f };

        public static GameObject[] Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            return new[]
            {
                Truck("Truck_Box_Red", new Color32(186, 44, 38, 255), new Color32(226, 224, 214, 255), new Color32(186, 44, 38, 255), false),
                Truck("Truck_Box_Blue", new Color32(232, 230, 222, 255), new Color32(36, 86, 148, 255), new Color32(236, 180, 60, 255), false),
                Truck("Truck_Tank", new Color32(28, 104, 116, 255), new Color32(206, 210, 210, 255), new Color32(236, 120, 40, 255), true),
            };
        }

        static GameObject Truck(string name, Color32 cab, Color32 load, Color32 stripe, bool tank)
        {
            var body = new Shape();
            Cab(body, cab);
            Frame(body);
            if (tank) Tank(body, load, stripe);
            else Trailer(body, load, stripe);
            var go = new GameObject(name);
            var coat = CoatBaker.Coat();
            Part(go.transform, "Body", Keep(body.Loose(name), Meshes), coat, true);
            var wheels = new Shape();
            foreach (float side in new[] { -1f, 1f }) Wheel(wheels, side);
            var mesh = Keep(wheels.Loose("Truck_Axle"), Meshes);
            for (int i = 0; i < Axles.Length; i++)
                Part(go.transform, "Truck_wheel_" + (i + 1), mesh, coat, false).transform.localPosition = new Vector3(0f, Radius, Axles[i]);
            string path = $"{Folder}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static GameObject Part(Transform parent, string name, Mesh mesh, Material coat, bool shadow)
        {
            var go = Show(parent, name, mesh, shadow, coat);
            // small on the screen: gone, and no shadow of its own long before
            return go;
        }

        static void Wheel(Shape s, float side)
        {
            var turn = Quaternion.Euler(0f, 0f, side > 0f ? -90f : 90f);
            var rim = new Color32(188, 192, 196, 255);
            var tyre = new Color32(30, 31, 34, 255);
            s.Turned(new Vector3(side * 0.86f, 0f, 0f), turn, 18, 0.2f, (0.3f, 0f, tyre), (Radius - 0.05f, 0f, tyre), (Radius, 0.06f, tyre), (Radius, 0.32f, tyre), (Radius - 0.05f, 0.4f, tyre), (0.33f, 0.4f, rim),
                (0.3f, 0.36f, rim), (0.26f, 0.28f, rim), (0.14f, 0.3f, rim), (0.13f, 0.39f, rim), (0f, 0.4f, rim));
        }

        // a side profile (z, y) as wide as asked
        static void Side(Shape s, float wide, Color32 colour, float smooth, params Vector2[] p) => s.Slab(Vector3.zero, p, wide, colour, Quaternion.Euler(0f, -90f, 0f), smooth);

        static void Cab(Shape s, Color32 paint)
        {
            const float w = 2.46f, h = w * 0.5f;
            // lower body, then the narrower house, the roof and its spoiler
            Side(s, w, paint, 0.7f, new(5.55f, 0.95f), new(7.94f, 0.95f), new(8f, 1.25f), new(7.96f, 2.05f), new(5.55f, 2.05f));
            Side(s, w - 0.06f, paint, 0.7f, new(5.55f, 2.05f), new(7.95f, 2.05f), new(7.55f, 3.12f), new(5.55f, 3.12f));
            Side(s, w - 0.1f, paint, 0.7f, new(5.55f, 3.12f), new(7.55f, 3.12f), new(7.3f, 3.42f), new(6.6f, 3.52f), new(5.55f, 3.52f));
            Side(s, w - 0.3f, paint, 0.7f, new(5.6f, 3.52f), new(6.7f, 3.52f), new(5.75f, 3.98f), new(5.6f, 3.98f));
            // windscreen and side windows in dark glass, a hair off the sheet
            Vector3 low = new(0f, 2.16f, 7.925f), high = new(0f, 3.02f, 7.603f);
            Vector3 X(Vector3 p, float x) => new(x, p.y, p.z);
            s.Face(Glass, 0.92f, 0f, X(low, h - 0.14f), X(high, h - 0.2f), X(high, -h + 0.2f), X(low, -h + 0.14f));
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (h - 0.018f);
                var pane = new[] { new Vector3(x, 2.2f, 6.55f), new Vector3(x, 2.2f, 7.72f), new Vector3(x, 2.98f, 7.42f), new Vector3(x, 2.98f, 6.55f) };
                if (side > 0f) System.Array.Reverse(pane);
                s.Face(Glass, 0.92f, 0f, pane);
                // door's edges, its handle, steps, mirror on two arms
                s.Box(new Vector3(side * (h + 0.004f), 1.95f, 6.5f), new Vector3(0.012f, 2f, 0.03f), Coal);
                s.Box(new Vector3(side * (h + 0.02f), 1.86f, 6.72f), new Vector3(0.05f, 0.06f, 0.24f), Coal);
                s.Box(new Vector3(side * (h - 0.06f), 0.66f, 7.2f), new Vector3(0.26f, 0.5f, 0.62f), Coal);
                s.Box(new Vector3(side * (h + 0.17f), 2.62f, 7.78f), new Vector3(0.24f, 0.72f, 0.14f), Coal, Quaternion.Euler(0f, side * -12f, 0f), 0.4f);
                s.Box(new Vector3(side * (h + 0.02f), 2.9f, 7.68f), new Vector3(0.3f, 0.06f, 0.06f), Coal);
                // lamps: head, corner, fog
                s.Box(new Vector3(side * 0.86f, 1.16f, 8.005f), new Vector3(0.5f, 0.24f, 0.05f), Coal, null, 0.7f);
                s.Box(new Vector3(side * 0.88f, 1.17f, 8.02f), new Vector3(0.4f, 0.16f, 0.05f), new Color32(255, 246, 224, 255), null, 0.6f, 1.4f);
                s.Box(new Vector3(side * 1.18f, 1.17f, 7.97f), new Vector3(0.1f, 0.18f, 0.12f), Amber, null, 0.6f, 0.5f);
                s.Box(new Vector3(side * 0.78f, 0.62f, 8.045f), new Vector3(0.28f, 0.12f, 0.03f), Pale, null, 0.8f);
                // front wheel arch
                Arch(s, side, Axles[0], paint);
            }
            // grille, badge bar, bumper, visor
            s.Box(new Vector3(0f, 1.66f, 7.985f), new Vector3(1.9f, 0.62f, 0.05f), Coal, null, 0.45f);
            for (int i = 0; i < 4; i++) s.Box(new Vector3(0f, 1.44f + i * 0.145f, 8.01f), new Vector3(1.8f, 0.05f, 0.05f), Pale, null, 0.75f);
            s.Box(new Vector3(0f, 0.68f, 7.86f), new Vector3(2.5f, 0.5f, 0.34f), Pale, null, 0.5f);
            s.Box(new Vector3(0f, 0.44f, 7.84f), new Vector3(2.3f, 0.1f, 0.3f), Coal);
            s.Box(new Vector3(0f, 0.7f, 8.04f), new Vector3(0.62f, 0.16f, 0.02f), Cream, null, 0.4f);
            s.Box(new Vector3(0f, 3.16f, 7.68f), new Vector3(2.3f, 0.12f, 0.36f), Coal, Quaternion.Euler(14f, 0f, 0f), 0.6f);
            foreach (float x in new[] { -0.85f, -0.28f, 0.28f, 0.85f }) s.Box(new Vector3(x, 3.52f, 7.1f), new Vector3(0.18f, 0.08f, 0.1f), Amber, Quaternion.Euler(8f, 0f, 0f), 0.5f, 1.2f);
            foreach (float side in new[] { -1f, 1f }) s.Bar(new Vector3(side * 0.98f, 1f, 5.35f), new Vector3(side * 0.98f, 3.5f, 5.35f), 0.09f, 0.09f, Pale, 8, 0.85f);
        }

        static void Arch(Shape s, float side, float axle, Color32 colour)
        {
            const int n = 6;
            const float r = 0.64f;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * i / n, b = Mathf.PI * (i + 1f) / n;
                Vector3 On(float t) => new(side * 1.12f, Radius + Mathf.Sin(t) * r, axle + Mathf.Cos(t) * r);
                Vector3 p = On(a), q = On(b);
                s.Box((p + q) * 0.5f, new Vector3(0.36f, 0.05f, Vector3.Distance(p, q) + 0.03f), Coal, Quaternion.LookRotation(q - p), 0.3f);
            }
        }

        static void Frame(Shape s)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                s.Box(new Vector3(side * 0.42f, 0.86f, 4.3f), new Vector3(0.14f, 0.26f, 6.6f), Coal);
                s.Box(new Vector3(side * 0.42f, 1f, -2.9f), new Vector3(0.14f, 0.24f, 9.8f), Coal);
                // fuel tank and air tanks behind the front axle, mudguards over the driven one
                s.Bar(new Vector3(side * 0.95f, 0.72f, 3.75f), new Vector3(side * 0.95f, 0.72f, 5.15f), 0.31f, 0.31f, Pale, 12, 0.8f);
                s.Bar(new Vector3(side * 0.95f, 0.72f, 5.1f), new Vector3(side * 0.95f, 0.72f, 3.74f), 0.31f, 0.31f, Pale, 12, 0.8f);
                Arch(s, side, Axles[1], Coal);
                // side guards and legs of the trailer
                s.Box(new Vector3(side * 1.18f, 0.78f, -0.7f), new Vector3(0.05f, 0.42f, 4.6f), Pale, null, 0.5f);
                s.Box(new Vector3(side * 0.7f, 0.62f, 1.1f), new Vector3(0.14f, 0.9f, 0.18f), Coal);
                // tail lamps
                s.Box(new Vector3(side * 0.92f, 0.86f, -7.94f), new Vector3(0.5f, 0.2f, 0.08f), Red, null, 0.5f, 1.3f);
                s.Box(new Vector3(side * 0.6f, 0.86f, -7.945f), new Vector3(0.14f, 0.2f, 0.08f), Amber, null, 0.5f, 0.6f);
                for (int i = 0; i < 3; i++) Arch(s, side, Axles[2 + i], Coal);
            }
            s.Box(new Vector3(0f, 0.6f, -7.86f), new Vector3(2.3f, 0.16f, 0.12f), Pale, null, 0.4f);
            s.Box(new Vector3(0f, 0.86f, -7.9f), new Vector3(0.5f, 0.16f, 0.06f), Cream, null, 0.4f);
        }

        static void Trailer(Shape s, Color32 paint, Color32 stripe)
        {
            const float w = 2.5f, y0 = 1.14f, y1 = 4f, z0 = -7.98f, z1 = 4.95f;
            var frame = new Color32(196, 198, 196, 255);
            s.Box(new Vector3(0f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(w - 0.06f, y1 - y0 - 0.04f, z1 - z0 - 0.04f), paint, null, 0.45f);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * w * 0.5f;
                foreach (float y in new[] { y0 + 0.07f, y1 - 0.06f }) s.Box(new Vector3(x - side * 0.03f, y, (z0 + z1) * 0.5f), new Vector3(0.08f, 0.14f, z1 - z0), frame, null, 0.55f);
                foreach (float z in new[] { z0 + 0.05f, z1 - 0.05f }) s.Box(new Vector3(x - side * 0.03f, (y0 + y1) * 0.5f, z), new Vector3(0.09f, y1 - y0, 0.12f), frame, null, 0.55f);
                // the sheet's ribs and a leaning band of colour
                for (int i = 1; i < 16; i++) s.Box(new Vector3(x - side * 0.02f, (y0 + y1) * 0.5f, Mathf.Lerp(z0, z1, i / 16f)), new Vector3(0.05f, y1 - y0 - 0.26f, 0.05f), paint, null, 0.45f);
                foreach (var (from, wide) in new[] { (2.3f, 1.5f), (0.2f, 0.7f) })
                {
                    var p = new[] { new Vector3(x + side * 0.012f, y0 + 0.16f, from), new Vector3(x + side * 0.012f, y0 + 0.16f, from + wide), new Vector3(x + side * 0.012f, y1 - 0.15f, from + wide + 1.3f), new Vector3(x + side * 0.012f, y1 - 0.15f, from + 1.3f) };
                    if (side > 0f) System.Array.Reverse(p);
                    s.Face(stripe, 0.45f, 0f, p);
                }
                for (int i = 0; i < 5; i++) s.Box(new Vector3(x, y0 + 0.02f, Mathf.Lerp(z0 + 1f, z1 - 1f, i / 4f)), new Vector3(0.04f, 0.07f, 0.16f), Amber, null, 0.5f, 0.8f);
            }
            // rear doors
            s.Box(new Vector3(0f, (y0 + y1) * 0.5f, z0), new Vector3(0.04f, y1 - y0 - 0.2f, 0.05f), Coal);
            foreach (float x in new[] { -0.85f, -0.35f, 0.35f, 0.85f }) s.Box(new Vector3(x, (y0 + y1) * 0.5f, z0 - 0.02f), new Vector3(0.05f, y1 - y0 - 0.2f, 0.05f), frame, null, 0.6f);
            s.Box(new Vector3(0f, y1 - 0.4f, z1 + 0.16f), new Vector3(1.8f, 0.6f, 0.36f), Pale, null, 0.4f);
        }

        static void Tank(Shape s, Color32 paint, Color32 stripe)
        {
            const int n = 14;
            const float z0 = -7.8f, z1 = 4.8f, y = 2.42f, rx = 1.24f, ry = 1.18f;
            Vector3 On(int i, float z, float k) => new(Mathf.Cos(i * 2f * Mathf.PI / n) * rx * k, y + Mathf.Sin(i * 2f * Mathf.PI / n) * ry * k, z);
            void Tube(float za, float zb, float ka, float kb, Color32 colour)
            {
                for (int i = 0; i < n; i++) s.Face(colour, 0.78f, 0f, On(i, za, ka), On(i + 1, za, ka), On(i + 1, zb, kb), On(i, zb, kb));
            }
            Tube(z0 + 0.25f, z1 - 0.25f, 1f, 1f, paint);
            Tube(z0, z0 + 0.25f, 0.82f, 1f, paint);
            Tube(z1 - 0.25f, z1, 1f, 0.82f, paint);
            var back = new Vector3[n];
            var front = new Vector3[n];
            for (int i = 0; i < n; i++) (back[i], front[n - 1 - i]) = (On(n - i, z0, 0.82f), On(n - i, z1, 0.82f));
            s.Face(paint, 0.78f, 0f, back);
            s.Face(paint, 0.78f, 0f, front);
            foreach (float z in new[] { -6f, -3f, 0f, 3f }) { Tube(z - 0.05f, z + 0.05f, 1.02f, 1.02f, Pale); }
            Tube(-4.4f, -3.9f, 1.012f, 1.012f, stripe);
            Tube(1.2f, 2.2f, 1.012f, 1.012f, stripe);
            s.Box(new Vector3(0f, y + ry + 0.05f, -1.5f), new Vector3(0.7f, 0.08f, 11.4f), Pale, null, 0.4f);
            foreach (float z in new[] { -5f, -1.6f, 1.8f }) s.Bar(new Vector3(0f, y + ry + 0.06f, z), new Vector3(0f, y + ry + 0.26f, z), 0.3f, 0.3f, Steel, 12, 0.5f);
            foreach (float z in new[] { -6.6f, -2f, 2.6f }) s.Box(new Vector3(0f, 1.2f, z), new Vector3(1.5f, 0.36f, 0.3f), Coal);
            foreach (float x in new[] { -0.3f, 0.3f }) s.Bar(new Vector3(x, 1f, z0 - 0.1f), new Vector3(x, 3.6f, z0 - 0.1f), 0.03f, 0.03f, Pale, 5, 0.6f);
            for (int i = 0; i < 7; i++) s.Box(new Vector3(0f, 1.15f + i * 0.36f, z0 - 0.1f), new Vector3(0.6f, 0.05f, 0.05f), Pale, null, 0.6f);
        }
    }
}
