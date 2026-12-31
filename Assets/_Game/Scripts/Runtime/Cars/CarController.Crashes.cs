using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    public partial class CarController
    {
        // body colliders are frictionless, so friction is added above the centre of mass: a car on its roof would skate
        Impact.CarScrape scrape;
        /// <summary>This car's scrape state and effects (added on first use).</summary>
        public Impact.CarScrape Scrape => scrape ? scrape : scrape = Impact.CarScrape.On(this);

        void OnCollisionStay(Collision collision)
        {
            if (simulate) Scrape.Report(collision);
            if (simulate && collision.rigidbody && collision.rigidbody.TryGetComponent(out CarController car) && car != this)
            {
                lastTouch[car] = Time.time;
                if (CarContact(collision, car, out _, out Vector3 between))
                {
                    if (car.loose) ReportLoosePush(collision, between, car);
                    else if (!car.simulate) PushProxy(between, car);
                    RubAgainst(collision, between, car);
                }
                LimitCrashHop(); // pressed together after the hit, the solver keeps pushing the bodies apart, up too
            }
            else if (loose && collision.rigidbody && collision.rigidbody.TryGetComponent(out CarController toucher) && toucher != this)
            {
                looseTouchedAt = Time.time;
                if (CarContact(collision, toucher, out _, out Vector3 between)) RubAgainst(collision, between, toucher);
                LimitCrashHop();
            }
            if (Physical && (!collision.rigidbody || !collision.rigidbody.GetComponent<CarController>()))
            {
                NoteBodyOnGround(collision);
                LimitKerbLaunch(collision);
                StepUpKerb(collision);
            }
            if (!Physical || roofFriction <= 0f) return;
            if (Vector3.Dot(transform.up, Vector3.up) > OverUpness) return;
            // upside down in a loop on its wheels it is driving: a brush with the rail is no slide on the roof
            if (OnStuntSurface && GroundedWheelCount >= 2) return;
            if (collision.rigidbody && collision.rigidbody.GetComponent<CarController>()) return;

            Vector3 up = transform.up;
            Vector3 point = Vector3.zero, normal = Vector3.zero;
            int roof = 0;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                // every body face but the floor pan, judged by normal not height: on its side the lower corners dropped out and the car skated like on ice
                if (Vector3.Dot(contact.normal, up) > 0.5f) continue;
                point += contact.point;
                normal += contact.normal;
                roof++;
            }
            if (roof == 0 || normal.sqrMagnitude < 0.0001f) return;
            point /= roof;
            normal.Normalize();

            // contacts are frictionless, so the collision's impulse is the ground's push: Coulomb friction from it, never more than stops the sliding
            Vector3 slip = rb.GetPointVelocity(point);
            if (collision.rigidbody) slip -= collision.rigidbody.GetPointVelocity(point);
            slip -= normal * Vector3.Dot(slip, normal);
            float speed = slip.magnitude;
            if (speed < 0.05f) return;
            float push = Mathf.Abs(Vector3.Dot(collision.impulse, normal)) * roof / Mathf.Max(1, collision.contactCount);
            float impulse = Mathf.Min(roofFriction * push, rb.mass * speed * 0.5f);
            rb.AddForceAtPosition(-slip / speed * impulse, point, ForceMode.Impulse);
        }

        float lastCrashTime = -1f, lastCrashSpeed;
        const float MinWorldTouch = 1.5f;   // m/s into a wall or prop: heard and felt, a crash only from minCrashSpeed

        // a loose proxy hitting the world or a proxy: no hit raised, its owner's machine does that
        void LooseCollision(Collision collision)
        {
            if (!collision.rigidbody || !collision.rigidbody.TryGetComponent(out CarController other))
            {
                LimitKerbLaunch(collision);
                StepUpKerb(collision);
                return;
            }
            looseTouchedAt = Time.time;
            if (other.simulate) return;
            if (CarContact(collision, other, out _, out Vector3 normal)) ShareMomentum(other, normal);
            LimitCrashHop();
        }

        void OnCollisionEnter(Collision collision)
        {
            // only the machine simulating this car reacts; proxies mirror the result
            if (loose) LooseCollision(collision);
            if (!simulate) return;
            if (!collision.rigidbody || !collision.rigidbody.TryGetComponent(out CarController other))
            {
                LimitKerbLaunch(collision);
                StepUpKerb(collision);
                Crash(collision);
                return;
            }

            lastTouch[other] = Time.time;
            if (!CarContact(collision, other, out Vector3 point, out Vector3 normal)) return;

            if (!other.simulate)
            {
                float now = Time.time;
                // echo: this crash already came from the other car's machine (ApplyRemoteShove) and the proxy, shown a little in the past, only now reaches the spot.
                // felt once already, so the solver's answer is undone and the two pass through each other until apart
                if (lastRemoteShoveFrom.TryGetValue(other, out float felt) && now - felt < HitEchoWindow)
                {
                    UndoContact(normal);
                    if (other.loose) other.UndoContact(normal);
                    Ghost(other);
                    CrashStats.SeenThereFirst++;
                    return;
                }
                // a second contact right after a crash (a bounce back into it): its machine would drop a second crash report,
                // so this is a push between two masses only, as a lasting contact is (PushProxy)
                if (lastShoveFrom.TryGetValue(other, out float shoved) && now - shoved < HitEchoWindow)
                {
                    PushProxy(normal, other);
                    other.TakeLooseCrash(this, -normal, false, default);
                    return;
                }
                // met before it was loosened (a jump in its place, a third car): a real body from here
                if (Collides(other)) other.Loosen();
                // online the other car is a kinematic proxy: the solver stops this car on it as on a wall; this car leaves as two real masses would
                ShareMomentum(other, normal);
                // the proxy is shown a little in the past: its own machine may never see this contact. Its shove as this machine saw the hit
                // (momentum share included) goes to its owner, who drops it if it felt the same hit
                bool crashed = other.ShoveFrom(this, point, -normal, out Shove theirs);
                other.TakeLooseCrash(this, -normal, crashed, theirs);
                if (other.loose) other.LimitCrashHop();
                if (crashed)
                {
                    theirs.Push += -normal * (other.NormalSpeedAfter(this, -normal) - Vector3.Dot(other.lastVelocity, -normal));
                    RemoteBumped?.Invoke(other, theirs, point);
                }
            }

            else
            {
                // both simulated here: each leaves as two real cars do (momentum kept, energy lost to crumple), from the speeds before the step so the two agree
                ShareMomentum(other, normal);
            }
            LimitCrashHop();

            if (!ShoveFrom(other, point, normal, out Shove mine))
            {
                CarTouch(other, point, normal);
                return;
            }
            if (ApplyShove(other, mine, point) && !other.simulate) CrashStats.SeenHere++;
        }

        const float MinTouchSpeed = 1.2f;   // m/s closing
        // always below ImpactEvent.MinSpeed, so modes never count a touch as a crash
        const float MaxTouchSpeed = 2.75f;
        const float TouchRepeat = 0.25f;    // s
        float touchedAt = float.NegativeInfinity;

        // too gentle for a crash: heard and felt, no shove or Bumped
        void CarTouch(CarController other, Vector3 point, Vector3 normal)
        {
            float closing = Vector3.Dot(other.lastVelocity - lastVelocity, normal);
            if (!(closing >= MinTouchSpeed) || closing >= minBumpSpeed || Time.time - touchedAt < TouchRepeat) return;
            touchedAt = Time.time;
            if (Impacted != null) RaiseCarImpact(other, new Shove { Impact = Mathf.Min(closing, MaxTouchSpeed) }, point);
        }

        // the hardest crash lately (CrashFeel.Hardness) and when
        float crashHardness, crashedAt = float.NegativeInfinity;

        void NoteCrash(float closingSpeed)
        {
            float hardness = CrashFeel.Hardness(closingSpeed);
            // not a softer one while a harder one still shows
            if (hardness <= 0f || hardness < crashHardness && Time.time - crashedAt < CrashLiftHold) return;
            crashHardness = hardness;
            crashedAt = Time.time;
        }

        // what a crash right now may do to the body
        float HardnessNow => Time.time - crashedAt < CrashLiftHold ? crashHardness : 0f;

        /// <summary>A car-on-car shove, as one car feels it (see <see cref="ShoveFrom"/>).</summary>
        public struct Shove
        {
            /// <summary>Velocity change (m/s) and yaw spin (rad/s) the car gets.</summary>
            public Vector3 Push;
            public float Yaw;
            /// <summary>Closing speed across the contact; how fast the other car drove into this one and this one into it.</summary>
            public float Impact, IntoMe, IntoThem;
        }

        /// <summary>Where simulated, a car this car's proxy hit on another machine (a Shove raised there). Its owner applies it with ApplyRemoteShove.</summary>
        public event Action<CarController, Shove, Vector3> RemoteBumped;

        /// <summary>Seconds within which a second shove from the same car counts as the same crash (seen directly and by report); the network player sets it from lag</summary>
        public float HitEchoWindow { get; set; } = 0.4f;

        readonly Dictionary<CarController, float> lastShoveFrom = new();
        // closing speed of that shove; a repeat this much harder within HitEchoWindow is the same crash felt too softly the first time
        readonly Dictionary<CarController, float> lastShoveImpact = new();
        const float HarderEcho = 1.5f;
        // when a shove from that car last came in from its machine (the echo in OnCollisionEnter)
        readonly Dictionary<CarController, float> lastRemoteShoveFrom = new();

        // Proxies this car passes through for now (an echo), from when; see ReleaseGhosts.
        readonly Dictionary<CarController, float> ghosts = new();
        static readonly List<CarController> releasedGhosts = new();
        const float MinGhostTime = 0.1f;
        const float MaxGhostTime = 3f;

        // The contact undone along its normal: this car keeps the speed it had there before the step, and its spin.
        void UndoContact(Vector3 normal)
        {
            Vector3 velocity = rb.linearVelocity;
            rb.linearVelocity = velocity + normal * (Vector3.Dot(lastVelocity, normal) - Vector3.Dot(velocity, normal));
            rb.angularVelocity = lastAngularVelocity;
        }

        void Ghost(CarController other)
        {
            SetCollisionWith(other, false);
            ghosts[other] = Time.time;
        }

        void SetCollisionWith(CarController other, bool collide)
        {
            foreach (var mine in colliders)
            foreach (var theirs in other.colliders)
                if (mine && theirs) Physics.IgnoreCollision(mine, theirs, !collide);
        }

        // a ghosted proxy collides again once apart (never while overlapping: the solver would throw them apart), or after MaxGhostTime
        void ReleaseGhosts()
        {
            float now = Time.time;
            releasedGhosts.Clear();
            foreach (var pair in ghosts)
            {
                var other = pair.Key;
                float since = now - pair.Value;
                if (other && (since < MinGhostTime || (since < MaxGhostTime && Overlaps(other)))) continue;
                releasedGhosts.Add(other);
            }
            foreach (var other in releasedGhosts)
            {
                if (other) SetCollisionWith(other, true);
                ghosts.Remove(other);
            }
        }

        bool Overlaps(CarController other)
        {
            foreach (var mine in colliders)
            {
                if (!mine || !mine.enabled) continue;
                Bounds bounds = mine.bounds;
                bounds.Expand(0.3f);
                foreach (var theirs in other.colliders)
                    if (theirs && theirs.enabled && bounds.Intersects(theirs.bounds)) return true;
            }
            return false;
        }

        // this car's shove from other across a contact at point, normal flat and into this car; velocities from before the step; false when barely closing
        bool ShoveFrom(CarController other, Vector3 point, Vector3 normal, out Shove shove)
        {
            shove = default;
            // closing speed across the contact: a crash at all (a gentle nudge between racing cars is none) and who drove into whom
            Vector3 closing = other.lastVelocity - lastVelocity;
            closing.y = 0f;
            float impact = Vector3.Dot(closing, normal);
            if (!float.IsFinite(impact) || impact < minBumpSpeed) return false;
            impact = Mathf.Min(impact, MaxBumpImpact);

            float intoMe = Mathf.Max(0f, Vector3.Dot(other.lastVelocity, normal));
            float intoThem = Mathf.Max(0f, -Vector3.Dot(lastVelocity, normal));

            // along the contact the car leaves as two real cars do (ShareMomentum: momentum and restitution), not the rammer's whole energy;
            // this speed gave it along the contact, the spin of an off-centre hit follows from it
            float gained = Mathf.Max(0f, NormalSpeedAfter(other, normal) - Vector3.Dot(lastVelocity, normal));

            // rub drags this car the other's way: Coulomb friction from how hard the blow pressed them together, capped at this car's share of evening out their sliding
            Vector3 rub = RubFrom(closing - normal * impact, gained, other);

            // hit off-centre the car spins about its centre of mass; capped so a bumper tap turns it rather than sending it into a top
            Vector3 lever = point - rb.worldCenterOfMass;
            lever.y = 0f;
            float yaw = Vector3.Cross(lever, normal * gained + rub).y * bumpSpin;

            shove = new Shove
            {
                // momentum along the contact is not in here: ShareMomentum sets it where simulated, a report adds it elsewhere (OnCollisionEnter)
                // no lift: a hit car hops off the ground instead of being shoved along it
                Push = rub,
                Yaw = Mathf.Clamp(yaw, -3f, 3f),
                Impact = impact,
                IntoMe = intoMe,
                IntoThem = intoThem,
            };
            return true;
        }

        /// <summary>Two cars this close to the same heading (cosine) meet face to face: see <see cref="CarContactNormal"/>.</summary>
        const float AlignedCars = 0.85f;
        /// <summary>Either side of <see cref="AlignedCars"/> the face-to-face normal fades into the other (cosine).</summary>
        const float AlignedFade = 0.05f;
        /// <summary>How far apart the lengthwise and sideways overlap (shares of the two boxes) must be for a hit to be purely one of them.</summary>
        const float FaceFade = 0.3f;
        /// <summary>Weight of the line between the centres against the contacts' normal, for cars not on one heading.</summary>
        const float CentresWeight = 0.6f;

        // direction a car-on-car crash pushes this car (flat, into it); bodies are rounded hulls, so a bumper corner reports a slanted normal that would send the car ahead off sideways
        // cars on about the same heading meet face to face like boxes (along or across, by overlap); others lean to the line between centres
        // both cars work it out alike (opposite ways) so the shared momentum balances
        Vector3 CarContactNormal(CarController other, Vector3 contactNormal)
        {
            Vector3 centres = transform.position - other.transform.position;
            Vector3 mine = transform.forward, theirs = other.transform.forward;
            centres.y = mine.y = theirs.y = 0f;
            if (centres.sqrMagnitude < 1e-4f || mine.sqrMagnitude < 0.01f || theirs.sqrMagnitude < 0.01f) return contactNormal;
            mine.Normalize();
            theirs.Normalize();
            float aligned = Vector3.Dot(mine, theirs);
            Vector3 blended = Vector3.Lerp(contactNormal, centres.normalized, CentresWeight);
            blended.y = 0f;
            blended = blended.sqrMagnitude > 1e-4f ? blended.normalized : contactNormal;
            // online each machine sees the other car a little off its place: the choices below fade into each other,
            // so a small difference in where it stands is a small difference in the normal, never a quarter turn
            float boxed = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(AlignedCars - AlignedFade, AlignedCars + AlignedFade, Mathf.Abs(aligned)));
            if (boxed <= 0f) return blended;

            Vector3 heading = (mine + (aligned > 0f ? theirs : -theirs)).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, heading);
            Vector3 half = BodyBox().halfExtents, theirHalf = other.BodyBox().halfExtents;
            float along = Vector3.Dot(centres, heading) / Mathf.Max(0.1f, half.z + theirHalf.z);
            float side = Vector3.Dot(centres, across) / Mathf.Max(0.1f, half.x + theirHalf.x);
            // a clear rear-end or side swipe is straight along or across as before; a corner clipped lies between the two
            float lengthwise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-FaceFade, FaceFade, Mathf.Abs(along) - Mathf.Abs(side)));
            Vector3 box = heading * (Mathf.Sign(along) * lengthwise) + across * (Mathf.Sign(side) * (1f - lengthwise));
            Vector3 normal = Vector3.Lerp(blended, box.sqrMagnitude > 1e-4f ? box.normalized : blended, boxed);
            normal.y = 0f;
            return normal.sqrMagnitude > 1e-4f ? normal.normalized : blended;
        }

        // velocity change friction between the bodies gives this car: slide = other car's speed past this one along the contact (flat),
        // pressed = speed change the push gave this car; Coulomb (carRubFriction times it), capped at this car's mass share of stopping the sliding
        Vector3 RubFrom(Vector3 slide, float pressed, CarController other)
        {
            slide.y = 0f;
            float speed = slide.magnitude;
            if (!(speed > 0.05f) || !(pressed > 0f) || carRubFriction <= 0f) return Vector3.zero;
            float mine = Mathf.Max(1f, rb.mass), theirs = Mathf.Max(1f, other.rb.mass);
            float change = Mathf.Min(carRubFriction * pressed, speed * theirs / (mine + theirs));
            return float.IsFinite(change) ? slide / speed * change : Vector3.zero;
        }

        // where simulated, two cars leaning or sliding on each other (OnCollisionStay): frictionless bodies would skate past like ice, so friction from how hard they press
        void RubAgainst(Collision collision, Vector3 normal, CarController other)
        {
            if (carRubFriction <= 0f) return;
            // how hard they press: solver's push this step; against a proxy a wall's push, scaled by the mass share as ShareMomentum would
            float pressed = Mathf.Abs(Vector3.Dot(collision.impulse, normal)) / Mathf.Max(1f, rb.mass);
            if (!other.Physical)
                pressed *= Mathf.Max(1f, other.rb.mass) / (Mathf.Max(1f, rb.mass) + Mathf.Max(1f, other.rb.mass));
            Vector3 slide = other.lastVelocity - lastVelocity;
            slide -= normal * Vector3.Dot(slide, normal);
            Vector3 rub = RubFrom(slide, pressed, other);
            if (rub.sqrMagnitude > 1e-6f) rb.AddForce(rub, ForceMode.VelocityChange);
        }

        /// <summary>Where simulated, while pushing another player's proxy: the velocity change that car gets this step. Its owner applies it with ApplyRemotePush.</summary>
        public event Action<CarController, Vector3> RemotePushed;

        // cars touched here lately: while touching, this machine's own contact pushes them apart, so the other machine's reports of the same push are dropped
        const float TouchMemory = 0.15f;
        readonly Dictionary<CarController, float> lastTouch = new();

        // a slow, lasting push against a kinematic proxy (sumo shove, leaning): the solver holds this car like a wall; they share speed along the contact as two real masses, the other's share goes to its owner
        void PushProxy(Vector3 normal, CarController other)
        {
            if (Vector3.Dot(other.lastVelocity - lastVelocity, normal) < 0.05f) return;
            ShareMomentum(other, normal);
            Vector3 theirs = -normal;
            float change = other.NormalSpeedAfter(this, theirs) - Vector3.Dot(other.lastVelocity, theirs);
            if (float.IsFinite(change) && change > 0f) RemotePushed?.Invoke(other, theirs * change);
        }

        /// <summary>Where simulated: other pushed this car on another machine (RemotePushed). Dropped while they touch here, this machine's contact already pushes them, and while a gap shows between them here (<see cref="ContactGap"/>).</summary>
        public void ApplyRemotePush(CarController other, Vector3 velocityChange, float travel = 0f)
        {
            if (!simulate || rb.isKinematic || !IsInWorld || !other || other == this) return;
            if (lastTouch.TryGetValue(other, out float touched) && Time.time - touched < TouchMemory) return;
            if (!ContactGap.PushCounts(GapAtReport(other, travel)))
            {
                CrashStats.PushAcrossGap++;
                return;
            }
            CrashStats.PushFelt++;
            velocityChange.y = 0f;
            rb.AddForce(velocityChange, ForceMode.VelocityChange);
        }

        /// <summary>Bounce-apart share of closing speed (restitution). Crash tests: ~0.5 at parking speed, ~0.1 by 40 km/h; here livelier, 0.4 up to 5 m/s, 0.34 at 10, 0.22 at 20, floored at MinCrashRestitution: at the real figures two cars stick together</summary>
        public static float CrashRestitution(float closingSpeed) =>
            BouncyCrashes ? BouncyRestitution : Mathf.Clamp(0.5f * Mathf.Exp(-closingSpeed / 25f), MinCrashRestitution, 0.4f) * CrashFeel.Bounce;

        // least bounce of a car-on-car crash; a constant so both cars, on every machine, work it out alike
        // (met at 23 m/s: past 25 the falling curve alone would part the cars slower the harder they hit)
        const float MinCrashRestitution = 0.2f;

        // this car's speed along normal (flat, into it) after a collision of two real masses, from velocities before the physics step: momentum kept, bounce CrashRestitution
        float NormalSpeedAfter(CarController other, Vector3 normal)
        {
            float mine = rb.mass, theirs = Mathf.Max(1f, other.rb.mass);
            float v1 = Vector3.Dot(lastVelocity, normal), v2 = Vector3.Dot(other.lastVelocity, normal);
            float closingSpeed = v2 - v1;
            if (closingSpeed <= 0f) return v1;
            return (mine * v1 + theirs * v2 + theirs * CrashRestitution(closingSpeed) * closingSpeed) / (mine + theirs);
        }

        // replaces what the solver left along the contact (it treated the proxy as immovable); from pre-step velocities, so a second contact can't double it
        void ShareMomentum(CarController other, Vector3 normal)
        {
            float after = NormalSpeedAfter(other, normal);
            if (!float.IsFinite(after)) return;
            NoteCrash(Vector3.Dot(other.lastVelocity - lastVelocity, normal));
            Vector3 velocity = rb.linearVelocity;
            rb.linearVelocity = velocity + normal * (after - Vector3.Dot(velocity, normal));
        }

        bool ApplyShove(CarController other, Shove shove, Vector3 point)
        {
            float now = Time.time;
            // only another machine's car can come twice (directly and as a report)
            if (!other.simulate)
            {
                if (lastShoveFrom.TryGetValue(other, out float last) && now - last < HitEchoWindow)
                {
                    // the same crash again, felt first as a softer meeting with the proxy (shown a moment in the past); a much harder report adds only what this missed:
                    // dropped whole, the hitter's machine showed this car flying off, then pulled it back
                    float felt = lastShoveImpact.GetValueOrDefault(other);
                    if (shove.Impact <= felt * HarderEcho) return false;
                    float missed = 1f - felt / shove.Impact;
                    shove.Push *= missed;
                    shove.Yaw *= missed;
                }
                lastShoveFrom[other] = now;
                lastShoveImpact[other] = shove.Impact;
            }

            NoteCrash(shove.Impact);
            rb.AddForce(shove.Push, ForceMode.VelocityChange);
            rb.AddTorque(Vector3.up * shove.Yaw, ForceMode.VelocityChange);

            LastHitBy = other;
            LastHitTime = now;
            LastHitPoint = point;
            LastHitTheirSpeed = shove.IntoMe;
            LastHitMySpeed = shove.IntoThem;
            Bumped?.Invoke(other, shove.Impact);
            if (Impacted != null) RaiseCarImpact(other, shove, point);
            return true;
        }

        void RaiseCarImpact(CarController other, Shove shove, Vector3 point)
        {
            // into this car: away from the other (the shove's push is only the rub, sideways to the blow), else the way the rub pushes
            Vector3 normal = transform.position - other.transform.position;
            normal.y = 0f;
            if (normal.sqrMagnitude < 1e-6f) normal = shove.Push;
            normal.y = 0f;
            normal = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.zero;
            var visuals = other.GetComponent<CarVisuals>();
            var e = new Impact.ImpactEvent
            {
                point = point,
                normal = normal,
                speed = shove.Impact,
                slide = Impact.ImpactEvent.SlideOf(other.Velocity - Velocity, normal),
                // sized by energy as a world crash is: two equal cars closing at v hit like one into a wall at v/√2; Bumped keeps the closing speed
                equivalent = Impact.ImpactEvent.EquivalentSpeed(shove.Impact, rb.mass, other.rb ? other.rb.mass : rb.mass),
                surface = Impact.ImpactSurface.MetalCar,
                other = Impact.ImpactOther.Car,
                zone = Impact.ImpactEvent.ZoneOf(this, point, normal),
                otherColor = visuals ? visuals.Color : Color.clear,
                otherCar = other,
            };
            Impacted?.Invoke(in e);
        }

        /// <summary>Where simulated: other crashed into this car on another machine (RemoteBumped). Applied like a local crash unless this car already felt it, weaker or not at all when a gap shows between them here (<see cref="ContactGap"/>).</summary>
        /// <param name="travel">Estimated seconds the report took to get here (for <see cref="CrashStats"/>).</param>
        public void ApplyRemoteShove(CarController other, Shove shove, Vector3 point, float travel = 0f)
        {
            if (!simulate || rb.isKinematic || !IsInWorld || !other || other == this) return;
            float now = Time.time;
            // felt here from the cars meeting (not from an earlier report) within the echo window
            bool seenHere = lastShoveFrom.TryGetValue(other, out float metAt) && now - metAt < HitEchoWindow
                            && !(lastRemoteShoveFrom.TryGetValue(other, out float reportAt) && reportAt >= metAt);
            if (!seenHere)
            {
                float share = ContactGap.CrashShare(GapAtReport(other, travel), shove.Impact);
                if (share <= 0f)
                {
                    CrashStats.ReportAcrossGap++;
                    return;
                }
                shove.Push *= share;
                shove.Yaw *= share;
                shove.Impact *= share;
            }
            bool applied = ApplyShove(other, shove, point);
            if (applied) lastRemoteShoveFrom[other] = now;
            if (seenHere) CrashStats.AddBoth(applied, now - metAt);
            else if (applied) CrashStats.AddReportOnly(travel);
        }

        /// <summary>Seconds a crash's lift cap holds while the cars stay in contact.</summary>
        const float CrashLiftHold = 0.5f;
        float crashLiftCap, crashLiftSince = float.NegativeInfinity;

        // a car-on-car crash pushes along the ground, not up: slanted faces (bonnet, bumper) make the solver throw the car up, a hop every hit
        // an upright car keeps at most CrashFeel.MaxLift more upward speed and little new pitch or roll (more of both the harder the crash)
        void LimitCrashHop()
        {
            if (Vector3.Dot(transform.up, Vector3.up) < 0.6f) return;
            // cap set by the crash's first moment, held while in contact (OnCollisionStay): step by step it would let the car climb a little more each time
            if (Time.time - crashLiftSince > CrashLiftHold) crashLiftCap = Mathf.Max(lastVelocity.y, 0f) + CrashFeel.MaxLift(HardnessNow);
            crashLiftSince = Time.time;
            Vector3 velocity = rb.linearVelocity;
            float allowed = crashLiftCap;
            if (velocity.y > allowed)
            {
                velocity.y = allowed;
                rb.linearVelocity = velocity;
            }
            Vector3 local = transform.InverseTransformDirection(rb.angularVelocity);
            Vector3 before = transform.InverseTransformDirection(lastAngularVelocity);
            float tip = CrashFeel.MaxTip(HardnessNow);
            local.x = Mathf.Clamp(local.x, -Mathf.Abs(before.x) - tip, Mathf.Abs(before.x) + tip);
            local.z = Mathf.Clamp(local.z, -Mathf.Abs(before.z) - tip, Mathf.Abs(before.z) + tip);
            rb.angularVelocity = transform.TransformDirection(local);
        }

        // into a wall, barrier, building or loose prop: no shove (physics does it) but a hit for sparks, sound, dent (Bumped without another car); roof counts, wheels down does not
        // (save a landing on the nose, tail or side: LandingDamage)
        // sized by energy: against a loose body of mass m the closing speed is v * sqrt(m / (m + m_car)), a fixed wall in full (docs/IMPACT_TASKS.md CS-02)
        void Crash(Collision collision)
        {
            int count = collision.contactCount;
            if (count == 0) return;
            Vector3 point = Vector3.zero, normal = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                var contact = collision.GetContact(i);
                point += contact.point;
                normal += contact.normal;
            }
            point /= count;
            if (normal.sqrMagnitude < 1e-6f) return;
            normal.Normalize();
            var body = collision.rigidbody;
            bool landed = Vector3.Dot(normal, Vector3.up) > 0.7f && Vector3.Dot(transform.up, Vector3.up) > 0.5f;
            // the ground under a car that drives (a kerb, a ramp's foot, a hump) is no hit: only out of the air, and tipped over
            if (landed && (landing.AirTime < LandingJudge.MinAirTime || body && !body.isKinematic
                           || Vector3.Angle(transform.up, Vector3.up) < LandingDamage.FromTilt)) return;

            // nor is the stunt road under its wheels, whichever way up that is
            if (!landed && StuntSurface.IsUnder(transform, collision.collider, normal)) return;

            float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal));
            if (!float.IsFinite(speed) || speed < MinWorldTouch) return;
            speed = Mathf.Min(speed, MaxBumpImpact);
            // the same hit again, unless what came first was only a touch before it
            if (Time.time - lastCrashTime < 0.3f && speed < lastCrashSpeed * 1.5f) return;
            float impact = Impact.ImpactEvent.EquivalentSpeed(speed, rb.mass, body);
            // the face really hit (a fast hit's contact normal is often the car's own): for direction, slide and side only
            Vector3 face = Impact.ImpactEvent.SurfaceNormal(collision.collider, point, normal);
            var zone = Impact.ImpactZone.Under;
            if (landed)
            {
                var (center, half, rotation) = BodyBox();
                var inverse = Quaternion.Inverse(rotation);
                if (!LandingDamage.Of(inverse * (point - center), half, inverse * face, speed, out impact, out zone)) return;
            }
            else zone = Impact.ImpactEvent.ZoneOf(this, point, face);
            lastCrashTime = Time.time;
            lastCrashSpeed = speed;
            var e = new Impact.ImpactEvent
            {
                point = point,
                normal = face,
                speed = speed,
                slide = Impact.ImpactEvent.SlideOf(collision.relativeVelocity, face),
                equivalent = impact,
                surface = Impact.ImpactSurfaces.Of(collision),
                other = body && !body.isKinematic ? Impact.ImpactOther.Prop : Impact.ImpactOther.World,
                zone = zone,
            };
            if (!body) ReboundOffWall(collision, face, speed);
            // a light prop (a cone hit fast) is only a touch: no Bumped (no crash for the modes), but an impact all the same; nor is a landing one
            if (!landed && impact >= minCrashSpeed)
            {
                LastHitPoint = point;
                Bumped?.Invoke(null, impact);
            }
            Impacted?.Invoke(in e);
        }

        // the solver stops a car dead on a wall: a hard hit comes back off it a little, and spins free for a moment
        void ReboundOffWall(Collision collision, Vector3 face, float speed)
        {
            // a kerb just climbed (StepUpKerb) is no wall, nor is a stunt road's rail or a slope
            if (Time.time - lastStepUp < 0.1f || Mathf.Abs(face.y) > 0.5f) return;
            if (collision.collider && collision.collider.GetComponentInParent<StuntSurface>()) return;
            float rebound = CrashFeel.WallRebound(speed);
            if (rebound <= 0f) return;
            NoteCrash(speed);
            face.y = 0f;
            face.Normalize();
            float missing = rebound - Vector3.Dot(rb.linearVelocity, face);
            if (float.IsFinite(missing) && missing > 0f) rb.linearVelocity += face * missing;
        }

        // where this car and other touch and the flat way that pushes this car (CarContactNormal): every car-on-car answer starts from these
        bool CarContact(Collision collision, CarController other, out Vector3 point, out Vector3 normal)
        {
            Vector3 centres = transform.position - other.transform.position;
            centres.y = 0f;
            if (!ContactOf(collision, centres, out point, out normal)) return false;
            normal = CarContactNormal(other, normal);
            return true;
        }

        // average contact point and flat contact normal into this car; falls back to the line between the centres
        static bool ContactOf(Collision collision, Vector3 centres, out Vector3 point, out Vector3 normal)
        {
            point = Vector3.zero;
            normal = Vector3.zero;
            int count = collision.contactCount;
            for (int i = 0; i < count; i++)
            {
                var contact = collision.GetContact(i);
                point += contact.point;
                normal += contact.normal;
            }
            if (count > 0) point /= count;
            else point = collision.transform.position;
            normal.y = 0f;
            // Unity's normal points toward this body; check against the centres in case a contact says otherwise
            if (normal.sqrMagnitude < 0.01f || Vector3.Dot(normal, centres) < 0f) normal = centres;
            if (normal.sqrMagnitude < 0.0001f) return false;
            normal.Normalize();
            return true;
        }
    }
}
