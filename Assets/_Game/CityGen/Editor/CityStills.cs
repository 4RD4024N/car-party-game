using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cities.Game;
using CarParty.Fx;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.Cities.EditorTools
{
    /// <summary>Stills of the generated city as the game lights it (<see cref="MapStill"/>), at any hour: the player's camera on its streets, its car parks,
    /// its crossings and where its streets end. Never in play mode; the scene is changed, so open it again after.</summary>
    public static class CityStills
    {
        const string Scene = "Assets/_Game/Scenes/Maps/Map_Cops_Gen_Kiyi.unity";

        /// <summary>Takes <paramref name="only"/> (names, by spaces; empty: all) into <paramref name="folder"/>; returns what it took. <paramref name="seed"/>: another city than the map's.</summary>
        public static string Take(string folder, string prefix, MapHour hour = MapHour.Own, string only = "", int seed = 0)
        {
            EditorSceneManager.OpenScene(Scene);
            var map = Object.FindAnyObjectByType<CityMap>();
            if (seed != 0)
            {
                // another city than the map's own, in a copy: the asset keeps its seed
                var other = Object.Instantiate(map.Definition);
                other.seed = seed;
                map.Definition = other;
            }
            map.Build();
            Directory.CreateDirectory(folder);
            var wanted = only.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            MapStill.Set(map.GetComponent<DriftAtmosphere>(), "Map_Cops_Gen_Kiyi", hour: hour);
            var log = new List<string>();
            foreach (var (name, eye, at, fov) in Views(map))
            {
                if (wanted.Length > 0 && !wanted.Any(name.StartsWith)) continue;
                foreach (var lamp in map.GetComponentsInChildren<TrackGen.TrackFloodlight>()) lamp.Show(0f, 0f);
                Lit(map, eye, at);
                MapStill.Shoot(Path.Combine(folder, $"{prefix}_{name}.jpg"), eye, at, fov, 1280, 720);
                log.Add($"{name} eye {eye - map.transform.position}");
            }
            return string.Join("\n", log);
        }

        /// <summary>The kit's houses side by side in the map's light, from the street.</summary>
        public static void Houses(string folder, string prefix, string only = "Moda")
        {
            EditorSceneManager.OpenScene(Scene);
            var map = Object.FindAnyObjectByType<CityMap>();
            map.Clear();
            var kit = map.Definition.kit;
            Directory.CreateDirectory(folder);
            MapStill.Set(map.GetComponent<DriftAtmosphere>(), "Map_Cops_Gen_Kiyi");
            var row = new GameObject("Row").transform;
            row.position = Vector3.up * 500f;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(row, false);
            floor.transform.localScale = new Vector3(400f, 1f, 200f);
            floor.transform.localPosition = Vector3.down * 0.5f;
            floor.GetComponent<MeshRenderer>().sharedMaterial = kit.palette;
            var houses = kit.buildings.Where(b => b.model && b.model.name.StartsWith(only)).ToList();
            float x = 0f;
            for (int i = 0; i < houses.Count; i++)
            {
                var b = houses[i];
                var go = Object.Instantiate(b.model, row);
                go.transform.localPosition = new Vector3(x + b.size.x * 0.5f, b.size.y * 0.5f, 0f);
                go.GetComponentInChildren<MeshFilter>().sharedMesh = b.looks[i % b.looks.Length];
                go.GetComponentInChildren<MeshRenderer>().sharedMaterials = new[] { kit.paint, kit.glass };
                Vector3 middle = row.position + new Vector3(x + b.size.x * 0.5f, 0f, -b.size.z * 0.5f);
                MapStill.Shoot(Path.Combine(folder, $"{prefix}_{b.model.name}.jpg"), middle + new Vector3(7f, 3.2f, -15f), middle + Vector3.up * b.size.y * 0.42f, 62f, 960, 960);
                Object.DestroyImmediate(go);
            }
            Object.DestroyImmediate(row.gameObject);
        }

        // the lamps the game would light from here
        static void Lit(CityMap map, Vector3 eye, Vector3 at)
        {
            var lamps = map.GetComponentsInChildren<TrackGen.TrackFloodlight>();
            if (lamps.Length == 0) return;
            var camera = new GameObject("lit");
            camera.transform.position = eye;
            camera.transform.LookAt(at);
            var sun = RenderSettings.sun;
            float dark = sun ? TrackGen.TrackFloodlight.Darkness(sun.color, sun.intensity) : 0f;
            foreach (var lamp in lamps) lamp.Show(dark, Vector3.Distance(eye, lamp.transform.position));
            TrackGen.TrackFloodlight.PickLit(lamps, camera.transform);
            foreach (var lamp in lamps) lamp.FadeLight(1f);
            Object.DestroyImmediate(camera);
        }

        public static List<(string name, Vector3 eye, Vector3 at, float fov)> Views(CityMap map)
        {
            var plan = map.Plan;
            var views = new List<(string, Vector3, Vector3, float)>();
            Vector3 World(Vector2 p, float up) => map.transform.TransformPoint(new Vector3(p.x, plan.Height(p) + up, p.y));
            foreach (var (name, at, towards) in CityShots.Spots)
            {
                var road = plan.roads.Where(r => RoadSizes.Drivable(r.kind) && !r.outside && r.line.Count > 2).OrderBy(r => CityGeometry.Distance(at, r.line)).First();
                int k = Mathf.Clamp(Enumerable.Range(0, road.line.Count).OrderBy(n => Vector2.Distance(road.line[n], at)).First(), 1, road.line.Count - 2);
                Vector2 dir = (road.line[k + 1] - road.line[k - 1]).normalized;
                if (Vector2.Dot(dir, towards - at) < 0f) dir = -dir;
                Vector2 car = road.line[k] - CityGeometry.Left(dir) * (road.Half * 0.5f);
                views.Add((name, World(car - dir * 8f, 3.4f), World(car + dir * 10f, 1.2f), 62f));
            }
            int n = 0;
            foreach (var block in plan.blocks.Where(b => !b.outside && b.kind == BlockKind.CarPark && b.plot.Count > 2))
            {
                Vector2 c = CityGeometry.Centroid(block.plot);
                CityGeometry.Box(block.plot, out var axis, out float length, out float width);
                views.Add(($"otopark{n}", World(c - axis * (length * 0.5f + 12f) + CityGeometry.Left(axis) * (width * 0.3f), 7f), World(c, 0.5f), 62f));
                views.Add(($"otopark{n}_kus", World(c - axis * 26f, 38f), World(c, 0f), 62f));
                n++;
            }
            foreach (var (kind, name) in new[] { (BlockKind.Pitch, "saha"), (BlockKind.Site, "santiye") })
                foreach (var block in plan.blocks.Where(b => !b.outside && b.kind == kind && b.plot.Count > 2))
                {
                    Vector2 c = CityGeometry.Centroid(block.plot);
                    CityGeometry.Box(block.plot, out var axis, out float length, out _);
                    views.Add((name, World(c - axis * (length * 0.5f + 11f), 7f), World(c, 1.5f), 62f));
                    views.Add((name + "_kus", World(c - axis * 30f, 40f), World(c, 0f), 62f));
                }
            foreach (var (side, name) in new[] { (CitySide.Police, "merkez"), (CitySide.Robbers, "siginak") })
            {
                var row = plan.stalls.Where(x => x.side == side).ToList();
                if (row.Count == 0) continue;
                Vector2 c = (row[0].at + row[^1].at) * 0.5f, f = row[0].front;
                views.Add((name, World(c + f * 25f - CityGeometry.Left(f) * 13f, 5.5f), World(c, 1f), 62f));
                views.Add((name + "_kus", World(c + f * 20f, 40f), World(c, 0f), 62f));
            }
            n = 0;
            foreach (var barrier in plan.barriers.OrderByDescending(b => b.width).Take(3).Concat(plan.barriers.OrderBy(b => b.width).Take(1)))
                views.Add(($"sinir{n++}", World(barrier.at + barrier.inward * 26f, 3.4f), World(barrier.at, 1.2f), 62f));
            n = 0;
            foreach (var node in plan.skeleton.nodes.Where(x => x.name is "B2" or "M1" or "A2" or "C1"))
            {
                var road = plan.roads.Where(r => RoadSizes.Artery(r.kind) && !r.outside && CityGeometry.Distance(node.at, r.line) < 1f).OrderByDescending(r => r.Length).First();
                bool start = Vector2.Distance(road.line[0], node.at) < Vector2.Distance(road.line[^1], node.at);
                Vector2 p = CityGeometry.At(road.line, start ? 30f : road.Length - 30f, out var dir);
                Vector2 to = start ? -dir : dir;
                views.Add(($"kavsak{n++}", World(p - CityGeometry.Left(to) * road.Half * 0.5f, 3.4f), World(node.at, 1f), 62f));
            }
            // the stone streets, a side street with gardens, the park
            n = 0;
            foreach (int id in plan.CobbledRoads.OrderByDescending(i => plan.roads[i].Length).Take(2))
            {
                var road = plan.roads[id];
                Vector2 p = CityGeometry.At(road.line, road.Length * 0.35f, out var dir), to = CityGeometry.At(road.line, road.Length * 0.35f + 14f, out _);
                views.Add(($"carsi{n++}", World(p, 2.8f), World(to, 1.4f), 62f));
            }
            n = 0;
            foreach (var gate in plan.props.Where(o => o.kind == PropKind.GardenGate).OrderBy(o => Vector2.Distance(o.at, new Vector2(40f, -40f))).Where((_, i) => i % 9 == 0).Take(3))
                views.Add(($"bahce{n++}", World(gate.at + gate.front * 8f + CityGeometry.Left(gate.front) * 6f, 2.8f), World(gate.at, 1.8f), 62f));
            foreach (var (at, radius) in plan.earths.Where(e => e.radius > 8.95f).Take(2))
            {
                views.Add(($"park{n++}", World(at + new Vector2(17f, -13f), 5f), World(at, 0.8f), 62f));
                views.Add(($"park{n++}", World(at + new Vector2(30f, -30f), 40f), World(at, 0f), 62f));
            }
            foreach (var road in plan.roads.Where(r => r.kind == RoadKind.Promenade))
                foreach (float t in new[] { 0.02f, 0.3f, 0.6f })
                {
                    Vector2 p = CityGeometry.At(road.line, road.Length * t + 1f, out var dir);
                    views.Add(($"toprak{n++}", World(p - dir * 6f, 3.4f), World(p + dir * 12f, 1f), 62f));
                }
            // where the park's earth road leaves the avenues: the grass and the kerb there, both sides of the mouth
            n = 0;
            foreach (var road in plan.roads.Where(r => r.kind == RoadKind.Promenade))
                foreach (bool start in new[] { true, false })
                {
                    Vector2 mouth = CityGeometry.At(road.line, start ? 13f : road.Length - 13f, out var dir), into = start ? dir : -dir, aside = CityGeometry.Left(into);
                    views.Add(($"parkagzi{n}", World(mouth - into * 11f, 3.4f), World(mouth + into * 6f, 0.4f), 62f));
                    views.Add(($"parkagzi{n}_kus", World(mouth - into * 6f, 26f), World(mouth + into * 2f, 0f), 62f));
                    foreach (float side in new[] { -1f, 1f })
                        views.Add(($"parkagzi{n}_{(side < 0f ? "sag" : "sol")}", World(mouth - into * 5f - aside * side * 2f, 1.3f), World(mouth + into * 1f + aside * side * 6f, 0.1f), 62f));
                    n++;
                }
            // the ways into the car parks, the pitch and the building site from the street, and one from beside it
            foreach (var (kind, name) in new[] { (BlockKind.CarPark, "giris"), (BlockKind.Pitch, "sahagiris"), (BlockKind.Site, "santiyegiris") })
            {
                n = 0;
                foreach (var way in plan.driveways.Where(w => plan.blocks.Any(b => !b.outside && b.kind == kind && b.plot.Count > 2 && CityGeometry.Inside(b.plot, w.from))))
                {
                    Vector2 outward = (way.to - way.from).normalized, side = CityGeometry.Left(outward);
                    views.Add(($"{name}{n}", World(way.to + outward * 8f + side * 3f, 3f), World(way.from, 0.3f), 62f));
                    views.Add(($"{name}{n}_yan", World(way.to + outward * 2.2f + side * (way.width * 0.5f + 4f), 1.5f), World(way.to - side * 1f, 0f), 62f));
                    n++;
                }
            }
            // street lamps and traffic lights: from the pavement, up close, and from down the road
            n = 0;
            foreach (var kind in new[] { PropKind.Signal, PropKind.Lamp, PropKind.LampDouble })
            {
                var post = plan.props.Where(o => o.kind == kind && !plan.barriers.Any(b => Vector2.Distance(b.at, o.at) < 30f)).OrderBy(o => o.at.sqrMagnitude).First();
                Vector2 f = post.front, r = CityGeometry.Left(f);
                views.Add(($"direk{n}", World(post.at + f * 9f + r * 2f, 2.2f), World(post.at + (kind == PropKind.Signal ? -r * 1.5f : f), 3.6f), 62f));
                views.Add(($"direk{n}_dip", World(post.at + f * 2.2f + r * 1.6f, 1.5f), World(post.at, 0.7f), 55f));
                views.Add(($"direk{n}_bas", World(post.at + f * 5f - r * 1.2f, 4.2f), World(post.at + (kind == PropKind.Signal ? -r * 2.5f : f * 1.5f), kind == PropKind.Signal ? 5f : 7.2f), 50f));
                views.Add(($"direk{n}_uzak", World(post.at + f * 60f + r * 1f, 3.4f), World(post.at, 3f), 30f));
                n++;
            }
            views.Add(("tepe", map.transform.TransformPoint(new Vector3(20f, 330f, -40f)), map.transform.TransformPoint(new Vector3(20f, 0f, -15f)), 62f));
            views.Add(("kusbakisi", map.transform.TransformPoint(new Vector3(-190f, 190f, -260f)), map.transform.TransformPoint(new Vector3(40f, 0f, 0f)), 62f));
            return views;
        }
    }
}
