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

        /// <summary>The kit alone again (after a change in this file): houses with windows, street things, parked cars, flora. The skeleton is left as it is.</summary>
        [MenuItem("Car Party/City Generator/Update Shore Kit (windows, props, cars, flora)", priority = 61)]
        public static void UpdateKit()
        {
            var city = Shore();
            FillKit(city.kit);
            EditorUtility.SetDirty(city.kit);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The drawn skeleton's special lots into the asset, the rest of it untouched.</summary>
        public static void UpdateSpecials()
        {
            var city = Shore();
            var drawn = ScriptableObject.CreateInstance<CitySkeleton>();
            FillSkeleton(drawn);
            city.skeleton.specials = drawn.specials;
            Object.DestroyImmediate(drawn);
            EditorUtility.SetDirty(city.skeleton);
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
            Special(BlockKind.Police, 176, 10, 1300, 3000);
            Special(BlockKind.Hideout, -10, -120, 1100, 3000);
            Special(BlockKind.Petrol, 200, -150, 600, 2200);
            Special(BlockKind.Square, 34, 10, 700, 2500);
            Special(BlockKind.Park, 150, -90, 700, 3000);
            Special(BlockKind.Bazaar, 0, 120, 500, 1800);
            Special(BlockKind.CarPark, 120, -160, 900, 2500);
            Special(BlockKind.School, 170, -165, 1000, 3000);
            Special(BlockKind.Park, 60, 25, 500, 2000);
            Special(BlockKind.Site, 150, 40, 600, 2200);
            Special(BlockKind.Pitch, 30, -90, 1000, 2600);
            Special(BlockKind.CarPark, 70, 70, 600, 1800);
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
            k.palette = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/CityGen/Cities/City_Palette.mat");
            k.water = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Arenas/ParkFerry_Water.mat");
            k.buildings = new List<CityKit.Building>
            {
                CityHouseKit.Building("ModaApartment", 1.3f, home, far, centre),
                CityHouseKit.Building("ModaCumba", 1.5f, home, far, shop),
                CityHouseKit.Building("ModaStone", 1f, home, far, shop, centre),
                CityHouseKit.Building("ModaBlock", 0.7f, home, far, centre),
                CityHouseKit.Building("ModaShop", 1.6f, shop, centre, far),
                CityHouseKit.Building("ModaCafe", 1.5f, shop, home),
                CityHouseKit.Building("ModaMansion", 1.4f, villa),
                CityHouseKit.Building("ModaGardenFlats", 0.8f, villa, home),
                Building("CityGenBank", 24f, 14f, 18f, 2f, centre),
                Building("TrafficOffice", 22f, 20f, 22f, 4f, centre),
                Building("CityGenMidrise", 22f, 24f, 22f, 3f, centre),
                Building("CityGenMidrise", 22f, 24f, 22f, 0.25f, home, far),
            };
            foreach (var building in k.buildings)
                building.flatRoof = building.model && building.model.name is "ModaShop" or "TrafficOffice" or "CityGenMidrise" or "CityGenBank";
            k.rocks = new[] { "Boulder0", "Boulder1" }.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(Pines + n + ".prefab")).Where(r => r).ToArray();
            Colours(k);
            Cars(k);
            k.police = Building("TrafficPoliceStation", 44f, 12f, 18f, 1f);
            k.hideout = Building("CityGenHideout", 26f, 9f, 22f, 1f);
            k.school = Building("TrafficSubSchool", 46.3f, 12.5f, 22.1f, 1f);
            // no mosque and no skyline of domes and minarets (owner's decision, 2026-12-17)
            k.mosque = null;
            k.petrol = Building("CityGenGasStation", 18f, 6f, 12f, 1f);
            k.glass = WindowMaterial();
            k.setts = SettMaterial();
            k.ways = WayMaterial();
            k.earth = EarthMaterial();
            CityDress.Materials(k);
            k.things = new List<CityKit.Thing>();
            void Thing(PropKind kind, string name, float x, float y, float z, Vector3? solid = null) =>
                k.things.Add(new CityKit.Thing { kind = kind, model = Model(name), size = new Vector3(x, y, z), solid = solid ?? new Vector3(x, y, z) });
            // what a car can knock over: closing speed (m/s), kg, knock (CarParty.Audio.ImpactSound: 1 wood, 3 concrete, 5 metal), pieces it shatters into
            void Loose(PropKind kind, float speed, float kg, int sound, int pieces = 0)
            {
                var thing = k.Find(kind);
                if (thing == null || !thing.model) return;
                thing.breakSpeed = speed;
                thing.mass = kg;
                thing.sound = sound;
                thing.pieces = pieces > 0 ? KeptPieces(CityFacades.Pieces(thing.model.GetComponentInChildren<MeshFilter>().sharedMesh, thing.model.name, pieces)) : System.Array.Empty<Mesh>();
            }
            Thing(PropKind.Kiosk, "CityGenKiosk", 3f, 3f, 3f);
            Thing(PropKind.BusStop, "CityGenBusStop", 4f, 3f, 1.6f);
            Thing(PropKind.Bench, "TrafficBench", 2f, 0.9f, 0.7f);
            Thing(PropKind.Simit, "TrafficIstSimit", 2.1f, 2.4f, 1.5f);
            Thing(PropKind.Hydrant, "CityGenHydrant", 0.5f, 0.9f, 0.5f);
            Thing(PropKind.Dumpster, "CityGenDumpster", 2f, 1.4f, 1.2f);
            Thing(PropKind.Playground, "TrafficSubPlayground", 14f, 4.2f, 9f);
            Thing(PropKind.Gazebo, "TrafficSubGazebo", 8f, 5.6f, 8f);
            Thing(PropKind.Container, "CityGenContainer", 6f, 2.6f, 2.5f);
            Thing(PropKind.RoofUnit, "TrafficRoofUnit", 3f, 2f, 3f);
            Thing(PropKind.Lanterns, "TrafficTokyoLanterns", 10f, 1.2f, 0.7f, Vector3.zero);
            Thing(PropKind.Ferry, "TrafficIstFerry", 9f, 13f, 40f, Vector3.zero);
            Loose(PropKind.BusStop, 6f, 90f, 5, pieces: 7);
            Loose(PropKind.Dumpster, 4.5f, 140f, 5);
            Loose(PropKind.Bench, 3f, 45f, 1);
            Loose(PropKind.Hydrant, 4f, 60f, 5);
            Loose(PropKind.Simit, 3f, 50f, 1, pieces: 4);
            // lamps, signals, gates, fences, road works: the city's own prefabs
            CityPropKit.Use(k);
            k.trees = new[] { "Pine0", "Pine1", "Pine2" }.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(Pines + n + ".prefab")).Where(t => t).ToArray();
            k.treeModelHeights = k.trees.Select(t => t.GetComponentsInChildren<Renderer>(true).Max(r => r.bounds.max.y)).ToArray();
            // the street trees, bushes and hedges are the plants every generated map shares (CityFlora, Art/Flora)
            var (hedges, grass) = CityFlora.Make();
            k.hedges = hedges;
            k.hedgeLengths = CityFlora.HedgeLengths.ToArray();
            k.floraMaterials = CityFlora.Materials();
            k.grassClump = grass;
            k.grassMaterials = CityFlora.GrassMaterials();
            // a clump every five square metres or so: dotted, not a lawn of geometry
            k.grassDensity = 0.22f;
            k.streetTrees = CityFlora.StreetTrees.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{CityFlora.Folder}/{n}.prefab")).Where(t => t).ToArray();
            k.streetTreeModelHeights = k.streetTrees.Select(t => t.GetComponentsInChildren<MeshFilter>(true).Max(f => f.sharedMesh.bounds.max.y)).ToArray();
            k.bushes = CityFlora.Bushes.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{CityFlora.Folder}/{n}.prefab")).Where(t => t).ToArray();
            // the parks: the race tracks' pines among the leafy round and tall trees
            var leafy = k.streetTrees.Take(2).ToArray();
            k.trees = k.trees.Concat(leafy).ToArray();
            k.treeModelHeights = k.treeModelHeights.Concat(k.streetTreeModelHeights.Take(leafy.Length)).ToArray();
            Windows(k);
            CityDress.Things(k, Save);
            AssetDatabase.SaveAssets();
        }

        const string Meshes = Folder + "/Kit_Mahalle_Meshes.asset";

        // the cell a model's walls are painted in, and what it is painted in instead: cells of the 16 x 16 palette
        static readonly (string model, Vector2Int wall)[] Walls =
        {
            ("ModaApartment", CityHouseKit.Wall), ("ModaCumba", CityHouseKit.Wall), ("ModaStone", CityHouseKit.Wall), ("ModaBlock", CityHouseKit.Wall), ("ModaShop", CityHouseKit.Wall),
            ("ModaCafe", CityHouseKit.Wall), ("ModaMansion", CityHouseKit.Wall), ("ModaGardenFlats", CityHouseKit.Wall), ("CityGenMidrise", new(8, 3)),
        };

        // plaster, as Moda is painted: cream, butter, peach, white, sand, light blue, rose, sage
        static readonly Vector2Int[] Paints = { new(8, 3), new(10, 13), new(12, 13), new(2, 12), new(11, 3), new(8, 13), new(7, 13), new(0, 12) };
        // boards: the wooden houses are the colourful ones
        static readonly Vector2Int[] Boards = { new(14, 14), new(2, 13), new(1, 13), new(15, 8), new(2, 12), new(10, 13) };
        // and a mansion is white or nearly
        static readonly Vector2Int[] Pales = { new(15, 15), new(2, 12), new(8, 3), new(8, 13), new(10, 13), new(15, 15) };
        // doors, shutters and panels; awnings and boards over shops
        static readonly Vector2Int[] Doors = { new(12, 1), new(8, 2), new(3, 11), new(7, 12), new(15, 3), new(12, 0) };
        static readonly Vector2Int[] Cloths = { new(1, 3), new(2, 8), new(1, 7), new(7, 12), new(9, 7), new(3, 11) };

        /// <summary>Every row house in six paints, half of them with darker roof tiles: the model's mesh with its palette cells moved, saved as one asset.</summary>
        static void Colours(CityKit kit)
        {
            AssetDatabase.DeleteAsset(Meshes);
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
                    var paints = Walls[known].model switch { "ModaCumba" or "ModaCafe" => Boards, "ModaMansion" => Pales, _ => Paints };
                    var cells = new Dictionary<Vector2Int, Vector2Int> { [Walls[known].wall] = paints[(known * 3 + i * (paints.Length == 8 ? 5 : 1)) % paints.Length] };
                    if (Walls[known].model.StartsWith("Moda"))
                    {
                        cells[CityHouseKit.Door] = Doors[(known + i) % Doors.Length];
                        cells[CityHouseKit.Cloth] = Cloths[(known * 2 + i) % Cloths.Length];
                    }
                    if (i % 2 == 1) cells[new Vector2Int(13, 3)] = new Vector2Int(12, 3);
                    var mesh = Painted(source, cells);
                    mesh.name = $"{building.model.name}_{i}";
                    building.looks[i] = mesh;
                }
            }
        }

        /// <summary>Every house's glass cut out for the shared window shader (CityFacades.Split): its painted looks, or its own mesh as its one look;
        /// saved with the street things' pieces in one asset.</summary>
        static void Windows(CityKit kit)
        {
            var done = new Dictionary<Mesh, Mesh>();
            foreach (var building in kit.buildings.Append(kit.police).Append(kit.hideout).Append(kit.school).Append(kit.mosque).Append(kit.petrol))
            {
                if (building == null || !building.model) continue;
                var looks = building.looks.Length > 0 ? building.looks : new[] { building.model.GetComponentInChildren<MeshFilter>().sharedMesh };
                building.looks = looks.Select(look =>
                {
                    if (done.TryGetValue(look, out var split)) return split;
                    split = CityFacades.Split(look, building.looks.Length > 0 ? look.name : building.model.name + "_glass");
                    split = CityDress.House(split, building.model.name) ?? split;
                    Save(split);
                    return done[look] = split;
                }).ToArray();
            }
            AssetDatabase.SaveAssets();
        }

        static void Save(Mesh mesh)
        {
            // an empty mesh holds the file, so no kit mesh takes the file's name
            if (!AssetDatabase.LoadMainAssetAtPath(Meshes)) AssetDatabase.CreateAsset(new Mesh { name = "Kit_Mahalle_Meshes" }, Meshes);
            AssetDatabase.AddObjectToAsset(mesh, Meshes);
        }

        static Mesh[] KeptPieces(Mesh[] pieces)
        {
            foreach (var piece in pieces) Save(piece);
            return pieces;
        }

        /// <summary>The market streets' granite.</summary>
        static Material SettMaterial() => Paving("City_Setts");

        /// <summary>The ways in over the pavement: the same stones in the shore walk's brick, a paler course round them. Told from asphalt and pavement at a glance.</summary>
        public static Material WayMaterial() => Paving("City_Ways", m =>
        {
            m.SetColor("_Granite", new Color(0.56f, 0.30f, 0.22f));
            m.SetColor("_GraniteWarm", new Color(0.66f, 0.40f, 0.28f));
            m.SetColor("_Edging", new Color(0.72f, 0.69f, 0.62f));
        });

        // its colours are set once, when it is made: they can be changed in the material
        static Material Paving(string name, System.Action<Material> fresh = null)
        {
            string path = $"{Folder}/{name}.mat";
            const string maps = "Assets/_Game/Art/MapPaint/Resources/MapPaint/MapPaint_Paver";
            var shader = Shader.Find("CarParty/City Setts");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader) { name = name };
                fresh?.Invoke(m);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_SettMap", AssetDatabase.LoadAssetAtPath<Texture2D>(maps + ".png"));
            m.SetTexture("_SettNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(maps + "_N.png"));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The park's earth: the race maps' dirt that crumbles over what is under it, in a Moda park's reddish brown.</summary>
        static Material EarthMaterial()
        {
            const string path = Folder + "/City_Earth.mat", from = "Assets/_Game/CombatGen/Materials/Ground/M_Meadow_Seam.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(AssetDatabase.LoadAssetAtPath<Material>(from)) { name = "City_Earth" };
                foreach (string pass in new[] { "DepthOnly", "DepthNormals", "MOTIONVECTORS" }) m.SetShaderPassEnabled(pass, false);
                AssetDatabase.CreateAsset(m, path);
            }
            void Colour(string property, string hex)
            {
                if (ColorUtility.TryParseHtmlString("#" + hex, out var c)) m.SetColor(property, c);
            }
            Colour("_Earth", "94775A");
            Colour("_EarthDark", "786048");
            Colour("_Packed", "AA8E6C");
            m.SetFloat("_Stones", 0.55f);
            EditorUtility.SetDirty(m);
            return m;
        }

        const string WindowPath = Folder + "/City_Windows.mat";

        /// <summary>The houses' glass: the race and drift maps' window shader (CarParty/Building Facade), set for flats: one room behind each pane,
        /// curtains in most, lit here and there by day and more at night.</summary>
        static Material WindowMaterial()
        {
            var shader = Shader.Find("CarParty/Building Facade");
            if (!shader)
            {
                Debug.LogError("[City] CarParty/Building Facade is missing: the houses keep their painted glass.");
                return null;
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(WindowPath);
            if (!m)
            {
                m = new Material(shader) { name = "City_Windows" };
                AssetDatabase.CreateAsset(m, WindowPath);
            }
            m.shader = shader;
            void Colour(string property, string hex)
            {
                if (ColorUtility.TryParseHtmlString("#" + hex, out var c)) m.SetColor(property, c);
            }
            // the wall colour only shows where a pane is a core's grid line
            Colour("_BaseColor", "3B4F60");
            Colour("_Band", "3B4F60");
            Colour("_Frame", "ECE8DE");
            Colour("_Glass", "5C7F94");
            m.SetFloat("_BandHeight", 0f);
            m.SetFloat("_Smoothness", 0.5f);
            m.SetFloat("_Stain", 0f);
            m.SetVector("_Cell", new Vector4(1.3f, 1.7f, 0f, 0f));
            m.SetVector("_Opening", new Vector4(0.94f, 0.94f, 0f, 0f));
            m.SetFloat("_Raise", 0f);
            m.SetFloat("_Reveal", 0.06f);
            m.SetFloat("_FrameWidth", 0.05f);
            m.SetFloat("_Panes", 2f);
            m.SetFloat("_PaneRows", 1f);
            m.SetFloat("_Mirror", 0.16f);
            m.SetFloat("_RoomBays", 1f);
            m.SetFloat("_RoomDepth", 4f);
            m.SetFloat("_Office", 0f);
            m.SetFloat("_Blinds", 0.7f);
            m.SetFloat("_LitDay", 0.05f);
            m.SetFloat("_LitNight", 0.45f);
            m.SetFloat("_Glow", 1.5f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The parked cars are the game's own car models, dressed at run time the way Park It dresses its parked cars.</summary>
        static void Cars(CityKit kit)
        {
            kit.carLibrary = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
            if (!kit.carLibrary) Debug.LogError("[City] No car library: the streets stay without parked cars.");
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
            return mesh;
        }
    }
}
