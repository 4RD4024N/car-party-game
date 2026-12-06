using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>Drives a bot's car on the host from the mode's goal (<see cref="GameMode.GetBotGoal"/>): road graph or arena map (<see cref="BotGrid"/>) routing, wall, edge, car and traffic avoidance, drift goals, stuck handling. Writes the car's input like a player's keys.</summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public class BotDriver : MonoBehaviour
    {
        const float Replan = 0.6f;
        const float WaypointReached = 7f;
        const float GridWaypointReached = 4f;
        /// <summary>Seconds without headway before the bot presses the reset key.</summary>
        const float NoHeadwayReset = 7f;
        /// <summary>m/s²: the braking it counts on to stop before a drop.</summary>
        const float PlanBrake = 8f;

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
        bool edgeDeadEnd;
        BotGrid grid;

        /// <summary>Route over the arena's map (off: straight at the goal; a test compares the two).</summary>
        public static bool UseMap = true;

        public int Unsticks { get; private set; }

        float skill, aggression, wobbleSeed;

        /// <summary>Share of the goal's top speed it drives at, by the room's <see cref="MatchRules.BotLevel"/>: 0.96 .. 1.03 normal, slower when easy, higher when hard.</summary>
        public float Skill => Level switch
        {
            MatchRules.BotDifficulty.Easy => Mathf.Lerp(0.72f, 0.82f, skill),
            MatchRules.BotDifficulty.Hard => Mathf.Lerp(1.02f, 1.08f, skill),
            _ => Mathf.Lerp(0.96f, 1.03f, skill),
        };

        static MatchRules.BotDifficulty Level => GameManager.Instance ? GameManager.Instance.Rules.Bots : MatchRules.BotDifficulty.Normal;

        /// <summary>Bot level's scale on reaction times in modes that time them: longer when easy, shorter when hard.</summary>
        public static float ReactionScale => Level switch
        {
            MatchRules.BotDifficulty.Easy => 1.7f,
            MatchRules.BotDifficulty.Hard => 0.65f,
            _ => 1f,
        };

        /// <summary>0 careful .. 1 reckless; modes read it to make some bots bolder.</summary>
        public float Aggression => aggression;

        void Awake()
        {
            player = GetComponent<NetworkPlayer>();
            car = GetComponent<CarController>();
            skill = Random.value;
            aggression = Mathf.Lerp(0.25f, 1f, Random.value);
            wobbleSeed = Random.Range(0f, 100f);
        }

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
            if (gm && gm.Mode && gm.State == GameState.Countdown && UseMap) BotGrid.For(gm.Mode, gm.RoundNumber);
            if (!gm || gm.State != GameState.Playing || !player.InputEnabled || !player.IsInWorld || !gm.Mode)
            {
                ResetProgress();
                return default;
            }
            var goal = gm.Mode.GetBotGoal(player);
            // the arena's hazard comes first
            DodgeHazard(ref goal);
            muffle = goal.Active && goal.Muffle;
            if (!goal.Active)
            {
                ResetProgress();
                return default;
            }

            Vector3 position = transform.position;
            grid = UseMap ? BotGrid.For(gm.Mode, gm.RoundNumber) : null;
            Vector3 aim = NextPoint(gm.Mode.Navigation, position, goal.Target);
            Vector3 local = transform.InverseTransformPoint(aim);
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float distance = new Vector2(local.x, local.z).magnitude;
            float speed = car.ForwardSpeed;
            bool finalLeg = path.Count <= 1;

            bool mindEdge = gm.Mode.BotsMindTheEdge;

            // backing out of a stuck spot, never backwards off a drop
            if (Time.time < reverseUntil)
            {
                if (mindEdge && DropBehind()) reverseUntil = 0f;
                else return new CarInputState(-1f, reverseSteer, false, false);
            }

            float steer = Mathf.Clamp(angle / 28f, -1f, 1f);
            steer += Avoidance(out float wallCap);
            if (goal.AvoidCars) steer += CarAvoidance(speed);
            // traffic is always kept clear of, and followed when it blocks
            steer += TrafficAvoidance(speed, out float trafficCap);
            if (!goal.Precise) steer += (Mathf.PerlinNoise(wobbleSeed, Time.time * 0.3f) - 0.5f) * 0.1f;
            steer = Mathf.Clamp(steer, -1f, 1f);

            // a drop ahead: turn for the ground and brake, whatever the goal says
            float edgeCap = float.MaxValue;
            bool edge = mindEdge && EdgeAhead(speed, gm.Mode.BotsMindGaps, out edgeCap);
            if (edge) steer = edgeSteer;
            // dead end (no ground ahead or to either side): creeping round would go over the edge, so back out if there is ground behind
            if (edge && edgeDeadEnd && !DropBehind()) return new CarInputState(-1f, 0f, false, false);

            // precise stop just past the point: back onto it slowly and straight, or within half a metre stop where it is
            bool preciseClose = goal.Precise && finalLeg && goal.Speed < 1f && distance < 2f;
            if (preciseClose && !edge && distance >= 0.5f && Mathf.Abs(angle) > 110f && !(mindEdge && DropBehind()))
                return new CarInputState(speed < -1.5f ? 0f : -0.4f, 0f, false, false);

            // target well behind and slow: reverse round toward it
            if (!preciseClose && !edge && Mathf.Abs(angle) > 110f && Mathf.Abs(speed) < 4f && distance < 25f && !(mindEdge && DropBehind()))
                return new CarInputState(-1f, -Mathf.Sign(angle), false, false);

            float wanted = finalLeg ? goal.Speed : Mathf.Max(goal.Speed, 16f);
            // ease in to a stop: a car's length short of the point, or right on it when precise
            if (finalLeg && goal.Speed < 1f)
                wanted = goal.Precise ? Mathf.Clamp(distance * 1.1f - 0.05f, 0f, 10f) : Mathf.Clamp(distance * 0.6f - 1f, 0f, 14f);
            wanted = Mathf.Min(wanted, Mathf.Lerp(34f, 8f, Mathf.InverseLerp(15f, 90f, Mathf.Abs(angle)))) * Skill;
            wanted = Mathf.Min(wanted, edgeCap);
            wanted = Mathf.Min(wanted, wallCap);
            wanted = Mathf.Min(wanted, trafficCap);
            if (edge) wanted = Mathf.Min(wanted, 4f);

            float throttle = speed < wanted - 1.5f ? 1f : speed > wanted + 2.5f ? -0.6f : 0.25f;
            // asked to stop: brake to a standstill, not creep
            if (wanted < 0.5f) throttle = speed > 0.6f ? -1f : speed < -0.6f ? 0.6f : 0f;
            if ((edge && speed > 6f) || speed > edgeCap + 4f) throttle = -1f;
            bool handbrake = !edge && Mathf.Abs(angle) > 65f && speed > 12f;
            // a ram keeps boosting into the hit; anything else lets go short of the point
            bool ram = finalLeg && goal.Speed >= 24f;
            bool boost = !edge && goal.Boost && Mathf.Abs(angle) < Mathf.Lerp(8f, 16f, aggression) && speed > 8f && distance > (ram ? 3f : 10f)
                         && speed < edgeCap - 3f && speed < wallCap - 3f;

            if (goal.Drift && !edge) Drift(angle, speed, ref throttle, ref steer, ref handbrake, ref boost);

            stuckFor = throttle > 0.5f && Mathf.Abs(speed) < 1f && car.GroundedWheelCount > 0 ? stuckFor + Time.deltaTime : 0f;
            if (stuckFor > 1.3f)
            {
                stuckFor = 0f;
                Unsticks++;
                reverseUntil = Time.time + 1.1f;
                reverseSteer = -Mathf.Sign(angle == 0f ? 1f : angle);
                replanAt = 0f;
            }

            // getting nowhere for long while meaning to go somewhere (hung on a wall, wedged under a car): press reset like a player; the mode decides what it does
            if ((position - progressAnchor).sqrMagnitude > 16f) ResetProgress();
            // even near its next point: wedged a few metres short, it would sit there for good
            else if (wanted > 4f && distance > 4f && Time.time - progressSince > NoHeadwayReset && Time.time - lastResetAsk > 10f)
            {
                lastResetAsk = Time.time;
                ResetProgress();
                gm.OnRespawnRequested(player);
            }
            return new CarInputState(throttle, steer, handbrake, boost);
        }

        /// <summary>Reads the live hazard like a player reads its warning: leave a falling container's ring, step off a boulder's line, lean upwind in a gust.</summary>
        void DodgeHazard(ref BotGoal goal)
        {
            var net = PartyModeNet.Instance;
            if (!net || !net.IsSpawned) return;
            var hazard = net.Hazard;
            if (hazard.Kind == ArenaHazard.None) return;
            float t = (float)(net.ServerNow - hazard.StartsAt);
            if (t < -hazard.Warn || t > hazard.Duration + 0.3f) return;
            Vector3 position = transform.position;

            switch (hazard.Kind)
            {
                case ArenaHazard.Drop:
                case ArenaHazard.Shell:
                {
                    Vector3 off = Flat(position - hazard.B);
                    float clear = hazard.Size + 3.5f;
                    if (off.magnitude < clear)
                    {
                        Vector3 away = off.sqrMagnitude > 0.25f ? off.normalized : Flat(transform.forward).normalized;
                        goal = BotGoal.DriveTo(hazard.B + away * (hazard.Size + 10f), 22f, boost: true);
                        return;
                    }
                    // outside it, the goal is kept round its edge
                    Vector3 toGoal = Flat(goal.Target - hazard.B);
                    if (goal.Active && toGoal.magnitude < clear) goal.Target = hazard.B + (toGoal.sqrMagnitude > 0.25f ? toGoal.normalized : off.normalized) * (clear + 2f);
                    return;
                }
                case ArenaHazard.Boulder:
                {
                    Vector3 line = Flat(hazard.B - hazard.A);
                    float length = line.magnitude;
                    if (length < 0.1f) return;
                    Vector3 along = line / length;
                    Vector3 side = Vector3.Cross(Vector3.up, along);
                    Vector3 rel = Flat(position - hazard.A);
                    float onLine = Vector3.Dot(rel, along);
                    float across = Vector3.Dot(rel, side);
                    float rolled = Mathf.Clamp01(t / Mathf.Max(0.1f, hazard.Duration)) * length;
                    // on its line, ahead or level: get off to the side it already leans
                    bool inWay = Mathf.Abs(across) < hazard.Size * 0.5f + 3f && onLine > rolled - hazard.Size;
                    if (!inWay) return;
                    float sign = across >= 0f ? 1f : -1f;
                    goal = BotGoal.DriveTo(position + side * sign * 14f + along * 2f, 20f, boost: true);
                    return;
                }
                case ArenaHazard.Gust:
                {
                    if (!goal.Active || t < 0f) return;
                    Vector3 off = Flat(position - hazard.A);
                    if (off.magnitude > hazard.Size) return;
                    Vector3 wind = Flat(hazard.B);
                    if (wind.sqrMagnitude < 0.01f) return;
                    goal.Target -= wind.normalized * 9f;
                    return;
                }
            }
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        void ResetProgress()
        {
            progressAnchor = transform.position;
            progressSince = Time.time;
        }

        // a short handbrake pull kicks the rear out into a bend, then throttle holds the slide; steering for the next point is opposite lock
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
            if (graph == null && grid == null)
            {
                path.Clear();
                path.Add(target);
                return target;
            }
            if (Time.time >= replanAt || (target - pathTarget).sqrMagnitude > 64f || path.Count == 0)
            {
                path = graph != null ? graph.Path(position, target) : grid.Path(position, target);
                pathTarget = target;
                replanAt = Time.time + Replan;
            }
            float reached = graph != null ? WaypointReached : GridWaypointReached;
            while (path.Count > 1 && HorizontalDistance(path[0], position) < reached) path.RemoveAt(0);
            return path[0];
        }

        /// <summary>A wall just ahead: steer toward the freer side (the wider look decides when both are shut), harder the closer; <paramref name="speedCap"/> is the speed it can still stop from.</summary>
        float Avoidance(out float speedCap)
        {
            speedCap = float.MaxValue;
            Vector3 origin = transform.position + transform.up * 0.8f + transform.forward * 2f;
            float reach = Mathf.Clamp(Mathf.Abs(car.ForwardSpeed) * 0.7f, 5f, 18f);
            float ahead = Free(origin, transform.forward, reach);
            if (ahead >= reach) return 0f;
            if (car.ForwardSpeed > 0f) speedCap = Mathf.Sqrt(2f * PlanBrake * Mathf.Max(0f, ahead - 2f)) + 2f;
            float left = Free(origin, Quaternion.AngleAxis(-35f, transform.up) * transform.forward, reach)
                         + 0.5f * Free(origin, Quaternion.AngleAxis(-75f, transform.up) * transform.forward, reach);
            float right = Free(origin, Quaternion.AngleAxis(35f, transform.up) * transform.forward, reach)
                          + 0.5f * Free(origin, Quaternion.AngleAxis(75f, transform.up) * transform.forward, reach);
            if (Mathf.Abs(left - right) < 0.5f) return 0f;
            float close = 1f - ahead / reach;
            return (left > right ? -1f : 1f) * Mathf.Lerp(0.5f, 1f, close);
        }

        // distance to a wall that way, or reach if none
        static float Free(Vector3 origin, Vector3 direction, float reach) =>
            Physics.Raycast(origin, direction, out RaycastHit hit, reach, ~0, QueryTriggerInteraction.Ignore)
            && !hit.rigidbody && hit.normal.y < 0.5f ? hit.distance : reach;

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

        /// <summary>Street cars (<see cref="TrafficCar"/>) in the lane ahead: a nudge toward the free side, and <paramref name="speedCap"/> to follow one right in front that cannot be passed in time.</summary>
        float TrafficAvoidance(float speed, out float speedCap)
        {
            speedCap = float.MaxValue;
            if (TrafficCar.All.Count == 0) return 0f;
            float reach = Mathf.Clamp(Mathf.Abs(speed) * 1.2f, 8f, 28f);
            float push = 0f;
            foreach (var other in TrafficCar.All)
            {
                if (!other) continue;
                Vector3 l = transform.InverseTransformPoint(other.transform.position);
                // ignore other levels (the traffic hunt's expressway)
                if (Mathf.Abs(l.y) > 3f) continue;
                if (l.z < 1f || l.z > reach || Mathf.Abs(l.x) > 3.6f) continue;
                float strength = (1f - l.z / reach) * (1f - Mathf.Abs(l.x) / 3.6f);
                push += (l.x >= 0f ? -1f : 1f) * strength * 1.6f;
                // right in its path and close: no room to swerve, so follow at its speed and keep a gap (only speed the bot's way counts)
                if (Mathf.Abs(l.x) < 1.8f && l.z < 14f)
                {
                    float along = Mathf.Max(0f, other.Speed * Vector3.Dot(other.transform.forward, transform.forward));
                    speedCap = Mathf.Min(speedCap, along + Mathf.Max(0f, l.z - 5f) * 0.8f);
                }
            }
            return Mathf.Clamp(push, -1f, 1f);
        }

        /// <summary>
        /// No ground a little way ahead (further the faster it goes): true, with <see cref="edgeSteer"/> toward the side with ground.
        /// A car just ahead does not count; off the ground it does not look. A drop within braking distance sets <paramref name="speedCap"/>.
        /// With <paramref name="gaps"/> a narrower hole is a drop too, and no ground ahead or to either side is a dead end (<see cref="edgeDeadEnd"/>).
        /// </summary>
        bool EdgeAhead(float speed, bool gaps, out float speedCap)
        {
            speedCap = float.MaxValue;
            edgeDeadEnd = false;
            if (car.GroundedWheelCount == 0) return false;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) return false;
            forward.Normalize();
            float look = Mathf.Clamp(Mathf.Abs(speed) * 0.55f, 3.5f, 14f);
            Vector3 position = transform.position;
            if (speed > 6f)
            {
                float reach = Mathf.Min(speed * speed / (2f * PlanBrake) + 5f, 36f);
                for (float d = 3.5f; d <= reach; d += 3f)
                {
                    if (Ground(position + forward * d)) continue;
                    speedCap = Mathf.Sqrt(2f * PlanBrake * Mathf.Max(0f, d - 3.5f)) + 3f;
                    if (CarJustAhead(9f)) speedCap = Mathf.Max(speedCap, 9f);
                    break;
                }
            }
            if (GroundTo(position, forward, look, gaps) || CarJustAhead(look)) return false;
            bool left = GroundTo(position, Quaternion.Euler(0f, -50f, 0f) * forward, look * 0.8f, gaps);
            bool right = GroundTo(position, Quaternion.Euler(0f, 50f, 0f) * forward, look * 0.8f, gaps);
            if (left != right) edgeSteer = left ? -1f : 1f;
            edgeDeadEnd = gaps && !left && !right;
            return true;
        }

        // ground at that distance and, minding gaps, under every stretch of the way: a narrower hole is a drop all the same
        bool GroundTo(Vector3 from, Vector3 direction, float distance, bool allTheWay)
        {
            if (allTheWay)
            {
                const float Nose = 2.5f, Step = 2f;
                for (float d = Nose; d < distance; d += Step)
                    if (!Ground(from + direction * d)) return false;
            }
            return Ground(from + direction * distance);
        }

        // no ground behind the tail: backing up would go off
        bool DropBehind()
        {
            if (car.GroundedWheelCount == 0) return false;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) return false;
            return !Ground(transform.position - forward.normalized * 4.5f);
        }

        bool Ground(Vector3 point)
        {
            if (!Physics.Raycast(point + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 7.5f, ~0, QueryTriggerInteraction.Ignore))
                return false;
            return hit.rigidbody != car.Body && hit.normal.y > 0.4f;
        }

        static readonly RaycastHit[] UnderHits = new RaycastHit[8];

        /// <summary>Fixed ground (not a car or prop) under a point: past an edge there is none.</summary>
        public static bool FixedGroundUnder(Vector3 point)
        {
            int n = Physics.RaycastNonAlloc(point + Vector3.up * 1.5f, Vector3.down, UnderHits, 4.5f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!UnderHits[i].collider.attachedRigidbody && UnderHits[i].normal.y > 0.4f) return true;
            return false;
        }

        // a car just ahead and still on the ground: one already going over the edge is no reason to keep driving
        bool CarJustAhead(float reach)
        {
            foreach (var other in CarController.All)
            {
                if (!other || other == car || !other.IsInWorld) continue;
                Vector3 l = transform.InverseTransformPoint(other.transform.position);
                if (l.z > 0.5f && l.z < Mathf.Min(reach, 9f) && Mathf.Abs(l.x) < 2.2f && Mathf.Abs(l.y) < 1.2f
                    && FixedGroundUnder(other.transform.position)) return true;
            }
            return false;
        }

        static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
