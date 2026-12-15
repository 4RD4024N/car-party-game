using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace CarParty.Cities.EditorTools
{
    /// <summary>Makes the first city's assets where they are missing: the shore quarter's skeleton (drawn after Moda, Kadıköy), the placeholder kit and the city itself. What is there is left as it is.</summary>
    public static class CityAssets
    {
        const string Folder = "Assets/_Game/CityGen/Cities";
        public const string ShoreCity = Folder + "/City_Kiyi.asset";
        const string Skeleton = Folder + "/Skeleton_Kiyi.asset", Kit = Folder + "/Kit_Mahalle.asset";
        const string Models = "Assets/_Game/Art/Resources/Party/";
        const string Broadleaf = "Assets/_Game/Art/Drift/TeaGenerated/Vegetation/";
        const string Pines = "Assets/_Game/Art/Drift/PassGenerated/Vegetation/";

        public static CityDefinition Shore()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/CityGen", "Cities");
            var city = AssetDatabase.LoadAssetAtPath<CityDefinition>(ShoreCity);
            if (city) return city;
            city = ScriptableObject.CreateInstance<CityDefinition>();
            city.displayName = "Kıyı Mahallesi";
            city.skeleton = Make<CitySkeleton>(Skeleton, FillSkeleton);
            city.kit = Make<CityKit>(Kit, FillKit);
            AssetDatabase.CreateAsset(city, ShoreCity);
            AssetDatabase.SaveAssets();
            return city;
        }

        /// <summary>The drawn skeleton over the asset again (after a change in this file).</summary>
        [MenuItem("Car Party/City Generator/Reset Shore Skeleton And Kit", priority = 62)]
        public static void Reset()
        {
            var city = Shore();
            FillSkeleton(city.skeleton);
            FillKit(city.kit);
            EditorUtility.SetDirty(city.skeleton);
            EditorUtility.SetDirty(city.kit);
            AssetDatabase.SaveAssets();
        }

        static T Make<T>(string path, System.Action<T> fill) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            fill(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static void FillSkeleton(CitySkeleton s)
        {
            s.nodes = new List<CitySkeleton.Node>();
            void At(bool outside, params (string name, float x, float y)[] list) =>
                s.nodes.AddRange(list.Select(n => new CitySkeleton.Node { name = n.name, at = new Vector2(n.x, n.y), outside = outside }));
            At(false, ("A1", 28, 166), ("A2", -42, 122), ("A3", -92, 66), ("A4", -106, 2), ("A5", -92, -64), ("A6", -88, -138),
                ("s1", 72, 146), ("O", 118, 112), ("k1", 176, 82), ("K1", 214, 34), ("K2", 236, -36), ("K3", 226, -118), ("K4", 204, -196),
                ("C1", 104, 44), ("B1", 88, -22), ("B2", 78, -96), ("B3", 58, -166), ("M0", 48, 66), ("M1", 4, 8), ("M2", -20, -62), ("M3", -40, -142),
                ("f1", 44, -42), ("g1", 140, -128), ("c0", 0, 86), ("p1", -52, 14), ("q1", 156, -14), ("t1", 12, -150), ("t2", 130, -190),
                ("H1", -118, 142), ("H2", -176, 150), ("H3", -164, 86), ("H4", -142, 28));
            At(true, ("n1", 62, 300), ("n2", 60, 222), ("n3", 128, 190), ("n4", 158, 300), ("e1", 190, 158), ("e2", 262, 188),
                ("x1", 262, 20), ("x2", 258, -128), ("k5", 196, -300), ("b4", 40, -300), ("m4", -52, -215), ("m5", -58, -300), ("a7", -96, -210), ("a8", -112, -300),
                ("w0", 26, 300), ("w1", 20, 255), ("w2", 6, 212), ("w3", -40, 184), ("w4", -110, 178), ("w5", -178, 196), ("w6", -212, 178), ("w7", -200, 110),
                ("w8", -176, 44), ("w9", -146, -20), ("w10", -124, -76), ("w11", -116, -140), ("w12", -126, -215), ("w13", -140, -300),
                ("d0", 268, 300), ("d1", 264, 110), ("d2", 268, -40), ("d3", 246, -200), ("d4", 240, -300));
            s.roads = new List<CitySkeleton.Road>();
            void Road(RoadKind kind, params string[] through) => s.roads.AddRange(through.Select(t => new CitySkeleton.Road { kind = kind, through = t }));
            Road(RoadKind.Boulevard, "n1 n2 A1 A2 A3 A4 A5 A6 a7 a8", "O M0 M1 M2 M3 m4 m5");
            Road(RoadKind.Avenue, "A1 s1 O e1 e2", "n4 n3 O C1 B1 B2 B3 b4", "O k1 K1 K2 K3 K4 k5", "M1 f1 B2 g1 K3", "A2 c0 M0 C1", "A4 p1 M1", "B1 q1 K2",
                "A6 M3 t1 B3 t2 K4", "K1 x1", "K3 x2");
            Road(RoadKind.Promenade, "A2 H1 H2 H3 H4 A4");
            Road(RoadKind.Shore, "w0 w1 w2 w3 w4 w5 w6 w7 w8 w9 w10 w11 w12 w13");
            Road(RoadKind.Frame, "w0 n1 n4 d0 e2 d1 x1 d2 x2 d3 d4 k5 b4 m5 a8 w13");
            s.roundabout = "O";
            s.districts = new List<CitySkeleton.District>();
            void District(BlockKind kind, params (float x, float y)[] at) =>
                s.districts.AddRange(at.Select(p => new CitySkeleton.District { kind = kind, at = new Vector2(p.x, p.y) }));
            District(BlockKind.Market, (-40, 55), (20, 115), (70, 75));
            District(BlockKind.Centre, (155, 35));
            District(BlockKind.Housing, (45, 10), (25, -100), (150, -70), (60, -60));
            District(BlockKind.Villas, (-55, -60), (135, -160));
            s.specials = new List<CitySkeleton.Special>();
            void Special(BlockKind kind, float x, float y, float min, float max, float reserve = 0f) =>
                s.specials.Add(new CitySkeleton.Special { kind = kind, near = new Vector2(x, y), minArea = min, maxArea = max, reserve = reserve });
            Special(BlockKind.Mosque, 40, -88, 2000, 6000, 6400);
            Special(BlockKind.Police, 176, 10, 1300, 3000);
            Special(BlockKind.Hideout, -10, -120, 1100, 3000);
            Special(BlockKind.Petrol, 200, -150, 600, 2200);
            Special(BlockKind.Square, 34, 10, 700, 2500);
            Special(BlockKind.Park, 150, -90, 700, 3000);
            Special(BlockKind.Bazaar, 0, 120, 500, 1800);
            Special(BlockKind.CarPark, 120, -160, 900, 2500);
            Special(BlockKind.School, 170, -165, 1000, 3000);
            Special(BlockKind.Park, 60, 25, 500, 2000);
            // the quarter climbs from the shore, as Moda does
            s.hills = new List<CitySkeleton.Hill>
            {
                new() { at = new Vector2(62, -62), height = 20f, spread = 82f },
                new() { at = new Vector2(70, 205), height = 10f, spread = 62f },
                new() { at = new Vector2(-20, -250), height = 9f, spread = 70f },
            };
            s.piers = new List<CitySkeleton.Pier>
            {
                new() { from = new Vector2(-70, 178), to = new Vector2(-88, 214), width = 5f },
                new() { from = new Vector2(0, 203), to = new Vector2(-24, 226), width = 4f },
                new() { from = new Vector2(-164, 8), to = new Vector2(-196, 0), width = 4f },
            };
            const float ground = -200f, sea = -1.9f;
            s.sets = new List<CitySkeleton.Set>
            {
                new() { kind = PropKind.Playground, at = new Vector2(-112, 92), front = new Vector2(1f, 0.4f), foot = ground },
                new() { kind = PropKind.Gazebo, at = new Vector2(-138, 118), front = Vector2.right, foot = ground },
                new() { kind = PropKind.Gazebo, at = new Vector2(-188, 162), front = Vector2.up, foot = ground },
                new() { kind = PropKind.Ferry, at = new Vector2(-101, 219), front = new Vector2(-0.45f, 0.9f), foot = sea },
                new() { kind = PropKind.Ferry, at = new Vector2(-250, -40), front = new Vector2(0.2f, 1f), foot = sea },
                new() { kind = PropKind.Skyline, at = new Vector2(-560, 60), front = Vector2.right, foot = sea },
                new() { kind = PropKind.Skyline, at = new Vector2(-430, 390), front = new Vector2(1f, -0.9f), foot = sea },
                new() { kind = PropKind.Skyline, at = new Vector2(-470, -330), front = new Vector2(1f, 0.6f), foot = sea },
            };
            s.fences = new List<CitySkeleton.Fence>
            {
                new() { from = new Vector2(27, 183), to = new Vector2(2, 210) },
                new() { from = new Vector2(-100, -151), to = new Vector2(-119, -151) },
            };
        }

        static void FillKit(CityKit k)
        {
            GameObject Model(string name)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(Models + name + ".fbx");
                if (!model) Debug.LogError("[City] No model " + name);
                return model;
            }
            CityKit.Building Building(string name, float x, float y, float z, float weight, params BlockKind[] rows) =>
                new() { model = Model(name), size = new Vector3(x, y, z), weight = weight, rows = rows };
            const BlockKind home = BlockKind.Housing, shop = BlockKind.Market, centre = BlockKind.Centre, far = BlockKind.Outside, villa = BlockKind.Villas;
            k.palette = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Arenas/Palette_Track.mat");
            k.water = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Arenas/ParkFerry_Water.mat");
            k.buildings = new List<CityKit.Building>
            {
                Building("TrafficIstHouse", 12f, 13.5f, 11f, 1f, home, far, shop),
                Building("TrafficIstHouseB", 9f, 16f, 11f, 1f, home, far, shop, centre),
                Building("TrafficIstHouseC", 12f, 11f, 11f, 1f, home, far, shop),
                Building("TrafficIstHouseD", 10f, 14f, 11f, 1f, home, far, centre),
                Building("CityGenRowHouse", 10f, 12f, 14f, 1f, home, far),
                Building("TrafficApartment", 10f, 16f, 22f, 0.7f, home, far, centre),
                Building("TrafficShop", 10f, 7f, 10f, 1.6f, shop, centre),
                Building("CityGenCornerShop", 12f, 8f, 12f, 1f, shop, home),
                Building("CityGenBank", 24f, 14f, 18f, 2f, centre),
                Building("TrafficOffice", 22f, 20f, 22f, 4f, centre),
                Building("CityGenMidrise", 22f, 24f, 22f, 3f, centre),
                Building("CityGenMidrise", 22f, 24f, 22f, 0.25f, home, far),
                Building("TrafficSubHouseA", 15.2f, 6f, 10.8f, 1f, villa),
                Building("TrafficSubHouseB", 13f, 9.1f, 10.8f, 1f, villa),
                Building("TrafficSubHouseC", 16f, 7.3f, 11f, 1f, villa),
            };
            foreach (var building in k.buildings)
                building.flatRoof = building.model && building.model.name is "TrafficShop" or "CityGenCornerShop" or "TrafficOffice" or "CityGenMidrise" or "TrafficApartment" or "CityGenBank";
            k.rocks = new[] { "Boulder0", "Boulder1" }.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(Pines + n + ".prefab")).Where(r => r).ToArray();
            Colours(k);
            Cars(k);
            k.police = Building("TrafficPoliceStation", 44f, 12f, 18f, 1f);
            k.hideout = Building("CityGenHideout", 26f, 9f, 22f, 1f);
            k.school = Building("TrafficSubSchool", 46.3f, 12.5f, 22.1f, 1f);
            k.mosque = Building("TrafficIstMosque", 36f, 44f, 36f, 1f);
            k.petrol = Building("CityGenGasStation", 18f, 6f, 12f, 1f);
            k.things = new List<CityKit.Thing>();
            void Thing(PropKind kind, string name, float x, float y, float z, Vector3? solid = null) =>
                k.things.Add(new CityKit.Thing { kind = kind, model = Model(name), size = new Vector3(x, y, z), solid = solid ?? new Vector3(x, y, z) });
            Thing(PropKind.Lamp, "TrafficStreetLamp", 1.6f, 7f, 0.4f, new Vector3(0.36f, 7f, 0.36f));
            Thing(PropKind.Fountain, "TrafficFountain", 7f, 1f, 7f);
            Thing(PropKind.Kiosk, "CityGenKiosk", 3f, 3f, 3f);
            Thing(PropKind.BusStop, "CityGenBusStop", 4f, 3f, 1.6f);
            Thing(PropKind.Bench, "TrafficBench", 2f, 0.9f, 0.7f);
            Thing(PropKind.Simit, "TrafficIstSimit", 2.1f, 2.4f, 1.5f);
            Thing(PropKind.Hydrant, "CityGenHydrant", 0.5f, 0.9f, 0.5f);
            Thing(PropKind.Dumpster, "CityGenDumpster", 2f, 1.4f, 1.2f);
            Thing(PropKind.Planter, "CityGenPlanter", 3f, 0.8f, 1.2f);
            Thing(PropKind.Playground, "TrafficSubPlayground", 14f, 4.2f, 9f);
            Thing(PropKind.Gazebo, "TrafficSubGazebo", 8f, 5.6f, 8f);
            Thing(PropKind.Container, "CityGenContainer", 6f, 2.6f, 2.5f);
            Thing(PropKind.RoofUnit, "TrafficRoofUnit", 3f, 2f, 3f);
            Thing(PropKind.Lanterns, "TrafficTokyoLanterns", 10f, 1.2f, 0.7f, Vector3.zero);
            Thing(PropKind.Ferry, "TrafficIstFerry", 9f, 13f, 40f, Vector3.zero);
            Thing(PropKind.Skyline, "TrafficIstSkyline", 320f, 90f, 37.3f, Vector3.zero);
            k.trees = new[] { "Pine0", "Pine1", "Pine2" }.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(Pines + n + ".prefab")).Where(t => t).ToArray();
            k.treeModelHeights = k.trees.Select(t => t.GetComponentsInChildren<Renderer>(true).Max(r => r.bounds.max.y)).ToArray();
            k.streetTrees = new[] { "Alder0", "Alder1", "Alder2" }.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(Broadleaf + n + ".prefab")).Where(t => t).ToArray();
            k.streetTreeModelHeights = k.streetTrees.Select(t => t.GetComponentsInChildren<Renderer>(true).Max(r => r.bounds.max.y)).ToArray();
        }

        const string Meshes = Folder + "/Kit_Mahalle_Meshes.asset";

        // the cell a model's walls are painted in, and what it is painted in instead: cells of the 16 x 16 palette
        static readonly (string model, Vector2Int wall)[] Walls =
        {
            ("TrafficIstHouse", new(12, 0)), ("TrafficIstHouseB", new(8, 3)), ("TrafficIstHouseC", new(13, 15)), ("TrafficIstHouseD", new(0, 12)),
            ("CityGenRowHouse", new(7, 3)), ("TrafficApartment", new(8, 3)), ("TrafficShop", new(11, 3)), ("CityGenCornerShop", new(8, 3)), ("CityGenMidrise", new(8, 3)),
            ("TrafficSubHouseA", new(6, 12)), ("TrafficSubHouseB", new(14, 3)), ("TrafficSubHouseC", new(8, 3)),
        };

        // cream, butter, peach, terracotta, brick, sage, slate blue, light blue, white, rose, teal
        static readonly Vector2Int[] Paints =
        {
            new(8, 3), new(10, 13), new(12, 13), new(2, 13), new(13, 15), new(0, 12), new(14, 14), new(0, 2), new(2, 12), new(7, 13), new(1, 13),
        };

        /// <summary>Every row house in six paints, half of them with darker roof tiles: the model's mesh with its palette cells moved, saved as one asset.</summary>
        static void Colours(CityKit kit)
        {
            AssetDatabase.DeleteAsset(Meshes);
            bool first = true;
            for (int b = 0; b < kit.buildings.Count; b++)
            {
                var building = kit.buildings[b];
                int known = System.Array.FindIndex(Walls, w => building.model && w.model == building.model.name);
                if (known < 0) continue;
                var earlier = kit.buildings.Take(b).FirstOrDefault(o => o.model == building.model);
                if (earlier != null)
                {
                    building.looks = earlier.looks;
                    continue;
                }
                var source = building.model.GetComponentInChildren<MeshFilter>().sharedMesh;
                building.looks = new Mesh[6];
                for (int i = 0; i < 6; i++)
                {
                    var cells = new Dictionary<Vector2Int, Vector2Int> { [Walls[known].wall] = Paints[(known * 3 + i * 5) % Paints.Length] };
                    if (i % 2 == 1) cells[new Vector2Int(13, 3)] = new Vector2Int(12, 3);
                    var mesh = Painted(source, cells);
                    mesh.name = $"{building.model.name}_{i}";
                    if (first) AssetDatabase.CreateAsset(mesh, Meshes);
                    else AssetDatabase.AddObjectToAsset(mesh, Meshes);
                    first = false;
                    building.looks[i] = mesh;
                }
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>The light car kit's everyday cars in three paints each, body and wheels in one mesh, added to the same asset.</summary>
        static void Cars(CityKit kit)
        {
            kit.parkedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/CarKit.mat");
            var parked = new List<Mesh>();
            // strips of the car kit's 16 x 4 colour map: the body's own, then white, near black, grey blue, blue, red, green, yellow
            var body = new Vector2Int(13, 2);
            var paints = new Vector2Int[] { new(13, 1), new(5, 1), new(11, 1), new(15, 2), new(5, 0), new(7, 2), new(9, 2) };
            var models = new[] { "sedan", "hatchback-sports", "suv", "van", "truck", "sedan-sports" };
            for (int m = 0; m < models.Length; m++)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/CarKit/Models/" + models[m] + ".fbx");
                if (!model) continue;
                var parts = model.GetComponentsInChildren<MeshFilter>(true).Select(f => new CombineInstance { mesh = f.sharedMesh, transform = f.transform.localToWorldMatrix }).ToArray();
                for (int i = 0; i < 3; i++)
                {
                    var mesh = new Mesh { name = $"Parked_{models[m]}_{i}" };
                    mesh.CombineMeshes(parts, true, true);
                    mesh.RecalculateBounds();
                    var box = mesh.bounds;
                    float scale = 4.4f / box.size.z;
                    var foot = new Vector3(box.center.x, box.min.y, box.center.z);
                    mesh.vertices = mesh.vertices.Select(v => (v - foot) * scale).ToArray();
                    var paint = paints[(m * 3 + i) % paints.Length];
                    mesh.uv = mesh.uv.Select(u => new Vector2Int((int)(u.x * 16f), (int)(u.y * 4f)) == body ? u + new Vector2((paint.x - body.x) / 16f, (paint.y - body.y) / 4f) : u).ToArray();
                    mesh.uv2 = null;
                    mesh.RecalculateBounds();
                    mesh.UploadMeshData(true);
                    AssetDatabase.AddObjectToAsset(mesh, Meshes);
                    parked.Add(mesh);
                }
            }
            kit.parked = parked.ToArray();
            AssetDatabase.SaveAssets();
        }

        static Mesh Painted(Mesh source, Dictionary<Vector2Int, Vector2Int> cells)
        {
            using var data = MeshUtility.AcquireReadOnlyMeshData(source);
            var from = data[0];
            int n = from.vertexCount;
            using var vertices = new NativeArray<Vector3>(n, Allocator.Temp);
            using var normals = new NativeArray<Vector3>(n, Allocator.Temp);
            using var uvs = new NativeArray<Vector2>(n, Allocator.Temp);
            using var triangles = new NativeArray<int>(from.GetSubMesh(0).indexCount, Allocator.Temp);
            from.GetVertices(vertices);
            from.GetNormals(normals);
            from.GetUVs(0, uvs);
            from.GetIndices(triangles, 0);
            var painted = uvs.ToArray();
            for (int i = 0; i < n; i++)
                if (cells.TryGetValue(new Vector2Int((int)(painted[i].x * 16f), (int)(painted[i].y * 16f)), out var cell)) painted[i] = new Vector2((cell.x + 0.5f) / 16f, (cell.y + 0.5f) / 16f);
            var mesh = new Mesh { vertices = vertices.ToArray(), normals = normals.ToArray(), uv = painted, triangles = triangles.ToArray() };
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
