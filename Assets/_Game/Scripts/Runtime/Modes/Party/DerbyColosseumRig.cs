using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Gladyatör Kolezyumu motion: four ramp lifts driven by the server clock, banners and a crowd wave.</summary>
    public sealed class DerbyColosseumRig : MonoBehaviour
    {
        public const float Cycle = 20f, Warn = 2f, UpFor = 6f, Travel = 0.9f;
        public const float LipHeight = 1.5f, Run = 6f;
        const float FlatLook = 0.02f;   // m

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

        static float Raise(float into)
        {
            float up = Mathf.Clamp01((into - Warn) / Travel);
            float down = Mathf.Clamp01((into - Warn - UpFor) / Travel);
            return Mathf.SmoothStep(0f, 1f, up) * (1f - Mathf.SmoothStep(0f, 1f, down));
        }

        static bool Live(DerbyMode mode, out double now)
        {
            now = 0d;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            if (!net || !gm || !net.IsSpawned || gm.Mode != mode || gm.State != GameState.Playing) return false;
            now = net.ServerNow;
            return true;
        }

        /// <summary>0 a lift is about to rise, 1 up, -1 neither.</summary>
        public static int Notice(DerbyMode mode)
        {
            if (!Live(mode, out double now)) return -1;
            float into = Into(now, out _);
            if (into < Warn) return 0;
            return into < Warn + UpFor ? 1 : -1;
        }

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
                // the limit only eases a jump when the round starts or stops mid-window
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
                // squashed to the collider's slope, read from the body to follow its interpolation
                float degrees = Quaternion.Angle(lift.Flat, lift.Body.transform.rotation);
                float height = Mathf.Tan(degrees * Mathf.Deg2Rad) * Run;
                float tall = Mathf.Max(FlatLook, height);
                float foot = Mathf.Lerp(FlatLook, -0.01f, Mathf.Clamp01(height / 0.2f));
                lift.Look.position = lift.LookAt + Vector3.up * (foot + tall * 0.5f);
                var scale = lift.Look.localScale;
                scale.y = tall;
                lift.Look.localScale = scale;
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
            foreach (var row in crowd)
            {
                float wave = Mathf.Max(0f, Mathf.Sin(t * 1.3f - row.Phase));
                float jitter = CarParty.Fx.IdleMotion.Hops(t, row.Phase * 5f, 2.2f, 0.4f) * 0.08f;
                row.Row.position = row.Rest + Vector3.up * (wave * wave * 0.42f + jitter);
            }
        }
    }
}
