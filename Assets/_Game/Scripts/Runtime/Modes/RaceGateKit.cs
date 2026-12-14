using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>
    /// Builds a generated race track's signs and start: checkpoint arches over the road, the chequered line and the grid boxes
    /// (look: docs/ART_DIRECTION.md). Looks only, nothing collides. Road paint is thin mesh laid on the road's own height, not decal
    /// projectors: the race shaders take no decals, and this costs two draws.
    /// </summary>
    public static class RaceGateKit
    {
        static readonly Color Navy = Hex(0x161E2E), White = Hex(0xF2F2ED);

        const float BeamFoot = 5.3f, BeamTop = 6.4f, Post = 0.45f;
        const float PaintLift = 0.015f;

        // ---------------------------------------------------------------- arches

        /// <summary>
        /// An arch across the road at <paramref name="gate"/> (its forward is the way to drive), legs <paramref name="left"/> and
        /// <paramref name="right"/> metres from its middle. Returns the lit face, whose tint (_BaseColor) tells whose turn the gate is (none over the start).
        /// </summary>
        public static Renderer Arch(Transform gate, int index, float left, float right)
        {
            var look = RaceGateLook.Instance;
            bool start = index == 0;
            var frame = new Sketch();
            var lit = new Sketch();
            float from = -left, to = right, middle = (from + to) * 0.5f;

            foreach (float x in new[] { from, to })
            {
                float foot = GroundAt(gate.TransformPoint(new Vector3(x, 0f, 0f)), gate.position.y) - gate.position.y - 0.5f;
                frame.Box(new Vector3(x, (foot + BeamTop) * 0.5f, 0f), new Vector3(Post, BeamTop - foot, Post), Navy);
            }

            float beamMiddle = (BeamFoot + BeamTop) * 0.5f, high = BeamTop - BeamFoot, wide = to - from - Post;
            frame.Box(new Vector3(middle, beamMiddle, 0f), new Vector3(wide, high, 0.3f), Navy);

            // one plain band: chequers over the start, a single lit colour over the others
            const float Face = -0.17f;
            if (start)
            {
                const int Rows = 2;
                float cell = high / Rows;
                int columns = Mathf.Max(2, Mathf.RoundToInt(wide / cell));
                float step = wide / columns;
                for (int c = 0; c < columns; c++)
                    for (int r = 0; r < Rows; r++)
                        if ((c + r) % 2 == 0)
                            frame.Face(new Vector3(middle - wide * 0.5f + (c + 0.5f) * step, beamMiddle + (r - 0.5f) * cell, Face), step, cell, White, 0.5f);
            }
            else lit.Face(new Vector3(middle, beamMiddle, Face), wide, high, White, 1f);

            frame.Show("Frame", gate, look ? look.sign : null, ShadowCastingMode.On);
            if (start) return null;
            Text(gate, "Checkpoint", new Vector3(middle, beamMiddle, Face - 0.02f), "CHECKPOINT", 0.62f, Navy);
            return lit.Show("Lit", gate, look ? look.sign : null, ShadowCastingMode.Off);
        }

        static void Text(Transform gate, string name, Vector3 at, string words, float height, Color colour)
        {
            var look = RaceGateLook.Instance;
            if (!look || !look.font) return;
            var go = new GameObject(name);
            go.transform.SetParent(gate, false);
            go.transform.localPosition = at;
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = look.font;
            mesh.fontSize = 120;
            // a capital is about 0.7 of the font's size, ten units of which make one of the world's
            mesh.characterSize = height / (12f * 0.7f);
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = colour.linear; // the text shader takes it as it is
            mesh.text = words;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = look.text ? look.text : look.font.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------- start

        /// <summary>Painted on the road: a chequered line at the start gate, and a box for every place on the grid.</summary>
        public static void StartPaint(Transform root, Transform gate, float left, float right, IReadOnlyList<Transform> grid, bool onEarth = false)
        {
            var look = RaceGateLook.Instance;
            var paint = new Sketch();
            float lastY = gate.position.y;
            Vector3 OnRoad(Transform of, float x, float z)
            {
                Vector3 world = of.TransformPoint(new Vector3(x, 0f, z));
                world.y = GroundAt(world, lastY) + PaintLift;
                return root.InverseTransformPoint(world);
            }
            void Patch(Transform of, float x0, float x1, float z0, float z1, Color colour) =>
                paint.Quad(OnRoad(of, x0, z1), OnRoad(of, x1, z1), OnRoad(of, x1, z0), OnRoad(of, x0, z0), Vector3.up, colour, 0f);

            // nobody paints chequers on earth: one broad line of lime
            int Rows = onEarth ? 1 : 3;
            float wide = left + right, cell = wide / Mathf.Max(4, Mathf.RoundToInt(wide / 0.75f));
            for (int c = 0; c * cell < wide - 0.01f; c++)
                for (int r = 0; r < Rows; r++)
                    Patch(gate, -left + c * cell, -left + (c + 1) * cell, (r - Rows * 0.5f) * cell, (r - Rows * 0.5f + 1f) * cell, onEarth || (c + r) % 2 == 0 ? White : Navy);

            // a box's front line is just ahead of the bumper, its sides run back along the car
            const float Front = 2.9f, Half = 1.35f, Line = 0.2f, Side = 1.7f;
            foreach (var slot in grid)
            {
                if (!slot) continue;
                lastY = slot.position.y;
                Patch(slot, -Half, 0f, Front, Front + Line, White);
                Patch(slot, 0f, Half, Front, Front + Line, White);
                Patch(slot, -Half, -Half + Line, Front - Side, Front, White);
                Patch(slot, Half - Line, Half, Front - Side, Front, White);
            }
            paint.Show("StartPaint", root, look ? onEarth && look.lime ? look.lime : look.paint : null, ShadowCastingMode.Off);
        }

        /// <summary>Flat pieces of road paint (four corners each, in <paramref name="root"/>'s space), laid on the ground under them as the start's are.</summary>
        public static void RoadPaint(Transform root, string name, IReadOnlyList<(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour)> pieces)
        {
            var look = RaceGateLook.Instance;
            var paint = new Sketch();
            Vector3 OnGround(Vector3 local)
            {
                Vector3 world = root.TransformPoint(local);
                // the topmost ground, not the road's: its verge may run on under a slab
                if (Physics.Raycast(world + Vector3.up * 0.3f, Vector3.down, out var hit, 1f, ~0, QueryTriggerInteraction.Ignore)) world.y = hit.point.y;
                world.y += PaintLift;
                return root.InverseTransformPoint(world);
            }
            foreach (var (a, b, c, d, colour) in pieces) paint.Quad(OnGround(a), OnGround(b), OnGround(c), OnGround(d), Vector3.up, colour, 0f);
            paint.Show(name, root, look ? look.paint : null, ShadowCastingMode.Off);
        }

        /// <summary>A sign's word in the race's lettering, read from behind its back (looking along <paramref name="rotation"/>'s forward).</summary>
        public static void Word(Transform parent, string name, Vector3 at, Quaternion rotation, string words, float height, Color colour)
        {
            var turned = new GameObject(name).transform;
            turned.SetParent(parent, false);
            turned.SetLocalPositionAndRotation(at, rotation);
            Text(turned, "Text", Vector3.zero, words, height, colour);
        }

        static readonly RaycastHit[] Hits = new RaycastHit[24];

        /// <summary>The road's height under a point (what else is there if no road is), <paramref name="near"/> if nothing.</summary>
        static float GroundAt(Vector3 point, float near)
        {
            int count = Physics.RaycastNonAlloc(new Vector3(point.x, near + 3f, point.z), Vector3.down, Hits, 9f, ~0, QueryTriggerInteraction.Ignore);
            float road = float.NegativeInfinity, other = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].normal.y < 0.6f) continue;
                if (Hits[i].collider.name.StartsWith("Road", System.StringComparison.OrdinalIgnoreCase)) road = Mathf.Max(road, Hits[i].point.y);
                else if (!Hits[i].rigidbody) other = Mathf.Max(other, Hits[i].point.y);
            }
            return !float.IsNegativeInfinity(road) ? road : !float.IsNegativeInfinity(other) ? other : near;
        }

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        // ---------------------------------------------------------------- mesh

        // flat faces in vertex colours; alpha is the face's own light
        sealed class Sketch
        {
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<Color> colours = new();
            readonly List<int> triangles = new();

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color colour, float glow)
            {
                int head = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                var linear = colour.linear;
                linear.a = glow;
                for (int i = 0; i < 4; i++)
                {
                    normals.Add(normal);
                    colours.Add(linear);
                }
                bool clockwise = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f;
                triangles.AddRange(clockwise
                    ? new[] { head, head + 1, head + 2, head, head + 2, head + 3 }
                    : new[] { head, head + 2, head + 1, head, head + 3, head + 2 });
            }

            /// <summary>An upright face looking back at the drivers.</summary>
            public void Face(Vector3 at, float wide, float high, Color colour, float glow)
            {
                Vector3 x = new(wide * 0.5f, 0f, 0f), y = new(0f, high * 0.5f, 0f);
                Quad(at - x + y, at + x + y, at + x - y, at - x - y, Vector3.back, colour, glow);
            }

            public void Box(Vector3 at, Vector3 size, Color colour)
            {
                Vector3 h = size * 0.5f;
                foreach (var n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                {
                    Vector3 u = new Vector3(n.y, n.z, n.x), v = Vector3.Cross(n, u);
                    Vector3 o = at + Vector3.Scale(n, h), su = Vector3.Scale(u, h), sv = Vector3.Scale(v, h);
                    Quad(o - su - sv, o - su + sv, o + su + sv, o + su - sv, n, colour, 0f);
                }
            }

            public MeshRenderer Show(string name, Transform parent, Material material, ShadowCastingMode shadows)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetColors(colours);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = shadows;
                return renderer;
            }
        }
    }
}
