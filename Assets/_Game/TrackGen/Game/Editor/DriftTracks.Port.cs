using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.Surfaces;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;

namespace CarParty.TrackGen.Game.EditorTools
{
    public static partial class DriftTracks
    {
        /// <summary>
        /// Konteyner Limanı: the old port's corners on a broad quay at the end of a peninsula. Works fill its neck (tank farm,
        /// refinery, brick mills, silos, chimneys), the town and its towers stand on the mainland behind.
        /// The yard inside the course (containers, cranes, loading bays and all that moves there) is the old map's own.
        /// </summary>
        sealed class Port : Map
        {
            const string BiomePath = "Assets/_Game/TrackGen/Biomes/Biome_Port.asset";
            const string GulfPath = "Assets/_Game/TrackGen/Biomes/Biome_GulfNight.asset";
            const string MeadowPath = "Assets/_Game/TrackGen/Biomes/Biome_Meadow.asset";
            const string PortArt = "Assets/_Game/Art/Drift/PortGenerated/";
            const string PortTextures = "Assets/_Game/Art/Drift/Textures/";
            const string Buildings = "Assets/_Game/TrackGen/Biomes/GulfNight/Models/";
            const string Arenas = "Assets/_Game/Art/Arenas/", Party = "Assets/_Game/Art/Resources/Party/";
            const string CopingPath = "Assets/_Game/Art/Drift/Materials/Quay___concrete_coping_33538863.mat";

            // the old map: yard height, and the quay's edge out from the middle line
            const float OldYard = -0.15f, OldEdge = 11.6f, WaterLevel = -1.4f;
            const float Lift = HarbourQuay.YardY - OldYard;
            // the gantries stand astride the road: a little bigger, their legs clear the wider barriers
            const float CraneScale = 1.15f;
            static readonly Vector2 Lighthouse = new(250f, 40f);

            public override string Key => "Port";
            public override string Title => "Konteyner Limanı";
            public override DriftCourse Course => DriftCourses.Harbour;
            public override string Land => "Concrete";

            public override void Configure(TrackDefinition d)
            {
                d.biome = Biome();
                d.circuit = null; // the biome has a venue of its own: town, masts, stands
                d.bands.runoffMin = 2f;
                d.bands.runoffMax = 2.8f;
                d.barriers.concreteAroundStart = 60f;
                d.trackside.startGrandstandLength = 34f;
                d.trackside.marshalSpacing = 600f;
                d.terrain = new TrackTerrainSettings
                {
                    margin = 400f, resolution = HeightmapResolution._1025, platform = 6f, blend = 50f, maxSlope = 0.4f, seed = 31, amplitude = 7f,
                    scale = 220f, heightOffset = 4f, erosion = 0f, rockSlope = 30f, dirtAroundBarrier = 0f,
                };
            }

