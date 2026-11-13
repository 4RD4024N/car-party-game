using CarParty.Players;

namespace CarParty.Modes.Hud
{
    /// <summary>
    /// One row of the tower (zone A, UI_HUD_PLAN 5): a player, their place in the round by the round's own measure
    /// (not the match points) and the one value shown beside the name. Worked out on every machine from replicated
    /// state (<see cref="GameMode.HudRank"/>).
    /// </summary>
    public struct HudRankEntry
    {
        public NetworkPlayer Player;
        /// <summary>1 = first; a tie shares the place.</summary>
        public int Rank;
        public HudRankState State;
        public HudValueKind Kind;
        public float Value;
        /// <summary>The bar's full value (health 100, 15 s in the ring); 0: no bar.</summary>
        public float Max;
        /// <summary>-1: no team; 0 red (▲), 1 blue (●).</summary>
        public int Team;
        /// <summary>An icon on the row (the bomb, the crown, the flag carried, a power-up held).</summary>
        public HudIcon Badge;
        /// <summary>Instead of the value, a short word from the tables ("hud.state.finished"); null: the value.</summary>
        public string ValueKey;
        /// <summary>How far along the round's course, 0 (start) .. 1 (finish), for the progress strip; -1: no strip.</summary>
        public float Progress;

        /// <summary>A row for <paramref name="player"/>: no team, no progress. Start from this, not <c>new()</c>
        /// (whose zeros mean "red team" and "at the start").</summary>
        public static HudRankEntry For(NetworkPlayer player) => new() { Player = player, Team = -1, Progress = -1f };

        public override string ToString() =>
            $"{Rank}. {(Player ? Player.DisplayName : "?")} {State} {Kind} {Value}{(Max > 0f ? "/" + Max : "")}";
    }
}
