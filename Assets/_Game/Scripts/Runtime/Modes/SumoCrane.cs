using CarParty.Audio;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The tower crane over the skyscraper site: <see cref="SumoMode"/> starts a pass (<see cref="ArenaHazard.Stage"/>), and every machine
    /// lowers the load, swings it round the core and hoists it again from that alone.</summary>
    public sealed class SumoCrane : SumoStage
    {
        public const float Warn = 3.5f;          // s from the alarm to the swing: the load comes down
        public const float DegreesPerSecond = 32f;
        const float Hoist = 3f;                  // s back up
        const float Ease = 0.8f;                 // s to get going, and to stop
        const float High = 13f, Low = 0.3f;      // m, the load's underside over the floor
        const float RopeFoot = 5f;               // m over the load's underside
        const float SlewIdle = 45f;              // degrees/s to where the next pass begins

        [SerializeField] Transform jib, load, rope;
        [SerializeField] Renderer beacon;
        [SerializeField] float reach = 15f, ropeTop = 31.5f;

        /// <summary>Where the jib points, degrees from the map's north.</summary>
        public float Heading { get; private set; }

        Rigidbody body;
        bool down;
        GameObject mark;
        Material markMaterial;

        public void Configure(Transform jib, Transform load, Transform rope, Renderer beacon, float reach, float ropeTop)
        {
            (this.jib, this.load, this.rope, this.beacon) = (jib, load, rope, beacon);
            (this.reach, this.ropeTop) = (reach, ropeTop);
            Heading = 40f;
            Pose(Heading, High);
        }

        /// <summary>Most of the way round, either way, from where the jib stands.</summary>
        public override ArenaHazard Next(float speed) => Pass(Random.Range(230f, 330f) * (Random.value < 0.5f ? -1f : 1f), speed);

        ArenaHazard Pass(float turn, float speed) => new()
        {
            Kind = ArenaHazard.Stage, Warn = Warn, Duration = Mathf.Abs(turn) / (DegreesPerSecond * speed) + Ease,
            A = transform.position, B = new Vector3(turn, 0f, 0f), Size = reach, Yaw = Heading,
        };

        void Awake()
        {
            body = load.GetComponent<Rigidbody>();
            Heading = jib.localEulerAngles.y;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (mark) Destroy(mark);
            if (markMaterial) Destroy(markMaterial);
        }

        /// <summary>Share of the turn done <paramref name="t"/> s into a pass: up to speed, steady, and to a stop.</summary>
        public static float Turned(float t, float duration)
        {
            if (t <= 0f) return 0f;
            if (t >= duration) return 1f;
            float steady = duration - Ease;
            if (t < Ease) return t * t / (2f * Ease) / steady;
            float left = duration - t;
            return left < Ease ? 1f - left * left / (2f * Ease) / steady : (t - Ease * 0.5f) / steady;
        }

        /// <summary>The load's underside over the floor <paramref name="t"/> s into a pass, m.</summary>
        public static float Lift(float t, float duration) => t < 0f
            ? Mathf.Lerp(High, Low, Mathf.SmoothStep(0f, 1f, (t + Warn) / (Warn - 0.4f)))
            : Mathf.Lerp(Low, High, Mathf.SmoothStep(0f, 1f, (t - duration) / Hoist));

        void FixedUpdate()
        {
            float height = High;
            if (Playing(out float t))
            {
                height = Lift(t, Now.Duration);
                Heading = t < 0f ? Mathf.MoveTowardsAngle(Heading, Now.Yaw, SlewIdle * Time.fixedDeltaTime) : Now.Yaw + Now.B.x * Turned(t, Now.Duration);
                Tell(t);
            }
            else if (mark) Destroy(mark);
            var (at, turn) = LoadPose(Heading, height);
            body.MovePosition(transform.TransformPoint(at));
            body.MoveRotation(transform.rotation * turn);
        }

        (Vector3, Quaternion) LoadPose(float heading, float height)
        {
            // it hangs still while it is dangerous, and sways a little out of reach
            float loose = Mathf.Clamp01((height - 2f) / 6f), t = Fx.PortClock.Now;
            var turn = Quaternion.Euler(0f, heading + Mathf.Sin(t * 0.55f) * 5f * loose, 0f);
            var at = Quaternion.Euler(0f, heading, 0f) * new Vector3(Mathf.Sin(t * 0.8f) * 0.3f * loose, 0f, reach + Mathf.Sin(t * 0.63f) * 0.25f * loose);
            at.y = height;
            return (at, turn);
        }

        void Pose(float heading, float height)
        {
            var (at, turn) = LoadPose(heading, height);
            load.SetLocalPositionAndRotation(at, turn);
            jib.localRotation = Quaternion.Euler(0f, heading, 0f);
            Hang();
        }

        void LateUpdate()
        {
            jib.localRotation = Quaternion.RotateTowards(jib.localRotation, Quaternion.Euler(0f, Heading, 0f), 120f * Time.deltaTime);
            Hang();
            bool busy = Now.Kind == ArenaHazard.Stage && load.localPosition.y < High - 0.5f;
            if (beacon) beacon.enabled = busy && Mathf.Repeat(Time.time * 3f, 1f) < 0.6f;
        }

        void Hang()
        {
            Vector3 at = load.localPosition;
            rope.localPosition = new Vector3(at.x, at.y + RopeFoot, at.z);
            rope.localScale = new Vector3(1f, Mathf.Max(0.1f, ropeTop - at.y - RopeFoot), 1f);
        }

        protected override void Announce()
        {
            base.Announce();
            down = false;
            Mark();
        }

        // the mark where it comes down, then the clank of it getting there
        void Tell(float t)
        {
            if (mark)
            {
                float due = Mathf.Clamp01(1f + t / Warn);
                ArenaKit.SetColor(markMaterial, new Color(1f, 0.15f, 0.08f, 0.3f + 0.3f * Mathf.PingPong(Time.time * Mathf.Lerp(2f, 6f, due), 1f)));
                if (markMaterial.HasProperty("_Fill")) markMaterial.SetFloat("_Fill", due * due);
            }
            if (down || t < 0f) return;
            down = true;
            if (mark) Destroy(mark);
            if (t > 1f) return;
            SoundBank.PlayAt(SoundBank.Clank, load.position, 0.8f);
            SoundBank.PlayAt(SoundBank.Gust, load.position, 0.6f);
        }

        void Mark()
        {
            if (mark) Destroy(mark);
            if (!markMaterial)
            {
                var drawn = Shader.Find("CarParty/Fx Marker");
                markMaterial = drawn && drawn.isSupported ? new Material(drawn) : new Material(ArenaKit.Fade(Color.red));
                markMaterial.name = "CraneMark";
                if (markMaterial.HasProperty("_Dashes")) markMaterial.SetFloat("_Dashes", 20f);
            }
            Vector3 at = transform.TransformPoint(Quaternion.Euler(0f, Now.Yaw, 0f) * Vector3.forward * reach + Vector3.up * 0.09f);
            mark = ArenaKit.Cylinder(null, "CraneMark", at, 9f, 0.02f, Color.red);
            mark.GetComponent<Renderer>().sharedMaterial = markMaterial;
            if (mark.TryGetComponent(out Collider solid)) Destroy(solid);
        }
    }
}
