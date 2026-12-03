using System;
using System.Collections.Generic;
using CarParty.Audio;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CarParty.Impact
{
    /// <summary>Sound of a hit (docs/IMPACT_PLAN.md section 5): what was hit sounds in its own voice (louder with speed, higher when lighter), the car body layers come in only as the hit carries energy. Goes through the hit limiter and voice pool.</summary>
    public static class ImpactAudio
    {
        /// <summary>One layer of a hit: clip, volume, pitch, range (m).</summary>
        public struct Layer
        {
            public AudioClip clip;
            public float volume, pitch, far;
        }

        /// <summary>Most layers one hit can have (material, hard, five body layers).</summary>
        public const int MaxLayers = 7;

        static readonly Layer[] Scratch = new Layer[MaxLayers];
        static readonly (AudioClip, float)[] BodyScratch = new (AudioClip, float)[5];
        // last take played per sound, so the same one never plays twice running
        static readonly Dictionary<object, int> lastTake = new();

        public static void Play(in ImpactEvent e)
        {
            int n = Layers(e, Scratch);
            if (n == 0) return;
            int group = SoundBank.BeginImpact(e.point, Mathf.Max(e.equivalent, e.speed * 0.3f));
            if (group == 0) return;
            for (int i = 0; i < n; i++)
                OneShotPool.Play(Scratch[i].clip, e.point, Scratch[i].volume, Scratch[i].pitch, true, group, Scratch[i].far);
        }

        /// <summary>Fills into with e's sound layers (at least MaxLayers long) and returns the count; pitch and take vary a little.</summary>
        public static int Layers(in ImpactEvent e, Layer[] into)
        {
            int n = 0;
            float speed = float.IsFinite(e.speed) ? Mathf.Max(0f, e.speed) : 0f;
            float equivalent = float.IsFinite(e.equivalent) ? Mathf.Max(0f, e.equivalent) : 0f;
            var row = ImpactSoundSet.Current[e.surface];

            // weapon or mode knock, another car: body layers by energy
            if (row.bodyOnly || (e.other == ImpactOther.Weapon && e.surface == ImpactSurface.MetalCar))
                return AddBody(equivalent, 1f, into, n);

            float far = ImpactSurfaceTable.Current[e.surface].hearDistance * (e.Tier == ImpactTier.Wreck ? 1.3f : 1f);
            float pitch = MassPitch(e) * Random.Range(0.95f, 1.05f);
            float loud = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(1.5f, 18f, speed));
            // loose rubber is the football (tyre walls stand still): its own kick, not the tyre's "dup"
            bool ball = e.surface == ImpactSurface.Rubber && e.other == ImpactOther.Prop;
            into[n++] = new Layer { clip = ball ? Take(ImpactSound.Ball, null) : Take(row.sound, row.clips), volume = row.volume * loud,
                pitch = ball ? Random.Range(0.95f, 1.05f) : pitch, far = far };
            if (row.hasHard && speed >= row.hardFrom)
            {
                float hard = Mathf.Lerp(0.35f, 0.85f, Mathf.InverseLerp(row.hardFrom, row.hardFrom + 10f, speed));
                into[n++] = new Layer { clip = Take(row.hardSound, row.hardClips), volume = row.volume * hard, pitch = pitch, far = far };
            }
            // car body only for a hit with real energy (never a light prop however fast), quieter at first
            if (equivalent >= ImpactEvent.HitFrom)
                n = AddBody(equivalent, Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(ImpactEvent.HitFrom, 12f, equivalent)), into, n);
            return n;
        }

        /// <summary>Pitch from how light the thing hit was (equivalent over speed, sqrt(m / (m + m_car))): a cone sings higher than a crate; fixed things keep theirs.</summary>
        public static float MassPitch(in ImpactEvent e)
        {
            if (e.other != ImpactOther.Prop || !(e.speed > 0.1f)) return 1f;
            float ratio = Mathf.Clamp01(e.equivalent / e.speed);
            return Mathf.Lerp(1.3f, 0.92f, Mathf.InverseLerp(0.03f, 0.5f, ratio));
        }

        static int AddBody(float equivalent, float scale, Layer[] into, int n)
        {
            int count = SoundBank.ImpactLayers(equivalent, BodyScratch);
            for (int i = 0; i < count && n < into.Length; i++)
                into[n++] = new Layer
                {
                    clip = BodyScratch[i].Item1,
                    volume = BodyScratch[i].Item2 * scale,
                    pitch = SoundBank.PitchOf(BodyScratch[i].Item1),
                    far = 90f,
                };
            return n;
        }

        /// <summary>A take of a sound: one of clips if any, else a synthesised one, never the last again.</summary>
        static AudioClip Take(ImpactSound sound, AudioClip[] clips)
        {
            bool recorded = clips != null && clips.Length > 0;
            int count = recorded ? clips.Length : SoundBank.ImpactVariants;
            object key = recorded ? clips : sound;
            int pick = Random.Range(0, count);
            if (count > 1 && lastTake.TryGetValue(key, out int last) && pick == last) pick = (pick + 1 + Random.Range(0, count - 1)) % count;
            lastTake[key] = pick;
            return recorded ? clips[pick] : SoundBank.ImpactClip(sound, pick);
        }

        /// <summary>Clips sound may play (its synthesised takes), for checks and the lab.</summary>
        public static bool IsTakeOf(AudioClip clip, ImpactSound sound)
        {
            for (int i = 0; i < SoundBank.ImpactVariants; i++)
                if (clip == SoundBank.ImpactClip(sound, i)) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => lastTake.Clear();
    }
}
