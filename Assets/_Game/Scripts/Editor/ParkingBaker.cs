using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace CarParty.EditorTools
{
    [InitializeOnLoad] public static class ParkingBaker
    {
        const string Folder="Assets/_Game/Scenes/Maps/ParkingPreview";
        const string MapScenePath="Assets/_Game/Scenes/Maps/Map_Parking.unity";
        const string ProductionSettingsPath="Assets/_Game/Scenes/Maps/ParkingProduction.lighting";
        const string Key="CarParty.ParkingDraftBake";
        const string ProdKey="CarParty.ParkingProductionBake";
        const string Report="output/parking-unity";

        static ParkingBaker()
        {
            Lightmapping.bakeCompleted -= Completed;
            Lightmapping.bakeCompleted += Completed;
        }

        public static void CapturePreview()
        {
            var hall = Object.FindFirstObjectByType<ParkingHallView>();
            if (!hall)
            {
                var scene = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Single);
                hall = Object.FindFirstObjectByType<ParkingHallView>();
            }
            if (!hall) return;

            var camera = hall.gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).First();
            Capture(camera, Report + "/parking-baked-production.png");

            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab"));
            car.name = "TemporaryProbePreviewCar";
            foreach (var behaviour in car.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled = false;
            car.transform.position = hall.transform.position + new Vector3(0, 0.65f, -11);
            car.transform.rotation = Quaternion.Euler(0, 90, 0);
            foreach (var renderer in car.GetComponentsInChildren<Renderer>())
            {
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }

            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            camera.transform.position = car.transform.position + new Vector3(-9, 4, 0);
            camera.transform.LookAt(car.transform.position + Vector3.up);
            Capture(camera, Report + "/parking-baked-production-car.png");
            camera.transform.SetPositionAndRotation(position, rotation);
            Object.DestroyImmediate(car);

            Debug.Log("[CarParty] Parking Preview captured successfully to " + Report);
        }

        [MenuItem("Car Party/Maps/Parking/Bake Lighting", priority = 31)]
        public static void BakeProduction()
        {
            if (Lightmapping.isRunning || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Finish baking or Play mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes first.");

            Directory.CreateDirectory(Report);
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Single);
            var hall = Object.FindFirstObjectByType<ParkingHallView>();
            if (!hall) throw new InvalidOperationException("ParkingHallView not found in " + MapScenePath);

            // Clean previous lighting rig if any
            var oldRig = hall.transform.Find("ParkingLightingRig");
            if (oldRig) Object.DestroyImmediate(oldRig.gameObject);
            var rig = new GameObject("ParkingLightingRig");
            rig.transform.SetParent(hall.transform, false);

            // 1. Generate / verify secondary UVs and static GI flags on renderers
            foreach (var r in hall.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name.StartsWith("Indicator_"))
                {
                    var dynFlags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                    dynFlags &= ~(StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, dynFlags);
                    r.receiveGI = ReceiveGI.LightProbes;
                    continue;
                }

                var filter = r.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                var mesh = filter.sharedMesh;

                // Ensure secondary UVs are generated
                UnwrapParam.SetDefaults(out var uv);
                uv.packMargin = 0.015f;
                Unwrapping.GenerateSecondaryUVSet(mesh, uv);
                EditorUtility.SetDirty(mesh);

                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
                r.receiveGI = ReceiveGI.Lightmaps;
                r.scaleInLightmap = r.name.StartsWith("Exterior") ? 0.15f : (r.name.Contains("Floor") ? 1.0f : 0.8f);
                r.stitchLightmapSeams = true;
            }

            // 2. Configure Directional Sun for warm exterior punch & indirect bounce
            var sun = hall.transform.Find("LateAfternoonSun")?.GetComponent<Light>();
            if (!sun)
            {
                var sunGo = new GameObject("LateAfternoonSun");
                sunGo.transform.SetParent(hall.transform, false);
                sun = sunGo.AddComponent<Light>();
            }
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.72f, 0.48f);
            sun.intensity = 2.0f;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.shadows = LightShadows.Soft;
            // The roof should fully block direct sun; indirect light keeps the hall visible.
            sun.shadowStrength = 1f;
            sun.shadowBias = 0.025f;
            sun.bounceIntensity = 1.4f;
            sun.transform.rotation = Quaternion.Euler(16f, -35f, 0f);

            var parkingLighting = hall.GetComponent<ParkingLighting>();
            if (parkingLighting) parkingLighting.Sun = sun;

            // 3. Configure Ceiling lights & rectangular area fills for realistic light pools
            var ceilingFillsNode = new GameObject("CeilingAreaFills");
            ceilingFillsNode.transform.SetParent(rig.transform, false);

            var ceilingLights = hall.GetComponentsInChildren<Light>().Where(l => l.name == "CeilingLight").ToArray();
            foreach (var ceiling in ceilingLights)
            {
                ceiling.type = LightType.Spot;
                ceiling.spotAngle = 145f;
                ceiling.innerSpotAngle = 90f;
                ceiling.color = new Color(0.88f, 0.94f, 1.0f);
                ceiling.intensity = 5.0f;
                ceiling.range = 16f;
                ceiling.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ceiling.lightmapBakeType = LightmapBakeType.Mixed;
                ceiling.shadows = LightShadows.Soft;
                ceiling.shadowStrength = 0.85f;
                ceiling.shadowBias = 0.04f;
                ceiling.shadowNormalBias = 0.2f;
                ceiling.shadowResolution = LightShadowResolution.Medium;

                // Baked rectangular luminaire area light
                var fillGo = new GameObject("LuminaireAreaFill");
                fillGo.transform.SetParent(ceilingFillsNode.transform, false);
                fillGo.transform.localPosition = ceiling.transform.localPosition;
                fillGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                var fill = fillGo.AddComponent<Light>();
                fill.type = LightType.Rectangle;
                fill.areaSize = new Vector2(6f, 2.5f);
                fill.color = new Color(0.9f, 0.95f, 1.0f);
                fill.intensity = 6.0f;
                fill.range = 18f;
                fill.lightmapBakeType = LightmapBakeType.Baked;
                fill.shadows = LightShadows.Soft;
                fill.bounceIntensity = 1.2f;
            }

            // 4. Lobby warm light
            var lobby = hall.transform.Find("LobbyWarmLight")?.GetComponent<Light>();
            if (lobby)
            {
                lobby.type = LightType.Point;
                lobby.color = new Color(1.0f, 0.82f, 0.55f);
                lobby.intensity = 6.5f;
                lobby.range = 14f;
                lobby.lightmapBakeType = LightmapBakeType.Baked;
                lobby.shadows = LightShadows.Soft;
                lobby.bounceIntensity = 1.2f;
            }

            // 5. Reflection Probes across aisles with box projection
            var reflectionNode = new GameObject("ReflectionProbes");
            reflectionNode.transform.SetParent(rig.transform, false);

            foreach (float x in new[] { -5f, 22.5f, 50f })
            foreach (float z in new[] { -38f, 2f })
            {
                var pGo = new GameObject($"ReflectionProbe_{x}_{z}");
                pGo.transform.SetParent(reflectionNode.transform, false);
                pGo.transform.localPosition = new Vector3(x, 2.5f, z);

                var p = pGo.AddComponent<ReflectionProbe>();
                p.mode = ReflectionProbeMode.Baked;
                p.resolution = 256;
                // Cover the southern bays down to z=-69, including a full blend margin.
                // Keep the baked capture position; extend only its influence/projection box.
                p.size = new Vector3(46f, 7f, z < 0 ? 64f : 48f);
                p.center = new Vector3(0f, 0f, z < 0 ? -8f : 0f);
                p.boxProjection = true;
                p.blendDistance = 4f;
                p.farClipPlane = 200f;
                p.hdr = true;
                p.clearFlags = ReflectionProbeClearFlags.Skybox;
            }

            // 6. Comprehensive Light Probe Grid for dynamic cars
            var probeGo = new GameObject("LightProbeGrid");
            probeGo.transform.SetParent(rig.transform, false);
            var probeGroup = probeGo.AddComponent<LightProbeGroup>();

            var points = new List<Vector3>();
            for (float x = -18f; x <= 65f; x += 6f)
            for (float z = -64f; z <= 20f; z += 7f)
            foreach (float y in new[] { 0.45f, 1.3f, 2.3f, 4.2f })
                points.Add(new Vector3(x, y, z));
            probeGroup.probePositions = points.ToArray();

            // 7. Global Volume for Post-Processing
            var volGo = new GameObject("ParkingGlobalVolume");
            volGo.transform.SetParent(rig.transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;

            string profilePath = "Assets/_Game/Art/Parking/ParkingVolumeProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (!profile)
            {
                if (File.Exists("Assets/Settings/SampleSceneProfile.asset"))
                {
                    AssetDatabase.CopyAsset("Assets/Settings/SampleSceneProfile.asset", profilePath);
                    profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
                }
            }
            if (profile) vol.sharedProfile = profile;

            // 8. High Quality Lighting Settings
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(ProductionSettingsPath);
            if (!settings)
            {
                settings = new LightingSettings { name = "ParkingProduction" };
                AssetDatabase.CreateAsset(settings, ProductionSettingsPath);
            }
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.directionalityMode = LightmapsMode.CombinedDirectional;
            settings.lightmapResolution = 6f;
            settings.lightmapMaxSize = 2048;
            settings.lightmapPadding = 4;
            settings.directSampleCount = 32;
            settings.indirectSampleCount = 128;
            settings.environmentSampleCount = 64;
            settings.maxBounces = 3;
            settings.ao = true;
            settings.aoMaxDistance = 1.3f;
            settings.aoExponentIndirect = 1.0f;
            settings.aoExponentDirect = 0.6f;
            settings.filteringMode = LightingSettings.FilterMode.Auto;

            Lightmapping.lightingSettings = settings;

            if (parkingLighting) parkingLighting.Apply();

            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            SessionState.SetBool(ProdKey, true);
            File.WriteAllText(Report + "/bake-result.txt", "RUNNING PRODUCTION " + DateTime.UtcNow.ToString("O"));

            if (!Lightmapping.BakeAsync())
            {
                SessionState.SetBool(ProdKey, false);
                throw new InvalidOperationException("Production bake could not start.");
            }

            Debug.Log($"[CarParty] Parking Production bake started: {points.Count} probes, 6 reflection probes, 24 area fills.");
        }

        public static void Begin()
        {
            if(Lightmapping.isRunning||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Finish baking or Play mode first.");
            for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Save open scenes first.");
            Directory.CreateDirectory(Folder);Directory.CreateDirectory(Report);AssetDatabase.Refresh();
            var scene=EditorSceneManager.OpenScene("Assets/_Game/Scenes/Maps/Map_Parking.unity",OpenSceneMode.Single);
            EditorSceneManager.SaveScene(scene,Folder+"/ParkingLightingPreview.unity");
            var hall=Object.FindFirstObjectByType<ParkingHallView>();
            foreach(var r in hall.GetComponentsInChildren<MeshRenderer>())
            {
                if(r.name.StartsWith("Indicator_"))continue;
                var filter=r.GetComponent<MeshFilter>();
                // Keep draft UVs separate from the game's imported mesh assets.
                var mesh=Object.Instantiate(filter.sharedMesh);mesh.name=filter.sharedMesh.name+"_DraftUV";
                UnwrapParam.SetDefaults(out var uv);uv.packMargin=.015f;Unwrapping.GenerateSecondaryUVSet(mesh,uv);
                string path=Folder+"/"+mesh.name+".asset";
                var previous=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(previous){EditorUtility.CopySerialized(mesh,previous);Object.DestroyImmediate(mesh);mesh=previous;}else AssetDatabase.CreateAsset(mesh,path);
                filter.sharedMesh=mesh;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.ContributeGI|StaticEditorFlags.ReflectionProbeStatic);
                r.receiveGI=ReceiveGI.Lightmaps;r.scaleInLightmap=r.name.StartsWith("Exterior")?.08f:.5f;
                r.stitchLightmapSeams=true;
            }
            foreach(var l in hall.GetComponentsInChildren<Light>())
            {
                l.lightmapBakeType=l.type==LightType.Directional?LightmapBakeType.Mixed:LightmapBakeType.Baked;
                l.shadows=LightShadows.Soft;l.bounceIntensity=1.2f;
            }
            foreach(var ceiling in hall.GetComponentsInChildren<Light>().Where(l=>l.name=="CeilingLight").ToArray())
            {
                var fill=new GameObject("DraftBroadCeilingFill").AddComponent<Light>();fill.transform.SetParent(hall.transform,false);
                fill.transform.localPosition=ceiling.transform.localPosition;fill.transform.localRotation=Quaternion.Euler(90,0,0);
                fill.type=LightType.Rectangle;fill.areaSize=new Vector2(6,3);fill.intensity=4;fill.color=new Color(.86f,.92f,1);
                fill.range=18;fill.lightmapBakeType=LightmapBakeType.Baked;fill.shadows=LightShadows.Soft;
            }
            var probes=new GameObject("ParkingDraftLightProbes").AddComponent<LightProbeGroup>();probes.transform.SetParent(hall.transform,false);
            var points=new List<Vector3>();
            for(float x=-18;x<=63;x+=9)for(float z=-64;z<=20;z+=12)foreach(float y in new[]{.6f,1.8f,4.5f})points.Add(new Vector3(x,y,z));
            probes.probePositions=points.ToArray();
            foreach(float x in new[]{0f,45f})foreach(float z in new[]{0f,-46f})
            {
                var p=new GameObject("ParkingDraftReflection").AddComponent<ReflectionProbe>();p.transform.SetParent(hall.transform,false);p.transform.localPosition=new Vector3(x,2.5f,z);
                p.mode=ReflectionProbeMode.Baked;p.resolution=128;p.size=new Vector3(45,6,46);p.center=new Vector3(0,.5f,0);p.boxProjection=true;p.farClipPlane=180;p.hdr=true;
            }
            var settings=AssetDatabase.LoadAssetAtPath<LightingSettings>(Folder+"/ParkingDraft.lighting");
            if(!settings){settings=new LightingSettings();AssetDatabase.CreateAsset(settings,Folder+"/ParkingDraft.lighting");}
            settings.bakedGI=true;settings.realtimeGI=false;settings.lightmapper=LightingSettings.Lightmapper.ProgressiveGPU;
            settings.mixedBakeMode=MixedLightingMode.Shadowmask;settings.directionalityMode=LightmapsMode.CombinedDirectional;
            settings.lightmapResolution=2;settings.lightmapMaxSize=1024;settings.lightmapPadding=3;
            settings.directSampleCount=16;settings.indirectSampleCount=32;settings.environmentSampleCount=16;settings.maxBounces=2;
            settings.ao=true;settings.aoMaxDistance=.4f;settings.aoExponentIndirect=.5f;settings.aoExponentDirect=0;
            settings.filteringMode=LightingSettings.FilterMode.Auto;Lightmapping.lightingSettings=settings;
            hall.GetComponent<ParkingLighting>().Apply();EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
            SessionState.SetBool(Key,true);File.WriteAllText(Report+"/bake-result.txt","RUNNING "+DateTime.UtcNow.ToString("O"));
            if(!Lightmapping.BakeAsync()){SessionState.SetBool(Key,false);throw new InvalidOperationException("Draft bake could not start.");}
        }
        static void Completed()
        {
            if (SessionState.GetBool(ProdKey, false))
            {
                SessionState.SetBool(ProdKey, false);
                EditorApplication.delayCall += SaveProduction;
                return;
            }

            if(!SessionState.GetBool(Key,false))return;
            SessionState.SetBool(Key,false);EditorApplication.delayCall+=Save;
        }

        static void SaveProduction()
        {
            var hall = Object.FindFirstObjectByType<ParkingHallView>();
            if (!hall || hall.gameObject.scene.path != MapScenePath) return;

            var count = LightmapSettings.lightmaps.Length;
            EditorSceneManager.MarkSceneDirty(hall.gameObject.scene);
            EditorSceneManager.SaveScene(hall.gameObject.scene);
            AssetDatabase.SaveAssets();

            var camera = hall.gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).First();
            Capture(camera, Report + "/parking-baked-production.png");

            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab"));
            car.name = "TemporaryProbePreviewCar";
            foreach (var behaviour in car.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled = false;
            car.transform.position = hall.transform.position + new Vector3(0, 0.65f, -11);
            car.transform.rotation = Quaternion.Euler(0, 90, 0);
            foreach (var renderer in car.GetComponentsInChildren<Renderer>())
            {
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }

            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            camera.transform.position = car.transform.position + new Vector3(-9, 4, 0);
            camera.transform.LookAt(car.transform.position + Vector3.up);
            Capture(camera, Report + "/parking-baked-production-car.png");
            camera.transform.SetPositionAndRotation(position, rotation);
            Object.DestroyImmediate(car);

            string reportText = $"{(count > 0 ? "PASS" : "FAILED")} {DateTime.UtcNow:O}\n" +
                                $"Production Map_Parking baked!\n" +
                                $"Lightmaps: {count}\n" +
                                $"Light probes: {LightmapSettings.lightProbes?.count}\n";
            File.WriteAllText(Report + "/bake-result.txt", reportText);
            Debug.Log("[CarParty] Parking Production bake saved successfully! " + reportText);
        }

        static void Save()
        {
            var hall=Object.FindFirstObjectByType<ParkingHallView>();
            if(!hall||hall.gameObject.scene.path!=Folder+"/ParkingLightingPreview.unity")return;
            var count=LightmapSettings.lightmaps.Length;
            EditorSceneManager.MarkSceneDirty(hall.gameObject.scene);EditorSceneManager.SaveScene(hall.gameObject.scene);AssetDatabase.SaveAssets();
            var camera=hall.gameObject.scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Camera>(true)).First();
            Capture(camera,Report+"/parking-baked-draft.png");
            var car=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab"));
            car.name="TemporaryProbePreviewCar";
            foreach(var behaviour in car.GetComponentsInChildren<MonoBehaviour>())behaviour.enabled=false;
            car.transform.position=hall.transform.position+new Vector3(0,.65f,-11);car.transform.rotation=Quaternion.Euler(0,90,0);
            foreach(var renderer in car.GetComponentsInChildren<Renderer>()){renderer.lightProbeUsage=LightProbeUsage.BlendProbes;renderer.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;}
            var position=camera.transform.position;var rotation=camera.transform.rotation;
            camera.transform.position=car.transform.position+new Vector3(-9,4,0);camera.transform.LookAt(car.transform.position+Vector3.up);
            Capture(camera,Report+"/parking-baked-car.png");
            camera.transform.SetPositionAndRotation(position,rotation);Object.DestroyImmediate(car);
            File.WriteAllText(Report+"/bake-result.txt",$"{(count>0?"PASS":"FAILED")} {DateTime.UtcNow:O}\nDraft only; game map unchanged\nLightmaps: {count}\nLight probes: {LightmapSettings.lightProbes?.count}\n");
        }
        static void Capture(Camera camera,string path)
        {
            var uac = camera.GetComponent<UniversalAdditionalCameraData>();
            if (!uac) uac = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            uac.renderPostProcessing = true;
            uac.renderShadows = true;

            var rt=new RenderTexture(1440,900,24);var previous=RenderTexture.active;camera.targetTexture=rt;
            try{camera.Render();RenderTexture.active=rt;var im=new Texture2D(1440,900,TextureFormat.RGB24,false);im.ReadPixels(new Rect(0,0,1440,900),0,0);im.Apply();File.WriteAllBytes(path,im.EncodeToPNG());Object.DestroyImmediate(im);}
            finally{camera.targetTexture=null;RenderTexture.active=previous;rt.Release();Object.DestroyImmediate(rt);}
        }
    }
}
