using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.TrackGen.Game.EditorTools
{
    public static partial class DriftTracks
    {
        /// <summary>
        /// Rize Çay Vadisi: the tea pass's corners and climb through terraced gardens on a misty morning. Its houses, barns,
        /// cable line and sheds are the old map's own, each on a yard cut into the new hills.
        /// </summary>
        sealed class Rize : Map
        {
            const string PassPath = MapsFolder + DriftCourses.PassScene + ".unity";
            const string PassRoot = "Drift Tea";
            const string BiomePath = "Assets/_Game/TrackGen/Biomes/Biome_Rize.asset";
            const string MeadowPath = "Assets/_Game/TrackGen/Biomes/Biome_Meadow.asset";
            const string Vegetation = "Assets/_Game/Art/Drift/TeaGenerated/Vegetation/";

            public override string Key => "Rize";
            public override string Title => "Rize Çay Vadisi";
            public override DriftCourse Course => DriftCourses.Rize;
            public override string Land => "Grass";

            public override void Configure(TrackDefinition d)
            {
                d.biome = Biome();
                // a mountain road: less room beside it than the desert's
                d.bands.pavedApron = 1.2f;
                d.bands.runoffMin = 2.6f;
                d.bands.runoffMax = 3.6f;
                d.barriers.concreteAroundStart = 40f;
                d.barriers.apexTyres = 10f;
                d.trackside.startGrandstandLength = 34f;
                d.terrain = new TrackTerrainSettings
                {
                    margin = 235f, resolution = HeightmapResolution._1025, platform = 3f, blend = 46f, maxSlope = 0.7f, seed = 53, amplitude = 27f,
                    scale = 250f, octaves = 3, persistence = 0.4f, heightOffset = 13f, erosion = 0f, rockSlope = 44f, dirtAroundBarrier = 1.4f,
                    bridgeAbove = 6f,
                };
            }

            static TrackBiome Biome()
            {
                var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(BiomePath);
                if (!biome)
                {
                    AssetDatabase.CopyAsset(MeadowPath, BiomePath);
                    biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(BiomePath);
                }
                // the Black Sea trees are modelled at their real size; they stand in groves, the tea fills what is between
                ScatterRule Tree(string name, float low, float high, float spacing, float density, float patch, float scale = 150f) => new()
                {
                    name = name, prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Vegetation + name + ".prefab"), scale = new Vector2(low, high),
                    spacing = spacing, density = density, minBeyondBarrier = 8f, maxSlope = 48f, maxRock = 1f, patchiness = patch, patchScale = scale,
                };
                biome.scatter = new List<ScatterRule>
                {
                    Tree("KitChestnut", 0.8f, 1.15f, 16f, 0.25f, 0.55f),
                    Tree("KitSpruceTall", 0.8f, 1.2f, 7f, 0.85f, 0.64f),
                    Tree("KitAlderA", 0.8f, 1.15f, 9f, 0.4f, 0.65f, 110f),
                    Tree("KitSpruceMid", 0.8f, 1.2f, 5.5f, 0.8f, 0.64f),
                    Tree("KitAlderB", 0.8f, 1.15f, 8f, 0.4f, 0.65f, 110f),
                    Tree("KitSpruceYoung", 0.7f, 1.2f, 4.5f, 0.5f, 0.63f),
                    Tree("KitHazel", 0.7f, 1.2f, 6f, 0.3f, 0.64f, 110f),
                };
                foreach (var rule in biome.scatter)
                    if (!rule.prefab) Debug.LogError($"[DriftTracks] no {Vegetation}{rule.name}.prefab.");
                biome.grassHealthy = new Color(0.42f, 0.62f, 0.26f);
                biome.grassDry = new Color(0.6f, 0.68f, 0.34f);
                biome.grassDensity = 3;
                EditorUtility.SetDirty(biome);
                return biome;
            }

            public override void Components(GameObject generator)
            {
                var tea = generator.AddComponent<TeaTerraces>();
                tea.Row = AssetDatabase.LoadAssetAtPath<GameObject>(Vegetation + "TeaRow.prefab");
                if (!tea.Row) Debug.LogError("[DriftTracks] no TeaRow prefab.");
            }

            public override void Air(DriftAtmosphere air)
            {
                // the sun breaking through a misty morning: soft light, hills fading into each other
                air.Configure(new Vector3(27f, -52f, 0f), new Color(1f, 0.94f, 0.8f), 1.25f,
                    new Color(0.76f, 0.83f, 0.82f), 0.0021f, new Color(0.62f, 0.76f, 0.84f), new Color(0.66f, 0.77f, 0.84f),
                    new Color(0.74f, 0.8f, 0.72f), new Color(0.32f, 0.42f, 0.28f), 1f);
                air.ClearToSky().Within(900f);
            }

            public override void Look(TrackGenerator generator)
            {
                generator.SetBandMaterial(BandType.Asphalt, From("M_Drift_Rize_Asphalt", RaceMaterials + "M_Race_Alpine_Asphalt.mat", m =>
                {
                    Set(m, "_Color", "36393F");
                    Set(m, "_ColorAged", "4E5154");
                    m.SetFloat("_Aged", 0.35f);
                    m.SetFloat("_Rubber", 0.7f);
                    m.SetFloat("_Cracks", 0.15f);
                    m.SetFloat("_Patches", 0.2f);
                    m.SetFloat("_Dust", 0.12f);
                    m.SetFloat("_Smoothness", 0.3f);
                }));
                generator.SetBandMaterial(BandType.EdgeLine, From("M_Drift_Rize_EdgeLine", RaceMaterials + "M_Race_Alpine_EdgeLine.mat", m => m.SetFloat("_Chips", 0.12f)));
                generator.SetBandMaterial(BandType.Runoff, From("M_Drift_Rize_Runoff", RaceMaterials + "M_Race_Alpine_Runoff.mat", m =>
                {
                    Set(m, "_PaintColor", "A9AEA6");
                    m.SetFloat("_Chips", 0.05f);
                }));
                generator.SetBandMaterial(BandType.Kerb, From("M_Drift_Rize_Kerb", RaceMaterials + "M_Race_Alpine_Kerb.mat", m =>
                {
                    m.SetFloat("_Wear", 0.2f);
                    m.SetFloat("_Dirt", 0.2f);
                }));
                var land = From("M_Drift_Rize_Land", RaceMaterials + "M_Race_Meadow_Terrain.mat", m =>
                {
                    Set(m, "_GrassLush", "6BA63C");
                    Set(m, "_GrassDry", "A3B65A");
                    Set(m, "_GrassDark", "4A8530");
                    m.SetFloat("_DryAmount", 0.3f);
                    Set(m, "_FlowerColor", "F3E9C8");
                    m.SetFloat("_Flowers", 0.12f);
                    Set(m, "_DirtColor", "6E5138");
                    // the terraces' stone faces
                    Set(m, "_RockColor", "8C9080");
                    Set(m, "_RockDark", "4C5446");
                    m.SetFloat("_Strata", 0.35f);
                    m.SetFloat("_Lichen", 0.7f);
                    m.SetFloat("_SlopeRock", 0.35f);
                });
                generator.SetBandMaterial(BandType.Grass, land);
                generator.SetBandMaterial(BandType.Gravel, generator.GetBandMaterial(BandType.Runoff));
                generator.TerrainMaterial = land;
                generator.SetBarrierMaterial(BarrierType.Armco, AssetDatabase.LoadAssetAtPath<Material>(RaceMaterials + "M_Race_ArmcoSteel.mat"));
                generator.SetBarrierMaterial(BarrierType.Concrete, AssetDatabase.LoadAssetAtPath<Material>(RaceMaterials + "M_Race_Concrete.mat"));
                generator.SetBarrierMaterial(BarrierType.TyreWall, Tyres());
            }

            // ---- yards

            sealed class Yard
            {
                public string group, name;
                public Vector3 old;       // where it stood in the old map, with its height there
                public Vector2 size;
                public float radius, level;
                public bool keepsHeight;  // strung together with others (the cable line)
            }

            readonly List<Yard> yards = new();

            /// <summary>Everything of the old map that needs level ground, where it still fits beside the new road.</summary>
            public override bool Yards(Dresser on)
            {
                yards.Clear();
                // the pits lie against a hill: let it down to them gently
                var pits = on.generator.Definition.terrain.flatZones[0];
                pits.blend = 34f;
                on.generator.Definition.terrain.flatZones[0] = pits;
                var wanted = new List<Yard>();
                FromScene(PassPath, PassRoot, old =>
                {
                    foreach (var (group, name, margin, keeps) in new[]
                             {
                                 ("Infield cable line", "Station", 0.5f, true), ("Infield cable line", "Pylon", 1f, true),
                                 ("Homesteads", "Homestead", 0.5f, false), ("Tea works", "Weigh shed", 1.5f, false), ("Wilds", "Serender", 1.5f, false),
                                 ("Huts", "Hut", 1.2f, false),
                             })
                    {
                        var parent = old.Find(group);
                        if (!parent) continue;
                        foreach (Transform t in parent)
                        {
                            if (t.name != name) continue;
                            var bounds = Bounds(t);
                            var size = new Vector2(bounds.size.x, bounds.size.z) + Vector2.one * (2f * margin);
                            wanted.Add(new Yard
                            {
                                group = group, name = name, old = t.localPosition, size = size, radius = size.magnitude * 0.36f, keepsHeight = keeps,
                            });
                        }
                    }
                });
                var zones = on.generator.Definition.terrain.flatZones;
                foreach (var yard in wanted)
                {
                    if (!on.ClearOfRoad(yard.old, yard.radius) || !on.Free(yard.old, yard.radius)) continue;
                    if (zones.Any(z => z.DistanceTo(Dresser.Flat(yard.old)) < yard.radius + 1f)) continue;
                    // the middle of the ground it takes, so a yard is cut as deep as it is filled
                    float level = 0f;
                    for (int k = 0; k < 9; k++)
                        level += on.Ground(yard.old + new Vector3((k % 3 - 1) * yard.size.x * 0.4f, 0f, (k / 3 - 1) * yard.size.y * 0.4f)).y / 9f;
                    yard.level = yard.keepsHeight ? yard.old.y : level;
                    on.taken.Add((Dresser.Flat(yard.old), yard.radius));
                    yards.Add(yard);
                    zones.Add(new TerrainFlatZone
                    {
                        center = Dresser.Flat(yard.old), size = yard.size, height = yard.level, blend = yard.size.x > 14f ? 7f : 4.5f, sink = 0.03f,
                    });
                }
                // no rows where people stand outside the bends
                var tea = on.generator.GetComponent<TeaTerraces>();
                tea.KeepClear.Clear();
                foreach (var corner in on.result.analysis.corners)
                    if (corner.turnDegrees >= 40f)
                        for (int k = -2; k <= 2; k++)
                        {
                            var p = on.Beside(DebrisPlanner.Advance(on.line, corner.apex, k * 5f), -corner.direction, 6f);
                            tea.KeepClear.Add(new Vector3(p.x, p.z, 5.5f));
                        }
                EditorUtility.SetDirty(tea);
                return true;
            }

            static Bounds Bounds(Transform t)
            {
                var all = t.GetComponentsInChildren<MeshRenderer>();
                var bounds = all[0].bounds;
                foreach (var part in all) bounds.Encapsulate(part.bounds);
                return bounds;
            }

            // ---- dressing

            public override void Paddock(Dresser on, Transform group, Func<float, float, Vector3> at, Vector3 toRoad)
            {
                FromScene(PassPath, PassRoot, old =>
                {
                    var paddock = old.Find("Paddock");
                    var works = old.Find("Tea works");
                    if (!paddock || !works) return;
                    void Put(Transform from, string name, float along, float behind, float turn)
                    {
                        var t = from.Cast<Transform>().FirstOrDefault(c => c.name == name);
                        if (!t) return;
                        var copy = on.Copy(t, group);
                        copy.localPosition = on.Ground(at(along, behind));
                        copy.localRotation = Dresser.Facing(toRoad) * Quaternion.Euler(0f, turn, 0f);
                    }
                    // a tea garden behind the pits
                    foreach (float a in new[] { -30f, -6f })
                    {
                        Put(paddock, "Tea stall", a, 25f, 0f);
                        Put(paddock, "Table", a + 6f, 23f, 0f);
                        Put(paddock, "Bench", a + 6f, 25f, 0f);
                        Put(paddock, "Table", a + 10f, 24f, 20f);
                        Put(paddock, "Bench", a + 10f, 26f, 20f);
                        Put(works, "SackPile", a - 5f, 25f, 90f);
                        Put(works, "BasketFull", a - 5f, 23f, 30f);
                    }
                    Put(paddock, "Fountain", 14f, 27f, 0f);
                    Put(works, "CrateStack", 20f, 25f, 10f);
                });
            }

            public override void WallEnd(Dresser on, Transform group, int sample, float outside)
            {
                for (int k = 0; k < 3; k++)
                    on.Place(group, "SpareWheel", on.Beside(DebrisPlanner.Advance(on.line, sample, -k * 1.1f), outside, 2f), Dresser.Facing(on.result.samples[sample].right),
                        1.15f, 0.4f);
            }

            public override void Life(Dresser on)
            {
                FromScene(PassPath, PassRoot, old =>
                {
                    var village = on.Group("Village");
                    var moving = on.Group("Moving life");
                    var moved = new List<(Vector3 from, float radius, float lift)>();
                    foreach (var yard in yards)
                    {
                        var source = old.Find(yard.group).Cast<Transform>().First(t => t.name == yard.name && (t.localPosition - yard.old).sqrMagnitude < 0.01f);
                        var copy = on.Copy(source, village);
                        copy.localPosition = new Vector3(yard.old.x, yard.level, yard.old.z);
                        on.taken.Add((Dresser.Flat(yard.old), yard.radius));
                        moved.Add((yard.old, yard.size.magnitude * 0.5f + 1f, yard.level - yard.old.y));
                    }
                    // what stood round a building stays round it, at its new height
                    void With(string group, Transform into, params string[] not)
                    {
                        var parent = old.Find(group);
                        if (!parent) return;
                        foreach (Transform t in parent)
                        {
                            if (not.Contains(t.name)) continue;
                            foreach (var (from, radius, lift) in moved)
                                if ((Dresser.Flat(t.localPosition) - Dresser.Flat(from)).magnitude < radius)
                                {
                                    on.Copy(t, into).localPosition = t.localPosition + Vector3.up * lift;
                                    break;
                                }
                        }
                    }
                    With("Tea works", village, "Weigh shed", "Monorail", "RailEnd", "Cart");
                    With("Huts", moving, "Hut");

                    // the line only runs when all of it found its place
                    if (yards.Count(y => y.group == "Infield cable line") == 4)
                    {
                        var cable = old.Find("Infield cable line");
                        on.Copy(cable.Find("Wires"), village);
                        on.Copy(cable.Find("Sacks"), moving);
                    }
                    else Debug.LogWarning("[DriftTracks] the cable line does not fit beside the new road.");

                    var wilds = on.Group("Wilds");
                    foreach (Transform t in old.Find("Wilds"))
                    {
                        float radius = t.name switch { "BoulderL" => 2f, "BoulderS" => 1.1f, "Fern" => 0.7f, "Rhododendron" => 1.3f, "Hay" => 1.2f, _ => 0f };
                        if (radius <= 0f || !on.Free(t.localPosition, radius)) continue;
                        on.taken.Add((Dresser.Flat(t.localPosition), radius));
                        on.Copy(t, wilds).localPosition = on.Ground(t.localPosition) + Vector3.down * (t.name.StartsWith("Boulder") ? 0.25f : 0.05f);
                    }
                    var banks = old.Find("Fog banks");
                    if (banks)
                        foreach (Transform t in banks)
                            on.Copy(t, moving).localPosition = on.Ground(t.localPosition) + Vector3.up * 18f;
                });
            }
        }
    }
}
