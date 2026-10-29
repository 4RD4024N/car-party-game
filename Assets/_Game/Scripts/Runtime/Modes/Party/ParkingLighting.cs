using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CarParty.Modes
{
    /// <summary>Applies this additive map's daylight without leaking it into other modes.</summary>
    public sealed class ParkingLighting : MonoBehaviour
    {
        public Material Skybox;
        public Light Sun;
        Material previousSkybox;
        Light previousSun;
        AmbientMode previousMode;
        Color previousSky, previousEquator, previousGround;
        SphericalHarmonicsL2 previousProbe;
        bool previousFog, applied;
        LightProbes previousLightProbes;
        readonly List<Light> disabled = new();
        readonly List<(Camera camera, CameraClearFlags flags)> cameras = new();
        void Start()
        {
            // Additive loading does not rebuild the merged probe tetrahedra automatically.
            // The merged lightProbes object can still be null until this call.
            if (!Application.isPlaying) return;
            // Read this additive scene's baked probes without changing the session's
            // active scene (disconnect reloads that scene).
            var activeScene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(gameObject.scene);
            var parkingProbes = LightmapSettings.lightProbes;
            SceneManager.SetActiveScene(activeScene);
            if (parkingProbes) LightmapSettings.lightProbes = parkingProbes;
            Apply();
            LightProbes.Tetrahedralize();
        }
        void OnEnable()
        {
            if (!Application.isPlaying) return;
            previousLightProbes = LightmapSettings.lightProbes;
            previousSkybox=RenderSettings.skybox;previousSun=RenderSettings.sun;
            previousMode=RenderSettings.ambientMode;previousSky=RenderSettings.ambientSkyColor;
            previousEquator=RenderSettings.ambientEquatorColor;previousGround=RenderSettings.ambientGroundColor;
            previousProbe=RenderSettings.ambientProbe;previousFog=RenderSettings.fog;
            foreach(var l in FindObjectsByType<Light>())
                if(l.enabled && l.type==LightType.Directional && l!=Sun)
                { disabled.Add(l); l.enabled=false; }
            foreach(var c in FindObjectsByType<Camera>())
                if(c.enabled && !c.orthographic) {cameras.Add((c,c.clearFlags));c.clearFlags=CameraClearFlags.Skybox;}
            Apply(); applied=true;
        }
        public void Apply()
        {
            RenderSettings.skybox=Skybox;RenderSettings.sun=Sun;RenderSettings.fog=false;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.42f,.5f,.62f);
            RenderSettings.ambientEquatorColor=new Color(.27f,.3f,.33f);
            RenderSettings.ambientGroundColor=new Color(.13f,.14f,.14f);
            var probe=new SphericalHarmonicsL2();probe.AddAmbientLight(new Color(.28f,.31f,.35f));RenderSettings.ambientProbe=probe;
        }
        void OnDisable()
        {
            if(!applied)return;
            LightmapSettings.lightProbes = previousLightProbes;
            foreach(var l in disabled)if(l)l.enabled=true;
            foreach(var c in cameras)if(c.camera)c.camera.clearFlags=c.flags;
            RenderSettings.skybox=previousSkybox;RenderSettings.sun=previousSun;RenderSettings.ambientMode=previousMode;
            RenderSettings.ambientSkyColor=previousSky;RenderSettings.ambientEquatorColor=previousEquator;
            RenderSettings.ambientGroundColor=previousGround;RenderSettings.ambientProbe=previousProbe;RenderSettings.fog=previousFog;
            disabled.Clear();cameras.Clear();applied=false;
        }
    }
}
