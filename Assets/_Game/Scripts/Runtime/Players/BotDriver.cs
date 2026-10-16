using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>
    /// Drives a bot's car on the host: asks the current mode where to go (<see cref="GameMode.GetBotGoal"/>), follows
    /// the mode's road graph when there are buildings in the way, steers for the next point, holds about the speed the
    /// goal asks for (slower into turns), handbrakes round tight ones, boosts on straights, steers away from walls just
    /// ahead and backs out when stuck. Writes the result as the car's input, like a player's keys.
    /// </summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public class BotDriver : MonoBehaviour
    {
        const float Replan = 0.6f;
        const float WaypointReached = 7f;

        NetworkPlayer player;
        CarController car;
        List<Vector3> path = new();
        Vector3 pathTarget;
        float replanAt;
        float stuckFor, reverseUntil, reverseSteer;
        // Per-bot character, so a pack of bots doesn't move as one.
        float skill, wobbleSeed;

        void Awake()
        {
            player = GetComponent<NetworkPlayer>();
            car = GetComponent<CarController>();
            skill = Random.Range(0.85f, 1f);
            wobbleSeed = Random.Range(0f, 100f);
        }

        /// <summary>What it's doing, for debugging: path length, the next point and the last input.</summary>
        public string DebugState => $"pos {transform.position:F0} speed {car.ForwardSpeed:F1} path {path.Count} next {(path.Count > 0 ? path[0].ToString("F0") : "-")} input {lastInput.Throttle:F1}/{lastInput.Steer:F1}";

        CarInputState lastInput;
        bool muffle;

        void Update()
        {
            if (!player.IsSpawned || !player.IsBot) return;
            lastInput = Decide();
            player.SetBotInput(lastInput.WithMuffle(muffle));
        }

        CarInputState Decide()
        {
            var gm = GameManager.Instance;
            if (!gm || gm.State != GameState.Playing || !player.InputEnabled || !player.IsInWorld || !gm.Mode) return default;
            var goal = gm.Mode.GetBotGoal(player);
            muffle = goal.Active && goal.Muffle;
            if (!goal.Active) return default;

            Vector3 position = transform.position;
            Vector3 aim = NextPoint(gm.Mode.Navigation, position, goal.Target);
            Vector3 local = transform.InverseTransformPoint(aim);
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float distance = new Vector2(local.x, local.z).magnitude;
            float speed = car.ForwardSpeed;
            bool finalLeg = path.Count <= 1;

            // Backing out: stuck against something with the throttle down.
            if (Time.time < reverseUntil) return new CarInputState(-1f, reverseSteer, false, false);

            float steer = Mathf.Clamp(angle / 28f, -1f, 1f);
            steer += Avoidance();
            steer += (Mathf.PerlinNoise(wobbleSeed, Time.time * 0.3f) - 0.5f) * 0.1f;
            steer = Mathf.Clamp(steer, -1f, 1f);

            // Target well behind and slow: reverse round toward it.
            if (Mathf.Abs(angle) > 110f && Mathf.Abs(speed) < 4f && distance < 25f)
                return new CarInputState(-1f, -Mathf.Sign(angle), false, false);

            float wanted = finalLeg ? goal.Speed : Mathf.Max(goal.Speed, 14f);
            if (finalLeg && goal.Speed < 1f) wanted = Mathf.Clamp(distance * 0.6f - 1f, 0f, 14f); // ease in to a stop
            wanted = Mathf.Min(wanted, Mathf.Lerp(30f, 7f, Mathf.InverseLerp(15f, 90f, Mathf.Abs(angle)))) * skill;

            float throttle = speed < wanted - 1.5f ? 1f : speed > wanted + 2.5f ? -0.6f : 0.25f;
            if (wanted < 0.5f && Mathf.Abs(speed) < 1f) throttle = 0f;
            bool handbrake = Mathf.Abs(angle) > 65f && speed > 12f;
            bool boost = goal.Boost && Mathf.Abs(angle) < 10f && speed > 8f && distance > 12f;

            // Not moving for a while with the throttle down: something's in the way.
            stuckFor = throttle > 0.5f && Mathf.Abs(speed) < 1f && car.GroundedWheelCount > 0 ? stuckFor + Time.deltaTime : 0f;
            if (stuckFor > 1.3f)
            {
                stuckFor = 0f;
                reverseUntil = Time.time + 1.1f;
                reverseSteer = -Mathf.Sign(angle == 0f ? 1f : angle);
                replanAt = 0f;
            }
            return new CarInputState(throttle, steer, handbrake, boost);
        }

        Vector3 NextPoint(BotNavGraph graph, Vector3 position, Vector3 target)
        {
            if (graph == null)
            {
                path.Clear();
                path.Add(target);
                return target;
            }
            if (Time.time >= replanAt || (target - pathTarget).sqrMagnitude > 64f || path.Count == 0)
            {
                path = graph.Path(position, target);
                pathTarget = target;
                replanAt = Time.time + Replan;
            }
            while (path.Count > 1 && HorizontalDistance(path[0], position) < WaypointReached) path.RemoveAt(0);
            return path[0];
        }

        // A wall or a building just ahead: steer toward the freer side.
        float Avoidance()
        {
            Vector3 origin = transform.position + transform.up * 0.8f + transform.forward * 2f;
            float reach = Mathf.Clamp(Mathf.Abs(car.ForwardSpeed) * 0.6f, 4f, 14f);
            if (!Blocked(origin, transform.forward, reach)) return 0f;
            bool left = Blocked(origin, Quaternion.AngleAxis(-35f, transform.up) * transform.forward, reach);
            bool right = Blocked(origin, Quaternion.AngleAxis(35f, transform.up) * transform.forward, reach);
            if (left == right) return 0f;
            return left ? 0.8f : -0.8f;
        }

        static bool Blocked(Vector3 origin, Vector3 direction, float reach) =>
            Physics.Raycast(origin, direction, out RaycastHit hit, reach, ~0, QueryTriggerInteraction.Ignore)
            && !hit.rigidbody && hit.normal.y < 0.5f; // a wall, not a ramp

        static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
