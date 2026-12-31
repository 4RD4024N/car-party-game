using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Impact;
using UnityEngine;

namespace CarParty.Cities.Game
{
    // The city is built on every machine from its seed and nothing in it is sent over the network. So what a car does to it is decided the way
    // the combat tracks' railings are (BreakableRailing, RailingSweep): every machine sweeps every car's body, its own and the others', and sees
    // the same hits. What comes loose turns into a LightProp, which no car runs into, so where it ends up never changes a race; what stays
    // solid (a parked car) only slides and rocks a little. The round's countdown puts everything back.

    /// <summary>A street thing (bin, bench, bus stop): solid to a car that creeps into it, knocked loose by a harder hit; one with pieces shatters into them.</summary>
    [DisallowMultipleComponent]
    public class CityKnockable : MonoBehaviour
    {
        [SerializeField] float breakSpeed = 4f;
        [SerializeField] float mass = 60f;
        [SerializeField] ImpactSound sound = ImpactSound.Metal;
        [Tooltip("Its look, hidden when it shatters.")]
        [SerializeField] GameObject look;
        [Tooltip("Pieces it shatters into (asleep until then).")]
        [SerializeField] GameObject[] pieces = System.Array.Empty<GameObject>();

        Vector3 homePosition;
        Quaternion homeRotation;
        readonly List<(Transform t, Vector3 position, Quaternion rotation)> pieceHomes = new();
        [Tooltip("Long and flat (a fence panel, a gate's arm): what counts is the speed across it, wherever along it the car comes.")]
        [SerializeField] bool panel;
        bool loose;
        CityPole pole;

        public bool Loose => loose;

        public void Setup(float breakAt, float kg, ImpactSound knock, GameObject shown, GameObject[] parts, bool flat = false)
        {
            panel = flat;
            breakSpeed = breakAt;
            mass = kg;
            sound = knock;
            look = shown;
            pieces = parts ?? System.Array.Empty<GameObject>();
            // in a map built while playing, Awake has been and gone
            RememberPieces();
        }

        void Awake()
        {
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
            RememberPieces();
        }

        void RememberPieces()
        {
            pieceHomes.Clear();
            foreach (var piece in pieces)
                if (piece) pieceHomes.Add((piece.transform, piece.transform.localPosition, piece.transform.localRotation));
        }

        /// <summary>Knocks it loose if the car comes at it hard enough; false when it holds.</summary>
        public bool TryKnock(CarController car, Vector3 velocity)
        {
            if (loose) return false;
            Vector3 toMe = transform.position - car.transform.position;
            toMe.y = 0f;
            float closing = toMe.sqrMagnitude > 0.01f ? Vector3.Dot(velocity, toMe.normalized) : velocity.magnitude;
            // it runs along its forward; its across is its right
            if (panel) closing = Mathf.Max(Mathf.Abs(Vector3.Dot(velocity, transform.right)), velocity.magnitude * 0.2f);
            if (closing < breakSpeed) return false;
            Knock(car, velocity);
            return true;
        }

