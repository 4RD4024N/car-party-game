using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A road the lava chases the cars up, as the rules see it: places on it are metres along and metres out from its middle.
    /// It climbs <see cref="Grade"/> all the way, so how far a car is and how high it is are the same thing to the lava.</summary>
    public abstract class LavaRoute
    {
        public const float Grade = LavaClimbPath.Grade;

        public abstract LavaClimbPath.Spot At(float s);

        /// <summary>From the middle of the road to its edge.</summary>
        public abstract float HalfWidth(float s);

        /// <summary>0 on wide road, 1 where it is one car wide.</summary>
        public abstract float Slim(float s);

        /// <summary>How far along the road a place (from the map's middle) is, and how far out from its middle.</summary>
        public abstract float Along(Vector3 place, out float outBy);

        /// <summary>Metres to the next corner (0 in one), and its radius.</summary>
        public abstract float ToCorner(float s, out float radius);

        /// <summary>Things may come down here, and lie here.</summary>
        public abstract bool MayLand(float s);

        /// <summary>The nearest lane to this one that has road under it and nothing built in it.</summary>
        public virtual float Lane(float s, float outBy) => outBy;

        /// <summary>A car this far over the road (m, less than nothing: under it) is past saving.</summary>
        public virtual bool Lost(float s, float outBy, float over) => false;
    }

    /// <summary>The volcano's road (<see cref="LavaClimbPath"/>) as a route.</summary>
    public sealed class LavaClimbRoute : LavaRoute
    {
        static LavaClimbRoute last;
        readonly int seed;

        LavaClimbRoute(int seed) => this.seed = seed;

        public static LavaClimbRoute For(int seed) => last != null && last.seed == seed ? last : last = new LavaClimbRoute(seed);

        public override LavaClimbPath.Spot At(float s) => LavaClimbPath.At(s);
        public override float HalfWidth(float s) => LavaClimbPath.HalfWidth(seed, s);
        public override float Slim(float s) => LavaClimbPath.Slim(seed, s);
        public override float Along(Vector3 place, out float outBy) => LavaClimbPath.Along(place, out outBy);
        public override float ToCorner(float s, out float radius) => LavaClimbPath.ToCorner(s, out radius);
        public override bool MayLand(float s) => !LavaClimbPath.UnderArch(seed, s);
    }
}
