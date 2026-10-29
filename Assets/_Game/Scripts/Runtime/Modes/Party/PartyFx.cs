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
            var local = NetworkPlayer.Local;
            if (local)
            {
                float d = Vector3.Distance(local.transform.position, point);
                if (d < 30f) CameraShake.Add(0.7f * (1f - d / 30f));
            }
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
