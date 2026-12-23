using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A six-sided floor of regular hexagons, flat sides to ±X. Cells are numbered in rings from the middle (0), so a smaller floor is
    /// the start of a bigger one. "Across" is the odd number of cells through the middle, as a square floor's side.
    /// Cell shapes are in unit space: scaled by (flat, thickness, flat * <see cref="Along"/>) they are regular.
    /// </summary>
    public static class HexCells
    {
        /// <summary>Corner to corner over flat to flat</summary>
        public const float Along = 1.1547005f;
        const float RowStep = 0.8660254f;

        /// <summary>The unit cell's corners seen from above (x, z), going round</summary>
        public static readonly Vector2[] Corners = { new(0f, 0.5f), new(-0.5f, 0.25f), new(-0.5f, -0.25f), new(0f, -0.5f), new(0.5f, -0.25f), new(0.5f, 0.25f) };

        static readonly Vector2Int[] Ways = { new(1, 0), new(0, 1), new(-1, 1), new(-1, 0), new(0, -1), new(1, -1) };
        static readonly List<Vector2Int> cells = new();
        static readonly Dictionary<Vector2Int, int> numbers = new();

        public static int Count(int across)
        {
            int rings = across / 2;
            return 3 * rings * (rings + 1) + 1;
        }

        /// <summary>The floor's cells across for a count, or -1 when no hexagon has that many</summary>
        public static int AcrossFor(int count)
        {
            for (int across = 1; Count(across) <= count; across += 2)
                if (Count(across) == count) return across;
            return -1;
        }

        /// <summary>Axial (q, r) of a cell: r is its row</summary>
        public static Vector2Int Axial(int index)
        {
            while (cells.Count <= index) AddRing();
            return cells[index];
        }

        static void AddRing()
        {
            if (cells.Count == 0)
            {
                Add(Vector2Int.zero);
                return;
            }
            int ring = AcrossFor(cells.Count) / 2 + 1;
            var at = Ways[4] * ring;
            for (int side = 0; side < 6; side++)
                for (int step = 0; step < ring; step++)
                {
                    Add(at);
                    at += Ways[side];
                }
        }

        static void Add(Vector2Int cell)
        {
            numbers[cell] = cells.Count;
            cells.Add(cell);
        }

        /// <summary>Steps from the middle cell</summary>
        public static int RingOf(int index) => Length(Axial(index));

        public static int Distance(int a, int b) => Length(Axial(a) - Axial(b));

        static int Length(Vector2Int v) => Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.x + v.y));

        /// <summary>The cell's middle from the floor's, for cells this far apart</summary>
        public static Vector3 Middle(int index, float pitch)
        {
            var c = Axial(index);
            return new Vector3((c.x + c.y * 0.5f) * pitch, 0f, c.y * RowStep * pitch);
        }

        /// <summary>The cell under a point given from the floor's middle, or -1 past the edge</summary>
        public static int At(Vector3 local, float pitch, int across)
        {
            float r = local.z / (RowStep * pitch), q = local.x / pitch - r * 0.5f;
            float s = -q - r;
            int qi = Mathf.RoundToInt(q), ri = Mathf.RoundToInt(r), si = Mathf.RoundToInt(s);
            float dq = Mathf.Abs(qi - q), dr = Mathf.Abs(ri - r), ds = Mathf.Abs(si - s);
            if (dq > dr && dq > ds) qi = -ri - si;
            else if (dr > ds) ri = -qi - si;
            return Number(new Vector2Int(qi, ri), across);
        }

        static int Number(Vector2Int cell, int across)
        {
            if (Length(cell) > across / 2) return -1;
            while (cells.Count < Count(across)) AddRing();
            return numbers[cell];
        }

        /// <summary>The cells sharing a side with this one; fewer than six at the floor's edge</summary>
        public static int[] Beside(int index, int across)
        {
            var found = new List<int>(6);
            foreach (var way in Ways)
            {
                int n = Number(Axial(index) + way, across);
                if (n >= 0) found.Add(n);
            }
            return found.ToArray();
        }

        static readonly Dictionary<int, Mesh> slabs = new();
        static readonly Dictionary<int, Mesh> decks = new();

        /// <summary>The plain cell, for its collider; grown sideways by <paramref name="grow"/> (1.02: 2 %) to close the seam wheels fall into</summary>
        public static Mesh Slab(float grow = 1f)
        {
            int key = Mathf.RoundToInt(grow * 10000f);
            if (slabs.TryGetValue(key, out var kept) && kept) return kept;
            var build = new Faces();
            Prism(build, grow, 0.5f, grow, -0.5f);
            build.Fan(Ring(grow, 0.5f), Vector3.up);
            build.Fan(Ring(grow, -0.5f), Vector3.down);
            return slabs[key] = build.ToMesh("HexSlab");
        }

        /// <summary>Puts a cell's collider on: the hexagon out to the middle of its seams</summary>
        public static void Collide(GameObject cell, float flat, float pitch)
        {
            var collider = cell.AddComponent<MeshCollider>();
            // a hair over the neighbour's: a ray right on a shared side can miss both
            collider.sharedMesh = Slab((pitch + ArenaKit.SeamLap) / flat);
            collider.convex = true;
        }

        /// <summary>An armoured panel: one plate in the middle and six round it over a tray, slots between them; <paramref name="flat"/> m wide</summary>
        public static Mesh Deck(float flat)
        {
            int key = Mathf.RoundToInt(flat * 1000f);
            if (decks.TryGetValue(key, out var kept) && kept) return kept;
            var build = new Faces { Unit = new Vector3(1f / flat, 1f, 1f / (flat * Along)) };
            float half = flat * 0.5f, inner = half * DeckInner;
            // the tray, drawn in underneath
            build.Loft(Hexagon(half), DeckTray, Hexagon(half), 0f);
            build.Loft(Hexagon(half), 0f, Hexagon(half * 0.72f), -0.5f);
            build.Flat(Hexagon(half), DeckTray, Vector3.up);
            build.Flat(Hexagon(half * 0.72f), -0.5f, Vector3.down);
            Plate(build, Hexagon(inner - DeckSlot * 0.5f), Hexagon(inner - DeckSlot * 0.5f - DeckBevel));
            for (int k = 0; k < 6; k++)
                Plate(build, Sector(k, inner + DeckSlot * 0.5f, half - DeckRim, DeckSlot * 0.5f),
                    Sector(k, inner + DeckSlot * 0.5f + DeckBevel, half - DeckRim - DeckBevel, DeckSlot * 0.5f + DeckBevel));
            return decks[key] = build.ToMesh("HexDeck");
        }

        /// <summary>The deck's middle plate over the cell's half width, and its slots (m); the deck shader draws by the same numbers</summary>
        public const float DeckInner = 0.46f, DeckSlot = 0.11f, DeckRim = 0.05f;
        const float DeckBevel = 0.03f, DeckTray = 0.455f;

        static void Plate(Faces build, Vector2[] foot, Vector2[] top)
        {
            build.Loft(foot, 0.48f, foot, DeckTray);
            build.Loft(top, 0.5f, foot, 0.48f);
            build.Flat(top, 0.5f, Vector3.up);
        }

        // metres, flat sides this far from the middle
        static Vector2[] Hexagon(float half)
        {
            var ring = new Vector2[6];
            for (int i = 0; i < 6; i++) ring[i] = new Vector2(Corners[i].x, Corners[i].y * Along) * (half * 2f);
            return ring;
        }

        // the outer plate against side k: from one distance out to another, its slanted sides moved in
        static Vector2[] Sector(int k, float from, float to, float aside)
        {
            float a = k * Mathf.PI / 3f;
            var outward = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var along = new Vector2(-outward.y, outward.x);
            float w0 = from * 0.5773503f - aside * Along, w1 = to * 0.5773503f - aside * Along;
            return new[] { outward * from - along * w0, outward * to - along * w1, outward * to + along * w1, outward * from + along * w0 };
        }

        static Vector3[] Ring(float scale, float y)
        {
            var ring = new Vector3[6];
            for (int i = 0; i < 6; i++) ring[i] = new Vector3(Corners[i].x * scale, y, Corners[i].y * scale);
            return ring;
        }

        static void Prism(Faces build, float topScale, float topY, float footScale, float footY)
        {
            Vector3[] top = Ring(topScale, topY), foot = Ring(footScale, footY);
            for (int i = 0; i < 6; i++) build.Quad(top[i], top[(i + 1) % 6], foot[(i + 1) % 6], foot[i]);
        }

        // flat-shaded faces, each turned to look away from the middle axis or the way it is told
        sealed class Faces
        {
            public Vector3 Unit = Vector3.one;
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<int> triangles = new();

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 toward)
            {
                a = Vector3.Scale(a, Unit);
                b = Vector3.Scale(b, Unit);
                c = Vector3.Scale(c, Unit);
                var normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 1e-14f) return;
                if (Vector3.Dot(normal, toward) < 0f)
                {
                    (b, c) = (c, b);
                    normal = -normal;
                }
                normal.Normalize();
                foreach (var v in new[] { a, b, c })
                {
                    triangles.Add(vertices.Count);
                    vertices.Add(v);
                    normals.Add(normal);
                }
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3? from = null)
            {
                Vector3 away = (a + b + c + d) * 0.25f - (from ?? Vector3.zero);
                away.y = 0f;
                Triangle(a, b, c, away);
                Triangle(a, c, d, away);
            }

            public void Fan(Vector3[] ring, Vector3 toward)
            {
                for (int i = 1; i < ring.Length - 1; i++) Triangle(ring[0], ring[i], ring[i + 1], toward);
            }

            public void Flat(Vector2[] ring, float y, Vector3 toward)
            {
                var points = new Vector3[ring.Length];
                for (int i = 0; i < ring.Length; i++) points[i] = new Vector3(ring[i].x, y, ring[i].y);
                Fan(points, toward);
            }

            public void Loft(Vector2[] top, float topY, Vector2[] foot, float footY)
            {
                var middle = Vector2.zero;
                foreach (var p in foot) middle += p / foot.Length;
                for (int i = 0; i < top.Length; i++)
                {
                    int j = (i + 1) % top.Length;
                    Quad(new Vector3(top[i].x, topY, top[i].y), new Vector3(top[j].x, topY, top[j].y), new Vector3(foot[j].x, footY, foot[j].y),
                        new Vector3(foot[i].x, footY, foot[i].y), new Vector3(middle.x, 0f, middle.y));
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetTriangles(triangles, 0);
                mesh.SetUVs(0, new Vector2[vertices.Count]);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
