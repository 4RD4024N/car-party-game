using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>In-memory room chat, cleared when the room is left or closed (sent via <see cref="NetworkPlayer.SendChat"/>).</summary>
    public static class RoomChat
    {
        public const int MaxLength = 120;
        const int Kept = 60;

        /// <summary>A line said, or a local-only notice when <see cref="Name"/> is empty.</summary>
        public readonly struct Line
        {
            public readonly string Name;
            public readonly Color Color;
            public readonly string Text;
            public bool IsNotice => string.IsNullOrEmpty(Name);

            public Line(string name, Color color, string text)
            {
                Name = name;
                Color = color;
                Text = text;
            }
        }

        static readonly List<Line> lines = new();

        public static IReadOnlyList<Line> Lines => lines;

        public static event Action Changed;

        /// <summary>When (unscaled time) a player last said something, or the host last turned down a line of ours.</summary>
        public static float SaidAt { get; private set; } = float.NegativeInfinity;

        public static void Add(string name, Color color, string text)
        {
            lines.Add(new Line(name, color, text));
            if (!string.IsNullOrEmpty(name)) SaidAt = Time.unscaledTime;
            if (lines.Count > Kept) lines.RemoveAt(0);
            Changed?.Invoke();
        }

        public static void AddNotice(string text) => Add(null, new Color(0.75f, 0.77f, 0.84f), text);

        /// <summary>Why our own line was not sent; shown like one that was.</summary>
        public static void AddRefusal(Refusal refusal, float seconds)
        {
            SaidAt = Time.unscaledTime;
            AddNotice(Explain(refusal, seconds));
        }

        public static void Clear()
        {
            SaidAt = float.NegativeInfinity;
            if (lines.Count == 0) return;
            lines.Clear();
            Changed?.Invoke();
        }

        /// <summary>Strips control and invisible format characters (zero-width, direction overrides), squeezes spaces. Never truncates.</summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var clean = new StringBuilder(Math.Min(text.Length, MaxLength * 2));
            bool space = false;
            foreach (char c in text)
            {
                var kind = char.GetUnicodeCategory(c);
                if (char.IsWhiteSpace(c) || char.IsControl(c))
                {
                    space = clean.Length > 0;
                    continue;
                }
                if (kind == UnicodeCategory.Format) continue;
                if (space) clean.Append(' ');
                space = false;
                clean.Append(c);
            }
            return clean.ToString();
        }

        public enum Refusal : byte { None, TooLong, TooFast, Muted, Repeated }

        public static string Explain(Refusal refusal, float seconds) => refusal switch
        {
            Refusal.TooLong => Localization.Loc.T("chat.refused.long", ("a", MaxLength)),
            Refusal.TooFast => Localization.Loc.T("chat.refused.fast"),
            Refusal.Muted => Localization.Loc.T("chat.refused.muted", ("a", Mathf.CeilToInt(seconds))),
            Refusal.Repeated => Localization.Loc.T("chat.refused.repeat"),
            _ => string.Empty,
        };

        /// <summary>Host-side flood limits per player; the host relays every line, so a tampered client can't bypass it.</summary>
        public sealed class Guard
        {
            public const float MinGap = 0.7f;
            public const int Burst = 5;
            public const float BurstWindow = 10f;
            public const float MuteTime = 15f;
            public const int MaxRepeats = 2;

            readonly Queue<float> recent = new();
            float mutedUntil = float.NegativeInfinity;
            string lastText;
            int repeats;

            public float MutedFor(float now) => Mathf.Max(0f, mutedUntil - now);

            public Refusal Check(string text, float now)
            {
                if (text.Length > MaxLength) return Refusal.TooLong;
                if (now < mutedUntil) return Refusal.Muted;
                while (recent.Count > 0 && now - recent.Peek() > BurstWindow) recent.Dequeue();
                if (recent.Count > 0 && now - LastAt < MinGap) return Refusal.TooFast;
                if (recent.Count >= Burst)
                {
                    mutedUntil = now + MuteTime;
                    recent.Clear();
                    return Refusal.Muted;
                }
                bool same = string.Equals(text, lastText, StringComparison.OrdinalIgnoreCase);
                if (same && repeats >= MaxRepeats) return Refusal.Repeated;
                repeats = same ? repeats + 1 : 1;
                lastText = text;
                recent.Enqueue(now);
                LastAt = now;
                return Refusal.None;
            }

            float LastAt { get; set; } = float.NegativeInfinity;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lines.Clear();
            SaidAt = float.NegativeInfinity;
            Changed = null;
        }
    }
}
