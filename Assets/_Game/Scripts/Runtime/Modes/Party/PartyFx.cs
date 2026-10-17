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

        void Update()
        {
            age += Time.deltaTime;
            float t = age / life;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            transform.localScale = Vector3.one * size * Mathf.Lerp(0.3f, 1.2f, Mathf.Sqrt(t));
            ArenaKit.SetColor(material, new Color(1f, Mathf.Lerp(0.6f, 0.25f, t), 0.1f, 0.9f * (1f - t)));
        }

        void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
