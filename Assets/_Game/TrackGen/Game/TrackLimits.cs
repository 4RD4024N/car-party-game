using CarParty.Modes;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>Track limits for the room's circuit (<see cref="LapCircuit.Beyond"/>), read from the generated track's bands.</summary>
    static class TrackLimits
    {
        // a wheel's centre this far past the line still has its tyre on the paint
        const float TyreHalf = 0.18f;

        static TrackSurfaceMap map;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            map = null;
            LapCircuit.Beyond = Beyond;
            Fx.RoadPuddles.Place = Place;
        }

        static bool Place(Vector3 point, out float side, out float along)
        {
            side = along = 0f;
            if (!map || map.SampleCount == 0) map = Object.FindAnyObjectByType<TrackSurfaceMap>();
            return map && map.TryGetPlace(point, out side, out along);
        }

        static bool Beyond(LapCircuit circuit, Vector3 point)
        {
            if (!map || map.SampleCount == 0) map = Object.FindAnyObjectByType<TrackSurfaceMap>();
            // past the barriers (the pit lane) or no track: not judged
            if (!map || !map.TryGetBand(point, out var band, out float lateral, out int sample)) return false;
            if (!Off(band)) return false;
            return Off(map.BandAt(sample, lateral - Mathf.Sign(lateral) * TyreHalf));
        }

        // F1: the white line is the track; kerb, grass, gravel and run-off are not
        static bool Off(BandType band) => band is BandType.Kerb or BandType.Grass or BandType.Gravel or BandType.Runoff;
    }
}
