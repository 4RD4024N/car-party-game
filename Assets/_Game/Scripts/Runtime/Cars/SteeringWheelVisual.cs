using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// The cabin's steering wheel, turned with the front wheels whatever the camera (seen through the windscreen from the
    /// chase camera too) and on every machine (a proxy's steer angle comes over the network). A realistic model's
    /// "SteeringWheel" node (ArtSource/RealCars carparts.steering_wheel: the rim, spokes and hub; the column stays put)
    /// is modelled in place under the body, so its pivot and axis are found from its mesh: the pivot is the rim's centre
    /// (its bounds' centre), the axis the rim's normal (the direction the mesh is thinnest in), pointing at the driver.
    /// A model without the node has nothing to turn.
    /// </summary>
    public sealed class SteeringWheelVisual
    {
        public const string NodeName = "SteeringWheel";
        /// <summary>Degrees of the wheel in the hands per degree of the road wheels (a car's steering ratio).</summary>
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
            // In the node's parent's space, so the turn is applied about a fixed line however the node rests.
            this.pivot = restPosition + restRotation * pivot;
            this.axis = (restRotation * axis).normalized;
        }

        /// <summary>The steering wheel in <paramref name="body"/>, or null when the model has none.</summary>
        /// <param name="car">The car's root: its forward tells which way the driver sits.</param>
        public static SteeringWheelVisual Find(Transform body, Transform car)
        {
            var node = FindDeep(body, NodeName);
            if (!node || !node.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) return null;
            var mesh = filter.sharedMesh;
            Vector3 pivot = mesh.bounds.center;
            Vector3 axis = Thinnest(mesh);
            if (axis.sqrMagnitude < 0.5f) return null;
            // Toward the driver: back along the car (the column runs forward from the wheel).
            Vector3 world = node.TransformDirection(axis);
            if (Vector3.Dot(world, car.forward) > 0f) axis = -axis;
            return new SteeringWheelVisual(node, pivot, axis);
        }

        /// <summary>Turns it for the road wheels at <paramref name="steerAngle"/> degrees (right positive).</summary>
        public void Apply(float steerAngle)
        {
            if (!node) return;
            // Positive about an axis pointing at the driver is clockwise as the driver sees it: steering right.
            var turn = Quaternion.AngleAxis(Mathf.Clamp(steerAngle * Ratio, -MaxTurn, MaxTurn), axis);
            node.localRotation = turn * restRotation;
            node.localPosition = pivot + turn * (restPosition - pivot);
        }

        /// <summary>Back to how the model has it (a body swapped out, the car parked).</summary>
        public void Reset()
        {
            if (!node) return;
            node.localRotation = restRotation;
            node.localPosition = restPosition;
        }

        // The rim's normal: the direction the vertices spread least in (the smallest axis of their covariance). An
        // unreadable mesh falls back on its bounds: the thinnest of them, tilted as the rim's outline shows.
        static Vector3 Thinnest(Mesh mesh)
        {
            if (!mesh.isReadable)
            {
                var e = mesh.bounds.extents;
                float r = Mathf.Max(e.x, Mathf.Max(e.y, e.z));
                if (r < 1e-4f) return Vector3.zero;
                // A wheel turned only about the car's X: its normal lies in Y-Z, cos/sin from the outline's height and depth.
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
            // The largest axis of (trace·I - C) is the smallest of C: power iteration from a start off every axis.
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
