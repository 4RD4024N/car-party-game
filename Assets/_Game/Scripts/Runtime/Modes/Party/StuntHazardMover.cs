using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Moves one body of a <see cref="StuntHazard"/> by the server clock through its Rigidbody, so it shoves cars; sounds its blows.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class StuntHazardMover : MonoBehaviour
    {
        const float Heard = 70f;

        StuntHazard hazard;
        Rigidbody body;
        Vector3 rest;
        Quaternion facing;
        float side;
        GameObject lamps, go;
        Transform jet, crown, splash;
        Collider solid;
        long struck = long.MinValue;

        /// <summary>At rest at this place; side: which of its two bodies; lamps: shown while it warns.</summary>
        public void Configure(StuntHazard hazard, float side, GameObject lamps)
        {
            this.hazard = hazard;
            this.side = side;
            this.lamps = lamps;
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            solid = GetComponent<Collider>();
            rest = transform.position;
            facing = transform.rotation;
            if (lamps) lamps.SetActive(false);
        }

        /// <summary>Shown while its other lamps are not.</summary>
        public void Go(Transform sign) => go = sign.gameObject;

        /// <summary>A jet's parts: the column stretches, the crown rides on it, the splash is there while it stands.</summary>
        public void Water(Transform jet, Transform crown, Transform splash) => (this.jet, this.crown, this.splash) = (jet, crown, splash);

        (Vector3 place, Quaternion turn) At(double time)
        {
            Vector3 right = facing * Vector3.right, up = facing * Vector3.up;
            switch (hazard.Kind)
            {
                case StuntHazard.Sort.Arm:
                case StuntHazard.Sort.Disc:
                    return (rest, facing * Quaternion.Euler(0f, hazard.Angle(time), 0f));
                case StuntHazard.Sort.Rotor:
                    return (rest, facing * Quaternion.Euler(0f, 0f, hazard.Angle(time)));
                case StuntHazard.Sort.Swing:
                    return (rest, facing * Quaternion.Euler(0f, 0f, hazard.SwingAngle(time)));
                case StuntHazard.Sort.Ram:
                    return (rest - right * (StuntHazard.RamStroke * hazard.RamOut(time, side)), facing);
                case StuntHazard.Sort.Press:
                    return (rest + up * hazard.PressLow(time, side), facing);
                case StuntHazard.Sort.Ball:
                    var ball = hazard.BallAt(time, side);
                    return (rest + right * ball.x + up * ball.y, facing * Quaternion.Euler(0f, 0f, -ball.x / hazard.Size * Mathf.Rad2Deg));
                case StuntHazard.Sort.Gate:
                    return (rest + right * hazard.GateGap(time, side), facing);
                case StuntHazard.Sort.Jet:
                    return (rest, facing * Quaternion.Euler(0f, (float)(time * 300.0 % 360.0), 0f));
                default:
                    // hinged at the rail, the inner edge falls
                    return (rest, facing * Quaternion.Euler(0f, 0f, StuntHazard.DoorFall * hazard.DoorOpen(time, side)));
            }
        }

        void Dress(double time)
        {
            if (lamps)
            {
                bool on = hazard.Warns(time, side);
                if (lamps.activeSelf != on) lamps.SetActive(on);
                if (go && go.activeSelf == on) go.SetActive(!on);
            }
            // gone over the rail: nothing for a road further down
            if (hazard.Kind == StuntHazard.Sort.Ball && solid)
            {
                bool there = hazard.BallAt(time, side).y > -1f;
                if (solid.enabled != there) solid.enabled = there;
            }
            if (!jet) return;
            float high = hazard.JetOut(time, side), wide = Mathf.Lerp(0.45f, 1f, high * 3f);
            float beat = 1f + 0.05f * Mathf.Sin((float)(time * 23.0 % (2.0 * Mathf.PI)));
            jet.localScale = new Vector3(wide * beat, Mathf.Max(0.02f, high * StuntHazard.JetHigh * beat), wide * beat);
            crown.localPosition = Vector3.up * (high * StuntHazard.JetHigh * beat);
            crown.localScale = Vector3.one * (Mathf.Clamp01(high * 1.4f) * beat);
            splash.localScale = new Vector3(1f, 0.25f + high * beat, 1f) * Mathf.Clamp01(0.35f + high * 2f);
        }

        /// <summary>To where it is at a time, by the next physics step.</summary>
        public void Move(double time)
        {
            var (place, turn) = At(time);
            if ((place - body.position).sqrMagnitude > 9f)
            {
                // a ball back up in its chute, not dragged there
                transform.SetPositionAndRotation(place, turn);
                body.position = place;
                body.rotation = turn;
            }
            else
            {
                body.MovePosition(place);
                body.MoveRotation(turn);
            }
            Dress(time);
        }

        /// <summary>There at once: for a still picture, or a test's start.</summary>
        public void Put(double time)
        {
            var (place, turn) = At(time);
            transform.SetPositionAndRotation(place, turn);
            Dress(time);
        }

        void FixedUpdate()
        {
            if (hazard == null) return;
            double now = StuntClockDriver.Now;
            Move(now);
            Push(now);
            Sound(now);
        }

        void Sound(double time)
        {
            long now = hazard.Strikes(time, side);
            bool blow = struck != long.MinValue && now == struck + 1;
            struck = now;
            if (!blow) return;
            var ear = Camera.main;
            Vector3 at = body.worldCenterOfMass;
            if (!ear || (ear.transform.position - at).sqrMagnitude > Heard * Heard) return;
            switch (hazard.Kind)
            {
                case StuntHazard.Sort.Jet: SoundBank.PlayAt(SoundBank.Launch, at, 0.5f); break;
                case StuntHazard.Sort.Swing: SoundBank.PlayAt(SoundBank.FallWhoosh, at, 0.5f); break;
                default: SoundBank.PlayAt(SoundBank.Thud, at, hazard.Kind == StuntHazard.Sort.Press ? 1f : 0.7f); break;
            }
        }

        // what has no solid body: each machine moves its own simulated cars, as a speed pad does
        void Push(double time)
        {
            if (hazard.Kind is StuntHazard.Sort.Press or StuntHazard.Sort.Ball or StuntHazard.Sort.Gate)
            {
                foreach (var car in CarController.All)
                    if (car && car.Simulate && car.IsInWorld && car.Body) Squeeze(car.Body, time);
                return;
            }
            bool water = hazard.Kind == StuntHazard.Sort.Jet;
            if (!water && hazard.Kind != StuntHazard.Sort.Disc) return;
            float high = water ? hazard.JetOut(time, side) : 0f;
            if (water && high < 0.1f) return;
            foreach (var car in CarController.All)
            {
                if (!car || !car.Simulate || !car.IsInWorld || !car.Body) continue;
                Vector3 off = Quaternion.Inverse(facing) * (car.Body.worldCenterOfMass - rest);
                if (water) Lift(car.Body, off, facing * Vector3.up, high);
                else Turn(car.Body, off, facing, hazard.Side * 2f * Mathf.PI / hazard.Period);
            }
        }

        // cars it came down on, until they are out from under it
        readonly HashSet<Rigidbody> under = new();

        /// <summary>A press or a ball coming down on a car would push it through the road, and a gate's leaf would crush it against the post: instead they pass
        /// through each other and the car shoots out, along the road from a press or a gate, away from a ball.</summary>
        public void Squeeze(Rigidbody car, double time)
        {
            if (hazard.Kind is not (StuntHazard.Sort.Press or StuntHazard.Sort.Ball or StuntHazard.Sort.Gate)) return;
            const double soon = 0.02;
            Vector3 off = Quaternion.Inverse(facing) * (car.worldCenterOfMass - rest), way;
            bool caught, clear;
            float pace;
            if (hazard.Kind == StuntHazard.Sort.Press)
            {
                float low = hazard.PressLow(time, side), x = Mathf.Abs(off.x), z = Mathf.Abs(off.z);
                float ahead = Vector3.Dot(car.linearVelocity, facing * Vector3.forward);
                way = Vector3.forward * Mathf.Sign(Mathf.Abs(ahead) > 3f ? ahead : off.z);
                pace = 13f;
                caught = low < 2.1f && hazard.PressLow(time + soon, side) < low - 0.001f && x < StuntHazard.PressWide + 0.85f && z < StuntHazard.PressHalf + 1.9f && off.y < low + 0.3f;
                clear = low > 2f || x > StuntHazard.PressWide + 1.2f || z > StuntHazard.PressHalf + 2.5f;
            }
            else if (hazard.Kind == StuntHazard.Sort.Gate)
            {
                // off.x is toward this leaf's own side
                float gap = hazard.GateGap(time, side), z = Mathf.Abs(off.z), ahead = Vector3.Dot(car.linearVelocity, facing * Vector3.forward);
                // half as wide as it is in the doorway, however it stands
                Vector3 across = facing * Vector3.right;
                float span = 0.95f * Mathf.Abs(Vector3.Dot(car.rotation * Vector3.right, across)) + 2.15f * Mathf.Abs(Vector3.Dot(car.rotation * Vector3.forward, across));
                // only its nose or tail in it: back out, unless it is well on its way through
                way = Vector3.forward * Mathf.Sign(Mathf.Abs(ahead) > (z > 1.5f ? 8f : 3f) ? ahead : off.z);
                pace = 13f;
                caught = hazard.GateGap(time + soon, side) < gap - 0.001f && z < StuntHazard.GateHalf + 2.6f && off.x > 0f && gap < off.x + span + 0.5f && off.y < 3.6f;
                clear = z > StuntHazard.GateHalf + 3f || gap > StuntHazard.GateWide - 0.2f;
            }
            else
            {
                var ball = hazard.BallAt(time, side);
                way = new Vector3(off.x - ball.x, 0f, off.z);
                float apart = way.magnitude, low = ball.y - hazard.Size;
                way = apart > 0.2f ? way / apart : Vector3.forward;
                pace = 8f;
                caught = low < 1.8f && low > 0.15f && hazard.BallAt(time + soon, side).y < ball.y && apart < 2.9f && off.y < ball.y;
                clear = low > 2.2f || apart > hazard.Size + 2.8f;
            }
            if (caught && under.Add(car)) Touching(car, false);
            else if (clear && under.Remove(car)) Touching(car, true);
            if (!under.Contains(car)) return;
            way = facing * way;
            float more = pace - Vector3.Dot(car.linearVelocity, way);
            if (more > 0f) car.AddForce(way * Mathf.Min(more, 2.5f), ForceMode.VelocityChange);
        }

        void Touching(Rigidbody car, bool touch)
        {
            if (!solid) return;
            foreach (var part in car.GetComponentsInChildren<Collider>())
                if (!part.isTrigger) Physics.IgnoreCollision(solid, part, !touch);
        }

        /// <summary>A jet throws a car up, and off to the side it is hit on.</summary>
        public static void Lift(Rigidbody car, Vector3 off, Vector3 up, float high)
        {
            const float reach = StuntHazard.JetWide + 1f, lift = 45f, fastest = 8.5f, roll = 3f;
            if (off.x * off.x + off.z * off.z > reach * reach || off.y < -0.5f || off.y > high * StuntHazard.JetHigh) return;
            if (Vector3.Dot(car.linearVelocity, up) < fastest) car.AddForce(up * lift, ForceMode.Acceleration);
            car.AddTorque(car.transform.forward * (Mathf.Clamp(Vector3.Dot(car.transform.right, up) * -4f, -1f, 1f) * roll), ForceMode.Acceleration);
        }

        /// <summary>A disc drags the tyres on it round with it and turns the car a little.</summary>
        public static void Turn(Rigidbody car, Vector3 off, Quaternion facing, float rate)
        {
            Vector3 up = facing * Vector3.up;
            const float grip = 1.6f, most = 13f, spin = 2.6f;
            if (off.x * off.x + off.z * off.z > StuntHazard.DiscWide * StuntHazard.DiscWide || off.y < -0.5f || off.y > 1.3f) return;
            car.AddTorque(up * (Mathf.Clamp(rate - Vector3.Dot(car.angularVelocity, up), -1f, 1f) * spin), ForceMode.Acceleration);
            car.AddForce(facing * Vector3.ClampMagnitude(new Vector3(rate * off.z, 0f, -rate * off.x) * grip, most), ForceMode.Acceleration);
        }
    }
}
