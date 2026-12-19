using CarParty.Players;
using UnityEngine;

namespace CarParty.Cameras.Studio
{
    /// <summary>The studio camera's shots, in the order of their number keys (1..9, 0). Game: the driving camera on the filmed car, its views by the Camera key.</summary>
    public enum StudioShot { Auto, Drone, Free, Orbit, Tracking, Heli, FrontChase, Wheel, Tripod, Game }

    /// <summary>What a shot reads each frame: the operator's sticks and keys, already mixed from keyboard, mouse and pad.</summary>
    public struct StudioInput
    {
        public Vector2 Move;        // strafe / forward (drone: roll / pitch)
        public float Lift;          // up / down (drone angle mode: climb)
        public Vector2 Look;        // degrees this frame (mouse, right stick)
        public float Yaw;           // drone yaw stick, -1..1
        public float Throttle;      // drone acro throttle 0..1 (pad), negative: none given
        public bool Fast, Slow;
    }

    /// <summary>One shot's lens: a pose computed from the target (a car) or flown by hand.</summary>
    public abstract class StudioRig
    {
        public Vector3 Position;
        public Quaternion Rotation = Quaternion.identity;
        public float FieldOfView = 60f;
        public virtual bool NeedsTarget => true;

        /// <summary>Taken over from the pose on screen (so a cut to a hand-flown shot starts where the last one was).</summary>
        public virtual void Enter(Vector3 position, Quaternion rotation, NetworkPlayer target)
        {
            Position = position;
            Rotation = rotation;
        }

        public abstract void Tick(float dt, in StudioInput input, NetworkPlayer target);

        protected static Vector3 Focus(NetworkPlayer target) => target.transform.position + target.transform.up * 0.8f;

        protected static Vector3 FlatForward(Transform t)
        {
            var f = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            return f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
        }

        protected static Vector3 Velocity(NetworkPlayer target) => target && target.Car ? target.Car.Velocity : Vector3.zero;

        // the lens kept out of the ground and walls between the car and it
        protected static Vector3 Unblocked(Vector3 from, Vector3 to)
        {
            var dir = to - from;
            float length = dir.magnitude;
            if (length < 0.01f) return to;
            if (Cast(from, 0.25f, dir / length, length, out var hit))
                return from + dir / length * Mathf.Max(0.5f, hit.distance - 0.1f);
            return to;
        }

        /// <summary>What a lens can't pass: anything solid but an invisible barrier the game camera goes through too;
        /// cars too when <paramref name="cars"/> (a shot aimed from inside its own car leaves them out)</summary>
        public static bool Blocks(Collider c, bool cars = false) =>
            c && !c.isTrigger && c is not WheelCollider && !c.GetComponent<CameraPassThrough>()
            && (cars || !c.GetComponentInParent<Cars.CarController>());

        static readonly RaycastHit[] castHits = new RaycastHit[32];

        /// <summary>The nearest thing in the way of a sphere moved from a point; cars, barriers and what it starts inside left out.</summary>
        public static bool Cast(Vector3 from, float radius, Vector3 dir, float length, out RaycastHit nearest, bool cars = false)
        {
            nearest = default;
            int count = Physics.SphereCastNonAlloc(from, radius, dir, castHits, length, ~0, QueryTriggerInteraction.Ignore);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = castHits[i];
                if (hit.distance <= 0f && hit.point == Vector3.zero) continue;
                if (found && hit.distance >= nearest.distance || !Blocks(hit.collider, cars)) continue;
                nearest = hit;
                found = true;
            }
            return found;
        }

