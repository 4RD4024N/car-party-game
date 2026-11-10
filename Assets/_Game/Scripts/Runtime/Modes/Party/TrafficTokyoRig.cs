using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves in Neon Tokyo, all looks and nothing networked: the rain round the camera, the signs that flicker, the
    /// LED towers' screens running their ads, the far tower's beacon. It owns every material the map made for itself, and
    /// they go with it (it sits on the map's root).
    /// </summary>
    public sealed class TrafficTokyoRig : MonoBehaviour
    {
        const float RainHeight = 26f;
        const int ScreenRows = 7;

        readonly List<Object> owned = new();
        readonly List<(Material material, Color color, float strength, float seed)> flickers = new();
        readonly List<Material> screenRows = new();
        Material beacon;
        Transform rain, splash;

        static readonly Color[][] Ads =
        {
            new[] { new Color(1f, 0.17f, 0.84f), new Color(0.48f, 0.24f, 1f), new Color(0.13f, 0.9f, 1f) },
            new[] { new Color(1f, 0.35f, 0.1f), new Color(1f, 0.8f, 0.1f), new Color(0.95f, 0.15f, 0.3f) },
            new[] { new Color(0.13f, 0.9f, 1f), new Color(0.95f, 0.97f, 1f), new Color(0.3f, 0.6f, 1f) },
            new[] { new Color(0.2f, 1f, 0.5f), new Color(0.1f, 0.6f, 1f), new Color(1f, 0.95f, 0.5f) },
        };

        /// <summary>Goes when the map goes.</summary>
        public T Own<T>(T thing) where T : Object
        {
            owned.Add(thing);
            return thing;
        }

        /// <summary>The city palette's colours, shining as themselves: the dark cells stay dark, the neon ones glow.</summary>
        public Material ModelGlow(float strength)
        {
            var material = NewLit("TokyoGlow");
            var source = PartyArt.Instance ? PartyArt.Instance.Palette : null;
            var texture = source && source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null;
            if (texture)
            {
                material.SetTexture("_BaseMap", texture);
                material.SetTexture("_EmissionMap", texture);
            }
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_EmissionColor", Color.white * strength);
            material.SetFloat("_Smoothness", 0.35f);
            return material;
        }

        /// <summary>The same, on and off now and then like a bad tube.</summary>
        public Material FlickerGlow(float strength, float seed)
        {
            var material = ModelGlow(strength);
            flickers.Add((material, Color.white, strength, seed));
            return material;
        }

        /// <summary>Wet asphalt: one dark colour with a high shine.</summary>
        public Material Wet(Color color, float smoothness)
        {
            var material = NewLit("TokyoWet");
            material.SetColor("_BaseColor", color);
            material.SetColor("_EmissionColor", Color.black);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0.15f);
            return material;
        }

        Material NewLit(string name)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = name };
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return Own(material);
        }

        /// <summary>One screen band's material (row 0 at the bottom): all the screens run the same ad.</summary>
        public Material ScreenRow(int row)
        {
            while (screenRows.Count <= row) screenRows.Add(Own(ArenaKit.Glow(Color.white, 2f)));
            return screenRows[row];
        }

        public int RowCount => ScreenRows;

        public Material Beacon()
        {
            if (!beacon) beacon = Own(ArenaKit.Glow(new Color(1f, 0.1f, 0.08f), 4f));
            return beacon;
        }

        /// <summary>Rain over a box round the camera (none without the effects' library).</summary>
        public void StartRain()
        {
            if (rain || !FxLibrary.Instance) return;
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!FxLibrary.Dress(ps, FxKind.Spark))
            {
                Destroy(go);
                return;
            }
            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = 2000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = 1.3f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f); // a little thicker: as wet with fewer drops
            main.startColor = new Color(0.62f, 0.76f, 1f, 0.5f);
            main.gravityModifier = 0f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.rotation = Vector3.zero;
            shape.scale = new Vector3(70f, 1f, 70f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-2.4f, -1.6f);
            velocity.y = new ParticleSystem.MinMaxCurve(-30f, -25f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var emission = ps.emission;
            emission.rateOverTime = 1350f;
            ps.Play();
            rain = go.transform;
            StartSplashes();
        }

        // The rain landing: little rings opening on the wet road round the camera.
        void StartSplashes()
        {
            var go = new GameObject("RainSplash");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!FxLibrary.Dress(ps, FxKind.Ring))
            {
                Destroy(go);
                return;
            }
            var main = ps.main;
            main.loop = true;
            main.maxParticles = 300;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.32f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.startColor = new Color(0.75f, 0.85f, 1f, 0.45f);
            main.gravityModifier = 0f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 0f, 34f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.3f, 1f, 1.6f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            var emission = ps.emission;
            emission.rateOverTime = 260f;
            ps.Play();
            splash = go.transform;
        }

        void Update()
        {
            float t = Time.time;
            var cam = Camera.main;
            if (rain && cam) rain.position = cam.transform.position + cam.transform.forward * 8f + Vector3.up * RainHeight;
            // The splashes on whatever the camera looks down on (the road, a roof).
            if (splash && cam && Physics.Raycast(cam.transform.position + cam.transform.forward * 8f + Vector3.up * 2f, Vector3.down,
                    out var ground, 80f, ~0, QueryTriggerInteraction.Ignore))
                splash.position = ground.point + Vector3.up * 0.03f;

            foreach (var (material, color, strength, seed) in flickers)
            {
                // Mostly steady; a burst of stutter every few seconds.
                float phase = Mathf.Repeat(t * 0.17f + seed, 1f);
                bool stutter = phase < 0.08f && Mathf.Sin(t * 47f + seed * 19f) > -0.1f;
                material.SetColor("_EmissionColor", color * (stutter ? strength * 0.12f : strength));
            }

            if (screenRows.Count > 0)
            {
                // A new ad every 6 s: its colours scrolling up the bands, with a white flash as it comes.
                int ad = Mathf.FloorToInt(t / 6f);
                var colors = Ads[Mathf.Abs(ad) % Ads.Length];
                float since = t - ad * 6f;
                float flash = Mathf.Clamp01(1f - since * 5f);
                for (int row = 0; row < screenRows.Count; row++)
                {
                    float s = Mathf.Repeat(row * 0.33f - t * 0.55f, colors.Length);
                    int a = Mathf.FloorToInt(s) % colors.Length;
                    Color c = Color.Lerp(colors[a], colors[(a + 1) % colors.Length], s - Mathf.Floor(s));
                    ArenaKit.SetGlow(screenRows[row], Color.Lerp(c, Color.white, flash), 1.6f + flash);
                }
            }

            if (beacon) ArenaKit.SetGlow(beacon, new Color(1f, 0.1f, 0.08f), Mathf.Repeat(t, 1.6f) < 0.45f ? 5f : 0.25f);
        }

        void OnDestroy()
        {
            foreach (var thing in owned)
                if (thing) Destroy(thing);
            owned.Clear();
            flickers.Clear();
            screenRows.Clear();
        }
    }
}