        void Knock(CarController car, Vector3 velocity)
        {
            loose = true;
            float speed = velocity.magnitude;
            float light = Mathf.InverseLerp(150f, 10f, mass);
            // a random of its own, from where it stands: the same on every machine
            var random = new System.Random(Mathf.RoundToInt(homePosition.x * 31f + homePosition.z * 17f));
            float R() => (float)random.NextDouble() * 2f - 1f;
            Vector3 aside = Vector3.Cross(Vector3.up, velocity.normalized);
            if (pieces.Length > 0)
            {
                if (look) look.SetActive(false);
                foreach (var c in GetComponents<Collider>()) c.enabled = false;
                float share = mass / pieces.Length;
                foreach (var piece in pieces)
                {
                    if (!piece) continue;
                    piece.SetActive(true);
                    var body = Body(piece, share);
                    body.linearVelocity = velocity * Mathf.Lerp(0.45f, 0.75f, (float)random.NextDouble()) + Vector3.up * (1.5f + 2.5f * (float)random.NextDouble()) + aside * R() * 3f;
                    body.angularVelocity = new Vector3(R(), R(), R()) * 6f;
                }
            }
            else
            {
                // a lamp or a traffic light goes over like a pole, and out
                pole = GetComponentInChildren<CityPole>(true);
                if (pole) pole.Out(true);
                var body = Body(gameObject, mass);
                body.linearVelocity = velocity * Mathf.Lerp(0.45f, 0.8f, light) + Vector3.up * Mathf.Lerp(1.2f, 3.5f, light) * Mathf.Clamp01(speed / 12f + 0.3f) + aside * R() * 1.5f;
                body.angularVelocity = new Vector3(R(), R() * 0.5f, R()) * Mathf.Lerp(2.5f, 8f, light);
                if (pole) CityPole.Topple(body, velocity, R(), R());
            }

            // a pole's middle is far above the bumper
            Vector3 at = (pole ? pole.transform.position : transform.position) + Vector3.up * 0.8f;
            float loud = Mathf.Clamp01(0.4f + speed / 25f);
            OneShotPool.Play(SoundBank.ImpactClip(sound, random.Next(SoundBank.ImpactVariants)), at, loud, 0.9f + 0.2f * (float)random.NextDouble(), true, 0, 45f);
            if (pieces.Length > 0) OneShotPool.Play(SoundBank.ImpactClip(ImpactSound.Glass, random.Next(SoundBank.ImpactVariants)), at, loud, 1f, true, 0, 45f);
            Fx.FxBursts.Dust(at, 1.2f, new Color(0.62f, 0.58f, 0.52f, 0.5f));

            // the one driving the car feels what it went through, a touch
            if (car.Simulate && car.Body && !car.Body.isKinematic)
                car.Body.linearVelocity -= velocity * Mathf.Min(mass / Mathf.Max(400f, car.Body.mass), 0.06f);
        }

        static Rigidbody Body(GameObject go, float kg)
        {
            if (!go.GetComponent<Collider>())
            {
                var box = go.AddComponent<BoxCollider>();
                var filter = go.GetComponentInChildren<MeshFilter>();
                if (filter && filter.sharedMesh)
                {
                    box.center = filter.sharedMesh.bounds.center;
                    box.size = Vector3.Max(filter.sharedMesh.bounds.size, Vector3.one * 0.08f);
                }
            }
            var body = go.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(1f, kg);
            body.linearDamping = 0.1f;
            body.angularDamping = 0.3f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            CityBodies.MakeSwept(body);
            go.AddComponent<LightProp>();
            return body;
        }

        public void Restore()
        {
            if (!loose) return;
            loose = false;
            Unloose(gameObject);
            transform.SetLocalPositionAndRotation(homePosition, homeRotation);
            foreach (var c in GetComponents<Collider>()) c.enabled = true;
            if (look) look.SetActive(true);
            if (pole) pole.Out(false);
            foreach (var (t, position, rotation) in pieceHomes)
            {
                if (!t) continue;
                Unloose(t.gameObject);
                t.SetLocalPositionAndRotation(position, rotation);
                t.gameObject.SetActive(false);
            }
        }

        static void Unloose(GameObject go)
        {
            if (go.TryGetComponent(out LightProp prop)) DestroyImmediate(prop);
            if (go.TryGetComponent(out Rigidbody body)) DestroyImmediate(body);
        }
    }

    /// <summary>Continuous sweeping for a fast, light body (a 3 kg panel met at 40 m/s sinks into the hull and pops out elsewhere).</summary>
    static class CityBodies
    {
        public static void MakeSwept(Rigidbody body)
        {
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }
    }

    /// <summary>A car left at the kerb: solid, but a hit rocks it on its springs and shoves it along the street. Moved by hand (kinematic), the same on every machine.</summary>
    [DisallowMultipleComponent]
    public class CityParkedCar : MonoBehaviour
    {
        const float Mass = 1300f;
        const float Friction = 7f;        // m/s² its locked wheels drag it to a stop
        const float Turning = 5f;          // rad/s² the spin dies by
        const float LeastSpeed = 1.2f;    // m/s closing; slower is a touch, not a hit
        const float Repeat = 0.3f;        // s before the same car hits again
        const float Spring = 70f, Damping = 6f;  // the body on its springs
        const float MostLean = 7f;        // degrees

