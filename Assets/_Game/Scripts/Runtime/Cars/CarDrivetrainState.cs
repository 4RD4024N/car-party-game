using System;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Bounded owner feedback for the four chassis wheels (FL, FR, RL, RR); presentation only, never forces on a remote car.
    /// Sent 20 times a second per car, so only what is there goes: a launch's motion while it launches, a tyre's slip while it slips. Nothing is rounded for it.</summary>
    public struct CarDrivetrainState : INetworkSerializable, IEquatable<CarDrivetrainState>
    {
        public struct Tire : IEquatable<Tire>
        {
            short speed;
            byte slide, slip, rub, load, grounded;
            public static Tire Capture(CarController.Wheel wheel) => new()
            {
                speed = (short)Mathf.RoundToInt(Clean(wheel.rollingSpeed, -120f, 120f) * 100f),
                // off the ground a tyre has none of these (Apply)
                slide = wheel.grounded ? Pack(wheel.slide, 255f) : (byte)0, slip = wheel.grounded ? Pack(wheel.combinedSlip, 10f) : (byte)0,
                rub = wheel.grounded ? Pack(wheel.slipSpeed, 5f) : (byte)0, load = wheel.grounded ? Pack(wheel.loadShare, 50f) : (byte)0,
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
            internal readonly bool OnGround => grounded != 0;
            internal readonly bool Slips => slide != 0 || slip != 0 || rub != 0;
            internal void Serialize<T>(BufferSerializer<T> serializer, bool onGround, bool slips) where T : IReaderWriter
            {
                serializer.SerializeValue(ref speed);
                grounded = (byte)(onGround ? 1 : 0);
                if (onGround) serializer.SerializeValue(ref load);
                if (!slips) return;
                serializer.SerializeValue(ref slide);
                serializer.SerializeValue(ref slip);
                serializer.SerializeValue(ref rub);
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
        // bits: 0-3 wheels on the ground, 4-7 wheels slipping, 8 a launch's motion, 9 on the limiter
        const int SlipBit = 4, LaunchBit = 1 << 8, LimitBit = 1 << 9;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            ushort bits = 0;
            if (serializer.IsWriter)
            {
                for (int i = 0; i < 4; i++)
                {
                    var tire = Wheel(i);
                    if (tire.OnGround) bits |= (ushort)(1 << i);
                    if (tire.Slips) bits |= (ushort)(1 << (SlipBit + i));
                }
                if (preload != 0 || kick != 0 || tail != 0) bits |= LaunchBit;
                if (limiting != 0) bits |= LimitBit;
            }
            else this = default; // what is not sent is nothing
            serializer.SerializeValue(ref bits);
            serializer.SerializeValue(ref rpm);
            serializer.SerializeValue(ref load);
            serializer.SerializeValue(ref drive);
            serializer.SerializeValue(ref gear);
            limiting = (byte)((bits & LimitBit) != 0 ? 1 : 0);
            if ((bits & LaunchBit) != 0)
            {
                serializer.SerializeValue(ref preload);
                serializer.SerializeValue(ref kick);
                serializer.SerializeValue(ref tail);
            }
            fl.Serialize(serializer, (bits & 1) != 0, (bits & 1 << SlipBit) != 0);
            fr.Serialize(serializer, (bits & 2) != 0, (bits & 2 << SlipBit) != 0);
            rl.Serialize(serializer, (bits & 4) != 0, (bits & 4 << SlipBit) != 0);
            rr.Serialize(serializer, (bits & 8) != 0, (bits & 8 << SlipBit) != 0);
        }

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
