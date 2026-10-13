using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>
    /// The room's chat on this machine: the lines said since joining (sent through <see cref="NetworkPlayer.SendChat"/>).
    /// Kept in memory only and cleared when this machine leaves the room - or the room closes - so nothing said in a
    /// room outlives it.
    /// </summary>
    public static class RoomChat
    {
        public const int MaxLength = 120;
        const int Kept = 60;

        /// <summary>A line said, or (no <see cref="Name"/>) a notice to this player only, such as being told to slow down.</summary>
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

        /// <summary>A line arrived (or the chat was cleared).</summary>
        public static event Action Changed;

        public static void Add(string name, Color color, string text)
        {
            lines.Add(new Line(name, color, text));
            if (lines.Count > Kept) lines.RemoveAt(0);
            Changed?.Invoke();
        }

        /// <summary>A notice only this player sees (from the host's <see cref="Guard"/>).</summary>
        public static void AddNotice(string text) => Add(null, new Color(0.75f, 0.77f, 0.84f), text);

        public static void Clear()
        {
            if (lines.Count == 0) return;
            lines.Clear();
            Changed?.Invoke();
        }

        /// <summary>
        /// A line as it may be sent: one line, without control or invisible formatting characters (zero-width spaces,
        /// direction overrides), runs of spaces squeezed, trimmed. Not cut: the host turns down what is too long.
        /// </summary>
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

        /// <summary>Why the host turned a line down.</summary>
        public enum Refusal : byte { None, TooLong, TooFast, Muted, Repeated }

        /// <summary>The notice for a refused line.</summary>
        public static string Explain(Refusal refusal, float seconds) => refusal switch
        {
            Refusal.TooLong => $"Mesaj en fazla {MaxLength} karakter olabilir.",
            Refusal.TooFast => "Biraz yavaş: mesajlar arasında kısa bir ara ver.",
            Refusal.Muted => $"Çok hızlı yazdın, {Mathf.CeilToInt(seconds)} sn sonra tekrar yazabilirsin.",
            Refusal.Repeated => "Aynı mesajı üst üste gönderemezsin.",
            _ => string.Empty,
        };

        /// <summary>
        /// The host's limits on one player's chat, so nobody can flood the room: a short gap between lines, at most a few
        /// lines in a stretch (more and the player is muted for a while), no line repeated over and over, nothing over
        /// <see cref="MaxLength"/>. The host is the only one who relays lines, so a tampered client cannot get round it.
        /// </summary>
        public sealed class Guard
        {
            public const float MinGap = 0.7f;              // seconds between two lines
            public const int Burst = 5;                    // lines allowed within...
            public const float BurstWindow = 10f;          // ...this many seconds
            public const float MuteTime = 15f;             // silence for going over it
            public const int MaxRepeats = 2;               // the same line, at most this many times in a row

            readonly Queue<float> recent = new();
            float mutedUntil = float.NegativeInfinity;
            string lastText;
            int repeats;

            /// <summary>Seconds left muted at <paramref name="now"/> (for the notice).</summary>
            public float MutedFor(float now) => Mathf.Max(0f, mutedUntil - now);

            /// <summary>Whether <paramref name="text"/> (already cleaned) may go out at <paramref name="now"/>.</summary>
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
            Changed = null;
        }
    }
}
