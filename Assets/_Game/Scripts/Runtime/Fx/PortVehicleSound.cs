using CarParty.Core;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// A drift port machine's sound (a truck, a forklift, a crane's trolley): its engine or motor looping, louder and
    /// higher the faster it goes (read off how it moves, whatever moves it), and - for the vehicles - the reversing
    /// beeper while it backs up.
    /// </summary>
    public class PortVehicleSound : MonoBehaviour
    {
        public enum Kind { Diesel, Motor }

        [SerializeField] Kind kind;
        [SerializeField] bool beepsReversing = true;
        [SerializeField] float topSpeed = 6f, loudness = 0.4f;

        public void Configure(Kind kind, bool beepsReversing, float topSpeed, float loudness)
        {
            this.kind = kind;
            this.beepsReversing = beepsReversing;
            this.topSpeed = topSpeed;
            this.loudness = loudness;
        }

        AudioSource engine, beeper;
        Vector3 last;
        float speed, nextBeep;

        void Start()
        {
            engine = gameObject.AddComponent<AudioSource>();
            engine.clip = kind == Kind.Diesel ? PortSounds.Diesel : PortSounds.Motor;
            engine.loop = true;
            engine.spatialBlend = 1f;
            engine.rolloffMode = AudioRolloffMode.Linear;
            engine.minDistance = 4f;
            engine.maxDistance = 45f;
            engine.dopplerLevel = 0f;
            engine.time = Random.Range(0f, engine.clip.length);
            engine.Play();
            if (beepsReversing)
            {
                beeper = gameObject.AddComponent<AudioSource>();
                beeper.spatialBlend = 1f;
                beeper.rolloffMode = AudioRolloffMode.Linear;
                beeper.minDistance = 4f;
                beeper.maxDistance = 40f;
            }
            last = transform.position;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 step = transform.position - last;
            last = transform.position;
            float moving = Mathf.Min(step.magnitude / dt, topSpeed * 2f);
            speed = Mathf.Lerp(speed, moving, dt * 4f);
            float effort = Mathf.Clamp01(speed / topSpeed);
            float volume = GameSettings.EffectsVolume * loudness;
            engine.volume = volume * (kind == Kind.Motor ? effort : 0.45f + 0.55f * effort);
            engine.pitch = kind == Kind.Motor ? 0.7f + 0.6f * effort : 0.85f + 0.45f * effort;

            if (beeper && speed > 0.3f && Vector3.Dot(step, transform.forward) < 0f && Time.time >= nextBeep)
            {
                nextBeep = Time.time + 0.7f;
                beeper.PlayOneShot(PortSounds.Beeper, volume * 0.6f);
            }
        }
    }
}
