using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The life of the derby's figure-8 farm, on every machine alike and only looks: the wind pump's wheel turning, gusting a
    /// little, and crows wheeling over the silos. Nothing here touches a car, so nothing needs syncing.
    /// </summary>
    public sealed class DerbyFarmEightMotion : MonoBehaviour
    {
        struct Crow
        {
            public Transform transform;
            public Vector3 middle;
            public float radius, speed, phase;
        }

        Transform wheel;
        Quaternion wheelRest;
        float wheelAngle;
        readonly List<Crow> crows = new();

        public void SetWheel(Transform t)
        {
            wheel = t;
            wheelRest = t.localRotation;
        }

        public void AddCrow(Transform t, Vector3 middle, float radius, float speed, float phase) =>
            crows.Add(new Crow { transform = t, middle = middle, radius = radius, speed = speed, phase = phase });

        void Update()
        {
            float now = Time.time;
            if (wheel)
            {
                wheelAngle += (70f + 40f * Mathf.PerlinNoise(now * 0.12f, 3.7f)) * Time.deltaTime;
                wheel.localRotation = wheelRest * Quaternion.AngleAxis(wheelAngle, Vector3.forward);
            }
            foreach (var crow in crows)
            {
                if (!crow.transform) continue;
                float a = now * crow.speed + crow.phase;
                float sign = Mathf.Sign(crow.speed);
                Vector3 at = crow.middle + new Vector3(Mathf.Cos(a) * crow.radius, Mathf.Sin(a * 0.7f + crow.phase) * 1.6f, Mathf.Sin(a) * crow.radius);
                Vector3 heading = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * sign;
                // Banked into the turn, its wings tipping as it flaps.
                crow.transform.SetPositionAndRotation(at, Quaternion.LookRotation(heading) * Quaternion.Euler(0f, 0f, sign * 18f + Mathf.Sin(now * 7f + crow.phase) * 10f));
            }
        }
    }
}
