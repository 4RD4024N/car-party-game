using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Stacks of tyres lying flat, for CarParty/Race Tyre: the mesh gives the outline (a belly to each tyre, the hole on top),
    /// the shader everything finer. What the shader reads:
    /// UV0.x whole part: the stack's number along the wall, fraction: round it (a far strip: across it, 0.5 its middle);
    /// UV0.y tyres up from the ground (a far strip's top: across its rows, in tyre radii).
    /// UV1.x 0..1: the top, share of the radius from its middle; Side, Strip, StripTop below.
    /// UV1.y paint: 0 bare, 1 red, 2 white, 3 yellow, Alternate bare and white in turn.
    /// </summary>
    public static class TyreStacks
    {
        public const float TyreHeight = 0.26f;
        public const int Alternate = 4;
        internal const float Side = -1f, Strip = -2f, StripTop = -3f;
        /// <summary>From one stack to the next and from one row to the next, in radii.</summary>
        internal const float Pitch = 1.95f, RowPitch = 1.8f;
        const float Pinch = 0.88f, Hole = 0.54f;

        /// <summary>One stack as seen near: every tyre bellied, the top one hollow.</summary>
        /// <param name="hidden">The way its sides are never seen from (another row stands there); zero: seen all round.</param>
        internal static void Near(MeshData m, Vector3 foot, float radius, float tyre, int tyres, int number, int paint, int sides,
            Vector3 hidden = default)
        {
            int rings = tyres * 2 + 1;
            int last = -1; // the panel before this one shares its edge
            for (int i = 0; i < sides; i++)
            {
                if (Vector3.Dot(Round(i, sides) + Round(i + 1, sides), hidden) > 0.9f)
                {
                    last = -1;
                    continue;
                }
                int left = last >= 0 ? last : Edge(i), right = Edge(i + 1);
                for (int ring = 0; ring < rings - 1; ring++) m.Quad(left + ring, left + ring + 1, right + ring + 1, right + ring);
                last = right;
            }

            int Edge(int i)
            {
                int at = m.vertices.Count;
                var n = Round(i, sides);
                for (int ring = 0; ring < rings; ring++)
                {
                    float y = ring * 0.5f;
                    m.Add(foot + n * (radius * (ring % 2 == 1 ? 1f : Pinch)) + Vector3.up * (y * tyre), n, Around(number, i, sides, y), new Vector2(Side, paint));
                }
                return at;
            }

            float top = tyres * tyre;
            int up = TopPaint(paint, tyres);
            Ring(m, foot + Vector3.up * top, radius * Pinch, radius * Hole, number, tyres - 0.5f, up, sides, 1f, Hole);
            // down the hole: a funnel from the ring's own edge, so nothing behind shows through
            Disc(m, foot + Vector3.up * top, radius * Hole, number, tyres - 0.5f, 0, sides, 0.45f, tyre * 0.8f);
        }

        /// <summary>One stack where only its top shows or from far off: a plain column, tyres and hole drawn by the shader.</summary>
        internal static void Plain(MeshData m, Vector3 foot, float radius, float tyre, int tyres, int number, int paint, int sides)
        {
            int first = m.vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                var n = Round(i, sides);
                m.Add(foot + n * radius, n, Around(number, i, sides, 0f), new Vector2(Side, paint));
                m.Add(foot + n * radius + Vector3.up * (tyres * tyre), n, Around(number, i, sides, tyres), new Vector2(Side, paint));
            }
            for (int i = 0; i < sides; i++) m.Quad(first + 2 * i, first + 2 * i + 1, first + 2 * i + 3, first + 2 * i + 2);
            Disc(m, foot + Vector3.up * (tyres * tyre), radius, number, tyres - 0.5f, TopPaint(paint, tyres), sides, 1f);
        }

        internal static int TopPaint(int paint, int tyres) => paint != Alternate ? paint : (tyres - 1) % 2 == 1 ? 2 : 0;

        static Vector3 Round(int i, int sides)
        {
            float a = i * Mathf.PI * 2f / sides;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }

        // a little inside the whole numbers, so rounding never hands an edge to the next stack
        static Vector2 Around(int number, int i, int sides, float y) => new(number + 0.01f + 0.98f * i / sides, y);

        static void Ring(MeshData m, Vector3 centre, float outer, float inner, int number, float y, int paint, int sides, float outerShare, float innerShare)
        {
            int first = m.vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                var n = Round(i, sides);
                m.Add(centre + n * outer, Vector3.up, Around(number, i, sides, y), new Vector2(outerShare, paint));
                m.Add(centre + n * inner, Vector3.up, Around(number, i, sides, y), new Vector2(innerShare, paint));
            }
            for (int i = 0; i < sides; i++) m.Quad(first + 2 * i, first + 2 * i + 1, first + 2 * i + 3, first + 2 * i + 2);
        }

        static void Disc(MeshData m, Vector3 centre, float radius, int number, float y, int paint, int sides, float share, float sunk = 0f)
        {
            int first = m.vertices.Count;
            m.Add(centre - Vector3.up * sunk, Vector3.up, new Vector2(number + 0.5f, y), new Vector2(0f, paint));
            for (int i = 0; i <= sides; i++)
                m.Add(centre + Round(i, sides) * radius, Vector3.up, Around(number, i, sides, y), new Vector2(share, paint));
            for (int i = 0; i < sides; i++) m.Tri(first, first + 1 + i, first + 2 + i);
        }

        /// <summary>
        /// The drift props' free-standing tyre barrier (four stacks of three between steel ties), as its model measures:
        /// submesh 0 the steel, 1 the feet, 2 the tyres. 13 thousand triangles of modelled rubber stood here before.
        /// </summary>
        public static Mesh Barrier(string name, bool far)
        {
            const int stacks = 4, tyres = 3;
            const float tyre = 0.208f, radius = 0.355f, pitch = 0.69f;
            var m = new MeshData();
            m.Submesh(0);
            foreach (float x in new[] { -1.25f, 1.25f }) m.Box(new Vector3(x, 0f, 0f), Vector3.right, Vector3.forward, new Vector3(0.06f, 0.72f, 0.76f));
            foreach (float y in new[] { 0.155f, 0.525f }) m.Box(new Vector3(0.02f, y, 0.36f), Vector3.right, Vector3.forward, new Vector3(2.65f, 0.05f, 0.05f), true);
            m.Submesh(1);
            foreach (float x in new[] { -1.25f, 1.25f }) m.Box(new Vector3(x, 0f, 0f), Vector3.right, Vector3.forward, new Vector3(0.3f, 0.07f, 0.95f));
            m.Submesh(2);
            for (int i = 0; i < stacks; i++)
            {
                var foot = new Vector3(1.05f - i * pitch, 0.01f, 0f);
                if (far) Plain(m, foot, radius, tyre, tyres, i, 0, 8);
                else Near(m, foot, radius, tyre, tyres, i, 0, 14);
            }
            return m.ToMesh(name);
        }
    }
}
