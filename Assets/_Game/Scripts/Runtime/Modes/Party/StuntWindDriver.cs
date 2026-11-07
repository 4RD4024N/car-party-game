using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The ambient life of <see cref="StuntWindTrack"/>, all cosmetic and none of it networked: the rotors and fans turning,
    /// gulls wheeling, the sea's slow breath. All the maps stand in the world at once, so with the camera elsewhere the farm
    /// is simply switched off, here on a parent that stays on.
    /// </summary>
    public class StuntWindDriver : MonoBehaviour
    {
        struct Spinner
        {
            public Transform transform;
            public Quaternion rest;
            public Vector3 axis;
            public float speed, phase;
        }

        struct Flyer
        {
            public Transform transform;
            public Vector3 centre;
            public float radius, rate, phase;
        }

        struct Bobber
        {
            public Transform transform;
            public Vector3 rest;
            public float height, rate;
        }

        readonly List<Spinner> spinners = new();
        readonly List<Flyer> flyers = new();
        readonly List<Bobber> bobbers = new();

        Transform farm;
        Vector3 middle;
        float reachSqr;

        /// <summary>The farm's root, shown only with the camera within <paramref name="reach"/> of <paramref name="centre"/>.</summary>
        public void Configure(Transform root, Vector3 centre, float reach)
        {
            farm = root;
            middle = centre;
            reachSqr = reach * reach;
        }

        public void Spin(Transform pivot, Vector3 axis, float degreesPerSecond, float phase) =>
            spinners.Add(new Spinner { transform = pivot, rest = pivot.localRotation, axis = axis, speed = degreesPerSecond, phase = phase });

        public void Orbit(Transform flyer, Vector3 centre, float radius, float radiansPerSecond, float phase) =>
            flyers.Add(new Flyer { transform = flyer, centre = centre, radius = radius, rate = radiansPerSecond, phase = phase });

        public void Bob(Transform thing, float height, float radiansPerSecond) =>
            bobbers.Add(new Bobber { transform = thing, rest = thing.localPosition, height = height, rate = radiansPerSecond });

        void Update()
        {
            var cam = Camera.main;
            if (!farm) return;
            bool near = cam && (cam.transform.position - middle).sqrMagnitude < reachSqr;
            if (farm.gameObject.activeSelf != near) farm.gameObject.SetActive(near);
            if (!near) return;

            float time = Time.time;
            foreach (var s in spinners)
                if (s.transform) s.transform.localRotation = s.rest * Quaternion.AngleAxis(s.phase + time * s.speed, s.axis);
            foreach (var f in flyers)
            {
                if (!f.transform) continue;
                float a = f.phase + time * f.rate;
                Vector3 at = f.centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * f.radius + Vector3.up * (Mathf.Sin(a * 3.1f) * 1.6f);
                // Along its circle, the way it is going; dipped a little into the turn.
                Vector3 along = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(f.rate);
                float lean = -Mathf.Sign(f.rate) * 14f;
                f.transform.SetPositionAndRotation(at, Quaternion.LookRotation(along) * Quaternion.Euler(0f, 0f, lean));
            }
            foreach (var b in bobbers)
                if (b.transform) b.transform.localPosition = b.rest + Vector3.up * (Mathf.Sin(time * b.rate) * b.height);
        }
    }
}
