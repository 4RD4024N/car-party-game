using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Turns a model's "SteeringWheel" node with the front wheels (ArtSource/RealCars carparts.steering_wheel; the column stays put).
    /// The node is modelled in place, so pivot (bounds centre) and axis (thinnest direction, toward the driver) come from its mesh.
    /// </summary>
    public sealed class SteeringWheelVisual
    {
        public const string NodeName = "SteeringWheel";
        // degrees at the wheel per degree of road wheel
        const float Ratio = 12f;
        const float MaxTurn = 540f;

        readonly Transform node;
        readonly Vector3 restPosition, pivot, axis;
        readonly Quaternion restRotation;

        SteeringWheelVisual(Transform node, Vector3 pivot, Vector3 axis)
        {
            this.node = node;
            restPosition = node.localPosition;
            restRotation = node.localRotation;
            // parent space, so the turn is about a fixed line however the node rests
            this.pivot = restPosition + restRotation * pivot;
            this.axis = (restRotation * axis).normalized;
        }

        // car: its forward tells which way the driver sits
        public static SteeringWheelVisual Find(Transform body, Transform car)
        {
            var node = FindDeep(body, NodeName);
            if (!node || !node.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) return null;
            var mesh = filter.sharedMesh;
            Vector3 pivot = mesh.bounds.center;
            Vector3 axis = Thinnest(mesh);
            if (axis.sqrMagnitude < 0.5f) return null;
            // toward the driver: back along the car
            Vector3 world = node.TransformDirection(axis);
            if (Vector3.Dot(world, car.forward) > 0f) axis = -axis;
            return new SteeringWheelVisual(node, pivot, axis);
        }

        public void Apply(float steerAngle)
        {
            if (!node) return;
            // positive about the driver-facing axis is clockwise: steering right
            var turn = Quaternion.AngleAxis(Mathf.Clamp(steerAngle * Ratio, -MaxTurn, MaxTurn), axis);
            node.localRotation = turn * restRotation;
            node.localPosition = pivot + turn * (restPosition - pivot);
        }

        public void Reset()
        {
            if (!node) return;
            node.localRotation = restRotation;
            node.localPosition = restPosition;
        }

        // rim normal: least-spread direction of the vertices; unreadable meshes fall back on bounds
        static Vector3 Thinnest(Mesh mesh)
        {
            if (!mesh.isReadable)
            {
                var e = mesh.bounds.extents;
                float r = Mathf.Max(e.x, Mathf.Max(e.y, e.z));
                if (r < 1e-4f) return Vector3.zero;
                // wheel turned only about the car's X: normal lies in Y-Z
                return new Vector3(0f, Mathf.Clamp01(e.z / r), -Mathf.Clamp01(e.y / r)).normalized;
            }
            var vertices = mesh.vertices;
            if (vertices.Length < 8) return Vector3.zero;
            Vector3 mean = Vector3.zero;
            foreach (var v in vertices) mean += v;
            mean /= vertices.Length;
            float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            foreach (var p in vertices)
            {
                Vector3 d = p - mean;
                xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z;
                yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z;
            }
            // largest axis of (trace*I - C) is the smallest of C: power iteration
            float trace = xx + yy + zz;
            Vector3 row0 = new(trace - xx, -xy, -xz), row1 = new(-xy, trace - yy, -yz), row2 = new(-xz, -yz, trace - zz);
            Vector3 n = new Vector3(0.3f, 0.6f, -0.7f).normalized;
            for (int i = 0; i < 48; i++)
            {
                n = new Vector3(Vector3.Dot(row0, n), Vector3.Dot(row1, n), Vector3.Dot(row2, n));
                float length = n.magnitude;
                if (length < 1e-12f) return Vector3.zero;
                n /= length;
            }
            return n;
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
