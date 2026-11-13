namespace CarParty.Impact
{
    /// <summary>
    /// What a car hit is made of (docs/IMPACT_PLAN.md section 4): picks the sound, the particles, how much the body
    /// dents and the colour of the scrape. Sent over the network as one byte: keep the values, add new ones at the end.
    /// </summary>
    public enum ImpactSurface : byte
    {
        /// <summary>Another car: a player's, a traffic car, a parked one.</summary>
        MetalCar = 0,
        /// <summary>Guardrail, container, pole, gate.</summary>
        MetalBarrier = 1,
        /// <summary>Wall, building, rock, kerb. The fallback when nothing else is known.</summary>
        Concrete = 2,
        /// <summary>Crate, fence, pallet, sign.</summary>
        Wood = 3,
        /// <summary>Cone, bollard, barrel.</summary>
        Plastic = 4,
        /// <summary>Tyre wall, bumper, ball.</summary>
        Rubber = 5,
        /// <summary>Hay bale, bush, tarp, cactus.</summary>
        Soft = 6,
        /// <summary>Shop window, greenhouse.</summary>
        Glass = 7,
    }

    /// <summary>What kind of thing the car hit (not what it is made of).</summary>
    public enum ImpactOther : byte
    {
        /// <summary>Something that does not move: a wall, a building, a kinematic mode part.</summary>
        World = 0,
        /// <summary>A loose body that gets pushed: cone, crate, ball.</summary>
        Prop = 1,
        /// <summary>A player's (or bot's) car.</summary>
        Car = 2,
        /// <summary>Not a collision: a weapon or mode hit replayed as one (PlayHitEverywhere).</summary>
        Weapon = 3,
    }

    /// <summary>Which side of the car took the hit, in the car's own frame.</summary>
    public enum ImpactZone : byte
    {
        Front = 0,
        Rear = 1,
        Left = 2,
        Right = 3,
        Roof = 4,
        Under = 5,
    }
}
