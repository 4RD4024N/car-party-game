using System;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// What sets one car's road handling apart from another's, on top of the planted setup all of them share
    /// (<see cref="SimCarProfile.Plant"/>). Not for the drift setups and football. 1 (0 for the last three): as the setup has it.
    /// </summary>
    [Serializable]
    public class RoadCharacter
    {
        [Tooltip("Grip of all four tyres: how fast it goes through a bend, and how short it stops.")]
        public float grip = 1f;
        [Tooltip("Front tyres on their own: below 1 the nose runs wide first.")]
        public float front = 1f;
        [Tooltip("Rear tyres on their own: below 1 the tail steps out first.")]
        public float rear = 1f;
        [Tooltip("How tight a bend the held steering asks for. Above what the front tyres hold, they scrub and the nose pushes on.")]
        public float turn = 1f;
        [Tooltip("The help that swings the nose in: below 1 the tyres have to do it, and the car's weight is felt.")]
        public float help = 1f;
        [Tooltip("The help that stops a slide: below 1 the driver catches it.")]
        public float hold = 1f;
        [Tooltip("How quickly the steering answers.")]
        public float quick = 1f;
        [Tooltip("Slip angle at which the tyres give all they have: above 1 they let go late and softly, below 1 soon and at once.")]
        public float edge = 1f;
        [Tooltip("How much the weight goes over: lean in bends, dive on the brake.")]
        public float weight = 1f;
        [Tooltip("Service brake.")]
        public float brake = 1f;
        [Tooltip("Grip that comes with speed, as this much downforce area (m²) would give, without pressing the car onto its springs: at 2 about a tenth more at 110 km/h, a quarter at 170.")]
        public float aero;
        [Tooltip("Share of the front grip the gas takes in a bend: the nose runs wide on the power, and comes back when it is let go.")]
        public float gasPush;
        [Tooltip("Share of the rear grip lost in a bend when the gas is let go or the brake is on: the tail comes round and helps it turn.")]
        public float liftSlide;
    }
}
