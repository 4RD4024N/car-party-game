using CarParty.Modes;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>The night hunt's creature alive: it breathes, its jaw hangs and gapes with speed and as its prey comes near, and it lunges
    /// and chews when it catches one. Looks only, worked out on each machine; the hull and the driving never change.</summary>
    [DisallowMultipleComponent]
    public sealed class CreatureMotion : MonoBehaviour
    {
        const string ModelName = "creature", JawName = "body_jaw", StringsName = "body_strings";
        // the model's own numbers (ArtSource/RealCars/gen_creature.py: JAW_HINGE, STRINGS_TOP), in the body's space
        static readonly Vector3 Hinge = new(0f, 0.600f, -1.950f);
        const float StringsTop = 0.838f, StringsLength = 0.29f, StringsAhead = 0.45f, Widest = 17f;
        const float SmellsPreyFrom = 15f, GapesFullAt = 4f;
        const float BiteSeconds = 1.1f, SnapAt = 0.17f;

        Transform body, jaw, strings;
        Matrix4x4 jawRest;
        Vector3 stringsPosition, stringsScale, bodyScale;
        int stringsAxis;
        CarController car;
        NetworkPlayer player;
        float gape, gapeSpeed, breath, seed, bitAt = -10f, prey, nextLook;

        /// <summary>How far the jaw is open now, degrees.</summary>
        public float Gape => gape;

        /// <summary>For a body just built: starts the creature's, and ends it on a car that is one no more.</summary>
        public static void Bind(GameObject on, CarModelLibrary.Entry entry, Transform body)
        {
            bool creature = entry.model && entry.model.name == ModelName;
            bool has = on.TryGetComponent(out CreatureMotion motion);
            if (!creature)
            {
                if (!has) return;
                motion.LetGo();
                Destroy(motion);
                return;
            }
            if (!has) motion = on.AddComponent<CreatureMotion>();
            motion.Take(body);
        }

        /// <summary>The creature nearest to a catch lunges and chews.</summary>
        public static void BiteNear(Vector3 at)
        {
            CreatureMotion best = null;
            float near = 9f * 9f;
            foreach (var car in CarController.All)
            {
                if (!car || !car.IsInWorld || !car.TryGetComponent(out CreatureMotion motion)) continue;
                float d = (car.transform.position - at).sqrMagnitude;
                if (d >= near) continue;
                near = d;
                best = motion;
            }
            if (best) best.bitAt = Time.time;
        }

        void Take(Transform newBody)
        {
            car = GetComponent<CarController>();
            TryGetComponent(out player);
            body = newBody;
            bodyScale = body.localScale;
            seed = Mathf.Abs(GetHashCode() % 97);
            jaw = Deep(body, JawName);
            strings = Deep(body, StringsName);
            if (jaw) jawRest = body.worldToLocalMatrix * jaw.localToWorldMatrix;
            if (!strings) return;
            stringsPosition = body.InverseTransformPoint(strings.position);
            stringsScale = strings.localScale;
            var up = strings.InverseTransformDirection(body.up);
            stringsAxis = Mathf.Abs(up.x) > 0.7f ? 0 : Mathf.Abs(up.y) > 0.7f ? 1 : 2;
        }

        static Transform Deep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        void LetGo()
        {
            if (body) body.localScale = bodyScale;
            if (!car) return;
            car.ShowOffset = Vector3.zero;
            car.ShowTilt = Vector2.zero;
        }

        void OnDisable() => LetGo();

        // before the cameras: the bonnet one sits on the body
        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || !body || !car.IsInWorld) return;
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 0.1f;
                prey = PreyNear();
            }
            float speed = car.Velocity.magnitude, effort = Mathf.InverseLerp(3f, 22f, speed), bite = Time.time - bitAt;

            breath = Mathf.Repeat(breath + dt * Mathf.Lerp(0.36f, 0.95f, Mathf.Max(effort, prey)), 1f);
            // in quickly, out slowly
            float lungs = breath < 0.4f ? Mathf.SmoothStep(0f, 1f, breath / 0.4f) : Mathf.SmoothStep(1f, 0f, (breath - 0.4f) / 0.6f);

            float want = 1.5f + 2f * lungs + 5f * effort + 9.5f * prey
                         + 1.6f * RideFeel.Gust(Time.time, 1.3f + 2f * effort, seed) * (0.4f + effort);
            var offset = new Vector3(0f, 0.012f * lungs, 0f);
            var tilt = new Vector2(-1.2f * prey - 0.35f * lungs, 0f);
            bool biting = bite < BiteSeconds;
            if (biting) want = Bite(bite, ref offset, ref tilt);

            // a jaw with weight: it swings on and settles; shut by muscle, much faster, in a bite
            float omega = biting ? 55f : 16f, damping = biting ? 0.9f : 0.5f;
            for (float left = Mathf.Min(dt, 0.05f); left > 0f; left -= 0.005f)
            {
                float h = Mathf.Min(left, 0.005f);
                gapeSpeed += ((want - gape) * omega * omega - gapeSpeed * 2f * damping * omega) * h;
                gape += gapeSpeed * h;
            }
            if (gape < 0f || gape > Widest)
            {
                gape = Mathf.Clamp(gape, 0f, Widest);
                gapeSpeed = 0f;
            }

            car.ShowOffset = offset;
            car.ShowTilt = tilt;
            body.localScale = bodyScale * (1f + 0.011f * lungs);
            PoseJaw();
        }

        // wide and forward, shut with a jerk of the head, then two bites more, each smaller
        static float Bite(float t, ref Vector3 offset, ref Vector2 tilt)
        {
            float reach = t < SnapAt ? Mathf.SmoothStep(0f, 1f, t / SnapAt) : Mathf.SmoothStep(1f, 0f, (t - SnapAt) / 0.5f);
            offset.z += 0.38f * reach;
            if (t < SnapAt)
            {
                tilt.x = -5f * reach;
                return Widest;
            }
            float after = (t - SnapAt) / (BiteSeconds - SnapAt), dying = 1f - after;
            tilt = new Vector2(3.5f * dying * Mathf.Cos(after * 14f), 5f * dying * Mathf.Sin(after * 19f));
            return 10f * dying * Mathf.Max(0f, Mathf.Sin(after * 13f - 1.2f));
        }

        void PoseJaw()
        {
            if (jaw)
            {
                // the front lies toward -z in the body's space
                var turn = Quaternion.AngleAxis(-gape, Vector3.right);
                var open = Matrix4x4.TRS(Hinge - turn * Hinge, turn, Vector3.one) * jawRest;
                jaw.SetPositionAndRotation(body.TransformPoint(open.GetColumn(3)), body.rotation * open.rotation);
            }
            if (!strings) return;
            float stretch = 1f + StringsAhead * Mathf.Sin(gape * Mathf.Deg2Rad) / StringsLength;
            var scale = stringsScale;
            scale[stringsAxis] *= stretch;
            strings.localScale = scale;
            // held at their upper ends
            var at = stringsPosition;
            at.y = StringsTop + (at.y - StringsTop) * stretch;
            strings.position = body.TransformPoint(at);
        }

        // 0 none .. 1 in its teeth. Not where a hunter plays: the jaw must not tell them who hides close by
        float PreyNear()
        {
            if (!player || NightHuntMode.IsHunter(NetworkPlayer.Local) || !NightHuntMode.IsHunter(player)) return 0f;
            float best = 0f;
            foreach (var other in NetworkPlayer.All)
            {
                if (!NightHuntMode.IsHider(other)) continue;
                Vector3 to = other.transform.position - transform.position;
                float d = to.magnitude;
                if (d > SmellsPreyFrom || Vector3.Dot(to, transform.forward) < 0.35f * d) continue;
                best = Mathf.Max(best, Mathf.InverseLerp(SmellsPreyFrom, GapesFullAt, d));
            }
            return best;
        }
    }
}
