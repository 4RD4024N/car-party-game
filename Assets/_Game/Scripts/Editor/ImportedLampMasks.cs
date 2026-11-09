using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    public static class ImportedLampMasks
    {
        const string ScenePath = "Assets/_Game/Scenes/VehicleShowcase.unity";
        const string Folder = "Assets/_Game/Art/ImportedVehicles/AssetsvilleTown/LampMasks";

        // Pickup stop lens: the UV palette identifies red, while rear position and the
        // lens's outer corners keep both back and wraparound faces. No face-normal test.
        [MenuItem("Car Party/Cars/Fix Pickup Brake Mask")]
        public static void FixPickupBrakeMask()
        {
            var model = GameObject.Find("SK_veh_Pickup_01");
            if (!model) { Debug.LogError("Pickup not found in the open scene."); return; }
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var filter = model.transform.Find("LampMasks/BrakeLights")?.GetComponent<MeshFilter>();
            if (!skin || !filter || !filter.sharedMesh) { Debug.LogError("Pickup brake mask is missing."); return; }
            var baked = new Mesh(); skin.BakeMesh(baked);
            try
            {
                var vertices = baked.vertices; var uv = baked.uv;
                var front = skin.bones.Where(b => b && (b.name == "wheelFR" || b.name == "wheelFL")).ToArray();
                var back = skin.bones.Where(b => b && (b.name == "wheelRR" || b.name == "wheelRL")).ToArray();
                if (front.Length == 0 || back.Length == 0 || uv.Length != vertices.Length) { Debug.LogError("Pickup mesh or wheel bones unavailable."); return; }
                var direction = Vector3.ProjectOnPlane(front.Aggregate(Vector3.zero, (v, b) => v + b.position) / front.Length - back.Aggregate(Vector3.zero, (v, b) => v + b.position) / back.Length, Vector3.up).normalized;
                var side = Vector3.Cross(Vector3.up, direction).normalized;
                var world = vertices.Select(v => skin.transform.TransformPoint(v)).ToArray();
                float min = world.Min(v => Vector3.Dot(v, direction)), max = world.Max(v => Vector3.Dot(v, direction));
                float minSide = world.Min(v => Vector3.Dot(v, side)), maxSide = world.Max(v => Vector3.Dot(v, side));
                float midSide = (minSide + maxSide) * .5f, halfWidth = (maxSide - minSide) * .5f;
                var toRoot = model.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                var selected = new List<Vector3>();
                for (int sub = 0; sub < baked.subMeshCount; sub++)
                {
                    if (sub >= skin.sharedMaterials.Length || !skin.sharedMaterials[sub] || skin.sharedMaterials[sub].name != "MI_ColorPalette") continue;
                    var triangles = baked.GetTriangles(sub);
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                        Vector2 tex = (uv[a] + uv[b] + uv[c]) / 3f;
                        var center = (world[a] + world[b] + world[c]) / 3f;
                        if (Vector3.Dot(center, direction) >= Mathf.Lerp(min, max, .25f) || tex.x <= .755f || tex.x >= .815f || tex.y <= .51f || tex.y >= .56f) continue;
                        float across = Vector3.Dot(center, side) - midSide;
                        // Rear face moves rearwards; side lens faces move towards the outside.
                        Vector3 outward = Mathf.Abs(across) > halfWidth * .77f ? side * Mathf.Sign(across) : -direction;
                        Vector3 offset = model.transform.InverseTransformVector(outward * .018f);
                        selected.Add(toRoot.MultiplyPoint3x4(vertices[a]) + offset);
                        selected.Add(toRoot.MultiplyPoint3x4(vertices[b]) + offset);
                        selected.Add(toRoot.MultiplyPoint3x4(vertices[c]) + offset);
                    }
                }
                if (selected.Count == 0) { Debug.LogError("No pickup stop surfaces found."); return; }
                var result = new Mesh { name = filter.sharedMesh.name };
                result.SetVertices(selected); result.SetTriangles(Enumerable.Range(0, selected.Count).ToArray(), 0); result.RecalculateNormals(); result.RecalculateBounds();
                var asset = filter.sharedMesh; EditorUtility.CopySerialized(result, asset); UnityEngine.Object.DestroyImmediate(result);
                EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset);
                Debug.Log($"[Lamp masks] Pickup stop lens updated: {selected.Count / 3} triangles.");
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
        }

        [MenuItem("Car Party/Cars/Build Imported Lamp Masks")]
        public static void Build()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty)
            { Debug.LogError("Open the saved VehicleShowcase scene before building lamp masks."); return; }
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Art/ImportedVehicles/AssetsvilleTown", "LampMasks");
            var glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/FxGlow.mat");
            if (!glow) { Debug.LogError("FxGlow is missing"); return; }
            int count = 0;
            foreach (var model in scene.GetRootGameObjects().Where(g => g.name.StartsWith("SK_veh_", StringComparison.Ordinal)))
            {
                var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
                if (!skin || !skin.sharedMesh) continue;
                var old = model.transform.Find("LampMasks");
                if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var component = model.GetComponent<ImportedLampTest>();
                if (component) UnityEngine.Object.DestroyImmediate(component);
                var mesh = new Mesh(); skin.BakeMesh(mesh);
                var vertices = mesh.vertices; var uv = mesh.uv;
                if (vertices.Length == 0 || uv.Length != vertices.Length) { UnityEngine.Object.DestroyImmediate(mesh); continue; }
                var rig = new GameObject("LampMasks"); rig.transform.SetParent(model.transform, false);
                var frontBones = skin.bones.Where(b => b && (b.name == "wheelFR" || b.name == "wheelFL")).ToArray();
                var rearBones = skin.bones.Where(b => b && (b.name == "wheelRR" || b.name == "wheelRL")).ToArray();
                Vector3 forward = Vector3.left;
                if (frontBones.Length > 0 && rearBones.Length > 0)
                {
                    var f = frontBones.Aggregate(Vector3.zero, (v, b) => v + b.position) / frontBones.Length;
                    var r = rearBones.Aggregate(Vector3.zero, (v, b) => v + b.position) / rearBones.Length;
                    var direction = Vector3.ProjectOnPlane(f - r, Vector3.up);
                    if (direction.sqrMagnitude > .001f) forward = direction.normalized;
                }
                var transformToRoot = model.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                var world = vertices.Select(v => skin.transform.TransformPoint(v)).ToArray();
                float min = world.Min(v => Vector3.Dot(v, forward)), max = world.Max(v => Vector3.Dot(v, forward));
                var selected = new[] { new List<Vector3>(), new List<Vector3>(), new List<Vector3>() };
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    if (sub >= skin.sharedMaterials.Length || !skin.sharedMaterials[sub] || skin.sharedMaterials[sub].name != "MI_ColorPalette") continue;
                    var triangles = mesh.GetTriangles(sub);
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                        Vector2 tex = (uv[a] + uv[b] + uv[c]) / 3f;
                        Vector3 center = (world[a] + world[b] + world[c]) / 3f;
                        float along = Vector3.Dot(center, forward);
                        Vector3 normal = Vector3.Cross(world[b] - world[a], world[c] - world[a]).normalized;
                        float facing = Vector3.Dot(normal, forward);
                        bool atFront = along > Mathf.Lerp(min, max, .8f) && facing > .3f;
                        // Include the side-facing portions where a rear lamp wraps around the body.
                        bool pickup = model.name == "SK_veh_Pickup_01";
                        bool atRear = along < Mathf.Lerp(min, max, .25f) && (pickup || facing < .2f);
                        int kind = -1;
                        if (atFront && tex.x > .755f && tex.x < .875f && tex.y > .57f && tex.y < .63f) kind = 0;
                        if (atRear && tex.x > .755f && tex.x < .815f && tex.y > .51f && tex.y < .56f) kind = 1;
                        // Palette coordinates are shared with unrelated details. Do not guess reverse lamps:
                        // their surfaces need model-specific identification before they can be switched on.
                        if (kind < 0) continue;
                        Vector3 offset = model.transform.InverseTransformVector(normal * (pickup && kind == 1 ? .012f : .003f));
                        selected[kind].Add(transformToRoot.MultiplyPoint3x4(vertices[a]) + offset);
                        selected[kind].Add(transformToRoot.MultiplyPoint3x4(vertices[b]) + offset);
                        selected[kind].Add(transformToRoot.MultiplyPoint3x4(vertices[c]) + offset);
                    }
                }
                UnityEngine.Object.DestroyImmediate(mesh);
                var lamps = new Renderer[3];
                for (int k = 0; k < 3; k++)
                {
                    // This model uses the original palette for brake emission; do not recreate its overlay.
                    if (selected[k].Count == 0 || (k == 1 && model.name == "SK_veh_Offroad_01")) continue;
                    string name = new[] { "Headlights", "BrakeLights", "ReverseLights" }[k];
                    var output = new Mesh { name = model.name + "_" + name };
                    output.SetVertices(selected[k]); output.SetTriangles(Enumerable.Range(0, selected[k].Count).ToArray(), 0); output.RecalculateNormals(); output.RecalculateBounds();
                    string assetPath = $"{Folder}/{output.name}.asset";
                    var prior = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                    if (prior) { EditorUtility.CopySerialized(output, prior); UnityEngine.Object.DestroyImmediate(output); output = prior; EditorUtility.SetDirty(output); }
                    else AssetDatabase.CreateAsset(output, assetPath);
                    var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(rig.transform, false);
                    go.GetComponent<MeshFilter>().sharedMesh = output;
                    var renderer = go.GetComponent<MeshRenderer>(); renderer.sharedMaterial = glow; renderer.enabled = false;
                    renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; lamps[k] = renderer;
                }
                var beams = new List<Light>();
                if (selected[0].Count > 0)
                {
                    Vector3 sideAxis = Vector3.Cross(Vector3.up, forward).normalized;
                    float middle = selected[0].Select(p => Vector3.Dot(model.transform.TransformPoint(p), sideAxis)).Average();
                    for (int side = 0; side < 2; side++)
                    {
                        var points = selected[0].Select(model.transform.TransformPoint)
                            .Where(p => (Vector3.Dot(p, sideAxis) < middle) == (side == 0)).ToArray();
                        if (points.Length == 0) continue;
                        var position = points.Aggregate(Vector3.zero, (sum, p) => sum + p) / points.Length;
                        var holder = new GameObject("HeadlightBeam"); holder.transform.SetParent(rig.transform, false);
                        holder.transform.SetPositionAndRotation(position + forward * .04f, Quaternion.LookRotation((forward + Vector3.down * .05f).normalized));
                        var beam = holder.AddComponent<Light>(); beam.type = LightType.Spot; beam.color = new Color(1f, .92f, .8f);
                        beam.range = 32f; beam.spotAngle = 55f; beam.innerSpotAngle = 24f; beam.intensity = 12f; beam.shadows = LightShadows.Soft; beam.enabled = false;
                        beams.Add(beam);
                    }
                }
                var rearBeams = new List<Light>();
                if (selected[1].Count > 0)
                {
                    Vector3 sideAxis = Vector3.Cross(Vector3.up, forward).normalized;
                    Vector3 backward = -forward;
                    float middle = selected[1].Select(p => Vector3.Dot(model.transform.TransformPoint(p), sideAxis)).Average();
                    for (int side = 0; side < 2; side++)
                    {
                        var points = selected[1].Select(model.transform.TransformPoint)
                            .Where(p => (Vector3.Dot(p, sideAxis) < middle) == (side == 0)).ToArray();
                        if (points.Length == 0) continue;
                        var position = points.Aggregate(Vector3.zero, (sum, p) => sum + p) / points.Length;
                        var holder = new GameObject("BrakeBeam"); holder.transform.SetParent(rig.transform, false);
                        holder.transform.SetPositionAndRotation(position + backward * .02f, Quaternion.LookRotation((backward + Vector3.down * 0.7f).normalized));
                        var beam = holder.AddComponent<Light>(); beam.type = LightType.Spot; beam.color = new Color(1f, .05f, .02f);
                        beam.range = 2.2f; beam.spotAngle = 50f; beam.innerSpotAngle = 20f; beam.intensity = 1.4f; beam.shadows = LightShadows.None; beam.enabled = false;
                        rearBeams.Add(beam);
                    }
                }
                model.AddComponent<ImportedLampTest>().Configure(lamps[0], lamps[1], lamps[2], beams.ToArray(), rearBeams.ToArray());
                Debug.Log($"[Lamp masks] {model.name}: front={selected[0].Count/3}, brake={selected[1].Count/3}, reverse={selected[2].Count/3}");
                count++;
            }
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            FixPickupBrakeMask();
            Debug.Log($"[Lamp masks] Updated {count} showroom vehicles. H: headlights; hold B: brakes; hold R: reverse.");
        }
    }
}
