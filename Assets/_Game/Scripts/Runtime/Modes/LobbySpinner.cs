using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A part that only turns to be looked at (the car wash's brushes): about the vertical through its origin, no body,
    /// no collider, the same on every machine.
    /// </summary>
    public class LobbySpinner : MonoBehaviour
    {
        [SerializeField] float degreesPerSecond = 240f;

        public float DegreesPerSecond
        {
            get => degreesPerSecond;
            set => degreesPerSecond = value;
        }

        void Update() => transform.Rotate(Vector3.up, degreesPerSecond * Time.deltaTime, Space.World);
    }
}
