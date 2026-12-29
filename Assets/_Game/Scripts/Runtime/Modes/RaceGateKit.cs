using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Checkpoint arches, chequered line and grid boxes of a generated track (docs/ART_DIRECTION.md); looks only. Road paint is thin mesh, not decals: the race shaders take none</summary>
    public static class RaceGateKit
    {
        static readonly Color Navy = Hex(0x161E2E), White = Hex(0xF2F2ED);

        static readonly Color Steel = Hex(0x8A93A0), Concrete = Hex(0xBDB9AE);

        // of a gate over a two-lane road; wider ones are built heavier
        const float Clear = 6.4f, Crown = 0.35f, Corner = 2f;
        const float LegThick = 1.15f, BeamThick = 0.95f, LegDeep = 1.2f, BeamDeep = 0.85f;
        const float Recess = 0.08f, Bevel = 0.11f;
        const float PaintLift = 0.015f;

        /// <summary>
        /// A portal across the road at <paramref name="gate"/> (its forward is the way to drive), legs <paramref name="left"/> and
        /// <paramref name="right"/> metres from its middle; its opening is what counts as through (<see cref="GateOpening"/>). Returns the lit strip
        /// and crest, whose tint (_BaseColor) tells whose turn the gate is (none over the start, which is chequered).
        /// </summary>
        public static Renderer Arch(Transform gate, int index, float left, float right)
        {
            var look = RaceGateLook.Instance;
            bool start = index == 0;
            var frame = new Sketch();
            var lit = new Sketch();
            // insides of the legs
            float from = -left + 0.225f, to = right - 0.225f, wide = to - from, middle = (from + to) * 0.5f;
            float heavy = Mathf.Clamp(wide / 18f, 1f, 1.5f);
            float clear = Mathf.Min(Clear, Mathf.Max(4f, Headroom(gate, from, to) - Crown - 2f * heavy));

            float Foot(float x) => GroundAt(gate.TransformPoint(new Vector3(x, 0f, 0f)), gate.position.y) - gate.position.y - 0.5f;
            float footLeft = Foot(from - 0.3f), footRight = Foot(to + 0.3f);
            var path = new Path(from, to, footLeft, footRight, clear, Mathf.Min(Corner, wide * 0.25f), Crown);

            // how thick (away from the opening) and half how deep the frame is, by height: legs widen towards the foot
            float Slim(float y) => Mathf.Clamp01(y / (clear - Corner));
            float Thick(float y) => Mathf.Lerp(LegThick, start ? LegThick : BeamThick, Slim(y)) * heavy;
            float Deep(float y) => Mathf.Lerp(LegDeep, BeamDeep, Slim(y)) * 0.5f * heavy;
            float edge = start ? 0.13f : 0.22f;

            // the frame: bevelled, a white outer edge, a channel front and back that holds the light
            Vector2[] Body(float y)
            {
                float t = Thick(y), h = Deep(y), a = t * edge, b = t * (1f - edge), r = h - Recess;
                return new Vector2[]
                {
                    new(0f, h - Bevel), new(0f, -h + Bevel), new(Bevel, -h), new(a, -h), new(a, -r), new(b, -r), new(b, -h), new(t - Bevel, -h),
                    new(t, -h + Bevel), new(t, h - Bevel), new(t - Bevel, h), new(b, h), new(b, r), new(a, r), new(a, h), new(Bevel, h),
                };
            }
            var paints = new Color[16];
            for (int i = 0; i < paints.Length; i++) paints[i] = i is 7 or 8 or 9 ? White : Navy;
            // the channel's floor is the light's, or the chequers'
            frame.Sweep(path, 0f, path.Length, Body, paints, 0f, i => i != 4 && i != 12);

            float corner = path.SpringLeft, end = path.SpringRight;
            if (start)
            {
                float cell = Thick(clear) * (1f - 2f * edge) * 0.5f;
                int columns = Mathf.Max(2, Mathf.RoundToInt((end - corner) / cell)) | 1;
                float step = (end - corner) / columns;
                for (int c = 0; c < columns; c++)
                    for (int row = 0; row < 2; row++)
                    {
                        int half = row;
                        Vector2[] Cell(float y)
                        {
                            float t = Thick(y), r = Deep(y) - Recess, a = t * Mathf.Lerp(edge, 1f - edge, half * 0.5f), b = t * Mathf.Lerp(edge, 1f - edge, half * 0.5f + 0.5f);
                            return new Vector2[] { new(a, -r), new(b, -r), new(b, r), new(a, r) };
                        }
                        bool white = (c + row) % 2 == 0;
                        frame.Sweep(path, corner + c * step, corner + (c + 1) * step, Cell, new[] { white ? White : Navy, White, white ? White : Navy, White }, white ? 0.5f : 0f, i => i is 0 or 2);
                    }
            }
            Vector2[] Strip(float y)
            {
                float t = Thick(y), r = Deep(y) - Recess;
                return new Vector2[] { new(t * edge, -r), new(t * (1f - edge), -r), new(t * (1f - edge), r), new(t * edge, r) };
            }
            var white4 = new[] { White, White, White, White };
            if (start)
            {
                frame.Sweep(path, 0f, corner, Strip, white4, 0.5f, i => i is 0 or 2);
                frame.Sweep(path, end, path.Length, Strip, white4, 0.5f, i => i is 0 or 2);
            }
            else lit.Sweep(path, 0f, path.Length, Strip, white4, 1.5f, i => i is 0 or 2);

            // steel clasps where the parts meet
            void Clasp(float at, float broad)
            {
                Vector2[] Ring(float y)
                {
                    const float Out = 0.055f;
                    float t = Thick(y) + Out, h = Deep(y) + Out, c = Bevel + 0.02f;
                    return new Vector2[]
                    {
                        new(-Out, h - c), new(-Out, -h + c), new(c - Out, -h), new(t - c, -h), new(t, -h + c), new(t, h - c), new(t - c, h), new(c - Out, h),
                    };
                }
                var steel = new Color[8];
                System.Array.Fill(steel, Steel);
                frame.Sweep(path, at - broad * 0.5f, at + broad * 0.5f, Ring, steel, 0f, null, true);
            }
            foreach (float at in new[] { corner, end }) Clasp(at, 0.34f * heavy);
            float turned = path.TopLeft, back = path.TopRight;
            Clasp(turned, 0.22f * heavy);
            Clasp(back, 0.22f * heavy);
            int bays = Mathf.Max(1, Mathf.RoundToInt((back - turned) * 0.5f / 6f));
            for (int i = 1; i < bays; i++)
            {
                float along = (back - turned) * 0.5f * i / bays;
                Clasp(turned + along, 0.16f * heavy);
                Clasp(back - along, 0.16f * heavy);
            }

            // concrete footings
            foreach (int side in new[] { -1, 1 })
            {
                float foot = side < 0 ? footLeft : footRight, thick = LegThick * heavy, deep = LegDeep * heavy;
                var centre = new Vector3(side < 0 ? from - thick * 0.5f : to + thick * 0.5f, foot, 0f);
                frame.Block(centre, new Vector2(thick + 0.3f, deep + 0.5f), 1.15f, 0.16f, Concrete);
            }

            // the crest: a shield with two chevrons, on over the middle of the beam
            float beam = clear + Crown + Thick(clear) * 0.5f;
            foreach (int face in new[] { -1, 1 })
            {
                float z = face * (Deep(clear) + 0.1f);
                Vector3 At(float x, float y, float lift = 0f) => new(middle + x * heavy * -face, beam + (0.22f + y) * heavy, z + face * lift);
                Vector3 facing = Vector3.forward * face;
                frame.Plate(new[] { At(-1.35f, 0.72f), At(1.35f, 0.72f), At(1.62f, 0.2f), At(0.95f, -0.72f), At(-0.95f, -0.72f), At(-1.62f, 0.2f) }, facing, 0.3f, White);
                frame.Plate(new[] { At(-1.27f, 0.62f, 0.05f), At(1.27f, 0.62f, 0.05f), At(1.49f, 0.18f, 0.05f), At(0.89f, -0.62f, 0.05f), At(-0.89f, -0.62f, 0.05f), At(-1.49f, 0.18f, 0.05f) }, facing, 0.05f, Navy);
                var mark = start ? frame : lit;
                foreach (float low in new[] { -0.48f, -0.02f })
                    foreach (int hand in new[] { -1, 1 })
                        mark.Quad(At(0f, low + 0.26f, 0.07f), At(hand * 0.72f, low - 0.02f, 0.07f), At(hand * 0.72f, low + 0.24f, 0.07f), At(0f, low + 0.52f, 0.07f), facing, White, start ? 0.6f : 1.6f);
            }

            if (!gate.TryGetComponent<GateOpening>(out var opening)) opening = gate.gameObject.AddComponent<GateOpening>();
            opening.left = -from;
            opening.right = to;
            opening.top = clear + Crown;

            frame.Show("Frame", gate, look ? look.sign : null, ShadowCastingMode.On);
            return start ? null : lit.Show("Lit", gate, look ? look.sign : null, ShadowCastingMode.Off);
        }

        /// <summary>From the gate's height to what hangs over the road there (a tunnel's roof, a bridge).</summary>
        static float Headroom(Transform gate, float from, float to)
        {
            float room = 30f;
            foreach (float share in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
                if (Physics.Raycast(gate.TransformPoint(new Vector3(Mathf.Lerp(from, to, share), 2.5f, 0f)), Vector3.up, out var hit, room, ~0, QueryTriggerInteraction.Ignore) && !hit.rigidbody)
                    room = Mathf.Min(room, hit.distance + 2.5f);
            return room;
        }

        /// <summary>The inside line of a portal, from the left foot over the top to the right one, by its length.</summary>
        internal sealed class Path
        {
            readonly List<Vector2> points = new();
            readonly List<Vector2> outward = new();
            readonly List<float> lengths = new();
            public float Length => lengths[^1];
            /// <summary>Where the legs end and the corners begin, and where the corners end and the top begins.</summary>
            public readonly float SpringLeft, TopLeft, TopRight, SpringRight;
            public IReadOnlyList<float> Lengths => lengths;

            public Path(float left, float right, float footLeft, float footRight, float top, float round, float crown)
            {
                const int Turn = 8, Top = 12;
                points.Add(new Vector2(left, footLeft));
                for (int i = 0; i <= Turn; i++)
                {
                    float a = i / (float)Turn * Mathf.PI * 0.5f;
                    points.Add(new Vector2(left + round * (1f - Mathf.Cos(a)), top - round * (1f - Mathf.Sin(a))));
                }
                for (int i = 1; i < Top; i++)
                {
                    float x = i / (float)Top;
                    points.Add(new Vector2(Mathf.Lerp(left + round, right - round, x), top + crown * 4f * x * (1f - x)));
                }
                for (int i = Turn; i >= 0; i--)
                {
                    float a = i / (float)Turn * Mathf.PI * 0.5f;
                    points.Add(new Vector2(right - round * (1f - Mathf.Cos(a)), top - round * (1f - Mathf.Sin(a))));
                }
                points.Add(new Vector2(right, footRight));
                float length = 0f;
                for (int i = 0; i < points.Count; i++)
                {
                    if (i > 0) length += Vector2.Distance(points[i - 1], points[i]);
                    lengths.Add(length);
                    Vector2 along = i <= 1 ? Vector2.up : i >= points.Count - 2 ? Vector2.down : (points[i + 1] - points[i - 1]).normalized;
                    outward.Add(new Vector2(-along.y, along.x));
                }
                SpringLeft = lengths[1];
                TopLeft = lengths[1 + Turn];
                TopRight = lengths[points.Count - 2 - Turn];
                SpringRight = lengths[points.Count - 2];
            }

            public (Vector2 point, Vector2 outward) At(float length)
            {
                int i = 1;
                while (i < points.Count - 1 && lengths[i] < length) i++;
                float share = Mathf.InverseLerp(lengths[i - 1], lengths[i], length);
                return (Vector2.Lerp(points[i - 1], points[i], share), Vector2.Lerp(outward[i - 1], outward[i], share).normalized);
            }
        }

        static TextMesh Text(Transform gate, string name, Vector3 at, string words, float height, Color colour)
        {
            var look = RaceGateLook.Instance;
            if (!look || !look.font) return null;
            var go = new GameObject(name);
            go.transform.SetParent(gate, false);
            go.transform.localPosition = at;
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = look.font;
            mesh.fontSize = 120;
            // capital is about 0.7 of font size; ten units make a world unit
            mesh.characterSize = height / (12f * 0.7f);
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = colour.linear;
            mesh.text = words;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = look.text ? look.text : look.font.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return mesh;
        }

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
        public static TextMesh Word(Transform parent, string name, Vector3 at, Quaternion rotation, string words, float height, Color colour)
        {
            var turned = new GameObject(name).transform;
            turned.SetParent(parent, false);
            turned.SetLocalPositionAndRotation(at, rotation);
            return Text(turned, "Text", Vector3.zero, words, height, colour);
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

        // flat faces in vertex colours; alpha is the face's own light
        internal sealed class Sketch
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

            /// <summary>A section (away from the opening, depth) drawn along part of a portal's line; its size may change with the height.</summary>
            public void Sweep(Path path, float from, float to, System.Func<float, Vector2[]> section, Color[] paints, float glow, System.Predicate<int> only = null, bool capped = false)
            {
                var stops = new List<float> { from };
                foreach (float at in path.Lengths) if (at > from + 0.01f && at < to - 0.01f) stops.Add(at);
                stops.Add(to);
                Vector2[] last = null;
                Vector3[] lastRing = null;
                Vector2 lastOut = default;
                for (int s = 0; s < stops.Count; s++)
                {
                    var (point, outward) = path.At(stops[s]);
                    var now = section(point.y);
                    var ring = new Vector3[now.Length];
                    for (int i = 0; i < now.Length; i++) ring[i] = new Vector3(point.x + outward.x * now[i].x, point.y + outward.y * now[i].x, now[i].y);
                    for (int i = 0; last != null && i < now.Length; i++)
                    {
                        if (only != null && !only(i)) continue;
                        int k = (i + 1) % now.Length;
                        Vector2 along = (now[k] - now[i]).normalized;
                        // the section runs round with its outside on this hand
                        Vector2 off = new(along.y, -along.x);
                        Vector3 Normal(Vector2 o) => new(o.x * off.x, o.y * off.x, off.y);
                        Quad(lastRing[i], ring[i], ring[k], lastRing[k], Normal((outward + lastOut).normalized), paints[i], glow);
                        int head = normals.Count - 4;
                        normals[head] = normals[head + 3] = Normal(lastOut);
                        normals[head + 1] = normals[head + 2] = Normal(outward);
                    }
                    if (capped && (s == 0 || s == stops.Count - 1))
                    {
                        Vector3 along = new Vector3(outward.y, -outward.x, 0f) * (s == 0 ? -1f : 1f);
                        Fan(ring, along, paints[0]);
                    }
                    last = now;
                    lastRing = ring;
                    lastOut = outward;
                }
            }

            void Fan(Vector3[] rim, Vector3 normal, Color colour)
            {
                for (int i = 1; i + 1 < rim.Length; i += 2)
                    Quad(rim[0], rim[i], rim[i + 1], rim[Mathf.Min(i + 2, rim.Length - 1)], normal, colour, 0f);
            }

            /// <summary>A flat convex plate, its face at the given corners, so thick behind it.</summary>
            public void Plate(Vector3[] rim, Vector3 facing, float thick, Color colour)
            {
                Fan(rim, facing, colour);
                Vector3 middle = Vector3.zero;
                foreach (var corner in rim) middle += corner / rim.Length;
                for (int i = 0; i < rim.Length; i++)
                {
                    Vector3 a = rim[i], b = rim[(i + 1) % rim.Length], side = Vector3.Cross(b - a, facing).normalized;
                    if (Vector3.Dot(side, a - middle) < 0f) side = -side;
                    Quad(a, b, b - facing * thick, a - facing * thick, side, colour, 0f);
                }
            }

            /// <summary>An upright block on its foot, its top edge bevelled.</summary>
            public void Block(Vector3 foot, Vector2 size, float high, float bevel, Color colour)
            {
                float x = size.x * 0.5f, z = size.y * 0.5f;
                Vector3[] Ring(float y, float inset) => new[]
                {
                    foot + new Vector3(-x + inset, y, -z + inset), foot + new Vector3(x - inset, y, -z + inset), foot + new Vector3(x - inset, y, z - inset), foot + new Vector3(-x + inset, y, z - inset),
                };
                Vector3[] low = Ring(0f, 0f), rim = Ring(high - bevel, 0f), top = Ring(high, bevel);
                var ways = new[] { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
                for (int i = 0; i < 4; i++)
                {
                    int k = (i + 1) % 4;
                    Quad(low[i], low[k], rim[k], rim[i], ways[i], colour, 0f);
                    Quad(rim[i], rim[k], top[k], top[i], (ways[i] + Vector3.up).normalized, colour, 0f);
                }
                Quad(top[0], top[1], top[2], top[3], Vector3.up, colour, 0f);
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
