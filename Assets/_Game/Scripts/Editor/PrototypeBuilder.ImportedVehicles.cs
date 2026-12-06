using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    public static partial class PrototypeBuilder
    {
        const string ImportedPrefabFolder = "Assets/_Game/Art/ImportedVehicles/AssetsvilleTown/PlayablePrefabs";
        const string TrailerName = "SK_veh_TruckTrailer_01";
        // the tallest collider a car gets: a lorry's cab stops here (the tallest modelled car, the van, is about this tall)
        const float MaxHullShapeTop = 2.1f;
        static readonly Dictionary<string, string> ImportedVehicleNames = new()
        {
            ["SK_veh_CargoTruckOld"] = "Eski Yük Kamyonu", ["SK_veh_Hearse"] = "Cenaze Arabası",
            ["SK_veh_Muscle_01"] = "Muscle", ["SK_veh_Offroad_01"] = "Arazi Aracı",
            ["SK_veh_PickupOld_01"] = "Klasik Pikap", ["SK_veh_Pickup_01"] = "Pikap",
            ["SK_veh_PoliceCarSUV_01"] = "Polis SUV", ["SK_veh_PoliceCarSedan_01"] = "Polis Sedan",
            ["SK_veh_SUV_01"] = "Klasik SUV", ["SK_veh_Sedan_01"] = "Klasik Sedan",
            ["SK_veh_SportClassic_01"] = "Klasik Spor", ["SK_veh_SportClassic_01a"] = "Klasik Spor Açık",
            ["SK_veh_SportClassic_02"] = "Klasik Spor 2", ["SK_veh_Truck_01"] = "Tır",
            ["SK_veh_TruckTow"] = "Çekici", ["SK_veh_Van_01"] = "Klasik Van",
            ["SK_veh_VegetableTruck"] = "Sebze Kamyonu",
        };

        static GameObject[] ImportedPrefabs()
        {
            if (!AssetDatabase.IsValidFolder(ImportedPrefabFolder)) return Array.Empty<GameObject>();
            return AssetDatabase.FindAssets("t:Prefab", new[] { ImportedPrefabFolder })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                .Where(p => p && p.name != TrailerName && ImportedVehicleNames.ContainsKey(p.name)).ToArray();
        }

        static bool ImportedCarsOutOfDate(CarModelLibrary library)
        {
            var current = Enumerable.Range(0, library.Count).Select(i => library[i].model).ToHashSet();
            return ImportedPrefabs().Any(p => !current.Contains(p));
        }

        static void AppendImportedVehicles(List<CarModelLibrary.Entry> entries)
        {
            foreach (var prefab in ImportedPrefabs())
            {
                var item = FitImportedVehicle(prefab);
                if (item != null) entries.Add(item);
            }
        }

        static CarModelLibrary.Entry FitImportedVehicle(GameObject prefab)
        {
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                var skin = obj.GetComponentInChildren<SkinnedMeshRenderer>();
                if (!skin || !skin.sharedMesh) { Debug.LogError($"[CarParty] {prefab.name}: no vehicle mesh"); return null; }
                Transform Bone(string n) => skin.bones.FirstOrDefault(b => b && b.name == n);
                var front = new[] { Bone("wheelFL"), Bone("wheelFR") };
                var rear = new[] { Bone("wheelRL"), Bone("wheelRR") };
                if (front.Concat(rear).Any(b => !b)) { Debug.LogError($"[CarParty] {prefab.name}: four wheel bones required"); return null; }
                Vector3 f = (front[0].position + front[1].position) * .5f;
                Vector3 r = (rear[0].position + rear[1].position) * .5f;
                Vector3 dir = Vector3.ProjectOnPlane(f - r, Vector3.up).normalized;
                if (dir.sqrMagnitude < .5f) { Debug.LogError($"[CarParty] {prefab.name}: invalid wheelbase"); return null; }
                obj.transform.rotation = Quaternion.FromToRotation(dir, Vector3.forward) * obj.transform.rotation;
                float length = skin.bounds.size.z;
                float scale = obj.transform.localScale.x * Mathf.Min(1f, MaxRealCarLength / Mathf.Max(length, .01f));
                obj.transform.localScale = Vector3.one * scale;
                var wheels = front.OrderBy(b => b.position.x).Concat(rear.OrderBy(b => b.position.x)).ToArray();
                var bounds = skin.bounds;
                float radius = Mathf.Clamp(wheels.Average(b => b.position.y) - bounds.min.y, .18f, .7f);
                var midpoint = wheels.Aggregate(Vector3.zero, (v, w) => v + w.position) / wheels.Length;
                Vector3 offset = new(-midpoint.x, AnchorHeight - WheelCenterBelowAnchor - radius - bounds.min.y, -midpoint.z);
                obj.transform.position += offset;
                bounds = skin.bounds;
                var anchors = wheels.Select(w => new Vector3(w.position.x, AnchorHeight, w.position.z)).ToArray();
                Vector3 hoodCamera = FindHoodCamera(obj, obj.transform.position, obj.transform.rotation, scale);
                return new CarModelLibrary.Entry
                {
                    displayName = ImportedVehicleNames[prefab.name], model = prefab, selectable = true,
                    localPosition = obj.transform.position, localRotation = obj.transform.rotation, scale = scale,
                    wheelNodes = wheels.Select(w => w.name).ToArray(), ownMaterials = true,
                    paintMaterial = "__NoImportedPaintOverride__", ownChassis = true,
                    hullCenter = new Vector3(bounds.center.x, (HullBottom + HullTop) * .5f, bounds.center.z),
                    hullSize = new Vector3(Mathf.Max(.5f, bounds.size.x - 2f * HullInset), HullTop - HullBottom,
                        Mathf.Max(.5f, bounds.size.z - 2f * HullInset)),
                    wheelAnchors = anchors, wheelRadius = radius, hoodCamera = hoodCamera,
                    tuning = CarModelLibrary.ImportedTuningFor(prefab.name),
                    hullOutline = SkinnedOutline(skin),
                };
            }
            finally { UnityEngine.Object.DestroyImmediate(obj); }
        }

        // the collider outline of a skinned body standing at the car's origin: roof, bonnet and cab, like the modelled cars get
        // from their meshes at run time (CarVisuals.OutlineOf)
        static Vector3[] SkinnedOutline(SkinnedMeshRenderer skin)
        {
            var baked = new Mesh();
            try
            {
                skin.BakeMesh(baked, true);
                Matrix4x4 toCar = skin.transform.localToWorldMatrix;
                var points = new List<Vector3>(baked.vertexCount);
                foreach (var v in baked.vertices)
                {
                    Vector3 p = toCar.MultiplyPoint3x4(v);
                    points.Add(new Vector3(p.x, Mathf.Clamp(p.y, HullBottom, MaxHullShapeTop), p.z));
                }
                return CarVisuals.OutlineFrom(points) ?? Array.Empty<Vector3>();
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
        }

        /// <summary>Every garage car's tuning from the code (TuningFor, ImportedTuningFor) and the imported bodies' collider outlines,
        /// without refitting the models: <c>-executeMethod CarParty.EditorTools.PrototypeBuilder.RefreshCarTunings</c>.</summary>
        public static void RefreshCarTunings()
        {
            ApplyCarTunings();
            RefreshImportedVehicleStats();
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library) return;
            var field = typeof(CarModelLibrary).GetField("models", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            int outlined = 0;
            foreach (var entry in (CarModelLibrary.Entry[])field.GetValue(library))
            {
                if (!entry.model || !ImportedVehicleNames.ContainsKey(entry.model.name)) continue;
                var fitted = FitImportedVehicle(entry.model);
                if (fitted == null) continue;
                entry.hullOutline = fitted.hullOutline;
                outlined++;
            }
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
            Debug.Log($"[CarParty] Car tunings refreshed; {outlined} imported bodies outlined.");
        }

        /// <summary>Append the saved showroom models without touching the already saved garage choices.</summary>
        [MenuItem("Car Party/Cars/Add Imported Vehicles To Garage")]
        public static void AddImportedVehiclesToGarage()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library) { Debug.LogError("[CarParty] Car model library missing"); return; }
            var field = typeof(CarModelLibrary).GetField("models", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var entries = ((CarModelLibrary.Entry[])field.GetValue(library)).ToList();
            var known = entries.Select(e => e.model).ToHashSet();
            foreach (var prefab in ImportedPrefabs())
            {
                if (known.Contains(prefab)) continue;
                var entry = FitImportedVehicle(prefab);
                if (entry != null) entries.Add(entry);
            }
            field.SetValue(library, entries.ToArray()); EditorUtility.SetDirty(library); AssetDatabase.SaveAssetIfDirty(library);
            Debug.Log($"[CarParty] Garage: {entries.Count} total, {ImportedPrefabs().Length} imported vehicle prefabs.");
        }

        /// <summary>Refreshes saved Assetsville handling profiles without changing the other garage cars.</summary>
        [MenuItem("Car Party/Cars/Refresh Imported Vehicle Stats")]
        public static void RefreshImportedVehicleStats()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library) { Debug.LogError("[CarParty] Car model library missing"); return; }
            var field = typeof(CarModelLibrary).GetField("models", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var entries = (CarModelLibrary.Entry[])field.GetValue(library);
            int updated = 0;
            foreach (var entry in entries)
            {
                if (!entry.model || !ImportedVehicleNames.ContainsKey(entry.model.name)) continue;
                entry.tuning = CarModelLibrary.ImportedTuningFor(entry.model.name);
                updated++;
            }
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
            Debug.Log($"[CarParty] Refreshed stats for {updated} imported vehicles; other garage entries were left unchanged.");
        }
    }
}
