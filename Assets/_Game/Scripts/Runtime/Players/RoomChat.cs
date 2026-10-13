using System;
using System.Collections.Generic;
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

        public readonly struct Line
        {
            public readonly string Name;
            public readonly Color Color;
            public readonly string Text;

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

        public static void Clear()
        {
            if (lines.Count == 0) return;
            lines.Clear();
            Changed?.Invoke();
        }

        /// <summary>A line as it may be sent: one line, trimmed, no longer than <see cref="MaxLength"/>.</summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            text = text.Replace('\n', ' ').Replace('\r', ' ').Trim();
            return text.Length > MaxLength ? text.Substring(0, MaxLength) : text;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lines.Clear();
            Changed = null;
        }
    }
}
