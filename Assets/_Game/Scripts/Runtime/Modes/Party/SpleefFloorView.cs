using CarParty.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Local floor feedback. Collision follows replicated state; the falling slab is cosmetic only.</summary>
    public sealed class SpleefFloorView
    {
        const float FallDuration = 0.9f;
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
        readonly MaterialPropertyBlock properties = new();
        double nextCrack, nextFall;

        public SpleefFloorView(GameObject[] floor)
        {
            cells = floor;
            colliders = new Collider[floor.Length];
            panels = new Transform[floor.Length];
            positions = new Vector3[floor.Length];
            states = new byte[floor.Length];
            fallingSince = new double[floor.Length];
            warnings = new Renderer[floor.Length];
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
            }
        }

        public void Draw(PartyModeNet net, bool active, bool playing, Vector3 listener, int previewRing = -1)
        {
            double now = active ? net.ServerNow : Time.timeAsDouble;
            int side = Mathf.RoundToInt(Mathf.Sqrt(cells.Length));
            for (int i = 0; i < cells.Length; i++)
            {
                int x = i % side, z = i / side;
                bool preview = previewRing >= 0 && Mathf.Min(Mathf.Min(x, z), Mathf.Min(side - 1 - x, side - 1 - z)) == previewRing;
                byte state = (byte)(active ? PartyModeNet.StateOf(net.Cell(i)) : PartyModeNet.Solid);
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
                        if (playing && now >= nextFall && Near(i, listener))
                        {
                            SoundBank.PlayAt(SoundBank.Crunch, positions[i], 0.35f);
                            nextFall = now + 0.12;
                        }
                    }
                    float age = (float)(now - fallingSince[i]);
                    bool visible = age < FallDuration;
                    if (cell.activeSelf) cell.SetActive(false);
                    if (panel.gameObject.activeSelf != visible) panel.gameObject.SetActive(visible);
                    if (visible)
                    {
                        float t = Mathf.Max(0f, age) / FallDuration;
                        panel.position = positions[i] + Vector3.down * (0.25f + 2f * t + 22f * t * t);
                        panel.rotation = Quaternion.Euler(((i % 3) - 1) * 22f * t * t, 0f, ((i % 5) - 2) * 11f * t * t);
                    }
                }
                else
                {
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
        }
    }
}
