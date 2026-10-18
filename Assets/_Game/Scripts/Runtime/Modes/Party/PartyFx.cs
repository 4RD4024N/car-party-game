using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The party modes' shared effects, each machine's own (sent by <see cref="PartyModeNet.Boom"/>): an explosion - a
    /// fireball that swells and fades, its bang, and a shake for a camera close by.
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

        // A splash's look (see PartyModeNet.Splash): 0 the explosion's fireball, 1 a beam of light, 2 a burst of paint.
        int kind;
        Color tint;

        /// <summary>
        /// A <see cref="PartyModeNet.Splash"/> here: a zap (a beam of light striking the car, its crackle - caught
        /// moving on red) or a burst of paint in slot colour <paramref name="color"/> (a paint bomb).
        /// </summary>
        public static void Splash(byte kind, Vector3 point, float size, int color)
        {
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

        void Shape(float t)
        {
            switch (kind)
            {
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
            ArenaKit.SetColor(material, kind == 0
                ? new Color(1f, Mathf.Lerp(0.6f, 0.25f, t), 0.1f, 0.9f * (1f - t))
                : new Color(tint.r, tint.g, tint.b, tint.a * (1f - t * t)));
        }

        void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
