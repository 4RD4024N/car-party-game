using System;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>How closely a car's looks (grime, lamps, brake heat) are kept up: every frame near a camera, some twenty times a second far off,
    /// ten when no camera sees it. What goes by where the car stands is every frame's, but only while it is <see cref="Seen"/>.</summary>
    public struct CarView
    {
        const float Near = 45f, Beside = 12f;
        const float FarEvery = 0.05f, UnseenEvery = 0.1f;
        // m round the car that still count as it, with room for a camera that turns fast
        const float Room = 5f;

        static readonly Plane[] planes = new Plane[6];
        static Camera[] cameras = new Camera[4];
        static Eye[] eyes = Array.Empty<Eye>();
        static int count, lookedAt = -1, settledAt = -1;

        /// <summary>The execution order of what asks <see cref="Seen"/>: the cameras have moved by then, so a car is never drawn as it was before.</summary>
        public const int AfterCameras = 400;

        struct Eye
        {
            public Vector3 at;
            public Vector4[] sides;
        }

        float waited;
        bool begun;

        /// <summary>Call once a frame: true when it is time, with the seconds since it last was.</summary>
        public bool Due(CarController car, out float passed)
        {
            if (!begun)
            {
                // the cars of a room take turns
                begun = true;
                waited = (car.GetHashCode() & 7) / 8f * FarEvery;
            }
            waited += Time.deltaTime;
            passed = waited;
            if (waited < Every(car.transform.position)) return false;
            waited = 0f;
            return true;
        }

        /// <summary>Some camera has the car, or the ground right round it, in its picture. For LateUpdate at <see cref="AfterCameras"/>.</summary>
        public static bool Seen(CarController car)
        {
            if (!Application.isPlaying) return true;
            if (settledAt != Time.frameCount)
            {
                // the frame's first look may have been before they moved
                settledAt = Time.frameCount;
                lookedAt = -1;
            }
            Look();
            Vector3 at = car.transform.position;
            for (int i = 0; i < count; i++)
                if (Sees(eyes[i], at)) return true;
            return count == 0;
        }

        static float Every(Vector3 at)
        {
            // tests and stills have no frames to wait for
            if (!Application.isPlaying) return 0f;
            Look();
            if (count == 0) return 0f;
            float every = UnseenEvery;
            for (int i = 0; i < count; i++)
            {
                float away = (at - eyes[i].at).sqrMagnitude;
                if (away < Beside * Beside) return 0f;
                if (!Sees(eyes[i], at)) continue;
                if (away < Near * Near) return 0f;
                every = FarEvery;
            }
            return every;
        }

        static bool Sees(in Eye eye, Vector3 at)
        {
            foreach (var side in eye.sides)
                if (side.x * at.x + side.y * at.y + side.z * at.z + side.w < -Room) return false;
            return true;
        }

        // the picture's own camera and any other that is drawing
        static void Look()
        {
            if (lookedAt == Time.frameCount) return;
            lookedAt = Time.frameCount;
            int all = Camera.allCamerasCount;
            if (cameras.Length < all) cameras = new Camera[all];
            count = Camera.GetAllCameras(cameras);
            if (eyes.Length < count)
            {
                eyes = new Eye[count];
                for (int i = 0; i < count; i++) eyes[i].sides = new Vector4[6];
            }
            for (int i = 0; i < count; i++)
            {
                eyes[i].at = cameras[i].transform.position;
                GeometryUtility.CalculateFrustumPlanes(cameras[i], planes);
                for (int k = 0; k < 6; k++) eyes[i].sides[k] = new Vector4(planes[k].normal.x, planes[k].normal.y, planes[k].normal.z, planes[k].distance);
                cameras[i] = null;
            }
        }
    }
}
