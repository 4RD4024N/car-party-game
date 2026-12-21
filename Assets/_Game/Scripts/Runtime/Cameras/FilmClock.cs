using UnityEngine;

namespace CarParty.Cameras
{
    /// <summary>
    /// The cameras' clock: the wall clock, unless a film is being rendered a frame at a time (Unity Recorder, Time.captureDeltaTime);
    /// then every frame is one film frame, however long the computer took to draw it, so camera moves, cuts and shakes keep their
    /// speed in the film. Slow motion (Time.timeScale) does not slow it.
    /// </summary>
    public static class FilmClock
    {
        static float baseNow, baseReal, step;
        static int baseFrame;
        static bool filming;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            baseNow = baseReal = step = 0f;
            baseFrame = 0;
            filming = false;
        }

        /// <summary>A film is being rendered frame by frame.</summary>
        public static bool Filming => Time.captureDeltaTime > 0f;

        /// <summary>This frame's step: the film frame's length while filming, else Time.unscaledDeltaTime.</summary>
        public static float Delta => Filming ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        /// <summary>Seconds, going on smoothly when filming starts or stops.</summary>
        public static float Now
        {
            get
            {
                float capture = Time.captureDeltaTime;
                bool now = capture > 0f;
                if (now != filming || now && !Mathf.Approximately(capture, step))
                {
                    baseNow = Read();
                    filming = now;
                    step = capture;
                    baseFrame = Time.frameCount;
                    baseReal = Time.unscaledTime;
                }
                return Read();
            }
        }

        static float Read() => filming
            ? baseNow + (Time.frameCount - baseFrame) * step
            : baseNow + (Time.unscaledTime - baseReal);
    }
}
