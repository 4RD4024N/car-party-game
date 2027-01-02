using CarParty.Players;

namespace CarParty.Modes.Hud
{
    /// <summary>One row of the tower: a player, their place by the round's own measure (not match points) and the value shown beside the name</summary>
    public struct HudRankEntry
    {
        public NetworkPlayer Player;
        /// <summary>1 = first; a tie shares the place.</summary>
        public int Rank;
        public HudRankState State;
        public HudValueKind Kind;
        public float Value;
        /// <summary>The gap to the car right ahead, where the mode measures it itself; None: taken from the two cars' gaps to the leader.</summary>
        public HudValueKind AheadKind;
        public float Ahead;
        /// <summary>The bar's full value (health 100, 15 s in the ring); 0: no bar.</summary>
        public float Max;
        /// <summary>-1: no team; 0 red (▲), 1 blue (●).</summary>
        public int Team;
        public HudIcon Badge;
        /// <summary>Instead of the value, a short word from the tables ("hud.state.finished"); null: the value.</summary>
        public string ValueKey;
        /// <summary>How far along the round's course, 0 (start) .. 1 (finish), for the progress strip; -1: no strip.</summary>
        public float Progress;

        /// <summary>A row for the player: no team, no progress; start from this, not new() (zeros mean red team, at the start)</summary>
        public static HudRankEntry For(NetworkPlayer player) => new() { Player = player, Team = -1, Progress = -1f };

        public override string ToString() =>
            $"{Rank}. {(Player ? Player.DisplayName : "?")} {State} {Kind} {Value}{(Max > 0f ? "/" + Max : "")}";
    }
}