            static TrackBiome Biome()
            {
                var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(BiomePath);
                if (!biome)
                {
                    AssetDatabase.CopyAsset(GulfPath, BiomePath);
                    biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(BiomePath);
                }
                var meadow = AssetDatabase.LoadAssetAtPath<TrackBiome>(MeadowPath);
                // works, not woods: only stones along the shore and up the hills
                biome.scatter = meadow.scatter.Where(rule => rule.maxRock > 0.9f).ToList();
                biome.terrainLayers = meadow.terrainLayers;
                biome.grassTexture = null;
                biome.grassDensity = 0;
                var venue = biome.venue;
                venue.enabled = true;
                venue.bands = new VenueBandLook(); // the generator's own
                venue.stands = JsonUtility.FromJson<VenueStands>(JsonUtility.ToJson(Stands().venue.stands));
                TrackKitBuilder.DressVenue(venue, StandStyle.Scaffold);
                venue.fences.enabled = false;
                venue.atmosphere.enabled = false; // day and night are HarbourNight's
                venue.floodlights.spacing = 72f;
                venue.floodlights.bothSides = false; // not in the sightline across the bends
                venue.floodlights.realLights = 18;
                venue.floodlights.intensity = 3600f;
                venue.floodlights.range = 80f;
                venue.floodlights.spotAngle = 100f; // the pools meet: no bend left dark between two masts
                venue.floodlights.colour = new Color(1f, 0.82f, 0.58f);
                venue.floodlights.gap = 4f;
                // the town starts behind the works: mills and flats first, towers at the back
                GameObject Building(string name) => Load<GameObject>(Buildings + name + ".fbx");
                venue.city.low = new[] { Building("GV_Mill"), Building("GV_Factory"), Building("GV_Block0"), Building("GV_Shops") };
                venue.city.mid = new[] { Building("GV_Block0"), Building("GV_Block1"), Building("GV_Hotel"), Building("GV_Block0") };
                venue.city.high = new[] { Building("GV_Tower0"), Building("GV_Tower1"), Building("GV_Tower2"), Building("GV_Block1") };
                venue.city.clearance = 196f;
                venue.city.lot = 44f;
                venue.city.density = 0.8f;
                venue.city.patchiness = 0.32f;
                venue.city.patchScale = 130f;
                venue.city.midFrom = 262f;
                venue.city.highFrom = 335f;
                venue.surroundings.skylineCount = 0; // it would stand in the open sea
                venue.surroundings.water = true;
                venue.surroundings.waterSurface = false;
                venue.surroundings.waterLevel = WaterLevel;
                venue.surroundings.yachtCount = 10;
                EditorUtility.SetDirty(biome);
                return biome;
            }

            public override void Components(GameObject generator)
            {
                var quay = generator.AddComponent<HarbourQuay>();
                var outline = new List<Vector2>();
                var open = new List<Vector4>();
                FromParts("Port", old => Outline(old, outline, open));
                if (outline.Count == 0) Debug.LogError("[DriftTracks] the old port's yard was not found: the harbour has no ground inside.");
                quay.Set(outline, open, Load<Material>(PortArt + "Concrete_Yard.mat"), Load<Material>(PortArt + "Concrete_QuayWall.mat"), Load<Material>(CopingPath));
            }

            static T Load<T>(string path) where T : UnityEngine.Object
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(path);
                if (!asset) Debug.LogError($"[DriftTracks] no {path}.");
                return asset;
            }

            /// <summary>The old yard's outline: the course's middle line, cut across at each closed-off bay (its walls' top edges).</summary>
            static void Outline(Transform old, List<Vector2> outline, List<Vector4> open)
            {
                var walls = old.Find("Land/Quay walls").GetComponent<MeshFilter>().sharedMesh.vertices;
                var line = DriftCourses.Harbour.Line(3f);
                var bays = new List<(int i, int j, Vector2 a, Vector2 b)>();
                for (int q = 0; q + 3 < walls.Length; q += 4)
                {
                    var top = walls.Skip(q).Take(4).Where(v => Mathf.Abs(v.y - OldYard) < 0.01f).Select(v => new Vector2(v.x, v.z)).ToArray();
                    if (top.Length != 2) continue; // the lighthouse's isle
                    int Nearest(Vector2 p) => Enumerable.Range(0, line.Count).OrderBy(i => Mathf.Abs((line[i] - p).magnitude - OldEdge) + (line[i] - p).magnitude).First();
                    int i = Nearest(top[0]), j = Nearest(top[1]);
                    bays.Add(i < j ? (i, j, top[0], top[1]) : (j, i, top[1], top[0]));
                }
                for (int i = 0; i < line.Count; i++)
                {
                    var bay = bays.FirstOrDefault(b => b.i == i);
                    if (bay != default)
                    {
                        outline.Add(bay.a);
                        outline.Add(bay.b);
                        open.Add(new Vector4(bay.a.x, bay.a.y, bay.b.x, bay.b.y));
                        i = bay.j;
                        continue;
                    }
                    outline.Add(line[i]);
                }
            }

            public override float? Floor(Dresser on, Vector3 at)
            {
                var quay = on.generator.GetComponent<HarbourQuay>();
                var p = Dresser.Flat(at);
                return quay.InYard(p) ? HarbourQuay.YardY : quay.DeckAt(p);
            }