        [SerializeField] Transform body;
        [SerializeField] float carMass = 1200f;

        Vector3 homePosition;
        Quaternion homeRotation;
        Vector3 velocity;
        float spin;
        Vector2 lean, leanSpeed;   // x: about its side (pitch), y: about its length (roll)
        BoxCollider box;
        Rigidbody rb;
        readonly Dictionary<CarController, float> lastHit = new();
        bool moved;

        public void Setup(Transform look) => body = look;

        void Awake()
        {
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
            box = GetComponent<BoxCollider>();
            rb = GetComponent<Rigidbody>();
        }

        public bool Moving => velocity.sqrMagnitude > 0.0004f || Mathf.Abs(spin) > 0.01f || lean.sqrMagnitude > 0.01f || leanSpeed.sqrMagnitude > 0.01f;

        /// <summary>A car coming at it at <paramref name="carVelocity"/>; at <paramref name="point"/> on its side.</summary>
        public void Hit(CarController car, Vector3 carVelocity, Vector3 point)
        {
            Vector3 relative = carVelocity - velocity;
            relative.y = 0f;
            Vector3 toMe = transform.position - car.transform.position;
            toMe.y = 0f;
            if (toMe.sqrMagnitude < 0.01f) return;
            float closing = Vector3.Dot(relative, toMe.normalized);
            if (closing < LeastSpeed) return;
            float now = Time.time;
            if (lastHit.TryGetValue(car, out float at) && now - at < Repeat) return;
            lastHit[car] = now;

            // a share of the car's momentum along the line between them, less what the kerb and handbrake eat
            float share = carMass / (carMass + Mass);
            Vector3 push = relative * share * 0.8f;
            velocity += push;
            Vector3 arm = point - transform.position;
            arm.y = 0f;
            spin += Mathf.Clamp(Vector3.Cross(arm, push).y / 4f, -2.5f, 2.5f);
            // rocked away from the hit: a side hit rolls it, an end hit pitches it
            Vector3 local = transform.InverseTransformDirection(push);
            leanSpeed += new Vector2(local.z, -local.x) * 18f;
            moved = true;

            float loud = Mathf.Clamp01(0.3f + closing / 20f);
            OneShotPool.Play(SoundBank.ImpactClip(ImpactSound.Metal, (int)(now * 10f) % SoundBank.ImpactVariants), point, loud, 0.95f, true, 0, 45f);
        }

        void FixedUpdate()
        {
            if (!moved) return;
            float dt = Time.fixedDeltaTime;
            // slides until friction stops it, or a wall does
            float speed = velocity.magnitude;
            if (speed > 0f)
            {
                Vector3 step = velocity * dt;
                if (Blocked(step))
                {
                    velocity = Vector3.zero;
                    step = Vector3.zero;
                }
                float slower = Mathf.Max(0f, speed - Friction * dt);
                velocity = speed > 0.001f ? velocity * (slower / speed) : Vector3.zero;
                spin = Mathf.MoveTowards(spin, 0f, Turning * dt);
                var position = transform.position + step;
                var rotation = Quaternion.AngleAxis(spin * Mathf.Rad2Deg * dt, Vector3.up) * transform.rotation;
                if (rb) { rb.MovePosition(position); rb.MoveRotation(rotation); }
                else transform.SetPositionAndRotation(position, rotation);
            }
            // the springs
            Vector2 force = -lean * Spring - leanSpeed * Damping;
            leanSpeed += force * dt;
            lean += leanSpeed * dt;
            lean = Vector2.ClampMagnitude(lean, MostLean);
            if (body) body.localRotation = Quaternion.Euler(lean.x, 0f, lean.y);
            if (!Moving)
            {
                lean = leanSpeed = Vector2.zero;
                if (body) body.localRotation = Quaternion.identity;
                moved = false;
            }
        }

