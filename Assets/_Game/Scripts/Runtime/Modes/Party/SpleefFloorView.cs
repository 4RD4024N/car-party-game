using CarParty.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Local floor feedback. Collision follows replicated state; the falling slab is cosmetic only.</summary>
    public sealed class SpleefFloorView
    {
        const float FallDuration = 1.8f;
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int PulseId = Shader.PropertyToID("_Pulse");
        static readonly int PreviewId = Shader.PropertyToID("_Preview");
        static readonly int SeedId = Shader.PropertyToID("_Seed");
        readonly GameObject[] cells;
        readonly Collider[] colliders;
        readonly Transform[] panels;
        readonly Vector3[] positions;
        readonly byte[] states;
        readonly double[] fallingSince;
        readonly Renderer[] warnings;
        readonly Material warningMaterial;
        readonly Material[] materials;
        readonly Transform root;
        readonly MaterialPropertyBlock properties = new();
        double nextCrack, nextFall;
        readonly int[] rings;
        // the cell's outline seen from above, in cell fractions, going round; null: the square
        readonly Vector2[] outline;
        readonly bool hex;
        readonly Material[] pieceMaterials;

        // ringOf: each cell's closing ring from the edge in; pieces: material for broken pieces; corners: a six-sided cell's outline
        public SpleefFloorView(GameObject[] floor, int[] ringOf, Material[] pieces = null, Vector2[] corners = null)
        {
            cells = floor;
            rings = ringOf;
            hex = corners != null;
            outline = corners ?? Square;
            pieceMaterials = pieces;
            colliders = new Collider[floor.Length];
            panels = new Transform[floor.Length];
            positions = new Vector3[floor.Length];
            states = new byte[floor.Length];
            fallingSince = new double[floor.Length];
            warnings = new Renderer[floor.Length];
            materials = new Material[floor.Length];
            root = floor.Length > 0 ? floor[0].transform.parent : null;
            var shader = Resources.Load<Shader>("Shaders/SpleefWarning");
            if (shader)
            {
                warningMaterial = new Material(shader) { name = "Spleef warning overlay", hideFlags = HideFlags.DontSave };
                warningMaterial.SetFloat("_Hex", hex ? 1f : 0f);
            }
            for (int i = 0; i < floor.Length; i++)
            {
                colliders[i] = floor[i].GetComponent<Collider>();
                positions[i] = floor[i].transform.position;
                fallingSince[i] = double.NegativeInfinity;
                // art only: warning motion must never shake a collider
                var panel = new GameObject($"CellVisual_{i}").transform;
                panel.SetParent(floor[i].transform.parent, false);
                panel.position = positions[i];
                while (floor[i].transform.childCount > 0)
                    floor[i].transform.GetChild(0).SetParent(panel, true);
                var original = floor[i].GetComponent<Renderer>();
                if (original && original.enabled)
                {
                    var surface = new GameObject("PanelSurface");
                    surface.transform.SetParent(panel, false);
                    surface.transform.localScale = floor[i].transform.lossyScale;
                    surface.AddComponent<MeshFilter>().sharedMesh = floor[i].GetComponent<MeshFilter>().sharedMesh;
                    surface.AddComponent<MeshRenderer>().sharedMaterials = original.sharedMaterials;
                    original.enabled = false;
                }
                panels[i] = panel;
                var look = panel.GetComponentInChildren<Renderer>();
                // a modelled cell's renderer wears the palette sheet: its pieces take the cell's own colour instead
                var own = pieceMaterials != null && i < pieceMaterials.Length ? pieceMaterials[i] : null;
                materials[i] = own ? own : look ? look.sharedMaterial : null;
            }
        }

        public void Draw(PartyModeNet net, bool active, bool playing, Vector3 listener, int previewRing = -1)
        {
            double now = active ? net.ServerNow : Time.timeAsDouble;
            for (int i = 0; i < cells.Length; i++)
            {
                bool preview = previewRing >= 0 && rings[i] == previewRing;
                byte replicated = active ? net.Cell(i) : (byte)PartyModeNet.Solid;
                byte state = (byte)PartyModeNet.StateOf(replicated);
                bool changed = states[i] != state;
                var cell = cells[i];
                var panel = panels[i];
                if (state == PartyModeNet.Gone)
                {
                    if (colliders[i].enabled) colliders[i].enabled = false;
                    if (changed)
                    {
                        fallingSince[i] = playing && states[i] == PartyModeNet.Warning
                            ? System.Math.Min(now, net.CellDeadline(i)) : double.NegativeInfinity;
                        if (warnings[i]) warnings[i].gameObject.SetActive(false);
                        if (playing && now >= nextFall && Near(i, listener))
                        {
                            SoundBank.PlayAt(SoundBank.Crunch, positions[i], 0.35f);
                            nextFall = now + 0.12;
                        }
                    }
                    float age = (float)(now - fallingSince[i]);
                    if (cell.activeSelf) cell.SetActive(false);
                    if (panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                    if (changed && age < FallDuration) Shatter(i);
                    if (falls.TryGetValue(i, out var fall))
                    {
                        if (age >= FallDuration) Release(i);
                        else fall.Draw(Mathf.Max(0f, age));
                    }
                }
                else
                {
                    if (falls.ContainsKey(i)) Release(i);
                    if (changed || !panel.gameObject.activeSelf)
                        panel.SetPositionAndRotation(positions[i], Quaternion.identity);
                    if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
                    if (!cell.activeSelf) cell.SetActive(true);
                    if (!colliders[i].enabled) colliders[i].enabled = true;
                    if (state == PartyModeNet.Warning || preview)
                    {
                        EnsureWarning(i);
                        double left = state == PartyModeNet.Warning ? net.CellDeadline(i) - now : 3;
                        float progress = 1f - Mathf.Clamp01((float)left / 2f);
                        if (state == PartyModeNet.Warning)
                        {
                            float phase = (float)(now % 1000) * 29f + i * 2.4f;
                            float strength = Mathf.Lerp(0.025f, 0.09f, progress * progress);
                            panel.position = positions[i] + new Vector3(Mathf.Sin(phase) * strength,
                                -0.25f * progress * progress + Mathf.Sin(phase * 1.3f) * strength * 0.4f,
                                Mathf.Cos(phase * 0.83f) * strength);
                            panel.rotation = Quaternion.Euler(Mathf.Sin(phase * 0.7f) * (0.3f + progress), 0f,
                                Mathf.Cos(phase * 0.9f) * (0.3f + progress));
                        }
                        float pulse = 0.5f + 0.5f * Mathf.Sin((float)(now * (left < 1 ? 12 : 5)) + i * 0.7f);
                        if (warnings[i])
                        {
                            warnings[i].gameObject.SetActive(true);
                            properties.Clear();
                            properties.SetColor(ColorId, Color.Lerp(new Color(1f, 0.65f, 0.08f), new Color(1f, 0.16f, 0.05f), progress));
                            properties.SetFloat(ProgressId, progress);
                            properties.SetFloat(PreviewId, state == PartyModeNet.Solid ? 1f : 0f);
                            properties.SetFloat(PulseId, pulse);
                            properties.SetFloat(SeedId, i);
                            warnings[i].SetPropertyBlock(properties);
                        }
                        if (changed && state == PartyModeNet.Warning && playing && now >= nextCrack && Near(i, listener))
                        {
                            SoundBank.PlayAt(SoundBank.Clank, positions[i], 0.22f);
                            nextCrack = now + 0.18;
                        }
                    }
                    else if (warnings[i]) warnings[i].gameObject.SetActive(false);
                }
                states[i] = state;
            }
        }

        bool Near(int cell, Vector3 listener) => (positions[cell] - listener).sqrMagnitude < 32f * 32f;

        // ---- the break: the cell comes apart along the cracks its warning drew (SpleefWarning.shader, same numbers) ----

        const int Cracks = 5, Chips = 5;
        // the warning overlay covers this share of the cell; the shader's crack coordinates are on it
        const float OverlayShare = 0.9f;
        // gap cut round every plate, metres
        const float Seam = 0.07f;

        // a piece: a plate tips on its hinge (an outer one on the cell's edge, so its inner side drops first), then falls
        struct Piece
        {
            public Vector3 centre, hinge, hingeAxis, velocity, spin;
            public float tilt, delay, tipTime;
        }

        sealed class Fall
        {
            const float Gravity = 24f;
            public Vector3 origin;
            public Piece[] pieces;
            public Shard[] views;

            public void Draw(float age)
            {
                for (int k = 0; k < pieces.Length; k++)
                {
                    ref var p = ref pieces[k];
                    var view = views[k];
                    if (view == null || !view.transform) continue;
                    float tip = p.tipTime > 0f ? Mathf.Clamp01(age / p.tipTime) : 1f;
                    tip = tip * tip * (3f - 2f * tip);
                    var tilt = Quaternion.AngleAxis(p.tilt * tip, p.hingeAxis);
                    Vector3 at = origin + p.hinge + tilt * (p.centre - p.hinge);
                    float t = Mathf.Max(0f, age - p.delay);
                    at += p.velocity * t + 0.5f * Gravity * t * t * Vector3.down;
                    view.transform.SetPositionAndRotation(at, Quaternion.Euler(p.spin * t) * tilt);
                }
            }
        }

        sealed class Shard
        {
            public Transform transform;
            public MeshFilter filter;
            public MeshRenderer renderer;
            public Mesh own;
        }

        readonly System.Collections.Generic.Dictionary<int, Fall> falls = new();
        readonly System.Collections.Generic.Stack<Shard> pool = new();
        static Mesh chipMesh;

        // the shader's hash (SpleefWarning.shader Hash), in floats: frac arithmetic only, so it matches the GPU
        static float HashOf(float n)
        {
            n *= 0.1031f;
            n -= Mathf.Floor(n);
            n *= n + 33.33f;
            n *= n + n;
            return n - Mathf.Floor(n);
        }

        // the crack network on the cell, in cell fractions (-0.5..0.5 both ways): impact point, each crack's first, middle and outer point
        void Network(int seed, out Vector2 impact, Vector2[] first, Vector2[] middle, Vector2[] outer)
        {
            float s = seed * 7.31f;
            Vector2 c = new Vector2(0.38f, 0.38f) + new Vector2(HashOf(s), HashOf(s + 1.7f)) * 0.24f;
            float turn = HashOf(s + 3.1f) * 6.2832f;
            static Vector2 Cell(Vector2 uv) => (uv - new Vector2(0.5f, 0.5f)) * OverlayShare;
            impact = Cell(c);
            for (int i = 0; i < Cracks; i++)
            {
                float angle = turn + i * 6.2832f / Cracks + (HashOf(s + i * 5.3f) - 0.5f) * 0.8f;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var side = new Vector2(-dir.y, dir.x);
                first[i] = Cell(c + dir * 0.2f + side * (HashOf(s + i * 9.1f) - 0.5f) * 0.12f);
                middle[i] = Cell(c + dir * 0.42f + side * (HashOf(s + i * 11.7f) - 0.5f) * 0.16f);
                var far = Cell(c + dir * 0.75f + side * (HashOf(s + i * 13.9f) - 0.5f) * 0.2f);
                if (hex)
                {
                    first[i] = Inside(first[i]);
                    middle[i] = Inside(middle[i]);
                }
                outer[i] = ToEdge(middle[i], far - middle[i]);
            }
        }

        // from a point inside the square along a way, to where it leaves the square
        Vector2 ToEdge(Vector2 from, Vector2 way)
        {
            if (hex)
            {
                if (way.sqrMagnitude < 1e-6f) way = from.sqrMagnitude > 1e-6f ? from : Vector2.right;
                // first side the way crosses
                float reach = float.MaxValue;
                for (int i = 0; i < outline.Length; i++)
                {
                    Vector2 a = outline[i], side = outline[(i + 1) % outline.Length] - a;
                    var normal = new Vector2(side.y, -side.x);
                    float speed = Vector2.Dot(way, normal);
                    if (speed > 1e-6f) reach = Mathf.Min(reach, Vector2.Dot(a - from, normal) / speed);
                }
                return from + way * Mathf.Max(0f, reach);
            }
            from = new Vector2(Mathf.Clamp(from.x, -0.49f, 0.49f), Mathf.Clamp(from.y, -0.49f, 0.49f));
            if (way.sqrMagnitude < 1e-6f) way = from.sqrMagnitude > 1e-6f ? from : Vector2.right;
            float t = float.MaxValue;
            if (way.x > 1e-5f) t = Mathf.Min(t, (0.5f - from.x) / way.x);
            if (way.x < -1e-5f) t = Mathf.Min(t, (-0.5f - from.x) / way.x);
            if (way.y > 1e-5f) t = Mathf.Min(t, (0.5f - from.y) / way.y);
            if (way.y < -1e-5f) t = Mathf.Min(t, (-0.5f - from.y) / way.y);
            return from + way * t;
        }

        // drawn in towards the middle until it is well inside the six sides
        static Vector2 Inside(Vector2 p)
        {
            float d = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.x) * 0.5f + Mathf.Abs(p.y));
            return d > 0.46f ? p * (0.46f / d) : p;
        }

        static float AngleAround(Vector2 centre, Vector2 p) => Mathf.Atan2(p.y - centre.y, p.x - centre.x);

        static readonly Vector2[] Square = { new(0.5f, 0.5f), new(-0.5f, 0.5f), new(-0.5f, -0.5f), new(0.5f, -0.5f) };

        void Shatter(int index)
        {
            if (falls.ContainsKey(index)) Release(index);
            var random = new System.Random(index * 7919 + 17);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Vector3 size = cells[index].transform.lossyScale;
            float top = size.y * 0.5f;

            var first = new Vector2[Cracks];
            var middle = new Vector2[Cracks];
            var outer = new Vector2[Cracks];
            Network(index, out var impact, first, middle, outer);

            var plates = new System.Collections.Generic.List<System.Collections.Generic.List<Vector2>>();
            plates.Add(new System.Collections.Generic.List<Vector2>(first));
            for (int k = 0; k < Cracks; k++)
            {
                int n = (k + 1) % Cracks;
                var poly = new System.Collections.Generic.List<Vector2> { first[k], middle[k], outer[k] };
                // the cell's corners between the two cracks, going round the impact point
                float from = AngleAround(impact, outer[k]);
                float span = Mathf.Repeat(AngleAround(impact, outer[n]) - from, 6.2832f);
                var between = new System.Collections.Generic.List<(float, Vector2)>();
                foreach (var corner in outline)
                {
                    float a = Mathf.Repeat(AngleAround(impact, corner) - from, 6.2832f);
                    if (a > 0f && a < span) between.Add((a, corner));
                }
                between.Sort((x, y) => x.Item1.CompareTo(y.Item1));
                foreach (var (_, corner) in between) poly.Add(corner);
                poly.Add(outer[n]);
                poly.Add(middle[n]);
                poly.Add(first[n]);
                plates.Add(poly);
            }

            var pieces = new Piece[plates.Count + Chips];
            var fall = new Fall { origin = panels[index].position, pieces = pieces, views = new Shard[pieces.Length] };
            for (int k = 0; k < plates.Count; k++)
            {
                var shard = Take(own: true);
                Vector2 centre2 = BuildPlate(shard.own, plates[k], size);
                var centre = new Vector3(centre2.x * size.x, 0f, centre2.y * size.z);
                var piece = new Piece { centre = centre };
                if (k == 0)
                {
                    // the struck middle goes first, nearly flat
                    piece.hinge = centre;
                    piece.hingeAxis = Vector3.Cross(Vector3.up, new Vector3(R(-1f, 1f), 0f, R(-1f, 1f)).normalized + Vector3.forward * 0.01f).normalized;
                    piece.tilt = R(6f, 14f);
                    piece.tipTime = 0.12f;
                    piece.delay = 0.05f;
                    piece.velocity = Vector3.down * R(0.5f, 1.2f);
                    piece.spin = new Vector3(R(-25f, 25f), R(-15f, 15f), R(-25f, 25f));
                }
                else
                {
                    // an outer plate hangs on the cell's edge for a moment, its inner side dropping, then lets go
                    var away = new Vector3(centre2.x - impact.x, 0f, centre2.y - impact.y);
                    away = away.sqrMagnitude > 1e-5f ? away.normalized : Vector3.forward;
                    var edge2 = (outer[k - 1] + outer[k % Cracks]) * 0.5f;
                    piece.hinge = new Vector3(edge2.x * size.x, top, edge2.y * size.z);
                    piece.hingeAxis = Vector3.Cross(away, Vector3.up).normalized;
                    piece.tilt = R(28f, 46f);
                    piece.tipTime = R(0.3f, 0.42f);
                    piece.delay = piece.tipTime * R(0.75f, 0.95f) + (k - 1) * 0.035f;
                    piece.velocity = away * R(0.2f, 0.7f) + Vector3.down * R(0.3f, 0.8f);
                    piece.spin = new Vector3(R(-45f, 45f), R(-20f, 20f), R(-45f, 45f));
                }
                pieces[k] = piece;
                Dress(shard, index, shadows: true);
                fall.views[k] = shard;
            }
            for (int k = plates.Count; k < pieces.Length; k++)
            {
                // small chips knocked off along the cracks
                int crack = random.Next(Cracks);
                var at2 = Vector2.Lerp(first[crack], middle[crack], R(0f, 1f));
                var dir = new Vector3(at2.x - impact.x, 0f, at2.y - impact.y);
                dir = dir.sqrMagnitude > 1e-5f ? dir.normalized : Vector3.forward;
                var shard = Take(own: false);
                if (!chipMesh) chipMesh = BuildChip();
                shard.filter.sharedMesh = chipMesh;
                float s = R(0.28f, 0.5f);
                shard.transform.localScale = new Vector3(s, s * R(0.6f, 0.9f), s * R(0.8f, 1.1f));
                pieces[k] = new Piece
                {
                    centre = new Vector3(at2.x * size.x, top - 0.1f, at2.y * size.z),
                    hinge = Vector3.zero,
                    hingeAxis = Vector3.up,
                    velocity = dir * R(0.8f, 2f) + Vector3.up * R(1.2f, 2.6f),
                    spin = new Vector3(R(-160f, 160f), R(-90f, 90f), R(-160f, 160f)),
                    delay = R(0f, 0.08f),
                };
                Dress(shard, index, shadows: false);
                fall.views[k] = shard;
            }
            fall.Draw(0f);
            falls[index] = fall;
        }

        void Dress(Shard shard, int index, bool shadows)
        {
            if (materials[index]) shard.renderer.sharedMaterial = materials[index];
            shard.renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        // a flat-shaded slab of the plate's outline (cell fractions), the cell's thickness, a seam cut round it; mesh about its
        // own middle, which it returns (cell fractions)
        static Vector2 BuildPlate(Mesh mesh, System.Collections.Generic.List<Vector2> outline, Vector3 size)
        {
            var c = Vector2.zero;
            foreach (var p in outline) c += p;
            c /= outline.Count;
            int n = outline.Count;
            var ring = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3((outline[i].x - c.x) * size.x, 0f, (outline[i].y - c.y) * size.z);
                float r = p.magnitude;
                if (r > Seam) p *= (r - Seam * 0.5f) / r;
                ring[i] = p;
            }
            float h = size.y * 0.5f;
            var verts = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 d, Vector3 normal)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, d - a), normal) < 0f) (b, d) = (d, b);
                int o = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(d);
                normals.Add(normal); normals.Add(normal); normals.Add(normal);
                tris.Add(o); tris.Add(o + 1); tris.Add(o + 2);
            }
            Vector3 up = Vector3.up * h;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % n];
                Tri(up, a + up, b + up, Vector3.up);
                Tri(-up, a - up, b - up, Vector3.down);
                var side = Vector3.Cross(b - a, Vector3.up).normalized;
                if (Vector3.Dot(side, (a + b) * 0.5f) < 0f) side = -side;
                Tri(a + up, b + up, b - up, side);
                Tri(a + up, b - up, a - up, side);
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return c;
        }

        // a small rough chunk: a squashed, uneven octahedron, flat faces
        static Mesh BuildChip()
        {
            var p = new[]
            {
                new Vector3(0.5f, 0.05f, 0.1f), new Vector3(-0.45f, -0.05f, -0.05f), new Vector3(0.05f, 0.5f, 0.05f),
                new Vector3(-0.1f, -0.45f, 0.1f), new Vector3(0.1f, 0f, 0.5f), new Vector3(0f, 0.1f, -0.45f),
            };
            int[][] faces = { new[] { 0, 2, 4 }, new[] { 4, 2, 1 }, new[] { 1, 2, 5 }, new[] { 5, 2, 0 }, new[] { 0, 4, 3 }, new[] { 4, 1, 3 }, new[] { 1, 5, 3 }, new[] { 5, 0, 3 } };
            var verts = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            foreach (var f in faces)
            {
                Vector3 a = p[f[0]], b = p[f[1]], c = p[f[2]];
                var normal = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(normal, a + b + c) < 0f)
                {
                    (b, c) = (c, b);
                    normal = -normal;
                }
                int o = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                normals.Add(normal); normals.Add(normal); normals.Add(normal);
                tris.Add(o); tris.Add(o + 1); tris.Add(o + 2);
            }
            var mesh = new Mesh { name = "SpleefChip", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        Shard Take(bool own)
        {
            Shard shard = null;
            while (pool.Count > 0 && shard == null)
            {
                var pooled = pool.Pop();
                if (pooled.transform) shard = pooled;
            }
            if (shard == null)
            {
                var go = new GameObject("CellShard");
                go.transform.SetParent(root, false);
                shard = new Shard { transform = go.transform, filter = go.AddComponent<MeshFilter>(), renderer = go.AddComponent<MeshRenderer>() };
            }
            shard.transform.gameObject.SetActive(true);
            shard.transform.localScale = Vector3.one;
            if (own)
            {
                if (!shard.own) shard.own = new Mesh { name = "SpleefPlate", hideFlags = HideFlags.DontSave };
                shard.filter.sharedMesh = shard.own;
            }
            return shard;
        }

        void Release(int index)
        {
            if (!falls.Remove(index, out var fall)) return;
            foreach (var shard in fall.views)
            {
                if (shard == null || !shard.transform) continue;
                shard.transform.gameObject.SetActive(false);
                pool.Push(shard);
            }
        }

        void EnsureWarning(int index)
        {
            if (warnings[index] || !warningMaterial) return;
            var overlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(overlay.GetComponent<Collider>());
            overlay.name = "CollapseWarning";
            overlay.transform.SetParent(panels[index], false);
            Vector3 size = cells[index].transform.lossyScale;
            overlay.transform.localPosition = new Vector3(0f, size.y * 0.5f + 0.015f, 0f);
            overlay.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            overlay.transform.localScale = new Vector3(size.x * 0.9f, size.z * 0.9f, 1f);
            warnings[index] = overlay.GetComponent<Renderer>();
            warnings[index].sharedMaterial = warningMaterial;
            warnings[index].shadowCastingMode = ShadowCastingMode.Off;
            warnings[index].receiveShadows = false;
        }

        public void Dispose()
        {
            if (warningMaterial) Object.Destroy(warningMaterial);
            foreach (var index in new System.Collections.Generic.List<int>(falls.Keys)) Release(index);
            foreach (var shard in pool)
            {
                if (shard.own) Object.Destroy(shard.own);
                if (shard.transform) Object.Destroy(shard.transform.gameObject);
            }
            pool.Clear();
        }
    }
}
