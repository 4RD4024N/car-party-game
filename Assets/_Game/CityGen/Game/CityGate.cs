using CarParty.Cars;
using UnityEngine;

namespace CarParty.Cities.Game
{
    /// <summary>A car park's gate: the arm goes up for a car that comes near and down behind it; one that comes too fast breaks it off
    /// (its <see cref="CityKnockable"/>, back at the next countdown).</summary>
    [DisallowMultipleComponent]
    public class CityGate : MonoBehaviour
    {
        const float Near = 8.5f, Stay = 1.2f, Raised = 82f, Speed = 95f;

        [SerializeField] Transform arm;
        [SerializeField] CityKnockable breaks;
        float angle, openUntil, nextLook;

        public void Set(Transform pivot, CityKnockable knockable) => (arm, breaks) = (pivot, knockable);

        /// <summary>Its arm lies to its left or right.</summary>
        public void Setup(bool left)
        {
            if (left && arm) arm.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        void Update()
        {
            if (!arm || breaks && breaks.Loose) return;
            float now = Time.time;
            if (now >= nextLook)
            {
                nextLook = now + 0.1f;
                foreach (var car in CarController.All)
                    if (car && car.IsInWorld && (car.transform.position - transform.position).sqrMagnitude < Near * Near) openUntil = now + Stay;
            }
            float to = now < openUntil ? Raised : 0f;
            if (Mathf.Approximately(angle, to)) return;
            angle = Mathf.MoveTowards(angle, to, Speed * Time.deltaTime);
            arm.localRotation = Quaternion.Euler(0f, arm.localEulerAngles.y > 90f && arm.localEulerAngles.y < 270f ? 180f : 0f, 0f) * Quaternion.Euler(0f, 0f, angle);
        }
    }
}
