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
    /// ahead and backs out when stuck. It also looks at the ground ahead in arenas with drops (it brakes and turns
    /// before an edge or a hole rather than over it), steers round the cars in its way when the goal says so, slides
    /// through the bends for a drift goal, and asks to be put back (the reset key) when it gets nowhere for long.
    /// Writes the result as the car's input, like a player's keys.
    /// </summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public class BotDriver : MonoBehaviour
    {
        const float Replan = 0.6f;
        const float WaypointReached = 7f;
        /// <summary>Seconds without getting anywhere (while trying) before the bot presses the reset key.</summary>
        const float NoHeadwayReset = 7f;

        NetworkPlayer player;
        CarController car;
        List<Vector3> path = new();
        Vector3 pathTarget;
        float replanAt;
        float stuckFor, reverseUntil, reverseSteer;
        Vector3 progressAnchor;
        float progressSince, lastResetAsk = float.NegativeInfinity;
        float driftKickUntil, nextDriftKick;
        float edgeSteer = 1f;
        // Per-bot character, so a pack of bots doesn't move as one.
        float skill, aggression, wobbleSeed;

        /// <summary>How well it drives: its top speeds are this share of what the goal asks (0.85 .. 1).</summary>
        public float Skill => skill;

        /// <summary>Its temper, 0 careful .. 1 reckless: modes read it to make some bots bolder than others.</summary>
        public float Aggression => aggression;

        void Awake()
        {
            player = GetComponent<NetworkPlayer>();
            car = GetComponent<CarController>();
            skill = Random.Range(0.85f, 1f);
            aggression = Random.value;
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
            if (!gm || gm.State != GameState.Playing || !player.InputEnabled || !player.IsInWorld || !gm.Mode)
            {
                ResetProgress();
                return default;
            }
            var goal = gm.Mode.GetBotGoal(player);
            muffle = goal.Active && goal.Muffle;
            if (!goal.Active)
            {
                ResetProgress();
                return default;
            }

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
            if (goal.AvoidCars) steer += CarAvoidance(speed);
            steer += (Mathf.PerlinNoise(wobbleSeed, Time.time * 0.3f) - 0.5f) * 0.1f;
            steer = Mathf.Clamp(steer, -1f, 1f);

            // A drop ahead (the floor's edge, a hole in it): turn for the ground and brake, whatever the goal says.
            bool edge = gm.Mode.BotsMindTheEdge && EdgeAhead(speed);
            if (edge) steer = edgeSteer;

            // Target well behind and slow: reverse round toward it.
            if (!edge && Mathf.Abs(angle) > 110f && Mathf.Abs(speed) < 4f && distance < 25f)
                return new CarInputState(-1f, -Mathf.Sign(angle), false, false);

            float wanted = finalLeg ? goal.Speed : Mathf.Max(goal.Speed, 14f);
            if (finalLeg && goal.Speed < 1f) wanted = Mathf.Clamp(distance * 0.6f - 1f, 0f, 14f); // ease in to a stop
            wanted = Mathf.Min(wanted, Mathf.Lerp(30f, 7f, Mathf.InverseLerp(15f, 90f, Mathf.Abs(angle)))) * skill;
            if (edge) wanted = Mathf.Min(wanted, 4f);

            float throttle = speed < wanted - 1.5f ? 1f : speed > wanted + 2.5f ? -0.6f : 0.25f;
            // Asked to stop: brake to a standstill (not creep), then let the hold brake keep it there.
            if (wanted < 0.5f) throttle = speed > 0.6f ? -1f : speed < -0.6f ? 0.6f : 0f;
            if (edge && speed > 6f) throttle = -1f;
            bool handbrake = !edge && Mathf.Abs(angle) > 65f && speed > 12f;
            bool boost = !edge && goal.Boost && Mathf.Abs(angle) < 10f && speed > 8f && distance > 12f;

            if (goal.Drift && !edge) Drift(angle, speed, ref throttle, ref steer, ref handbrake, ref boost);

            // Not moving for a while with the throttle down: something's in the way.
            stuckFor = throttle > 0.5f && Mathf.Abs(speed) < 1f && car.GroundedWheelCount > 0 ? stuckFor + Time.deltaTime : 0f;
            if (stuckFor > 1.3f)
            {
                stuckFor = 0f;
                reverseUntil = Time.time + 1.1f;
                reverseSteer = -Mathf.Sign(angle == 0f ? 1f : angle);
                replanAt = 0f;
            }

            // Getting nowhere for long while it means to go somewhere (hung on a wall, wedged under another car):
            // the reset key, as a player would press it. The mode decides where that puts it (or ignores it).
            if ((position - progressAnchor).sqrMagnitude > 16f) ResetProgress();
            else if (wanted > 4f && distance > 12f && Time.time - progressSince > NoHeadwayReset && Time.time - lastResetAsk > 10f)
            {
                lastResetAsk = Time.time;
                ResetProgress();
                gm.OnRespawnRequested(player);
            }
            return new CarInputState(throttle, steer, handbrake, boost);
        }

        void ResetProgress()
        {
            progressAnchor = transform.position;
            progressSince = Time.time;
        }

        // A drift goal: a short pull of the handbrake to kick the rear out into a bend, then the throttle held to keep it
        // sliding (the drift setup holds a power slide), steering for the next point - which, with the nose turned in
        // past the line, is opposite lock.
        void Drift(float angle, float speed, ref float throttle, ref float steer, ref bool handbrake, ref bool boost)
        {
            if (speed < 9f) return;
            bool sliding = car.Sim != null && car.Sim.DriftBlend > 0.3f;
            if (!sliding && Mathf.Abs(angle) > 16f && Time.time >= nextDriftKick)
            {
                driftKickUntil = Time.time + Mathf.Lerp(0.16f, 0.32f, aggression);
                nextDriftKick = Time.time + Random.Range(0.8f, 1.4f);
            }
            handbrake = Time.time < driftKickUntil;
            if (sliding || handbrake)
            {
                throttle = Mathf.Max(throttle, Mathf.Lerp(0.7f, 0.95f, aggression));
                steer = Mathf.Clamp(angle / 38f, -1f, 1f);
                boost = false;
            }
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

        // Other cars ahead in the lane it is about to take: a nudge toward the side they leave free.
        float CarAvoidance(float speed)
        {
            float reach = Mathf.Clamp(Mathf.Abs(speed) * 0.9f, 6f, 20f);
            float push = 0f;
            foreach (var other in CarController.All)
            {
                if (!other || other == car || !other.IsInWorld) continue;
                Vector3 l = transform.InverseTransformPoint(other.transform.position);
                if (l.z < 1f || l.z > reach || Mathf.Abs(l.x) > 3.2f) continue;
                float strength = (1f - l.z / reach) * (1f - Mathf.Abs(l.x) / 3.2f);
                push += (l.x >= 0f ? -1f : 1f) * strength * 1.3f;
            }
            return Mathf.Clamp(push, -0.9f, 0.9f);
        }

        /// <summary>
        /// No ground a little way ahead (further the faster it goes): true, with <see cref="edgeSteer"/> toward the side
        /// that has ground. A car just ahead does not count - a bot ramming it into the void stops once it is gone.
        /// Off the ground (a jump) it does not look.
        /// </summary>
        bool EdgeAhead(float speed)
        {
            if (car.GroundedWheelCount == 0) return false;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) return false;
            forward.Normalize();
            float look = Mathf.Clamp(Mathf.Abs(speed) * 0.55f, 3.5f, 14f);
            Vector3 position = transform.position;
            if (Ground(position + forward * look) || CarJustAhead(look)) return false;
            bool left = Ground(position + Quaternion.Euler(0f, -50f, 0f) * forward * (look * 0.8f));
            bool right = Ground(position + Quaternion.Euler(0f, 50f, 0f) * forward * (look * 0.8f));
            if (left != right) edgeSteer = left ? -1f : 1f; // else: keep turning the way it last turned
            return true;
        }

        bool Ground(Vector3 point)
        {
            if (!Physics.Raycast(point + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 7.5f, ~0, QueryTriggerInteraction.Ignore))
                return false;
            return hit.rigidbody != car.Body && hit.normal.y > 0.4f;
        }

        bool CarJustAhead(float reach)
        {
            foreach (var other in CarController.All)
            {
                if (!other || other == car || !other.IsInWorld) continue;
                Vector3 l = transform.InverseTransformPoint(other.transform.position);
                if (l.z > 0.5f && l.z < Mathf.Min(reach, 9f) && Mathf.Abs(l.x) < 2.2f) return true;
            }
            return false;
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
