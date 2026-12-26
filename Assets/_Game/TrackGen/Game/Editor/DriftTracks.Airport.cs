using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;

namespace CarParty.TrackGen.Game.EditorTools
{
    public static partial class DriftTracks
    {
        /// <summary>
        /// Uluslararası Havalimanı: the old airfield's corners on a working airport at nightfall. The start straight is the
        /// runway closed for the event, before the terminal; the course climbs over itself on a bridge and turns round inside
        /// a hangar; aircraft land and take off on the runway to the south.
        /// </summary>
        sealed class Airport : Map
        {
            const string BiomePath = "Assets/_Game/TrackGen/Biomes/Biome_Airport.asset";
            const string GulfPath = "Assets/_Game/TrackGen/Biomes/Biome_GulfNight.asset";
            const string MeadowPath = "Assets/_Game/TrackGen/Biomes/Biome_Meadow.asset";
            const string KitModels = "Assets/_Game/TrackGen/Biomes/GulfNight/Models/", KitMaterials = "Assets/_Game/TrackGen/Biomes/GulfNight/Materials/";
            const string PortArt = "Assets/_Game/Art/Drift/PortGenerated/", Arenas = "Assets/_Game/Art/Arenas/";

            // the closed runway the start straight runs on, the one in use and its taxiway
            const float ClosedZ = 170f, OpenZ = -232f, OpenY = 1f, Taxi = 47f, OpenHalf = 455f;
            // the terminal's wall (wings; the hall stands 16 m out), aircraft's middles before it
            const float WallZ = 280f, StandZ = WallZ - 40f;
            static readonly Vector2 HangarAt = new(166f, -113f);
            const float HangarScale = 1.17f, HangarY = 3.5f;
            static readonly (float x, string plane)[] StandsAt =
            {
                (-190f, "GV_AirlinerC"), (-145f, "GV_AirlinerA"), (-100f, null), (-62f, "GV_AirlinerB"), (64f, "GV_AirlinerA"), (104f, "GV_AirlinerC"), (148f, "GV_AirlinerB"), (192f, null),
            };

            static readonly Color White = new(0.92f, 0.92f, 0.9f), Yellow = new(0.98f, 0.74f, 0.1f), Red = new(0.85f, 0.16f, 0.12f);

            public override string Key => "Airport";
            public override string Title => "Uluslararası Havalimanı";
            public override DriftCourse Course => DriftCourses.Airport;
            public override string Land => "Grass";

            public override void Configure(TrackDefinition d)
            {
                d.biome = Biome();
                d.circuit = null; // the biome has a venue of its own: town, masts, stands
                d.trackside.startGrandstandLength = 0f; // the terminal is the view there
                d.trackside.marshalSpacing = 600f;
                d.terrain = new TrackTerrainSettings
                {
                    margin = 380f, resolution = HeightmapResolution._1025, platform = 5f, blend = 48f, maxSlope = 0.45f, seed = 12, amplitude = 9f,
                    scale = 330f, octaves = 3, heightOffset = 0.5f, erosion = 0f, rockSlope = 50f, dirtAroundBarrier = 0.8f,
                };
            }

