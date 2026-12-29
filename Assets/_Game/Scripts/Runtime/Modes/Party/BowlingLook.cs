using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Car bowling's models (Resources/BowlingLook, made by BowlingKit from ArtSource/Bowling/bowling.py): the pieces of a lane, the pins, what stands round the alley.</summary>
    public class BowlingLook : PieceLook
    {
        static BowlingLook loaded;
        public static BowlingLook Instance => loaded ? loaded : loaded = Resources.Load<BowlingLook>("BowlingLook");
    }
}