            public override void Air(DriftAtmosphere air)
            {
                // a clear day by the sea
                air.Configure(new Vector3(43f, -38f, 0f), new Color(1f, 0.95f, 0.85f), 1.6f,
                    new Color(0.74f, 0.85f, 0.94f), 0.0009f, new Color(0.36f, 0.62f, 0.94f), new Color(0.5f, 0.68f, 0.95f),
                    new Color(0.9f, 0.88f, 0.82f), new Color(0.38f, 0.42f, 0.46f), 1f);
                air.ClearToSky().Sky(SkyStyle.Day).Within(900f);
            }

            static void NightAir(DriftAtmosphere air)
            {
                // the floodlights light the track: moon and sky stay low and blue, or their pools and shadows drown
                // (moon 0.32 and the brighter sky read as an even daylight over the whole yard: the pools did not show)
                air.Configure(new Vector3(42f, -60f, 0f), new Color(0.55f, 0.68f, 1f), 0.2f,
                    new Color(0.12f, 0.145f, 0.27f), 0.0011f, new Color(0.04f, 0.07f, 0.17f), new Color(0.12f, 0.16f, 0.28f),
                    new Color(0.12f, 0.14f, 0.22f), new Color(0.065f, 0.07f, 0.1f), 1f);
                air.ClearToSky().Sky(SkyStyle.Night).Within(900f).Glow(1f);
            }

            public override void Look(TrackGenerator generator)
            {
                generator.SetBandMaterial(BandType.Asphalt, From("M_Drift_Port_Asphalt", RaceMaterials + "M_Race_Meadow_Asphalt.mat", m =>
                {
                    Set(m, "_Color", "3A3F49");
                    Set(m, "_ColorAged", "505660");
                    m.SetFloat("_Aged", 0.3f);
                    m.SetFloat("_Rubber", 0.75f);
                    m.SetFloat("_Cracks", 0.1f);
                    m.SetFloat("_Patches", 0.2f);
                    m.SetFloat("_Dust", 0.1f);
                    // the yard is slid across, not lapped: sweeping tyre marks and polished rubber instead of a racing line
                    m.SetFloat("_Drift", 1f);
                    // real track asphalt instead of the drawn stones: Poly Haven's Asphalt Track (CC0, 2 m square, 2K; the
                    // Blender bake Port_Asphalt_* from ArtSource/Textures/_build/asphalt_bake.py is the other one to try);
                    // mean and smoothness measured off the texture
                    m.SetFloat("_Stones", 0f);
                    m.SetFloat("_AsphaltMix", 1f);
                    m.SetTexture("_AsphaltTex", AssetDatabase.LoadAssetAtPath<Texture2D>(PortTextures + "Port_Asphalt_Track_Albedo.png"));
                    m.SetTexture("_AsphaltNrm", AssetDatabase.LoadAssetAtPath<Texture2D>(PortTextures + "Port_Asphalt_Track_Normal.png"));
                    m.SetFloat("_AsphaltTile", 2f);
                    m.SetFloat("_AsphaltMean", 0.0147f);
                    m.SetFloat("_AsphaltSmooth", 0.1687f);
                    m.SetFloat("_DetailFar", 40f);
                    // the yard shone too much: a quarter of the gloss, wet nights included
                    m.SetFloat("_Gloss", 0.25f);
                }));
                generator.SetBandMaterial(BandType.EdgeLine, From("M_Drift_Port_EdgeLine", RaceMaterials + "M_Race_Meadow_EdgeLine.mat", m => m.SetFloat("_Chips", 0.1f)));
                generator.SetBandMaterial(BandType.Runoff, From("M_Drift_Port_Runoff", RaceMaterials + "M_Race_Meadow_Runoff.mat", m =>
                {
                    Set(m, "_PaintColor", "9FA5A6");
                    m.SetFloat("_Chips", 0.05f);
                }));
                generator.SetBandMaterial(BandType.Kerb, From("M_Drift_Port_Kerb", RaceMaterials + "M_Race_Meadow_Kerb.mat", m =>
                {
                    m.SetFloat("_Wear", 0.15f);
                    m.SetFloat("_Dirt", 0.1f);
                }));
                var land = From("M_Drift_Port_Land", RaceMaterials + "M_Race_Meadow_Terrain.mat", m =>
                {
                    Set(m, "_GrassLush", "9C988C");
                    Set(m, "_GrassDry", "ADA695");
                    Set(m, "_GrassDark", "87847B");
                    m.SetFloat("_Flowers", 0f);
                    Set(m, "_DirtColor", "8C8069");
                    Set(m, "_RockColor", "B4AA99");
                    Set(m, "_RockDark", "6E665C");
                });
                generator.SetBandMaterial(BandType.Grass, land);
                generator.SetBandMaterial(BandType.Gravel, generator.GetBandMaterial(BandType.Runoff));
                generator.TerrainMaterial = land;
                generator.SetBarrierMaterial(BarrierType.Armco, AssetDatabase.LoadAssetAtPath<Material>(RaceMaterials + "M_Race_ArmcoSteel.mat"));
                generator.SetBarrierMaterial(BarrierType.Concrete, AssetDatabase.LoadAssetAtPath<Material>(RaceMaterials + "M_Race_Concrete.mat"));
                generator.SetBarrierMaterial(BarrierType.TyreWall, Tyres());
            }

