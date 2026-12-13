using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Where in its revs an engine pulls: what makes a gear change worth something, and each engine pull its own way.</summary>
    public readonly struct EngineCharacter
    {
        /// <summary>Revs (0..1) it pulls hardest at, and how much of that is missing far below them.</summary>
        public readonly float PeakRevs, Peaky;

        public EngineCharacter(float peakRevs, float peaky)
        {
            PeakRevs = peakRevs;
            Peaky = peaky;
        }

        public static EngineCharacter Of(EngineSound engine) => engine switch
        {
            EngineSound.Electric => new(0.5f, 0f),
            EngineSound.Diesel => new(0.55f, 0.16f),
            EngineSound.V8 => new(0.68f, 0.14f),
            EngineSound.Sport => new(0.84f, 0.22f),
            EngineSound.Buzzy => new(0.86f, 0.24f),
            EngineSound.V10 => new(0.9f, 0.28f),
            _ => new(0.78f, 0.18f),
        };

        /// <summary>Share (..1) of the engine's full pull at these revs.</summary>
        public float Pull(float revs)
        {
            float off = revs < PeakRevs ? (PeakRevs - revs) / 0.5f : (revs - PeakRevs) / 0.45f;
            return 1f - Peaky * Mathf.Clamp01(off * off);
        }
    }
}
