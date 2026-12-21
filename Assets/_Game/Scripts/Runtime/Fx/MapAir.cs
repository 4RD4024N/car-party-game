using CarParty.Core;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>What hangs in the air round the camera on every map, by its theme and hour: pollen and specks of light by day,
    /// warm motes at sunset, fireflies at night, snow on a cold map, blown sand on a dry one, embers over lava, dust under a roof.
    /// A map that brings its own weather keeps it alone. Off with the Effects setting, halved on low Detail. Looks only.</summary>
    public sealed class MapAir : MonoBehaviour
    {
        enum Air { None, Motes, Snow, Sand, Embers }

        // the box the air is made in goes this far ahead of where the camera heads, so a fast car drives into it, not out of it
        const float Lead = 1.4f, MostLead = 30f;
        // a looping system laying more than this ground (m²) is a map's own weather
        const float OwnWeatherArea = 300f;

        static readonly Vector3 WindDirection = new Vector3(1f, 0f, 0.4f).normalized;

        Transform root;
        GameObject air;
        Air kind;
        string builtFor;
        bool mapWasReady;
        Vector3 lastEye, eyeVelocity;
        float groundY;
        // the lowest snow line of the map's ground shaders (RaceTerrain: snow only above it); none: snow everywhere
        float snowLine = float.NegativeInfinity;
        float snowShown = 1f;
        readonly RaycastHit[] hits = new RaycastHit[8];

        void LateUpdate()
        {
            if (!MapLook.Ready)
            {
                if (mapWasReady) Clear();
                mapWasReady = false;
                return;
            }
            var cam = Camera.main;
            bool on = GraphicsOptions.Effects.Value > 0f && cam;
            string want = on ? $"{PartyAtmosphere.MapKey}|{MapLook.Style}|{GraphicsOptions.Detail.Index}" : null;
            if (!mapWasReady || want != builtFor)
            {
                Clear();
                builtFor = want;
                if (on) Build(cam);
            }
            mapWasReady = true;
            if (air && cam) Follow(cam, Time.deltaTime);
        }

        void Clear()
        {
            if (root) Destroy(root.gameObject);
            root = null;
            air = null;
            kind = Air.None;
            snowLine = float.NegativeInfinity;
            snowShown = 1f;
            builtFor = null;
        }

        void Build(Camera cam)
        {
            kind = Choose();
            if (kind == Air.None || !FxLibrary.Instance) return;
            root = new GameObject("MapAir").transform;
            root.SetParent(transform, false);
            lastEye = cam.transform.position;
            eyeVelocity = Vector3.zero;
            groundY = Ground(lastEye);
            root.position = new Vector3(lastEye.x, groundY, lastEye.z);
            float rate = GraphicsOptions.Detail.Index == 0 ? 0.5f : 1f;
            float wind = MapMood.Now.wind;
            switch (kind)
            {
                case Air.Snow:
                    snowLine = SnowLine();
                    snowRate = 120f * rate;
                    snowShown = float.IsNegativeInfinity(snowLine) ? 1f : Mathf.InverseLerp(snowLine - 14f, snowLine - 4f, groundY);
                    air = ArenaWeather.Snow(root, root.position + Vector3.up * 16f, new Vector3(80f, 1f, 80f), snowRate * snowShown);
                    ArenaWeather.Wind(air, WindDirection * (1.5f * wind));
                    break;
                case Air.Embers:
                    air = ArenaWeather.Embers(root, root.position + Vector3.up * 0.3f, new Vector3(70f, 0.5f, 70f), 40f * rate);
                    break;
                case Air.Sand:
                    air = Sand(rate, wind);
                    break;
                default:
                    air = Motes(MapLook.Style, rate, wind);
                    break;
            }
            if (!air) Clear();
        }

        // the theme from the map's name, the hour from its light
        Air Choose()
        {
            var style = MapLook.Style;
            if (style is SkyStyle.Space or SkyStyle.Underwater) return Air.None;
            if (OwnWeather()) return Air.None;
            if (style == SkyStyle.Indoor) return Air.Motes;
            string key = (PartyAtmosphere.MapKey ?? string.Empty).ToLowerInvariant();
            if (key.Contains("volcano") || key.Contains("lava")) return Air.Embers;
            if (MapSky.IsColdMap(key)) return Air.Snow;
            if (MapSky.IsAridMap(key)) return Air.Sand;
            return Air.Motes;
        }

        // snow, embers, mist or dust the map lays over itself already (football ice and volcano, haunted dam, savanna...)
        static bool OwnWeather()
        {
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                if (!ps || !ps.main.loop || !ps.isPlaying || ps.GetComponentInParent<Cars.CarController>()) continue;
                var shape = ps.shape;
                if (!shape.enabled) continue;
                Vector3 size = Vector3.Scale(shape.scale, ps.transform.lossyScale);
                float area = shape.shapeType switch
                {
                    ParticleSystemShapeType.Box or ParticleSystemShapeType.BoxShell or ParticleSystemShapeType.BoxEdge => Mathf.Abs(size.x * size.z),
                    ParticleSystemShapeType.Rectangle => Mathf.Abs(size.x * size.y),
                    ParticleSystemShapeType.Circle or ParticleSystemShapeType.Sphere or ParticleSystemShapeType.Hemisphere
                        => Mathf.PI * shape.radius * shape.radius * Mathf.Abs(ps.transform.lossyScale.x * ps.transform.lossyScale.z),
                    _ => 0f,
                };
                if (area >= OwnWeatherArea) return true;
            }
            return false;
        }

        void Follow(Camera cam, float dt)
        {
            Vector3 eye = cam.transform.position;
            if (dt > 0f)
            {
                Vector3 v = (eye - lastEye) / dt;
                // a respawn or a cut is no speed
                if (v.sqrMagnitude > 120f * 120f) v = eyeVelocity;
                eyeVelocity = Vector3.Lerp(eyeVelocity, v, 1f - Mathf.Exp(-dt / 0.5f));
            }
            lastEye = eye;
            groundY = Mathf.Lerp(groundY, Ground(eye), 1f - Mathf.Exp(-dt / 0.6f));
            Vector3 ahead = Vector3.ClampMagnitude(new Vector3(eyeVelocity.x, 0f, eyeVelocity.z) * Lead, MostLead);
            root.position = new Vector3(eye.x + ahead.x, groundY, eye.z + ahead.z);
            if (kind == Air.Snow && !float.IsNegativeInfinity(snowLine)) SnowOnlyUpHigh(dt);
        }

        // a map green below its snow line (the summit track climbs out of a valley) has snow falling only where its ground is white
        void SnowOnlyUpHigh(float dt)
        {
            float wanted = Mathf.InverseLerp(snowLine - 14f, snowLine - 4f, groundY);
            snowShown = Mathf.MoveTowards(snowShown, wanted, dt * 0.5f);
            if (!air.TryGetComponent(out ParticleSystem ps)) return;
            var emission = ps.emission;
            emission.rateOverTimeMultiplier = snowRate * snowShown;
        }

        float snowRate;

        static readonly int SnowId = Shader.PropertyToID("_Snow"), SnowLineId = Shader.PropertyToID("_SnowLine");

        static float SnowLine()
        {
            float line = float.PositiveInfinity;
            void Read(Material m)
            {
                if (m && m.HasProperty(SnowLineId) && m.HasProperty(SnowId) && m.GetFloat(SnowId) > 0.01f) line = Mathf.Min(line, m.GetFloat(SnowLineId));
            }
            foreach (var terrain in FindObjectsByType<Terrain>(FindObjectsSortMode.None)) Read(terrain.materialTemplate);
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                foreach (var m in r.sharedMaterials) Read(m);
            return float.IsPositiveInfinity(line) ? float.NegativeInfinity : line;
        }

        float Ground(Vector3 eye)
        {
            int n = Physics.RaycastNonAlloc(eye + Vector3.up, Vector3.down, hits, 80f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].rigidbody) continue; // cars and loose props are not the ground
                best = Mathf.Max(best, hits[i].point.y);
            }
            return float.IsNegativeInfinity(best) ? eye.y - 2.5f : best;
        }

        // pale specks drifting in the light; warm at sunset, fireflies blinking at night, faint dust under a roof
        GameObject Motes(SkyStyle style, float rate, float wind)
        {
            Color a, b;
            float perSecond, small, large;
            bool blink = false;
            switch (style)
            {
                case SkyStyle.Night:
                    a = new Color(0.75f, 1f, 0.35f); b = new Color(1f, 0.9f, 0.4f);
                    perSecond = 16f; small = 0.07f; large = 0.13f; blink = true;
                    break;
                case SkyStyle.Dusk:
                case SkyStyle.GoldenHour:
                    a = new Color(1f, 0.78f, 0.45f, 0.8f); b = new Color(1f, 0.92f, 0.7f, 0.8f);
                    perSecond = 26f; small = 0.04f; large = 0.09f;
                    break;
                case SkyStyle.Indoor:
                    a = new Color(1f, 0.95f, 0.85f, 0.35f); b = new Color(1f, 1f, 1f, 0.35f);
                    perSecond = 12f; small = 0.025f; large = 0.05f;
                    break;
                default:
                    a = new Color(1f, 0.98f, 0.85f, 0.55f); b = new Color(1f, 1f, 1f, 0.55f);
                    perSecond = 24f; small = 0.035f; large = 0.075f;
                    break;
            }
            var ps = Make("Motes", FxKind.Spark, new Vector3(0f, 2.8f, 0f), new Vector3(60f, 5f, 60f), 600);
            if (!ps) return null;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(small, large);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = 0f;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            Vector3 drift = WindDirection * (0.35f * wind);
            velocity.x = new ParticleSystem.MinMaxCurve(drift.x - 0.15f, drift.x + 0.15f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.12f);
            velocity.z = new ParticleSystem.MinMaxCurve(drift.z - 0.15f, drift.z + 0.15f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.3f;
            noise.scrollSpeed = 0.15f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                blink
                    ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.1f, 0.3f),
                        new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0.1f, 0.7f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) }
                    : new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            var emission = ps.emission;
            emission.rateOverTime = perSecond * rate;
            ps.Play();
            return ps.gameObject;
        }

        // thin sandy veils sliding low along the wind; faint, so the road stays plain through them
        GameObject Sand(float rate, float wind)
        {
            var ps = Make("BlownSand", FxKind.Smoke, new Vector3(0f, 0.9f, 0f), new Vector3(70f, 1.2f, 70f), 120);
            if (!ps) return null;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.78f, 0.58f, 0.13f), new Color(0.85f, 0.7f, 0.52f, 0.2f));
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            Vector3 blow = WindDirection * (4f * Mathf.Max(0.5f, wind));
            velocity.x = new ParticleSystem.MinMaxCurve(blow.x * 0.7f, blow.x * 1.3f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0.15f);
            velocity.z = new ParticleSystem.MinMaxCurve(blow.z * 0.7f, blow.z * 1.3f);
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.3f));
            var emission = ps.emission;
            emission.rateOverTime = 12f * rate;
            ps.Play();
            return ps.gameObject;
        }

        ParticleSystem Make(string name, FxKind kind, Vector3 centre, Vector3 box, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = centre;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!FxLibrary.Dress(ps, kind))
            {
                Destroy(go);
                return null;
            }
            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            return ps;
        }
    }
}
