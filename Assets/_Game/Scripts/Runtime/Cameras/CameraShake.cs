using UnityEngine;

namespace CarParty.Cameras
{
    /// <summary>
    /// Trauma-based screen shake shared by the cameras: events add trauma, the active camera samples an
    /// offset once per frame (shake grows with trauma squared and fades out over about a second).
    /// </summary>
    public static class CameraShake
    {
        const float Decay = 1.4f;
        const float MaxOffset = 0.9f;

        static float trauma;
        static int lastFrame = -1;
        static Vector3 offset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => trauma = 0f;

        public static void Add(float amount)
        {
            if (!float.IsFinite(amount)) return; // a NaN would stick and break the camera for good
            trauma = Mathf.Clamp01(trauma + amount);
        }

        public static Vector3 Offset
        {
            get
            {
                if (lastFrame == Time.frameCount) return offset;
                lastFrame = Time.frameCount;
                trauma = Mathf.Max(0f, trauma - Decay * Time.deltaTime);
                float strength = trauma * trauma * MaxOffset * Core.GraphicsOptions.Shake.Value; // the player's choice (0: off)
                float t = Time.time * 22f;
                offset = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f,
                    Mathf.PerlinNoise(t, t) - 0.5f) * (2f * strength);
                return offset;
            }
        }
    }
}