        static readonly RaycastHit[] Hits = new RaycastHit[8];

        // something else in the way of its box: a wall, a house, another parked car (not a driven car, not the ground)
        bool Blocked(Vector3 step)
        {
            if (!box) return false;
            float distance = step.magnitude;
            if (distance < 1e-5f) return false;
            Vector3 centre = transform.TransformPoint(box.center + Vector3.up * 0.25f);
            Vector3 half = Vector3.Scale(box.size, transform.lossyScale) * 0.5f - new Vector3(0.05f, 0.3f, 0.05f);
            int count = Physics.BoxCastNonAlloc(centre, half, step / distance, Hits, transform.rotation, distance + 0.05f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var other = Hits[i].collider;
                if (!other || other == box || other.transform.IsChildOf(transform)) continue;
                if (other.attachedRigidbody && (other.attachedRigidbody.GetComponent<CarController>() || other.attachedRigidbody.GetComponent<LightProp>())) continue;
                return true;
            }
            return false;
        }

        public void Restore()
        {
            velocity = Vector3.zero;
            spin = 0f;
            lean = leanSpeed = Vector2.zero;
            moved = false;
            lastHit.Clear();
            transform.SetLocalPositionAndRotation(homePosition, homeRotation);
            if (body) body.localRotation = Quaternion.identity;
        }
    }

    /// <summary>Each physics step sweeps every car's body along its travel, on every machine alike, and hands the city's knockable things and
    /// parked cars the hit; at each round's countdown puts them all back (the scene isn't reloaded between rounds).</summary>
    [DisallowMultipleComponent]
    public class CitySweep : MonoBehaviour
    {
        const float Margin = 0.15f;
        const float Ahead = 2f;  // steps of travel looked ahead: knocked before the hull meets it, not after the bounce

        static readonly Collider[] Hits = new Collider[24];
        readonly HashSet<Component> seen = new();
        GameManager subscribed;

        void OnEnable() => Subscribe();

        void Update()
        {
            if (!subscribed) Subscribe();
        }

        void OnDisable()
        {
            if (subscribed) subscribed.StateChanged -= OnStateChanged;
            subscribed = null;
        }

        void Subscribe()
        {
            var manager = GameManager.Instance;
            if (!manager || manager == subscribed) return;
            manager.StateChanged += OnStateChanged;
            subscribed = manager;
        }

        void OnStateChanged(GameState state)
        {
            if (state != GameState.Countdown) return;
            foreach (var thing in GetComponentsInChildren<CityKnockable>(true)) thing.Restore();
            foreach (var car in GetComponentsInChildren<CityParkedCar>(true)) car.Restore();
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            foreach (var car in CarController.All)
            {
                if (!car || !car.IsInWorld) continue;
                var velocity = car.Velocity;
                if (!float.IsFinite(velocity.x + velocity.y + velocity.z) || velocity.sqrMagnitude < 1f) continue;
                var (center, half, rotation) = car.BodyBox(Margin);
                var travel = Quaternion.Inverse(rotation) * (velocity * dt * Ahead);
                center += rotation * (travel * 0.5f);
                half += new Vector3(Mathf.Abs(travel.x), Mathf.Abs(travel.y), Mathf.Abs(travel.z)) * 0.5f;
                int count = Physics.OverlapBoxNonAlloc(center, half, Hits, rotation, ~0, QueryTriggerInteraction.Ignore);
                seen.Clear();
                for (int i = 0; i < count; i++)
                {
                    var hit = Hits[i];
                    if (!hit || !hit.transform.IsChildOf(transform)) continue;
                    var knockable = hit.GetComponentInParent<CityKnockable>();
                    if (knockable && !knockable.Loose && seen.Add(knockable))
                    {
                        knockable.TryKnock(car, velocity);
                        continue;
                    }
                    var parked = hit.GetComponentInParent<CityParkedCar>();
                    if (parked && seen.Add(parked)) parked.Hit(car, velocity, hit.ClosestPoint(center));
                }
            }
        }
    }
}
