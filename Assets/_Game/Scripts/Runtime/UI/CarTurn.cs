using UnityEngine;

namespace CarParty.UI
{
    /// <summary>A camera shot of a car turned round it by hand: any way round, and from just over the ground to nearly overhead.</summary>
    public sealed class CarTurn
    {
        /// <summary>How low and how high the camera goes, in degrees over the car's middle.</summary>
        public const float Lowest = -3f, Highest = 75f;

        float yaw, pitch;
        bool returning;

        public bool Dragging;

        public bool Turned => Mathf.Abs(yaw) > 0.01f || Mathf.Abs(pitch) > 0.01f;

        /// <summary>Turns further, from a shot at this position round this middle.</summary>
        public void Add(Vector2 degrees, Vector3 position, Vector3 middle)
        {
            returning = false;
            yaw = Mathf.DeltaAngle(0f, yaw + degrees.x);
            // a shot already lower or higher than the limits keeps its own height as one
            float own = Mathf.Asin((position - middle).normalized.y) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(pitch + degrees.y, Mathf.Min(own, Lowest) - own, Mathf.Max(own, Highest) - own);
        }

        /// <summary>Back to the shot itself, the short way round.</summary>
        public void Return() => returning = true;

        public void Clear()
        {
            yaw = pitch = 0f;
            returning = false;
        }

        public void Ease(float dt)
        {
            if (!returning) return;
            float k = Mathf.Exp(-dt * 6f);
            yaw *= k;
            pitch *= k;
            if (!Turned) Clear();
        }

        public void Apply(Vector3 middle, ref Vector3 position, ref Quaternion rotation)
        {
            var turn = Turn(middle, position);
            position = middle + turn * (position - middle);
            rotation = turn * rotation;
        }

        public void Apply(Vector3 middle, ref Vector3 position, ref Vector3 target)
        {
            var turn = Turn(middle, position);
            position = middle + turn * (position - middle);
            target = middle + turn * (target - middle);
        }

        Quaternion Turn(Vector3 middle, Vector3 position)
        {
            // pitch round the level axis across the line from the camera to the car
            Vector3 across = Vector3.Cross(Vector3.up, middle - position);
            if (across.sqrMagnitude < 1e-6f) across = Vector3.right;
            return Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, across.normalized);
        }
    }
}
