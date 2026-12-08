namespace CarParty.Modes.Hud
{
    /// <summary>An item or ability: icon, the input action that uses it (an action id), how many are left and its cooldown</summary>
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
        public bool Lit;
        /// <summary>Direction for an item with a forward and a back slot: 1 forward, -1 back, 0 not said</summary>
        public int Aim;
        /// <summary>The item's own colour on its card; clear (the default): the HUD's yellow.</summary>
        public UnityEngine.Color Tint;
        /// <summary>Held in reserve, not the one in hand: drawn smaller.</summary>
        public bool Spare;

        public static HudSlot Make(HudIcon icon, string action, string nameKey = null) =>
            new() { Icon = icon, Action = action, NameKey = nameKey, Count = -1 };
    }
}
