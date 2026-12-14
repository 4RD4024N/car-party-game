using System;
using UnityEngine;

namespace CarParty.Audio
{
    // the menu garage: tool chest drawers, the TV, the doors, the lift
    public static partial class SoundBank
    {
        public static AudioClip DrawerOpen => Take("DrawerOpen", 0.96f, 1.04f, 2, i => Synth("DrawerOpen", 0.5f, DrawerSample(i, true)));
        public static AudioClip DrawerClose => Take("DrawerClose", 0.96f, 1.04f, 2, i => Synth("DrawerClose", 0.42f, DrawerSample(i, false)));
        public static AudioClip RollerDoor => Take("RollerDoor", 0.98f, 1.02f, 1, i => Synth("RollerDoor", 1.9f, RollerDoorSample()));
        public static AudioClip DoorCreak => Take("DoorCreak", 0.95f, 1.05f, 2, i => Synth("DoorCreak", 1.1f, CreakSample(i)));
        public static AudioClip DoorShut => Take("DoorShut", 0.95f, 1.05f, 1, i => Synth("DoorShut", 0.5f, DoorShutSample()));
        public static AudioClip TvOn => Take("TvOn", 0.99f, 1.01f, 1, i => Synth("TvOn", 0.7f, TvOnSample()));
        public static AudioClip TvOff => Take("TvOff", 0.99f, 1.01f, 1, i => Synth("TvOff", 0.3f, TvOffSample()));
        public static AudioClip LiftThunk => Take("LiftThunk", 0.95f, 1.05f, 2, i => Synth("LiftThunk", 0.45f, LiftThunkSample(i)));

        // steel runners: a rolling rattle under a low rumble, a knock at the end stop
        static Func<float, float> DrawerSample(int take, bool opening)
        {
            var random = new System.Random(311 + take * 17 + (opening ? 0 : 5));
            float low = 0f, band = 0f, grit = 0f;
            float run = opening ? 0.26f : 0.2f;
            return t =>
            {
                float n = (float)(random.NextDouble() * 2.0 - 1.0);
                low += (n - low) * 0.08f;
                band += (n - low - band) * 0.35f;
                if (random.NextDouble() < 0.0025) grit = 0.6f + (float)random.NextDouble() * 0.4f;
                grit *= 0.992f;
                float rolling = t < run ? Mathf.Sin(Mathf.PI * t / run) : 0f;
                float rattle = (band * 0.5f + low * 0.9f) * rolling * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 34f * t))
                               + Mathf.Sin(2f * Mathf.PI * 1180f * t) * grit * rolling * 0.08f;
                float k = t - run;
                float stop = k < 0f ? 0f
                    : (Mathf.Sin(2f * Mathf.PI * 180f * k) * 0.5f + Mathf.Sin(2f * Mathf.PI * 410f * k) * 0.25f + Mathf.Sin(2f * Mathf.PI * 1320f * k) * 0.08f)
                      * Mathf.Exp(-k * 28f) + n * Mathf.Exp(-k * 160f) * 0.25f;
                return (rattle * 0.9f + stop * (opening ? 0.55f : 0.75f)) * Attack(t, 0.01f);
            };
        }

        // slats clattering up, a motor hum under them, slowing into the top
        static Func<float, float> RollerDoorSample()
        {
            var random = new System.Random(977);
            float low = 0f, band = 0f, click = 0f, phase = 0f;
            const float length = 1.75f;
            return t =>
            {
                float n = (float)(random.NextDouble() * 2.0 - 1.0);
                low += (n - low) * 0.05f;
                band += (n - low - band) * 0.3f;
                float env = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((length - t) / 0.35f);
                float slatRate = Mathf.Lerp(16f, 9f, t / length);
                phase += slatRate / Rate;
                if (phase >= 1f)
                {
                    phase -= 1f;
                    click = 0.7f + (float)random.NextDouble() * 0.3f;
                }
                click *= 0.996f;
                float slats = click * (Mathf.Sin(2f * Mathf.PI * 760f * t) * 0.35f + band * 0.6f);
                float hum = Mathf.Sin(2f * Mathf.PI * 92f * t) * 0.16f + Mathf.Sin(2f * Mathf.PI * 184f * t) * 0.06f;
                float rumble = low * 1.4f;
                return (slats * 0.55f + hum + rumble * 0.6f) * env;
            };
        }

        // a hinge: a stick-slip squeak wandering in pitch, with the door's wood under it
        static Func<float, float> CreakSample(int take)
        {
            var random = new System.Random(4321 + take * 13);
            float phase = 0f, body = 0f, low = 0f;
            float baseHz = take == 0 ? 170f : 205f;
            return t =>
            {
                float n = (float)(random.NextDouble() * 2.0 - 1.0);
                float wander = Mathf.Sin(t * 5.3f) * 0.35f + Mathf.Sin(t * 13.1f + 1f) * 0.15f + t * 0.5f;
                float hz = baseHz * (1f + wander);
                phase += hz / Rate;
                if (phase >= 1f) phase -= 1f;
                // stick-slip: short pulses, rough
                float pulse = phase < 0.18f ? 1f - phase / 0.18f : 0f;
                float grip = 0.55f + 0.45f * Mathf.PerlinNoise(t * 9f, 0.3f);
                body += (pulse * grip - body) * 0.25f;
                low += (n - low) * 0.03f;
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((1.05f - t) / 0.4f);
                return (body * 0.5f + low * 0.25f + Mathf.Sin(2f * Mathf.PI * hz * 2.02f * t) * 0.05f * grip) * env;
            };
        }

        static Func<float, float> DoorShutSample() => t =>
        {
            float thud = Mathf.Sin(2f * Mathf.PI * 75f * t) * Mathf.Exp(-t * 14f) * 0.7f + Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 20f) * 0.3f;
            float latch = Mathf.Sin(2f * Mathf.PI * 2100f * (t - 0.03f)) * (t > 0.03f ? Mathf.Exp(-(t - 0.03f) * 70f) : 0f) * 0.18f;
            return (thud + latch + Noise() * Mathf.Exp(-t * 90f) * 0.25f) * Attack(t, 0.002f);
        };

        // a relay click and the panel's faint hum coming up
        static Func<float, float> TvOnSample() => t =>
        {
            float click = Noise() * Mathf.Exp(-t * 260f) * 0.4f + Mathf.Sin(2f * Mathf.PI * 2600f * t) * Mathf.Exp(-t * 120f) * 0.12f;
            float hum = (Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.05f + Mathf.Sin(2f * Mathf.PI * 15600f * t) * 0.012f)
                        * Mathf.Clamp01((t - 0.05f) / 0.25f) * Mathf.Clamp01((0.7f - t) / 0.25f);
            return click + hum;
        };

        static Func<float, float> TvOffSample() => t =>
            Noise() * Mathf.Exp(-t * 220f) * 0.3f + Mathf.Sin(2f * Mathf.PI * 1900f * t) * Mathf.Exp(-t * 90f) * 0.08f;

        static Func<float, float> LiftThunkSample(int take)
        {
            float k = take == 0 ? 1f : 0.92f;
            return t =>
            {
                float hiss = Noise() * Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t * 9f) * 0.12f;
                float thunk = (Mathf.Sin(2f * Mathf.PI * 62f * k * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 230f * k * t) * 0.2f) * Mathf.Exp(-t * 12f);
                return (hiss + thunk) * Attack(t, 0.003f);
            };
        }
    }
}
