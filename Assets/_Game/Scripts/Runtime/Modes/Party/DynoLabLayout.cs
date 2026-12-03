using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// "Ar-Ge Laboratuvarı" layout: bays on a semicircle round the drum at the hall's middle, angle from -Z, first bay on -X.
    /// With 8 bays the outer ones stand at +-75.25 degrees, neighbours 5.96 m apart (decks 3.3 m wide).
    /// </summary>
    public static class DynoLabLayout
    {
        public static readonly Vector3 Centre = new(0f, 300f, 400f);

        public const float Radius = 16f;
        public const float StepDegrees = 21.5f;
        public const int Capacity = 8;

        // focus camera stands at most 25 m out, the wide one 30 m, the wall at 32.9 m
        public const float WallRadius = 33f;

        public const float HallHeight = 15f;

        // focus camera in bay space (+Z towards the drum), FOV 54: rear bumper 25 degrees under the view's middle, control room top 23 over
        static readonly Vector3 FocusCamera = new(-1.6f, 3.1f, -9f);
        static readonly Vector3 FocusLook = new(0.8f, 3.6f, 6f);

        // wide camera in hall space, 30 m out and 11.5 m up: all 8 cars within 32 degrees either side
        static readonly Vector3 WideCamera = new(0f, 11.5f, -30f);
        static readonly Vector3 WideLook = new(0f, 2.2f, -7f);

        public static float AngleOf(int bay, int count) => (bay - (Mathf.Max(1, count) - 1) * 0.5f) * StepDegrees;

        public static Vector3 BayOffset(int bay, int count)
        {
            float a = AngleOf(bay, count) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * Radius, 0f, -Mathf.Cos(a) * Radius);
        }

        public static Quaternion BayRotation(int bay, int count) => Quaternion.Euler(0f, -AngleOf(bay, count), 0f);

        public static void FocusPose(Vector3 centre, int bay, int count, out Vector3 position, out Vector3 lookAt)
        {
            Vector3 c = centre + BayOffset(bay, count);
            Quaternion turn = BayRotation(bay, count);
            position = c + turn * FocusCamera;
            lookAt = c + turn * FocusLook;
        }

        public static void WidePose(Vector3 centre, out Vector3 position, out Vector3 lookAt)
        {
            position = centre + WideCamera;
            lookAt = centre + WideLook;
        }
    }
}
