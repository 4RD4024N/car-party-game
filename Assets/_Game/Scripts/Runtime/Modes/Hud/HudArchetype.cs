namespace CarParty.Modes.Hud
{
    /// <summary>
    /// Which HUD layout a mode is drawn with (UI_HUD_PLAN 6): what the tower, the header and the personal plate show
    /// by default. <see cref="Legacy"/>: the mode still hands the HUD text (Status / DescribeForPlayer), drawn as before.
    /// </summary>
    public enum HudArchetype
    {
        Legacy,
        /// <summary>R: position + gap, the progress strip.</summary>
        Race,
        /// <summary>E: standing / out, "N LEFT".</summary>
        Elimination,
        /// <summary>T: players grouped by team, the two team scores up top.</summary>
        Team,
        /// <summary>A: own side only, the other side as a count; names hidden.</summary>
        Asymmetric,
        /// <summary>P: points / time / %, gain pop-ups.</summary>
        Points,
        /// <summary>Ö: the mode draws its own middle (the dyno).</summary>
        Special,
    }

    /// <summary>What a number on the HUD is, so every machine writes it in its own language and units.</summary>
    public enum HudValueKind
    {
        None,
        /// <summary>A plain count (points, gates, cars).</summary>
        Count,
        Seconds,
        Metres,
        /// <summary>0..100.</summary>
        Percent,
        /// <summary>Hit points out of <see cref="HudRankEntry.Max"/>.</summary>
        Health,
        /// <summary>Behind the leader, in metres ("+38 m"); the leader's is 0.</summary>
        GapMetres,
        /// <summary>Behind the leader, in seconds ("+1,2").</summary>
        GapSeconds,
    }

    /// <summary>Where a player stands in the round.</summary>
    public enum HudRankState
    {
        Playing,
        /// <summary>Out of the round (knocked off, caught): dimmed, struck through, at the bottom.</summary>
        Out,
        /// <summary>Done (crossed the line, got out of the maze).</summary>
        Finished,
        /// <summary>Not in this round (joined since, watching).</summary>
        Watching,
    }

    /// <summary>The kind of chip under the header (UI_HUD_PLAN 3.3): its colour.</summary>
    public enum HudChipKind
    {
        /// <summary>Yellow: the round's twist.</summary>
        Mutator,
        /// <summary>Teal: something happened or is on (second ball, 2X zone).</summary>
        Event,
        /// <summary>Red: danger (sudden death, the ring collapses).</summary>
        Warning,
    }

    /// <summary>
    /// The icons the HUD draws: one white picture each in <c>UI/Resources/Icons/</c> (game-icons.net, CC BY 3.0 - see
    /// CREDITS.txt there), shown through the USS class <c>hud-icon--&lt;name in lower case&gt;</c>. A mode needing a new
    /// one adds it at the end, with its picture and its USS line.
    /// </summary>
    public enum HudIcon
    {
        None,
        Gate,
        Lap,
        Flag,
        Finish,
        Bomb,
        Crown,
        Ball,
        Health,
        Repair,
        Clock,
        Car,
        Skull,
        Shield,
        Rocket,
        Mine,
        Boost,
        PowerUp,
        Paint,
        Parking,
        Money,
        Police,
        Eye,
        Noise,
        Headlight,
        Wall,
        Trail,
        Ring,
        Star,
        Combo,
        Heat,
        Gear,
        Number,
        Arrow,
        Handcuffs,
        Explosion,
        Trophy,
        Ghost,
        TrafficLight,
        Speed,
    }
}
