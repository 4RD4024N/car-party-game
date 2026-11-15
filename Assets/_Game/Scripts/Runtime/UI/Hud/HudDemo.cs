using System.Collections.Generic;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// The shared HUD pieces with made-up data, to look at and tune without a mode that uses them yet (H-03): F9 in
    /// the editor or a development build switches it on and off, anywhere a car is driven. Two slots (one cooling
    /// down), arrows round the car (a team's, one behind), a progress strip of eight cars bunched up, chips, and an
    /// event in the middle and the feed every couple of seconds.
    /// </summary>
    public static class HudDemo
    {
        public static bool Active { get; private set; }

        static float nextEvent;
        static int eventIndex;

        static readonly Color[] SlotColours =
        {
            new(0.96f, 0.26f, 0.21f), new(0.13f, 0.59f, 0.95f), new(0.3f, 0.69f, 0.31f), new(1f, 0.76f, 0.03f),
            new(0.61f, 0.15f, 0.69f), new(1f, 0.6f, 0f), new(0f, 0.74f, 0.83f), new(0.91f, 0.12f, 0.39f),
        };

        static readonly (string main, string sub)[] Events =
        {
            ("hud.race.wrongway", "hud.race.wrongway.sub"),
            ("hud.race.finallap.big", null),
        };

        /// <summary>Every frame: F9 switches it (debug builds only).</summary>
        public static void Poll()
        {
            if (!Debug.isDebugBuild || Keyboard.current == null || !Keyboard.current.f9Key.wasPressedThisFrame) return;
            Active = !Active;
            Debug.Log($"[HUD] demo {(Active ? "on" : "off")} (F9)");
        }

        public static void FillSlots(List<HudSlot> into)
        {
            float t = Time.unscaledTime;
            into.Add(new HudSlot { Icon = HudIcon.Rocket, NameKey = "hud.demo.rocket", Action = "Fire", Count = 2, Cooldown = 0f, Lit = true, Aim = 1 });
            into.Add(new HudSlot { Icon = HudIcon.Mine, NameKey = "hud.demo.mine", Action = "FireBack", Aim = -1, Count = 1, Cooldown = Mathf.Repeat(t / 4f, 1f) });
        }

        public static void FillArrows(Vector3 around, List<HudArrow> into)
        {
            float t = Time.unscaledTime * 0.3f;
            for (int i = 0; i < 4; i++)
            {
                float a = t + i * Mathf.PI * 0.5f;
                into.Add(new HudArrow
                {
                    Icon = HudIcon.Flag,
                    Position = around + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (40f + i * 30f),
                    Team = i == 1 ? 0 : i == 2 ? 1 : -1,
                    Primary = i == 0,
                    OnScreen = i == 3,
                });
            }
        }

        /// <summary>Eight cars on the strip, bunched in twos and threes (the hard case for telling them apart).</summary>
        public static void FillProgress(List<HudProgressStrip.Dot> into)
        {
            float t = Time.unscaledTime * 0.02f;
            float[] at = { 0.12f, 0.13f, 0.14f, 0.40f, 0.41f, 0.66f, 0.90f, 0.905f };
            for (int i = 0; i < at.Length; i++)
                into.Add(new HudProgressStrip.Dot
                {
                    Id = (ulong)(9000 + i),
                    Color = SlotColours[i],
                    Progress = Mathf.Repeat(at[i] + t, 1f),
                    Local = i == 4,
                });
        }

        public static void FillObjective(HudObjective into)
        {
            into.Counters.Add(new HudCounter { Icon = HudIcon.Lap, Key = "hud.race.lap", Value = 2, Max = 3, Team = -1 });
            into.Counters.Add(new HudCounter { Icon = HudIcon.Flag, Key = "hud.demo.score", Value = 1, Team = 0 });
            into.Counters.Add(new HudCounter { Icon = HudIcon.Flag, Key = "hud.demo.score", Value = 2, Team = 1 });
            into.Chips.Add(new HudChip(HudChipKind.Event, "hud.race.finallap"));
            into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.demo.warning", 8f - Mathf.Repeat(Time.unscaledTime, 8f)));
            into.Fuse = 1f - Mathf.Repeat(Time.unscaledTime / 10f, 1f);
        }

        /// <summary>An event in the middle and one in the feed every two seconds.</summary>
        public static void Tick(HudCenter center, MatchFeed feed)
        {
            if (Time.unscaledTime < nextEvent) return;
            nextEvent = Time.unscaledTime + 2f;
            var (main, sub) = Events[eventIndex % Events.Length];
            center.Push(new HudText(main), sub != null ? new HudText(sub) : default);
            var a = NetworkPlayer.Local;
            if (a) feed.Push(HudEvent.Feed((HudIcon)(1 + eventIndex % 10), a, a));
            eventIndex++;
        }
    }
}
