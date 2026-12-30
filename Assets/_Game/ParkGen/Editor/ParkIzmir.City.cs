using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cities.EditorTools;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    // what the fair stands in: the park's trees, streets of flats round it, the promenade and the bay, lit houses on the hills
    public static partial class ParkIzmir
    {
        const string Flora = "Assets/_Game/Art/Flora/", Street = "Assets/_Game/CityGen/Props/";

        // a block of flats: shops under balconies, front along +Z; plain on the sides nobody looks at
        static Mesh Flats(string name, float w, float d, int floors, Vector2Int plaster, Vector2Int trim, bool near)
        {
            const float ground = 4f, storey = 3.05f;
            float high = ground + floors * storey;
            var h = new CityHouseKit.Draft();
            foreach (var (yaw, out1, half, face) in new[] { (0f, d * 0.5f, w * 0.5f, 0), (180f, d * 0.5f, w * 0.5f, 1), (90f, w * 0.5f, d * 0.5f, 2), (-90f, w * 0.5f, d * 0.5f, 3) })
            {
                h.On(yaw, out1);
                h.Pane(-half, half, -0.6f, high, 0f, plaster);
                if (face == 1) continue; // every block shows the fair its front
                int n = Mathf.Max(2, Mathf.RoundToInt(half * 2f / (face == 0 ? 3.6f : 4.4f)));
                float step = (half * 2f - 0.8f) / n;
                if (face == 0)
                {
                    h.Pane(-half + 0.5f, half - 0.5f, 0.4f, 3f, 0.05f, CityFacades.ShopGlassCell);
                    h.Box(-half, half, 3.1f, 3.8f, 0f, near ? 1.1f : 0.2f, trim);
                    if (near) for (int i = 0; i <= n; i++) h.Box(-half + 0.4f + i * step - 0.2f, -half + 0.4f + i * step + 0.2f, 0f, 3.1f, 0f, 0.22f, plaster, "bdu");
                }
                for (int f = 0; f < floors; f++)
                {
                    float y = ground + f * storey;
                    for (int i = 0; i < n; i++)
                    {
                        float x = -half + 0.4f + (i + 0.5f) * step;
                        bool wide = face == 0 && i % 3 != 1;
                        h.Pane(x - step * (wide ? 0.4f : 0.24f), x + step * (wide ? 0.4f : 0.24f), y + (wide ? 0.15f : 0.9f), y + 2.4f, 0.05f, CityFacades.GlassCell);
                    }
                    if (face != 0) continue;
                    if (!near) { h.Box(-half, half, y - 0.12f, y + 0.75f, 0f, 0.8f, trim, "bd"); continue; }
                    for (int i = 0; i < n; i++)
                    {
                        if (i % 3 == 1) continue;
                        float x = -half + 0.4f + (i + 0.5f) * step;
                        h.Box(x - step * 0.5f, x + step * 0.5f, y - 0.14f, y + 0.02f, 0f, 1.35f, trim, "b");
                        h.Box(x - step * 0.5f, x + step * 0.5f, y + 0.02f, y + 0.9f, 1.25f, 1.35f, (f + i) % 5 == 0 ? Turf : trim, "bd");
                        h.Box(x - step * 0.5f, x - step * 0.5f + 0.1f, y + 0.02f, y + 2.9f, 0f, 1.3f, plaster, "bdu");
                    }
                }
            }
            h.Free();
            float hw = w * 0.5f, hd = d * 0.5f;
            h.Box(-hw - 0.15f, hw + 0.15f, high, high + 0.8f, -hd - 0.15f, hd + 0.15f, trim, "d");
            h.Box(-2.4f, 2.4f, high + 0.8f, high + 3.4f, -hd + 1f, -hd + 5f, plaster, "d");
            if (near)
                // the roofs' water heaters
                foreach (float x in new[] { -hw * 0.7f, -hw * 0.45f, hw * 0.45f, hw * 0.7f })
                {
                    h.Box(x - 0.9f, x + 0.9f, high + 1.8f, high + 2.5f, 0.1f, 0.8f, White, "");
                    h.Face(Dark, new Vector3(x + 0.9f, high + 1f, 2.2f), new Vector3(x + 0.9f, high + 1.9f, 0.7f), new Vector3(x - 0.9f, high + 1.9f, 0.7f), new Vector3(x - 0.9f, high + 1f, 2.2f));
                }
            var loose = h.Loose(name);
            var split = CityFacades.Split(loose, name);
            UnityEngine.Object.DestroyImmediate(loose);
            return split;
        }

        // copies of meshes with walls and glass as one of each
        static void Row(Transform root, string name, IEnumerable<(Mesh mesh, Vector3 at, float yaw)> blocks)
        {
            var all = blocks.Select(b => (b.mesh, place: Matrix4x4.TRS(b.at, Quaternion.Euler(0f, b.yaw, 0f), Vector3.one))).ToArray();
            var parts = Enumerable.Range(0, 2).Select(k =>
            {
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(all.Where(b => b.mesh.subMeshCount > k).Select(b => new CombineInstance { mesh = b.mesh, subMeshIndex = k, transform = b.place }).ToArray(), true, true);
                return new CombineInstance { mesh = m };
            }).ToArray();
            var whole = new Mesh { name = name.Replace(" ", ""), indexFormat = IndexFormat.UInt32 };
            whole.CombineMeshes(parts, false, false);
            foreach (var p in parts) UnityEngine.Object.DestroyImmediate(p.mesh);
            Show(root, name, Keep(whole, Assets), false, ParkKit.Ground, Windows);
        }

        static void City(Transform root, TrackBuildResult road)
        {
            var land = road.terrain;
            float High(float x, float z) => land.SampleHeight(root.TransformPoint(new Vector3(x, 0f, z))) + land.transform.position.y - root.position.y;
            var random = new System.Random(35);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());

            // ---------- flats ----------
            (float w, float d, int floors, Vector2Int plaster, Vector2Int trim)[] kinds =
            {
                (20f, 13f, 7, C(11, 3), White), (16f, 13f, 8, C(12, 13), C(6, 12)), (24f, 14f, 6, C(6, 12), C(13, 3)), (15f, 13f, 9, C(8, 13), White), (19f, 13f, 7, C(10, 13), C(6, 12)), (17f, 13f, 6, C(13, 3), C(6, 12)), (22f, 13f, 8, C(4, 13), White),
            };
            var close = kinds.Select((k, i) => Flats("FlatsNear" + i, k.w, k.d, k.floors, k.plaster, k.trim, true)).ToArray();
            var far = kinds.Select((k, i) => Flats("FlatsFar" + i, k.w, k.d, k.floors, k.plaster, k.trim, false)).ToArray();
            int n = 0;
            IEnumerable<(Mesh, Vector3, float)> Along(Mesh[] look, Vector2 from, Vector2 to, float yaw)
            {
                float length = Vector2.Distance(from, to);
                for (float at = 0f; at < length;)
                {
                    int k = (n++ * 3 + random.Next(3)) % kinds.Length;
                    var p = Vector2.Lerp(from, to, (at + kinds[k].w * 0.5f) / length);
                    at += kinds[k].w + (random.Next(5) == 0 ? 9f : Next(0.4f, 1.6f));
                    yield return (look[k], new Vector3(p.x, High(p.x, p.y) + 0.1f, p.y), yaw);
                }
            }
            Row(root, "Flats back", Along(close, new(-150f, 146f), new(150f, 146f), 180f).ToArray());
            Row(root, "Flats left", Along(close, new(-148f, -96f), new(-148f, 130f), 90f).ToArray());
            Row(root, "Flats right", Along(close, new(148f, -96f), new(148f, 130f), -90f).ToArray());
            Row(root, "Flats behind", Along(far, new(-236f, 180f), new(236f, 180f), 180f).Concat(Along(far, new(-236f, 212f), new(236f, 212f), 180f)).ToArray());
            Row(root, "Flats behind left", Along(far, new(-184f, -92f), new(-184f, 160f), 90f).Concat(Along(far, new(-222f, -92f), new(-222f, 160f), 90f)).ToArray());
            Row(root, "Flats behind right", Along(far, new(184f, -92f), new(184f, 160f), -90f).Concat(Along(far, new(222f, -92f), new(222f, 160f), -90f)).ToArray());
            foreach (var m in close.Concat(far)) UnityEngine.Object.DestroyImmediate(m);

            // ---------- lit houses up the hills, and all along the far shore ----------
            var huts = new Cells();
            var glow = new Shape();
            Color32[] lights = { new(255, 206, 130, 255), new(255, 232, 190, 255), new(255, 180, 96, 255), new(190, 220, 255, 255) };
            void Hut(float x, float z, float size)
            {
                float y = High(x, z);
                if (y < 1f) return;
                float yaw = Mathf.Round(Next(-2f, 2f)) * 12f + (z < 0f ? 0f : 180f);
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 s = new Vector3(Next(8f, 12f), Next(6f, 12f), 8f) * size;
                huts.Box(new Vector3(x, y + s.y * 0.5f - 1f, z), s, random.Next(3) == 0 ? C(12, 3) : random.Next(2) == 0 ? C(6, 12) : C(8, 3), turn, false, random.Next(2) == 0 ? C(7, 3) : C(9, 4));
                for (int k = 0; k < 3; k++)
                    if (random.Next(3) > 0)
                    {
                        // a window: one face, it is only ever seen from the fair
                        Vector3 m = new Vector3(x, y - 1f, z) + turn * new Vector3((k - 1) * s.x * 0.3f, s.y * Next(0.35f, 0.8f), s.z * 0.5f + 0.1f), r = turn * Vector3.right * (0.75f * size), u = Vector3.up * (0.75f * size);
                        Facing(glow, lights[random.Next(4)], 0.5f, Next(1.4f, 2.6f), turn * Vector3.forward, m - r - u, m - r + u, m + r + u, m + r - u);
                    }
            }
            for (int i = 0; i < 420; i++)
            {
                float a = Next(-100f, 100f), r = Next(0f, 1f);
                float x = Mathf.Sin(a * Mathf.Deg2Rad) * (290f + r * 150f), z = 70f + Mathf.Cos(a * Mathf.Deg2Rad) * (190f + r * 150f);
                if (z > 30f) Hut(x, z, 1f);
            }
            for (int i = 0; i < 230; i++) Hut(Next(-620f, 620f), FarShore - 24f - Mathf.Pow(Next(0f, 1f), 1.7f) * 130f, 1.5f);
            for (float x = -640f; x < 640f; x += 13f) 
            {
                float z = FarShore + 20f + Next(-14f, 4f);
                Facing(glow, lights[random.Next(3)], 0.5f, 3.4f, Vector3.forward, new Vector3(x, 1f, z), new Vector3(x, 2.3f, z), new Vector3(x + 1.7f, 2.3f, z), new Vector3(x + 1.7f, 1f, z));
            }
            Show(root, "Hill houses", Keep(huts.Loose("HillHouses"), Assets), false, ParkKit.Ground);

            // ---------- streets, the promenade, the quay ----------
            var samples = road.samples;
            Cells streets = new(), lines = new();
            foreach (int k in new[] { -1, 1 })
            {
                float a = RoadHalf - 0.1f, b = a + 0.32f, c = a + 3f;
                ParkRoad.Extrude(streets, samples, k > 0 ? new[] { (a, 0f), (a, 0.15f), (b, 0.17f), (c, 0.17f), (c, -0.8f) } : new[] { (-c, -0.8f), (-c, 0.17f), (-b, 0.17f), (-a, 0.15f), (-a, 0f) }, k > 0 ? new[] { Kerb, Kerb, Paving, Kerb } : new[] { Kerb, Paving, Kerb, Kerb });
                ParkRoad.Line(lines, samples, k * (RoadHalf - 0.45f), 0.14f, White);
                ParkRoad.Line(lines, samples, k * 0.15f, 0.12f, Yellow);
                ParkRoad.Line(lines, samples, k * 3.2f, 0.13f, White, new Vector2(2.4f, 7f));
                // side streets and their pavements
                float x0 = k * 130f;
                streets.Rect(Asphalt, 0.03f, x0 - 5f, x0 + 5f, -119f, 130f);
                foreach (float x in new[] { x0 - 6.6f, x0 + 7.4f }) streets.Box(new Vector3(x, 0.05f, 6f), new Vector3(3.2f, 0.22f, 250f), Paving);
            }
            streets.Rect(Asphalt, 0.032f, -135f, 135f, 122f, 132f);
            foreach (float z in new[] { 120.4f, 134.6f }) streets.Box(new Vector3(0f, 0.05f, z), new Vector3(248f, 0.22f, 3.2f), Paving);
            for (float x = -120f; x < 120f; x += 7f) lines.Rect(White, 0.045f, x, x + 2.6f, 126.94f, 127.06f);
            foreach (int k in new[] { -1, 1 }) for (float z = -112f; z < 118f; z += 7f) lines.Rect(White, 0.045f, k * 130f - 0.06f, k * 130f + 0.06f, z, z + 2.6f);
            // the promenade in two stones, a kerb of cut stone over the water
            for (float x = -440f; x < 440f; x += 8f) streets.Rect(Mathf.RoundToInt(x / 8f) % 2 == 0 ? Flag : Slabs, 0.12f, x, x + 8f, QuayZ + 0.6f, -137f);
            streets.Box(new Vector3(0f, -2.4f, QuayZ + 0.1f), new Vector3(880f, 5.4f, 1.2f), Kerb);
            // round the fence, and paths through the grass to the gate, the sides and the back street
            for (int i = 0; i < 64; i++) streets.Face(Flag, At(i * 5.625f, 55.4f, 0.03f), At(i * 5.625f, 63f, 0.03f), At(i * 5.625f + 5.625f, 63f, 0.03f), At(i * 5.625f + 5.625f, 55.4f, 0.03f));
            streets.Rect(Flag, 0.026f, -9f, 9f, -118.6f, -60f);
            streets.Rect(Flag, 0.026f, -4f, 4f, 60f, 119f);
            foreach (int k in new[] { -1, 1 }) streets.Rect(Flag, 0.026f, Mathf.Min(k * 60f, k * 122f), Mathf.Max(k * 60f, k * 122f), -4f, 4f);
            for (int i = 0; i < 72; i++) streets.Face(Flag, At(i * 5f, 97f, 0.022f), At(i * 5f, 101f, 0.022f), At(i * 5f + 5f, 101f, 0.022f), At(i * 5f + 5f, 97f, 0.022f));
            Show(root, "Streets", Keep(streets.Loose("Streets"), Assets), false, ParkKit.Ground);
            Show(root, "Road lines", Keep(lines.Loose("RoadLines"), Assets), false, Paint);
            ParkRoad.Traffic(root, samples, ParkTrucks.Build(), new ParkTraffic.Lane { offset = 1.7f, speed = 12f, cars = 5 }, new ParkTraffic.Lane { offset = 4.8f, speed = 10f, cars = 4 }, new ParkTraffic.Lane { offset = -1.7f, speed = -12f, cars = 5 },
                new ParkTraffic.Lane { offset = -4.8f, speed = -10f, cars = 4 });

            // ---------- trees and lamps ----------
            List<(string, Vector3, float, float)> palms = new(), trees = new(), lamps = new(), shrubs = new();
            string Palm(int i) => Flora + "Plants/ShorePalm" + new[] { "Tall", "", "Tall", "Short" }[i % 4] + ".prefab";
            for (int i = 0; i < 30; i++) palms.Add((Palm(i), new Vector3(-275f + i * 19f, 0.1f, -140.6f), Next(0f, 360f), Next(0.9f, 1.15f)));
            for (int i = 0; i < 6; i++) foreach (int k in new[] { -1, 1 }) palms.Add((Palm(i * 2), new Vector3(k * 12f, 0f, -112f + i * 8.4f), Next(0f, 360f), Next(0.9f, 1.05f)));
            bool Free(Vector2 p)
            {
                float r = p.magnitude;
                if (r < 66f || Mathf.Abs(r - 99f) < 4f || Mathf.Abs(p.x) < 15f && p.y < 0f || Mathf.Abs(p.x) < 6f || Mathf.Abs(p.y) < 7f || Mathf.Abs(p.x) > 116f || p.y > 112f || p.y < -112f) return false;
                foreach (var (at, wide) in new[] { (Hub, 19f), (Carousel, 13f), (Ship, 14f), (Dodgems, 18f), (Chairs, 14f), (Parachutes, 14f) }) if (Vector2.Distance(p, new Vector2(at.x, at.z)) < wide) return false;
                foreach (var (x, z, wide) in new[] { (26f, 78f, 11f), (46f, 74f, 9f), (-14f, 80f, 13f), (-36f, 76f, 9f), (84f, 12f, 10f), (-84f, 24f, 9f), (-34f, -74f, 10f), (38f, -76f, 11f) }) if (Vector2.Distance(p, new Vector2(x, z)) < wide) return false;
                return true;
            }
            var stood = new List<Vector2>();
            for (int i = 0; i < 4000 && stood.Count < 145; i++)
            {
                var p = new Vector2(Next(-116f, 116f), Next(-112f, 112f));
                if (!Free(p) || stood.Any(q => Vector2.Distance(p, q) < 7f)) continue;
                stood.Add(p);
                trees.Add((Flora + new[] { "StreetTree_Round", "StreetTree_Umbrella", "StreetTree_Tall" }[random.Next(3)] + ".prefab", new Vector3(p.x, -0.05f, p.y), Next(0f, 360f), Next(0.95f, 1.35f)));
            }
            for (int i = 0; i < 90; i++)
            {
                var way = At(i * 4f, 65.5f + Next(-0.6f, 0.8f), -0.05f);
                if (Mathf.Abs(way.x) > 12f && Mathf.Abs(way.z) > 7f) shrubs.Add((Flora + (i % 3 == 0 ? "Bush_Round" : "Bush_Flowering") + ".prefab", way, Next(0f, 360f), Next(0.9f, 1.3f)));
            }
            for (int i = 0; i < 24; i++)
            {
                float a = i * 15f + 7.5f;
                lamps.Add((Street + "CityLamp.prefab", At(a, 102.2f, 0f), a + 180f, 0.85f));
                // beds of flowers between them
                for (int k = 0; k < 7; k++) shrubs.Add((Flora + "Bush_Flowering.prefab", At(a + 7.5f + (k - 3) * 1.25f, 94.6f + 0.7f * (k % 2), -0.05f), Next(0f, 360f), Next(0.8f, 1.1f)));
            }
            for (int i = 0; i < 20; i++) lamps.Add((Street + "CityLampDouble.prefab", new Vector3(-266f + i * 28f, 0.1f, -138.4f), 0f, 1.1f));
            foreach (int k in new[] { -1, 1 }) for (float z = -100f; z < 118f; z += 27f) lamps.Add((Street + "CityLamp.prefab", new Vector3(k * 124.4f, 0.15f, z), k * 90f, 1.1f));
            for (float x = -108f; x < 110f; x += 27f) lamps.Add((Street + "CityLamp.prefab", new Vector3(x, 0.15f, 121f), 0f, 1.1f));
            Merged(root, "Palms", Assets, false, palms, 1);
            Merged(root, "Park trees", Assets, false, trees, 1);
            Merged(root, "Hedges", Assets, false, shrubs, 1);
            Merged(root, "Street lamps", Assets, false, lamps);

            // ---------- the bay ----------
            ParkThings.Sea(root, Assets, Water(), SeaLevel, Rect.MinMaxRect(-1300f, -960f, 1300f, QuayZ + 0.4f));
            Color32 hull = new(236, 236, 230, 255), band = new(30, 86, 150, 255);
            foreach (var (x, z, yaw) in new[] { (-70f, -330f, 78f), (190f, -470f, -96f) })
            {
                // a passenger ferry with every window lit
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 P(float a, float y, float b) => new Vector3(x, SeaLevel, z) + turn * new Vector3(a, y, b);
                Ferry(glow, P, turn, hull, band);
            }
            for (int i = 0; i < 9; i++)
            {
                var boat = Show(root, "Boat", i == 0 ? Keep(ParkThings.Boat(new Color32(40, 104, 168, 255), Cream).Loose("Boat"), Assets) : root.Find("Boat").GetComponent<MeshFilter>().sharedMesh, false, CoatBaker.Coat(true));
                boat.transform.SetLocalPositionAndRotation(new Vector3(-150f + i * 37f + Next(-6f, 6f), SeaLevel, QuayZ - 4.4f - Next(0f, 1f)), Quaternion.Euler(0f, 90f + Next(-6f, 6f), 0f));
                glow.Box(boat.transform.localPosition + Vector3.up * 3.9f, Vector3.one * 0.3f, lights[1], null, 0.5f, 3.6f);
            }
            Show(root, "City lights", Keep(glow.Loose("CityLights"), Assets), false, CoatBaker.Coat(true));
        }

        static void Ferry(Shape s, Func<float, float, float, Vector3> P, Quaternion turn, Color32 hull, Color32 band)
        {
            (float z, float half, float top)[] ribs = { (-24f, 4.6f, 3.4f), (-18f, 5.4f, 3.2f), (0f, 5.6f, 3.1f), (14f, 5.2f, 3.4f), (21f, 3f, 4f), (26f, 0.2f, 4.6f) };
            for (int i = 0; i < ribs.Length - 1; i++)
            {
                var (p, q) = (ribs[i], ribs[i + 1]);
                foreach (int x in new[] { -1, 1 })
                {
                    Facing(s, band, 0.4f, 0f, turn * Vector3.right * x, P(x * p.half * 0.84f, -0.6f, p.z), P(x * q.half * 0.84f, -0.6f, q.z), P(x * q.half * 0.93f, 1.2f, q.z), P(x * p.half * 0.93f, 1.2f, p.z));
                    Facing(s, hull, 0.4f, 0f, turn * Vector3.right * x, P(x * p.half * 0.93f, 1.2f, p.z), P(x * q.half * 0.93f, 1.2f, q.z), P(x * q.half, q.top, q.z), P(x * p.half, p.top, p.z));
                }
                Facing(s, Wood, 0.3f, 0f, Vector3.up, P(-p.half, p.top - 0.3f, p.z), P(-q.half, q.top - 0.3f, q.z), P(q.half, q.top - 0.3f, q.z), P(p.half, p.top - 0.3f, p.z));
            }
            Facing(s, hull, 0.4f, 0f, turn * Vector3.back, P(-4.6f, 3.4f, -24f), P(4.6f, 3.4f, -24f), P(3.9f, -0.6f, -24f), P(-3.9f, -0.6f, -24f));
            foreach (var (y, half, from, to) in new[] { (3f, 4.5f, -21f, 13f), (5.9f, 4f, -18f, 10f) })
            {
                s.Box(P(0f, y + 1.35f, (from + to) * 0.5f), new Vector3(half * 2f, 2.7f, to - from), hull, turn, 0.4f);
                s.Box(P(0f, y + 1.5f, (from + to) * 0.5f), new Vector3(half * 2f + 0.1f, 1.1f, to - from - 1.6f), Glow, turn, 0.6f, 1.9f);
                for (float z = from + 2f; z < to - 1f; z += 2.4f) foreach (int x in new[] { -1, 1 }) s.Box(P(x * half, y + 1.5f, z), new Vector3(0.2f, 1.14f, 0.5f), hull, turn, 0.4f);
                s.Box(P(0f, y + 2.8f, (from + to) * 0.5f), new Vector3(half * 2f + 1f, 0.2f, to - from + 1f), hull, turn, 0.4f);
            }
            s.Box(P(0f, 10.1f, 6f), new Vector3(5f, 2.4f, 4.4f), hull, turn, 0.4f);
            s.Box(P(0f, 10.4f, 6.2f), new Vector3(5.1f, 1f, 4.3f), Glow, turn, 0.6f, 1.2f);
            s.Box(P(0f, 10.6f, -7f), new Vector3(2.6f, 3.6f, 3.4f), band, turn, 0.4f, 0f, 0.15f);
            s.Bar(P(0f, 11f, 3f), P(0f, 16f, 3f), 0.14f, 0.08f, Steel, 6);
            s.Box(P(0f, 16.2f, 3f), Vector3.one * 0.5f, Cream, turn, 0.5f, 4f);
        }
    }
}