            public override void Paddock(Dresser on, Transform group, Func<float, float, Vector3> at, Vector3 toRoad)
            {
                for (int k = 0; k < 3; k++)
                {
                    on.Place(group, "Pallet", at(-28f + k * 22f, 19f), Dresser.Facing(toRoad), 1.3f, 1f);
                    on.Place(group, "CargoCrate", at(-28f + k * 22f, 21f), Dresser.Facing(toRoad), 1.3f, 1f);
                }
            }

            public override void WallEnd(Dresser on, Transform group, int sample, float outside)
            {
                for (int k = 0; k < 3; k++)
                    on.Place(group, "TrafficCone", on.Beside(DebrisPlanner.Advance(on.line, sample, -k * 1.4f), outside, 1.8f), Quaternion.identity, 1.2f, 0.35f);
            }

            // ---- the harbour

            public override void Life(Dresser on)
            {
                var quay = on.generator.GetComponent<HarbourQuay>();
                var harbour = on.Group("Harbour");
                var moving = on.Group("Moving life");
                Renderer[] sea = null;
                FromParts("Port", old =>
                {
                    Transform Raised(Transform t, Transform into)
                    {
                        var copy = on.Copy(t, into);
                        copy.localPosition = t.localPosition + Vector3.up * Lift;
                        return copy;
                    }
                    bool Fits(Transform t, float margin = 0f)
                    {
                        var b = OldBounds(t, old.position);
                        for (int k = 0; k < 9; k++)
                        {
                            var p = b.center + new Vector3((k % 3 - 1) * b.extents.x, 0f, (k / 3 - 1) * b.extents.z);
                            if (!on.ClearOfRoad(p, margin - 1.2f)) return false;
                        }
                        return true;
                    }

                    // ground first: the yard's slab and the lighthouse's isle, with the walls across the bays
                    var concrete = DriveSurfaceRegistry.Instance.Find("Concrete");
                    var slab = Raised(old.Find("Land"), harbour);
                    foreach (var c in slab.GetComponentsInChildren<Collider>(true)) DriveSurfaceTag.Set(c.gameObject, concrete);
                    Raised(old.Find("Harbour ground"), harbour);

                    int kept = 0, left = 0;
                    var containers = on.Group("Containers", harbour);
                    foreach (Transform t in old.Find("Containers"))
                    {
                        bool clear = true;
                        for (int k = -2; k <= 2 && clear; k++)
                            foreach (float s in new[] { -1.3f, 1.3f })
                            {
                                var p = t.localPosition + t.localRotation * new Vector3(s, 0f, k * 3.05f);
                                clear &= on.ClearOfRoad(p, -0.9f) && !on.taken.Any(o => (o.at - Dresser.Flat(p)).magnitude < o.radius + 0.4f);
                            }
                        if (clear) kept++;
                        else left++;
                        if (clear) Raised(t, containers);
                    }
                    Debug.Log($"[DriftTracks] {kept} containers kept, {left} in the way of the new road or the pits.");

                    foreach (Transform t in old.Find("Loading bays"))
                        if (Fits(t)) Raised(t, moving);
                        else Debug.LogWarning($"[DriftTracks] {t.name} does not fit beside the new road.");
                    foreach (Transform t in old.Find("Terminal"))
                        if (t.name == "PortCrane") Raised(t, harbour).localScale = t.localScale * CraneScale;
                        else if (Fits(t)) Raised(t, harbour);
                    foreach (Transform t in old.Find("Harbour life"))
                        if (t.name == "Crane at work") Raised(t, moving).localScale = t.localScale * CraneScale; // rides on the crane
                        else if (t.name == "Gulls" || Fits(t)) Raised(t, moving);
                        else Debug.LogWarning($"[DriftTracks] {t.name} at {t.localPosition} does not fit beside the new road.");
                    Transform ship = null;
                    foreach (Transform t in old.Find("Harbour"))
                        if (t.name.StartsWith("Lighthouse")) Raised(t, harbour);
                        else if (t.name == "CargoShip")
                        {
                            // at the quay past the stand, and two more riding at anchor
                            ship = on.Copy(t, harbour);
                            ship.localPosition = new Vector3(66f, -5.6f, -143f);
                            foreach (var (at, yaw, scale) in new[] { (new Vector3(265f, 0f, -215f), 35f, 1.5f), (new Vector3(-20f, 0f, 290f), 170f, 1.7f) })
                            {
                                var far = on.Copy(t, harbour);
                                far.localScale = t.localScale * scale;
                                far.localPosition = new Vector3(at.x, WaterLevel - 4.2f * scale, at.z);
                                far.localRotation = Quaternion.Euler(0f, yaw, 0f);
                            }
                        }

                    sea = Sea(on, old.Find("Sea"), moving, quay);
                    Sound(on, old.Find("Harbour sound"), moving, ship);
                });
                Works(on);
                Night(on, sea);
            }

