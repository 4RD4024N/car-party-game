using CarParty.Cars;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    // logs each car's cockpit view spot (DriverEye) in car space and what it sees straight up, ahead, down and to each side,
    // so a spot in the roof or outside the cabin shows without starting the game
    public static class DriverEyeAudit
    {
        [MenuItem("Car Party/Debug/Driver Eye Audit")]
        public static void Run()
        {
            bool backfaces = Physics.queriesHitBackfaces;
            // a ray from inside the cabin meets the shell's back
            Physics.queriesHitBackfaces = true;
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                var car = new GameObject("AuditCar");
                car.transform.position = new Vector3(0f, -500f - 20f * i, 0f);
                var body = Object.Instantiate(entry.model, car.transform).transform;
                body.localPosition = entry.localPosition;
                body.localRotation = entry.localRotation;
                body.localScale = Vector3.one * entry.scale;
                if (!DriverEye.Find(body, car.transform, out Vector3 eye))
                {
                    Debug.Log($"[DriverEye] {i} {entry.displayName}: no cabin, hood view");
                    Object.DestroyImmediate(car);
                    continue;
                }
                foreach (var filter in body.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh && filter.name.IndexOf("wheel", System.StringComparison.OrdinalIgnoreCase) < 0)
                        filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                Physics.SyncTransforms();
                Vector3 world = car.transform.TransformPoint(eye);
                string Ray(Vector3 localDir)
                {
                    Vector3 dir = car.transform.TransformDirection(localDir);
                    return Physics.Raycast(world, dir, out RaycastHit hit, 5f) ? $"{hit.distance:0.00}({hit.collider.name})" : "open";
                }
                Debug.Log($"[DriverEye] {i} {entry.displayName}: eye={eye:F2} up={Ray(Vector3.up)} ahead={Ray(Vector3.forward)} " +
                          $"down={Ray(Vector3.down)} left={Ray(Vector3.left)} right={Ray(Vector3.right)} back={Ray(Vector3.back)}");
                Object.DestroyImmediate(car);
            }
            Physics.queriesHitBackfaces = backfaces;
        }
    }
}