        /// <summary>The ground under a point (the first solid floor a ray straight down meets), barriers left out.</summary>
        public static bool Floor(Vector3 from, float length, out RaycastHit floor)
        {
            floor = default;
            int count = Physics.RaycastNonAlloc(from, Vector3.down, castHits, length, ~0, QueryTriggerInteraction.Ignore);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = castHits[i];
                if (found && hit.distance >= floor.distance || !Blocks(hit.collider)) continue;
                floor = hit;
                found = true;
            }
            return found;
        }

        const float Clearance = 0.35f;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>The lens kept out of the ground: above the terrain under it, and above a road or floor it has sunk into.
        /// Every shot's pose goes through here (StudioCam), blends between shots too</summary>
        public static Vector3 AboveGround(Vector3 p)
        {
            foreach (var terrain in Terrain.activeTerrains)
            {
                if (!terrain) continue;
                var local = p - terrain.transform.position;
                var size = terrain.terrainData ? terrain.terrainData.size : Vector3.zero;
                if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue;
                float h = terrain.SampleHeight(p) + terrain.transform.position.y + Clearance;
                if (p.y < h) p.y = h;
            }
            // a mesh floor just above the lens (it sank through a road, a ramp, a deck): onto its top
            const float Probe = 1.2f;
            int count = Physics.RaycastNonAlloc(p + Vector3.up * Probe, Vector3.down, hits, Probe + Clearance, ~0, QueryTriggerInteraction.Ignore);
            float top = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.normal.y < 0.3f || !Blocks(hit.collider)) continue;
                top = Mathf.Max(top, hit.point.y);
            }
            if (top > float.NegativeInfinity && p.y < top + Clearance) p.y = top + Clearance;
            return p;
        }

        /// <summary>A hand-flown lens moved by a step, sliding along what it touches instead of going through it.</summary>
        public static Vector3 Slide(Vector3 from, Vector3 step, float radius = 0.25f, bool cars = true)
        {
            for (int i = 0; i < 3 && step.sqrMagnitude > 1e-8f; i++)
            {
                float length = step.magnitude;
                var dir = step / length;
                if (!Cast(from, radius, dir, length, out var hit, cars))
                    return from + step;
                from += dir * Mathf.Max(0f, hit.distance - 0.01f);
                step = Vector3.ProjectOnPlane(dir * (length - hit.distance), hit.normal);
            }
            return from;
        }

        // a sphere for measuring overlaps; a trigger parked far below the world, so it touches nothing and no query sees it
        static SphereCollider probe;
        static readonly Collider[] near = new Collider[32];

        /// <summary>The lens pushed out of anything it is inside or touching: a car (one that drove into it too), a wall, a prop.</summary>
        public static Vector3 PushOut(Vector3 p, float radius)
        {
            if (!probe)
            {
                var go = new GameObject("StudioLensProbe") { hideFlags = HideFlags.HideAndDontSave, layer = 2 };
                go.transform.position = new Vector3(0f, -100000f, 0f);
                probe = go.AddComponent<SphereCollider>();
                probe.isTrigger = true;
                Object.DontDestroyOnLoad(go);
            }
            probe.radius = radius;
            for (int pass = 0; pass < 4; pass++)
            {
                int count = Physics.OverlapSphereNonAlloc(p, radius, near, ~0, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < count; i++)
                {
                    var c = near[i];
                    if (c == probe || !Blocks(c, true)) continue;
                    var t = c.transform;
                    if (!Physics.ComputePenetration(probe, p, Quaternion.identity, c, t.position, t.rotation, out var dir, out float distance)) continue;
                    var outside = p + dir * (distance + 0.02f);
                    // the shortest way out is down into the ground (a car parked over a low lens): out to the side instead
                    if (dir.y < -0.3f && AboveGround(outside).y > outside.y + 0.01f) outside = Sideways(p, c, radius);
                    p = outside;
                    moved = true;
                }
                if (!moved) break;
            }
            return p;
        }

        // out of a collider level with the ground: away from its middle, a step at a time, until clear
        static Vector3 Sideways(Vector3 p, Collider c, float radius)
        {
            var away = Vector3.ProjectOnPlane(p - c.bounds.center, Vector3.up);
            if (away.sqrMagnitude < 1e-4f) away = Vector3.ProjectOnPlane(c.transform.right, Vector3.up);
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.right;
            var t = c.transform;
            for (int i = 1; i <= 20; i++)
            {
                var at = p + away * (i * 0.25f);
                if (!Physics.ComputePenetration(probe, at, Quaternion.identity, c, t.position, t.rotation, out _, out _)) return at;
            }
            return p + away * 5f;
        }

        /// <summary>Something solid (cars included) on the straight way between two points.</summary>
        public static bool SolidBetween(Vector3 a, Vector3 b, float radius, bool cars = true)
        {
            var d = b - a;
            float length = d.magnitude;
            return length > 0.01f && Cast(a, radius, d / length, length, out _, cars);
        }

        protected static Quaternion Look(Vector3 from, Vector3 at) =>
            (at - from).sqrMagnitude > 1e-4f ? Quaternion.LookRotation(at - from, Vector3.up) : Quaternion.identity;
    }

    /// <summary>A free-flying lens: WASD and the mouse, Space/Ctrl up and down, Shift fast, Alt slow.</summary>
    public class FreeRig : StudioRig
    {
        float yaw, pitch;
        Vector3 velocity;
        public override bool NeedsTarget => false;

        public override void Enter(Vector3 position, Quaternion rotation, NetworkPlayer target)
        {
            base.Enter(position, rotation, target);
            var e = rotation.eulerAngles;
            yaw = e.y;
            pitch = e.x > 180f ? e.x - 360f : e.x;
            velocity = Vector3.zero;
            FieldOfView = 60f;
        }

        public override void Tick(float dt, in StudioInput input, NetworkPlayer target)
        {
            yaw += input.Look.x;
            pitch = Mathf.Clamp(pitch - input.Look.y, -89f, 89f);
            Rotation = Quaternion.Euler(pitch, yaw, 0f);
            float speed = input.Fast ? 40f : input.Slow ? 2.5f : 10f;
            var wish = (Rotation * new Vector3(input.Move.x, 0f, input.Move.y) + Vector3.up * input.Lift) * speed;
            // eased: a dolly, not a teleport
            velocity = Vector3.Lerp(velocity, wish, 1f - Mathf.Exp(-dt * 4f));
            Position = Slide(Position, velocity * dt);
        }
    }

    /// <summary>Around the car: turns slowly by itself, the mouse turns and tilts it, W/S in and out.</summary>
    public class OrbitRig : StudioRig
    {
        float angle, height = 12f, distance = 7f;

        public override void Enter(Vector3 position, Quaternion rotation, NetworkPlayer target)
        {
            base.Enter(position, rotation, target);
            if (target)
            {
                var away = position - target.transform.position;
                angle = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
            }
            FieldOfView = 50f;
        }

        public override void Tick(float dt, in StudioInput input, NetworkPlayer target)
        {
            if (!target) return;
            angle += (14f * dt) + input.Look.x;
            height = Mathf.Clamp(height + input.Look.y, -5f, 70f);
            distance = Mathf.Clamp(distance - input.Move.y * dt * 6f, 3f, 30f);
            var focus = Focus(target);
            var offset = Quaternion.Euler(height, angle, 0f) * Vector3.forward * distance;
            Position = Unblocked(focus, focus + offset);
            Rotation = Look(Position, focus);
        }
    }

    /// <summary>A car alongside: the lens rides level with the target at its side, as from a tracking vehicle.</summary>
    public class TrackingRig : StudioRig
    {
        float side = 1f, gap = 6f;
        Vector3 smoothed, smoothVelocity;

        public override void Enter(Vector3 position, Quaternion rotation, NetworkPlayer target)
        {
            base.Enter(position, rotation, target);
            side = Random.value < 0.5f ? -1f : 1f;
            gap = Random.Range(5f, 8f);
            smoothed = target ? Want(target) : position;
            smoothVelocity = Vector3.zero;
            FieldOfView = 45f;
        }

        Vector3 Want(NetworkPlayer target)
        {
            var t = target.transform;
            var forward = FlatForward(t);
            var right = Vector3.Cross(Vector3.up, forward);
            return t.position + right * side * gap + forward * 0.5f + Vector3.up * 1.1f;
        }

        public override void Tick(float dt, in StudioInput input, NetworkPlayer target)
        {
            if (!target) return;
            gap = Mathf.Clamp(gap - input.Move.y * dt * 4f, 3f, 20f);
            if (Mathf.Abs(input.Move.x) > 0.5f) side = Mathf.Sign(input.Move.x);
            // led by the car's speed so it keeps up instead of trailing
            var want = Want(target) + Velocity(target) * 0.12f;
            smoothed = Vector3.SmoothDamp(smoothed, want, ref smoothVelocity, 0.25f, Mathf.Infinity, dt);
            Position = Unblocked(Focus(target), smoothed);
            Rotation = Quaternion.Slerp(Rotation, Look(Position, Focus(target) + Velocity(target) * 0.08f), 1f - Mathf.Exp(-dt * 10f));
        }
    }

    /// <summary>High over the car, as from a helicopter: a long lens that lags the car a little. Flown round it by hand:
    /// the mouse or A/D turn it, W/S nearer and farther, Space/Ctrl or the mouse up and down</summary>
    public class HeliRig : StudioRig
    {
        // the car's place and heading lag; what the operator does shows at once
        Vector3 centre, centreVelocity;
        float heading, headingVelocity, turn;
        float behind = 22f, up = 16f;

        public override void Enter(Vector3 position, Quaternion rotation, NetworkPlayer target)
        {
            base.Enter(position, rotation, target);
            turn = headingVelocity = 0f;
            centreVelocity = Vector3.zero;
            centre = target ? target.transform.position : position;
            heading = target ? HeadingOf(target) : 0f;
            FieldOfView = 32f;
        }

        static float HeadingOf(NetworkPlayer target) => Quaternion.LookRotation(FlatForward(target.transform)).eulerAngles.y;

        public override void Tick(float dt, in StudioInput input, NetworkPlayer target)
        {
            if (!target) return;
            behind = Mathf.Clamp(behind - input.Move.y * dt * 10f, 6f, 60f);
            up = Mathf.Clamp(up + input.Lift * dt * 12f - input.Look.y * 0.3f, 4f, 60f);
            turn += input.Look.x + input.Move.x * dt * 70f;
            // a respawn or the next loop of a drive: there with the car, not flown across the map
            var at = target.transform.position;
            if ((at - centre).sqrMagnitude > 80f * 80f) Enter(Position, Rotation, target);
            centre = Vector3.SmoothDamp(centre, at, ref centreVelocity, 0.9f, Mathf.Infinity, dt);
            heading = Mathf.SmoothDampAngle(heading, HeadingOf(target), ref headingVelocity, 0.9f, Mathf.Infinity, dt);
            var want = centre + Quaternion.Euler(0f, heading + turn, 0f) * Vector3.back * behind + Vector3.up * up;
            Position = Unblocked(Focus(target), want);
            Rotation = Quaternion.Slerp(Rotation, Look(Position, Focus(target)), 1f - Mathf.Exp(-dt * 6f));
        }
    }

    /// <summary>Low in front of the car, looking back at it as it comes.</summary>
    public class FrontChaseRig : StudioRig
    {
        Vector3 smoothed, smoothVelocity;
        float ahead = 7f;

        public override void Enter(Vector3 position, Quaternion rotation, NetworkPlayer target)
        {
            base.Enter(position, rotation, target);
            smoothed = target ? Want(target) : position;
            smoothVelocity = Vector3.zero;
            FieldOfView = 55f;
        }

        Vector3 Want(NetworkPlayer target) => target.transform.position + FlatForward(target.transform) * ahead + Vector3.up * 0.9f;

        public override void Tick(float dt, in StudioInput input, NetworkPlayer target)
        {
            if (!target) return;
            ahead = Mathf.Clamp(ahead - input.Move.y * dt * 4f, 3.5f, 25f);
            smoothed = Vector3.SmoothDamp(smoothed, Want(target) + Velocity(target) * 0.1f, ref smoothVelocity, 0.12f, Mathf.Infinity, dt);
            Position = Unblocked(Focus(target), smoothed);
            Rotation = Look(Position, Focus(target));
        }
    }

    /// <summary>Bolted to the car's side by the rear wheel, looking forward along the flank.</summary>
    public class WheelRig : StudioRig
    {
        float side = 1f;
        Bounds local;
        NetworkPlayer measured;

        public override void Enter(Vector3 position, Quaternion rotation, NetworkPlayer target)
        {
            base.Enter(position, rotation, target);
            side = Random.value < 0.5f ? -1f : 1f;
            FieldOfView = 72f;
        }

        public override void Tick(float dt, in StudioInput input, NetworkPlayer target)
        {
            if (!target) return;
            if (measured != target) Measure(target);
            if (Mathf.Abs(input.Move.x) > 0.5f) side = Mathf.Sign(input.Move.x);
            var t = target.transform;
            var at = new Vector3(side * (local.extents.x + 0.18f) + local.center.x, local.min.y + 0.32f, local.center.z - local.extents.z * 0.62f);
            // not through a wall or kerb beside the car: pulled in towards its middle
            Position = Unblocked(t.TransformPoint(local.center), t.TransformPoint(at));
            // forward along the flank, turned in a touch so the body fills the near side of the frame
            Rotation = t.rotation * Quaternion.Euler(4f, -side * 6f, 0f);
        }

        void Measure(NetworkPlayer target)
        {
            measured = target;
            local = new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(1.8f, 1.4f, 4.2f));
            bool any = false;
            var t = target.transform;
            foreach (var r in target.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                var b = r.bounds;
                var c = t.InverseTransformPoint(b.center);
                // world box: close enough on a car standing level, which it is most of the time
                var e = t.InverseTransformVector(b.extents);
                var box = new Bounds(c, new Vector3(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z)) * 2f);
                if (box.size.magnitude > 12f) continue;
                if (!any) local = box;
                else local.Encapsulate(box);
                any = true;
            }
        }
    }

    /// <summary>A tripod where the lens stood when it was picked: it pans to follow the car and zooms to keep it a size.</summary>
    public class TripodRig : StudioRig
    {
        float zoom;
        public override bool NeedsTarget => false;

        public override void Enter(Vector3 position, Quaternion rotation, NetworkPlayer target)
        {
            base.Enter(position, rotation, target);
            zoom = 0f;
        }

        /// <summary>Stands it at a spot (the auto director puts it ahead of a car, by the road).</summary>
        public void PlaceAt(Vector3 position, NetworkPlayer target)
        {
            Position = position;
            Rotation = target ? Look(position, Focus(target)) : Rotation;
            zoom = 0f;
        }

        public override void Tick(float dt, in StudioInput input, NetworkPlayer target)
        {
            zoom = Mathf.Clamp(zoom + input.Move.y * dt * 0.8f, -0.8f, 2f);
            if (!target)
            {
                FieldOfView = 50f;
                return;
            }
            var focus = Focus(target);
            Rotation = Quaternion.Slerp(Rotation, Look(Position, focus), 1f - Mathf.Exp(-dt * 7f));
            // the car about a third of the frame across, more or less by hand
            float distance = Vector3.Distance(Position, focus);
            float span = 9f / (1f + zoom);
            FieldOfView = Mathf.Clamp(2f * Mathf.Atan(span * 0.5f / Mathf.Max(1f, distance)) * Mathf.Rad2Deg, 6f, 70f);
        }
    }
}
