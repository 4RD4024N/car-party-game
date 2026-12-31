using CarParty.Cars;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>What one tyre on the ground leaves this frame: a mark, smoke, both or nothing, and how much.</summary>
    public struct TyreTrace
    {
        /// <summary>Sideways speed (m/s) of the car from which its rear tyres smoke and mark in the drift setup.</summary>
        public const float SlideThreshold = 4f;

        /// <summary>It leaves a mark; it may smoke (and throw loose ground).</summary>
        public bool marking, rubbing;
        /// <summary>0..1: how dark the mark is, how thick the smoke.</summary>
        public float strength, intensity;
        /// <summary>m/s it rubs the road.</summary>
        public float rub;

        /// <summary>On the road a tyre goes by its own rubbing (TyreHeat). In the drift setup, and where a car's tyres are not known, the rear ones trace
        /// whenever the car slides sideways; a drift car's rear tyres go by their own rubbing as well, or a wheel spun at a walk would leave nothing.</summary>
        /// <param name="hard">Hard ground: rubber has to slide to mark it and get hot to smoke; loose ground flies at the least slip.</param>
        public static TyreTrace Of(CarController.Wheel wheel, bool known, bool drift, bool hard, float sideways, bool handbraking)
        {
            var trace = new TyreTrace();
            if (!wheel.grounded) return trace;
            if (known && (!drift || !wheel.steers))
            {
                bool loose = !hard && wheel.slide > .12f && wheel.slipSpeed > .5f;
                trace.marking = hard ? wheel.rub > TyreHeat.MarkFrom : loose;
                trace.rubbing = hard ? wheel.rub > TyreHeat.SmokeRub : loose;
                float slide = Mathf.InverseLerp(.12f, 1f, wheel.slide);
                trace.strength = hard ? TyreHeat.Mark(wheel.rub) : slide;
                trace.intensity = hard ? TyreHeat.Smoke(wheel.heat, wheel.rub) : slide;
                trace.rub = wheel.slipSpeed;
            }
            if ((!known || drift) && !wheel.steers && (sideways > SlideThreshold || handbraking))
            {
                trace.marking = trace.rubbing = true;
                trace.strength = Mathf.Max(trace.strength, Mathf.InverseLerp(SlideThreshold, 14f, sideways), handbraking ? .5f : 0f);
                trace.intensity = 1f;
                trace.rub = Mathf.Max(trace.rub, sideways);
            }
            return trace;
        }
    }
}
