using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.CombatGen.Game
{
    /// <summary>
    /// Each physics step, every car's body box stretched along this step's travel (and a little ahead): the railings it
    /// overlaps are offered the car's speed, before the solver meets them. Covers the cars this machine simulates and the
    /// other players' stand-ins alike, so a railing breaks on every screen.
    /// </summary>
    [DisallowMultipleComponent]
    public class RailingSweep : MonoBehaviour
    {
        const float Margin = 0.15f;
        const float Ahead = 2f;  // steps of travel looked ahead: break it before the hull meets it, not after the bounce

        static readonly Collider[] Hits = new Collider[16];
        readonly HashSet<BreakableRailing> seen = new();

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            foreach (var car in CarController.All)
            {
                if (!car || !car.IsInWorld) continue;
                var velocity = car.Velocity;
                if (!float.IsFinite(velocity.x + velocity.y + velocity.z) || velocity.sqrMagnitude < 4f) continue;
                var (center, half, rotation) = car.BodyBox(Margin);
                var travel = Quaternion.Inverse(rotation) * (velocity * dt * Ahead);
                center += rotation * (travel * 0.5f);
                half += new Vector3(Mathf.Abs(travel.x), Mathf.Abs(travel.y), Mathf.Abs(travel.z)) * 0.5f;
                int count = Physics.OverlapBoxNonAlloc(center, half, Hits, rotation, ~0, QueryTriggerInteraction.Ignore);
                seen.Clear();
                for (int i = 0; i < count; i++)
                {
                    var railing = Hits[i].GetComponent<BreakableRailing>();
                    if (railing && !railing.Broken && seen.Add(railing)) railing.TryBreak(car, velocity);
                }
            }
        }
    }
}
