using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves in the derby's <b>Gladyatör Kolezyumu</b>: the four hypogeum lifts, the banners and the crowd's wave.
    /// <para>
    /// The lifts run off the server clock (<see cref="PartyModeNet.ServerNow"/>), the same on every machine with nothing
    /// sent: time falls into <see cref="Cycle"/> second windows, each window's number picks two of the four
    /// (<see cref="Picked"/>), which warn for <see cref="Warn"/> s and then stand up as ramps for <see cref="UpFor"/> s.
    /// A lift never opens: it is a solid wedge that hinges up from the sand and lies flat again.
    /// </para>
    /// </summary>
    public sealed class DerbyColosseumRig : MonoBehaviour
    {
        public const float Cycle = 20f, Warn = 2f, UpFor = 6f, Travel = 0.9f;
        /// <summary>The height of a lift's lip when it is up, and the run from hinge to lip.</summary>
        public const float LipHeight = 1.5f, Run = 6f;
        const float FlatLook = 0.02f;   // m: the flat wedge's look, lying a little above the sand

        sealed class Lift
        {
            public Rigidbody Body;
            public Quaternion Flat;
            public Transform Look;
            public Vector3 LookAt;
            public Renderer[] Lamps;
            public float Height;
            public int Number;
        }

        struct Sway
        {
            public Transform Pivot;
            public Vector3 Across, Along;
            public float Phase;
        }

        struct Bob
        {
            public Transform Row;
            public Vector3 Rest;
            public float Phase;
        }

        readonly List<Lift> lifts = new();
        readonly List<Sway> banners = new();
        readonly List<Bob> crowd = new();
        Material lampGlow;
        DerbyMode mode;

        /// <summary>The rim lamps' glow (one for all; destroyed with the rig).</summary>
        public Material LampMaterial => lampGlow;

        public void Begin(DerbyMode owner, Material lamps)
        {
            mode = owner;
            lampGlow = lamps;
        }

        void OnDestroy()
        {
            if (lampGlow) Destroy(lampGlow);
        }

        public void AddLift(int number, Rigidbody body, Quaternion flat, Transform look, Vector3 lookAt, Renderer[] lamps)
        {
            lifts.Add(new Lift { Number = number, Body = body, Flat = flat, Look = look, LookAt = lookAt, Lamps = lamps });
            foreach (var lamp in lamps) lamp.enabled = false;
        }

        public void AddBanner(Transform pivot, Vector3 facing, float phase) =>
            banners.Add(new Sway { Pivot = pivot, Across = Vector3.Cross(Vector3.up, facing).normalized, Along = facing.normalized, Phase = phase });

        public void AddCrowd(Transform row, float phase) =>
            crowd.Add(new Bob { Row = row, Rest = row.position, Phase = phase });

        // ================= The schedule (a pure function of the clock) =================

        /// <summary>The two lifts of a window, out of four: the same on every machine.</summary>
        public static void Picked(long window, out int first, out int second)
        {
            unchecked
            {
                uint h = (uint)window * 2654435761u;
                h ^= h >> 13;
                h *= 1274126177u;
                h ^= h >> 16;
                first = (int)(h % 4u);
                second = (first + 1 + (int)((h >> 8) % 3u)) % 4;
            }
        }

        static float Into(double now, out long window)
        {
            window = (long)System.Math.Floor(now / Cycle);
            return (float)(now - window * (double)Cycle);
        }

        /// <summary>0 flat .. 1 up, for how far into its window a picked lift is.</summary>
        static float Raise(float into)
        {
            float up = Mathf.Clamp01((into - Warn) / Travel);
            float down = Mathf.Clamp01((into - Warn - UpFor) / Travel);
            return Mathf.SmoothStep(0f, 1f, up) * (1f - Mathf.SmoothStep(0f, 1f, down));
        }

        /// <summary>Is the round on, and the clock there to read? Every machine: the lifts rest otherwise.</summary>
        static bool Live(DerbyMode mode, out double now)
        {
            now = 0d;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            if (!net || !gm || !net.IsSpawned || gm.Mode != mode || gm.State != GameState.Playing) return false;
            now = net.ServerNow;
            return true;
        }

        /// <summary>Is a lift about to rise (0) or up (1)? -1: neither. For the screen text.</summary>
        public static int Notice(DerbyMode mode)
        {
            if (!Live(mode, out double now)) return -1;
            float into = Into(now, out _);
            if (into < Warn) return 0;
            return into < Warn + UpFor ? 1 : -1;
        }

        // ================= Moving =================

        void FixedUpdate()
        {
            bool live = Live(mode, out double now);
            float into = 0f;
            int first = -1, second = -1;
            if (live)
            {
                into = Into(now, out long window);
                Picked(window, out first, out second);
            }
            float step = LipHeight / Travel * 2.5f * Time.fixedDeltaTime;
            foreach (var lift in lifts)
            {
                float want = live && (lift.Number == first || lift.Number == second) ? Raise(into) * LipHeight : 0f;
                // The clock draws the movement; the limit only eases a jump (the round starting or stopping halfway).
                lift.Height = Mathf.MoveTowards(lift.Height, want, step);
                float degrees = Mathf.Atan2(lift.Height, Run) * Mathf.Rad2Deg;
                lift.Body.MoveRotation(lift.Flat * Quaternion.Euler(-degrees, 0f, 0f));
            }
        }

        void LateUpdate()
        {
            bool live = Live(mode, out double now);
            float into = 0f;
            int first = -1, second = -1;
            if (live)
            {
                into = Into(now, out long window);
                Picked(window, out first, out second);
            }
            foreach (var lift in lifts)
            {
                // The look is squashed to the collider's slope, read from the body so it moves with its interpolation.
                float degrees = Quaternion.Angle(lift.Flat, lift.Body.transform.rotation);
                float height = Mathf.Tan(degrees * Mathf.Deg2Rad) * Run;
                float tall = Mathf.Max(FlatLook, height);
                float foot = Mathf.Lerp(FlatLook, -0.01f, Mathf.Clamp01(height / 0.2f));
                lift.Look.position = lift.LookAt + Vector3.up * (foot + tall * 0.5f);
                var scale = lift.Look.localScale;
                scale.y = tall;
                lift.Look.localScale = scale;
                // The rim's lamps: blinking in the warning, steady while it is up.
                bool mine = lift.Number == first || lift.Number == second;
                bool lit = live && mine && (into < Warn ? Mathf.Repeat(into * 4f, 1f) < 0.55f : into < Warn + UpFor);
                foreach (var lamp in lift.Lamps)
                    if (lamp.enabled != lit) lamp.enabled = lit;
            }

            float t = Time.time;
            foreach (var banner in banners)
            {
                float across = Mathf.Sin(t * 1.1f + banner.Phase) * 3.5f;
                float along = Mathf.Sin(t * 0.7f + banner.Phase * 1.7f) * 2f;
                banner.Pivot.rotation = Quaternion.AngleAxis(across, banner.Along) * Quaternion.AngleAxis(along, banner.Across);
            }
            // The wave goes round the bowl: a slow swell through the rows, the odd one jumping a little on its own.
            foreach (var row in crowd)
            {
                float wave = Mathf.Max(0f, Mathf.Sin(t * 1.3f - row.Phase));
                float jitter = CarParty.Fx.IdleMotion.Hops(t, row.Phase * 5f, 2.2f, 0.4f) * 0.08f;
                row.Row.position = row.Rest + Vector3.up * (wave * wave * 0.42f + jitter);
            }
        }
    }
}
