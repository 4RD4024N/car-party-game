using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Turns a model's SteeringWheel node with the front wheels; pivot and axis come from its mesh</summary>
    public sealed class SteeringWheelVisual
    {
        public const string NodeName = "SteeringWheel";
        // degrees at the wheel per degree of road wheel
        const float Ratio = 12f;
        const float MaxTurn = 540f;

        readonly Transform node;
        readonly Vector3 restPosition, pivot, axis;
        readonly Quaternion restRotation;

        SteeringWheelVisual(Transform node, Vector3 pivot, Vector3 axis, float spokeTurn)
        {
            this.node = node;
            // parent space, so the turn is about a fixed line however the node rests
            this.pivot = node.localPosition + node.localRotation * pivot;
            this.axis = (node.localRotation * axis).normalized;
            // rest with the spokes the right way up (models whose spokes were built a quarter turn round)
            var fix = Quaternion.AngleAxis(spokeTurn, this.axis);
            restRotation = fix * node.localRotation;
            restPosition = this.pivot + fix * (node.localPosition - this.pivot);
            node.localRotation = restRotation;
            node.localPosition = restPosition;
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
            return new SteeringWheelVisual(node, pivot, axis, SpokeTurn(mesh, node, car, pivot, axis));
        }

        /// <summary>How far it is turned now (degrees, clockwise as the driver sees it).</summary>
        public float Turned { get; private set; }

        /// <summary>The rim in a car's own space: its middle, the way to the driver and its radius.</summary>
        public static bool Measure(Transform body, Transform car, out Vector3 centre, out Vector3 axis, out float radius)
        {
            centre = axis = Vector3.zero;
            radius = 0f;
            var wheel = Find(body, car);
            if (wheel == null) return false;
            var parent = wheel.node.parent;
            centre = car.InverseTransformPoint(parent.TransformPoint(wheel.pivot));
            axis = car.InverseTransformDirection(parent.TransformDirection(wheel.axis)).normalized;
            Vector3 size = wheel.node.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
            radius = Mathf.Max(size.x, size.y, size.z) * wheel.node.lossyScale.x / car.lossyScale.x;
            return true;
        }

        public void Apply(float steerAngle)
        {
            if (!node) return;
            Turned = Mathf.Clamp(steerAngle * Ratio, -MaxTurn, MaxTurn);
            // positive about the driver-facing axis is clockwise: steering right
            var turn = Quaternion.AngleAxis(Turned, axis);
            node.localRotation = turn * restRotation;
            node.localPosition = pivot + turn * (restPosition - pivot);
        }

        public void Reset()
        {
            if (!node) return;
            node.localRotation = restRotation;
            node.localPosition = restPosition;
        }

        // quarter turns (clockwise as the driver sees) that bring the spokes level, an odd spoke at the bottom: the spokes make
        // the rim's spread wider along them, and pull the mass toward the odd one. A wheel already right gets 0
        static float SpokeTurn(Mesh mesh, Transform node, Transform car, Vector3 pivot, Vector3 axis)
        {
            if (!mesh.isReadable) return 0f;
            Vector3 up = Vector3.ProjectOnPlane(node.InverseTransformDirection(car.up), axis).normalized;
            Vector3 right = Vector3.ProjectOnPlane(node.InverseTransformDirection(car.right), axis).normalized;
            if (up.sqrMagnitude < 0.5f || right.sqrMagnitude < 0.5f) return 0f;
            float xx = 0f, yy = 0f, mx = 0f, my = 0f, reach = 1e-4f;
            var vertices = mesh.vertices;
            foreach (var v in vertices)
            {
                Vector3 d = v - pivot;
                float x = Vector3.Dot(d, right), y = Vector3.Dot(d, up);
                xx += x * x; yy += y * y; mx += x; my += y;
                reach = Mathf.Max(reach, Mathf.Abs(x), Mathf.Abs(y));
            }
            int n = Mathf.Max(vertices.Length, 1);
            xx /= n; yy /= n; mx /= n; my /= n;
            float best = 0f, bestScore = float.MinValue;
            for (int k = 0; k < 4; k++)
            {
                float t = k * 90f * Mathf.Deg2Rad, sin = Mathf.Sin(t), cos = Mathf.Cos(t);
                bool swapped = (k & 1) == 1;
                float wide = swapped ? yy - xx : xx - yy;
                float mass = -mx * sin + my * cos;
                // level spokes first, then the mass low; a small margin keeps a level wheel where it is
                float score = wide / Mathf.Max(xx + yy, 1e-9f) - mass / reach - (k == 0 ? 0f : 0.01f);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = k * 90f;
                }
            }
            return best;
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
