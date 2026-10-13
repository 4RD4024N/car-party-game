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

        void Awake()
        {
            cam = GetComponent<Camera>();
            chase = GetComponent<ChaseCamera>();
            if (!chase) chase = gameObject.AddComponent<ChaseCamera>();
            focus = fallbackFocus;
            distance = fallbackDistance;
        }

        void LateUpdate()
        {
            // The same camera has both drivers; only the chosen view writes its transform.
            if (chase && (!chase.enabled || (chase.IsSpectating && !chase.Target) || (chase.Mode != CarCameraMode.Overview && (chase.Target || chase.IsSpectating)))) return;
            Vector2 look = chase ? chase.LookAngles : Vector2.zero;
            Quaternion rotation = Quaternion.Euler(Mathf.Clamp(viewAngles.x + look.x, 15f, 80f), viewAngles.y + look.y, viewAngles.z);
            GetTarget(out Vector3 targetFocus, out float targetDistance);

            focus = Vector3.SmoothDamp(focus, targetFocus, ref focusVelocity, smoothTime);
            distance = Mathf.SmoothDamp(distance, targetDistance, ref distanceVelocity, smoothTime);

            transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance + CameraShake.Offset, rotation);
        }

        void GetTarget(out Vector3 targetFocus, out float targetDistance)
        {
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
            targetDistance = Mathf.Clamp(radius / Mathf.Tan(halfFov), minDistance, maxDistance);
        }
    }
}
