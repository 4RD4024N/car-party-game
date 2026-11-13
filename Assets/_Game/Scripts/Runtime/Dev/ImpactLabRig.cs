using System;
using CarParty.Cars;
using CarParty.Impact;
using CarParty.Players;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CarParty.Dev
{
    /// <summary>
    /// The crash lab (Car Party/Impact Lab): a strip of one target per material on a flat pad of its own, and a
    /// launcher that throws this machine's car into any of them, square on or glancing, at a set speed and holds that
    /// speed until it hits. The last hit's numbers are shown on screen. For tuning the impact sounds, effects and
    /// damage by ear and eye, and for <c>ImpactShots</c>. Development only: built at runtime, nothing in the scenes.
    /// </summary>
    public class ImpactLabRig : MonoBehaviour
    {
        /// <summary>One target of the strip.</summary>
        public readonly struct Target
        {
            public readonly string name;
            public readonly ImpactSurface surface;
            public readonly PrimitiveType shape;
            public readonly Vector3 size;
            public readonly float mass; // 0: fixed
            public readonly Color color;

            public Target(string name, ImpactSurface surface, PrimitiveType shape, Vector3 size, float mass, Color color)
            {
                this.name = name;
                this.surface = surface;
                this.shape = shape;
                this.size = size;
                this.mass = mass;
                this.color = color;
            }
        }

        /// <summary>The strip, left to right: one of each material (docs/IMPACT_TASKS.md CK-04).</summary>
        public static readonly Target[] Targets =
        {
            new("Cone", ImpactSurface.Plastic, PrimitiveType.Cylinder, new Vector3(0.5f, 0.4f, 0.5f), 3f, new Color(1f, 0.45f, 0.08f)),
            new("Crate", ImpactSurface.Wood, PrimitiveType.Cube, Vector3.one * 1.2f, 25f, new Color(0.62f, 0.45f, 0.26f)),
            new("TireStack", ImpactSurface.Rubber, PrimitiveType.Cylinder, new Vector3(1.6f, 0.6f, 1.6f), 0f, new Color(0.1f, 0.1f, 0.1f)),
            new("HayBale", ImpactSurface.Soft, PrimitiveType.Cube, new Vector3(2.4f, 1.2f, 1.2f), 0f, new Color(0.9f, 0.78f, 0.36f)),
            new("Barrier", ImpactSurface.MetalBarrier, PrimitiveType.Cube, new Vector3(16f, 0.8f, 0.3f), 0f, new Color(0.7f, 0.72f, 0.75f)),
            new("ConcreteWall", ImpactSurface.Concrete, PrimitiveType.Cube, new Vector3(16f, 2f, 0.6f), 0f, new Color(0.62f, 0.6f, 0.57f)),
            new("GlassPanel", ImpactSurface.Glass, PrimitiveType.Cube, new Vector3(3f, 2f, 0.12f), 0f, new Color(0.55f, 0.85f, 0.95f)),
            new("ParkedCar", ImpactSurface.MetalCar, PrimitiveType.Cube, new Vector3(4.2f, 1.4f, 1.9f), 0f, new Color(0.85f, 0.15f, 0.15f)),
        };

        const float Spacing = 20f;     // m between targets (the long ones are 16 m: room to scrape along)
        const float RunUp = 12f;       // m from the launch point to the target
        const float HoldTime = 3f;     // s the launcher holds the speed at most

        public static ImpactLabRig Instance { get; private set; }

        /// <summary>The last hit on the lab car, and when (Time.time; negative before any).</summary>
        public ImpactEvent LastHit { get; private set; }
        public float LastHitTime { get; private set; } = -1f;
        /// <summary>Raised for every hit on the lab car.</summary>
        public event Action<ImpactEvent> Hit;

        GameObject[] targets;
        Vector3 origin;
        Quaternion facing;
        CarController car;
        Vector3 holdVelocity;
        float holdUntil, stopAt = -1f, scrapeUntil;
        Quaternion scrapeHeading = Quaternion.identity;
        bool glancing;
        const float LeanSpeed = 1.5f;   // m/s a glancing shot presses into the face

        /// <summary>
        /// Builds the lab (or returns the one built) on a pad well away from the map, on the same layer as the ground
        /// under <paramref name="car"/>, so the car drives on it.
        /// </summary>
        public static ImpactLabRig Build(CarController car)
        {
            if (Instance) return Instance;
            int groundLayer = 0;
            if (car && Physics.Raycast(car.transform.position + Vector3.up, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore))
                groundLayer = hit.collider.gameObject.layer;

            var root = new GameObject("ImpactLab");
            var rig = root.AddComponent<ImpactLabRig>();
            Instance = rig;
            rig.origin = new Vector3(0f, 200f, 2000f); // above the map: no fall-out height reaches it
            rig.facing = Quaternion.identity;

            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.name = "Pad";
            pad.layer = groundLayer;
            pad.transform.SetParent(root.transform, false);
            // Long past the targets: a car that knocks a light one aside runs on before it stops (see FixedUpdate).
            pad.transform.position = rig.origin + new Vector3((Targets.Length - 1) * Spacing * 0.5f, -0.5f, 60f);
            pad.transform.localScale = new Vector3(Targets.Length * Spacing + 40f, 1f, 200f);
            Paint(pad, new Color(0.32f, 0.33f, 0.35f));
            ImpactSurfaceTag.Set(pad, ImpactSurface.Concrete);

            rig.targets = new GameObject[Targets.Length];
            for (int i = 0; i < Targets.Length; i++) rig.targets[i] = rig.MakeTarget(i);
            rig.Bind(car);
            return rig;
        }

        /// <summary>Follows <paramref name="next"/>'s hits (the local car, which may be replaced).</summary>
        public void Bind(CarController next)
        {
            if (car == next) return;
            if (car) car.Impacted -= OnImpacted;
            car = next;
            if (car) car.Impacted += OnImpacted;
        }

        /// <summary>Where target <paramref name="index"/> stands (the middle of its foot).</summary>
        public Vector3 TargetPosition(int index) => origin + facing * new Vector3(index * Spacing, 0f, RunUp);

        /// <summary>Puts every target back as built (the loose ones are knocked about).</summary>
        public void ResetTargets()
        {
            for (int i = 0; i < Targets.Length; i++)
            {
                if (targets[i]) Destroy(targets[i]);
                targets[i] = MakeTarget(i);
            }
        }

        /// <summary>
        /// Throws the lab car at target <paramref name="index"/> at <paramref name="speed"/> m/s: square on, or
        /// <paramref name="glancing"/>: side-on along its face, leaning on it (a car riding a barrier). The target is reset first.
        /// </summary>
        public void Fire(int index, float speed, bool glancing)
        {
            if (!car) Bind(FindCar());
            if (!car || index < 0 || index >= Targets.Length) return;
            if (targets[index]) Destroy(targets[index]);
            targets[index] = MakeTarget(index);

            Vector3 target = TargetPosition(index);
            Vector3 forward = facing * Vector3.forward;
            Quaternion heading = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 start = target - forward * RunUp;
            this.glancing = glancing;
            scrapeUntil = 0f;
            stopAt = -1f;
            if (glancing)
            {
                // Leaning on it and driving along it: the car side-on to the target's face, already alongside its near
                // end (never into the end), its left side a hand off it, then driven along the face and pressed into it
                // (a car riding a barrier).
                var size = Targets[index].size;
                var (_, half, _) = car.BodyBox();
                Vector3 right = facing * Vector3.right;
                heading = Quaternion.LookRotation(right, Vector3.up);
                float face = RunUp - size.z * 0.5f;
                start = origin + facing * new Vector3(index * Spacing - size.x * 0.5f + half.z + 0.5f, 0f, face - half.x - 0.35f);
                start.y = origin.y + 0.6f;
                car.Teleport(start, heading);
                holdVelocity = right * speed + forward * LeanSpeed;
                scrapeHeading = heading;
                scrapeUntil = Time.time + (size.x - 2f * half.z) / Mathf.Max(1f, speed);
                stopAt = scrapeUntil + 0.05f;
                holdUntil = 0f;
                car.Body.linearVelocity = holdVelocity;
                return;
            }
            start.y = origin.y + 0.6f;
            car.Teleport(start, heading);
            holdVelocity = heading * Vector3.forward * speed;
            holdUntil = Time.time + HoldTime;
            car.Body.linearVelocity = holdVelocity;
        }

        void FixedUpdate()
        {
            if (!car) return;
            if (stopAt > 0f && Time.time >= stopAt)
            {
                // A moment after the hit (the sound and the sparks are out): stop, so the next shot starts clean.
                stopAt = -1f;
                var b = car.Body;
                b.linearVelocity = new Vector3(0f, b.linearVelocity.y, 0f);
                b.angularVelocity = Vector3.zero;
            }
            var body = car.Body;
            Vector3 v = body.linearVelocity;
            if (Time.time < scrapeUntil)
            {
                // A glancing shot: sliding along the face at its speed, leaning on it, the car held straight (a hit's
                // spin would turn it off the face at once).
                body.linearVelocity = new Vector3(holdVelocity.x, v.y, holdVelocity.z);
                body.angularVelocity = Vector3.zero;
                if (scrapeHeading != Quaternion.identity) body.MoveRotation(scrapeHeading);
                return;
            }
            if (Time.time > holdUntil) return;
            // Hold the run-up speed (the engine is idle) until the first hit.
            body.linearVelocity = new Vector3(holdVelocity.x, v.y, holdVelocity.z);
        }

        void OnImpacted(in ImpactEvent e)
        {
            if (holdUntil > 0f) stopAt = Time.time + 1f;
            holdUntil = 0f;
            LastHit = e;
            LastHitTime = Time.time;
            Hit?.Invoke(e);
        }

        void OnDestroy()
        {
            if (car) car.Impacted -= OnImpacted;
            if (Instance == this) Instance = null;
        }

        /// <summary>The last hit, in one line per number (for the lab window and the screen).</summary>
        public static string Describe(in ImpactEvent e) =>
            $"speed {e.speed:0.0} m/s   v_eq {e.equivalent:0.0} m/s   weight {e.Weight:0.00}\n" +
            $"tier {e.Tier}   surface {e.surface}   other {e.other}   zone {e.zone}\n" +
            $"slide {e.slide:0.0} m/s   normal {e.normal.x:0.00}, {e.normal.y:0.00}, {e.normal.z:0.00}";

        void OnGUI()
        {
            if (LastHitTime < 0f) return;
            var e = LastHit;
            GUI.Box(new Rect(10f, 10f, 430f, 70f), "");
            GUI.Label(new Rect(18f, 14f, 420f, 64f), $"Impact Lab - last hit {Time.time - LastHitTime:0.0} s ago\n" + Describe(e));
        }

        GameObject MakeTarget(int index)
        {
            var t = Targets[index];
            var go = GameObject.CreatePrimitive(t.shape);
            go.name = t.name;
            go.transform.SetParent(transform, false);
            go.transform.localScale = t.size;
            // Primitives stand on their middle: a cylinder is 2 units tall, a cube 1.
            float height = t.shape == PrimitiveType.Cylinder ? t.size.y * 2f : t.size.y;
            go.transform.SetPositionAndRotation(TargetPosition(index) + Vector3.up * (height * 0.5f), facing);
            Paint(go, t.color);
            ImpactSurfaceTag.Set(go, t.surface);
            if (t.mass > 0f)
            {
                var body = go.AddComponent<Rigidbody>();
                body.mass = t.mass;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                go.AddComponent<PropImpact>();
            }
            return go;
        }

        static Material litTemplate;

        static void Paint(GameObject go, Color color)
        {
            var renderer = go.GetComponent<Renderer>();
            if (!renderer) return;
            if (!litTemplate)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                litTemplate = shader ? new Material(shader) : renderer.sharedMaterial;
            }
            var material = new Material(litTemplate) { color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            renderer.sharedMaterial = material;
        }

        static CarController FindCar()
        {
            var local = NetworkPlayer.Local;
            if (local && local.Car) return local.Car;
            foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsSortMode.None))
                if (c.Simulate) return c;
            return null;
        }

        /// <summary>The lab built round this machine's car (built on first use).</summary>
        public static ImpactLabRig Ensure() => Instance ? Instance : Build(FindCar());
    }
}
