using System;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Lobby barrier: rises for a car approaching at a sensible speed, snaps off for a fast one and stays broken until reload; run per machine from visible cars, nothing synced</summary>
    public class LobbyBoomGate : MonoBehaviour
    {
        [SerializeField] Transform arm;
        [SerializeField] Vector3 along = Vector3.forward;
        [SerializeField] float length = 6f;
        [SerializeField] float openReach = 9f;
        [SerializeField] float breakSpeed = 8f;
        [SerializeField] float liftAngle = 82f;
        [SerializeField] float liftSpeed = 120f;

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
                float acrossGap = Vector3.Dot(offset, along);
                float ahead = Vector3.Dot(offset, side);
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
            if (!go.GetComponent<Collider>()) go.AddComponent<BoxCollider>();
            var body = go.AddComponent<Rigidbody>();
            body.mass = 12f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.linearVelocity = carVelocity * 0.55f + Vector3.up * 3.5f;
            body.angularVelocity = UnityEngine.Random.insideUnitSphere * 7f;
            Audio.SoundBank.PlayAt(Audio.SoundBank.Crunch, arm.position, 0.8f);
        }
    }
}