            static T Load<T>(string path) where T : Object
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(path);
                if (!asset) Debug.LogError($"[DriftTracks] no {path}.");
                return asset;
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
                // mown grass; no tree near what flies or drives
                biome.scatter = meadow.scatter.Where(rule => rule.maxRock < 0.9f).Select(rule =>
                {
                    var copy = JsonUtility.FromJson<ScatterRule>(JsonUtility.ToJson(rule));
                    copy.prefab = rule.prefab;
                    copy.minBeyondBarrier = 100f;
                    copy.patchiness = 0.6f;
                    return copy;
                }).ToList();
                biome.terrainLayers = meadow.terrainLayers;
                biome.grassTexture = meadow.grassTexture;
                biome.grassHealthy = new Color(0.4f, 0.58f, 0.26f);
                biome.grassDry = new Color(0.58f, 0.62f, 0.34f);
                biome.grassDensity = 2;
                var venue = biome.venue;
                venue.enabled = true;
                venue.bands = new VenueBandLook();
                venue.stands = JsonUtility.FromJson<VenueStands>(JsonUtility.ToJson(Stands().venue.stands));
                TrackKitBuilder.DressVenue(venue, StandStyle.Scaffold);
                venue.fences.enabled = false;
                venue.atmosphere.enabled = false;
                venue.floodlights.spacing = 80f;
                venue.floodlights.bothSides = false;
                venue.floodlights.realLights = 20;
                venue.floodlights.intensity = 3000f;
                venue.floodlights.range = 80f;
                venue.floodlights.spotAngle = 82f;
                venue.floodlights.colour = new Color(1f, 0.9f, 0.74f);
                venue.floodlights.gap = 4f;
                // the city beyond the fence
                GameObject Building(string name) => Load<GameObject>(KitModels + name + ".fbx");
                venue.city.low = new[] { Building("GV_Block0"), Building("GV_Shops"), Building("GV_Factory") };
                venue.city.mid = new[] { Building("GV_Block0"), Building("GV_Block1"), Building("GV_Hotel") };
                venue.city.high = new[] { Building("GV_Tower0"), Building("GV_Tower1"), Building("GV_Tower2"), Building("GV_Block1") };
                venue.city.clearance = 235f;
                venue.city.lot = 46f;
                venue.city.density = 0.6f;
                // in a few districts, the sky open between them
                venue.city.patchiness = 0.56f;
                venue.city.patchScale = 260f;
                venue.city.midFrom = 285f;
                venue.city.highFrom = 365f;
                venue.surroundings.skylineCount = 0;
                venue.surroundings.water = false;
                venue.surroundings.yachtCount = 0;
                EditorUtility.SetDirty(biome);
                return biome;
            }

            public override void Air(DriftAtmosphere air)
            {
                // the sun just down behind the terminal's far end: rose low in the sky, blue above, every lamp on
                air.Configure(new Vector3(11f, 58f, 0f), new Color(1f, 0.62f, 0.46f), 0.72f,
                    new Color(0.6f, 0.47f, 0.5f), 0.0009f, new Color(0.28f, 0.36f, 0.56f), new Color(0.36f, 0.44f, 0.62f),
                    new Color(0.56f, 0.5f, 0.52f), new Color(0.25f, 0.26f, 0.32f), 1f);
                air.ClearToSky().Sky(SkyStyle.Dusk).Within(1000f).Glow(0.6f);
            }

            public override void Look(TrackGenerator generator)
            {
                generator.SetBandMaterial(BandType.Asphalt, From("M_Drift_Airport_Asphalt", RaceMaterials + "M_Race_Meadow_Asphalt.mat", m =>
                {
                    Set(m, "_Color", "3C404A");
                    Set(m, "_ColorAged", "50545E");
                    m.SetFloat("_Aged", 0.3f);
                    m.SetFloat("_Rubber", 0.8f);
                    m.SetFloat("_Cracks", 0.05f);
                    m.SetFloat("_Patches", 0.15f);
                    m.SetFloat("_Dust", 0.05f);
                }));
                generator.SetBandMaterial(BandType.EdgeLine, From("M_Drift_Airport_EdgeLine", RaceMaterials + "M_Race_Meadow_EdgeLine.mat", m => m.SetFloat("_Chips", 0.06f)));
                generator.SetBandMaterial(BandType.Runoff, From("M_Drift_Airport_Runoff", RaceMaterials + "M_Race_Meadow_Runoff.mat", m =>
                {
                    Set(m, "_PaintColor", "A6A9AC");
                    m.SetFloat("_Chips", 0.04f);
                }));
                generator.SetBandMaterial(BandType.Kerb, From("M_Drift_Airport_Kerb", RaceMaterials + "M_Race_Meadow_Kerb.mat", m =>
                {
                    m.SetFloat("_Wear", 0.12f);
                    m.SetFloat("_Dirt", 0.08f);
                }));
                var land = From("M_Drift_Airport_Land", RaceMaterials + "M_Race_Meadow_Terrain.mat", m => m.SetFloat("_Flowers", 0f));
                generator.SetBandMaterial(BandType.Grass, land);
                generator.SetBandMaterial(BandType.Gravel, generator.GetBandMaterial(BandType.Runoff));
                generator.TerrainMaterial = land;
                generator.SetBarrierMaterial(BarrierType.Armco, Load<Material>(RaceMaterials + "M_Race_ArmcoSteel.mat"));
                generator.SetBarrierMaterial(BarrierType.Concrete, Load<Material>(RaceMaterials + "M_Race_Concrete.mat"));
                generator.SetBarrierMaterial(BarrierType.TyreWall, Tyres());
            }

