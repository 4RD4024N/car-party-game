using System;

namespace CarParty.Audio
{
    /// <summary>What a crash does to the ears over time: the low-pass' cutoff and the ring's level. Neither ever jumps, whatever
    /// hits follow each other: a step in a steady whine, or in the filter over everything, is heard as a click.</summary>
    public sealed class HearingShock
    {
        // cutoff (Hz) at the dullest: a smash only takes the top off, a wreck leaves a thud; open again at Open
        const float LightCutoff = 6000f, HardCutoff = 380f;
        public const float Open = 21000f;
        // seconds held dull, then seconds to open back up: a blink for a smash, a few seconds for a wreck
        const float LightHold = 0.05f, HardHold = 0.35f, LightRecover = 0.45f, HardRecover = 3.2f;
        // the whine only past this share of the scale (the hard ones), then louder and longer the harder it was
        const float RingFrom = 0.35f;
        const float LightRing = 0.03f, HardRing = 0.12f, LightFade = 1.2f, HardFade = 3.6f;
        // a second hard crash within this long does not dull again unless it is harder
        const float Again = 2.5f;
        // the quickest either may move: the ring's level a second, the cutoff in octaves a second. A long frame counts as a short one
        const float RingIn = HardRing / 0.05f, RingOut = HardRing / 0.25f, Close = 70f, Reopen = 25f, LongestStep = 0.034f;

        float weight, since = float.PositiveInfinity, hold, recover = 1f;
        float ringPeak, ringSince, ringFade = 1f;
        float octaves = Octaves(Open);

        public float Ring { get; private set; }
        public float Cutoff => octaves >= Octaves(Open) ? Open : (float)Math.Pow(2.0, octaves);
        public bool Dull => since < hold + recover || octaves < Octaves(Open);
        public bool Ringing => Ring > 0f || RingWanted > 0f;

        float RingWanted
        {
            get
            {
                float left = Math.Max(0f, 1f - ringSince / ringFade);
                return ringPeak * left * left;
            }
        }

        /// <summary>A crash this hard, 0..1.</summary>
        public void Hit(float w)
        {
            // a softer one while a harder one still sounds changes nothing
            if (since >= Again || w > weight)
            {
                weight = w;
                since = 0f;
                hold = Mix(LightHold, HardHold, w);
                recover = Mix(LightRecover, HardRecover, w);
            }
            if (w <= RingFrom) return;
            float r = (w - RingFrom) / (1f - RingFrom), level = Mix(LightRing, HardRing, r);
            // only ever taken up from where it is
            if (level <= RingWanted) return;
            ringPeak = level;
            ringFade = Mix(LightFade, HardFade, r);
            ringSince = 0f;
        }

        public void Step(float dt)
        {
            since += dt;
            ringSince += dt;
            float step = Math.Min(dt, LongestStep);
            Ring = Toward(Ring, RingWanted, RingIn * step, RingOut * step);

            // dull at once, then opening up, slowly at first as hearing comes back; in octaves, so the opening sounds even
            float back = since >= hold + recover ? 1f : Math.Max(0f, (since - hold) / recover);
            float dullest = Mix(Octaves(LightCutoff), Octaves(HardCutoff), weight);
            octaves = Toward(octaves, Mix(dullest, Octaves(Open), back * back), Reopen * step, Close * step);
        }

        static float Octaves(float hz) => (float)Math.Log(hz, 2.0);
        static float Mix(float a, float b, float t) => a + (b - a) * t;
        static float Toward(float from, float to, float up, float down) => to > from ? Math.Min(to, from + up) : Math.Max(to, from - down);
    }
}
