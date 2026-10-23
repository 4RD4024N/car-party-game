using UnityEngine;

namespace CarParty.Cameras
{
    /// <summary>
    /// A shot that takes the camera from the game for a while (the match's podium): whoever stages it sets the pose
    /// every frame, the <see cref="ChaseCamera"/> holds it until it is let go, then picks up its car again.
    /// </summary>
    public static class CameraDirector
    {
        static int setFrame = -1;

        public static Vector3 Position { get; private set; }
        public static Quaternion Rotation { get; private set; } = Quaternion.identity;
        public static float FieldOfView { get; private set; } = 60f;

        /// <summary>A shot is being staged (set this frame or the last).</summary>
        public static bool Active => Time.frameCount - setFrame <= 1;

        /// <summary>This frame's shot (call every frame while it lasts).</summary>
        public static void Set(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            Position = position;
            Rotation = rotation;
            FieldOfView = fieldOfView;
            setFrame = Time.frameCount;
        }
    }
}
