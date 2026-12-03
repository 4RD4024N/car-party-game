using UnityEngine;

namespace CarParty.Cameras
{
    /// <summary>A shot that takes the camera from the game (the match podium): the stager sets the pose every frame, ChaseCamera holds it until let go.</summary>
    public static class CameraDirector
    {
        static int setFrame = -1;

        public static Vector3 Position { get; private set; }
        public static Quaternion Rotation { get; private set; } = Quaternion.identity;
        public static float FieldOfView { get; private set; } = 60f;

        public static bool Active => Time.frameCount - setFrame <= 1;

        public static void Set(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            Position = position;
            Rotation = rotation;
            FieldOfView = fieldOfView;
            setFrame = Time.frameCount;
        }
    }
}
