using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A party mode's map as it came out of its recipe (ArtSource/Maps/_build/Party*.py, docs/PARTY_MAPS.md): a prefab under Resources/PartyMaps
    /// with its floors, things, light and sky, the points the mode asks for by name and the parts it moves.
    /// </summary>
    public sealed class PartyMap : MonoBehaviour
    {
        [Serializable]
        public struct Point
        {
            public string name;
            public Vector3 at;
            public float yaw;
        }

        [Serializable]
        public struct Hub
        {
            public string name;
            public Transform at;
        }

        [SerializeField] Point[] points = Array.Empty<Point>();
        [SerializeField] Hub[] hubs = Array.Empty<Hub>();

        public void Configure(Point[] points, Hub[] hubs)
        {
            this.points = points;
            this.hubs = hubs;
        }

        /// <summary>The map put up at a place, or null (said aloud) when it was never built.</summary>
        public static PartyMap Load(string id, Transform parent, Vector3 at, float yaw = 0f)
        {
            var prefab = Resources.Load<PartyMap>("PartyMaps/" + id);
            if (!prefab)
            {
                Debug.LogError($"[PartyMap] {id} is missing: run ArtSource/Maps/_build/PartyMaps.py -- {id}, then Car Party > Maps > Party > Update");
                return null;
            }
            var map = Instantiate(prefab, at, Quaternion.Euler(0f, yaw, 0f), parent);
            map.name = id;
            return map;
        }

        /// <summary>Where the recipe put the points of one name, in its order.</summary>
        public IEnumerable<Pose> Points(string name) => points.Where(p => p.name == name)
            .Select(p => new Pose(transform.TransformPoint(p.at), transform.rotation * Quaternion.Euler(0f, p.yaw, 0f)));

        /// <summary>The points whose names begin so, in the recipe's order, as the map's own metres: a recipe may put numbers in a name.</summary>
        public IEnumerable<(string name, Vector3 at, float yaw)> Named(string prefix) =>
            points.Where(p => p.name.StartsWith(prefix, StringComparison.Ordinal)).Select(p => (p.name, p.at, p.yaw));

        static readonly RaycastHit[] Hits = new RaycastHit[8];

        /// <summary>One of this map's own floors is right under (or a little over) this place.</summary>
        public bool HasFloor(Vector3 world)
        {
            int count = Physics.RaycastNonAlloc(world + Vector3.up * 1.5f, Vector3.down, Hits, 6f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Hits[i].collider.transform.IsChildOf(transform) && Hits[i].collider.TryGetComponent<Surfaces.DriveSurfaceTag>(out _)) return true;
            return false;
        }

        /// <summary>A moving part by its name; null where the map has none.</summary>
        public Transform Moving(string name) => hubs.FirstOrDefault(h => h.name == name).at;
    }
}
