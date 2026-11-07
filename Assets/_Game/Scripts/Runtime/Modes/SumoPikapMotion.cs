using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The sumo arena "Dev Pikap" (a giant turntable in a night club) in motion. Everything runs off the server's clock,
    /// so every machine sees the same thing without syncing it:
    /// <list type="bullet">
    /// <item>The record and its platter turn slowly (clockwise from above). Their collider stays still (the floor is
    /// round), and every car standing on the record is carried round with it - moved and turned by the same angle each
    /// physics step - so cars drift sideways unless they drive against it. Only bodies simulated here (not kinematic)
    /// are carried: each machine carries its own car.</item>
    /// <item>The tonearm, a kinematic body with two box colliders, swings in from its rest to the label every
    /// <see cref="armCycle"/> seconds and back: the sweeper.</item>
    /// <item>On the beat: the speaker towers pump, the DJ bobs, the equalizer on the wall jumps; the laser fans sweep
    /// and the beams from the club floor sway.</item>
    /// </list>
    /// Set up by the editor (PrototypeBuilder.DressSumoPikap) from the arena's model (ArtSource/Maps/_build/SumoPikap.py).
    /// </summary>
    public class SumoPikapMotion : MonoBehaviour
    {
        [Header("Record")]
        [SerializeField] Transform center;
        [SerializeField] Transform[] spinning = System.Array.Empty<Transform>();
        [Tooltip("Degrees a second; positive turns clockwise seen from above.")]
        [SerializeField] float recordDegreesPerSecond = 6f;
        [Tooltip("Cars within this radius of the centre, standing on the record, are carried round.")]
        [SerializeField] float recordRadius = 21.1f;

        [Header("Tonearm")]
        [SerializeField] Rigidbody tonearm;
        [Tooltip("Signed: the swing from rest that brings the stylus in to the label.")]
        [SerializeField] float armSweepDegrees = 61f;
        [SerializeField] float armCycle = 25f;
        [SerializeField] float armRestFor = 14f;
        [SerializeField] float armInFor = 6f;
        [SerializeField] float armHoldFor = 1.5f;

        [Header("On the beat")]
        [SerializeField] float bpm = 124f;
        [SerializeField] Transform[] speakers = System.Array.Empty<Transform>();
        [SerializeField] float speakerPump = 0.035f;
        [SerializeField] Transform dj;
        [SerializeField] Transform[] equalizer = System.Array.Empty<Transform>();
        [SerializeField] Transform[] lasers = System.Array.Empty<Transform>();
        [SerializeField] Transform[] beams = System.Array.Empty<Transform>();

        readonly List<Quaternion> spinRest = new();
        readonly List<Vector3> speakerRest = new();
        readonly List<(Vector3 scale, int axis)> eqRest = new();
        readonly List<(Quaternion rotation, Vector3 tiltAxis)> laserRest = new();
        readonly List<(Quaternion rotation, Vector3 swayAxis)> beamRest = new();
        Quaternion armRest, djRotation;
        Vector3 djPosition;
        readonly Collider[] hits = new Collider[64];
        readonly HashSet<Rigidbody> carried = new();

        public void Configure(Transform center, Transform[] spinning, Rigidbody tonearm, float armSweepDegrees, Transform[] speakers,
            Transform dj, Transform[] equalizer, Transform[] lasers, Transform[] beams)
        {
            this.center = center;
            this.spinning = spinning;
            this.tonearm = tonearm;
            this.armSweepDegrees = armSweepDegrees;
            this.speakers = speakers;
            this.dj = dj;
            this.equalizer = equalizer;
            this.lasers = lasers;
            this.beams = beams;
        }

        Vector3 Middle => center ? center.position : transform.position;

        static double ServerTime(bool fixedStep)
        {
            var network = NetworkManager.Singleton;
            if (network && network.IsListening) return fixedStep ? network.ServerTime.FixedTime : network.ServerTime.Time;
            return fixedStep ? Time.fixedTimeAsDouble : Time.timeAsDouble;
        }

        void Awake()
        {
            foreach (var t in spinning)
            {
                spinRest.Add(t ? t.rotation : Quaternion.identity);
                if (t) Fx.SurfaceLibrary.AttachToObject(t.gameObject);
            }
            if (tonearm)
            {
                tonearm.isKinematic = true;
                tonearm.interpolation = RigidbodyInterpolation.Interpolate;
                armRest = tonearm.rotation;
                Fx.SurfaceLibrary.AttachToObject(tonearm.gameObject);
            }
            foreach (var s in speakers) speakerRest.Add(s ? s.localScale : Vector3.one);
            foreach (var bar in equalizer)
            {
                if (!bar)
                {
                    eqRest.Add((Vector3.one, 1));
                    continue;
                }
                // The bar grows along whichever of its own axes points up (the model's import may have turned it).
                Vector3 up = bar.InverseTransformDirection(Vector3.up);
                int axis = Mathf.Abs(up.x) > Mathf.Abs(up.y) ? (Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : 2) : (Mathf.Abs(up.y) > Mathf.Abs(up.z) ? 1 : 2);
                eqRest.Add((bar.localScale, axis));
            }
            foreach (var l in lasers)
            {
                Vector3 toMiddle = l ? Vector3.ProjectOnPlane(Middle - l.position, Vector3.up) : Vector3.forward;
                Vector3 tilt = Vector3.Cross(Vector3.up, toMiddle.sqrMagnitude > 0.01f ? toMiddle.normalized : Vector3.forward);
                laserRest.Add((l ? l.rotation : Quaternion.identity, tilt));
            }
            foreach (var b in beams)
            {
                Vector3 outward = b ? Vector3.ProjectOnPlane(b.position - Middle, Vector3.up) : Vector3.right;
                beamRest.Add((b ? b.rotation : Quaternion.identity, outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.right));
            }
            if (dj)
            {
                djPosition = dj.localPosition;
                djRotation = dj.localRotation;
            }
        }

        // The tonearm's swing (0 at rest, 1 at the label) this far into its cycle: eased in, held, eased back.
        float ArmIn(double time)
        {
            float t = (float)(time % armCycle);
            if (t < armRestFor) return 0f;
            t -= armRestFor;
            if (t < armInFor) return Mathf.SmoothStep(0f, 1f, t / armInFor);
            t -= armInFor;
            if (t < armHoldFor) return 1f;
            t -= armHoldFor;
            float back = Mathf.Max(0.1f, armCycle - armRestFor - armInFor - armHoldFor);
            return Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(t / back));
        }

        void FixedUpdate()
        {
            double time = ServerTime(true);
            if (tonearm) tonearm.MoveRotation(Quaternion.AngleAxis(armSweepDegrees * ArmIn(time), Vector3.up) * armRest);
            CarryCars();
        }

        // Everything simulated here that stands on the record goes round with it by this step's angle.
        void CarryCars()
        {
            if (Mathf.Approximately(recordDegreesPerSecond, 0f)) return;
            Vector3 middle = Middle;
            var turn = Quaternion.AngleAxis(recordDegreesPerSecond * Time.fixedDeltaTime, Vector3.up);
            int count = Physics.OverlapSphereNonAlloc(middle + Vector3.up * 1.2f, recordRadius + 1f, hits, ~0, QueryTriggerInteraction.Ignore);
            carried.Clear();
            for (int i = 0; i < count; i++)
            {
                var body = hits[i].attachedRigidbody;
                if (!body || body.isKinematic || body == tonearm || !carried.Add(body)) continue;
                Vector3 offset = body.position - middle;
                if (offset.y < -0.8f || offset.y > 2.6f) continue; // fallen off, or flying
                if (offset.x * offset.x + offset.z * offset.z > recordRadius * recordRadius) continue;
                body.position = middle + turn * offset;
                body.rotation = turn * body.rotation;
            }
        }

        void Update()
        {
            double time = ServerTime(false);
            var spin = Quaternion.AngleAxis((float)(time * recordDegreesPerSecond % 360.0), Vector3.up);
            // The spinning parts' origin is the record's centre (as modelled): they turn in place.
            for (int i = 0; i < spinning.Length; i++)
                if (spinning[i]) spinning[i].rotation = spin * spinRest[i];

            double beats = time * bpm / 60.0;
            float phase = (float)(beats - System.Math.Floor(beats));
            float kick = Mathf.Exp(-phase * 7f);

            for (int i = 0; i < speakers.Length; i++)
                if (speakers[i]) speakers[i].localScale = speakerRest[i] * (1f + speakerPump * kick * (i % 2 == 0 ? 1f : 0.8f));

            if (dj)
            {
                dj.localPosition = djPosition + Vector3.up * (0.14f * kick);
                dj.localRotation = djRotation * Quaternion.AngleAxis(Mathf.Sin((float)(beats * Mathf.PI * 0.5)) * 6f, Vector3.up);
            }

            for (int i = 0; i < equalizer.Length; i++)
            {
                if (!equalizer[i]) continue;
                float wave = 0.5f + 0.5f * Mathf.Sin((float)(time * (1.7 + 0.37 * (i % 5))) + i * 1.3f);
                float bass = i < equalizer.Length / 3 ? kick : kick * 0.5f;
                float level = Mathf.Clamp01(0.12f + 0.45f * wave + 0.45f * bass);
                var (scale, axis) = eqRest[i];
                scale[axis] *= level;
                equalizer[i].localScale = scale;
            }

            for (int i = 0; i < lasers.Length; i++)
            {
                if (!lasers[i]) continue;
                float yaw = Mathf.Sin((float)(time * 0.45 + i * 1.7)) * 22f;
                float tilt = Mathf.Sin((float)(time * 0.31 + i * 0.9)) * 9f;
                var (rotation, tiltAxis) = laserRest[i];
                lasers[i].rotation = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(tilt, tiltAxis) * rotation;
            }

            for (int i = 0; i < beams.Length; i++)
            {
                if (!beams[i]) continue;
                float sway = Mathf.Sin((float)(time * 0.38 + i * 0.8)) * 15f;
                var (rotation, swayAxis) = beamRest[i];
                beams[i].rotation = Quaternion.AngleAxis(sway, swayAxis) * rotation;
            }
        }
    }
}
