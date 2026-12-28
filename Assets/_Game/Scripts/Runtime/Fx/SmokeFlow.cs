using System;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Smoke goes round the cars: puffs near a body are parted to its sides and over its roof and slide along it (Part), and
    /// the tyre smoke's shader clears what still lies inside one (_SmokeCar... globals, CarParty/Fx Tyre Smoke).</summary>
    public static class SmokeFlow
    {
        /// <summary>A car as the smoke sees it: a rounded box in its own space, lower over the bonnet and boot than over the cabin.</summary>
        public struct Body
        {
            public Matrix4x4 toLocal;
            public Quaternion rotation;
            public Vector3 centre, half, velocity;
            public float drop; // how much lower the ends are than the roof (m)
            public CarController car;
        }

        const int Most = 16; // the shader's array
        const float Rounding = 0.6f, Reach = 0.7f, FreshEase = 0.8f;

        static readonly int CountId = Shader.PropertyToID("_SmokeCarCount"), ToLocalId = Shader.PropertyToID("_SmokeCarToLocal"),
            HalfId = Shader.PropertyToID("_SmokeCarHalf");
        static readonly Body[] bodies = new Body[Most];
        static readonly float[] away = new float[Most];
        static readonly Matrix4x4[] toLocal = new Matrix4x4[Most];
        static readonly Vector4[] halves = new Vector4[Most];
        static ParticleSystem.Particle[] puffs = new ParticleSystem.Particle[512];
        static int count, gatheredAt = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            count = 0;
            gatheredAt = -1;
            Shader.SetGlobalInt(CountId, 0);
        }

        public static Body BodyOf(CarController car)
        {
            var (centre, half, rotation) = car.BodyBox();
            return new Body
            {
                car = car, centre = centre, half = half, rotation = rotation, velocity = car.Velocity,
                toLocal = Matrix4x4.TRS(centre, rotation, Vector3.one).inverse,
                // a van is as high at its ends
                drop = half.y * 0.7f * Mathf.InverseLerp(1.7f, 1.4f, half.y * 2f),
            };
        }

        /// <summary>The cars nearest the camera, once a frame, for the puffs and for the shader.</summary>
        public static void Gather()
        {
            if (gatheredAt == Time.frameCount) return;
            gatheredAt = Time.frameCount;
            var camera = Camera.main;
            Vector3 eye = camera ? camera.transform.position : Vector3.zero;
            count = 0;
            foreach (var car in CarController.All)
            {
                if (!car || !car.IsInWorld) continue;
                float far = (car.transform.position - eye).sqrMagnitude;
                if (count == Most && far >= away[Most - 1]) continue;
                int at = count < Most ? count++ : Most - 1;
                for (; at > 0 && away[at - 1] > far; at--)
                {
                    away[at] = away[at - 1];
                    bodies[at] = bodies[at - 1];
                }
                away[at] = far;
                bodies[at] = BodyOf(car);
            }
            for (int i = 0; i < count; i++)
            {
                toLocal[i] = bodies[i].toLocal;
                halves[i] = new Vector4(bodies[i].half.x, bodies[i].half.y, bodies[i].half.z, bodies[i].drop);
            }
            Shader.SetGlobalInt(CountId, count);
            Shader.SetGlobalMatrixArray(ToLocalId, toLocal);
            Shader.SetGlobalVectorArray(HalfId, halves);
        }

        /// <summary>1 for a puff just off the tread .. 0 once it hangs in the air like any other.</summary>
        public static float Fresh(float age) => Mathf.InverseLerp(1.4f, 0.6f, age);

        /// <summary>Call once a frame: parts this system's puffs (world space) round the cars.</summary>
        /// <param name="maker">the car whose tyres make these puffs: they start under it and trail out from there</param>
        public static void Part(ParticleSystem system, CarController maker = null)
        {
            float dt = Time.deltaTime;
            if (!system || dt <= 0f || system.particleCount == 0) return;
            Gather();
            if (count == 0) return;
            if (puffs.Length < system.particleCount) puffs = new ParticleSystem.Particle[Mathf.NextPowerOfTwo(system.particleCount)];
            int n = system.GetParticles(puffs);
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                ref var puff = ref puffs[i];
                Vector3 position = puff.position, velocity = puff.velocity;
                bool moved = false;
                float fresh = maker ? Fresh(puff.startLifetime - puff.remainingLifetime) : 0f;
                for (int k = 0; k < count; k++)
                    moved |= Deflect(ref position, ref velocity, puff.startSize, (puff.randomSeed & 1) == 0 ? -1f : 1f, bodies[k], dt,
                        maker && bodies[k].car == maker ? fresh : 0f);
                if (!moved) continue;
                puff.position = position;
                puff.velocity = velocity;
                any = true;
            }
            if (any) system.SetParticles(puffs, n);
        }

        /// <summary>Signed distance (m) from the body's skin at a point in its space; the shader's CarDistance is the same.</summary>
        public static float Distance(Vector3 p, in Body body)
        {
            Vector3 half = body.half;
            // the top comes down toward the ends
            float lower = body.drop * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.8f, Mathf.Abs(p.z) / half.z)) * 0.5f;
            half.y -= lower;
            p.y += lower;
            float round = Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * Rounding;
            Vector3 q = new(Mathf.Abs(p.x) - half.x + round, Mathf.Abs(p.y) - half.y + round, Mathf.Abs(p.z) - half.z + round);
            return Vector3.Max(q, Vector3.zero).magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f) - round;
        }

        /// <summary>One puff by one car; false when it is out of its reach.</summary>
        /// <param name="side">-1 or 1: the way a puff met square on by the nose goes</param>
        /// <param name="fresh">1: just off this very car's tyre. It is born inside the box, so parting it would shoot it out sideways, in a
        /// slide even ahead of the car: it is left to trail behind and only eased out (the shader hides what lies in the body)</param>
        public static bool Deflect(ref Vector3 position, ref Vector3 velocity, float size, float side, in Body body, float dt, float fresh = 0f)
        {
            Vector3 off = position - body.centre;
            float clear = Mathf.Clamp(size * 0.35f, 0.15f, 0.6f), reach = clear + Reach;
            float bound = body.half.x + body.half.y + body.half.z + reach;
            if (off.sqrMagnitude > bound * bound) return false;
            Vector3 p = body.toLocal.MultiplyPoint3x4(position);
            float distance = Distance(p, body);
            if (distance >= reach) return false;

            // round the sides and over the top, hardly ahead or behind: straight ahead the nose would only plough it along
            Vector3 half = body.half;
            float x = p.x / half.x;
            if (Mathf.Abs(x) < 0.35f) x = Mathf.Lerp(x, 0.35f * side, 1f - Mathf.Abs(x) / 0.35f);
            // along the doors it is straight out: any lean forward there would turn the passing air outward
            float end = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, Mathf.Abs(p.z) / half.z));
            Vector3 way = new(x / half.x, Mathf.Max(0f, p.y / half.y) / half.y, 0.45f * end * p.z / (half.z * half.z));
            way = body.rotation * way.normalized;

            // what would carry it into the skin is turned along it, more the nearer it is
            Vector3 past = velocity - body.velocity;
            float into = Vector3.Dot(past, way);
            if (into < 0f) velocity -= way * (into * (1f - Mathf.Clamp01(distance / reach)) * (1f - fresh));
            if (distance < clear)
            {
                float most = Mathf.Lerp(4f + 0.6f * past.magnitude, FreshEase, fresh); // eased out: a puff never jumps
                // never up the stream: the side a slide leads with would push its own smoke ahead of the car
                if (into < 0f) way -= past * (into * fresh / Mathf.Max(past.sqrMagnitude, 0.01f));
                position += way * Mathf.Min((clear - distance) * (1f - Mathf.Exp(-12f * dt)), most * dt);
            }
            return true;
        }
    }
}
