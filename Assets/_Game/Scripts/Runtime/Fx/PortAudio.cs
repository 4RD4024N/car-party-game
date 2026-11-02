using CarParty.Core;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// The drift port's sound: the swell against the quay walls from spots round the course (and a quiet wash of sea
    /// everywhere), gulls crying from their flocks, the bell buoys now and then, and a ship's horn every so often (on
    /// the shared clock, so everyone hears it together).
    /// </summary>
    public class PortAudio : MonoBehaviour
    {
        const float HornEvery = 75f;

        [SerializeField] Transform[] surfSpots = System.Array.Empty<Transform>();
        [SerializeField] Transform[] flocks = System.Array.Empty<Transform>();
        [SerializeField] Transform[] buoys = System.Array.Empty<Transform>();
        [SerializeField] Transform ship;

        public void Configure(Transform[] surfSpots, Transform[] flocks, Transform[] buoys, Transform ship)
        {
            this.surfSpots = surfSpots;
            this.flocks = flocks;
            this.buoys = buoys;
            this.ship = ship;
        }

        AudioSource[] surf;
        AudioSource wash, calls, bells, horn;
        float nextGull, nextBell;
        int lastHorn = -1;

        void Start()
        {
            surf = new AudioSource[surfSpots.Length];
            for (int i = 0; i < surfSpots.Length; i++)
            {
                if (!surfSpots[i]) continue;
                surf[i] = Source(surfSpots[i].gameObject, PortSounds.Surf, true, 8f, 70f);
                surf[i].time = (i * 1.37f) % PortSounds.Surf.length; // the waves not all breaking at once
                surf[i].Play();
            }
            wash = Source(gameObject, PortSounds.Surf, true, 0f, 0f);
            wash.spatialBlend = 0f;
            wash.pitch = 0.8f;
            wash.Play();
            calls = Source(new GameObject("Gull calls"), null, false, 10f, 120f);
            calls.transform.SetParent(transform, false);
            bells = Source(new GameObject("Bell"), PortSounds.Bell, false, 10f, 150f);
            bells.transform.SetParent(transform, false);
            if (ship)
            {
                horn = Source(ship.gameObject, PortSounds.Horn, false, 40f, 900f);
                horn.rolloffMode = AudioRolloffMode.Logarithmic;
            }
            nextGull = Time.time + 2f;
            nextBell = Time.time + 6f;
        }

        static AudioSource Source(GameObject host, AudioClip clip, bool loop, float near, float far)
        {
            var source = host.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = near;
            source.maxDistance = far;
            source.dopplerLevel = 0f;
            return source;
        }

        void Update()
        {
            float volume = GameSettings.EffectsVolume;
            foreach (var s in surf) if (s) s.volume = 0.9f * volume;
            if (wash) wash.volume = 0.12f * volume;

            if (Time.time >= nextGull && flocks.Length > 0)
            {
                nextGull = Time.time + UnityEngine.Random.Range(2.5f, 7f);
                var flock = flocks[UnityEngine.Random.Range(0, flocks.Length)];
                if (flock && flock.childCount > 0)
                {
                    calls.transform.position = flock.GetChild(UnityEngine.Random.Range(0, flock.childCount)).position;
                    calls.pitch = UnityEngine.Random.Range(0.85f, 1.2f);
                    calls.PlayOneShot(PortSounds.Gull, 0.6f * volume);
                }
            }
            if (Time.time >= nextBell && buoys.Length > 0)
            {
                nextBell = Time.time + UnityEngine.Random.Range(7f, 16f);
                var buoy = buoys[UnityEngine.Random.Range(0, buoys.Length)];
                if (buoy)
                {
                    bells.transform.position = buoy.position;
                    bells.pitch = UnityEngine.Random.Range(0.9f, 1.1f);
                    bells.PlayOneShot(PortSounds.Bell, 0.35f * volume);
                }
            }
            // The ship sounds its horn every so often, at the same moment for everyone.
            int blast = Mathf.FloorToInt(PortClock.Now / HornEvery);
            if (horn && blast != lastHorn)
            {
                if (lastHorn >= 0) horn.PlayOneShot(PortSounds.Horn, 0.8f * volume);
                lastHorn = blast;
            }
        }
    }
}