            // ---- ground

            static List<AirfieldGround.Slab> Ground()
            {
                AirfieldGround.Slab S(float x0, float x1, float z0, float z1, float y, bool asphalt = false) => new()
                {
                    centre = new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f), size = new Vector2(x1 - x0, z1 - z0), height = y, asphalt = asphalt,
                };
                return new List<AirfieldGround.Slab>
                {
                    S(-372f, 372f, ClosedZ - 32f, ClosedZ + 32f, -0.01f, true),
                    S(-236f, 236f, ClosedZ + 32f, WallZ + 1f, -0.01f),                              // terminal apron
                    S(-108f, 222f, 64f, ClosedZ - 32f, -0.01f),                                     // maintenance apron
                    S(-OpenHalf - 25f, OpenHalf + 25f, OpenZ - 24f, OpenZ + 24f, OpenY, true),
                    S(-OpenHalf - 25f, OpenHalf + 25f, OpenZ + Taxi - 10f, OpenZ + Taxi + 10f, OpenY, true),
                    S(-OpenHalf - 25f, -OpenHalf + 25f, OpenZ + 24f, OpenZ + Taxi - 10f, OpenY, true),
                    S(OpenHalf - 25f, OpenHalf + 25f, OpenZ + 24f, OpenZ + Taxi - 10f, OpenY, true),
                    S(150f, 262f, -74f, -6f, HangarY),                                              // cargo apron
                    S(HangarAt.x - 36f, HangarAt.x + 42f, HangarAt.y - 42f, -74f, HangarY),         // the hangar's floor and forecourt
                    S(-142f, -62f, -50f, 8f, 0f),                                                   // tower, fire station, fuel
                };
            }

