using UnityEngine;

namespace CarParty.Fx
{
    public class DriftSpin : MonoBehaviour
    {
        [SerializeField] Vector3 axis = Vector3.forward;
        [SerializeField] float degreesPerSecond = 60f, phase;
        Quaternion baseRotation;

        public void Configure(Vector3 axis, float degreesPerSecond, float phase)
        {
            this.axis = axis;
            this.degreesPerSecond = degreesPerSecond;
            this.phase = phase;
        }

        void Awake() => baseRotation = transform.localRotation;

        void Update() => transform.localRotation = baseRotation * Quaternion.AngleAxis((PortClock.Now + phase) * degreesPerSecond % 360f, axis);
    }

    /// <summary>Swings to and fro about its own <see cref="axis"/>: a marshal's flag, a pumpjack's beam, a sheep's head.</summary>
}
