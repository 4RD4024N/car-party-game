using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Cars
{
    /// <summary>A soft dark patch on the ground under the car, darkest where the tyres stand, so where it sits and how high it flies
    /// read even where the sun's shadow is short, off or behind it. Drawn over whatever the depth texture shows there (the Car Contact
    /// Shadow shader), as the race tracks' ground takes no decals. Fades and spreads as the car rises</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(CarView.AfterCameras)]
    public sealed class CarContactShadow : MonoBehaviour
    {
        const float Reach = 3.5f;       // m above the ground the patch is gone by
        const float Strength = 0.7f;
        const float TyreStrength = 0.75f, TyreReach = 0.3f; // a tyre's own patch is gone this far (m) off the ground
        const float Slab = 0.5f;        // m of ground (up and down) the box takes in
        const float DrawDistance = 80f;
        const int MaxWheels = 4;

        static readonly int WheelsId = Shader.PropertyToID("_Wheels"), SizeId = Shader.PropertyToID("_Size"), BodyId = Shader.PropertyToID("_Body"),
            TyreId = Shader.PropertyToID("_Tyre");
        static Material material;
        static Mesh box;

        CarController car;
        MaterialPropertyBlock block;
        readonly Vector4[] wheels = new Vector4[MaxWheels];
        readonly RaycastHit[] hits = new RaycastHit[8];
        float shown;
        bool unseen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            material = null;
            box = null;
        }

        void Start()
        {
            car = GetComponent<CarController>();
            block = new MaterialPropertyBlock();
            if (!car || !Look()) enabled = false;
        }

        void LateUpdate()
        {
            if (!CarView.Seen(car))
            {
                unseen = true;
                return;
            }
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
            // back in the picture it lies there already
            shown = unseen ? want : Mathf.MoveTowards(shown, want, Time.deltaTime * 4f);
            unseen = false;
            if (shown <= 0.01f || float.IsInfinity(height)) return;

            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, normal);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(transform.up, normal);
            forward.Normalize();
            Vector3 right = Vector3.Cross(normal, forward);
            float spread = 1f + rise * 0.5f;
            Vector3 scale = transform.lossyScale;
            // room round the body for the soft edge
            var size = new Vector3(bounds.size.x * scale.x * spread + 0.7f, Slab * 2f, bounds.size.z * scale.z * spread + 0.7f);

            int tyres = 0;
            float widest = 0.1f;
            foreach (var wheel in car.Wheels)
            {
                if (tyres == MaxWheels) break;
                if (!wheel.visual || wheel.lost) continue;
                float radius = wheel.visualRadius > 0.05f ? wheel.visualRadius : car.WheelRadius;
                Vector3 at = wheel.visual.position - ground;
                float off = Mathf.Max(0f, Vector3.Dot(at, normal) - radius);
                wheels[tyres++] = new Vector4(Vector3.Dot(at, right), Vector3.Dot(at, forward), Mathf.Clamp01(1f - off / TyreReach), radius);
                widest = Mathf.Max(widest, radius);
            }
            for (; tyres < MaxWheels; tyres++) wheels[tyres] = Vector4.zero;

            block.SetVectorArray(WheelsId, wheels);
            block.SetVector(SizeId, new Vector4(size.x * 0.5f, size.z * 0.5f, Slab, DrawDistance));
            block.SetFloat(BodyId, shown);
            block.SetVector(TyreId, new Vector4(TyreStrength, widest * 0.42f, widest * 0.8f, 0f));
            var pose = Matrix4x4.TRS(ground, Quaternion.LookRotation(forward, normal), size);
            var look = new RenderParams(material)
            {
                matProps = block, layer = gameObject.layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
                worldBounds = new Bounds(ground, Vector3.one * size.magnitude),
            };
            Graphics.RenderMesh(look, box, 0, pose);
        }

        static bool Look()
        {
            if (!material)
            {
                var shader = Shader.Find("CarParty/Car Contact Shadow");
                if (!shader) return false;
                material = new Material(shader) { name = "CarContactShadow", hideFlags = HideFlags.DontSave };
            }
            if (!box) box = Box();
            return true;
        }

        /// <summary>A unit cube of eight corners, for a shape laid on the ground by the depth texture.</summary>
        internal static Mesh Box()
        {
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++) corners[i] = new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f);
            var mesh = new Mesh { name = "CarContactShadow", hideFlags = HideFlags.DontSave, vertices = corners };
            mesh.triangles = new[]
            {
                0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5,
            };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
