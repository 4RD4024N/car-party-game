using CarParty.Audio;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Something heavy that goes straight across the map: a goods train at one speed, or a jet off the catapult. Its hub's origin is its nose.</summary>
    public sealed class SumoRunner : SumoStage
    {
        const float Hold = 3.5f;        // s a catapulted one stands under power before it goes
        const float TaxiSpeed = 6f, TaxiAfter = 9f;

        [SerializeField] Rigidbody body;
        [SerializeField] Renderer[] plumes, lamps;
        [SerializeField] Vector3 from;          // where the nose is when it strikes, in the map's own metres
        [SerializeField] Quaternion heading = Quaternion.identity;
        [SerializeField] float speed;           // m/s; 0: catapulted
        [SerializeField] float push;            // m/s² off the catapult
        [SerializeField] float lead, lane, length, width;  // m it comes from before the strike, floor it crosses, own length, the lane's width

        GameObject mark;
        Material look;
        MaterialPropertyBlock block;
        static readonly int StrengthId = Shader.PropertyToID("_Strength");
        bool gone;

        bool Catapult => speed <= 0f;

        public void Configure(Rigidbody body, Renderer[] plumes, Renderer[] lamps, Vector3 from, Quaternion heading, float speed, float push, float lead, float lane, float length, float width)
        {
            (this.body, this.plumes, this.lamps, this.from, this.heading) = (body, plumes, lamps, from, heading);
            (this.speed, this.push, this.lead, this.lane, this.length, this.width) = (speed, push, lead, lane, length, width);
            body.transform.SetLocalPositionAndRotation(Catapult ? from : from + heading * Vector3.back * lead, heading);
        }

        public override ArenaHazard Next(float quick) => new()
        {
            Kind = ArenaHazard.Stage, Warn = Catapult ? Hold : lead / speed,
            Duration = Catapult ? Mathf.Sqrt(2f * (lane + length) / push) : (lane + length) / speed, A = transform.TransformPoint(from), Size = lane,
        };

        /// <summary>Metres the nose has gone past where it strikes, and how high it is over the floor, <paramref name="t"/> s after the strike.</summary>
        public static (float along, float up) Way(float t, float speed, float push, float lead, float lane, float length)
        {
            if (speed > 0f) return (Mathf.Clamp(speed * t, -lead, lane + length + lead), 0f);
            if (t <= 0f) return (0f, 0f);
            // the next one rolls up from behind
            float back = lane * 0.9f - (t - TaxiAfter) * TaxiSpeed;
            if (t > TaxiAfter) return (-Mathf.Max(0f, back), 0f);
            float s = 0.5f * push * t * t, over = Mathf.Max(0f, s - lane);
            return (s, over * over * 0.0032f);
        }

        protected override void Announce()
        {
            gone = false;
            Vector3 at = transform.TransformPoint(from);
            SoundBank.PlayAt(Catapult ? SoundBank.Alarm : SoundBank.Horn, at, 1f);
            if (mark) Destroy(mark);
            var turn = transform.rotation * heading;
            mark = Lane(at + turn * Vector3.forward * (lane * 0.5f), turn, new Vector2(width, lane), out look);
        }

        void FixedUpdate()
        {
            bool on = Playing(out float t);
            if (!on) t = Catapult ? 1000f : -1000f;
            var (along, up) = Way(t, speed, push, lead, lane, length);
            float tilt = up > 0f ? -Mathf.Min(24f, up * 1.1f) : 0f;
            body.MovePosition(transform.TransformPoint(from + heading * new Vector3(0f, 0f, along) + Vector3.up * up));
            body.MoveRotation(transform.rotation * heading * Quaternion.Euler(tilt, 0f, 0f));
            if (on && t >= 0f && !gone)
            {
                gone = true;
                if (t < 1f) SoundBank.PlayAt(Catapult ? SoundBank.Launch : SoundBank.Gust, body.position, 1f);
                if (t < 1f && Catapult) SoundBank.PlayAt(SoundBank.Explosion, body.position, 0.35f);
            }
            if (mark && t > Now.Duration * 0.8f) Destroy(mark);
        }

        void LateUpdate()
        {
            bool on = Now.Kind == ArenaHazard.Stage && PartyModeNet.Instance;
            float t = on ? (float)(PartyModeNet.Instance.ServerNow - Now.StartsAt) : 1000f;
            if (mark) Pulse(look, Mathf.Clamp01(1f + t / Mathf.Max(0.1f, Now.Warn)));
            bool lit = on && t < Now.Duration && Mathf.Repeat(Time.time * 2.4f, 1f) < 0.55f;
            foreach (var lamp in lamps)
                if (lamp) lamp.enabled = lit;
            if (plumes.Length == 0) return;
            float burn = !on || t > 8f ? 0f : Mathf.Clamp01((t + Hold) / 2f);
            block ??= new MaterialPropertyBlock();
            block.SetFloat(StrengthId, burn);
            foreach (var plume in plumes)
            {
                plume.enabled = burn > 0.01f;
                plume.SetPropertyBlock(block);
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (mark) Destroy(mark);
            if (look) Destroy(look);
        }
    }
}
