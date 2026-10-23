using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Host: a blast (a rocket, a mine) against a car, felt where it strikes the hull: pushed away from it along the
    /// ground and lifted, and spun by how far from the middle it struck (<see cref="NetworkPlayer.Blast"/>). A rocket into
    /// the nose lifts it a little and throws it back, one into a flank drags it sideways and rolls it, a mine under the
    /// front tips the nose up - each hit its own way, not one set tumble.
    /// </summary>
    public static class Blasts
    {
        /// <summary>
        /// The point of the car's body nearest <paramref name="from"/> - its shape, roof and all
        /// (<see cref="Cars.CarController.ClosestBodyPoint"/>); its middle without a car.
        /// </summary>
        public static Vector3 HullPoint(NetworkPlayer car, Vector3 from) =>
            car.Car ? car.Car.ClosestBodyPoint(from) : car.transform.position;

        /// <summary>How far <paramref name="point"/> is from the car's body (its middle without a car).</summary>
        public static float BodyDistance(NetworkPlayer car, Vector3 point) =>
            car.Car ? car.Car.BodyDistance(point) : Vector3.Distance(car.transform.position, point);

        /// <summary>
        /// Strike <paramref name="car"/> from a blast at <paramref name="blast"/>: <paramref name="push"/> m/s away from
        /// it along the ground (leaning along <paramref name="along"/>, a rocket's flight, when given),
        /// <paramref name="lift"/> m/s up, <paramref name="keepSpeed"/> of its own speed kept.
        /// </summary>
        public static void Strike(NetworkPlayer car, Vector3 blast, float push, float lift, float keepSpeed, Vector3? along = null)
        {
            if (!car) return;
            Vector3 point = HullPoint(car, blast);
            Vector3 middle = car.Car && car.Car.Body ? car.Car.Body.worldCenterOfMass : car.transform.position;
            Vector3 away = Flat(middle - blast);
            away = away.sqrMagnitude > 0.04f ? away.normalized : Vector3.zero;
            if (along is Vector3 travel && Flat(travel).sqrMagnitude > 0.01f) away += Flat(travel).normalized * 1.5f;
            if (away.sqrMagnitude < 0.01f) away = -Flat(car.transform.forward); // right under it: back off the way it came
            car.Blast(point, away.normalized * push + Vector3.up * lift, keepSpeed);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
