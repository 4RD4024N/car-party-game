using CarParty.Fx;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>The biome's venue air as the game's map atmosphere: sun, fog, ambient and sky while the camera is at the track.</summary>
    public static class TrackVenueAtmosphere
    {
        const string Name = "Atmosphere";

        public static void Apply(TrackGenerator generator)
        {
            var venueRoot = generator.transform.Find($"{TrackGenerator.GeneratedRootName}/{TrackGenerator.VenueRootName}");
            var air = generator.Venue?.atmosphere;
            if (!venueRoot || air == null || !air.enabled) return;
            var old = venueRoot.Find(Name);
            if (old) Object.DestroyImmediate(old.gameObject);

            var go = new GameObject(Name);
            go.transform.SetParent(venueRoot, false);
            go.hideFlags = venueRoot.gameObject.hideFlags;
            var atmosphere = go.AddComponent<DriftAtmosphere>();
            atmosphere.Configure(air.sunAngles, air.sunColour, air.sunIntensity, air.fogColour, air.fogDensity, air.skyColour,
                air.ambientSky, air.ambientEquator, air.ambientGround, air.ambientIntensity);
            // the whole land: a lap and its surroundings can be a couple of kilometres across
            atmosphere.Within(4000f).ClearToSky().Glow(air.glow);
            if (System.Enum.TryParse(air.sky.ToString(), out SkyStyle style)) atmosphere.Sky(style);
        }
    }
}
