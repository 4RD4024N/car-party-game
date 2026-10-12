using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>What a mode wants a bot to do this moment: drive to <see cref="Target"/> at about <see cref="Speed"/>.</summary>
    public struct BotGoal
    {
        public bool Active;
        public Vector3 Target;
        /// <summary>Speed to arrive with (m/s); 0 stops there, a high one rams through.</summary>
        public float Speed;
        public bool Boost;

        public static BotGoal None => default;

        public static BotGoal DriveTo(Vector3 target, float speed, bool boost = false) =>
            new() { Active = true, Target = target, Speed = speed, Boost = boost };
    }
}
