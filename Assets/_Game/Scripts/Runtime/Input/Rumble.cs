using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Controls
{
    /// <summary>
    /// The gamepad's rumble, one service for everything that shakes the hands (docs/IMPACT_PLAN.md section 8; the HUD
    /// plan's hook, UI_HUD_PLAN 12): short pulses (a hit: the low motor for weight, the high one for bite) and a
    /// continuous channel (a scrape: the high motor, held while it lasts). Scaled by the player's setting
    /// (<see cref="GraphicsOptions.Rumble"/>); silent while paused, in a menu, with the window out of focus, or with no
    /// pad. Does nothing at all without a gamepad.
    /// </summary>
    public static class Rumble
    {
        struct Pulse { public float low, high, until; }

        static readonly List<Pulse> pulses = new();
        static float continuousHigh, continuousLow, continuousUntil;
        static Runner runner;
        static Gamepad driven;
        static bool motorsOn;

        /// <summary>
        /// A pulse of <paramref name="seconds"/>: <paramref name="low"/> (0..1) on the heavy motor, <paramref name="high"/>
        /// on the light one. Pulses running together take the strongest of each.
        /// </summary>
        public static void Add(float low, float high, float seconds)
        {
            if (!Application.isPlaying || !float.IsFinite(low) || !float.IsFinite(high) || !(seconds > 0f)) return;
            if (Gamepad.current == null || GraphicsOptions.Rumble.Value <= 0f) return;
            Ensure();
            if (pulses.Count > 16) pulses.RemoveAt(0);
            pulses.Add(new Pulse { low = Mathf.Clamp01(low), high = Mathf.Clamp01(high), until = Time.unscaledTime + Mathf.Min(seconds, 2f) });
        }

        /// <summary>
        /// The continuous channel: holds <paramref name="high"/> (and <paramref name="low"/>) while called every frame;
        /// falls silent a moment after the calls stop (a scrape ending).
        /// </summary>
        public static void Hold(float high, float low = 0f)
        {
            if (!Application.isPlaying || !float.IsFinite(high) || !float.IsFinite(low)) return;
            if (Gamepad.current == null || GraphicsOptions.Rumble.Value <= 0f) return;
            Ensure();
            continuousHigh = Mathf.Clamp01(high);
            continuousLow = Mathf.Clamp01(low);
            continuousUntil = Time.unscaledTime + 0.1f;
        }

        /// <summary>Everything off at once (a round ending, the car gone).</summary>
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
            if (driven != null && driven != pad && motorsOn) driven.SetMotorSpeeds(0f, 0f); // the player picked up another pad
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
