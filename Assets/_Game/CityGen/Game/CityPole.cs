using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.Cities.Game
{
    /// <summary>A street lamp or traffic light a car can run down (<see cref="CityKnockable"/>): its lights go out while it lies there. In a file of its
    /// own: prefabs lose a component that shares one.</summary>
    [DisallowMultipleComponent]
    public class CityPole : MonoBehaviour
    {
        /// <summary>A car faster than this (m/s) takes the foot along and the top comes down behind it; slower, it is pushed over.</summary>
        const float Swept = 9f;

        static readonly int GlowDay = Shader.PropertyToID("_GlowDay"), GlowNight = Shader.PropertyToID("_GlowNight");
        static MaterialPropertyBlock dark;

        [Tooltip("What its head and arm lie on once it is down: a standing pole is solid only where a car meets it.")]
        [SerializeField] GameObject fallen;

        public bool Down { get; private set; }

        public void Set(GameObject lies) => fallen = lies;

        /// <summary>Its lights out and its head solid, before it gets its body; or all as it stood.</summary>
        public void Out(bool down)
        {
            Down = down;
            if (fallen) fallen.SetActive(down);
            if (TryGetComponent(out TrackFloodlight flood))
            {
                flood.enabled = !down;
                if (down && flood.Lamp) flood.Lamp.enabled = false;
            }
            if (TryGetComponent(out CitySignal signal)) signal.Out(down);
            if (dark == null)
            {
                dark = new MaterialPropertyBlock();
                dark.SetFloat(GlowDay, 0f);
                dark.SetFloat(GlowNight, 0f);
            }
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) r.SetPropertyBlock(down ? dark : null);
        }

        /// <summary>Off a little faster than the car, or the car would knock it again in the next step and set it whirling (<see cref="Impact.LightProp"/>).</summary>
        public static void Topple(Rigidbody body, Vector3 velocity, float aside, float turn)
        {
            body.maxAngularVelocity = 4f;
            body.linearVelocity = velocity * 1.12f + Vector3.Cross(Vector3.up, velocity.normalized) * (aside * 0.8f) + Vector3.up * 1.2f;
            body.angularVelocity = Spin(velocity) + Vector3.up * (turn * 0.8f);
        }

        /// <summary>How it goes over: torn off at the foot, turning about its middle, in the plane the car drives in.</summary>
        public static Vector3 Spin(Vector3 velocity)
        {
            velocity.y = 0f;
            float speed = velocity.magnitude;
            var axis = Vector3.Cross(velocity.normalized, Vector3.up);
            return axis * (speed > Swept ? Mathf.Min(speed * 0.13f, 3.2f) : -1.5f);
        }
    }
}
