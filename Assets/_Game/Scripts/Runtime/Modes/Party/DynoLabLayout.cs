using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The numbers of "Ar-Ge Laboratuvarı": where each bay stands on the semicircle round the screen drum, and where the
    /// camera goes. The drum is at the hall's middle; a bay's angle is measured from the hall's -Z, so the first bay is
    /// on the -X side, the bays run round through -Z and every car looks at the drum.
    /// With 8 bays the outer ones stand at +-75.25 degrees: 16 m out, 15.5 m to the side. Neighbours are 5.96 m apart
    /// centre to centre (the deck is 3.3 m wide: 2.66 m between decks at the bay's middle, 1.05 m at the deck's inner end).
    /// </summary>
    public static class DynoLabLayout
    {
        /// <summary>The hall's middle in the world: the dyno hall's own place, up in the sky like the other code arenas.</summary>
        public static readonly Vector3 Centre = new(0f, 300f, 400f);

        public const float Radius = 16f;
        public const float StepDegrees = 21.5f;
        public const int Capacity = 8;

        /// <summary>Clear space to the wall: the focus camera stands at most 25 m out, the wide one 30 m, the wall at 32.9 m.</summary>
        public const float WallRadius = 33f;

        public const float HallHeight = 15f;

        // The focus camera, in the bay's own space (+Z towards the drum): behind and a little left of the car, above it.
        // From there (FOV 54) the car's rear bumper is 25 degrees under the middle of the view, and the top of the control
        // room 23 degrees over it; the key panel is 19.5 m ahead, over the fan's and the car's roofs.
        static readonly Vector3 FocusCamera = new(-1.6f, 3.1f, -9f);
        static readonly Vector3 FocusLook = new(0.8f, 3.6f, 6f);

        // The wide camera, in the hall's space: over the middle bay's back, 30 m out and 11.5 m up. All 8 cars are within
        // 32 degrees either side at the FOV of the sweep or the focus (42-47 degrees to the frame's side), and the drum's
        // top and the near bay's rear are both 25 degrees from the middle of the view (27 to the frame's edge at FOV 54).
        static readonly Vector3 WideCamera = new(0f, 11.5f, -30f);
        static readonly Vector3 WideLook = new(0f, 2.2f, -7f);

        /// <summary>The angle of this bay on the arc, in degrees: fewer bays stay together round the middle.</summary>
        public static float AngleOf(int bay, int count) => (bay - (Mathf.Max(1, count) - 1) * 0.5f) * StepDegrees;

        /// <summary>The bay's middle, relative to the hall's middle (on the floor).</summary>
        public static Vector3 BayOffset(int bay, int count)
        {
            float a = AngleOf(bay, count) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * Radius, 0f, -Mathf.Cos(a) * Radius);
        }

        /// <summary>The bay's turn: its +Z looks at the drum, its +X to the next bay.</summary>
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
