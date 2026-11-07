using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The small life of the paint war's tiled courtyard (<see cref="PaintTileArena"/>), each machine on its own clock
    /// since nothing of it touches a car: the lanterns sway on their chains and flicker, the taps run, the water shimmers,
    /// pigeons wheel over the courtyard. It also owns the courtyard's meshes and materials, gone with it.
    /// </summary>
    public sealed class PaintTileMotion : MonoBehaviour
    {
        List<Transform> lanterns, taps, pigeons;
        List<Light> lights;
        List<Object> owned;
        Material lampGlow, water;
        float ring;
        float[] lightBase;
        Vector3[] tapScale, pigeonScale;

        static readonly Color GlowColour = new(1f, 0.78f, 0.42f);
        static readonly Color WaterColour = new(0.75f, 0.92f, 1f);

        public void Set(List<Transform> lanterns, List<Light> lights, Material lampGlow, List<Transform> pigeons, float ring, List<Object> owned)
        {
            this.lanterns = lanterns;
            this.lights = lights;
            this.lampGlow = lampGlow;
            this.pigeons = pigeons;
            this.ring = ring;
            this.owned = owned;
            lightBase = new float[lights.Count];
            for (int i = 0; i < lights.Count; i++) lightBase[i] = lights[i].intensity;
            pigeonScale = new Vector3[pigeons.Count];
            for (int i = 0; i < pigeons.Count; i++) pigeonScale[i] = pigeons[i].localScale;
        }

        public void SetWater(Material water, List<Transform> taps)
        {
            this.water = water;
            this.taps = taps;
            tapScale = new Vector3[taps.Count];
            for (int i = 0; i < taps.Count; i++) tapScale[i] = taps[i].localScale;
        }

        void Update()
        {
            if (lanterns == null) return;
            float time = Time.time;
            for (int i = 0; i < lanterns.Count; i++)
            {
                if (!lanterns[i]) continue;
                float phase = i * 1.37f;
                lanterns[i].localRotation = Quaternion.Euler(Mathf.Sin(time * 0.9f + phase) * 4.5f, 0f, Mathf.Cos(time * 0.7f + phase) * 4.5f);
            }
            float flicker = 1f + 0.08f * Mathf.Sin(time * 7.3f) + 0.05f * Mathf.Sin(time * 13.1f + 1f);
            if (lampGlow) ArenaKit.SetGlow(lampGlow, GlowColour, 2.6f * flicker);
            for (int i = 0; i < lights.Count; i++)
                if (lights[i]) lights[i].intensity = lightBase[i] * (1f + 0.1f * Mathf.Sin(time * (5f + i % 3) + i * 2.1f));

            if (water) ArenaKit.SetColor(water, new Color(WaterColour.r, WaterColour.g, WaterColour.b, 0.22f + 0.1f * Mathf.Sin(time * 1.6f)));
            if (taps != null)
                for (int i = 0; i < taps.Count; i++)
                {
                    if (!taps[i]) continue;
                    float width = 1f + 0.22f * Mathf.Sin(time * 11f + i * 1.9f);
                    taps[i].localScale = new Vector3(tapScale[i].x * width, tapScale[i].y, tapScale[i].z * width);
                }

            for (int i = 0; i < pigeons.Count; i++)
            {
                var bird = pigeons[i];
                if (!bird) continue;
                // A loose flock wheeling round the column ring, above the walls; wings beating in bursts.
                float angle = time * 0.22f + i * 0.34f;
                float radius = ring * (0.85f + 0.12f * Mathf.Sin(i * 2.3f)) + Mathf.Sin(time * 0.3f + i) * 3f;
                Vector3 local = new(Mathf.Sin(angle) * radius, 19f + i * 0.7f + Mathf.Sin(time * 0.5f + i * 1.3f) * 1.2f, Mathf.Cos(angle) * radius);
                bird.position = transform.position + local;
                bird.rotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle))) * Quaternion.Euler(0f, 0f, 16f);
                float burst = Mathf.Clamp01(Mathf.Sin(time * 0.8f + i * 0.9f) + 0.4f);
                float beat = Mathf.Sin(time * 16f + i) * 0.28f * burst;
                bird.localScale = new Vector3(pigeonScale[i].x * (1f + beat * 0.5f), pigeonScale[i].y * (1f + beat), pigeonScale[i].z);
            }
        }

        void OnDestroy()
        {
            if (owned == null) return;
            foreach (var thing in owned)
                if (thing) Destroy(thing);
            owned = null;
        }
    }
}
