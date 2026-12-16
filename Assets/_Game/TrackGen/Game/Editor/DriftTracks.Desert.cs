using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.TrackGen.Game.EditorTools
{
    public static partial class DriftTracks
    {
        /// <summary>Kızıl Çöl: the old canyon's corners in combat's desert, ringed by mesas.</summary>
        sealed class Desert : Map
        {
            const string BiomePath = "Assets/_Game/CombatGen/Themes/Military/Biome_Military.asset";
            const string LandPath = "Assets/_Game/CombatGen/Materials/Ground/M_Military_Land.mat";
            const string DesertKit = "Assets/_Game/CombatGen/Themes/Military/Kit/";
            const string CanyonPath = MapsFolder + DriftCourses.CanyonScene + ".unity";

            public override string Key => "Desert";
            public override string Title => "Kızıl Çöl";
            public override DriftCourse Course => DriftCourses.Desert;
            public override string Land => "Sand";

            public override void Configure(TrackDefinition d)
            {
                d.biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(BiomePath);
                d.terrain = new TrackTerrainSettings
                {
                    margin = 250f, resolution = HeightmapResolution._1025, platform = 5f, blend = 55f, maxSlope = 0.5f, seed = 20, amplitude = 9f,
                    scale = 260f, heightOffset = 1.5f, erosion = 0.3f, rockSlope = 33f, dirtAroundBarrier = 2.4f,
                };
            }

            public override void Components(GameObject generator) => generator.AddComponent<MesaShaper>();

            public override void Air(DriftAtmosphere air)
            {
                // late afternoon: long shadows off the mesas, warm sun, blue in the shade
                air.Configure(new Vector3(21f, 118f, 0f), new Color(1f, 0.8f, 0.58f), 1.65f,
                    new Color(0.93f, 0.74f, 0.57f), 0.0012f, new Color(0.45f, 0.62f, 0.88f), new Color(0.52f, 0.62f, 0.86f),
                    new Color(0.95f, 0.74f, 0.58f), new Color(0.5f, 0.34f, 0.26f), 1f);
                air.ClearToSky().Sky(SkyStyle.GoldenHour).Within(900f);
            }

            public override void Look(TrackGenerator generator)
            {
                generator.SetBandMaterial(BandType.Asphalt, From("M_Drift_Desert_Asphalt", RaceMaterials + "M_Race_Meadow_Asphalt.mat", m =>
                {
                    Set(m, "_Color", "3B3C44");
                    Set(m, "_ColorAged", "55545A");
                    m.SetFloat("_Aged", 0.3f);
                    m.SetFloat("_Rubber", 0.75f);
                    m.SetFloat("_Cracks", 0.12f);
                    m.SetFloat("_Patches", 0.15f);
                    m.SetFloat("_Dust", 0.3f);
                    Set(m, "_DustColor", "B98E62");
                }));
                generator.SetBandMaterial(BandType.EdgeLine, From("M_Drift_Desert_EdgeLine", RaceMaterials + "M_Race_Meadow_EdgeLine.mat", m =>
                {
                    m.SetFloat("_Chips", 0.12f);
                    Set(m, "_DustColor", "B98E62");
                }));
                generator.SetBandMaterial(BandType.Runoff, From("M_Drift_Desert_Runoff", RaceMaterials + "M_Race_Meadow_Runoff.mat", m =>
                {
                    Set(m, "_PaintColor", "C9B493");
                    m.SetFloat("_Chips", 0.05f);
                    Set(m, "_DustColor", "B98E62");
                }));
                generator.SetBandMaterial(BandType.Kerb, From("M_Drift_Desert_Kerb", RaceMaterials + "M_Race_Meadow_Kerb.mat", m =>
                {
                    m.SetFloat("_Wear", 0.2f);
                    m.SetFloat("_Dirt", 0.2f);
                    Set(m, "_DirtColor", "A97B4F");
                }));
                var land = From("M_Drift_Desert_Land", LandPath, m =>
                {
                    Set(m, "_GrassLush", "D2A468");
                    Set(m, "_GrassDry", "DDB67C");
                    Set(m, "_GrassDark", "BC8850");
                    Set(m, "_DirtColor", "B67F4C");
                    Set(m, "_RockColor", "B8633C");
                    Set(m, "_RockDark", "7C3A26");
                    m.SetFloat("_Strata", 0.9f);
                    m.SetFloat("_Lichen", 0f);
                });
                generator.SetBandMaterial(BandType.Grass, land);
                generator.SetBandMaterial(BandType.Gravel, generator.GetBandMaterial(BandType.Runoff));
                generator.TerrainMaterial = land;
                generator.SetBarrierMaterial(BarrierType.Armco, AssetDatabase.LoadAssetAtPath<Material>(RaceMaterials + "M_Race_ArmcoSteel.mat"));
                generator.SetBarrierMaterial(BarrierType.Concrete, From("M_Drift_Desert_Concrete", RaceMaterials + "M_Race_Concrete.mat", m =>
                {
                    Set(m, "_Color", "C4B49C");
                    Set(m, "_Dark", "94826A");
                    m.SetFloat("_Moss", 0f);
                }));
                generator.SetBarrierMaterial(BarrierType.TyreWall, Tyres());
            }

            public override void Paddock(Dresser on, Transform group, Func<float, float, Vector3> at, Vector3 toRoad)
            {
                for (int k = 0; k < 4; k++)
                    on.Place(group, k % 2 == 0 ? "Container" : "Assets/_Game/CombatGen/Themes/Shared/BombContainerGreen.prefab",
                        at(-34f + k * 22f, 25f), Dresser.Facing(-toRoad), 1f, 3.4f);
            }

            public override void WallEnd(Dresser on, Transform group, int sample, float outside)
            {
                for (int k = 0; k < 3; k++)
                    on.Place(group, "OilDrum", on.Beside(DebrisPlanner.Advance(on.line, sample, -k * 0.9f), outside, 1.9f + k % 2 * 0.8f),
                        Quaternion.identity, 1.15f, 0.35f);
            }

            /// <summary>The old canyon map's own life (pumpjacks, wind pump, balloons, tumbleweeds...) on the new land.</summary>
            public override void Life(Dresser on)
            {
                var life = on.Group("Moving life");
                FromScene(CanyonPath, "Drift Canyon", old =>
                {
                    foreach (Transform t in old)
                        switch (t.name)
                        {
                            case "Wind pump": on.Settle(on.Copy(t, life), new Vector3(0f, 0f, 20f), 7f); break;
                            case "Pumpjack": on.Settle(on.Copy(t, life), t.localPosition, 7f); break;
                            case "Balloons":
                            case "Vultures":
                            case "Tumbleweeds": on.Copy(t, life); break;
                            case "Canyon":
                                foreach (Transform c in t)
                                    if (c.name == "Dust devil") on.Settle(on.Copy(c, life), c.localPosition, 5f);
                                break;
                        }
                });
                foreach (var (name, hint, radius) in new[]
                         {
                             ("Assets/_Game/CombatGen/Themes/Shared/CityGenWaterTower.prefab", new Vector3(-95f, 0f, -20f), 7f),
                             (DesertKit + "Radar.prefab", new Vector3(95f, 0f, -70f), 7f),
                             (DesertKit + "Helicopter.prefab", new Vector3(120f, 0f, -92f), 9f),
                             (DesertKit + "Bunker.prefab", new Vector3(250f, 0f, 85f), 9f),
                         })
                {
                    var go = on.Place(on.Group("Landmark"), name, hint, Quaternion.Euler(0f, on.Rand(0f, 360f), 0f));
                    if (go) on.Settle(go.transform, hint, radius);
                }
            }
        }

        /// <summary>An older map's root, opened beside the others and closed again untouched.</summary>
        static void FromScene(string path, string rootName, Action<Transform> use)
        {
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[DriftTracks] {path} is gone: what came from it is left out.");
                return;
            }
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var root = scene.GetRootGameObjects().FirstOrDefault(r => r.name.StartsWith(rootName));
                if (root) use(root.transform);
                else Debug.LogWarning($"[DriftTracks] no {rootName} in {path}.");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
