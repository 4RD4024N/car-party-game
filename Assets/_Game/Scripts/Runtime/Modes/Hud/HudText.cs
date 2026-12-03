using CarParty.Localization;
using CarParty.Players;

namespace CarParty.Modes.Hud
{
    /// <summary>A text on the HUD as data: a language-table key plus up to two numbers and a player; never a sentence</summary>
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

        public string Render() => IsEmpty ? string.Empty
            : Loc.T(Key, ("a", A), ("b", B), ("player", Player ? Player.DisplayName : string.Empty));

        public override string ToString() => IsEmpty ? "(none)" : $"{Key}({A}, {B}{(Player ? ", " + Player.DisplayName : "")})";
    }
}
