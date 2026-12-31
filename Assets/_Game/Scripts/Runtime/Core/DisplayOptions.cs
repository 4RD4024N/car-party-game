using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Core
{
    /// <summary>Window mode, resolution and monitor, kept in PlayerPrefs and restored at start-up (only what the player chose). Vsync and frame cap live in <see cref="GraphicsOptions"/>.</summary>
    public static class DisplayOptions
    {
        const string Prefix = "carparty.display.";
        const string ModeKey = Prefix + "mode";
        const string WidthKey = Prefix + "width";
        const string HeightKey = Prefix + "height";
        const string RateNumKey = Prefix + "hzNum";
        const string RateDenKey = Prefix + "hzDen";
        const string MonitorKey = Prefix + "monitor";
        const string MonitorXKey = Prefix + "monitorX";
        const string MonitorYKey = Prefix + "monitorY";

        public enum WindowMode { Fullscreen = 0, Borderless = 1, Windowed = 2 }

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
            public string Label => Hz > 0
                ? Localization.Loc.T("ui.display.res.value", ("w", Plain(Width)), ("h", Plain(Height)), ("hz", Plain(Hz)))
                : Localization.Loc.T("ui.display.res.size", ("w", Plain(Width)), ("h", Plain(Height)));

            // no thousands separator: 1920, not 1.920
            static string Plain(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        public static event Action Changed;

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
                Trial = null;
                var size = Current(Resolutions());
                Apply(value, size.Width, size.Height, size.Rate);
            }
        }

        // largest first, one per size and rounded refresh rate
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

        /// <summary>A resolution on the screen that the player has not said yes to: not saved, and gone after <see cref="TrialSeconds"/>.</summary>
        public static Size? Trial { get; private set; }
        public const float TrialSeconds = 15f;
        public static int TrialLeft => Mathf.Max(0, Mathf.CeilToInt(trialEnds - Time.realtimeSinceStartup));
        static float trialEnds;
        static Size beforeTrial;

        public static bool Same(Size a, Size b) => a.Width == b.Width && a.Height == b.Height && a.Hz == b.Hz;

        public static void TryResolution(Size size)
        {
            if (!Trial.HasValue)
                beforeTrial = PlayerPrefs.HasKey(WidthKey) ? Current(Resolutions()) : new Size(Screen.width, Screen.height, Screen.currentResolution.refreshRateRatio);
            Trial = size;
            trialEnds = Time.realtimeSinceStartup + TrialSeconds;
            Apply(Window, size.Width, size.Height, size.Rate);
        }

        public static void KeepTrial()
        {
            if (!Trial.HasValue) return;
            Save(Trial.Value);
            Trial = null;
        }

        public static void DropTrial()
        {
            if (!Trial.HasValue) return;
            Trial = null;
            Apply(Window, beforeTrial.Width, beforeTrial.Height, beforeTrial.Rate);
        }

        /// <summary>Every frame: an unanswered trial goes back, whatever page is open.</summary>
        public static void Tick()
        {
            if (Trial.HasValue && Time.realtimeSinceStartup >= trialEnds) DropTrial();
        }

        static void Save(Size size)
        {
            PlayerPrefs.SetInt(WidthKey, size.Width);
            PlayerPrefs.SetInt(HeightKey, size.Height);
            PlayerPrefs.SetInt(RateNumKey, (int)size.Rate.numerator);
            PlayerPrefs.SetInt(RateDenKey, (int)size.Rate.denominator);
            PlayerPrefs.Save();
        }

        static readonly List<DisplayInfo> monitors = new();

        public static List<DisplayInfo> Monitors()
        {
            monitors.Clear();
            try
            {
                Screen.GetDisplayLayout(monitors);
            }
            catch (Exception)
            {
                // unsupported platform: stay on the current one
            }
            return monitors;
        }

        public static int MonitorIndex(List<DisplayInfo> list)
        {
            var main = Screen.mainWindowDisplayInfo;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Equals(main)) return i;
            for (int i = 0; i < list.Count; i++)
                if (list[i].name == main.name && list[i].width == main.width && list[i].height == main.height) return i;
            return 0;
        }

        public static string MonitorLabel(List<DisplayInfo> list, int index) =>
            Localization.Loc.T("ui.display.monitor.value", ("n", index + 1), ("name", string.IsNullOrEmpty(list[index].name) ? "—" : list[index].name));

        static bool moving;

        public static void MoveTo(DisplayInfo display) => Move(display, false);

        // restoring: the saved window mode and size are put back on the monitor once there
        static async void Move(DisplayInfo display, bool restoring)
        {
            if (moving) return;
            moving = true;
            Trial = null;
            try
            {
                // two monitors of one model share a name: the position tells them apart
                if (!restoring)
                {
                    PlayerPrefs.SetString(MonitorKey, display.name ?? string.Empty);
                    PlayerPrefs.SetInt(MonitorXKey, display.workArea.x);
                    PlayerPrefs.SetInt(MonitorYKey, display.workArea.y);
                    // the size chosen on the old monitor may not exist on the new one
                    PlayerPrefs.DeleteKey(WidthKey);
                    PlayerPrefs.DeleteKey(HeightKey);
                    PlayerPrefs.DeleteKey(RateNumKey);
                    PlayerPrefs.DeleteKey(RateDenKey);
                    PlayerPrefs.Save();
                }
                var mode = restoring && PlayerPrefs.HasKey(ModeKey) ? (WindowMode)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey), 0, 2) : Window;
                // an exclusive full screen can't be moved: borderless for the move, exclusive again on the new monitor
                if (Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen)
                {
                    Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
                    await Awaitable.NextFrameAsync();
                    await Awaitable.NextFrameAsync();
                }
                Vector2Int at = Vector2Int.zero;
                if (mode == WindowMode.Windowed)
                    at = new Vector2Int(Mathf.Max(0, (display.width - Screen.width) / 2), Mathf.Max(0, (display.height - Screen.height) / 2));
                var move = Screen.MoveMainWindowTo(display, at);
                if (move != null)
                    while (!move.isDone) await Awaitable.NextFrameAsync();
                await Awaitable.NextFrameAsync();
                if (restoring && PlayerPrefs.HasKey(WidthKey))
                {
                    var size = Current(Resolutions());
                    Apply(mode, size.Width, size.Height, size.Rate);
                }
                else if (mode != WindowMode.Windowed)
                    Screen.SetResolution(display.width, display.height, mode == WindowMode.Fullscreen ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.FullScreenWindow,
                        display.refreshRate);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                moving = false;
                Changed?.Invoke();
            }
        }

        static bool SavedMonitor(DisplayInfo display, string name) =>
            display.name == name && (!PlayerPrefs.HasKey(MonitorXKey)
                || display.workArea.x == PlayerPrefs.GetInt(MonitorXKey) && display.workArea.y == PlayerPrefs.GetInt(MonitorYKey));

        static void Apply(WindowMode mode, int width, int height, RefreshRate rate)
        {
            if (mode == WindowMode.Windowed)
            {
                // a monitor-sized window would hide its title bar: use the largest that fits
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplySaved()
        {
            if (Application.isEditor) return;
            string monitor = PlayerPrefs.GetString(MonitorKey, string.Empty);
            if (!string.IsNullOrEmpty(monitor) && !SavedMonitor(Screen.mainWindowDisplayInfo, monitor))
            {
                var all = Monitors();
                int found = all.FindIndex(d => SavedMonitor(d, monitor));
                if (found < 0) found = all.FindIndex(d => d.name == monitor);
                if (found >= 0)
                {
                    Move(all[found], true);
                    return;
                }
            }
            if (!PlayerPrefs.HasKey(ModeKey) && !PlayerPrefs.HasKey(WidthKey)) return;
            var mode = PlayerPrefs.HasKey(ModeKey) ? (WindowMode)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey), 0, 2) : Window;
            var list = Resolutions();
            var size = Current(list);
            Apply(mode, size.Width, size.Height, size.Rate);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Changed = null;
            Trial = null;
        }
    }
}
