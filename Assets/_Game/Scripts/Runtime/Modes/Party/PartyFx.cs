using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The party modes' shared effects, each machine's own (sent by <see cref="PartyModeNet.Boom"/>): an explosion - a
    /// fireball that swells and fades, its bang, and a shake for a camera close by - and the splashes
    /// (<see cref="PartyModeNet.Splash"/>): a zap, a burst of paint, a spike strip lying on the road.
    /// </summary>
    public sealed class PartyFx : MonoBehaviour
    {
        float age, life, size;

        public static void Explosion(Vector3 point, float size)
        {
            // No library (not built yet): heard and felt, but no primitive stand-in drawn.
            if (!CarParty.Fx.FxBursts.Explosion(point, size)) WarnNoLibrary();
            SoundBank.PlayAt(SoundBank.Explosion, point, Mathf.Clamp01(0.45f + size * 0.08f));
            ShakeNear(point, size);
        }

        static bool warnedNoLibrary;

        static void WarnNoLibrary()
        {
            if (warnedNoLibrary) return;
            warnedNoLibrary = true;
            Debug.LogWarning("[CarParty] PartyFx: no Fx library (Resources/FxLibrary) - party effects are not drawn.");
        }

        // A blast near the local car: a shove away from it and a knock, both falling off with distance; a bigger blast
        // reaches further.
        static void ShakeNear(Vector3 point, float size)
        {
            var local = NetworkPlayer.Local;
            if (!local) return;
            float reach = Mathf.Lerp(18f, 36f, Mathf.InverseLerp(2f, 10f, size));
            Vector3 away = local.transform.position - point;
            float d = away.magnitude;
            if (d >= reach) return;
            float k = 1f - d / reach;
            CameraShake.Push(away, 0.8f * k);
            CameraShake.Hit(0.5f * k * k);
        }

        /// <summary>A buried mine: a brief hot flash, then a column and low spreading ring of sand.</summary>
        public static void MineExplosion(Vector3 point, float size)
        {
            CarParty.Fx.CarFx source = null;
            foreach (var player in NetworkPlayer.All)
            {
                if (!player || !player.Car) continue;
                var candidate = player.Car.GetComponent<CarParty.Fx.CarFx>();
                if (candidate && candidate.SmokeMaterial) { source = candidate; break; }
            }
            if (!source) { Explosion(point, size); return; }
            float scale = Mathf.Clamp(size / 5f, 0.4f, 3f);
            var root = new GameObject("MineSandExplosion");
            root.transform.position = point;
            var dust = MineParticles(root.transform, "SandDust", source.SmokeMaterial, 180, 0.35f);
            var hot = MineParticles(root.transform, "MineFlash", source.GlowMaterial ? source.GlowMaterial : source.SmokeMaterial, 96, 0f);
            // A low, fast ring makes the impact readable even when the car hides the central plume.
            for (int i = 0; i < 36; i++)
            {
                float angle = (i + Random.value) * Mathf.PI * 2f / 36f;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var puff = new ParticleSystem.EmitParams
                {
                    position = point + radial * Random.Range(0.05f, 0.5f) * scale + Vector3.up * 0.12f,
                    velocity = radial * Random.Range(3f, 6.5f) * scale + Vector3.up * Random.Range(0.8f, 2.2f) * scale,
                    startSize = Random.Range(0.65f, 1.2f) * scale,
                    startLifetime = Random.Range(0.85f, 1.4f),
                    startColor = new Color(0.68f, 0.51f, 0.32f, Random.Range(0.48f, 0.7f)),
                    rotation = Random.Range(0f, 360f),
                };
                dust.Emit(puff, 1);
            }
            // Loose clumps arc upward before gravity pulls them back into the dust cloud.
            for (int i = 0; i < 55; i++)
            {
                Vector2 direction = Random.insideUnitCircle;
                var grain = new ParticleSystem.EmitParams
                {
                    position = point + Vector3.up * 0.12f,
                    velocity = new Vector3(direction.x * 6f, Random.Range(4f, 9f), direction.y * 6f) * scale,
                    startSize = Random.Range(0.10f, 0.29f) * scale,
                    startLifetime = Random.Range(0.55f, 1.2f),
                    startColor = new Color(0.72f, 0.54f, 0.32f, Random.Range(0.65f, 0.9f)),
                    rotation = Random.Range(0f, 360f),
                };
                dust.Emit(grain, 1);
            }
            for (int i = 0; i < 20; i++)
            {
                Vector2 direction = Random.insideUnitCircle;
                var flash = new ParticleSystem.EmitParams
                {
                    position = point + Vector3.up * 0.25f,
                    velocity = new Vector3(direction.x * 3f, Random.Range(1.5f, 5f), direction.y * 3f) * scale,
                    startSize = Random.Range(0.4f, 0.9f) * scale,
                    startLifetime = Random.Range(0.12f, 0.28f),
                    startColor = new Color(1f, Random.Range(0.42f, 0.75f), 0.12f, 0.85f),
                };
                hot.Emit(flash, 1);
            }
            SoundBank.PlayAt(SoundBank.Explosion, point, Mathf.Clamp01(0.45f + size * 0.08f));
            var local = NetworkPlayer.Local;
            if (local)
            {
                // A buried charge: a dull thump from below rather than a sideways blast.
                float distance = Vector3.Distance(local.transform.position, point);
                if (distance < 26f)
                {
                    float k = 1f - distance / 26f;
                    CameraShake.Hit(0.55f * k);
                    CameraShake.Rumble(0.35f * k, 0.6f);
                }
            }
            Destroy(root, 2.5f);
        }

        static ParticleSystem MineParticles(Transform parent, string name, Material material, int limit, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = limit;
            main.gravityModifier = gravity;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.6f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.35f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        // A spike strip lying on the road is the one look drawn here (the explosion, zap and paint are FxBursts').
        Transform strip;

        /// <summary>How long a spike strip lies on the road (s), and the seconds it fades away over at the end.</summary>
        public const float SpikeLife = 20f, SpikeFade = 1.5f;
        // A link of the folding strip (m); each carries a staggered pair of spikes.
        const float SpikeLink = 0.42f;
        static readonly Color SpikeBand = new(0.09f, 0.09f, 0.1f);
        static readonly Color SpikeHinge = new(0.32f, 0.32f, 0.33f);
        static readonly Color SpikeTooth = new(0.7f, 0.7f, 0.68f);

        /// <summary>
        /// A <see cref="PartyModeNet.Splash"/> here: a zap (a beam of light striking the car, its crackle - caught
        /// moving on red), a burst of paint in slot colour <paramref name="color"/> (a paint bomb), or a spike strip
        /// lying across the road for <see cref="SpikeLife"/> seconds, <paramref name="size"/> metres long and turned
        /// by <paramref name="color"/> - reused as a yaw in degrees (0-359), not a colour, see
        /// <see cref="PartyModeNet.SplashSpikes"/>.
        /// </summary>
        public static void Splash(byte kind, Vector3 point, float size, int color)
        {
            if (kind == PartyModeNet.SplashPing) return; // a map's own rig answers it (PartyModeNet.Splashed)
            if (kind == PartyModeNet.SplashSpikes)
            {
                SpikeStrip(point, size, color);
                return;
            }
            bool zap = kind == PartyModeNet.SplashZap;
            var paint = NetworkPlayer.SlotColors[Mathf.Abs(color) % NetworkPlayer.SlotColors.Length];
            if (!(zap ? CarParty.Fx.FxBursts.Zap(point, size, new Color(0.7f, 0.85f, 1f)) : CarParty.Fx.FxBursts.Paint(point, size, paint)))
                WarnNoLibrary(); // no primitive stand-in: the sound alone
            SoundBank.PlayAt(zap ? SoundBank.Zap : SoundBank.Splat, point, zap ? 1f : 0.9f);
            if (zap) SoundBank.PlayBig(SoundBank.Thunder, point, 0.7f, 12f, 160f);
            var near = NetworkPlayer.Local;
            // The strike: a short, sharp jolt for the car it hit (and one right beside it).
            if (zap && near && Vector3.Distance(near.transform.position, point) < 6f) CameraShake.Hit(0.4f);
        }

        // A spike strip: a flat dark band <paramref name="length"/> metres long lying on the road, turned by
        // <paramref name="yaw"/> degrees (its long side along the turned X axis - across a car that dropped it facing
        // that yaw), with a row of small teeth standing up along it. It lies there for SpikeLife seconds and fades
        // away over the last SpikeFade of them; the mode's own clock decides who it catches.
        static void SpikeStrip(Vector3 point, float length, int yaw)
        {
            var root = new GameObject("SpikeStrip");
            root.transform.SetPositionAndRotation(point, Quaternion.Euler(0f, ((yaw % 360) + 360) % 360, 0f));
            var fx = root.AddComponent<PartyFx>();
            fx.life = SpikeLife;
            fx.size = length;
            // Everything on a child, so the end can sink it into the road (the root stays where the mode put it).
            fx.strip = new GameObject("Strip").transform;
            fx.strip.SetParent(root.transform, false);
            fx.strip.localPosition = Vector3.up * 0.02f;

            // A folding strip, as the real ones: a chain of dark links hinged end to end, each lying a hair off true (it
            // was thrown, not laid), a steel hinge between, and on each link a staggered pair of spikes leaning a little
            // apart. Lit, so it sits in the road's light and casts a little shadow.
            var band = ArenaKit.Lit(SpikeBand);
            var hinge = ArenaKit.Lit(SpikeHinge);
            var steel = ArenaKit.Lit(SpikeTooth);
            int links = Mathf.Max(2, Mathf.RoundToInt(length / SpikeLink));
            float step = length / links;
            for (int i = 0; i < links; i++)
            {
                float x = (i + 0.5f) * step - length * 0.5f;
                var link = new GameObject("Link").transform;
                link.SetParent(fx.strip, false);
                link.SetLocalPositionAndRotation(new Vector3(x, 0f, Random.Range(-0.03f, 0.03f)), Quaternion.Euler(0f, Random.Range(-4f, 4f), 0f));
                SpikePart(link, "Body", new Vector3(0f, 0.035f, 0f), Quaternion.identity, new Vector3(step * 0.86f, 0.07f, 0.3f), band, true);
                SpikePart(link, "Rib", new Vector3(0f, 0.075f, 0f), Quaternion.identity, new Vector3(step * 0.7f, 0.015f, 0.12f), band, false);
                if (i < links - 1)
                    SpikePart(link, "Hinge", new Vector3(step * 0.5f, 0.03f, 0f), Quaternion.identity, new Vector3(step * 0.16f, 0.05f, 0.2f), hinge, false);
                for (int k = 0; k < 2; k++)
                {
                    float side = k == 0 ? -1f : 1f;
                    // A thin steel spike: a tall, narrow box tipped up on its corner, leaning out from the strip's middle.
                    var at = new Vector3(side * step * 0.22f + Random.Range(-0.02f, 0.02f), 0.13f, side * 0.06f);
                    var lean = Quaternion.Euler(side * Random.Range(8f, 16f), Random.Range(0f, 90f), Random.Range(-6f, 6f));
                    SpikePart(link, "Spike", at, lean * Quaternion.Euler(0f, 45f, 0f), new Vector3(0.035f, 0.17f, 0.035f) * Random.Range(0.9f, 1.1f), steel, false);
                }
            }
            SoundBank.PlayAt(SoundBank.MineDrop, point, 0.7f);
        }

        static void SpikePart(Transform parent, string name, Vector3 position, Quaternion rotation, Vector3 scale, Material material, bool shadow)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(part.GetComponent<Collider>());
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.SetLocalPositionAndRotation(position, rotation);
            part.transform.localScale = scale;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Update()
        {
            age += Time.deltaTime;
            float t = age / life;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            // The strip: whole while it lies there; over the last SpikeFade seconds it folds flat and sinks away (eased,
            // slow to start), the spikes going first.
            if (!strip) return;
            float left = Mathf.Clamp01((life - age) / SpikeFade);
            float gone = 1f - left;
            gone = gone * gone * (3f - 2f * gone);
            strip.localPosition = Vector3.up * (0.02f - 0.16f * gone);
            strip.localScale = new Vector3(1f, Mathf.Max(0.05f, 1f - 0.85f * gone), 1f);
        }
    }
}
