using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Core
{
    /// <summary>
    /// The window: exclusive fullscreen, borderless fullscreen or a window; the resolution (the monitor's own list,
    /// one entry per size and refresh rate); and, with more than one monitor, which one the game is on. Kept in
    /// PlayerPrefs like the rest of <see cref="GameSettings"/> and put back at start-up (only what the player chose:
    /// untouched, the player's own defaults stand). Vertical sync and the frame cap are <see cref="GraphicsOptions"/>'.
    /// </summary>
    public static class DisplayOptions
    {
        const string Prefix = "carparty.display.";
        const string ModeKey = Prefix + "mode";
        const string WidthKey = Prefix + "width";
        const string HeightKey = Prefix + "height";
        const string RateNumKey = Prefix + "hzNum";
        const string RateDenKey = Prefix + "hzDen";
        const string MonitorKey = Prefix + "monitor";

        public enum WindowMode { Fullscreen = 0, Borderless = 1, Windowed = 2 }

        /// <summary>One resolution of the monitor: its size and refresh rate.</summary>
        public readonly struct Size
        {
            public readonly int Width, Height;
            public readonly RefreshRate Rate;

            public Size(int width, int height, RefreshRate rate)
            {
                Width = width;
                Height = height;
                Rate = rate;
            }

            public int Hz => Mathf.RoundToInt((float)Rate.value);
            public string Label => Localization.Loc.T("ui.display.res.value", ("w", Width), ("h", Height), ("hz", Hz));
        }

        /// <summary>Raised when the window changed (mode, size, monitor): the settings page redraws its values.</summary>
        public static event Action Changed;

        /// <summary>How the game fills the screen now.</summary>
        public static WindowMode Window
        {
            get => Screen.fullScreenMode switch
            {
                FullScreenMode.ExclusiveFullScreen => WindowMode.Fullscreen,
                FullScreenMode.Windowed or FullScreenMode.MaximizedWindow => WindowMode.Windowed,
                _ => WindowMode.Borderless,
            };
            set
            {
                PlayerPrefs.SetInt(ModeKey, (int)value);
                PlayerPrefs.Save();
                var size = Current(Resolutions());
                Apply(value, size.Width, size.Height, size.Rate);
            }
        }

        /// <summary>The monitor's resolutions, largest first: one per size and (rounded) refresh rate.</summary>
        public static List<Size> Resolutions()
        {
            var list = new List<Size>();
            foreach (var r in Screen.resolutions)
            {
                var size = new Size(r.width, r.height, r.refreshRateRatio);
                int same = list.FindIndex(s => s.Width == size.Width && s.Height == size.Height && s.Hz == size.Hz);
                if (same < 0) list.Add(size);
                else if (size.Rate.value > list[same].Rate.value) list[same] = size;
            }
            list.Sort((a, b) => a.Width != b.Width ? b.Width.CompareTo(a.Width)
                : a.Height != b.Height ? b.Height.CompareTo(a.Height) : b.Rate.value.CompareTo(a.Rate.value));
            if (list.Count == 0) list.Add(new Size(Screen.width, Screen.height, Screen.currentResolution.refreshRateRatio));
            return list;
        }

        /// <summary>The entry of <paramref name="list"/> in use: the one chosen, else the window's size now.</summary>
        public static int CurrentIndex(List<Size> list)
        {
            int width = PlayerPrefs.GetInt(WidthKey, Screen.width), height = PlayerPrefs.GetInt(HeightKey, Screen.height);
            int hz = PlayerPrefs.HasKey(RateNumKey)
                ? Mathf.RoundToInt(PlayerPrefs.GetInt(RateNumKey) / (float)Mathf.Max(1, PlayerPrefs.GetInt(RateDenKey, 1)))
                : Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            int best = -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Width != width || list[i].Height != height) continue;
                if (best < 0 || Mathf.Abs(list[i].Hz - hz) < Mathf.Abs(list[best].Hz - hz)) best = i;
            }
            return best < 0 ? 0 : best;
        }

        static Size Current(List<Size> list) => list[Mathf.Clamp(CurrentIndex(list), 0, list.Count - 1)];

        /// <summary>Switches to <paramref name="size"/> in the window mode in use, and keeps it.</summary>
        public static void SetResolution(Size size)
        {
            PlayerPrefs.SetInt(WidthKey, size.Width);
            PlayerPrefs.SetInt(HeightKey, size.Height);
            PlayerPrefs.SetInt(RateNumKey, (int)size.Rate.numerator);
            PlayerPrefs.SetInt(RateDenKey, (int)size.Rate.denominator);
            PlayerPrefs.Save();
            Apply(Window, size.Width, size.Height, size.Rate);
        }

        // ---- Monitors ----

        static readonly List<DisplayInfo> monitors = new();

        /// <summary>The monitors connected now (one: nothing to choose).</summary>
        public static List<DisplayInfo> Monitors()
        {
            monitors.Clear();
            try
            {
                Screen.GetDisplayLayout(monitors);
            }
            catch (Exception)
            {
                // not on this platform: the one the game is on
            }
            return monitors;
        }

        /// <summary>The index in <paramref name="list"/> of the monitor the game is on.</summary>
        public static int MonitorIndex(List<DisplayInfo> list)
        {
            var main = Screen.mainWindowDisplayInfo;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Equals(main)) return i;
            for (int i = 0; i < list.Count; i++)
                if (list[i].name == main.name && list[i].width == main.width && list[i].height == main.height) return i;
            return 0;
        }

        /// <summary>A monitor's name for the list ("1: DELL U2720Q").</summary>
        public static string MonitorLabel(List<DisplayInfo> list, int index) =>
            Localization.Loc.T("ui.display.monitor.value", ("n", index + 1), ("name", string.IsNullOrEmpty(list[index].name) ? "—" : list[index].name));

        /// <summary>Moves the game to another monitor (kept by name for the next start).</summary>
        public static void MoveTo(DisplayInfo display)
        {
            PlayerPrefs.SetString(MonitorKey, display.name ?? string.Empty);
            // The new monitor's own resolutions: the size chosen on the old one may not be there.
            PlayerPrefs.DeleteKey(WidthKey);
            PlayerPrefs.DeleteKey(HeightKey);
            PlayerPrefs.DeleteKey(RateNumKey);
            PlayerPrefs.DeleteKey(RateDenKey);
            PlayerPrefs.Save();
            Vector2Int at = Vector2Int.zero;
            if (Screen.fullScreenMode == FullScreenMode.Windowed)
                at = new Vector2Int(Mathf.Max(0, (display.width - Screen.width) / 2), Mathf.Max(0, (display.height - Screen.height) / 2));
            var move = Screen.MoveMainWindowTo(display, at);
            if (move != null) move.completed += _ => Changed?.Invoke();
            else Changed?.Invoke();
        }

        // ---- Applying ----

        static void Apply(WindowMode mode, int width, int height, RefreshRate rate)
        {
            if (mode == WindowMode.Windowed)
            {
                // A window as big as the monitor would hide its own title bar: the largest size that fits.
                var monitor = Screen.mainWindowDisplayInfo;
                int maxW = monitor.width > 0 ? monitor.width : Screen.currentResolution.width;
                int maxH = monitor.height > 0 ? Mathf.RoundToInt(monitor.height * 0.92f) : Screen.currentResolution.height;
                if (width >= maxW || height >= maxH)
                {
                    foreach (var size in Resolutions())
                        if (size.Width < maxW && size.Height < maxH)
                        {
                            width = size.Width;
                            height = size.Height;
                            break;
                        }
                }
            }
            var fullScreen = mode switch
            {
                WindowMode.Fullscreen => FullScreenMode.ExclusiveFullScreen,
                WindowMode.Windowed => FullScreenMode.Windowed,
                _ => FullScreenMode.FullScreenWindow,
            };
            Screen.SetResolution(width, height, fullScreen, rate);
            Changed?.Invoke();
        }

        /// <summary>At start-up: the monitor, mode and size the player chose (none chosen: as the player starts).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplySaved()
        {
            if (Application.isEditor) return; // the game view is not a window to resize
            string monitor = PlayerPrefs.GetString(MonitorKey, string.Empty);
            if (!string.IsNullOrEmpty(monitor) && Screen.mainWindowDisplayInfo.name != monitor)
            {
                foreach (var display in Monitors())
                    if (display.name == monitor)
                    {
                        Screen.MoveMainWindowTo(display, Vector2Int.zero);
                        break;
                    }
            }
            if (!PlayerPrefs.HasKey(ModeKey) && !PlayerPrefs.HasKey(WidthKey)) return;
            var mode = PlayerPrefs.HasKey(ModeKey) ? (WindowMode)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey), 0, 2) : Window;
            var list = Resolutions();
            var size = Current(list);
            Apply(mode, size.Width, size.Height, size.Rate);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;
    }
}
