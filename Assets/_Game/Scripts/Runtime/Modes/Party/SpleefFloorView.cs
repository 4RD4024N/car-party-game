using CarParty.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Local floor feedback. Collision follows replicated state; the falling slab is cosmetic only.</summary>
    public sealed class SpleefFloorView
    {
        const float FallDuration = 1.8f;
        // A launcher's ring: its colour (nothing like the blue floor or the orange warning), how bright it glows
        // (HDR, for the bloom) and how much of the cell it covers.
        static readonly Color LauncherColor = new(1f, 0.5f, 0.95f);
        const float LauncherGlow = 2.5f;
        const float LauncherRingShare = 0.6f;
        const float LauncherHoleShare = 0.4f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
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
        readonly GameObject[] launchers; // the ring on a launcher cell, made when first needed
        readonly Renderer[] launcherRings;
        Material launcherMaterial;
        readonly Material[] materials;
        readonly Transform root;
        readonly MaterialPropertyBlock properties = new();
        double nextCrack, nextFall;
        readonly int ringCells;
        readonly Material pieceMaterial;

        // upperCells: how many of the cells are the (square) upper floor the closing rings are counted on; the others
        // (Kristal Magara's lower floor) only show what the replicated list says. pieces: the broken pieces' and the
        // launcher hole's material, when the cell's own (the palette) would not do on a plain cube.
        public SpleefFloorView(GameObject[] floor, int upperCells = -1, Material pieces = null)
        {
            cells = floor;
            ringCells = upperCells >= 0 ? upperCells : floor.Length;
            pieceMaterial = pieces;
            colliders = new Collider[floor.Length];
            panels = new Transform[floor.Length];
            positions = new Vector3[floor.Length];
            states = new byte[floor.Length];
            fallingSince = new double[floor.Length];
            warnings = new Renderer[floor.Length];
            launchers = new GameObject[floor.Length];
            launcherRings = new Renderer[floor.Length];
            materials = new Material[floor.Length];
            root = floor.Length > 0 ? floor[0].transform.parent : null;
            var shader = Resources.Load<Shader>("Shaders/SpleefWarning");
            if (shader) warningMaterial = new Material(shader) { name = "Spleef warning overlay", hideFlags = HideFlags.DontSave };
            for (int i = 0; i < floor.Length; i++)
            {
                colliders[i] = floor[i].GetComponent<Collider>();
                positions[i] = floor[i].transform.position;
                fallingSince[i] = double.NegativeInfinity;
                // Move only the art, in world-sized coordinates. Warning motion must never shake a car's collider.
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
                materials[i] = pieceMaterial ? pieceMaterial : look ? look.sharedMaterial : null;
            }
        }

        public void Draw(PartyModeNet net, bool active, bool playing, Vector3 listener, int previewRing = -1)
        {
            double now = active ? net.ServerNow : Time.timeAsDouble;
            int side = Mathf.RoundToInt(Mathf.Sqrt(ringCells));
            for (int i = 0; i < cells.Length; i++)
            {
                int x = i % side, z = i / side;
                bool preview = previewRing >= 0 && i < ringCells && Mathf.Min(Mathf.Min(x, z), Mathf.Min(side - 1 - x, side - 1 - z)) == previewRing;
                byte replicated = active ? net.Cell(i) : (byte)PartyModeNet.Solid;
                byte state = (byte)PartyModeNet.StateOf(replicated);
                bool launcher = active && SpleefMode.IsLauncher(replicated);
                bool changed = states[i] != state;
                var cell = cells[i];
                var panel = panels[i];
                if (state == PartyModeNet.Gone)
                {
                    // Disable collision first, independently of how long the visible slab takes to fall away.
                    if (colliders[i].enabled) colliders[i].enabled = false;
                    if (changed)
                    {
                        fallingSince[i] = playing && states[i] == PartyModeNet.Warning
                            ? System.Math.Min(now, net.CellDeadline(i)) : double.NegativeInfinity;
                        if (warnings[i]) warnings[i].gameObject.SetActive(false);
                        if (launchers[i]) launchers[i].SetActive(false);
                        if (playing && now >= nextFall && Near(i, listener))
                        {
                            SoundBank.PlayAt(SoundBank.Crunch, positions[i], 0.35f);
                            nextFall = now + 0.12;
                        }
                    }
                    float age = (float)(now - fallingSince[i]);
                    if (cell.activeSelf) cell.SetActive(false);
                    // The slab itself goes at once; its broken pieces take its place and fall apart.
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
                    DrawLauncher(i, launcher, now);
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
                            properties.SetFloat(SeedId, i % 4);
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

        // ================= Launchers =================

        // A launcher cell wears a glowing ring that breathes; a spent one (gone) or a plain cell wears none.
        void DrawLauncher(int index, bool launcher, double now)
        {
            if (!launcher)
            {
                if (launchers[index] && launchers[index].activeSelf) launchers[index].SetActive(false);
                return;
            }
            EnsureLauncher(index);
            if (!launchers[index]) return;
            if (!launchers[index].activeSelf) launchers[index].SetActive(true);
            float pulse = 0.5f + 0.5f * Mathf.Sin((float)(now % 1000 * 4) + index * 0.9f);
            var color = LauncherColor * (LauncherGlow * (0.6f + 0.4f * pulse));
            color.a = 0.9f;
            properties.Clear();
            properties.SetColor(BaseColorId, color);
            properties.SetColor(ColorId, color);
            launcherRings[index].SetPropertyBlock(properties);
        }

        // The ring: a glowing disc under a smaller disc in the cell's own colour, both riding the art panel (so they
        // shake with it) and casting no shadow. Two primitives a launcher; a 25x25 floor has about fifty.
        void EnsureLauncher(int index)
        {
            if (launchers[index]) return;
            if (!launcherMaterial)
            {
                launcherMaterial = ArenaKit.Glow(LauncherColor, LauncherGlow);
                launcherMaterial.name = "Spleef launcher ring";
                launcherMaterial.hideFlags = HideFlags.DontSave;
            }
            var holder = new GameObject($"Launcher_{index}");
            holder.transform.SetParent(panels[index], false);
            Vector3 size = cells[index].transform.lossyScale;
            Vector3 top = positions[index] + Vector3.up * size.y * 0.5f;
            var ring = ArenaKit.Cylinder(holder.transform, "LauncherRing", top + Vector3.up * 0.015f, size.x * LauncherRingShare, 0.03f, LauncherColor);
            var hole = ArenaKit.Cylinder(holder.transform, "LauncherHole", top + Vector3.up * 0.03f, size.x * LauncherHoleShare, 0.05f, LauncherColor);
            var ringLook = ring.GetComponent<Renderer>();
            var holeLook = hole.GetComponent<Renderer>();
            ringLook.sharedMaterial = launcherMaterial;
            if (materials[index]) holeLook.sharedMaterial = materials[index];
            foreach (var look in new[] { ringLook, holeLook })
            {
                look.shadowCastingMode = ShadowCastingMode.Off;
                look.receiveShadows = false;
            }
            launchers[index] = holder;
            launcherRings[index] = ringLook;
        }

        // ================= Breaking apart (cosmetic) =================

        // One broken piece: where it sits in the slab, how it goes, and when.
        struct Piece
        {
            public Vector3 offset, size, velocity, spin, hingeAxis;
            public float delay, hinge;
        }

        // A cell breaking apart: its pieces, and the transforms (from the pool) that show them.
        sealed class Fall
        {
            const float Gravity = 26f;
            public Vector3 origin;
            public Piece[] pieces;
            public Transform[] views;

            public void Draw(float age)
            {
                for (int k = 0; k < pieces.Length; k++)
                {
                    ref var p = ref pieces[k];
                    var view = views[k];
                    if (!view) continue;
                    // First the piece sags on its outer edge as the middle gives way, then it drops free and tumbles.
                    float sag = p.delay > 0f ? Mathf.Clamp01(age / p.delay) : 1f;
                    float t = Mathf.Max(0f, age - p.delay);
                    Vector3 at = origin + p.offset + Vector3.down * (0.08f * sag)
                        + p.velocity * t + 0.5f * Gravity * t * t * Vector3.down;
                    var turn = Quaternion.AngleAxis(p.hinge * sag * sag, p.hingeAxis) * Quaternion.Euler(p.spin * t);
                    view.SetPositionAndRotation(at, turn);
                }
            }
        }

        readonly System.Collections.Generic.Dictionary<int, Fall> falls = new();
        readonly System.Collections.Generic.Stack<Transform> pool = new();

        // The slab cracks into a 3x3 of uneven chunks (the middle first) and a few small bits flung off the break.
        void Shatter(int index)
        {
            if (falls.ContainsKey(index)) Release(index);
            var random = new System.Random(index * 7919 + 17);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Vector3 size = cells[index].transform.lossyScale;
            float[] xs = { -0.5f, -1f / 6f + R(-0.08f, 0.08f), 1f / 6f + R(-0.08f, 0.08f), 0.5f };
            float[] zs = { -0.5f, -1f / 6f + R(-0.08f, 0.08f), 1f / 6f + R(-0.08f, 0.08f), 0.5f };
            const int Bits = 4;
            var pieces = new Piece[9 + Bits];
            Vector2 crack = new(R(-0.1f, 0.1f), R(-0.1f, 0.1f));
            for (int a = 0; a < 3; a++)
                for (int b = 0; b < 3; b++)
                {
                    float cx = (xs[a] + xs[a + 1]) * 0.5f, cz = (zs[b] + zs[b + 1]) * 0.5f;
                    float h = size.y * R(0.7f, 1f);
                    var p = new Piece
                    {
                        offset = new Vector3(cx * size.x, (size.y - h) * 0.5f, cz * size.z),
                        size = new Vector3((xs[a + 1] - xs[a]) * size.x - R(0.1f, 0.25f), h, (zs[b + 1] - zs[b]) * size.z - R(0.1f, 0.25f)),
                    };
                    Vector2 away = new Vector2(cx, cz) - crack;
                    Vector3 dir = away.sqrMagnitude > 0.001f ? new Vector3(away.x, 0f, away.y).normalized
                        : Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward;
                    p.hingeAxis = Vector3.Cross(Vector3.up, dir);
                    p.hinge = -R(12f, 28f); // inner edge down, the break opening in the middle
                    p.delay = away.magnitude * 0.3f + R(0f, 0.07f);
                    p.velocity = dir * R(0.3f, 1.4f) + Vector3.up * R(-0.6f, 0.4f);
                    p.spin = new Vector3(R(-140f, 140f), R(-50f, 50f), R(-140f, 140f));
                    pieces[a * 3 + b] = p;
                }
            for (int k = 9; k < pieces.Length; k++)
            {
                float s = R(0.3f, 0.75f);
                Vector3 dir = Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward;
                pieces[k] = new Piece
                {
                    offset = new Vector3(crack.x * size.x, size.y * 0.5f - s * 0.5f, crack.y * size.z) + dir * R(0f, 1.2f),
                    size = new Vector3(s, s * R(0.5f, 1f), s * R(0.6f, 1.2f)),
                    velocity = dir * R(1.5f, 3.5f) + Vector3.up * R(1.5f, 3.5f),
                    spin = new Vector3(R(-400f, 400f), R(-400f, 400f), R(-400f, 400f)),
                    hingeAxis = Vector3.up,
                };
            }
            // From where the shaking slab had sunk to, so the break carries straight on from the warning.
            var fall = new Fall { origin = panels[index].position, pieces = pieces, views = new Transform[pieces.Length] };
            for (int k = 0; k < pieces.Length; k++)
            {
                var view = Take();
                view.localScale = pieces[k].size;
                var renderer = view.GetComponent<Renderer>();
                if (materials[index]) renderer.sharedMaterial = materials[index];
                renderer.shadowCastingMode = k < 9 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                fall.views[k] = view;
            }
            fall.Draw(0f);
            falls[index] = fall;
        }

        Transform Take()
        {
            while (pool.Count > 0)
            {
                var pooled = pool.Pop();
                if (!pooled) continue;
                pooled.gameObject.SetActive(true);
                return pooled;
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "CellShard";
            go.transform.SetParent(root, false);
            return go.transform;
        }

        void Release(int index)
        {
            if (!falls.Remove(index, out var fall)) return;
            foreach (var view in fall.views)
            {
                if (!view) continue;
                view.gameObject.SetActive(false);
                pool.Push(view);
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
            if (launcherMaterial) Object.Destroy(launcherMaterial);
            foreach (var index in new System.Collections.Generic.List<int>(falls.Keys)) Release(index);
            foreach (var view in pool) if (view) Object.Destroy(view.gameObject);
            pool.Clear();
        }
    }
}
