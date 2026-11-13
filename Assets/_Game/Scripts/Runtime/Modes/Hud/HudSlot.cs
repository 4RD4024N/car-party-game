namespace CarParty.Modes.Hud
{
    /// <summary>
    /// An item or ability in zone F: its icon, the input action that uses it (an action id, drawn as the key or the
    /// pad's glyph: "Fire", "FireBack", "Horn"), how many are left and its cooldown. No slot, no plate.
    /// </summary>
    public struct HudSlot
    {
        public HudIcon Icon;
        /// <summary>The item's name in the tables ("item.rocket"); null: the icon alone.</summary>
        public string NameKey;
        public string Action;
        /// <summary>-1: not counted.</summary>
        public int Count;
        /// <summary>0..1 of the cooldown still to go (0: ready).</summary>
        public float Cooldown;
        /// <summary>Usable right now (a target in range, say): lit.</summary>
        public bool Lit;

        public static HudSlot Make(HudIcon icon, string action, string nameKey = null) =>
            new() { Icon = icon, Action = action, NameKey = nameKey, Count = -1 };
    }
}
