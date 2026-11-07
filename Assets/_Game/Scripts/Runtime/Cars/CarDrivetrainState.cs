using System;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Bounded owner feedback for the four chassis wheels (FL, FR, RL, RR).
    /// Presentation only: remote feedback never applies forces to a car.</summary>
    public struct CarDrivetrainState : INetworkSerializeByMemcpy, IEquatable<CarDrivetrainState>
    {
        public struct Tire : IEquatable<Tire>
        {
            short speed;
            byte slide, slip, rub, load, grounded;
            public static Tire Capture(CarController.Wheel wheel) => new()
            {
                speed = (short)Mathf.RoundToInt(Clean(wheel.rollingSpeed, -120f, 120f) * 100f),
                slide = Pack(wheel.slide, 255f), slip = Pack(wheel.combinedSlip, 10f),
                rub = Pack(wheel.slipSpeed, 5f), load = Pack(wheel.loadShare, 50f),
                grounded = (byte)(wheel.grounded ? 1 : 0)
            };
            public void Apply(CarController.Wheel wheel, float blend)
            {
                wheel.rollingSpeed = Mathf.Lerp(wheel.rollingSpeed, speed / 100f, blend);
                wheel.grounded = grounded != 0;
                wheel.slide = grounded != 0 ? Mathf.Lerp(wheel.slide, slide / 255f, blend) : 0f;
                wheel.combinedSlip = grounded != 0 ? Mathf.Lerp(wheel.combinedSlip, slip / 10f, blend) : 0f;
                wheel.slipSpeed = grounded != 0 ? Mathf.Lerp(wheel.slipSpeed, rub / 5f, blend) : 0f;
                wheel.loadShare = grounded != 0 ? load / 50f : 0f;
            }
            public bool Equals(Tire other) => speed == other.speed && slide == other.slide && slip == other.slip
                && rub == other.rub && load == other.load && grounded == other.grounded;
        }

        ushort rpm;
        byte load, drive, limiting;
        byte preload, kick;
        sbyte tail, gear;
        public LaunchFeedback Launch => new() { preload = preload / 255f, kick = kick / 255f, tail = tail / 127f };
        Tire fl, fr, rl, rr;
        public float Rpm => Mathf.Max(SimEngine.Idle, rpm / 10000f);
        public float Load => load / 255f;
        public float Drive => drive / 255f;
        public int Gear => gear == 0 ? 1 : gear;
        public bool Limiting => limiting != 0;
        public Tire Wheel(int index) => index switch { 0 => fl, 1 => fr, 2 => rl, 3 => rr, _ => default };
        public static CarDrivetrainState Capture(CarController car) => new()
        {
            preload = Pack(car.LaunchMotion.preload, 255f), kick = Pack(car.LaunchMotion.kick, 255f),
            tail = (sbyte)Mathf.RoundToInt(Clean(car.LaunchMotion.tail, -1f, 1f) * 127f),
            rpm = (ushort)Mathf.RoundToInt(Clean(car.EngineRpm, SimEngine.Idle, 1f) * 10000f),
            load = Pack(car.EngineLoad, 255f), drive = Pack(car.Gearbox.DriveFactor, 255f),
            gear = (sbyte)car.Gearbox.Gear, limiting = (byte)(car.EngineLimiting ? 1 : 0),
            fl = CaptureWheel(car, 0), fr = CaptureWheel(car, 1), rl = CaptureWheel(car, 2), rr = CaptureWheel(car, 3)
        };
        static Tire CaptureWheel(CarController car, int index) => index < car.Wheels.Count ? Tire.Capture(car.Wheels[index]) : default;
        static float Clean(float value, float min, float max) => float.IsFinite(value) ? Mathf.Clamp(value, min, max) : min;
        static byte Pack(float value, float scale) => (byte)Mathf.RoundToInt(Clean(value * scale, 0f, 255f));
        public bool Equals(CarDrivetrainState other) => rpm == other.rpm && load == other.load && drive == other.drive
            && preload == other.preload && kick == other.kick && tail == other.tail
            && gear == other.gear && limiting == other.limiting && fl.Equals(other.fl) && fr.Equals(other.fr)
            && rl.Equals(other.rl) && rr.Equals(other.rr);
        public override bool Equals(object obj) => obj is CarDrivetrainState other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(rpm, load, drive, gear, limiting);
    }
}
