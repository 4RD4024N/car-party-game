using UnityEngine;

namespace CarParty.Modes.Hud
{
    public enum HudSignLook
    {
        /// <summary>Something of the player's own filling up (a bag, a bay, a task).</summary>
        Work,
        /// <summary>Running out or against the player: red, beating faster the fuller it is.</summary>
        Danger,
        /// <summary>The other side's.</summary>
        Theirs,
        /// <summary>About to be seen: warm, red once it is full.</summary>
        Seen,
        /// <summary>A fuse: what is left of it, a spark at its end, red at the last.</summary>
        Fuse,
    }

    /// <summary>
    /// A ring that fills (or runs out) where something is being done: beside the player's own car, or over a place or another car
    /// (docs/HUD_SIMPLIFY.md). It must tell no more than the player already knows: never where somebody hides.
    /// </summary>
    public struct HudSign
    {
        public HudIcon Icon;
        public HudSignLook Look;
        /// <summary>0..1</summary>
        public float Share;
        /// <summary>By the player's own car, whatever the camera; else over <see cref="Position"/>, gone when that is off the screen.</summary>
        public bool Own;
        public Vector3 Position;
        /// <summary>Metres: a bare ring this wide round the thing itself (the bomb); 0: a ring with its picture inside.</summary>
        public float Around;
        /// <summary>A few words beside it while it is new to the player (<see cref="HudTeach"/>); null: none.</summary>
        public string Words;
    }

    /// <summary>A speed to hit: the bar, the stretch that does it and the best of that (all km/h).</summary>
    public struct HudAim
    {
        public float Speed, Low, High, From, To, Best;
    }
}
