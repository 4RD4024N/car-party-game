using System;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Where the driver's eyes are, in car space, read off the model: before the headrest of the seat behind the steering wheel, else in
    /// the helmet (formula), else over the left seat. False: the model has no cabin (the cockpit view takes the hood's spot).</summary>
    public static class DriverEye
    {
        const float AboveWheel = 0.30f, BehindWheel = 0.55f, UnderRoof = 0.12f, HeadBand = 0.12f, BeforeHeadrest = 0.16f;

        public static bool Find(Transform body, Transform car, out Vector3 eye)
        {
            eye = default;
            var wheel = Deep(body, SteeringWheelVisual.NodeName);
            if (wheel && wheel.TryGetComponent(out MeshFilter filter) && filter.sharedMesh)
            {
                Vector3 hub = LocalBounds(filter.sharedMesh.bounds, wheel, car).center;
                eye = hub + new Vector3(0f, AboveWheel, -BehindWheel);
                // the head rests before the driver's seat back: the top of the seat behind the wheel
                if (Material(body, car, "Seat", v => Mathf.Abs(v.x - hub.x) < 0.28f && v.z < hub.z - 0.2f && v.z > hub.z - 1.1f
                                                     && v.y > hub.y - 0.1f, out Bounds seat))
                {
                    float seatTop = seat.max.y;
                    if (Material(body, car, "Seat", v => Mathf.Abs(v.x - hub.x) < 0.28f && v.z < hub.z - 0.2f && v.z > hub.z - 1.1f
                                                         && v.y > seatTop - HeadBand, out Bounds head))
                        eye = new Vector3(hub.x, Mathf.Clamp(seatTop - 0.06f, hub.y + 0.18f, hub.y + 0.34f),
                            Mathf.Min(head.max.z + BeforeHeadrest, hub.z - 0.35f));
                }
            }
            else if (Material(body, car, "Helmet", null, out Bounds helmet))
                eye = helmet.center + new Vector3(0f, 0.02f, 0.04f);
            else if (Material(body, car, "Seat", v => v.x < 0f, out Bounds seat))
                eye = new Vector3(seat.center.x, seat.max.y - 0.04f, seat.min.z + 0.24f);
            else return false;
            if (GlassTop(body, car, out float top)) eye.y = Mathf.Min(eye.y, top - UnderRoof);
            return true;
        }

        // the vertices drawn with a material whose name holds 'key', in car space
        static bool Material(Transform body, Transform car, string key, Func<Vector3, bool> keep, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || !filter.TryGetComponent(out MeshRenderer renderer)) continue;
                var materials = renderer.sharedMaterials;
                Vector3[] vertices = null;
                for (int sub = 0; sub < materials.Length && sub < mesh.subMeshCount; sub++)
                {
                    if (!materials[sub] || materials[sub].name.IndexOf(key, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    vertices ??= mesh.vertices;
                    foreach (int index in mesh.GetIndices(sub))
                    {
                        Vector3 v = car.InverseTransformPoint(filter.transform.TransformPoint(vertices[index]));
                        if (keep != null && !keep(v)) continue;
                        if (!any) { bounds = new Bounds(v, Vector3.zero); any = true; }
                        else bounds.Encapsulate(v);
                    }
                }
            }
            return any;
        }

        // top of the windows: the roof's underside, near enough
        static bool GlassTop(Transform body, Transform car, out float top)
        {
            top = float.MinValue;
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || filter.name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) < 0) continue;
                top = Mathf.Max(top, LocalBounds(filter.sharedMesh.bounds, filter.transform, car).max.y);
            }
            return top > float.MinValue;
        }

        static Bounds LocalBounds(Bounds meshBounds, Transform from, Transform car)
        {
            Vector3 min = meshBounds.min, max = meshBounds.max;
            var result = new Bounds(car.InverseTransformPoint(from.TransformPoint(min)), Vector3.zero);
            for (int i = 1; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                result.Encapsulate(car.InverseTransformPoint(from.TransformPoint(corner)));
            }
            return result;
        }

        static Transform Deep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = Deep(child, name);
                if (found) return found;
            }
            return null;
        }
    }
}
