using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// The generated port by day or by night, as the drift mode tossed it (<see cref="PortDaylight.Night"/>): its own air for
    /// each, and at night the floodlights, the lamp faces and the lighthouse's turning lamp.
    /// </summary>
    [DisallowMultipleComponent]
    public class HarbourNight : MonoBehaviour
    {
        static readonly int ZenithId = Shader.PropertyToID("_SkyZenith"), FoamId = Shader.PropertyToID("_FoamColor");

        [SerializeField] DriftAtmosphere day, night;
        [Tooltip("Lamp faces and lamps: there only at night.")]
        [SerializeField] GameObject[] nightOnly = System.Array.Empty<GameObject>();
        [SerializeField] Transform beam;
        [SerializeField] float beamDegreesPerSecond = 24f;
        [SerializeField] Renderer[] sea = System.Array.Empty<Renderer>();
        [SerializeField] Color seaByDay = new(0.33f, 0.56f, 0.86f), seaByNight = new(0.04f, 0.07f, 0.14f);
        [SerializeField] Color foamByDay = new(0.93f, 0.97f, 1f), foamByNight = new(0.2f, 0.27f, 0.4f);

        bool? shown;
        readonly List<Light> masts = new();

        public void Set(DriftAtmosphere day, DriftAtmosphere night, GameObject[] nightOnly, Transform beam, Renderer[] sea)
        {
            this.day = day;
            this.night = night;
            this.nightOnly = nightOnly;
            this.beam = beam;
            this.sea = sea;
        }

        void OnEnable()
        {
            shown = null;
            Show(PortDaylight.Night);
        }

        void Update()
        {
            Show(PortDaylight.Night);
            if (beam && shown == true) beam.localRotation = Quaternion.Euler(0f, PortClock.Now * beamDegreesPerSecond, 0f);
        }

        public void Show(bool dark)
        {
            if (shown == dark) return;
            shown = dark;
            // the one leaving puts the light back before the other takes it over
            var (off, on) = dark ? (day, night) : (night, day);
            if (off) off.enabled = false;
            if (on) on.enabled = true;
            foreach (var thing in nightOnly)
                if (thing) thing.SetActive(dark);
            masts.Clear();
            var floodlights = transform.Find($"{TrackGenerator.GeneratedRootName}/{TrackGenerator.VenueRootName}/Floodlights");
            if (floodlights) masts.AddRange(floodlights.GetComponentsInChildren<Light>(true));
            foreach (var light in masts) light.enabled = dark;
            var block = new MaterialPropertyBlock();
            foreach (var water in sea)
            {
                if (!water) continue;
                water.GetPropertyBlock(block);
                block.SetColor(ZenithId, dark ? seaByNight : seaByDay);
                block.SetColor(FoamId, dark ? foamByNight : foamByDay);
                water.SetPropertyBlock(block);
            }
        }
    }
}
