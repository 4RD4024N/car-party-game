using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Jelly motion of a hat from the g-force it feels (acceleration plus gravity, in hat space): it sways and
    /// squashes, turns late with the car, hops off the roof after a hard landing, and its brim flaps. Visual only, computed per machine.</summary>
    [DisallowMultipleComponent]
    public class HatJiggle : MonoBehaviour
    {
        // sway frequency (Hz) and damping, top flex, tilt, squash, bend start (share of height), wind drag, brim flap
        struct Profile
        {
            public float frequency, damping, flex, tilt, squash, bendFrom, drag, brim;

            public Profile(float frequency, float damping, float flex, float tilt, float squash, float bendFrom, float drag, float brim = 0f)
            {
                this.frequency = frequency;
                this.damping = damping;
                this.flex = flex;
                this.tilt = tilt;
                this.squash = squash;
                this.bendFrom = bendFrom;
                this.drag = drag;
                this.brim = brim;
            }
        }

        static Profile ProfileOf(string id) => id switch
        {
            "wizard" => new Profile(1.9f, 0.12f, 1.2f, 0.25f, 0.8f, 0.10f, 0.006f, 1f),
            "party" => new Profile(2.5f, 0.13f, 0.9f, 0.30f, 0.8f, 0.05f, 0.004f),
            "chef" => new Profile(2.4f, 0.14f, 0.7f, 0.25f, 1.0f, 0.30f, 0.003f),
            "beanie" => new Profile(2.8f, 0.14f, 0.6f, 0.25f, 0.9f, 0.30f, 0.002f),
            "tophat" => new Profile(3.0f, 0.15f, 0.4f, 0.40f, 0.6f, 0.15f, 0.002f, 0.35f),
            "cowboy" => new Profile(3.0f, 0.16f, 0.35f, 0.40f, 0.5f, 0.10f, 0.002f, 0.9f),
            "cap" => new Profile(3.4f, 0.17f, 0.3f, 0.35f, 0.4f, 0.10f, 0.0015f, 0.5f),
            _ => new Profile(3.4f, 0.17f, 0.25f, 0.40f, 0.35f, 0.10f, 0.0015f), // crown, viking, propeller
        };

        // sway at the top per sideways g (m); squash per g beyond the usual 1
        const float SwayPerG = 0.07f, SquashPerG = 0.055f;
        // top follows the base through its own slower spring: the whip
        const float LagFrequency = 0.65f, LagDamping = 0.11f, SquashDamping = 0.13f;
        const float MaxSway = 0.2f, MaxSquash = 0.14f, MaxG = RideFeel.MaxG, Step = 1f / 120f, Gravity = RideFeel.Gravity;
        // the turn it is late by (rad per rad/s of turning), how much of it the whole hat slips on the roof
        const float LatePerTurn = 2f, TwistDamping = 0.13f, MaxTwist = 0.4f, Slip = 0.45f;
        // squash springing back faster than this (1/s) throws the hat off the roof; m/s per 1/s above it, the fastest, the highest (m)
        const float HopFrom = 0.7f, HopGain = 0.6f, MaxHopSpeed = 1.1f, MaxLift = 0.14f, HopTilt = 0.22f;
        // the brim's own spring (Hz), its flap (m) per g and with the sway, the most it moves
        const float BrimPace = 5.2f, BrimDamping = 0.11f, BrimPerG = 0.016f, BrimWithSway = 0.35f, MaxBrim = 0.055f;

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
        float twist, twistVelocity, twistStiffness, twistDamper;
        float lift, liftVelocity;
        float brim, brimVelocity, brimStiffness, brimDamper;
        RideFeel feel;
        float pending, time, seed;
        Vector3 restScale, restPosition;
        // brim's edge from the middle, m
        float reach = 0.25f;
        float popAge = -1f;
        const float PopTime = 0.35f;

        public void Pop()
        {
            popAge = 0f;
            transform.localScale = Vector3.zero;
            squashVelocity = 6f;
            twistVelocity = 5f;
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
            float tw = w * 0.75f;
            twistStiffness = tw * tw;
            twistDamper = 2f * TwistDamping * tw;
            float bw = 2f * Mathf.PI * BrimPace;
            brimStiffness = bw * bw;
            brimDamper = 2f * BrimDamping * bw;
            seed = Random.Range(0f, 100f);
            restRotation = transform.localRotation;
            restPosition = transform.localPosition;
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
                Measure();
            }
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
        }

        void LateUpdate() => Advance(Time.deltaTime);

        public void Advance(float dt)
        {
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
            // the roof under it, not the hat itself: its own hops are no push
            if (!feel.Read(transform.parent ? transform.parent : transform, dt))
            {
                Rest();
                return;
            }
            time += dt;

            // g felt in hat space: gravity less acceleration, plus gusty wind against the movement
            Vector3 wind = -feel.velocity * (feel.velocity.magnitude * profile.drag);
            wind += wind * (0.25f * RideFeel.Gust(time, 2.9f, seed)) + Vector3.Cross(Vector3.up, wind) * (0.4f * RideFeel.Gust(time, 3.7f, seed + 11f));
            Vector3 felt = Quaternion.Inverse(Level) * (Physics.gravity - feel.accel + wind) / Gravity;
            // a breath of air, so it is never quite still
            Vector2 breeze = new Vector2(RideFeel.Gust(time, 0.45f, seed + 23f), RideFeel.Gust(time, 0.4f, seed + 37f)) * (0.16f * profile.flex);
            Vector2 sideways = (new Vector2(felt.x, felt.z) + breeze) * SwayPerG;
            // squashed above 1 g down, stretched below (crest, air)
            float vertical = Mathf.Clamp(-felt.y - 1f, -MaxG, MaxG) * -SquashPerG * profile.squash;
            float late = feel.yawAccel * LatePerTurn;
            // up when the car drops away from under it, down on a landing, up in the wind
            float brimTo = Mathf.Clamp(Mathf.Clamp(felt.y + 1f, -3f, 3f) * BrimPerG + wind.magnitude / Gravity * 0.02f, -MaxBrim, MaxBrim);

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
                twistVelocity += (-twistStiffness * twist - twistDamper * twistVelocity - late) * Step;
                twist += twistVelocity * Step;
                brimVelocity += (brimStiffness * (brimTo - brim) - brimDamper * brimVelocity) * Step;
                brim += brimVelocity * Step;
                Hop(felt.y);
            }
            if (!RideFeel.Finite(sway) || !RideFeel.Finite(whip) || !float.IsFinite(squash + twist + brim + lift)) Rest();
            sway = Vector2.ClampMagnitude(sway, MaxSway);
            whip = Vector2.ClampMagnitude(whip, MaxSway * 1.3f);
            squash = Mathf.Clamp(squash, -MaxSquash, MaxSquash);
            twist = Mathf.Clamp(twist, -MaxTwist, MaxTwist);
            brim = Mathf.Clamp(brim, -MaxBrim, MaxBrim);
            Apply();
        }

        // the hat's frame as it sits, without its own hop and slip
        Quaternion Level => transform.parent ? transform.parent.rotation * restRotation : restRotation;

        void Rest()
        {
            sway = swayVelocity = whip = whipVelocity = Vector2.zero;
            squash = squashVelocity = twist = twistVelocity = brim = brimVelocity = lift = liftVelocity = 0f;
        }

        // off the roof: thrown by its own spring after a squash, or the car dropping away; it lands with a thump
        void Hop(float feltUp)
        {
            if (lift <= 0f && liftVelocity <= 0f)
            {
                if (squash > 0f && squashVelocity > HopFrom) liftVelocity = Mathf.Min(MaxHopSpeed, (squashVelocity - HopFrom) * HopGain);
                else if (feltUp > 0.35f) liftVelocity = 0.02f;
                else return;
            }
            // a little of its own weight always, so it comes back while the car itself is falling
            liftVelocity += (Mathf.Min(feltUp, 0.6f) * Gravity - 2.5f) * Step;
            lift = Mathf.Min(lift + liftVelocity * Step, MaxLift);
            if (lift > 0f) return;
            float thump = -liftVelocity;
            lift = 0f;
            squashVelocity -= thump * 1.1f * profile.squash;
            brimVelocity -= thump * 0.5f;
            liftVelocity = thump > 0.6f ? thump * 0.25f : 0f;
        }

        // a hat this little moved looks the same (m, share of height); beyond Far its wobble is not seen
        const float StillSway = 0.0004f, StillSquash = 0.0008f, Far = 60f;
        Vector2 shownSway, shownWhip;
        float shownSquash = float.NaN, shownTwist, shownBrim;
        const float StillTwist = 0.002f;
        // per vertex, the parts of the bend that never change
        float[] heightShare, freedom, bendShare, bulgeShare, brimShare;
        float hold;
        Renderer look;

        void Measure()
        {
            look = GetComponent<Renderer>();
            // lowest few cm (brim) stay put
            hold = Mathf.Min(0.04f, height * 0.08f);
            float from = profile.bendFrom * height, span = Mathf.Max(0.05f, height - from);
            heightShare = new float[stock.Length];
            freedom = new float[stock.Length];
            bendShare = new float[stock.Length];
            bulgeShare = new float[stock.Length];
            brimShare = new float[stock.Length];
            // the crown's radius above the brim, the brim's edge beyond it
            float crown = 0f;
            reach = 0f;
            foreach (var p in stock)
            {
                float r = new Vector2(p.x, p.z).magnitude;
                reach = Mathf.Max(reach, r);
                if (p.y > height * 0.45f && p.y < height * 0.6f) crown = Mathf.Max(crown, r);
            }
            for (int i = 0; i < stock.Length; i++)
            {
                float y = stock[i].y, h = Mathf.Clamp01(y / height), free = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(y / hold));
                heightShare[i] = h;
                freedom[i] = free;
                bendShare[i] = Mathf.Clamp01((y - from) / span);
                bulgeShare[i] = 0.5f * Mathf.Sin(h * Mathf.PI) * free;
                float outer = Mathf.Clamp01((new Vector2(stock[i].x, stock[i].z).magnitude - crown * 1.05f) / Mathf.Max(0.04f, reach - crown * 1.05f));
                brimShare[i] = y < height * 0.45f ? outer * outer * profile.brim : 0f;
            }
        }

        bool Worth()
        {
            if (float.IsNaN(shownSquash)) return true;
            if ((sway - shownSway).sqrMagnitude < StillSway * StillSway && (whip - shownWhip).sqrMagnitude < StillSway * StillSway
                && Mathf.Abs(squash - shownSquash) < StillSquash && Mathf.Abs(twist - shownTwist) < StillTwist && Mathf.Abs(brim - shownBrim) < StillSway) return false;
            if (look && !look.isVisible) return false;
            var cam = Camera.main;
            return !cam || (cam.transform.position - transform.position).sqrMagnitude < Far * Far;
        }

        void Apply()
        {
            // on the roof the hat only slips round (a tilt dipped the brim into it); the lean is a shear growing with height.
            // Off it, it tips as far as its edge has room
            var pose = Quaternion.AngleAxis(twist * Slip * Mathf.Rad2Deg, Vector3.up);
            if (lift > 0f)
            {
                Vector2 to = Vector2.ClampMagnitude(sway / 0.06f, 1f);
                float tip = Mathf.Min(HopTilt, 0.8f * lift / Mathf.Max(0.1f, reach)) * to.magnitude;
                if (tip > 1e-4f) pose = Quaternion.AngleAxis(tip * Mathf.Rad2Deg, new Vector3(to.y, 0f, -to.x)) * pose;
            }
            transform.localRotation = restRotation * pose;
            transform.localPosition = restPosition + restRotation * Vector3.up * (lift * restScale.y);
            if (mesh == null || !Worth()) return;
            (shownSway, shownWhip, shownSquash, shownTwist, shownBrim) = (sway, whip, squash, twist, brim);
            float wring = twist * (1f - Slip) * Mathf.Min(1f, profile.flex);
            // the brim follows the crown's sway: up on the side it leans from
            Vector2 slope = (whip - sway * 1.6f) * BrimWithSway / Mathf.Max(0.1f, reach);
            Vector3 lean = new(sway.x, 0f, sway.y);
            Vector3 shear = lean * profile.tilt;
            float span = Mathf.Max(0.05f, height - profile.bendFrom * height);
            Vector3 baseBend = lean * profile.flex;
            Vector3 topBend = new Vector3(whip.x - sway.x, 0f, whip.y - sway.y) * profile.flex;
            float stretch = squash;
            for (int i = 0; i < stock.Length; i++)
            {
                Vector3 s0 = stock[i];
                Vector3 v = s0;
                float h = heightShare[i], free = freedom[i], t = bendShare[i];
                v.y *= 1f + stretch * h;
                float bulge = 1f - stretch * bulgeShare[i];
                v.x = v.x * bulge + shear.x * h;
                v.z = v.z * bulge + shear.z * h;
                if (t > 0f)
                {
                    float t2 = t * t, t3 = t2 * t;
                    float dx = baseBend.x * t2 + topBend.x * t3, dz = baseBend.z * t2 + topBend.z * t3;
                    v.x += dx;
                    v.z += dz;
                    v.y -= (dx * dx + dz * dz) / (2f * span) * t;
                    float turn = wring * t, c = 1f - turn * turn * 0.5f;
                    (v.x, v.z) = (v.x * c + v.z * turn, v.z * c - v.x * turn);
                }
                v.x = s0.x + (v.x - s0.x) * free;
                v.y = s0.y + (v.y - s0.y) * free;
                v.z = s0.z + (v.z - s0.z) * free;
                if (s0.y >= 0f && v.y < Mathf.Min(s0.y, hold)) v.y = Mathf.Min(s0.y, hold);
                // down it has only the roof
                if (brimShare[i] > 0f) v.y += brimShare[i] * Mathf.Clamp(brim + slope.x * s0.x + slope.y * s0.z, -0.008f, MaxBrim);
                bent[i] = v;
            }
            mesh.vertices = bent;
        }
    }
}