            /// <summary>The industry on the neck, either side of the road that comes in from the mainland.</summary>
            static void Works(Dresser on)
            {
                var group = on.Group("Works");
                void Put(string path, float x, float z, float yaw, float scale = 1f)
                {
                    var at = new Vector3(x, 0f, z);
                    if (!on.ClearOfRoad(at, 6f)) Debug.LogWarning($"[DriftTracks] {path} at {x}, {z} stands close to the road.");
                    on.Place(group, path, at, Quaternion.Euler(0f, yaw, 0f), scale);
                }
                void Building(string name, float x, float z, float yaw) => Put(Buildings + name + ".fbx", x, z, yaw);

                // south: the tank farm, the refinery behind it, the line of pipes by the road
                foreach (var (x, z) in new[] { (-212f, -34f), (-212f, -61f), (-212f, -88f), (-239f, -34f), (-239f, -61f) }) Building("GV_Tank", x, z, x < -220f ? 180f : 0f);
                Building("GV_Plant", -243f, -91f, 0f);
                Building("GV_Stack", -270f, -92f, 0f);
                Building("GV_Plant", -284f, -62f, 90f);
                Building("GV_Factory", -322f, -38f, 0f);
                Building("GV_Mill", -318f, -86f, 0f);
                for (int k = 0; k < 6; k++) Building("GV_PipeRack", -210f - k * 24f, -15f, 0f);
                // north: mills and silos, the power station's chimney
                Building("GV_Factory", -224f, 36f, 180f);
                Building("GV_Silos", -216f, 86f, 180f);
                Building("GV_Mill", -272f, 33f, 180f);
                Building("GV_Stack", -256f, 84f, 180f);
                Building("GV_Factory", -296f, 80f, 180f);
                Building("GV_Mill", -322f, 33f, 180f);
                Put(Party + "TrafficSubWaterTower.fbx", -338f, 92f, 0f);
                foreach (var (x, z, yaw) in new[] { (-236f, 111f, 90f), (-284f, 113f, 90f), (-232f, -113f, 90f) }) Put(Party + "DerbyDockCrane.fbx", x, z, yaw);
                // what moves between them, at rest
                foreach (var (name, x, z, yaw) in new[]
                         {
                             (Arenas + "ParkStopTanker.fbx", -226f, -3f, 90f), (Arenas + "ParkStopTruck.fbx", -268f, 3f, 270f), (Arenas + "ParkStopTanker.fbx", -300f, -3f, 90f),
                             (Arenas + "ParkStopTruck.fbx", -342f, 3f, 270f), (Party + "BombTanker.fbx", -226f, -47.5f, 0f), (Party + "QuarryExcavator.fbx", -252f, 58f, 130f),
                             (Party + "QuarryTruck.fbx", -240f, 62f, 70f), (Party + "BombBoiler.fbx", -262f, -72f, 0f), (Party + "BombBoiler.fbx", -256f, -72f, 0f),
                         }) Put(name, x, z, yaw);
                var boxes = new[] { "BombContainerBlue", "BombContainerOrange", "BombContainerGreen", "BombContainerRed", "BombContainerGrey", "BombContainerYellow" };
                for (int k = 0; k < 22; k++)
                {
                    // two rows by the north shore, stacked one to three high
                    float x = -262f + k % 11 * 3.1f, z = k < 11 ? 100f : 60f;
                    for (int level = 0; level <= (int)on.Rand(0f, 2.99f); level++)
                    {
                        var box = on.Place(group, Party + boxes[(int)on.Rand(0f, 5.99f)] + ".fbx", new Vector3(x - (k < 11 ? 24f : 0f), 0f, z), Quaternion.identity);
                        if (box) box.transform.localPosition += Vector3.up * (2.6f * level);
                    }
                }
                foreach (float x in new[] { -200f, -232f, -264f, -296f, -328f }) on.Place(group, "Floodlight", new Vector3(x, 0f, 7.5f), Quaternion.Euler(0f, 180f, 0f), 1.7f);

                // the road in, with its middle line
                var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                void Strip(string name, Vector3 at, Vector3 size, Material material)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(group, false);
                    go.transform.localPosition = at;
                    go.transform.localScale = size;
                    go.AddComponent<MeshFilter>().sharedMesh = cube;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                const float From = -188f, To = -470f;
                Strip("Works road", new Vector3((From + To) * 0.5f, -0.12f, 0f), new Vector3(From - To, 0.1f, 10f), Load<Material>(PortArt + "Asphalt.mat"));
                var white = Load<Material>(PortArt + "Paint_White.mat");
                for (float x = From - 3f; x > To; x -= 9f) Strip("Dash", new Vector3(x, -0.115f, 0f), new Vector3(4f, 0.1f, 0.2f), white);

                // smoke off the chimneys: the tea valley's, grown
                var moving = on.Group("Moving smoke");
                FromParts("Tea", old =>
                {
                    var smoke = old.Find("Huts").Cast<Transform>().FirstOrDefault(t => t.name == "Chimney smoke");
                    if (!smoke) return;
                    foreach (var at in new[] { new Vector3(-270f, 58.5f, -92f), new Vector3(-256f, 58.5f, 84f) })
                    {
                        var copy = on.Copy(smoke, moving);
                        copy.localPosition = at;
                        var main = copy.GetComponent<ParticleSystem>().main;
                        main.startSizeMultiplier *= 5f;
                        main.startSpeedMultiplier *= 2.5f;
                        main.startLifetimeMultiplier *= 1.8f;
                    }
                });
            }

