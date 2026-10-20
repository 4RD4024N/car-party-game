using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Scopes the indoor lighting to this additive map, restoring the shared outdoor scene on unload.</summary>
    public class WorkshopLighting : MonoBehaviour
    {
        readonly List<Light> outdoorLights = new();
        readonly List<(Camera camera, CameraClearFlags flags, Color color)> cameras = new();
        Material skybox;
        Light sun;
        AmbientMode ambientMode;
        Color sky, equator, ground;
        SphericalHarmonicsL2 probe;
        bool fog, applied;

        void Start()
        {
            // The merged lightProbes object can still be null after an additive load.
            // Tetrahedralize the newly loaded scene data rather than guarding on that old merged object.
            var hall=GetComponent<DynoHallView>();
            if(Application.isPlaying && hall && hall.BakedPlayerCount>0)
                LightProbes.Tetrahedralize();
        }

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            skybox=RenderSettings.skybox;sun=RenderSettings.sun;
            ambientMode=RenderSettings.ambientMode;
            sky=RenderSettings.ambientSkyColor;equator=RenderSettings.ambientEquatorColor;ground=RenderSettings.ambientGroundColor;
            probe=RenderSettings.ambientProbe;fog=RenderSettings.fog;
            foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if(light.enabled && light.type==LightType.Directional && !light.transform.IsChildOf(transform))
                {outdoorLights.Add(light);light.enabled=false;}
            foreach(var camera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if(camera.enabled && !camera.orthographic)
                {
                    cameras.Add((camera,camera.clearFlags,camera.backgroundColor));
                    camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.1f,.12f,.14f);
                }
            RenderSettings.skybox=null;RenderSettings.fog=false;
            foreach(var light in GetComponentsInChildren<Light>())
                if(light.type==LightType.Directional) {RenderSettings.sun=light;break;}
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.18f,.21f,.25f);
            RenderSettings.ambientEquatorColor=new Color(.12f,.11f,.095f);
            RenderSettings.ambientGroundColor=new Color(.06f,.055f,.045f);
            var ambient=new SphericalHarmonicsL2();ambient.AddAmbientLight(new Color(.12f,.11f,.095f));
            RenderSettings.ambientProbe=ambient;
            applied=true;
        }

        void OnDisable()
        {
            if(!applied)return;
            foreach(var light in outdoorLights) if(light)light.enabled=true;
            foreach(var entry in cameras) if(entry.camera)
            {entry.camera.clearFlags=entry.flags;entry.camera.backgroundColor=entry.color;}
            RenderSettings.skybox=skybox;RenderSettings.sun=sun;RenderSettings.ambientMode=ambientMode;
            RenderSettings.ambientSkyColor=sky;RenderSettings.ambientEquatorColor=equator;RenderSettings.ambientGroundColor=ground;
            RenderSettings.ambientProbe=probe;RenderSettings.fog=fog;
            outdoorLights.Clear();cameras.Clear();applied=false;
        }
    }
}
