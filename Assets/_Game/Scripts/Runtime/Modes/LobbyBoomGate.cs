using System;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A lifting barrier in the lobby (the car park's and the test yard's gates): it rises for a car that comes up to it
    /// at a sensible speed and drops again once nobody is there; a car that comes at it fast snaps the arm off, which
    /// tumbles away and stays broken until the lobby loads again.
    /// <para>
    /// Every machine runs it from the cars it sees (their positions and speeds), so no state is synced: the arm has no
    /// collider while it is on its post (it never stops a car), only once it has broken off.
    /// </para>
    /// </summary>
    public class LobbyBoomGate : MonoBehaviour
    {
        [SerializeField] Transform arm;
        [SerializeField] Vector3 along = Vector3.forward;   // from the pivot to the arm's tip
        [SerializeField] float length = 6f;
        [SerializeField] float openReach = 9f;              // how far in front of / behind the arm a car opens it
        [SerializeField] float breakSpeed = 8f;             // m/s: faster than this into a closed arm, and it snaps
        [SerializeField] float liftAngle = 82f;
        [SerializeField] float liftSpeed = 120f;            // degrees a second

        Quaternion rest;
        float angle;
        bool broken;
        float nextScan;
        CarController[] cars = Array.Empty<CarController>();

        public void Configure(Transform armTransform, Vector3 direction, float armLength)
        {
            arm = armTransform;
            along = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            length = armLength;
        }

        void Start()
        {
            if (arm) rest = arm.rotation;
        }

        void Update()
        {
            if (broken || !arm) return;
            if (Time.time >= nextScan)
            {
                cars = FindObjectsByType<CarController>();
                nextScan = Time.time + 0.5f;
            }
            var side = Vector3.Cross(Vector3.up, along);
            var pivot = transform.position;
            var middle = pivot + along * (length * 0.5f);
            bool open = false;
            foreach (var car in cars)
            {
                if (!car || !car.isActiveAndEnabled) continue;
                var offset = car.transform.position - middle;
                if (Mathf.Abs(offset.y) > 2.5f) continue;
                float acrossGap = Vector3.Dot(offset, along);       // along the arm: is it in the gateway?
                float ahead = Vector3.Dot(offset, side);            // through the gateway: how far off the line?
                if (Mathf.Abs(acrossGap) > length * 0.5f + 0.6f) continue;
                float speed = car.Velocity.magnitude;
                if (Mathf.Abs(ahead) < 1.6f && angle < 35f && speed > breakSpeed)
                {
                    Break(car.Velocity);
                    return;
                }
                if (Mathf.Abs(ahead) < openReach) open = true;
            }
            angle = Mathf.MoveTowards(angle, open ? liftAngle : 0f, liftSpeed * Time.deltaTime);
            arm.rotation = Quaternion.AngleAxis(angle, Vector3.Cross(along, Vector3.up)) * rest;
        }

        void Break(Vector3 carVelocity)
        {
            broken = true;
            var go = arm.gameObject;
            if (!go.GetComponent<Collider>()) go.AddComponent<BoxCollider>();   // sized to the arm's mesh
            var body = go.AddComponent<Rigidbody>();
            body.mass = 12f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.linearVelocity = carVelocity * 0.55f + Vector3.up * 3.5f;
            body.angularVelocity = UnityEngine.Random.insideUnitSphere * 7f;
            Audio.SoundBank.PlayAt(Audio.SoundBank.Crunch, arm.position, 0.8f);
        }
    }
}
