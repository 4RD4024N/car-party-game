using System;
using System.Collections.Generic;
using CarParty.Audio;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CarParty.Impact
{
    /// <summary>
    /// The sound of a hit (docs/IMPACT_PLAN.md section 5): what was hit says itself - its own sound, louder the faster
    /// (<see cref="ImpactEvent.speed"/>), higher the lighter it is - and the car's body (thump, panels, crunch, glass)
    /// comes in only as the hit carries energy (<see cref="ImpactEvent.equivalent"/>). A cone never thumps; a wall at
    /// 25 m/s is the old crash and the wall's own crack on top. Weapon and mode hits, and other cars, sound as before.
    /// Through the hit limiter and the voice pool (<see cref="SoundBank.BeginImpact"/>, <see cref="OneShotPool"/>).
    /// </summary>
    public static class ImpactAudio
    {
        /// <summary>One sound of a hit: a clip, its volume, its pitch, how far it carries (m).</summary>
        public struct Layer
        {
            public AudioClip clip;
            public float volume, pitch, far;
        }

        /// <summary>The most layers one hit can have (material, hard, five body layers).</summary>
        public const int MaxLayers = 7;

        static readonly Layer[] Scratch = new Layer[MaxLayers];
        static readonly (AudioClip, float)[] BodyScratch = new (AudioClip, float)[5];
        // The last take played of each sound (synthesised by sound, recorded by clip set): never the same twice running.
        static readonly Dictionary<object, int> lastTake = new();

        /// <summary>Plays <paramref name="e"/>'s sound at its point.</summary>
        public static void Play(in ImpactEvent e)
        {
            int n = Layers(e, Scratch);
            if (n == 0) return;
            int group = SoundBank.BeginImpact(e.point, Mathf.Max(e.equivalent, e.speed * 0.3f));
            if (group == 0) return;
            for (int i = 0; i < n; i++)
                OneShotPool.Play(Scratch[i].clip, e.point, Scratch[i].volume, Scratch[i].pitch, true, group, Scratch[i].far);
        }

        /// <summary>
        /// The layers of <paramref name="e"/>'s sound, into <paramref name="into"/> (at least <see cref="MaxLayers"/>
        /// long); returns how many. Pitches carry a little random spread; which take is picked varies.
        /// </summary>
        public static int Layers(in ImpactEvent e, Layer[] into)
        {
            int n = 0;
            float speed = float.IsFinite(e.speed) ? Mathf.Max(0f, e.speed) : 0f;
            float equivalent = float.IsFinite(e.equivalent) ? Mathf.Max(0f, e.equivalent) : 0f;
            var row = ImpactSoundSet.Current[e.surface];

            // A weapon or a mode's knock, another car: the car's body layers by the hit's energy, as always.
            if (row.bodyOnly || (e.other == ImpactOther.Weapon && e.surface == ImpactSurface.MetalCar))
                return AddBody(equivalent, 1f, into, n);

            float far = ImpactSurfaceTable.Current[e.surface].hearDistance * (e.Tier == ImpactTier.Wreck ? 1.3f : 1f);
            float pitch = MassPitch(e) * Random.Range(0.95f, 1.05f);
            float loud = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(1.5f, 18f, speed));
            // A loose rubber thing is the football (the tyre walls stand still): its own kick, not the tyre's "dup".
            bool ball = e.surface == ImpactSurface.Rubber && e.other == ImpactOther.Prop;
            into[n++] = new Layer { clip = ball ? Take(ImpactSound.Ball, null) : Take(row.sound, row.clips), volume = row.volume * loud,
                pitch = ball ? Random.Range(0.95f, 1.05f) : pitch, far = far };
            if (row.hasHard && speed >= row.hardFrom)
            {
                float hard = Mathf.Lerp(0.35f, 0.85f, Mathf.InverseLerp(row.hardFrom, row.hardFrom + 10f, speed));
                into[n++] = new Layer { clip = Take(row.hardSound, row.hardClips), volume = row.volume * hard, pitch = pitch, far = far };
            }
            // The car's own body: only a hit with the energy of one (never a light prop however fast), quieter at first.
            if (equivalent >= ImpactEvent.HitFrom)
                n = AddBody(equivalent, Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(ImpactEvent.HitFrom, 12f, equivalent)), into, n);
            return n;
        }

        /// <summary>
        /// Pitch from how light the thing hit was: the equivalent speed over the speed says it (√(m / (m + m_car))):
        /// a cone sings higher than a crate. Fixed things keep their pitch.
        /// </summary>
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

        /// <summary>A take of a sound: one of <paramref name="clips"/> when there are any, else a synthesised one, never the last one again.</summary>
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

        /// <summary>The clips <paramref name="sound"/> may play (its synthesised takes), for checks and the lab.</summary>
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
