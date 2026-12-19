using System.Collections.Generic;
using CarParty.Core;
using CarParty.Cameras;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>What a car's lamps may light this frame (the lenses and their glow always show).</summary>
    public struct CarLightGrant
    {
        public bool lit;        // real light on the road, before and behind the car
        public bool pair;       // a light for each headlamp rather than one for both (always, but for the night hunt's torches)
        public bool shadows;
        public bool bothCast;   // the two headlamps each cast; else the left one does
    }

    /// <summary>
    /// Shares the real lights among the cars of every player and bot: the followed car first, then the ones nearest what the
    /// camera sees. How many is read off the graphics options: Detail gives the lights, Shadows those that cast.
    /// </summary>
    public static class CarLightBudget
    {
        // by GraphicsOptions.Detail (low, medium, high, ultra): cars whose lamps light the road
        static readonly int[] LitCars = { 2, 3, 5, 8 };
        // by GraphicsOptions.Shadows (off, low, medium, high, ultra): cars whose headlights cast shadows
        static readonly int[] ShadowCars = { 0, 0, 1, 2, 3 };
        const float Reach = 95f;

        static readonly List<CarLights> cars = new();
        static readonly Dictionary<CarLights, CarLightGrant> grants = new();
        static readonly List<(CarLights car, float score)> order = new();
        static ChaseCamera chase;
        static float nextPick;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            cars.Clear();
            grants.Clear();
            chase = null;
            nextPick = 0f;
        }

        internal static void Join(CarLights car)
        {
            if (!cars.Contains(car)) cars.Add(car);
            nextPick = 0f;
        }

        internal static void Leave(CarLights car)
        {
            cars.Remove(car);
            grants.Remove(car);
        }

        internal static CarLightGrant Of(CarLights car)
        {
            if (Time.unscaledTime >= nextPick) Pick();
            return grants.TryGetValue(car, out var grant) ? grant : default;
        }

        static void Pick()
        {
            nextPick = Time.unscaledTime + 0.15f;
            var cam = Camera.main;
            if (!chase) chase = Object.FindAnyObjectByType<ChaseCamera>();
            var followed = chase ? chase.Target : null;
            order.Clear();
            foreach (var car in cars)
            {
                if (!car) continue;
                // the followed car keeps its place with its lamps off too: switching them takes nothing from the cars beside it
                if (!car.WantsLight && car.transform != followed) continue;
                float score = 0f;
                if (cam && car.transform != followed)
                {
                    Vector3 to = car.transform.position - cam.transform.position;
                    float distance = to.magnitude;
                    if (distance > Reach) continue;
                    // a car well behind the camera lights little that shows
                    bool behind = Vector3.Dot(to, cam.transform.forward) < -12f;
                    score = 1f + distance * (behind ? 3f : 1f);
                    if (grants.TryGetValue(car, out var had) && had.lit) score *= 0.85f;
                }
                order.Add((car, score));
            }
            order.Sort((a, b) => a.score.CompareTo(b.score));
            int detail = Mathf.Clamp(GraphicsOptions.Detail.Index, 0, LitCars.Length - 1);
            bool leads = followed && order.Count > 0 && order[0].car.transform == followed;
            Share(order.Count, leads, LitCars[detail], ShadowCars[Mathf.Clamp(GraphicsOptions.Shadows.Index, 0, ShadowCars.Length - 1)], detail, CarLights.Beam.torch);
        }

        static void Share(int count, bool leads, int lit, int shadowed, int detail, bool torch)
        {
            // the night hunt's torches must not shine through a wall at whoever hides behind it: each one lit casts
            if (torch && GraphicsOptions.Shadows.Value > 0f) lit = shadowed = Mathf.Min(lit, 4);
            grants.Clear();
            for (int i = 0; i < count; i++)
                grants[order[i].car] = GrantAt(i, lit, shadowed, detail, leads && i == 0, torch);
        }

        /// <summary>What the car at this place in the order gets. A car's headlamps are never made fewer by its place: only whether it lights the road at all, and what casts.</summary>
        public static CarLightGrant GrantAt(int place, int lit, int shadowed, int detail, bool followed, bool torch = false) => new()
        {
            lit = place < lit,
            shadows = place < Mathf.Min(lit, shadowed),
            pair = !torch || followed && detail >= 2,
            bothCast = followed || torch,
        };

        /// <summary>How much the car's lamps stand out at this hour: 1 at night, little by day.</summary>
        public static float Darkness => CarLights.Beam.torch ? 1f : MapMood.Now.lamps;

        /// <summary>Share of their night strength the lamps throw on the world at this darkness. Next to nothing by day: in the
        /// sun a beam does not show, so all it would do is light up whatever lies in shade beside it.</summary>
        public static float Throw(float darkness) => Mathf.Lerp(0.01f, 1f, Mathf.Pow(Mathf.Clamp01(darkness), 1.6f));

        /// <summary>Street lamps would be on: bots drive with their lights, a player's come on by themselves. Not in the modes
        /// that hide cars by their lamps.</summary>
        public static bool LampsDue => MapMood.Now.headlightsDue && !CarLights.Beam.torch && CarLights.TailLights;
    }
}
