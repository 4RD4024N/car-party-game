using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CarParty.Cars
{
    /// <summary>A soft dark patch on the ground under the car (a decal looking down), so where it sits and how high it flies
    /// read even where the sun's shadow is short, off or behind it. Fades and spreads as the car rises</summary>
    [DisallowMultipleComponent]
    public sealed class CarContactShadow : MonoBehaviour
    {
        const float Reach = 3.5f;       // m above the ground the patch is gone by
        const float Strength = 0.5f;
        const float Slab = 1.2f;        // m of ground (up and down) the decal box takes in
        const int TextureSize = 64;

        static Material material;

        CarController car;
        DecalProjector projector;
        readonly RaycastHit[] hits = new RaycastHit[8];
        float shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => material = null;

        void Start()
        {
            car = GetComponent<CarController>();
            var look = Look();
            if (!car || !look)
            {
                enabled = false;
                return;
            }
            var go = new GameObject("ContactShadow");
            go.transform.SetParent(transform, false);
            projector = go.AddComponent<DecalProjector>();
            projector.material = look;
            projector.drawDistance = 70f;
            projector.fadeScale = 0.85f;
            // the ground only, not a wall the car rubs against
            projector.startAngleFade = 40f;
            projector.endAngleFade = 70f;
            projector.pivot = new Vector3(0f, 0f, Slab * 0.5f);
            projector.fadeFactor = 0f;
        }

        void OnDestroy()
        {
            if (projector) Destroy(projector.gameObject);
        }

        void LateUpdate()
        {
            if (!projector) return;
            var bounds = car.BodyBounds;
            float height = float.PositiveInfinity;
            Vector3 ground = default, normal = Vector3.up;
            if (car.IsInWorld)
            {
                Vector3 from = transform.TransformPoint(bounds.center);
                float below = bounds.extents.y + Reach;
                int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, below, ~(1 << 2), QueryTriggerInteraction.Ignore);
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < count; i++)
                {
                    var body = hits[i].collider.attachedRigidbody;
                    // not this car, nor one it sits on top of
                    if (body && body.TryGetComponent<CarController>(out _)) continue;
                    if (hits[i].distance >= nearest) continue;
                    nearest = hits[i].distance;
                    ground = hits[i].point;
                    normal = hits[i].normal;
                }
                if (nearest < float.PositiveInfinity) height = Mathf.Max(0f, nearest - bounds.extents.y);
            }

            float rise = Mathf.Clamp01(height / Reach);
            float want = float.IsInfinity(height) ? 0f : Strength * (1f - rise) * (1f - rise);
            shown = Mathf.MoveTowards(shown, want, Time.deltaTime * 4f);
            bool on = shown > 0.01f;
            if (projector.enabled != on) projector.enabled = on;
            if (!on) return;

            var t = projector.transform;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, normal);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(transform.up, normal);
            t.SetPositionAndRotation(ground + normal * (Slab * 0.5f), Quaternion.LookRotation(-normal, forward));
            float spread = 1f + rise * 0.5f;
            Vector3 scale = transform.lossyScale;
            projector.size = new Vector3(bounds.size.x * scale.x * 1.1f * spread, bounds.size.z * scale.z * 1.05f * spread, Slab);
            projector.fadeFactor = shown;
        }

        static Material Look()
        {
            if (material) return material;
            var shader = Shader.Find("Shader Graphs/Decal");
            if (!shader) return null;
            material = new Material(shader) { name = "CarContactShadow", enableInstancing = true, hideFlags = HideFlags.DontSave };
            material.SetTexture("Base_Map", Patch());
            if (material.HasProperty("Normal_Blend")) material.SetFloat("Normal_Blend", 0f);
            return material;
        }

        // black, its alpha a rounded box that softens to nothing at the edge (a car's footprint, not a disc)
        static Texture2D Patch()
        {
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = "CarContactShadow", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            for (int x = 0; x < TextureSize; x++)
            {
                var p = new Vector2((x + 0.5f) / TextureSize * 2f - 1f, (y + 0.5f) / TextureSize * 2f - 1f);
                var outside = new Vector2(Mathf.Max(Mathf.Abs(p.x) - 0.35f, 0f), Mathf.Max(Mathf.Abs(p.y) - 0.5f, 0f));
                float d = Mathf.Clamp01(outside.magnitude / 0.5f);
                float a = 1f - d * d * (3f - 2f * d);
                pixels[y * TextureSize + x] = new Color32(0, 0, 0, (byte)(a * a * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
