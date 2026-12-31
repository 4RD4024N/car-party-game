using System;
using UnityEngine;

namespace CarParty.Cars
{
    public partial class CarModelLibrary
    {
        /// <summary>One more car, outside the list: no count, draw or step meets it. The highest index a look can send.</summary>
        public const int Extra = byte.MaxValue;

        const string ExtraModel = "mitsubishi-l300";

        [NonSerialized] Entry extra, extraFrom;

        Entry ExtraEntry
        {
            get
            {
                // the list is made anew in the editor
                if (extra != null && Array.IndexOf(models, extraFrom) >= 0) return extra;
                extraFrom = Array.Find(models, m => m.model && m.model.name == ExtraModel);
                extra = extraFrom?.With(ExtraTuning());
                return extra;
            }
        }

        /// <summary>An index this library has an entry for.</summary>
        public int Clamp(int index) => index == Extra && ExtraEntry != null ? Extra : Mathf.Clamp(index, 0, models.Length - 1);

        static CarTuning ExtraTuning() => new()
        {
            launchPull = 1.05f, driveGrip = 1.9f, dragScale = 1.2f,
            massScale = 1.48f, powerScale = 5.5f, gripScale = 1.8f, steerScale = 1.7f,
            suspensionScale = 1.3f, centerOfMassOffset = -0.12f, frontDriveShare = 0.45f, topSpeedScale = 1.7f,
            boostScale = 1.1f, handbrakeScale = 1.2f, downforceScale = 3f, gearCount = 6, shiftTime = 0.1f,
            antiRollScale = 1.6f, bodyRollPerG = 1.6f, bodyPitchPerG = 0.9f,
            engineSound = EngineSound.Diesel, turbo = true, turboVoice = TurboVoice.BigSingle, idlePitch = 0.7f, maxPitch = 2f, engineVolume = 1.1f,
            engineRecording = "diesel",
            turnHelp = 1.15f, turnRate = 1.1f, steerQuickness = 1.15f, throttleSlide = 0.3f, rearTyres = 1.08f,
            suspensionBounce = 1.2f, brakeScale = 2f, liftBrake = 1.2f, tyreSlack = 0.95f,
        };
    }
}
