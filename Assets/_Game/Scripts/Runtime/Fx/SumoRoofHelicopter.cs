using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// Gökdelen Tepesi's news helicopter: circles the tower at a distance (this object is the circle's centre), banked
    /// into the turn and bobbing a little, its rotors turning. Decoration only, on each machine's own clock.
    /// </summary>
    public class SumoRoofHelicopter : MonoBehaviour
    {
        [SerializeField] Transform body;
        [SerializeField] Transform mainRotor, tailRotor;
        [SerializeField] float radius = 85f, degreesPerSecond = 7f, bob = 3f, bank = 14f, rotorSpeed = 1100f;

        Quaternion mainRest = Quaternion.identity, tailRest = Quaternion.identity;

        public void Configure(Transform body, Transform mainRotor, Transform tailRotor, float radius, float degreesPerSecond)
        {
            this.body = body;
            this.mainRotor = mainRotor;
            this.tailRotor = tailRotor;
            this.radius = radius;
            this.degreesPerSecond = degreesPerSecond;
        }

        void Awake()
        {
            if (mainRotor) mainRest = mainRotor.localRotation;
            if (tailRotor) tailRest = tailRotor.localRotation;
        }

        void Update()
        {
            if (!body) return;
            float t = Time.time;
            float a = t * degreesPerSecond * Mathf.Deg2Rad;
            body.localPosition = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(t * 0.35f) * bob, Mathf.Sin(a) * radius);
            // Moving along the circle: the tangent ahead, the nose a little down, rolled into the turn.
            var ahead = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(degreesPerSecond);
            body.localRotation = Quaternion.LookRotation(ahead, Vector3.up) * Quaternion.Euler(4f, 0f, bank * Mathf.Sign(degreesPerSecond));
            float spin = t * rotorSpeed % 360f;
            if (mainRotor) mainRotor.localRotation = mainRest * Quaternion.AngleAxis(spin, Vector3.up);
            if (tailRotor) tailRotor.localRotation = tailRest * Quaternion.AngleAxis(spin * 1.6f, Vector3.right);
        }
    }
}
