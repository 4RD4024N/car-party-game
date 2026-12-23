using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Cameras.Studio
{
    /// <summary>One physics step of a filmed drive: where the car was and what its wheels, engine and driver were doing.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct StageSample
    {
        public float Time;
        public Vector3 Position, Velocity;
        public Quaternion Rotation;
        public CarInputState Input;
        public byte Boosting;
        public CarDrivetrainState Drivetrain;
    }

    /// <summary>A drive recorded on the stage, played again by any car (<see cref="StageActor"/>). Times start at 0.</summary>
    public sealed class StageTake
    {
        /// <summary>Ten minutes of physics steps.</summary>
        public const int MaxSamples = 30000;
        public const int MinSamples = 10;

        public readonly StageSample[] Samples;
        /// <summary>How high the recorded car's origin rides over the road; another model is lifted by the difference.</summary>
        public readonly float RideHeight;
        public readonly CarHandling Handling;

        public float Duration => Samples[^1].Time;

        public StageTake(StageSample[] samples, float rideHeight, CarHandling handling)
        {
            if (samples == null || samples.Length < 2) throw new ArgumentException("a take needs two samples", nameof(samples));
            Samples = samples;
            RideHeight = rideHeight;
            Handling = handling;
        }

        /// <summary>The drive at a time: position, speed and turn between the two nearest steps, the rest as the earlier one had it.</summary>
        public StageSample At(float time)
        {
            if (time <= Samples[0].Time) return Samples[0];
            if (time >= Duration) return Samples[^1];
            int lo = 0, hi = Samples.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (Samples[mid].Time <= time) lo = mid;
                else hi = mid;
            }
            var a = Samples[lo];
            var b = Samples[hi];
            // a respawn in the middle of the drive is a jump, not a flight across the map
            if ((b.Position - a.Position).sqrMagnitude > JumpDistance * JumpDistance) return a;
            float k = Mathf.InverseLerp(a.Time, b.Time, time);
            a.Time = time;
            a.Position = Vector3.Lerp(a.Position, b.Position, k);
            a.Velocity = Vector3.Lerp(a.Velocity, b.Velocity, k);
            a.Rotation = Quaternion.Slerp(a.Rotation, b.Rotation, k);
            return a;
        }

        public const float JumpDistance = 10f;

        internal void Write(BinaryWriter w)
        {
            w.Write(RideHeight);
            w.Write((byte)Handling);
            w.Write(Samples.Length);
            w.Write(MemoryMarshal.AsBytes<StageSample>(Samples));
        }

        internal static StageTake Read(BinaryReader r)
        {
            float ride = r.ReadSingle();
            var handling = (CarHandling)r.ReadByte();
            int count = r.ReadInt32();
            if (!float.IsFinite(ride) || !Enum.IsDefined(typeof(CarHandling), handling) || count < 2 || count > MaxSamples)
                throw new InvalidDataException("stage take");
            var samples = new StageSample[count];
            var bytes = MemoryMarshal.AsBytes<StageSample>(samples);
            while (bytes.Length > 0)
            {
                int read = r.Read(bytes);
                if (read <= 0) throw new EndOfStreamException();
                bytes = bytes[read..];
            }
            float last = -1f;
            foreach (var s in samples)
            {
                float turn = s.Rotation.x * s.Rotation.x + s.Rotation.y * s.Rotation.y + s.Rotation.z * s.Rotation.z + s.Rotation.w * s.Rotation.w;
                if (!float.IsFinite(s.Time) || s.Time < last || !float.IsFinite(s.Position.sqrMagnitude)
                    || !float.IsFinite(s.Velocity.sqrMagnitude) || !(turn > 0.5f && turn < 1.5f)) throw new InvalidDataException("stage take");
                last = s.Time;
            }
            return new StageTake(samples, ride, handling);
        }
    }

    /// <summary>A car on the stage as it is saved: its looks, and the drive it plays or the spot it stands on.</summary>
    public struct StagePart
    {
        public StageTake Take;      // null: parked
        public float Delay;         // seconds after the scene starts
        public Vector3 Position;    // parked: where
        public Quaternion Rotation;
        public float RideHeight;    // parked: of the car that chose the spot
        public CarVisuals.Look Look;
    }

    /// <summary>A map's stage on disk. Takes shared by several cars are kept once.</summary>
    public static class StageFile
    {
        const int Magic = 0x31545343; // "CST1"
        const int Version = 4;        // 2: the hour. 3: the cars' modelled parts. 4: their number plates. Raise it when StageSample, CarInputState or CarDrivetrainState changes
        public const int MaxParts = 12;

        static int SampleSize => Marshal.SizeOf<StageSample>();

        /// <summary><paramref name="hour"/>: the MapHour it is filmed at.</summary>
        public static void Write(Stream stream, IReadOnlyList<StagePart> parts, int hour = 0)
        {
            using var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
            var takes = new List<StageTake>();
            foreach (var part in parts)
                if (part.Take != null && !takes.Contains(part.Take)) takes.Add(part.Take);
            w.Write(Magic);
            w.Write(Version);
            w.Write(SampleSize);
            w.Write((byte)hour);
            w.Write(takes.Count);
            foreach (var take in takes) take.Write(w);
            w.Write(parts.Count);
            foreach (var p in parts)
            {
                w.Write(p.Take != null ? takes.IndexOf(p.Take) : -1);
                w.Write(p.Delay);
                for (int i = 0; i < 3; i++) w.Write(p.Position[i]);
                for (int i = 0; i < 4; i++) w.Write(p.Rotation[i]);
                w.Write(p.RideHeight);
                w.Write(p.Look.model);
                w.Write(p.Look.rimColor);
                w.Write(p.Look.hat);
                for (int i = 0; i < 4; i++) w.Write(p.Look.color[i]);
                for (int i = 0; i < 4; i++) w.Write(p.Look.pearlTint[i]);
                w.Write((byte)p.Look.finish);
                w.Write(p.Look.kit.Packed);
                w.Write(p.Look.parts.Text);
                w.Write(p.Look.plate ?? "");
            }
        }

        /// <summary>The saved cars; throws IOException when the file is damaged or from another version.</summary>
        public static List<StagePart> Read(Stream stream) => Read(stream, out _);

        /// <summary><paramref name="hour"/>: -1 in a file from before hours were kept.</summary>
        public static List<StagePart> Read(Stream stream, out int hour)
        {
            using var r = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
            if (r.ReadInt32() != Magic) throw new InvalidDataException("stage file");
            int version = r.ReadInt32();
            if (version is < 1 or > Version || r.ReadInt32() != SampleSize) throw new InvalidDataException("stage file");
            hour = version >= 2 ? r.ReadByte() : -1;
            int count = r.ReadInt32();
            if (count < 0 || count > MaxParts) throw new InvalidDataException("stage file");
            var takes = new StageTake[count];
            for (int i = 0; i < count; i++) takes[i] = StageTake.Read(r);
            int parts = r.ReadInt32();
            if (parts < 0 || parts > MaxParts) throw new InvalidDataException("stage file");
            var list = new List<StagePart>(parts);
            for (int n = 0; n < parts; n++)
            {
                int take = r.ReadInt32();
                if (take >= count) throw new InvalidDataException("stage file");
                var p = new StagePart { Take = take >= 0 ? takes[take] : null, Delay = r.ReadSingle() };
                for (int i = 0; i < 3; i++) p.Position[i] = r.ReadSingle();
                for (int i = 0; i < 4; i++) p.Rotation[i] = r.ReadSingle();
                p.RideHeight = r.ReadSingle();
                p.Look.model = r.ReadInt32();
                p.Look.rimColor = r.ReadInt32();
                p.Look.hat = r.ReadInt32();
                for (int i = 0; i < 4; i++) p.Look.color[i] = r.ReadSingle();
                for (int i = 0; i < 4; i++) p.Look.pearlTint[i] = r.ReadSingle();
                p.Look.finish = (PaintFinish)Mathf.Clamp(r.ReadByte(), 0, CarVisuals.FinishCount - 1);
                p.Look.kit = new CarKit(r.ReadInt32());
                if (version >= 3) p.Look.parts = new CarParts(r.ReadString());
                if (version >= 4 && r.ReadString() is { Length: > 0 } plate) p.Look.plate = CarPlate.Clean(plate);
                list.Add(p);
            }
            return list;
        }
    }
}
