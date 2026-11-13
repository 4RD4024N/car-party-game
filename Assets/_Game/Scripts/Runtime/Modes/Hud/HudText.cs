using CarParty.Localization;
using CarParty.Players;

namespace CarParty.Modes.Hud
{
    /// <summary>
    /// A text on the HUD as data: a key of the language tables (UI_HUD_PLAN 11) and what fills it - up to two numbers
    /// (<c>{a}</c>, <c>{b}</c>) and a player (<c>{player}</c>). Never a sentence: every machine renders it in its own
    /// language. Empty (<see cref="IsEmpty"/>) shows nothing.
    /// </summary>
    public readonly struct HudText
    {
        public readonly string Key;
        public readonly float A, B;
        public readonly NetworkPlayer Player;

        public HudText(string key, float a = 0f, float b = 0f, NetworkPlayer player = null)
        {
            Key = key;
            A = a;
            B = b;
            Player = player;
        }

        public bool IsEmpty => string.IsNullOrEmpty(Key);

        /// <summary>The text in this machine's language.</summary>
        public string Render() => IsEmpty ? string.Empty
            : Loc.T(Key, ("a", A), ("b", B), ("player", Player ? Player.DisplayName : string.Empty));

        public override string ToString() => IsEmpty ? "(none)" : $"{Key}({A}, {B}{(Player ? ", " + Player.DisplayName : "")})";
    }
}
