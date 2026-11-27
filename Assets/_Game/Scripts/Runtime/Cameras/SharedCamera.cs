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
        bool wasActive;
        Transform lastTarget;

        void Awake()
        {
            cam = GetComponent<Camera>();
            chase = GetComponent<ChaseCamera>();
            if (!chase) chase = gameObject.AddComponent<ChaseCamera>();
            focus = fallbackFocus;
            distance = fallbackDistance;
            yaw = viewAngles.y;
        }

        public void Snap()
        {
            if (!cam) cam = GetComponent<Camera>();
            if (!chase) chase = GetComponent<ChaseCamera>();
            GetTarget(out Vector3 targetFocus, out float targetDistance, out Transform followed);
            focus = targetFocus;
            distance = targetDistance;
            yaw = DesiredYaw(followed);
            focusVelocity = Vector3.zero;
            distanceVelocity = 0f;
            yawVelocity = 0f;
            lastTarget = followed;
        }

        float DesiredYaw(Transform followed)
        {
            if (followed)
            {
                Vector3 forward = Vector3.ProjectOnPlane(followed.forward, Vector3.up);
                if (forward.sqrMagnitude > 0.01f) return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            }
            return viewAngles.y;
        }

        void LateUpdate() => StepView();

        public void StepView()
        {
            if (!cam) cam = GetComponent<Camera>();
            if (!chase) chase = GetComponent<ChaseCamera>();
            // The same camera has both drivers; only the chosen view writes its transform.
            if (chase && (chase.ModeOverride || !chase.enabled || (chase.IsSpectating && !chase.Target)
                || (chase.Mode != CarCameraMode.Overview && (chase.Target || chase.IsSpectating))))
            {
                wasActive = false;
                return;
            }
            Vector2 look = chase ? chase.LookAngles : Vector2.zero;
            GetTarget(out Vector3 targetFocus, out float targetDistance, out Transform followed);
            float targetYaw = DesiredYaw(followed);

            if (!wasActive || followed != lastTarget || Vector3.Distance(focus, targetFocus) > 15f)
            {
                focus = targetFocus;
                distance = targetDistance;
                yaw = targetYaw;
                focusVelocity = Vector3.zero;
                distanceVelocity = 0f;
                yawVelocity = 0f;
            }
            wasActive = true;
            lastTarget = followed;

            yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVelocity, 0.45f);
            Quaternion rotation = Quaternion.Euler(Mathf.Clamp(viewAngles.x + look.x, 15f, 80f), yaw + look.y, viewAngles.z);

            focus = Vector3.SmoothDamp(focus, targetFocus, ref focusVelocity, followed ? 0.07f : smoothTime);
            distance = Mathf.SmoothDamp(distance, targetDistance, ref distanceVelocity, followed ? 0.25f : smoothTime);

            Vector3 back = rotation * Vector3.back;
            // Cast from just above the cars so the road under them never counts as a wall.
            float clear = CameraOcclusion.ClearDistance(focus + Vector3.up * 1.5f, back, distance, 2f);
            transform.SetPositionAndRotation(focus + back * clear + CameraShake.Offset, rotation * Quaternion.Euler(CameraShake.Tilt));
            if (chase) chase.ApplyModeTransition(Time.deltaTime);
        }

        void GetTarget(out Vector3 targetFocus, out float targetDistance, out Transform followed)
        {
            followed = chase ? chase.Target : null;
            float halfVertical = (cam ? cam.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad;
            float aspect = cam && cam.aspect > 0.01f ? cam.aspect : 16f / 9f;
            float halfHorizontal = Mathf.Atan(Mathf.Tan(halfVertical) * aspect);
            float halfFov = Mathf.Max(0.1f, Mathf.Min(halfVertical, halfHorizontal));

            if (followed)
            {
                Vector3 centre = followed.position;
                var near = new Bounds(centre, Vector3.zero);
                float reach = maxDistance * Mathf.Tan(halfFov) - padding;
                foreach (var car in CarController.All)
                {
                    if (!car || !car.IsInWorld) continue;
                    Vector3 offset = car.transform.position - centre;
                    offset.y = 0f;
                    if (offset.magnitude <= reach) near.Encapsulate(car.transform.position);
                }
                // Keep focus anchored on the followed car so distant cars never pull it off-centre.
                Vector3 pull = near.center - centre;
                pull.y = 0f;
                targetFocus = centre + Vector3.ClampMagnitude(pull * 0.25f, 3.5f);
                float nearRadius = Mathf.Max(near.extents.x, near.extents.z) * 0.55f + padding;
                targetDistance = Mathf.Clamp(nearRadius / Mathf.Tan(halfFov), minDistance, maxDistance);
                return;
            }

            bool any = false;
            var bounds = new Bounds();
            foreach (var car in CarController.All)
            {
                if (!car || !car.IsInWorld) continue;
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
            targetFocus = bounds.center;
            targetDistance = Mathf.Clamp(radius / Mathf.Tan(halfFov), minDistance, maxDistance);
        }
    }
}
