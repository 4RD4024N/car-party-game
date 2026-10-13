using CarParty.Cars;
using UnityEngine;

namespace CarParty.Cameras
{
    /// <summary>One camera for everybody: keeps a fixed angle and zooms to frame all active cars.</summary>
    [RequireComponent(typeof(Camera))]
    public class SharedCamera : MonoBehaviour
    {
        [SerializeField] Vector3 viewAngles = new(50f, 0f, 0f);
        [SerializeField] float padding = 8f;
        [SerializeField] float minDistance = 20f;
        [SerializeField] float maxDistance = 60f;
        [SerializeField] float smoothTime = 0.4f;

        [Header("No cars in play")]
        [SerializeField] Vector3 fallbackFocus = Vector3.zero;
        [SerializeField] float fallbackDistance = 45f;

        ChaseCamera chase;
        Camera cam;
        Vector3 focus;
        Vector3 focusVelocity;
        float distance;
        float distanceVelocity;
        float yaw, yawVelocity;
        readonly RaycastHit[] hits = new RaycastHit[16];

        void Awake()
        {
            cam = GetComponent<Camera>();
            chase = GetComponent<ChaseCamera>();
            if (!chase) chase = gameObject.AddComponent<ChaseCamera>();
            focus = fallbackFocus;
            distance = fallbackDistance;
            yaw = viewAngles.y;
        }

        void LateUpdate()
        {
            // The same camera has both drivers; only the chosen view writes its transform.
            if (chase && (!chase.enabled || (chase.IsSpectating && !chase.Target) || (chase.Mode != CarCameraMode.Overview && (chase.Target || chase.IsSpectating)))) return;
            Vector2 look = chase ? chase.LookAngles : Vector2.zero;
            GetTarget(out Vector3 targetFocus, out float targetDistance, out Transform followed);

            // Small arenas keep one fixed world angle; on a big map we swing in behind the followed car, so the
            // camera looks down the road instead of into the hillside next to it.
            float targetYaw = viewAngles.y;
            if (followed)
            {
                Vector3 forward = Vector3.ProjectOnPlane(followed.forward, Vector3.up);
                if (forward.sqrMagnitude > 0.01f) targetYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            }
            yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVelocity, 0.8f);
            Quaternion rotation = Quaternion.Euler(Mathf.Clamp(viewAngles.x + look.x, 15f, 80f), yaw + look.y, viewAngles.z);

            focus = Vector3.SmoothDamp(focus, targetFocus, ref focusVelocity, followed ? 0.15f : smoothTime);
            distance = Mathf.SmoothDamp(distance, targetDistance, ref distanceVelocity, smoothTime);

            Vector3 back = rotation * Vector3.back;
            // Cast from just above the cars so the road under them never counts as a wall.
            float clear = ClearDistance(focus + Vector3.up * 1.5f, back, distance);
            transform.SetPositionAndRotation(focus + back * clear + CameraShake.Offset, rotation);
        }

        /// <summary>How far the camera can sit from the focus before terrain or buildings get in between.</summary>
        float ClearDistance(Vector3 from, Vector3 direction, float wanted)
        {
            const float radius = 0.6f;
            int count = Physics.SphereCastNonAlloc(from, radius, direction, hits, wanted, ~0, QueryTriggerInteraction.Ignore);
            float clear = wanted;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance <= 0f) continue; // Started inside it (e.g. the focus is under a car): not a wall.
                var body = hit.collider.attachedRigidbody;
                if (body && body.GetComponent<CarController>()) continue;
                clear = Mathf.Min(clear, hit.distance - radius);
            }
            return Mathf.Max(2f, clear);
        }

        void GetTarget(out Vector3 targetFocus, out float targetDistance, out Transform followed)
        {
            followed = null;
            bool any = false;
            var bounds = new Bounds();
            foreach (var car in CarController.All)
            {
                if (!car.IsInWorld) continue;
                if (!any)
                {
                    bounds = new Bounds(car.transform.position, Vector3.zero);
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(car.transform.position);
                }
            }

            if (!any)
            {
                targetFocus = chase && chase.IsSpectating ? chase.LastFocus : fallbackFocus;
                targetDistance = fallbackDistance;
                return;
            }

            float radius = Mathf.Max(bounds.extents.x, bounds.extents.z) + padding;
            float halfVertical = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float halfHorizontal = Mathf.Atan(Mathf.Tan(halfVertical) * cam.aspect);
            float halfFov = Mathf.Min(halfVertical, halfHorizontal);

            targetFocus = bounds.center;
            targetDistance = radius / Mathf.Tan(halfFov);
            // On big maps (race tracks, the city) the field rarely fits: keep our own car framed instead of
            // hovering over an empty middle, and take in whoever is close to it.
            if (targetDistance > maxDistance && chase && chase.Target)
            {
                followed = chase.Target;
                Vector3 centre = followed.position;
                var near = new Bounds(centre, Vector3.zero);
                float reach = maxDistance * Mathf.Tan(halfFov) - padding;
                foreach (var car in CarController.All)
                {
                    if (!car.IsInWorld) continue;
                    Vector3 offset = car.transform.position - centre;
                    offset.y = 0f;
                    if (offset.magnitude <= reach) near.Encapsulate(car.transform.position);
                }
                targetFocus = near.center;
                targetDistance = (Mathf.Max(near.extents.x, near.extents.z) + padding) / Mathf.Tan(halfFov);
            }
            targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
        }
    }
}