            static Bounds OldBounds(Transform t, Vector3 origin)
            {
                var all = t.GetComponentsInChildren<MeshRenderer>(true);
                var bounds = all[0].bounds;
                foreach (var part in all) bounds.Encapsulate(part.bounds);
                bounds.center -= origin;
                return bounds;
            }

            /// <summary>The old water with its foam and calm drawn for the new quay and coast; its buoys where there is still sea.</summary>
            Renderer[] Sea(Dresser on, Transform old, Transform into, HarbourQuay quay)
            {
                var group = on.Group("Sea", into);
                var sea = new List<Renderer>();
                foreach (Transform t in old)
                {
                    if (t.name == "Buoy")
                    {
                        if (quay.SeaDistance(Dresser.Flat(t.localPosition)) > 3f) on.Copy(t, group);
                        continue;
                    }
                    var copy = on.Copy(t, group);
                    sea.Add(copy.GetComponent<Renderer>());
                    if (t.name != "Sea") continue;
                    var filter = copy.GetComponent<MeshFilter>();
                    var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
                    mesh.name = "Sea";
                    var vertices = mesh.vertices;
                    var colours = mesh.colors;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        var p = new Vector2(vertices[i].x, vertices[i].z);
                        float land = Mathf.Min(quay.SeaDistance(p), (p - Lighthouse).magnitude - 9f);
                        // red: how near a wall; blue: how much it moves
                        float rim = Mathf.Clamp01(Mathf.Min(p.x + 340f, 360f - p.x, Mathf.Min(p.y + 280f, 300f - p.y)) / 40f);
                        colours[i] = new Color(Mathf.Clamp01(1f - land / 6f), 0f, rim * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(land / 14f)), 1f);
                    }
                    mesh.colors = colours;
                    AssetDatabase.AddObjectToAsset(mesh, PropsPath);
                    filter.sharedMesh = mesh;
                }
                return sea.ToArray();
            }

            static void Sound(Dresser on, Transform old, Transform into, Transform ship)
            {
                var sound = on.Copy(old, into);
                sound.GetComponent<PortAudio>().Configure(sound.Cast<Transform>().Where(t => t.name == "Surf").ToArray(),
                    into.GetComponentsInChildren<PortGulls>(true).Select(g => g.transform).ToArray(),
                    into.GetComponentsInChildren<PortSway>(true).Where(s => s.name == "Buoy").Select(s => s.transform).ToArray(), ship);
            }

            // ---- night

            static void Night(Dresser on, Renderer[] sea)
            {
                var group = on.Group("Moving night lights");
                var shine = From("M_Drift_Port_LampGlow", PortArt + "Lamp_Glow.mat", m =>
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(1f, 0.8f, 0.5f) * 2.5f);
                });
                // the floodlights see to their own lamps (TrackFloodlight)
                var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                var beam = on.Group("Lighthouse lamp", group);
                beam.localPosition = new Vector3(Lighthouse.x, 17.1f + Lift, Lighthouse.y);
                foreach (float x in new[] { 1.15f, -1.15f })
                {
                    var lens = new GameObject("Lens");
                    lens.transform.SetParent(beam, false);
                    lens.transform.localPosition = new Vector3(x, 0f, 0f);
                    lens.transform.localScale = new Vector3(0.12f, 1.2f, 1.2f);
                    lens.AddComponent<MeshFilter>().sharedMesh = cube;
                    lens.AddComponent<MeshRenderer>().sharedMaterial = shine;
                }
                Spot(beam, "Sweep", Vector3.zero, Quaternion.LookRotation(Vector3.right), 160f, 9f, 900f, new Color(1f, 0.95f, 0.8f));

                var go = on.generator.gameObject;
                var day = go.GetComponent<DriftAtmosphere>();
                var night = go.AddComponent<DriftAtmosphere>();
                NightAir(night);
                night.enabled = false;
                var change = go.AddComponent<HarbourNight>();
                change.Set(day, night, new[] { group.gameObject }, beam, sea);
                group.gameObject.SetActive(false);
            }

            static void Spot(Transform parent, string name, Vector3 at, Quaternion facing, float range, float angle, float intensity, Color colour)
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.transform.SetParent(parent, false);
                light.transform.SetLocalPositionAndRotation(at, facing);
                light.type = LightType.Spot;
                light.range = range;
                light.spotAngle = angle;
                light.innerSpotAngle = angle * 0.55f;
                light.intensity = intensity;
                light.color = colour;
                light.shadows = LightShadows.None;
            }
        }
    }
}
