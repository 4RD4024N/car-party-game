using System.Reflection;
using CarParty.Cars;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    // logs each car's steering wheel as SteeringWheelVisual sees it: turn axis and pivot in car space, and which way the rim's
    // spokes lean at rest (a straight wheel's spokes are mirror-even about the car's centre line through the hub)
    public static class SteeringAudit
    {
        [MenuItem("Car Party/Debug/Steering Wheel Audit")]
        public static void Run()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
            var axisField = typeof(SteeringWheelVisual).GetField("axis", BindingFlags.NonPublic | BindingFlags.Instance);
            var pivotField = typeof(SteeringWheelVisual).GetField("pivot", BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                var car = new GameObject("AuditCar");
                var body = Object.Instantiate(entry.model, car.transform).transform;
                body.localPosition = entry.localPosition;
                body.localRotation = entry.localRotation;
                body.localScale = Vector3.one * entry.scale;
                var visual = SteeringWheelVisual.Find(body, car.transform);
                var node = FindDeep(body, SteeringWheelVisual.NodeName);
                if (visual == null)
                {
                    Debug.Log($"[SteeringAudit] {i} {entry.displayName}: {(node ? "node but no visual" : "no wheel")}");
                    Object.DestroyImmediate(car);
                    continue;
                }
                var parent = node.parent;
                Vector3 axis = car.transform.InverseTransformDirection(parent.TransformDirection((Vector3)axisField.GetValue(visual))).normalized;
                Vector3 hub = car.transform.InverseTransformPoint(parent.TransformPoint((Vector3)pivotField.GetValue(visual)));
                var mesh = node.GetComponent<MeshFilter>().sharedMesh;
                string lean = "unreadable";
                if (mesh.isReadable)
                {
                    // rim plane: right and up across the axis; spoke mass offset from the hub in it
                    Vector3 right = Vector3.Cross(Vector3.up, axis).normalized, up = Vector3.Cross(axis, right);
                    Vector3 sum = Vector3.zero;
                    var vertices = mesh.vertices;
                    foreach (var v in vertices) sum += car.transform.InverseTransformPoint(node.TransformPoint(v)) - hub;
                    sum /= vertices.Length;
                    float x = Vector3.Dot(sum, right), y = Vector3.Dot(sum, up);
                    lean = $"mass x={x:0.000} y={y:0.000} angle={Mathf.Atan2(x, -y) * Mathf.Rad2Deg:0}";
                    // spokes: vertices between the hub and the rim, by angle from straight down (clockwise seen by the driver)
                    float rim = 0f;
                    foreach (var v in vertices)
                    {
                        var d = car.transform.InverseTransformPoint(node.TransformPoint(v)) - hub;
                        rim = Mathf.Max(rim, new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, up)).magnitude);
                    }
                    var bins = new int[12];
                    foreach (var v in vertices)
                    {
                        var d = car.transform.InverseTransformPoint(node.TransformPoint(v)) - hub;
                        var q = new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, up));
                        if (q.magnitude < rim * 0.25f || q.magnitude > rim * 0.75f) continue;
                        float a = Mathf.Repeat(Mathf.Atan2(q.x, -q.y) * Mathf.Rad2Deg + 15f, 360f);
                        bins[(int)(a / 30f) % 12]++;
                    }
                    lean += " spokes[0=down,90=right]=" + string.Join(",", bins);
                }
                Debug.Log($"[SteeringAudit] {i} {entry.displayName}: axis={axis:F2} hub={hub:F2} verts={mesh.vertexCount} {lean} nodeRot={node.localRotation.eulerAngles:F0}");
                Object.DestroyImmediate(car);
            }
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindDeep(child, name);
                if (found) return found;
            }
            return null;
        }
    }
}
