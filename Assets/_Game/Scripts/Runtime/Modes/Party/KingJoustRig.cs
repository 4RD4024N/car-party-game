using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves at the tournament, on every machine and only for the eye (nothing here touches a car, so nothing is
    /// synced): the pennants on the wind, the bunting's sway, the crowd on its benches, the quintains turning, the clouds
    /// going over. Goes with the map's root.
    /// </summary>
    public class KingJoustRig : MonoBehaviour
    {
        readonly List<(Transform hinge, Transform cloth, Quaternion rest, Vector3 scale, float seed)> flags = new();
        readonly List<(Transform shape, Quaternion rest, float seed)> buntings = new();
        readonly List<(Transform shape, Vector3 rest, float seed)> crowds = new();
        readonly List<(Transform shape, float degreesPerSecond)> spinners = new();
        Transform clouds;

        public void AddFlag(Transform hinge, Transform cloth) =>
            flags.Add((hinge, cloth, hinge.localRotation, cloth.localScale, flags.Count * 1.73f));

        public void AddBunting(Transform shape) => buntings.Add((shape, shape.localRotation, buntings.Count * 0.91f));
        public void AddCrowd(Transform shape) => crowds.Add((shape, shape.localPosition, crowds.Count * 2.3f));
        public void AddSpinner(Transform shape, float degreesPerSecond) => spinners.Add((shape, degreesPerSecond));
        public void SetClouds(Transform sky) => clouds = sky;

        void Update()
        {
            float t = Time.time;
            foreach (var (hinge, cloth, rest, scale, seed) in flags)
            {
                if (!hinge) continue;
                float swing = Mathf.Sin(t * 2.1f + seed) * 14f + Mathf.Sin(t * 5.3f + seed * 2f) * 5f;
                hinge.localRotation = rest * Quaternion.Euler(0f, swing, 0f);
                // The cloth's folds deepen and ease.
                var s = scale;
                s.x = scale.x * (0.62f + 0.38f * Mathf.Sin(t * 6.4f + seed));
                cloth.localScale = s;
            }
            foreach (var (shape, rest, seed) in buntings)
                if (shape) shape.localRotation = rest * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.5f + seed) * 4f);
            // The benches: some spectators hop up now and then, the rest sit still.
            foreach (var (shape, rest, seed) in crowds)
                if (shape) shape.localPosition = rest + Vector3.up * (CarParty.Fx.IdleMotion.Moves(seed, 0.55f)
                    ? CarParty.Fx.IdleMotion.Hops(t, seed, 1.6f, 0.45f) * 0.12f : 0f);
            foreach (var (shape, speed) in spinners)
                if (shape) shape.Rotate(0f, speed * Time.deltaTime, 0f, Space.World);
            if (clouds) clouds.localRotation = Quaternion.Euler(0f, t * 0.3f, 0f);
        }
    }
}
