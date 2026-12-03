using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// A force-field bubble (the library's CarParty/Fx Shield): popping up round a car, shimmering, flashing when
    /// struck (<see cref="Flash"/>) and fading out when let go (<see cref="Drop"/>).
    /// </summary>
    public sealed class FxShieldBubble : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_Color"), HitId = Shader.PropertyToID("_Hit"),
            FadeId = Shader.PropertyToID("_Fade"), FillId = Shader.PropertyToID("_Fill");

        Material material;
        Vector3 size;
        float age, hit, dropping = -1f;

        /// <summary>A bubble <paramref name="size"/> across round <paramref name="parent"/>, or null without a library.</summary>
        public static FxShieldBubble Create(Transform parent, Vector3 local, Vector3 size, Color color, float fill = 0.06f)
        {
            var library = FxLibrary.Instance;
            if (!library || !library.Shield) return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "FxShield";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var bubble = go.AddComponent<FxShieldBubble>();
            bubble.size = size;
            bubble.material = new Material(library.Shield);
            // Bright enough to read at its rim, not a neon blow-out: the bloom only just catches it.
            bubble.material.SetColor(ColorId, color * 1.5f);
            bubble.material.SetFloat(FillId, fill);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = bubble.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            bubble.Apply();
            return bubble;
        }

        public void Flash() => hit = 1f;

        public void Drop()
        {
            if (dropping < 0f) dropping = 0f;
        }

        void Update()
        {
            age += Time.deltaTime;
            hit = Mathf.MoveTowards(hit, 0f, Time.deltaTime * 3f);
            if (dropping >= 0f)
            {
                dropping += Time.deltaTime;
                if (dropping > 0.35f)
                {
                    Destroy(gameObject);
                    return;
                }
            }
            Apply();
        }

        void Apply()
        {
            // Pops up with an overshoot; swells and fades when dropped.
            float pop = age < 0.2f ? (1f - (1f - age / 0.2f) * (1f - age / 0.2f) * (1f - age / 0.2f)) * 1.06f
                : Mathf.Lerp(1.06f, 1f, Mathf.SmoothStep(0f, 1f, (age - 0.2f) / 0.2f));
            float fade = 1f;
            if (dropping >= 0f)
            {
                float k = dropping / 0.35f;
                pop *= 1f + 0.18f * (1f - (1f - k) * (1f - k));
                fade = (1f - k) * (1f - k);
            }
            transform.localScale = size * Mathf.Max(0.01f, pop);
            material.SetFloat(HitId, Mathf.Max(hit, age < 0.3f ? 1f - age / 0.3f : 0f));
            material.SetFloat(FadeId, fade);
        }

        void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
