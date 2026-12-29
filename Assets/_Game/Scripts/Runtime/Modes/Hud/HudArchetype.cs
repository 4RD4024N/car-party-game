namespace CarParty.Modes.Hud
{
    /// <summary>What the gauge over the bottom middle tells: somebody else's arrest, the player's own, or work of its own (a bag being loaded)</summary>
    public enum HudGaugeLook { Theirs, Danger, Work }

    /// <summary>Which HUD layout a mode is drawn with; Legacy: the mode still hands the HUD text</summary>
    public enum HudArchetype
    {
        Legacy,
        Race,
        Elimination,
        Team,
        Asymmetric,
        Points,
        Special,
    }

    /// <summary>What a number on the HUD is, so every machine writes it in its own language and units.</summary>
    public enum HudValueKind
    {
        None,
        Count,
        Seconds,
        Metres,
        Percent,
        Health,
        /// <summary>Behind the leader, in metres ("+38 m"); the leader's is 0.</summary>
        GapMetres,
        /// <summary>Behind the leader, in seconds ("+1,2").</summary>
        GapSeconds,
        /// <summary>A lap's time ("1:02,34").</summary>
        LapTime,
        /// <summary>Slower than the best lap, to the hundredth ("+0,42").</summary>
        GapLap,
    }

    public enum HudRankState
    {
        Playing,
        Out,
        Finished,
        Watching,
    }

    public enum HudChipKind
    {
        Mutator,
        Event,
        Warning,
    }

    /// <summary>HUD icons: white pictures in UI/Resources/Icons (game-icons.net, CC BY 3.0), USS class hud-icon--name; add new ones at the end</summary>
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
        // the combat race's items (Tools/ui/make_item_icons.py draws them)
        Homing,
        Gun,
        Oil,
        Shockwave,
        Nitro,
        Emp,
        Teleport,
        Hook,
        Smoke,
        FakeBox,
        Jump,
        BoostThief,
        Mirror,
        Seen,
    }
}