            static void Strokes(List<AirfieldGround.Stroke> into)
            {
                void Line(float x0, float z0, float x1, float z1, float width, float y, Color colour) => into.Add(new AirfieldGround.Stroke
                {
                    from = new Vector2(x0, z0), to = new Vector2(x1, z1), width = width, height = y, colour = colour,
                });
                void Runway(float z, float y, float half, float wide, string west, string east)
                {
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Line(-half, z + s * wide, half, z + s * wide, 0.9f, y, White);
                        float end = s * half;
                        // piano keys, the number, the aiming blocks
                        for (float o = 2.2f; o < wide - 1.5f; o += 3.6f)
                            foreach (float t in new[] { -1f, 1f }) Line(end - s * 6f, z + t * o, end - s * 34f, z + t * o, 1.8f, y, White);
                        foreach (float t in new[] { -1f, 1f })
                            foreach (float at in new[] { 110f, 170f, 230f })
                                Line(end - s * at, z + t * (at < 120f ? 8f : 9f), end - s * (at + (at < 120f ? 40f : 22f)), z + t * (at < 120f ? 8f : 9f), at < 120f ? 6f : 2.4f, y, White);
                        Digits(s < 0f ? west : east, new Vector2(end - s * 48f, z), new Vector2(-s, 0f), y);
                    }
                    for (float x = -half + 80f; x < half - 80f; x += 50f) Line(x, z, x + 30f, z, 0.9f, y, White);
                }
                // seven-bar figures read along `up`, 9 m tall
                void Digits(string number, Vector2 foot, Vector2 up, float y)
                {
                    var right = new Vector2(up.y, -up.x);
                    var bars = new Dictionary<char, string> { ['0'] = "abcdef", ['9'] = "abcdfg", ['2'] = "abdeg", ['7'] = "abc" };
                    for (int i = 0; i < number.Length; i++)
                    {
                        Vector2 o = foot + right * ((i - 0.5f) * 5.4f - 1.6f);
                        foreach (char bar in bars[number[i]])
                        {
                            var (x0, y0, x1, y1) = bar switch
                            {
                                'a' => (-0.5f, 9f, 3.7f, 9f), 'g' => (-0.5f, 4.5f, 3.7f, 4.5f), 'd' => (-0.5f, 0f, 3.7f, 0f), 'b' => (3.2f, 4.5f, 3.2f, 9f),
                                'c' => (3.2f, 0f, 3.2f, 4.5f), 'e' => (0f, 0f, 0f, 4.5f), _ => (0f, 4.5f, 0f, 9f),
                            };
                            Vector2 a = o + right * x0 + up * y0, b = o + right * x1 + up * y1;
                            Line(a.x, a.y, b.x, b.y, 1f, y, White);
                        }
                    }
                }
                Runway(ClosedZ, 0f, 366f, 29f, "09", "27");
                Runway(OpenZ, OpenY, OpenHalf + 18f, 21f, "09", "27");
                // taxi lines: along the terminal apron, into each stand, the working taxiway and its turns
                Line(-232f, 212f, 232f, 212f, 0.4f, 0f, Yellow);
                foreach (var (x, _) in StandsAt)
                {
                    Line(x, 212f, x, StandZ + 14f, 0.4f, 0f, Yellow);
                    Line(x - 2.5f, StandZ + 13.2f, x + 2.5f, StandZ + 13.2f, 0.5f, 0f, White);
                    foreach (float s in new[] { -1f, 1f }) Line(x + s * 20f, 218f, x + s * 20f, WallZ - 8f, 0.25f, 0f, Red);
                }
                Line(-232f, 217f, 232f, 217f, 0.25f, 0f, White);
                Line(-OpenHalf, OpenZ + Taxi, OpenHalf, OpenZ + Taxi, 0.4f, OpenY, Yellow);
                foreach (float s in new[] { -1f, 1f })
                {
                    foreach (float t in new[] { -1f, 1f }) Line(-OpenHalf + 25f, OpenZ + Taxi + t * 9.2f, OpenHalf - 25f, OpenZ + Taxi + t * 9.2f, 0.25f, OpenY, Yellow);
                    for (int k = 0; k < 12; k++)
                    {
                        float a = k * Mathf.PI / 12f, b = (k + 1) * Mathf.PI / 12f, r = Taxi * 0.5f;
                        Line(s * 430f + s * Mathf.Sin(a) * r, OpenZ + r - Mathf.Cos(a) * r, s * 430f + s * Mathf.Sin(b) * r, OpenZ + r - Mathf.Cos(b) * r, 0.4f, OpenY, Yellow);
                    }
                }
                // maintenance and cargo aprons
                Line(-100f, 126f, 214f, 126f, 0.4f, 0f, Yellow);
                foreach (float x in new[] { -62f, 4f, 66f, 122f, 180f }) Line(x, 126f, x, 92f, 0.4f, 0f, Yellow);
                Line(156f, -68f, 156f, -12f, 0.4f, HangarY, Yellow);
                Line(156f, -40f, 236f, -40f, 0.4f, HangarY, Yellow);
            }

            static List<AirfieldGround.Lamp> Lamps()
            {
                var lamps = new List<AirfieldGround.Lamp>();
                void Put(float x, float y, float z, AirfieldGround.LampKind kind) => lamps.Add(new AirfieldGround.Lamp { at = new Vector3(x, y, z), kind = kind });
                foreach (var (z, y, half, wide) in new[] { (ClosedZ, -0.01f, 366f, 31f), (OpenZ, OpenY, OpenHalf + 20f, 23.2f) })
                {
                    for (float x = -half; x <= half; x += 30.5f)
                        foreach (float s in new[] { -1f, 1f }) Put(x, y, z + s * wide, AirfieldGround.LampKind.White);
                    for (float o = -wide; o <= wide; o += 3.1f)
                    {
                        Put(-half, y, z + o, AirfieldGround.LampKind.Green);
                        Put(half, y, z + o, AirfieldGround.LampKind.Amber);
                    }
                }
                for (float x = -OpenHalf + 30f; x <= OpenHalf - 30f; x += 20f)
                    foreach (float s in new[] { -1f, 1f }) Put(x, OpenY, OpenZ + Taxi + s * 9.8f, AirfieldGround.LampKind.Blue);
                for (float x = -230f; x <= 230f; x += 20f) Put(x, -0.01f, 204f, AirfieldGround.LampKind.Blue);
                return lamps;
            }

            public override void Components(GameObject generator)
            {
                var ground = generator.AddComponent<AirfieldGround>();
                var strokes = new List<AirfieldGround.Stroke>();
                Strokes(strokes);
                Material Kit(string name) => Load<Material>(KitMaterials + name + ".mat");
                Material Lamp(string name, Color colour) => From("M_Drift_Airport_Lamp" + name, KitMaterials + "GV_Lamp.mat", m =>
                {
                    m.SetColor("_BaseColor", colour);
                    m.SetColor("_EmissionColor", colour * 1.7f);
                });
                ground.Set(Ground(), strokes, Lamps(),
                    From("M_Drift_Airport_Apron", PortArt + "Concrete_Yard.mat", m => Set(m, "_BaseColor", "979C9F")),
                    From("M_Drift_Airport_Runway", PortArt + "Asphalt.mat", m => Set(m, "_BaseColor", "585D66")),
                    new[] { Lamp("White", new Color(1f, 0.95f, 0.82f)), Lamp("Green", new Color(0.2f, 1f, 0.45f)), Lamp("Blue", new Color(0.2f, 0.45f, 1f)), Lamp("Amber", new Color(1f, 0.6f, 0.15f)) },
                    Kit("GV_Housing"));
            }

            public override bool Yards(Dresser on)
            {
                var zones = on.generator.Definition.terrain.flatZones;
                zones.Clear(); // the pits stand on the apron
                foreach (var slab in Ground()) zones.Add(AirfieldGround.Zone(slab, 16f));
                return true;
            }

            public override float? Floor(Dresser on, Vector3 at) => on.generator.GetComponent<AirfieldGround>().DeckAt(Dresser.Flat(at));

            // ---- what stands there

            public override void Paddock(Dresser on, Transform group, System.Func<float, float, Vector3> at, Vector3 toRoad)
            {
                for (int k = 0; k < 3; k++)
                {
                    on.Place(group, KitModels + "GV_BagTrain.fbx", at(-26f + k * 26f, 23f), Dresser.Facing(toRoad) * Quaternion.Euler(0f, 90f, 0f), 1f, 4f);
                    on.Place(group, "CargoCrate", at(-16f + k * 26f, 21f), Dresser.Facing(toRoad), 1.3f, 1f);
                }
            }

            public override void WallEnd(Dresser on, Transform group, int sample, float outside)
            {
                for (int k = 0; k < 3; k++)
                    on.Place(group, "TrafficCone", on.Beside(DebrisPlanner.Advance(on.line, sample, -k * 1.4f), outside, 1.8f), Quaternion.identity, 1.2f, 0.35f);
            }

            /// <summary>Concrete walls under the bridge, either side of the lower road, falling away with the banks beyond the deck.</summary>
            void Abutments(Dresser on)
            {
                var samples = on.result.samples;
                int lower = 0, upper = 0;
                float best = float.MaxValue;
                for (int i = 0; i < samples.Length; i++)
                    for (int j = i + 1; j < samples.Length; j++)
                    {
                        if (Mathf.Abs(samples[i].position.y - samples[j].position.y) < 5f) continue;
                        float d = (Dresser.Flat(samples[i].position) - Dresser.Flat(samples[j].position)).sqrMagnitude;
                        if (d < best) (best, lower, upper) = (d, samples[i].position.y < samples[j].position.y ? i : j, samples[i].position.y < samples[j].position.y ? j : i);
                    }
                if (best > 25f)
                {
                    Debug.LogError("[DriftTracks] the airport's course does not cross itself.");
                    return;
                }
                var low = samples[lower];
                float deck = samples[upper].position.y - 0.7f, foot = low.position.y - 1f;
                float half = Mathf.Max(TrackDistanceField.Outer(samples[upper], on.result.sections[upper], true), TrackDistanceField.Outer(samples[upper], on.result.sections[upper], false)) + 0.8f;
                Vector3 along = Vector3.ProjectOnPlane(low.tangent, Vector3.up).normalized;
                var concrete = Load<Material>(PortArt + "Concrete_QuayWall.mat");
                foreach (bool right in new[] { false, true })
                {
                    float near = TrackDistanceField.Outer(low, on.result.sections[lower], right) + 0.35f;
                    Vector3 side = Vector3.ProjectOnPlane(low.right, Vector3.up).normalized * (right ? 1f : -1f);
                    // seen from the lower road: along, up
                    var face = new[] { new Vector2(-half - 13f, foot), new Vector2(-half - 13f, low.position.y + 1.2f), new Vector2(-half, deck), new Vector2(half, deck), new Vector2(half + 13f, low.position.y + 1.2f), new Vector2(half + 13f, foot) };
                    var vertices = new List<Vector3>();
                    var uvs = new List<Vector2>();
                    var triangles = new List<int>();
                    Vector3 At(Vector2 p, float depth) => new Vector3(low.position.x, 0f, low.position.z) + along * p.x + side * (near + depth) + Vector3.up * p.y;
                    void Poly(Vector3 outward, Vector2 scale, params Vector3[] p)
                    {
                        int first = vertices.Count;
                        for (int i = 0; i < p.Length; i++)
                        {
                            vertices.Add(p[i]);
                            uvs.Add(new Vector2(Vector3.Dot(p[i] - low.position, scale.x > 0f ? along : side), scale.y > 0f ? p[i].y : Vector3.Dot(p[i] - low.position, side)) / 6f);
                        }
                        bool ok = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), outward) > 0f;
                        for (int i = 1; i < p.Length - 1; i++) triangles.AddRange(ok ? new[] { first, first + i, first + i + 1 } : new[] { first, first + i + 1, first + i });
                    }
                    const float Depth = 1.6f;
                    Poly(-side, Vector2.one, face.Select(p => At(p, 0f)).ToArray());
                    for (int i = 1; i < face.Length - 2; i++)
                        Poly(Vector3.up, new Vector2(1f, 0f), At(face[i], 0f), At(face[i + 1], 0f), At(face[i + 1], Depth), At(face[i], Depth));
                    Poly(-along, new Vector2(0f, 1f), At(face[0], 0f), At(face[1], 0f), At(face[1], Depth), At(face[0], Depth));
                    Poly(along, new Vector2(0f, 1f), At(face[4], 0f), At(face[5], 0f), At(face[5], Depth), At(face[4], Depth));
                    var mesh = new Mesh { name = "Abutment" };
                    mesh.SetVertices(vertices);
                    mesh.SetUVs(0, uvs);
                    mesh.SetTriangles(triangles, 0);
                    mesh.RecalculateNormals();
                    mesh.RecalculateTangents();
                    mesh.RecalculateBounds();
                    AssetDatabase.AddObjectToAsset(mesh, PropsPath);
                    var go = new GameObject("Abutment");
                    go.transform.SetParent(on.Group("Bridge walls"), false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = concrete;
                }
            }

            public override void Life(Dresser on)
            {
                var fixedThings = on.Group("Airport");
                var moving = on.Group("Moving life");
                GameObject Put(string name, float x, float z, float yaw, float scale = 1f, Transform into = null) =>
                    on.Place(into ? into : fixedThings, name.Contains("/") ? name : KitModels + name + ".fbx", new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f), scale);

                // the terminal looks south over the apron to the closed runway; models face +z as placed
                Put("GV_TerminalHall", 0f, WallZ - 16f + 17f, 180f);
                foreach (float s in new[] { -1f, 1f })
                    foreach (float x in new[] { 73f, 133f, 193f }) Put("GV_TerminalWing", s * x, WallZ + 9f, 180f);
                foreach (var (x, plane) in StandsAt)
                {
                    Put("GV_JetBridge", x + 6f, WallZ, 180f);
                    if (plane != null) Put(plane, x, StandZ, 0f);
                }
                foreach (var (name, x, z, yaw) in new[]
                         {
                             ("GV_FuelTruck", -176f, 232f, 10f), ("GV_BagTrain", -133f, 229f, 25f), ("GV_FuelTruck", 78f, 231f, -12f), ("GV_BagTrain", 51f, 229f, 200f), ("GV_PushTug", 148f, 264f, 180f),
                             ("GV_PushTug", -62f, 264f, 180f), ("GV_ApronBus", -30f, 244f, 90f), ("GV_ApronBus", -12f, 244f, 90f), ("GV_BagTrain", 18f, 246f, 80f), ("GV_AirStairs", 30f, 240f, 150f),
                             ("GV_AirStairs", 205f, 226f, 30f), ("GV_FuelTruck", 186f, 230f, 90f), ("GV_BagTrain", -108f, 232f, 100f),
                         }) Put(name, x, z, yaw);

                // maintenance apron inside the course: hangars look north, aircraft before them
                Put("GV_HangarShut", -62f, 84f, 0f);
                Put("GV_HangarShut", 4f, 84f, 0f);
                Put("GV_AirlinerB", 66f, 96f, 165f);
                Put("GV_AirlinerC", 118f, 96f, 190f);
                Put("GV_AirlinerA", 176f, 94f, 170f);
                foreach (var (name, x, z, yaw) in new[] { ("GV_AirStairs", 92f, 106f, 100f), ("GV_FuelTruck", 146f, 84f, 80f), ("GV_PushTug", 40f, 110f, 0f), ("GV_BagTrain", 205f, 108f, 60f), ("GV_FuelTruck", 34f, 76f, 0f) })
                    Put(name, x, z, yaw);

                // the hangar the course turns round in: doors to the west
                Put("GV_HangarOpen", HangarAt.x, HangarAt.y, 270f, HangarScale);
                Abutments(on);
                var lamps = on.Group("Hangar lights");
                foreach (float x in new[] { 146f, 182f })
                    foreach (float z in new[] { -94f, -132f })
                    {
                        var lamp = new GameObject("Lamp").AddComponent<Light>();
                        lamp.transform.SetParent(lamps, false);
                        lamp.transform.localPosition = new Vector3(x, HangarY + 13f, z);
                        lamp.type = LightType.Point;
                        lamp.color = new Color(1f, 0.93f, 0.82f);
                        lamp.range = 40f;
                        lamp.intensity = 260f;
                        lamp.shadows = LightShadows.None;
                    }
                // cargo apron north of it
                Put("GV_HangarShut", 240f, -40f, 270f);
                Put("GV_AirlinerC", 190f, -40f, 90f);
                var boxes = new[] { "BombContainerBlue", "BombContainerOrange", "BombContainerGreen", "BombContainerGrey" };
                for (int k = 0; k < 12; k++)
                    for (int level = 0; level <= k % 5 / 3; level++)
                    {
                        var box = Put("Assets/_Game/Art/Resources/Party/" + boxes[(k * 3 + level) % 4] + ".fbx", 158f + k % 6 * 3.2f, k < 6 ? -64f : -14f, 0f);
                        if (box) box.transform.localPosition += Vector3.up * (2.6f * level);
                    }
                Put("GV_FuelTruck", 168f, -24f, 60f);
                Put("GV_BagTrain", 172f, -56f, 100f);

                // the tower and the fuel farm on the island
                Put("GV_ControlTower", -116f, -20f, 100f);
                foreach (float z in new[] { -36f, -8f }) Put("GV_Tank", -80f, z, 90f);
                Put("GV_FuelTruck", -97f, -40f, 80f);
                var radar = on.Group("Radar", moving);
                radar.localPosition = new Vector3(-80f, 0f, 22f);
                var dish = Put(Arenas + "DriftAirRadar.fbx", -116f, -20f, 0f, 1f, moving);
                if (dish)
                {
                    dish.transform.localPosition = new Vector3(-116f, 42.7f, -20f);
                    dish.AddComponent<DriftSpin>().Configure(Vector3.up, 40f, 0f);
                }
                Object.DestroyImmediate(radar.gameObject);

                // along the closed runway: approach signs; the sock in the wind
                foreach (var (x, z, phase) in new[] { (-250f, 118f, 0f), (250f, -84f, 1.4f), (-200f, -165f, 0.6f) })
                {
                    Put(Arenas + "DriftAirSockPole.fbx", x, z, 0f, 1.2f);
                    var sock = on.Group("Windsock", moving);
                    sock.localPosition = on.Ground(new Vector3(x, 0f, z)) + Vector3.up * 9.3f;
                    var cloth = on.Place(sock, Arenas + "DriftAirSock.fbx", Vector3.zero, Quaternion.identity, 1.2f);
                    if (cloth) cloth.transform.localPosition = new Vector3(0f, -0.65f, 2.5f);
                    sock.localRotation = Quaternion.Euler(0f, 70f, 0f);
                    sock.gameObject.AddComponent<DriftWave>().Configure(Vector3.up, 15f, 3.4f, phase);
                }

                // aircraft on the runway in use, vehicles on their rounds
                var traffic = on.Group("Moving aircraft", moving);
                traffic.localPosition = new Vector3(0f, OpenY, OpenZ);
                var planes = new List<Transform>();
                foreach (string name in new[] { "GV_AirlinerB", "GV_AirlinerA" })
                {
                    // the model's nose is turned to the mover's forward
                    var mover = on.Group(name, traffic);
                    var body = on.Place(mover, KitModels + name + ".fbx", Vector3.zero, Quaternion.identity);
                    body.transform.localPosition = Vector3.zero;
                    planes.Add(mover);
                }
                var air = traffic.gameObject.AddComponent<AirTraffic>();
                air.Configure(planes.ToArray(), 430f, -320f, Taxi);
                for (int i = 0; i < planes.Count; i++) air.Show(planes[i], 6f + i * air.Round / 2f);

                void Round(string name, float speed, float offset, params Vector3[] points)
                {
                    var mover = on.Group("Moving " + name, moving);
                    var body = on.Place(mover, KitModels + name + ".fbx", Vector3.zero, Quaternion.identity);
                    body.transform.localPosition = Vector3.zero;
                    var round = mover.gameObject.AddComponent<DriveRound>();
                    round.Configure(points, speed, 9f, offset);
                    round.Show(0f);
                }
                Vector3 P(float x, float z) => new(x, 0f, z);
                var apron = new[] { P(-220f, 221f), P(220f, 221f), P(220f, 207.5f), P(-220f, 207.5f) };
                Round("GV_BagTrain", 5.5f, 0f, apron);
                Round("GV_ApronBus", 8f, 330f, apron);
                Round("GV_FuelTruck", 6.5f, 620f, apron);
                Round("GV_BagTrain", 5f, 80f, P(-96f, 118f), P(212f, 118f), P(212f, 130f), P(-96f, 130f));
            }
        }
    }
}
