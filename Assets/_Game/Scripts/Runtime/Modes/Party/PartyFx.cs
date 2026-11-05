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
        Material material;
        float age, life, size;

        public static void Explosion(Vector3 point, float size)
        {
            if (CarParty.Fx.FxBursts.Explosion(point, size))
            {
                SoundBank.PlayAt(SoundBank.Explosion, point, Mathf.Clamp01(0.45f + size * 0.08f));
                ShakeNear(point);
                return;
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Explosion";
            go.transform.position = point;
            var fx = go.AddComponent<PartyFx>();
            fx.material = ArenaKit.Fade(new Color(1f, 0.55f, 0.15f, 0.9f));
            fx.life = 0.55f;
            fx.size = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = fx.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localScale = Vector3.one * size * 0.3f;
            SoundBank.PlayAt(SoundBank.Explosion, point, Mathf.Clamp01(0.45f + size * 0.08f));
            ShakeNear(point);
        }

        static void ShakeNear(Vector3 point)
        {
            var local = NetworkPlayer.Local;
            if (!local) return;
            float d = Vector3.Distance(local.transform.position, point);
            if (d < 30f) CameraShake.Add(0.7f * (1f - d / 30f));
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
                float distance = Vector3.Distance(local.transform.position, point);
                if (distance < 30f) CameraShake.Add(0.7f * (1f - distance / 30f));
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

        // A splash's look (see PartyModeNet.Splash): 0 the explosion's fireball, 1 a beam of light, 2 a burst of paint,
        // 3 a spike strip lying on the road.
        int kind;
        Color tint;
        Material teeth; // the strip's spikes, lighter than its band

        /// <summary>How long a spike strip lies on the road (s), and the seconds it fades away over at the end.</summary>
        public const float SpikeLife = 20f, SpikeFade = 1.5f;
        const int SpikeTeeth = 12;
        static readonly Color SpikeBand = new(0.1f, 0.1f, 0.12f, 0.95f);
        static readonly Color SpikeTooth = new(0.75f, 0.75f, 0.7f, 1f);

        /// <summary>
        /// A <see cref="PartyModeNet.Splash"/> here: a zap (a beam of light striking the car, its crackle - caught
        /// moving on red), a burst of paint in slot colour <paramref name="color"/> (a paint bomb), or a spike strip
        /// lying across the road for <see cref="SpikeLife"/> seconds, <paramref name="size"/> metres long and turned
        /// by <paramref name="color"/> - reused as a yaw in degrees (0-359), not a colour, see
        /// <see cref="PartyModeNet.SplashSpikes"/>.
        /// </summary>
        public static void Splash(byte kind, Vector3 point, float size, int color)
        {
            if (kind == PartyModeNet.SplashSpikes)
            {
                SpikeStrip(point, size, color);
                return;
            }
            bool zap = kind == PartyModeNet.SplashZap;
            var paint = NetworkPlayer.SlotColors[Mathf.Abs(color) % NetworkPlayer.SlotColors.Length];
            if (zap ? CarParty.Fx.FxBursts.Zap(point, size, new Color(0.7f, 0.85f, 1f)) : CarParty.Fx.FxBursts.Paint(point, size, paint))
            {
                SoundBank.PlayAt(zap ? SoundBank.Zap : SoundBank.Splat, point, zap ? 1f : 0.9f);
                if (zap) SoundBank.PlayBig(SoundBank.Thunder, point, 0.7f, 12f, 160f);
                var near = NetworkPlayer.Local;
                if (zap && near && Vector3.Distance(near.transform.position, point) < 6f) CameraShake.Add(0.45f);
                return;
            }
            var go = GameObject.CreatePrimitive(zap ? PrimitiveType.Cylinder : PrimitiveType.Sphere);
            DestroyImmediate(go.GetComponent<Collider>());
            go.name = zap ? "Zap" : "PaintBurst";
            go.transform.position = point + Vector3.up * (zap ? 20f : 0f); // the beam's foot on the car
            var fx = go.AddComponent<PartyFx>();
            fx.kind = zap ? 1 : 2;
            fx.tint = zap ? new Color(0.75f, 0.9f, 1f, 0.95f) : NetworkPlayer.SlotColors[Mathf.Abs(color) % NetworkPlayer.SlotColors.Length];
            fx.material = ArenaKit.Fade(fx.tint);
            fx.life = zap ? 0.45f : 0.6f;
            fx.size = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = fx.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fx.Shape(0f);
            SoundBank.PlayAt(zap ? SoundBank.Zap : SoundBank.PowerUp, point, zap ? 1f : 0.8f);
            var local = NetworkPlayer.Local;
            if (zap && local && Vector3.Distance(local.transform.position, point) < 6f) CameraShake.Add(0.45f);
        }

        // A spike strip: a flat dark band <paramref name="length"/> metres long lying on the road, turned by
        // <paramref name="yaw"/> degrees (its long side along the turned X axis - across a car that dropped it facing
        // that yaw), with a row of small teeth standing up along it. It lies there for SpikeLife seconds and fades
        // away over the last SpikeFade of them; the mode's own clock decides who it catches.
        static void SpikeStrip(Vector3 point, float length, int yaw)
        {
            var root = new GameObject("SpikeStrip");
            root.transform.SetPositionAndRotation(point + Vector3.up * 0.06f, Quaternion.Euler(0f, ((yaw % 360) + 360) % 360, 0f));
            var fx = root.AddComponent<PartyFx>();
            fx.kind = 3;
            fx.tint = SpikeBand;
            fx.material = ArenaKit.Fade(SpikeBand);
            fx.teeth = ArenaKit.Fade(SpikeTooth);
            fx.life = SpikeLife;
            fx.size = length;

            var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(band.GetComponent<Collider>());
            band.name = "Band";
            band.transform.SetParent(root.transform, false);
            band.transform.localScale = new Vector3(length, 0.1f, 0.5f);
            var bandRenderer = band.GetComponent<MeshRenderer>();
            bandRenderer.sharedMaterial = fx.material;
            bandRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The teeth: small cubes stood on a corner, so each shows a point upward.
            for (int i = 0; i < SpikeTeeth; i++)
            {
                var tooth = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(tooth.GetComponent<Collider>());
                tooth.name = "Tooth";
                tooth.transform.SetParent(root.transform, false);
                float x = (i + 0.5f) / SpikeTeeth * length - length * 0.5f;
                tooth.transform.SetLocalPositionAndRotation(new Vector3(x, 0.2f, 0f), Quaternion.Euler(45f, 0f, 35f));
                tooth.transform.localScale = Vector3.one * 0.18f;
                var toothRenderer = tooth.GetComponent<MeshRenderer>();
                toothRenderer.sharedMaterial = fx.teeth;
                toothRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            SoundBank.PlayAt(SoundBank.MineDrop, point, 0.7f);
        }

        void Shape(float t)
        {
            switch (kind)
            {
                case 3: // the strip keeps its shape; it only fades at the end (Update)
                    break;
                case 1: // a tall, thin beam from the sky that thins out
                    transform.localScale = new Vector3(size * Mathf.Lerp(0.5f, 0.05f, t), 20f, size * Mathf.Lerp(0.5f, 0.05f, t));
                    break;
                case 2: // a flat dome of paint spreading over the floor
                    float r = size * Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(t));
                    transform.localScale = new Vector3(r * 2f, r * 0.35f * (1f - t * 0.6f), r * 2f);
                    break;
                default:
                    transform.localScale = Vector3.one * size * Mathf.Lerp(0.3f, 1.2f, Mathf.Sqrt(t));
                    break;
            }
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
            Shape(t);
            if (kind == 3)
            {
                // Solid while it lies there, gone over the last SpikeFade seconds.
                float left = Mathf.Clamp01((life - age) / SpikeFade);
                ArenaKit.SetColor(material, new Color(tint.r, tint.g, tint.b, tint.a * left));
                if (teeth) ArenaKit.SetColor(teeth, new Color(SpikeTooth.r, SpikeTooth.g, SpikeTooth.b, SpikeTooth.a * left));
                return;
            }
            ArenaKit.SetColor(material, kind == 0
                ? new Color(1f, Mathf.Lerp(0.6f, 0.25f, t), 0.1f, 0.9f * (1f - t))
                : new Color(tint.r, tint.g, tint.b, tint.a * (1f - t * t)));
        }

        void OnDestroy()
        {
            if (material) Destroy(material);
            if (teeth) Destroy(teeth);
        }
    }
}
