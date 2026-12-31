using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>A stunt road pushes a car only the way its faces look. Sliding along a mesh a body also catches on the edges between its triangles, as on a step
    /// that is not there: at speed such a contact, head-on out of a smooth rail, stops the car dead. Those are dropped before the solver sees them.</summary>
    public static class StuntContacts
    {
        // cosine between a contact's normal and its triangle's: real ones are near 1, false ones near 0
        const float LeastFacing = 0.5f;

        readonly struct Road
        {
            public readonly Collider collider;
            public readonly Vector3[] faces; // world normals, a triangle each
            public Road(Collider collider, Vector3[] faces) => (this.collider, this.faces) = (collider, faces);
        }

        // read on the physics threads: never changed, only replaced by a new one
        static volatile Dictionary<EntityId, Road> roads = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() => roads = new Dictionary<EntityId, Road>();

        /// <summary>A road that stays where it is; it is let go of once its collider is gone.</summary>
        public static void Add(MeshCollider collider)
        {
            var mesh = collider.sharedMesh;
            var points = mesh.vertices;
            var corners = mesh.triangles;
            var at = collider.transform;
            for (int i = 0; i < points.Length; i++) points[i] = at.TransformPoint(points[i]);
            var faces = new Vector3[corners.Length / 3];
            for (int i = 0; i < faces.Length; i++)
            {
                Vector3 a = points[corners[i * 3]];
                faces[i] = Vector3.Cross(points[corners[i * 3 + 1]] - a, points[corners[i * 3 + 2]] - a).normalized;
            }
            var next = new Dictionary<EntityId, Road>();
            foreach (var pair in roads)
                if (pair.Value.collider) next[pair.Key] = pair.Value;
            next[collider.GetEntityId()] = new Road(collider, faces);
            roads = next;
            collider.hasModifiableContacts = true;
            Physics.ContactModifyEvent -= DropFalse;
            Physics.ContactModifyEvent += DropFalse;
            Physics.ContactModifyEventCCD -= DropFalse;
            Physics.ContactModifyEventCCD += DropFalse;
        }

        static void DropFalse(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
        {
            var known = roads;
            for (int k = 0; k < pairs.Length; k++)
            {
                var pair = pairs[k];
                if (!known.TryGetValue(pair.otherColliderEntityId, out var road) && !known.TryGetValue(pair.colliderEntityId, out road)) continue;
                for (int i = 0; i < pair.contactCount; i++)
                {
                    uint face = pair.GetFaceIndex(i);
                    if (face < road.faces.Length && Mathf.Abs(Vector3.Dot(road.faces[face], pair.GetNormal(i))) < LeastFacing) pair.IgnoreContact(i);
                }
            }
        }
    }
}
