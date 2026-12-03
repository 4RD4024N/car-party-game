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
        /// <summary>Drive with the exhaust shut (quiet, held to 40 km/h) where the mode allows it.</summary>
        public bool Muffle;
        /// <summary>Slide through the bends: kick the rear out with the handbrake, hold it on the throttle (the drift king).</summary>
        public bool Drift;
        /// <summary>Steer round the cars in the way instead of into them (racing, parking, the red light).</summary>
        public bool AvoidCars;
        /// <summary>Stop right on <see cref="Target"/> (one small cell): with speed 0 the bot eases in and drops its idle weave.</summary>
        public bool Precise;

        public static BotGoal None => default;

        public static BotGoal DriveTo(Vector3 target, float speed, bool boost = false, bool muffle = false) =>
            new() { Active = true, Target = target, Speed = speed, Boost = boost, Muffle = muffle };

        public BotGoal Drifting()
        {
            var goal = this;
            goal.Drift = true;
            return goal;
        }

        public BotGoal Precisely()
        {
            var goal = this;
            goal.Precise = true;
            return goal;
        }

        public BotGoal AvoidingCars()
        {
            var goal = this;
            goal.AvoidCars = true;
            return goal;
        }
    }
}
