using CarParty.Audio;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Pieces of the floor that glow, go down into the lava with whoever is on them, and come up again.</summary>
    public sealed class SumoPlates : SumoStage
    {
        public const float WarnTime = 3.2f, Sink = 1.9f, Rise = 2.4f, Down = 7.5f;
        const float Deep = 11f; // m

        [SerializeField] Rigidbody[] plates;
        [SerializeField] Renderer[] looks;      // the tops, in the plates' order
        [SerializeField] Color rest = new(0.7f, 0.1f, 0.008f, 0f), hot = new(5f, 0.72f, 0.03f, 0.6f);

        MaterialPropertyBlock block;
        bool fell;
        static readonly int HeatId = Shader.PropertyToID("_Heat");

        public void Configure(Rigidbody[] plates, Renderer[] looks) => (this.plates, this.looks) = (plates, looks);

        public override ArenaHazard Next(float quick) => new()
        {
            Kind = ArenaHazard.Stage, Warn = WarnTime, Duration = Down, A = transform.position, B = new Vector3(Pick(plates.Length, quick > 1f ? plates.Length / 2 + 1 : plates.Length / 3 + 1), 0f, 0f),
        };

        /// <summary>How far down a plate is <paramref name="t"/> s after it goes, 0..1.</summary>
        public static float Sunk(float t, float duration) =>
            t < 0f ? 0f : t < duration - Rise ? Mathf.Clamp01(t / Sink) * Mathf.Clamp01(t / Sink) : 1f - Smooth((t - duration + Rise) / Rise);

        protected override void Announce()
        {
            fell = false;
            SoundBank.PlayAt(SoundBank.Thunder, transform.position, 0.8f);
            SoundBank.PlayAt(SoundBank.Alarm, transform.position, 0.5f);
        }

        void FixedUpdate()
        {
            bool on = Playing(out float t);
            int mask = on ? (int)Now.B.x : 0;
            float sunk = on ? Sunk(t, Now.Duration) : 0f;
            // it trembles before it goes
            float shake = on && t < 0f ? Mathf.Clamp01(1f + t / Now.Warn) * 0.035f : 0f;
            for (int i = 0; i < plates.Length; i++)
            {
                bool mine = (mask & 1 << i) != 0;
                float y = mine ? -Deep * sunk + shake * Mathf.Sin(t * 47f + i) : 0f;
                plates[i].MovePosition(transform.TransformPoint(new Vector3(0f, y, 0f)));
            }
            if (!on || fell || t < 0f) return;
            fell = true;
            if (t < 1f) SoundBank.PlayAt(SoundBank.Crunch, transform.position, 1f);
        }

        void LateUpdate()
        {
            bool on = Now.Kind == ArenaHazard.Stage && PartyModeNet.Instance;
            float t = on ? (float)(PartyModeNet.Instance.ServerNow - Now.StartsAt) : 1000f;
            float glow = t > Now.Duration + 3f ? 0f : t < 0f ? Smooth(1f + t / WarnTime) * (0.75f + 0.25f * Mathf.Sin(Time.time * 14f)) : 1f - Mathf.Clamp01((t - Now.Duration) / 3f);
            block ??= new MaterialPropertyBlock();
            for (int i = 0; i < looks.Length; i++)
            {
                bool mine = on && ((int)Now.B.x & 1 << i) != 0;
                block.SetColor(HeatId, Color.Lerp(rest, hot, mine ? glow : 0f));
                looks[i].SetPropertyBlock(block);
            }
        }
    }
}
