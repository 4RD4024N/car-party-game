using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// A hat's own motion on the roof, like jelly, from the g-force it feels: the car's acceleration together with
    /// gravity, in the hat's own space. It sways back as the car speeds up, forward under braking, out in bends, leans
    /// downhill when the car tilts and trails back in the wind; its top follows its base a moment late, so it whips round
    /// and wobbles on after the car has settled. A bump, a landing or a crest squashes it (wider as it gets lower, its
    /// volume kept) and stretches it (thinner and taller), and it bounces a few times back to shape. Every hat does it,
    /// the soft ones (the wizard's, the party cone, the toque, the beanie) the most. Only the look, worked out on every
    /// machine from the hat's own movement (no network traffic).
    /// </summary>
    [DisallowMultipleComponent]
    public class HatJiggle : MonoBehaviour
    {
        /// <summary>
        /// How a hat moves: its sway's frequency (Hz) and damping ratio; how far its top bends past its base (flex) and how
        /// much it leans on its base (tilt); how much it squashes; where the bend starts (share of its height); the wind.
        /// </summary>
        struct Profile
        {
            public float frequency, damping, flex, tilt, squash, bendFrom, drag;

            public Profile(float frequency, float damping, float flex, float tilt, float squash, float bendFrom, float drag)
            {
                this.frequency = frequency;
                this.damping = damping;
                this.flex = flex;
                this.tilt = tilt;
                this.squash = squash;
                this.bendFrom = bendFrom;
                this.drag = drag;
            }
        }

        static Profile ProfileOf(string id) => id switch
        {
            "wizard" => new Profile(1.9f, 0.12f, 1.2f, 0.25f, 0.8f, 0.10f, 0.006f),
            "party" => new Profile(2.5f, 0.13f, 0.9f, 0.30f, 0.8f, 0.05f, 0.004f),
            "chef" => new Profile(2.4f, 0.14f, 0.7f, 0.25f, 1.0f, 0.30f, 0.003f),
            "beanie" => new Profile(2.8f, 0.14f, 0.6f, 0.25f, 0.9f, 0.30f, 0.002f),
            "tophat" => new Profile(3.0f, 0.15f, 0.4f, 0.40f, 0.6f, 0.15f, 0.002f),
            "cowboy" => new Profile(3.0f, 0.16f, 0.35f, 0.40f, 0.5f, 0.10f, 0.002f),
            "cap" => new Profile(3.4f, 0.17f, 0.3f, 0.35f, 0.4f, 0.10f, 0.0015f),
            _ => new Profile(3.4f, 0.17f, 0.25f, 0.40f, 0.35f, 0.10f, 0.0015f), // crown, viking, propeller
        };

        // The sway at the top per g felt sideways (m), and the squash per g felt up or down beyond the usual one.
        const float SwayPerG = 0.07f, SquashPerG = 0.055f;
        // The top follows the base this much slower (its own spring, driven by the base): the whip.
        const float LagFrequency = 0.65f, LagDamping = 0.11f, SquashDamping = 0.13f;
        const float MaxSway = 0.2f, MaxSquash = 0.14f, MaxG = 6f, Step = 1f / 120f, AccelSmoothing = 0.03f;
        const float Gravity = 9.81f;

        Profile profile;
        float stiffness, damper, lagStiffness, lagDamper, squashStiffness, squashDamper;
        Quaternion restRotation;
        float height;

        MeshFilter filter;
        Mesh mesh;
        Vector3[] stock, bent;

        Vector2 sway, swayVelocity; // the base's sway at the top (x across, z along the hat), m
        Vector2 whip, whipVelocity; // where the top itself is (follows sway)
        float squash, squashVelocity; // -: squashed, +: stretched
        Vector3 lastPosition, lastVelocity, smoothAccel;
        bool primed;
        float pending;
        Vector3 restScale;
        float popAge = -1f;
        const float PopTime = 0.35f;

        /// <summary>Grows onto the roof from nothing with a little overshoot (a hat back after it was knocked off).</summary>
        public void Pop()
        {
            popAge = 0f;
            transform.localScale = Vector3.zero;
            squashVelocity = 6f; // lands with a wobble
        }

        public void Setup(string id)
        {
            profile = ProfileOf(id);
            float w = 2f * Mathf.PI * profile.frequency;
            stiffness = w * w;
            damper = 2f * profile.damping * w;
            float lw = w * LagFrequency;
            lagStiffness = lw * lw;
            lagDamper = 2f * LagDamping * lw;
            float sw = w * 1.3f;
            squashStiffness = sw * sw;
            squashDamper = 2f * SquashDamping * sw;
            restRotation = transform.localRotation;
            restScale = transform.localScale;
            filter = GetComponent<MeshFilter>();
            var source = filter ? filter.sharedMesh : null;
            height = source ? Mathf.Max(0.1f, source.bounds.max.y) : 0.5f;
            if (source && source.isReadable)
            {
                mesh = Instantiate(source);
                mesh.name = source.name + " (jelly)";
                filter.sharedMesh = mesh;
                stock = source.vertices;
                bent = new Vector3[stock.Length];
            }
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt < 1e-4f) return;
            if (popAge >= 0f)
            {
                popAge += dt;
                float t = Mathf.Clamp01(popAge / PopTime);
                // Ease out with an overshoot: 0 .. ~1.1 .. 1.
                float k = 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);
                transform.localScale = restScale * k;
                if (t >= 1f)
                {
                    transform.localScale = restScale;
                    popAge = -1f;
                }
            }
            Vector3 position = transform.position;
            Vector3 velocity = (position - lastPosition) / dt;
            // The first frames, a teleport (a respawn) and anything not a number start it at rest: a NaN vertex draws
            // NaN pixels, which the bloom spreads into a flare over the screen.
            if (!primed || (position - lastPosition).sqrMagnitude > 25f || !Finite(velocity) || !Finite(lastVelocity))
            {
                lastPosition = position;
                lastVelocity = smoothAccel = Vector3.zero;
                primed = true;
                sway = swayVelocity = whip = whipVelocity = Vector2.zero;
                squash = squashVelocity = 0f;
                return;
            }
            // Smoothed a little: another player's car moves by network snapshots, and their steps would shake the hat.
            Vector3 accel = Vector3.ClampMagnitude((velocity - lastVelocity) / dt, MaxG * Gravity);
            smoothAccel = Vector3.Lerp(smoothAccel, accel, 1f - Mathf.Exp(-dt / AccelSmoothing));
            lastPosition = position;
            lastVelocity = velocity;

            // The g-force the hat feels, in its own space: gravity less the acceleration (at rest on level ground, 1 g
            // straight down), and the wind against the movement.
            Vector3 felt = transform.InverseTransformDirection(Physics.gravity - smoothAccel - velocity * velocity.magnitude * profile.drag) / Gravity;
            Vector2 sideways = new Vector2(felt.x, felt.z) * SwayPerG;
            // Squashed by more than the usual 1 g down, stretched by less (a crest, the air): its own up is +y.
            float vertical = Mathf.Clamp(-felt.y - 1f, -MaxG, MaxG) * -SquashPerG * profile.squash;

            pending = Mathf.Min(pending + dt, 0.1f);
            while (pending >= Step)
            {
                pending -= Step;
                swayVelocity += (stiffness * (sideways - sway) - damper * swayVelocity) * Step;
                sway += swayVelocity * Step;
                whipVelocity += (lagStiffness * (sway - whip) - lagDamper * whipVelocity) * Step;
                whip += whipVelocity * Step;
                squashVelocity += (squashStiffness * (vertical - squash) - squashDamper * squashVelocity) * Step;
                squash += squashVelocity * Step;
            }
            if (!Finite(sway) || !Finite(whip) || !float.IsFinite(squash) || !Finite(smoothAccel))
            {
                sway = swayVelocity = whip = whipVelocity = Vector2.zero;
                squash = squashVelocity = 0f;
                smoothAccel = lastVelocity = Vector3.zero;
            }
            sway = Vector2.ClampMagnitude(sway, MaxSway);
            whip = Vector2.ClampMagnitude(whip, MaxSway * 1.3f);
            squash = Mathf.Clamp(squash, -MaxSquash, MaxSquash);
            Apply();
        }

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        static bool Finite(Vector2 v) => float.IsFinite(v.x) && float.IsFinite(v.y);

        void Apply()
        {
            // The base stays stuck to the roof: nothing turns the whole hat (a turn about its middle dipped one side of the
            // brim into the roof). The lean is a shear growing with the height, the bend starts above the brim, and no
            // point ever goes below where it was modelled from the floor up.
            transform.localRotation = restRotation;
            if (mesh == null) return;
            Vector3 lean = new(sway.x, 0f, sway.y);
            Vector3 shear = lean * profile.tilt;
            float from = profile.bendFrom * height, span = Mathf.Max(0.05f, height - from);
            Vector3 baseBend = lean * profile.flex;
            Vector3 topBend = new Vector3(whip.x - sway.x, 0f, whip.y - sway.y) * profile.flex;
            float stretch = squash;
            // The brim's band (the lowest few centimetres) is held where it is; above it the jelly takes over.
            float hold = Mathf.Min(0.04f, height * 0.08f);
            for (int i = 0; i < stock.Length; i++)
            {
                Vector3 s0 = stock[i];
                Vector3 v = s0;
                float h = Mathf.Clamp01(v.y / height);
                float free = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v.y / hold));
                float t = Mathf.Clamp01((v.y - from) / span);
                // Squash and stretch from the floor up: taller and thinner, or lower and wider (the floor itself fixed).
                v.y *= 1f + stretch * h;
                float bulge = 1f - stretch * 0.5f * Mathf.Sin(h * Mathf.PI) * free;
                v.x *= bulge;
                v.z *= bulge;
                v.x += shear.x * h;
                v.z += shear.z * h;
                if (t > 0f)
                {
                    float t2 = t * t;
                    Vector3 d = baseBend * t2 + topBend * (t2 * t);
                    v.x += d.x;
                    v.z += d.z;
                    v.y -= d.sqrMagnitude / (2f * span) * t;
                }
                // Held at the floor, and never below its own height there.
                v = Vector3.Lerp(s0, v, free);
                if (s0.y >= 0f && v.y < Mathf.Min(s0.y, hold)) v.y = Mathf.Min(s0.y, hold);
                bent[i] = v;
            }
            mesh.vertices = bent;
        }
    }
}
