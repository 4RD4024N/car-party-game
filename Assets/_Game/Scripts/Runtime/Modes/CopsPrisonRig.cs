using CarParty.Core;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Map_Cops_Prison ambience: searchlights, patrol boat, swell, gulls, foghorn; eye and ear only, each machine on its own clock</summary>
    public class CopsPrisonRig : MonoBehaviour
    {
        const float HornPeriod = 37f, HornFirst = 9f, HornLength = 4.8f, HornVolume = 0.55f;
        const int SampleRate = 22050;

        [SerializeField] Transform[] searchlights = System.Array.Empty<Transform>();
        [SerializeField] Transform[] bobbers = System.Array.Empty<Transform>();
        [SerializeField] Transform[] gulls = System.Array.Empty<Transform>();
        [SerializeField] Transform foam;
        [SerializeField] Transform flag;
        [SerializeField] Transform patrol;
        [SerializeField] Vector3 patrolCentre, patrolAxisA, patrolAxisB, patrolBowAtRest;
        [SerializeField] Renderer hornLamp;
        [SerializeField] Transform horn;

        Quaternion[] searchRest, bobRest, gullRest;
        Vector3[] bobHome;
        Vector3 foamHome;
        Quaternion flagRest, patrolRest;
        AudioSource hornSource;
        AudioClip hornClip;
        float nextHorn;

#if UNITY_EDITOR
        public void Configure(Transform[] searchlights, Transform[] bobbers, Transform[] gulls, Transform foam, Transform flag,
            Transform patrol, Vector3 centre, Vector3 axisA, Vector3 axisB, Vector3 bowAtRest, Renderer hornLamp, Transform horn)
        {
            this.searchlights = searchlights;
            this.bobbers = bobbers;
            this.gulls = gulls;
            this.foam = foam;
            this.flag = flag;
            this.patrol = patrol;
            patrolCentre = centre;
            patrolAxisA = axisA;
            patrolAxisB = axisB;
            patrolBowAtRest = bowAtRest;
            this.hornLamp = hornLamp;
            this.horn = horn;
        }
#endif

        void Awake()
        {
            searchRest = Rests(searchlights);
            bobRest = Rests(bobbers);
            gullRest = Rests(gulls);
            bobHome = new Vector3[bobbers.Length];
            for (int i = 0; i < bobbers.Length; i++)
                if (bobbers[i]) bobHome[i] = bobbers[i].position;
            if (foam) foamHome = foam.position;
            if (flag) flagRest = flag.rotation;
            if (patrol) patrolRest = patrol.rotation;
            if (hornLamp) hornLamp.enabled = false;
            nextHorn = Time.time + HornFirst;

            hornClip = MakeHornClip();
            hornSource = (horn ? horn : transform).gameObject.AddComponent<AudioSource>();
            hornSource.clip = hornClip;
            hornSource.playOnAwake = false;
            hornSource.loop = false;
            // mostly from everywhere (fills the bay), a little from its own point
            hornSource.spatialBlend = 0.35f;
            hornSource.rolloffMode = AudioRolloffMode.Linear;
            hornSource.minDistance = 60f;
            hornSource.maxDistance = 420f;
            hornSource.dopplerLevel = 0f;
        }

        static Quaternion[] Rests(Transform[] list)
        {
            var rests = new Quaternion[list.Length];
            for (int i = 0; i < list.Length; i++)
                if (list[i]) rests[i] = list[i].rotation;
            return rests;
        }

        void Update()
        {
            float t = Time.time;
            for (int i = 0; i < searchlights.Length; i++)
            {
                if (!searchlights[i]) continue;
                float degrees = (i % 2 == 0 ? 1f : -1f) * t * (11f + 2.5f * i) + i * 83f;
                searchlights[i].rotation = Quaternion.AngleAxis(degrees, Vector3.up) * searchRest[i];
            }
            for (int i = 0; i < bobbers.Length; i++)
            {
                if (!bobbers[i]) continue;
                float phase = i * 1.7f;
                bobbers[i].position = bobHome[i] + Vector3.up * (Mathf.Sin(t * 0.9f + phase) * 0.13f);
                bobbers[i].rotation = Quaternion.Euler(Mathf.Sin(t * 0.7f + phase) * 2.2f, 0f, Mathf.Sin(t * 0.55f + phase * 0.6f) * 2.8f) * bobRest[i];
            }
            for (int i = 0; i < gulls.Length; i++)
                if (gulls[i]) gulls[i].rotation = Quaternion.AngleAxis(t * (14f + i * 5f), Vector3.up) * gullRest[i];
            if (foam) foam.position = foamHome + Vector3.up * (Mathf.Sin(t * 0.65f) * 0.05f);
            if (flag) flag.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 2.3f) * 9f + Mathf.Sin(t * 5.1f) * 5f, Vector3.up) * flagRest;
            MovePatrol(t);
            TickHorn(t);
        }

        void MovePatrol(float t)
        {
            if (!patrol || patrolBowAtRest.sqrMagnitude < 0.01f) return;
            float angle = t * 0.022f;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            patrol.position = patrolCentre + patrolAxisA * cos + patrolAxisB * sin + Vector3.up * (Mathf.Sin(t * 0.8f) * 0.1f);
            Vector3 heading = -patrolAxisA * sin + patrolAxisB * cos;
            float yaw = Vector3.SignedAngle(patrolBowAtRest, heading, Vector3.up);
            patrol.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.6f) * 2.5f) * Quaternion.AngleAxis(yaw, Vector3.up) * patrolRest;
        }

        void TickHorn(float t)
        {
            if (t >= nextHorn)
            {
                nextHorn = t + HornPeriod;
                if (hornSource)
                {
                    hornSource.volume = HornVolume * GameSettings.EffectsVolume;
                    hornSource.Play();
                }
            }
            if (hornLamp) hornLamp.enabled = hornSource && hornSource.isPlaying;
        }

        // two low tones a fifth apart, slow swell in, pitch sag: mellow, no attack click
        static AudioClip MakeHornClip()
        {
            var recorded = CarParty.Audio.SoundBank.Recorded("CopsPrisonFoghorn");
            if (recorded) return recorded;
            int count = Mathf.RoundToInt(SampleRate * HornLength);
            var data = new float[count];
            float phaseA = 0f, phaseB = 0f;
            float dt = 1f / SampleRate;
            float filtered = 0f;
            for (int i = 0; i < count; i++)
            {
                float s = i * dt;
                float sag = 1f - 0.05f * Mathf.Clamp01((s - (HornLength - 1.4f)) / 1.4f);
                phaseA = Mathf.Repeat(phaseA + 92f * sag * dt, 1f);
                phaseB = Mathf.Repeat(phaseB + 138.5f * sag * dt, 1f);
                float tone = Reed(phaseA) + 0.75f * Reed(phaseB);
                filtered += (tone - filtered) * 0.11f;
                float swell = Mathf.SmoothStep(0f, 1f, s / 0.5f) * Mathf.SmoothStep(0f, 1f, (HornLength - s) / 1.5f);
                data[i] = Mathf.Clamp(filtered * swell * 0.55f, -1f, 1f);
            }
            var clip = AudioClip.Create("CopsPrisonFoghorn", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Reed(float phase)
        {
            float a = Mathf.Sin(phase * Mathf.PI * 2f);
            float b = Mathf.Sin(phase * Mathf.PI * 4f);
            float c = Mathf.Sin(phase * Mathf.PI * 6f);
            return a + 0.55f * b + 0.3f * c;
        }

        void OnDestroy()
        {
            if (hornClip) Destroy(hornClip);
        }
    }
}
