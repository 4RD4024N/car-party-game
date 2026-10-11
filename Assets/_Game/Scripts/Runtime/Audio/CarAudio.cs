using CarParty.Cars;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// Engine (pitch follows speed, louder on throttle), tyre squeal while sliding and boost roar.
    /// Works on simulated cars and proxies alike, since it only reads the car's visible state.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class CarAudio : MonoBehaviour
    {
        [SerializeField] float engineVolume = 0.35f;
        [SerializeField] float skidVolume = 0.35f;
        [SerializeField] float boostVolume = 0.4f;

        CarController car;
        AudioSource engine, skid, boost;
        float pitch = 1f;

        void Awake()
        {
            car = GetComponent<CarController>();
            engine = CreateLoop(SoundBank.Engine);
            skid = CreateLoop(SoundBank.Skid);
            boost = CreateLoop(SoundBank.Boost);
        }

        AudioSource CreateLoop(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            SoundBank.Configure3D(source);
            source.clip = clip;
            source.loop = true;
            source.volume = 0f;
            source.time = Random.Range(0f, clip.length * 0.9f);
            source.Play();
            return source;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (!car.IsInWorld)
            {
                engine.volume = skid.volume = boost.volume = 0f;
                return;
            }

            float speedRatio = Mathf.Clamp01(Mathf.Abs(car.ForwardSpeed) / car.TopSpeed);
            float throttle = Mathf.Abs(car.Throttle);
            float targetPitch = Mathf.Lerp(0.75f, 2.3f, speedRatio) + throttle * 0.15f + (car.IsBoosting ? 0.2f : 0f);
            pitch = Mathf.Lerp(pitch, targetPitch, 6f * dt);
            engine.pitch = pitch;
            engine.volume = engineVolume * (0.55f + 0.45f * throttle);

            float slide = car.GroundedWheelCount > 0 ? Mathf.Abs(Vector3.Dot(transform.right, car.Velocity)) : 0f;
            float skidTarget = Mathf.Clamp01((slide - 3f) / 7f) * skidVolume;
            skid.volume = Mathf.Lerp(skid.volume, skidTarget, 10f * dt);
            skid.pitch = 0.9f + Mathf.Clamp01(slide / 15f) * 0.3f;

            boost.volume = Mathf.Lerp(boost.volume, car.IsBoosting ? boostVolume : 0f, 12f * dt);
        }
    }
}
