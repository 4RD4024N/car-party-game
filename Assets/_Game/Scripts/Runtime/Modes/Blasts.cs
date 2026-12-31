using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Host: a blast (rocket, mine) against a car, pushed along the ground, lifted and spun by how far off-centre it struck (<see cref="NetworkPlayer.Blast"/>)</summary>
    public static class Blasts
    {
        /// <summary>The point of the car's body nearest <paramref name="from"/>; its middle without a car.</summary>
        public static Vector3 HullPoint(NetworkPlayer car, Vector3 from) =>
            car.Car ? car.Car.ClosestBodyPoint(from) : car.transform.position;

        public static float BodyDistance(NetworkPlayer car, Vector3 point) =>
            car.Car ? car.Car.BodyDistance(point) : Vector3.Distance(car.transform.position, point);

        // m a car's body may lie from where it is drawn: the frame's place runs a step behind the physics'
        const float Lag = 4f;

        /// <summary>The body is within <paramref name="reach"/> of the point; the exact look is only taken at a car anywhere near it.</summary>
        public static bool Reaches(NetworkPlayer car, Vector3 point, float reach)
        {
            float far = reach + Lag + (car.Car ? car.Car.BodyReach : 0f);
            return (car.transform.position - point).sqrMagnitude <= far * far && BodyDistance(car, point) <= reach;
        }

        /// <summary>Strikes the car: <paramref name="push"/> m/s away along the ground, <paramref name="lift"/> m/s up, keeping <paramref name="keepSpeed"/> of its speed.</summary>
        public static void Strike(NetworkPlayer car, Vector3 blast, float push, float lift, float keepSpeed, Vector3? along = null)
        {
            if (!car) return;
            Vector3 point = HullPoint(car, blast);
            Vector3 middle = car.Car && car.Car.Body ? car.Car.Body.worldCenterOfMass : car.transform.position;
            Vector3 away = Flat(middle - blast);
            away = away.sqrMagnitude > 0.04f ? away.normalized : Vector3.zero;
            if (along is Vector3 travel && Flat(travel).sqrMagnitude > 0.01f) away += Flat(travel).normalized * 1.5f;
            if (away.sqrMagnitude < 0.01f) away = -Flat(car.transform.forward);
            car.Blast(point, away.normalized * push + Vector3.up * lift, keepSpeed);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
