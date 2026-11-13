namespace CarParty.Impact
{
    /// <summary>
    /// How big a hit is, by its equivalent speed (docs/IMPACT_PLAN.md section 3). Every reaction - sound layers,
    /// particles, dent, shake, rumble - scales with the tier, never with the raw speed alone.
    /// </summary>
    public enum ImpactTier : byte
    {
        /// <summary>Below 4 m/s: the material's light sound, a scrape at most. No sparks, no dent, no shake.</summary>
        Touch = 0,
        /// <summary>4-9 m/s: the material's sound with a light body thump, its particles, a shallow dent.</summary>
        Hit = 1,
        /// <summary>9-16 m/s: panels and crumple, paint flakes, a flash, a deep dent, camera shake.</summary>
        Smash = 2,
        /// <summary>16 m/s and up: glass, debris, the deepest dent, a strong shake.</summary>
        Wreck = 3,
    }
}
