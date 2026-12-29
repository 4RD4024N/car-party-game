namespace CarParty.Modes.Hud
{
    /// <summary>What a card is beside others: the one the fire key uses, the one kept for later, or something working on the car now.</summary>
    public enum HudSlotKind
    {
        Plain,
        Selected,
        Spare,
        Effect,
    }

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
        public HudSlotKind Kind;
        /// <summary>A second key on the same card (fire backwards); null: none.</summary>
        public string BackAction;
        public bool BackLit;
        /// <summary>A free place: outline and word, no icon.</summary>
        public bool Vacant;

        /// <summary>Use it now: the card blinks (the shield, with a rocket on its way).</summary>
        public bool Alert;

        /// <summary>0..1: how far the player is in throwing it away (the key held down).</summary>
        public float Discard;

        public static HudSlot Make(HudIcon icon, string action, string nameKey = null) =>
            new() { Icon = icon, Action = action, NameKey = nameKey, Count = -1 };
    }
}
