using System.Collections.Generic;

namespace CarParty.Modes.Hud
{
    /// <summary>A counter in the header's goal line: an icon and a number, maybe out of a total ("LAP 1/2").</summary>
    public struct HudCounter
    {
        public HudIcon Icon;
        /// <summary>The text around the numbers: <c>{a}</c> is <see cref="Value"/>, <c>{b}</c> <see cref="Max"/>.</summary>
        public string Key;
        public float Value;
        /// <summary>0: no total.</summary>
        public float Max;
        /// <summary>-1 for everyone's; a team's own (▲ 1 - 0 ●).</summary>
        public int Team;

        public HudText Text => new(Key, Value, Max);
    }

    /// <summary>A chip under the header: a twist, an event, a warning; with seconds left, or -1.</summary>
    public struct HudChip
    {
        public HudChipKind Kind;
        public string Key;
        public float Seconds;

        public HudChip(HudChipKind kind, string key, float seconds = -1f)
        {
            Kind = kind;
            Key = key;
            Seconds = seconds;
        }
    }

    /// <summary>
    /// The header's goal line (zone B, under the mode's name and the clock): counters and chips, no sentence. The
    /// clock itself is the GameManager's and is never repeated here. Filled on every machine by
    /// <see cref="GameMode.HudObjective"/>; the HUD clears it before asking.
    /// </summary>
    public sealed class HudObjective
    {
        public readonly List<HudCounter> Counters = new();
        public readonly List<HudChip> Chips = new();
        /// <summary>The map's name, shown the first seconds of the round (a key: "map.Map_Race_GrandPrix"); null: none.</summary>
        public string MapKey;
        /// <summary>A bar under the header, 0..1 (the bomb's fuse); -1: none.</summary>
        public float Fuse = -1f;

        public void Clear()
        {
            Counters.Clear();
            Chips.Clear();
            MapKey = null;
            Fuse = -1f;
        }
    }
}
