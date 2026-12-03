using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CarParty.EditorTools
{
    public static partial class PrototypeBuilder
    {
        const string DynoMapPath = MapsFolder + "/Map_Dyno.unity";
        const string DynoBayPrefabPath = Root + "/Prefabs/Party/DynoStation.prefab";
        const string DynoMaterialsFolder = Root + "/Materials/Dyno";

        public static void CreateOrOpenDynoScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[CarParty] Stop Play mode before creating the Dyno scene.");
                return;
            }
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateDynoSceneIfMissing();
            var scene = EditorSceneManager.OpenScene(DynoMapPath, OpenSceneMode.Single);
            var hall = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DynoHallView>(true)).Single();
            Selection.activeGameObject = hall.gameObject;
            if (SceneView.lastActiveSceneView)
                SceneView.lastActiveSceneView.LookAtDirect(hall.transform.position + new Vector3(0f, hall.IsModular ? 2f : 5f, 3f),
                    Quaternion.Euler(hall.IsModular ? 25f : 8f, hall.IsModular ? -12f : 0f, 0f), hall.IsModular ? 23f : 36f);
        }

        // One-time migration: subsequent calls keep every authored object and material as-is.
        public static void CreateDynoSceneIfMissing()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
                var mode = playground.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DynoMode>(true)).Single();
                var modeData = new SerializedObject(mode);
                if (!File.Exists(DynoMapPath))
                {
                    EnsureFolder(MapsFolder);
                    EnsureFolder(Root + "/Prefabs/Party");
                    EnsureFolder(DynoMaterialsFolder);
                    ArenaKit.EditorArt = playground.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PartyArt>(true)).Single();
                    var map = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                    SceneManager.SetActiveScene(map);
                    var hall = CreateDynoHall(modeData.FindProperty("center").vector3Value,
                        modeData.FindProperty("bayWidth").floatValue, 8);
                    PersistDynoMaterials(hall);
                    // A reusable station includes its physical pieces and its matching scoreboard column.
                    var prefab = PrefabUtility.SaveAsPrefabAsset(hall.Bays[0].gameObject, DynoBayPrefabPath);
                    for (int i = 0; i < hall.Bays.Length; i++)
                    {
                        var old = hall.Bays[i];
                        var position = old.transform.localPosition;
                        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, hall.transform);
                        instance.name = $"Station_{i + 1:00}";
                        instance.transform.localPosition = position;
                        hall.Bays[i] = instance.GetComponent<DynoBayView>();
                        Object.DestroyImmediate(old.gameObject);
                    }
                    hall.Configure(4); // A useful editor preview; the loaded mode selects 1–8 stations.
                    var links = new GameObject("MapLinks").AddComponent<MapLinks>();
                    links.SetLinks(new List<MapLinks.Link>
                    {
                        new MapLinks.Link
                        {
                            target = PathOf(mode.transform),
                            component = $"{typeof(DynoMode).FullName}, {typeof(DynoMode).Assembly.GetName().Name}",
                            index = 0, field = "hall", values = new Object[] { hall },
                        },
                    });
                    EditorSceneManager.SaveScene(map, DynoMapPath);
                }
                modeData.FindProperty("mapScene").stringValue = "Map_Dyno";
                modeData.FindProperty("mapScenes").arraySize = 0;
                modeData.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.SaveScene(playground);
                AddMapScenesToBuild();
                AssetDatabase.SaveAssets();
                Debug.Log("[CarParty] Map_Dyno is an authored scene with eight reusable stations; runtime only binds and activates them.");
            }
            finally
            {
                ArenaKit.EditorArt = null;
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        static void PersistDynoMaterials(DynoHallView hall)
        {
            var saved = new Dictionary<Material, Material>();
            foreach (var renderer in hall.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material || AssetDatabase.Contains(material)) continue;
                    if (!saved.TryGetValue(material, out var asset))
                    {
                        var path = AssetDatabase.GenerateUniqueAssetPath($"{DynoMaterialsFolder}/{material.name}.mat");
                        asset = new Material(material);
                        AssetDatabase.CreateAsset(asset, path);
                        saved.Add(material, asset);
                    }
                    materials[i] = asset;
                }
                renderer.sharedMaterials = materials;
            }
        }

        static GameObject DisableShadowCasting(GameObject go)
        {
            if (!go) return null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static DynoHallView CreateDynoHall(Vector3 center, float bayWidth, int count)
        {
            count = Mathf.Clamp(count, 1, 8);
            var root = ArenaKit.Root("DynoHall");
            root.position = center;
            var hall = root.gameObject.AddComponent<DynoHallView>();
            hall.BayWidth = bayWidth;
            var slots = new List<DynoBayView>();
            var dividers = new List<Transform>();
            const float RollerHeight = 0.18f, RollerAxleOffset = 1.25f;
            const float RollerDiameter = 0.5f, RollerLength = 2.4f, ColumnBarMaxHeight = 2.15f;

            float columnsSpan = count * bayWidth;
            float screenWidth = Mathf.Max(columnsSpan + 2.0f, 18.8f);
            float hallWidth = Mathf.Max(columnsSpan + 11.2f, 25.0f);
            float enclosureWidth = hallWidth + 2.4f;
            float currentTimerMaxWidth = Mathf.Min(7.8f, screenWidth * 0.34f);

            // Enclosed repair station floor, full-width back wall, side workshop walls, and industrial roof deck.
            ArenaKit.Box(root, "Floor", center + new Vector3(0f, -0.5f, -5.0f), new Vector3(enclosureWidth, 1f, 36f),
                new Color(0.28f, 0.29f, 0.32f), art: "DynoFloor");
            DisableShadowCasting(ArenaKit.Box(root, "BackWall", center + new Vector3(0f, 7.0f, 11.5f), new Vector3(enclosureWidth, 14.0f, 1f),
                new Color(0.16f, 0.17f, 0.2f), art: "DynoWall"));
            DisableShadowCasting(ArenaKit.Box(root, "Roof", center + new Vector3(0f, 13.5f, -6.0f), new Vector3(enclosureWidth, 1.2f, 36f),
                new Color(0.18f, 0.19f, 0.22f), collider: false, art: "DynoRoof"));

            float sideWallX = hallWidth * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                DisableShadowCasting(ArenaKit.Box(root, "SideWall", center + new Vector3(side * sideWallX, 6.9f, -6.0f),
                    new Vector3(1.2f, 13.8f, 36f), new Color(0.20f, 0.21f, 0.25f), collider: true, art: "DynoSideWall"));

                // Hydraulic 2-post car lifts & racing slick tire racks lining the left and right repair station walls.
                float serviceX = side * (sideWallX - 1.85f);
                ArenaKit.Box(root, "ServiceBayFront", center + new Vector3(serviceX, 1.9f, -4.6f), new Vector3(2.2f, 3.8f, 5.6f),
                    new Color(0.18f, 0.26f, 0.45f), collider: false, art: "DynoServiceBay");
                ArenaKit.Box(root, "ServiceBayRear", center + new Vector3(serviceX, 1.9f, 5.4f), new Vector3(2.2f, 3.8f, 5.6f),
                    new Color(0.18f, 0.26f, 0.45f), collider: false, art: "DynoServiceBay");
            }

            // Warm indoor workshop ceiling lights so the enclosed garage stays bright and vibrant.
            for (int side = -1; side <= 1; side += 2)
            {
                var lightGo = new GameObject($"GarageLight_{side}");
                lightGo.transform.SetParent(root, false);
                lightGo.transform.position = center + new Vector3(side * (columnsSpan * 0.3f + 2f), 11.2f, 1.5f);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 28f;
                light.intensity = 1.6f;
                light.color = new Color(1f, 0.96f, 0.88f);
                light.shadows = LightShadows.None;
            }

            // Single giant stadium screen flush on the back wall, centered on the active bays.
            ArenaKit.Box(root, "Screen", center + new Vector3(0f, 6.6f, 10.9f), new Vector3(screenWidth, 8.8f, 0.2f), new Color(0.08f, 0.13f, 0.22f),
                collider: false, art: "DynoScreen");

            // Upper band: 3 strictly separated vertical rows (top status row y=10.18, middle key strip y=9.18, bottom timer bar y=8.24).
            float sideOffset = screenWidth * 0.25f;
            hall.QteLeft = ArenaKit.Label(root, "QteLeft", center + new Vector3(-sideOffset, 10.18f, 10.72f), Quaternion.identity,
                "♥ ♥ ♥   ·   " + CarParty.Localization.Loc.T("hud.dyno.gear", ("a", 1)) + "   ·   " + CarParty.Localization.Loc.T("hud.dyno.streak", ("a", 0)), 0.076f, new Color(0.62f, 0.95f, 1f));
            hall.QteRight = ArenaKit.Label(root, "QteRight", center + new Vector3(sideOffset, 10.18f, 10.72f), Quaternion.identity,
                CarParty.Localization.Loc.T("hud.dyno.now", ("a", 0)) + "   ·   " + CarParty.Localization.Loc.T("hud.dyno.peak", ("a", 0)), 0.074f, new Color(1f, 0.89f, 0.48f));
            hall.QteKeys = ArenaKit.Label(root, "QteKeys", center + new Vector3(0f, 9.18f, 10.72f), Quaternion.identity,
                CarParty.Localization.Loc.T("hud.dyno.ready"), 0.132f, Color.white);

            ArenaKit.Box(root, "QteTimerBg", center + new Vector3(0f, 8.24f, 10.75f), new Vector3(currentTimerMaxWidth + 0.16f, 0.28f, 0.04f),
                new Color(0.04f, 0.05f, 0.08f), collider: false);
            var qteFillGo = ArenaKit.Box(root, "QteTimerFill", center + new Vector3(0f, 8.24f, 10.72f), new Vector3(currentTimerMaxWidth, 0.18f, 0.04f),
                new Color(0.3f, 0.95f, 0.48f), collider: false);
            hall.TimerFill = qteFillGo.transform;
            hall.TimerRenderer = qteFillGo.GetComponent<Renderer>();

            // Vertical dividers framing and separating the active player columns on the screen.
            for (int div = 0; div <= count; div++)
            {
                float x = (div - count * 0.5f) * bayWidth;
                var divider = ArenaKit.Box(root, "ColDivider", center + new Vector3(x, 5.5f, 10.76f), new Vector3(0.05f, 4.1f, 0.03f),
                    new Color(0.14f, 0.24f, 0.38f), collider: false);
                dividers.Add(divider.transform);
            }

            // Overhead stadium light box-truss rigs spanning wall-to-wall across the workshop ceiling.
            float trussSpan = hallWidth - 1.2f;
            int trussCount = Mathf.Max(4, Mathf.RoundToInt(trussSpan / bayWidth));
            float trussWidth = trussSpan / trussCount;
            foreach (float tz in new[] { 2.2f, 10.1f })
            {
                for (int t = 0; t < trussCount; t++)
                {
                    float tx = (t - (trussCount - 1) * 0.5f) * trussWidth;
                    DisableShadowCasting(ArenaKit.Box(root, "OverheadTruss", center + new Vector3(tx, 11.75f, tz),
                        new Vector3(trussWidth, 1.1f, 1.2f), new Color(0.6f, 0.63f, 0.66f), collider: false, art: "DynoTruss"));
                }
            }

            // Motorsport dyno telemetry & mechanic tool cabinets flanking the left and right ends of the bay lineup.
            float cabinetX = columnsSpan * 0.5f + 1.35f;
            for (int side = -1; side <= 1; side += 2)
            {
                ArenaKit.Box(root, "DynoCabinet", center + new Vector3(side * cabinetX, 1.3f, 0.8f), new Vector3(1.4f, 2.6f, 4.8f),
                    new Color(0.9f, 0.24f, 0.2f), collider: false, art: "DynoCabinet");
            }

            for (int bay = 0; bay < count; bay++)
            {
                Vector3 c = center + Vector3.right * ((bay - (count - 1) * 0.5f) * bayWidth);
                var station = new GameObject($"Station_{bay + 1:00}").transform;
                station.SetParent(root, false);
                station.position = c;
                var view = station.gameObject.AddComponent<DynoBayView>();
                ArenaKit.Box(station, "Bay", c + Vector3.up * 0.01f, new Vector3(bayWidth - 0.6f, 0.02f, 6.6f), new Color(0.95f, 0.75f, 0.1f),
                    collider: false, art: "DynoBay");
                ArenaKit.Box(station, "BayRamp", c + new Vector3(0f, 0.14f, 0f), new Vector3(bayWidth - 0.6f, 0.28f, 6.6f),
                    new Color(0.7f, 0.72f, 0.75f), collider: false, art: "DynoRamp");

                // Dynamic LED floor status strips nestled inside the 3D steel guide rails of each bay.
                float stripX = (bayWidth - 0.6f) * 0.5f - 0.64f;
                var stripL = ArenaKit.Box(station, "BayStripL", c + new Vector3(-stripX, 0.03f, 0f), new Vector3(0.12f, 0.03f, 4.8f),
                    new Color(0.16f, 0.72f, 1f), collider: false);
                var stripR = ArenaKit.Box(station, "BayStripR", c + new Vector3(stripX, 0.03f, 0f), new Vector3(0.12f, 0.03f, 4.8f),
                    new Color(0.16f, 0.72f, 1f), collider: false);

                // A roller under each axle, rear then front. The car stands on them, and they follow its own wheelbase
                // (UpdateBays), so every model's wheels sit right on top of them.
                for (int axle = -1; axle <= 1; axle += 2)
                {
                    var roller = ArenaKit.Cylinder(station, "Roller", c + new Vector3(0f, RollerHeight, axle * RollerAxleOffset),
                        RollerDiameter, RollerLength, new Color(0.7f, 0.72f, 0.75f), collider: true, art: "DynoRoller");
                    roller.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                    if (axle < 0) view.RearRoller = roller.transform;
                    else view.FrontRoller = roller.transform;
                }

                // Industrial radiator cooling fan unit in front of each bay (compact so it never blocks the giant screen).
                ArenaKit.Box(station, "FanStand", c + new Vector3(0f, 0.68f, 3.85f), new Vector3(1.5f, 1.36f, 0.85f),
                    new Color(0.23f, 0.24f, 0.27f), collider: false, art: "DynoFanStand");
                var fanRotor = ArenaKit.Box(station, "FanRotor", c + new Vector3(0f, 0.75f, 3.85f), new Vector3(0.92f, 0.92f, 0.20f),
                    new Color(0.95f, 0.54f, 0.12f), collider: false, art: "DynoFanRotor");
                view.FanRotor = fanRotor.transform;

                // Per-bay vertical power bar track, live fill, and golden peak marker line inside the lower half of the giant screen.
                ArenaKit.Box(station, "BayMeterBg", c + new Vector3(0f, 5.38f, 10.75f), new Vector3(1.36f, ColumnBarMaxHeight + 0.14f, 0.04f),
                    new Color(0.04f, 0.06f, 0.10f), collider: false);
                var fillGo = ArenaKit.Box(station, "BayMeterFill", c + new Vector3(0f, 4.34f, 10.72f),
                    new Vector3(1.20f, 0.08f, 0.04f), new Color(0.16f, 0.72f, 1f), collider: false);
                var peakGo = ArenaKit.Box(station, "BayPeakLine", c + new Vector3(0f, 4.34f, 10.70f),
                    new Vector3(1.32f, 0.06f, 0.05f), new Color(1f, 0.88f, 0.28f), collider: false);

                view.HpLabel = ArenaKit.Label(station, "BayHp", c + new Vector3(0f, 7.02f, 10.70f), Quaternion.identity,
                    "—", 0.082f, Color.white);
                view.NameLabel = ArenaKit.Label(station, "BayName", c + new Vector3(0f, 3.78f, 10.70f), Quaternion.identity,
                    "—", 0.068f, new Color(0.68f, 0.73f, 0.82f));
                view.BarFill = fillGo.transform;
                view.BarRenderer = fillGo.GetComponent<Renderer>();
                view.PeakMarker = peakGo.transform;
                view.PeakRenderer = peakGo.GetComponent<Renderer>();
                view.StripLeft = stripL.GetComponent<Renderer>();
                view.StripRight = stripR.GetComponent<Renderer>();
                slots.Add(view);
            }
            hall.Bays = slots.ToArray();
            hall.Dividers = dividers.ToArray();
            hall.TimerWidth = currentTimerMaxWidth;
            return hall;
        }
    }
}
