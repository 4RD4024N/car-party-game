using CarParty.Players;
using UnityEngine;

namespace CarParty.Cameras
{
    /// <summary>
    /// Third-person camera that follows a car from behind and swings with its heading.
    /// Online it switches to this machine's networked car.
    /// </summary>
    public class ChaseCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] float distance = 9f;
        [SerializeField] float height = 4f;
        [SerializeField] float lookHeight = 1f;
        [SerializeField] float positionSmoothTime = 0.15f;
        [SerializeField] float headingSharpness = 4f;
        [SerializeField] bool followLocalPlayer = true;

        Vector3 velocity;
        Vector3 heading;
        Vector3 smoothedPosition;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        void Start()
        {
            if (target) Snap();
        }

        void LateUpdate()
        {
            if (followLocalPlayer && NetworkPlayer.Local && target != NetworkPlayer.Local.transform)
            {
                target = NetworkPlayer.Local.transform;
                Snap();
            }
            if (!target) return;

            // Follow the car's flat heading, but ignore it while upside down or airborne-flipping.
            Vector3 forward = FlatForward();
            if (forward.sqrMagnitude > 0.01f)
                heading = Vector3.Slerp(heading, forward, 1f - Mathf.Exp(-headingSharpness * Time.deltaTime));

            smoothedPosition = Vector3.SmoothDamp(smoothedPosition, DesiredPosition(), ref velocity, positionSmoothTime);
            transform.position = smoothedPosition;
            transform.LookAt(target.position + Vector3.up * lookHeight);
            transform.position += CameraShake.Offset;
        }

        void Snap()
        {
            heading = FlatForward();
            velocity = Vector3.zero;
            transform.position = smoothedPosition = DesiredPosition();
            transform.LookAt(target.position + Vector3.up * lookHeight);
        }

        Vector3 FlatForward()
        {
            Vector3 forward = Vector3.ProjectOnPlane(target.forward, Vector3.up);
            return forward.sqrMagnitude > 0.01f ? forward.normalized : (heading.sqrMagnitude > 0f ? heading : Vector3.forward);
        }

        Vector3 DesiredPosition() => target.position - heading * distance + Vector3.up * height;
    }
}
