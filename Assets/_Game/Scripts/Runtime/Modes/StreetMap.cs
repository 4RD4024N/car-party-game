using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The streets of the map being played, for the HUD's minimap: put there by whatever built the city, gone with it.</summary>
    [DisallowMultipleComponent]
    public class StreetMap : MonoBehaviour
    {
        public struct Street
        {
            /// <summary>Along its middle, world x and z.</summary>
            public Vector2[] Line;
            /// <summary>Half its width (m).</summary>
            public float Half;
            public Rect Bounds;
        }

        public static StreetMap Active { get; private set; }

        readonly List<Street> streets = new();
        public IReadOnlyList<Street> Streets => streets;

        void OnEnable() => Active = this;

        void OnDisable()
        {
            if (Active == this) Active = null;
        }

        /// <summary>Adds a street by its middle line, in this object's own space.</summary>
        public void Add(IReadOnlyList<Vector2> line, float half)
        {
            if (line == null || line.Count < 2 || half <= 0f) return;
            var points = new Vector2[line.Count];
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 world = transform.TransformPoint(new Vector3(line[i].x, 0f, line[i].y));
                points[i] = new Vector2(world.x, world.z);
                min = Vector2.Min(min, points[i]);
                max = Vector2.Max(max, points[i]);
            }
            streets.Add(new Street { Line = points, Half = half, Bounds = Rect.MinMaxRect(min.x - half, min.y - half, max.x + half, max.y + half) });
        }
    }
}
