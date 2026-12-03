using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Jelly motion of a hat from the g-force it feels (acceleration plus gravity, in hat space). Visual only, computed per machine.</summary>
    [DisallowMultipleComponent]
    public class HatJiggle : MonoBehaviour
    {
        // sway frequency (Hz) and damping, top flex, tilt, squash, bend start (share of height), wind drag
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

        // sway at the top per sideways g (m); squash per g beyond the usual 1
        const float SwayPerG = 0.07f, SquashPerG = 0.055f;
        // top follows the base through its own slower spring: the whip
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

        Vector2 sway, swayVelocity; // x across, z along the hat, m
        Vector2 whip, whipVelocity; // the top, follows sway
        float squash, squashVelocity; // negative squashed, positive stretched
        Vector3 lastPosition, lastVelocity, smoothAccel;
        bool primed;
        float pending;
        Vector3 restScale;
        float popAge = -1f;
        const float PopTime = 0.35f;

        public void Pop()
        {
            popAge = 0f;
            transform.localScale = Vector3.zero;
            squashVelocity = 6f;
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
            // start at rest on first frames, teleports and NaN: a NaN vertex makes bloom flare over the screen
            if (!primed || (position - lastPosition).sqrMagnitude > 25f || !Finite(velocity) || !Finite(lastVelocity))
            {
                lastPosition = position;
                lastVelocity = smoothAccel = Vector3.zero;
                primed = true;
                sway = swayVelocity = whip = whipVelocity = Vector2.zero;
                squash = squashVelocity = 0f;
                return;
            }
            // smoothed: remote cars move in network snapshot steps that would shake the hat
            Vector3 accel = Vector3.ClampMagnitude((velocity - lastVelocity) / dt, MaxG * Gravity);
            smoothAccel = Vector3.Lerp(smoothAccel, accel, 1f - Mathf.Exp(-dt / AccelSmoothing));
            lastPosition = position;
            lastVelocity = velocity;

            // g felt in hat space: gravity less acceleration, plus wind against the movement
            Vector3 felt = transform.InverseTransformDirection(Physics.gravity - smoothAccel - velocity * velocity.magnitude * profile.drag) / Gravity;
            Vector2 sideways = new Vector2(felt.x, felt.z) * SwayPerG;
            // squashed above 1 g down, stretched below (crest, air)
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
            // no whole-hat rotation (it dipped the brim into the roof); lean is a shear growing with height
            transform.localRotation = restRotation;
            if (mesh == null) return;
            Vector3 lean = new(sway.x, 0f, sway.y);
            Vector3 shear = lean * profile.tilt;
            float from = profile.bendFrom * height, span = Mathf.Max(0.05f, height - from);
            Vector3 baseBend = lean * profile.flex;
            Vector3 topBend = new Vector3(whip.x - sway.x, 0f, whip.y - sway.y) * profile.flex;
            float stretch = squash;
            // lowest few cm (brim) stay put
            float hold = Mathf.Min(0.04f, height * 0.08f);
            for (int i = 0; i < stock.Length; i++)
            {
                Vector3 s0 = stock[i];
                Vector3 v = s0;
                float h = Mathf.Clamp01(v.y / height);
                float free = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v.y / hold));
                float t = Mathf.Clamp01((v.y - from) / span);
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
                v = Vector3.Lerp(s0, v, free);
                if (s0.y >= 0f && v.y < Mathf.Min(s0.y, hold)) v.y = Mathf.Min(s0.y, hold);
                bent[i] = v;
            }
            mesh.vertices = bent;
        }
    }
}
