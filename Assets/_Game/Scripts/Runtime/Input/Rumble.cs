using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Controls
{
    /// <summary>Gamepad rumble: pulses and a continuous scrape channel; silent while paused, in menus, unfocused or without a pad.</summary>
    public static class Rumble
    {
        struct Pulse { public float low, high, until; }

        static readonly List<Pulse> pulses = new();
        static float continuousHigh, continuousLow, continuousUntil;
        static int heldFrame = -1;
        static Runner runner;
        static Gamepad driven;
        static bool motorsOn;

        /// <summary>A pulse of <paramref name="seconds"/>; overlapping pulses take the strongest of each motor.</summary>
        public static void Add(float low, float high, float seconds)
        {
            if (!Application.isPlaying || !float.IsFinite(low) || !float.IsFinite(high) || !(seconds > 0f)) return;
            if (Gamepad.current == null || GraphicsOptions.Rumble.Value <= 0f) return;
            Ensure();
            if (pulses.Count > 16) pulses.RemoveAt(0);
            pulses.Add(new Pulse { low = Mathf.Clamp01(low), high = Mathf.Clamp01(high), until = Time.unscaledTime + Mathf.Min(seconds, 2f) });
        }

        /// <summary>Holds the continuous channel while called every frame; falls silent shortly after calls stop.</summary>
        public static void Hold(float high, float low = 0f)
        {
            if (!Application.isPlaying || !float.IsFinite(high) || !float.IsFinite(low)) return;
            if (Gamepad.current == null || GraphicsOptions.Rumble.Value <= 0f) return;
            Ensure();
            // a scrape and sliding tyres in one frame: the stronger of each
            bool also = heldFrame == Time.frameCount;
            heldFrame = Time.frameCount;
            continuousHigh = Mathf.Max(also ? continuousHigh : 0f, Mathf.Clamp01(high));
            continuousLow = Mathf.Max(also ? continuousLow : 0f, Mathf.Clamp01(low));
            continuousUntil = Time.unscaledTime + 0.1f;
        }

        public static void Stop()
        {
            pulses.Clear();
            continuousUntil = 0f;
            Apply(0f, 0f);
        }

        static void Ensure()
        {
            if (runner) return;
            var go = new GameObject("[Rumble]") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<Runner>();
        }

        static void Step()
        {
            float now = Time.unscaledTime;
            float low = 0f, high = 0f;
            for (int i = pulses.Count - 1; i >= 0; i--)
            {
                var p = pulses[i];
                if (now >= p.until)
                {
                    pulses.RemoveAt(i);
                    continue;
                }
                low = Mathf.Max(low, p.low);
                high = Mathf.Max(high, p.high);
            }
            if (now < continuousUntil)
            {
                low = Mathf.Max(low, continuousLow);
                high = Mathf.Max(high, continuousHigh);
            }
            bool quiet = !Application.isFocused || Time.timeScale <= 0f || CarInput.Blocked || AudioListener.pause;
            float scale = quiet ? 0f : GraphicsOptions.Rumble.Value;
            if (quiet) pulses.Clear();
            Apply(low * scale, high * scale);
        }

        static void Apply(float low, float high)
        {
            var pad = Gamepad.current;
            if (driven != null && driven != pad && motorsOn) driven.SetMotorSpeeds(0f, 0f);
            driven = pad;
            if (pad == null) return;
            bool on = low > 0.001f || high > 0.001f;
            if (!on && !motorsOn) return;
            pad.SetMotorSpeeds(low, high);
            motorsOn = on;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pulses.Clear();
            continuousUntil = 0f;
            runner = null;
            driven = null;
            motorsOn = false;
        }

        sealed class Runner : MonoBehaviour
        {
            void Update() => Step();
            void OnApplicationFocus(bool focus)
            {
                if (!focus) Apply(0f, 0f);
            }
            void OnDisable() => Apply(0f, 0f);
            void OnApplicationQuit() => Apply(0f, 0f);
        }
    }
}
