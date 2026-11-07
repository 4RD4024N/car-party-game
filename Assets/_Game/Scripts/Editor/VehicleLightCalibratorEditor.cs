using System;
using System.IO;
using System.Linq;
using CarParty.Dev;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    [CustomEditor(typeof(VehicleLightCalibrator))]
    public class VehicleLightCalibratorEditor : global::UnityEditor.Editor
    {
        const string PrefabFolder = "Assets/_Game/Art/ImportedVehicles/AssetsvilleTown/PlayablePrefabs";
        const string LibraryPath = "Assets/_Game/Art/CarKit/CarModelLibrary.asset";
        const string CarPrefabPath = "Assets/_Game/Prefabs/Cars/Car.prefab";

        struct VehicleChoice
        {
            public string name;
            public GameObject prefab;
            public int libraryIndex;
        }

        VehicleChoice[] choices;
        string[] vehicleDisplayNames;
        int selectedIndex = 0;

        void OnEnable()
        {
            RefreshVehicleList();
        }

        void RefreshVehicleList()
        {
            var list = new System.Collections.Generic.List<VehicleChoice>();
            var lib = AssetDatabase.LoadAssetAtPath<Cars.CarModelLibrary>(LibraryPath);
            if (lib != null && lib.Count > 0)
            {
                for (int i = 0; i < lib.Count; i++)
                {
                    var entry = lib[i];
                    bool isImported = entry.model && entry.model.name.StartsWith("SK_veh_");
                    list.Add(new VehicleChoice
                    {
                        name = $"{i + 1}. {entry.displayName} {(isImported ? "[Imported]" : "[Classic]")}",
                        prefab = isImported ? entry.model : null,
                        libraryIndex = i
                    });
                }
            }
            else
            {
                var guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder });
                for (int i = 0; i < guids.Length; i++)
                {
                    string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                    var obj = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    list.Add(new VehicleChoice { name = Path.GetFileNameWithoutExtension(p), prefab = obj, libraryIndex = -1 });
                }
            }

            choices = list.ToArray();
            vehicleDisplayNames = choices.Select(c => c.name).ToArray();
        }

        public override void OnInspectorGUI()
        {
            var calibrator = (VehicleLightCalibrator)target;

            // Live State Toggles
            EditorGUILayout.LabelField("Live Lamp Toggles", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            GUI.backgroundColor = calibrator.headlightsOn ? new Color(1f, 0.9f, 0.3f) : Color.white;
            if (GUILayout.Button(calibrator.headlightsOn ? "💡 Headlights: ON" : "Headlights: OFF", GUILayout.Height(30)))
            {
                Undo.RecordObject(calibrator, "Toggle Headlights");
                calibrator.headlightsOn = !calibrator.headlightsOn;
                calibrator.ApplyToInstance();
            }

            GUI.backgroundColor = calibrator.brakeOn ? new Color(1f, 0.3f, 0.3f) : Color.white;
            if (GUILayout.Button(calibrator.brakeOn ? "🛑 Brake: ON" : "Brake: OFF", GUILayout.Height(30)))
            {
                Undo.RecordObject(calibrator, "Toggle Brake");
                calibrator.brakeOn = !calibrator.brakeOn;
                calibrator.ApplyToInstance();
            }

            GUI.backgroundColor = calibrator.reverseOn ? new Color(0.8f, 0.9f, 1f) : Color.white;
            if (GUILayout.Button(calibrator.reverseOn ? "🔙 Reverse: ON" : "Reverse: OFF", GUILayout.Height(30)))
            {
                Undo.RecordObject(calibrator, "Toggle Reverse");
                calibrator.reverseOn = !calibrator.reverseOn;
                calibrator.ApplyToInstance();
            }
            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(10);

            // Vehicle Switcher
            if (vehicleDisplayNames != null && vehicleDisplayNames.Length > 0)
            {
                EditorGUILayout.LabelField($"Switch Test Vehicle ({vehicleDisplayNames.Length} Vehicles Available)", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                int newIndex = EditorGUILayout.Popup(selectedIndex, vehicleDisplayNames);
                if (newIndex != selectedIndex || calibrator.currentVehicleInstance == null)
                {
                    selectedIndex = newIndex;
                    SwitchVehicle(calibrator, choices[selectedIndex]);
                }
                if (GUILayout.Button("Reload", GUILayout.Width(65)))
                {
                    SwitchVehicle(calibrator, choices[selectedIndex]);
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(10);

            // Camera View Shortcuts
            EditorGUILayout.LabelField("Scene View Camera Shortcuts", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("🎥 Perspective 3/4"))
            {
                FocusSceneView(new Vector3(4.5f, 2.2f, -4.5f), Vector3.zero);
            }
            if (GUILayout.Button("🎥 Front Lights"))
            {
                FocusSceneView(new Vector3(0f, 0.8f, -5.5f), new Vector3(0f, 0.7f, -2f));
            }
            if (GUILayout.Button("🎥 Rear Lights"))
            {
                FocusSceneView(new Vector3(0f, 0.8f, 5.5f), new Vector3(0f, 0.7f, 2f));
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(15);

            // Standard sliders and properties
            DrawDefaultInspector();

            EditorGUILayout.Space(20);

            // Save and Apply to All Prefabs Button
            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.3f);
            if (GUILayout.Button("💾 SAVE & APPLY THESE SETTINGS TO ALL VEHICLES IN GAME", GUILayout.Height(42)))
            {
                if (EditorUtility.DisplayDialog("Apply Light Settings",
                    "Bu sahnedeki far ve stop lambası ayarlarını oyundaki tüm araç prefab ve modellerine uygulamak istiyor musunuz?", "Evet, Uygula", "İptal"))
                {
                    ApplySettingsToAllPrefabs(calibrator);
                }
            }
            GUI.backgroundColor = Color.white;
        }

        void SwitchVehicle(VehicleLightCalibrator calibrator, VehicleChoice choice)
        {
            if (calibrator.currentVehicleInstance != null)
            {
                DestroyImmediate(calibrator.currentVehicleInstance);
            }

            GameObject instance = null;
            if (choice.prefab != null)
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(choice.prefab);
                instance.name = choice.prefab.name;
            }
            else
            {
                var carPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath);
                if (carPrefab != null)
                {
                    instance = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab);
                    instance.name = choice.name;
                    var visuals = instance.GetComponent<Cars.CarVisuals>();
                    if (visuals != null && choice.libraryIndex >= 0)
                    {
                        visuals.SetModel(choice.libraryIndex);
                    }
                }
            }

            if (instance != null)
            {
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(calibrator.spawnRotation));
                calibrator.currentVehicleInstance = instance;
                EditorUtility.SetDirty(calibrator);
                calibrator.ApplyToInstance();
            }
        }

        void FocusSceneView(Vector3 cameraPos, Vector3 target)
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv != null)
            {
                sv.LookAt(target, Quaternion.LookRotation(target - cameraPos), 4.5f);
                sv.Repaint();
            }
        }

        public static void ApplySettingsToAllPrefabs(VehicleLightCalibrator c)
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder });
            int updated = 0;

            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var lampMasks = root.transform.Find("LampMasks");
                    if (!lampMasks) continue;

                    // Front
                    var frontDir = new Vector3(-1f, 0f, -Mathf.Tan(c.frontPitchAngle * Mathf.Deg2Rad)).normalized;
                    var frontRot = Quaternion.LookRotation(frontDir);
                    foreach (Transform child in lampMasks)
                    {
                        if (child.name == "HeadlightBeam")
                        {
                            var light = child.GetComponent<Light>();
                            if (light)
                            {
                                light.intensity = c.frontIntensity;
                                light.range = c.frontRange;
                                light.spotAngle = c.frontSpotAngle;
                                light.innerSpotAngle = Mathf.Min(c.frontInnerAngle, c.frontSpotAngle - 1f);
                                light.color = c.frontColor;
                                light.shadows = c.frontShadows;
                                child.localRotation = frontRot;
                            }
                        }
                    }

                    // Rear
                    var rearDir = new Vector3(1f, 0f, -Mathf.Tan(c.rearPitchAngle * Mathf.Deg2Rad)).normalized;
                    var rearRot = Quaternion.LookRotation(rearDir);
                    foreach (Transform child in lampMasks)
                    {
                        if (child.name == "BrakeBeam")
                        {
                            var light = child.GetComponent<Light>();
                            if (light)
                            {
                                light.intensity = c.tailRunningLightIntensity;
                                light.range = c.rearRange;
                                light.spotAngle = c.rearSpotAngle;
                                light.innerSpotAngle = Mathf.Min(c.rearInnerAngle, c.rearSpotAngle - 1f);
                                light.color = c.rearColor;
                                light.shadows = c.rearShadows;
                                child.localRotation = rearRot;
                            }
                        }
                    }

                    var test = root.GetComponentInChildren<Cars.ImportedLampTest>(true);
                    if (test != null)
                    {
                        var so = new SerializedObject(test);
                        var pTailLight = so.FindProperty("tailRunningLight"); if (pTailLight != null) pTailLight.floatValue = c.tailRunningLightIntensity;
                        var pBrakeLight = so.FindProperty("brakeLight"); if (pBrakeLight != null) pBrakeLight.floatValue = c.brakeLightIntensity;
                        var pTailEm = so.FindProperty("tailEmission"); if (pTailEm != null) pTailEm.floatValue = c.tailRunningLensEmission;
                        var pBrakeEm = so.FindProperty("brakeEmission"); if (pBrakeEm != null) pBrakeEm.floatValue = c.brakeLensEmission;
                        var pRevEm = so.FindProperty("reverseEmission"); if (pRevEm != null) pRevEm.floatValue = c.reverseEmission;
                        var pFrontLight = so.FindProperty("frontLight"); if (pFrontLight != null) pFrontLight.floatValue = c.frontIntensity;
                        var pWarmUp = so.FindProperty("halogenWarmUp"); if (pWarmUp != null) pWarmUp.floatValue = c.halogenWarmUp;
                        var pCoolDown = so.FindProperty("halogenCoolDown"); if (pCoolDown != null) pCoolDown.floatValue = c.halogenCoolDown;
                        so.ApplyModifiedProperties();
                        EditorUtility.SetDirty(test);
                    }

                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    updated++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            // Also update CarLights runtime beam style
            Cars.CarLights.Beam = new Cars.CarLights.BeamStyle
            {
                intensity = c.frontIntensity,
                range = c.frontRange,
                spread = c.frontSpotAngle,
                innerSpread = c.frontInnerAngle,
                pitch = c.frontPitchAngle,
                shadows = c.frontShadows != LightShadows.None
            };

            // Update Car.prefab
            var carRoot = PrefabUtility.LoadPrefabContents(CarPrefabPath);
            try
            {
                if (!carRoot.GetComponent<Cars.CarLights>())
                {
                    carRoot.AddComponent<Cars.CarLights>();
                }
                PrefabUtility.SaveAsPrefabAsset(carRoot, CarPrefabPath);
                updated++;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(carRoot);
            }

            // Also update any Player in the active scene
            var activePlayer = GameObject.Find("Player");
            if (activePlayer != null)
            {
                if (!activePlayer.GetComponent<Cars.CarLights>())
                    activePlayer.AddComponent<Cars.CarLights>();
                EditorUtility.SetDirty(activePlayer);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[VehicleLightCalibrator] Ayarlar başarıyla {updated} araç prefab'ına ve kod ayarlarına uygulandı!");
        }
    }
}
