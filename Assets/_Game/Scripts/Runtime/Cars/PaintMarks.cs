using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Where a car's paint is marked: the last hits as a short list of spots (in the body's own unscaled space), which
    /// the paint shader (CarParty/Car Paint Damage) reads per pixel - so a mark sits exactly where the car was hit,
    /// however few vertices the model has. A spot is a point, or a line along the body for a scrape (a capsule), with
    /// a radius and a strength; depth along the push direction counts for little, so the mark stays on the panel as it
    /// dents in. Hits on the same spot add up (towards bare metal); with the list full the faintest spot gives way.
    /// Only from the replayed hits, in order: the same list on every machine.
    /// </summary>
    public sealed class PaintMarks
    {
        /// <summary>Spots kept (the shader's array size).</summary>
        public const int Max = 24;
        /// <summary>How much of the distance along the push direction counts (the rest is ignored: a dent keeps its mark).</summary>
        public const float DepthShare = 0.35f;

        // xyz: the spot; w: its radius (m).
        readonly Vector4[] spots = new Vector4[Max];
        // xyz: half the scrape's line along the body (zero: a point); w: strength (0: unused).
        readonly Vector4[] axes = new Vector4[Max];
        // xyz: the push direction (into the body), unit.
        readonly Vector4[] inward = new Vector4[Max];

        public int Count { get; private set; }
        public Vector4[] Spots => spots;
        public Vector4[] Axes => axes;
        public Vector4[] Inward => inward;

        public void Clear()
        {
            Count = 0;
            System.Array.Clear(spots, 0, Max);
            System.Array.Clear(axes, 0, Max);
            System.Array.Clear(inward, 0, Max);
        }

        /// <summary>
        /// A hit at <paramref name="point"/> pushing along <paramref name="into"/> (unit), marking within
        /// <paramref name="radius"/> m with <paramref name="strength"/> (0..1 at its middle); <paramref name="halfLine"/>
        /// draws it out along the body (a scrape). On a spot already marked it adds to that one.
        /// </summary>
        public void Add(Vector3 point, Vector3 into, Vector3 halfLine, float radius, float strength)
        {
            if (!(radius > 0f) || !(strength > 0f) || !float.IsFinite(point.x + point.y + point.z)) return;
            for (int i = 0; i < Count; i++)
            {
                float reach = 0.5f * Mathf.Max(radius, spots[i].w);
                if (((Vector3)spots[i] - point).sqrMagnitude > reach * reach || Vector3.Dot(inward[i], into) < 0.5f) continue;
                // The same spot again: deeper into the paint, as wide and as long as the bigger of the two.
                spots[i].w = Mathf.Max(spots[i].w, radius);
                Vector3 line = ((Vector3)axes[i]).sqrMagnitude >= halfLine.sqrMagnitude ? (Vector3)axes[i] : halfLine;
                axes[i] = new Vector4(line.x, line.y, line.z, Mathf.Min(1f, axes[i].w + strength * 0.6f));
                return;
            }
            int slot = Count;
            if (Count < Max) Count++;
            else
            {
                slot = 0;
                for (int i = 1; i < Max; i++)
                    if (axes[i].w < axes[slot].w) slot = i;
            }
            spots[slot] = new Vector4(point.x, point.y, point.z, radius);
            axes[slot] = new Vector4(halfLine.x, halfLine.y, halfLine.z, Mathf.Min(1f, strength));
            inward[slot] = into;
        }

        /// <summary>The scratch mask (0..1) at <paramref name="p"/>: what the shader works out per pixel.</summary>
        public float MaskAt(Vector3 p)
        {
            float total = 0f;
            for (int i = 0; i < Count; i++)
            {
                Vector3 q = p - (Vector3)spots[i];
                Vector3 into = inward[i];
                q -= into * (Vector3.Dot(q, into) * (1f - DepthShare));
                Vector3 line = axes[i];
                float along = line.sqrMagnitude > 1e-8f ? Mathf.Clamp(Vector3.Dot(q, line) / line.sqrMagnitude, -1f, 1f) : 0f;
                float d2 = (q - line * along).sqrMagnitude;
                float r = spots[i].w;
                total += axes[i].w * Mathf.Clamp01(1f - d2 / (r * r));
            }
            return Mathf.Clamp01(total);
        }
    }
}
