using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace CarParty.EditorTools
{
    /// <summary>Precomputes one closed workshop per player count, preserving the shared modular art.</summary>
    [InitializeOnLoad]
    public static class WorkshopBaker
    {
        const string Source="Assets/_Game/Scenes/Maps/Map_Dyno.unity";
        const string Folder="Assets/_Game/Scenes/Maps/DynoLayouts";
        const string Report="output/workshop-unity/baked";
        const string QueueKey="CarParty.WorkshopBakeQueue";
        const string CurrentKey="CarParty.WorkshopBakeCurrent";
        const string AllKey="CarParty.WorkshopBakeAll";
        static string MapPath(int count)=>Folder+$"/Map_Dyno_{count:00}.unity";

        static WorkshopBaker()
        {
            Lightmapping.bakeCompleted-=Completed;
            Lightmapping.bakeCompleted+=Completed;
        }

        [MenuItem("Car Party/Workshop/Bake Three Player Lighting Preview")]
        public static void BakeThree()=>Begin(new[]{3},false);

        [MenuItem("Car Party/Workshop/Bake All Player Layouts and Connect Game")]
        public static void BakeAll()=>Begin(new[]{3,1,2,4,5,6,7,8},true);

        [MenuItem("Car Party/Workshop/Finalize Baked Probe Bindings")]
        public static void FinalizeProbeBindings()
        {
            if(Lightmapping.isRunning || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Wait for baking / Play mode to finish.");
            for(int count=1;count<=8;count++)
            {
                var scene=EditorSceneManager.OpenScene(MapPath(count),OpenSceneMode.Single);
                var hall=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<DynoHallView>(true)).Single();
                BindReflection(hall,count);
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();EditorApplication.ExecuteMenuItem("File/Save Project");
            EditorSceneManager.OpenScene(MapPath(3),OpenSceneMode.Single);
        }

        static void BindReflection(DynoHallView hall,int count)
        {
            var cube=AssetDatabase.LoadAssetAtPath<Cubemap>(Folder+$"/WorkshopReflection_{count:00}.exr");
            if(!cube)throw new InvalidOperationException("Missing baked room cubemap "+count);
            // An explicit scene reference survives additive loading independently of Unity's lighting-data cache.
            hall.WorkshopReflection.customBakedTexture=cube;
            hall.WorkshopReflection.mode=ReflectionProbeMode.Custom;
        }

        [MenuItem("Car Party/Workshop/Compare Baked Material Lighting")]
        public static void CompareMaterials()
        {
            var hall=Object.FindFirstObjectByType<DynoHallView>();
            if(!hall || hall.BakedPlayerCount==0)throw new InvalidOperationException("Open a baked workshop first.");
            var saved=new Dictionary<MeshRenderer,Material[]>();var created=new List<Material>();
            Capture(hall,Report+"/material-custom.png");
            try
            {
                foreach(var renderer in hall.GetComponentsInChildren<MeshRenderer>())
                {
                    var materials=renderer.sharedMaterials;
                    if(!materials.Any(m=>m && m.shader.name=="CarParty/Workshop Lit" && m.renderQueue<3000))continue;
                    saved.Add(renderer,materials);
                    renderer.sharedMaterials=materials.Select(old=>
                    {
                        var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));created.Add(mat);
                        mat.SetColor("_BaseColor",old.GetFloat("_UseTexture")>.5f?Color.white:old.GetColor("_BaseColor"));
                        mat.SetTexture("_BaseMap",old.GetTexture("_BaseMap"));
                        mat.SetFloat("_Metallic",old.GetFloat("_Metallic"));mat.SetFloat("_Smoothness",old.GetFloat("_Smoothness"));
                        mat.SetColor("_EmissionColor",old.GetColor("_EmissionColor"));mat.EnableKeyword("_EMISSION");
                        return mat;
                    }).ToArray();
                }
                Capture(hall,Report+"/material-standard.png");
            }
            finally{foreach(var entry in saved)entry.Key.sharedMaterials=entry.Value;foreach(var mat in created)Object.DestroyImmediate(mat);}
        }

        static void Begin(int[] queue,bool all)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
                throw new InvalidOperationException("Stop Play mode or wait for the active bake.");
            Directory.CreateDirectory(Folder);Directory.CreateDirectory(Report);AssetDatabase.Refresh();
            File.WriteAllText(Report+"/progress.txt",$"{DateTime.UtcNow:O} Started GPU bake queue.\n");
            SessionState.SetString(QueueKey,string.Join(",",queue));SessionState.SetBool(AllKey,all);
            SessionState.SetInt(CurrentKey,0);
            Next();
        }

        static void Next()
        {
            string queue=SessionState.GetString(QueueKey,"");
            if(string.IsNullOrEmpty(queue))
            {
                if(SessionState.GetBool(AllKey,false)) ConnectGame();
                File.AppendAllText(Report+"/progress.txt",$"{DateTime.UtcNow:O} Queue complete.\n");
                return;
            }
            var parts=queue.Split(',');int count=int.Parse(parts[0]);
            SessionState.SetString(QueueKey,string.Join(",",parts.Skip(1)));
            SessionState.SetInt(CurrentKey,count);
            try
            {
                var scene=EditorSceneManager.OpenScene(Source,OpenSceneMode.Single);
                var hall=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<DynoHallView>(true)).Single();
                hall.Configure(count);hall.PreviewCount=count;hall.BakedPlayerCount=count;
                ConfigureBake(hall);
                EditorSceneManager.SaveScene(scene,MapPath(count));
                AssetDatabase.SaveAssets();
                File.AppendAllText(Report+"/progress.txt",$"{DateTime.UtcNow:O} Baking {count} players.\n");
                if(!Lightmapping.BakeAsync()) throw new InvalidOperationException("Unity could not start the workshop bake.");
            }
            catch(Exception e)
            {
                SessionState.SetString(QueueKey,"");SessionState.SetInt(CurrentKey,0);
                File.AppendAllText(Report+"/progress.txt",$"FAILED: {e}\n");Debug.LogException(e);
            }
        }

        static bool Dynamic(Transform node,DynoHallView hall)
        {
            if(node.GetComponent<TextMesh>())return true;
            if(node.name.StartsWith("Qte") || node.IsChildOf(hall.TimerFill))return true;
            foreach(var bay in hall.Bays)
            {
                if(node.IsChildOf(bay.RearRoller)||node.IsChildOf(bay.FrontRoller)||node.IsChildOf(bay.FanRotor))return true;
                if(node==bay.BarFill||node==bay.PeakMarker||node==bay.StripLeft.transform||node==bay.StripRight.transform)return true;
            }
            return false;
        }

        static void ConfigureBake(DynoHallView hall)
        {
            foreach(var renderer in hall.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool transparent=renderer.sharedMaterials.Any(m=>m && m.renderQueue>=3000);
                bool dynamic=Dynamic(renderer.transform,hall)||transparent;
                var flags=GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
                flags &= ~(StaticEditorFlags.ContributeGI|StaticEditorFlags.BatchingStatic|StaticEditorFlags.ReflectionProbeStatic);
                if(!dynamic)flags|=StaticEditorFlags.ContributeGI|StaticEditorFlags.ReflectionProbeStatic;
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,flags);
                renderer.receiveGI=dynamic?ReceiveGI.LightProbes:ReceiveGI.Lightmaps;
                renderer.scaleInLightmap=renderer.name.Contains("steel")||renderer.name.Contains("aluminium")?.4f:1f;
                renderer.stitchLightmapSeams=true;
                foreach(var mat in renderer.sharedMaterials)
                    if(mat && mat.shader.name=="CarParty/Workshop Lit")
                    {mat.SetVector("_TextureOrigin",hall.transform.position);EditorUtility.SetDirty(mat);}
                if(PrefabUtility.IsPartOfPrefabInstance(renderer))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.gameObject);
                }
            }
            foreach(var light in hall.GetComponentsInChildren<Light>(true))
            {
                light.lightmapBakeType=light.type==LightType.Directional||light.name=="WarmFront" ? LightmapBakeType.Mixed:LightmapBakeType.Baked;
                light.bounceIntensity=1.6f;
                light.shadowRadius=.28f;
                // Match the source's broad pendant diffusers with actual baked area emitters.
                if(light.name=="WarmRear" || light.name=="EndWarmFill")
                {
                    light.type=LightType.Rectangle;
                    light.areaSize=light.name=="WarmRear"?new Vector2(.8f,.8f):new Vector2(1.2f,.8f);
                    light.intensity=light.name=="WarmRear"?12f:8f;
                    light.shadows=LightShadows.Soft;
                }
                else if(light.name=="WarmFront")light.intensity*=1.5f;
                if(light.type==LightType.Spot)light.shadowCustomResolution=512;
            }
            // Overlapping ceiling panels spread neutral fill across the aisles and end rooms.
            var fillRoot=new GameObject("BroadCeilingFill").transform;
            fillRoot.SetParent(hall.transform,false);
            int fillColumns=Mathf.CeilToInt(hall.BuildingWidth/4.6f);
            float fillSpacing=hall.BuildingWidth/fillColumns;
            for(int column=0;column<fillColumns;column++)
            foreach(float z in new[]{-3.5f,3.5f})
            {
                var fill=new GameObject($"CeilingFill_{column}_{z}").AddComponent<Light>();
                fill.transform.SetParent(fillRoot,false);
                fill.transform.localPosition=new Vector3(-hall.BuildingWidth*.5f+fillSpacing*(column+.5f),5.8f,z);
                fill.transform.localRotation=Quaternion.Euler(90f,0f,0f);
                fill.type=LightType.Rectangle;
                fill.areaSize=new Vector2(fillSpacing*.8f,3f);
                fill.color=new Color(1f,.94f,.85f);
                fill.intensity=3f;
                fill.range=16f;
                fill.lightmapBakeType=LightmapBakeType.Baked;
                fill.shadows=LightShadows.Soft;
                fill.bounceIntensity=1.6f;
            }
            var probes=new GameObject("WorkshopBakedLightProbes").AddComponent<LightProbeGroup>();
            probes.transform.SetParent(hall.transform,false);
            var positions=new List<Vector3>();
            float half=hall.BuildingWidth*.5f-.7f;
            int columns=Mathf.CeilToInt(half*2/4f);
            for(int column=0;column<=columns;column++)
            foreach(float z in new[]{-6f,-2f,2f,6f})
            foreach(float y in new[]{.55f,1.8f,4.5f})positions.Add(new Vector3(Mathf.Lerp(-half,half,(float)column/columns),y,z));
            probes.probePositions=positions.ToArray();
            hall.WorkshopReflection.mode=ReflectionProbeMode.Baked;
            hall.WorkshopReflection.resolution=256;hall.WorkshopReflection.farClipPlane=70;
            var settings=AssetDatabase.LoadAssetAtPath<LightingSettings>(Folder+"/WorkshopLighting.lighting");
            if(!settings){settings=new LightingSettings{name="WorkshopLighting"};AssetDatabase.CreateAsset(settings,Folder+"/WorkshopLighting.lighting");}
            settings.bakedGI=true;settings.realtimeGI=false;
            // The native Apple Silicon editor supports the GPU backend, not Progressive CPU.
            settings.lightmapper=LightingSettings.Lightmapper.ProgressiveGPU;
            settings.mixedBakeMode=MixedLightingMode.Shadowmask;
            settings.directionalityMode=LightmapsMode.CombinedDirectional;
            settings.lightmapResolution=10;settings.lightmapMaxSize=1024;settings.lightmapPadding=3;
            settings.directSampleCount=32;settings.indirectSampleCount=128;settings.environmentSampleCount=64;
            settings.maxBounces=4;settings.ao=true;settings.aoMaxDistance=.3f;settings.aoExponentIndirect=.4f;settings.aoExponentDirect=0;
            settings.filteringMode=LightingSettings.FilterMode.Auto;
            Lightmapping.lightingSettings=settings;
            RenderSettings.skybox=null;RenderSettings.fog=false;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.18f,.21f,.25f);
            RenderSettings.ambientEquatorColor=new Color(.12f,.11f,.095f);
            RenderSettings.ambientGroundColor=new Color(.06f,.055f,.045f);
            EditorUtility.SetDirty(settings);
        }

        static void Completed()
        {
            if(SessionState.GetInt(CurrentKey,0)>0)EditorApplication.delayCall+=SaveCompleted;
        }

        static void SaveCompleted()
        {
            int count=SessionState.GetInt(CurrentKey,0);SessionState.SetInt(CurrentKey,0);
            var scene=SceneManager.GetSceneByPath(MapPath(count));
            if(!scene.isLoaded || !Lightmapping.lightingDataAsset || LightmapSettings.lightmaps.Length==0)
            {
                SessionState.SetString(QueueKey,"");
                File.AppendAllText(Report+"/progress.txt",$"FAILED: {count}-player bake produced no lightmap data.\n");
                Debug.LogError("[CarParty] Workshop bake produced no lightmaps.");return;
            }
            var hall=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<DynoHallView>(true)).Single();
            var envelope=hall.GetComponentsInChildren<MeshRenderer>().Where(r=>r.shadowCastingMode==ShadowCastingMode.ShadowsOnly).ToArray();
            // Mirrors should see the actual ceiling, although the gameplay camera looks through it.
            try
            {
                foreach(var renderer in envelope)renderer.shadowCastingMode=ShadowCastingMode.On;
                Lightmapping.BakeReflectionProbe(hall.WorkshopReflection,Folder+$"/WorkshopReflection_{count:00}.exr");
            }
            finally {foreach(var renderer in envelope)renderer.shadowCastingMode=ShadowCastingMode.ShadowsOnly;}
            BindReflection(hall,count);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            int mapped=hall.GetComponentsInChildren<MeshRenderer>().Count(r=>r.lightmapIndex>=0&&r.lightmapIndex<LightmapSettings.lightmaps.Length);
            File.AppendAllText(Report+"/progress.txt",$"{DateTime.UtcNow:O} SAVED {count}: {LightmapSettings.lightmaps.Length} lightmaps, {mapped} mapped renderers, {LightmapSettings.lightProbes?.count??0} probes.\n");
            Capture(hall,Report+$"/layout-{count}.png");
            EditorApplication.delayCall+=Next;
        }

        public static void Capture(DynoHallView hall,string path)
        {
            var go=new GameObject("BakedWorkshopPreview");var camera=go.AddComponent<Camera>();
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.075f,.09f,.105f);
            camera.nearClipPlane=.1f;camera.farClipPlane=150;camera.fieldOfView=48;
            float distance=Mathf.Max(20,hall.BuildingWidth*.78f);
            camera.transform.position=hall.transform.position+new Vector3(distance*.08f,distance*.42f,-distance);
            camera.transform.LookAt(hall.transform.position+new Vector3(0,2.2f,1));
            var target=RenderTexture.GetTemporary(1440,900,24,RenderTextureFormat.ARGB32);
            var old=RenderTexture.active;var image=new Texture2D(1440,900,TextureFormat.RGB24,false);
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1440,900),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(image);Object.DestroyImmediate(go);}
        }

        static void ConnectGame()
        {
            for(int count=1;count<=8;count++)
                if(!File.Exists(MapPath(count)))throw new InvalidOperationException("Missing baked layout "+count);
            var scene=EditorSceneManager.OpenScene("Assets/_Game/Scenes/Playground.unity",OpenSceneMode.Single);
            var mode=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<DynoMode>(true)).Single();
            var data=new SerializedObject(mode);var maps=data.FindProperty("mapScenes");maps.arraySize=8;
            for(int i=0;i<8;i++)maps.GetArrayElementAtIndex(i).stringValue=$"Map_Dyno_{i+1:00}";
            data.FindProperty("bakedPlayerLayouts").boolValue=true;data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene);
            var builds=EditorBuildSettings.scenes.ToList();
            for(int count=1;count<=8;count++)if(!builds.Any(s=>s.path==MapPath(count)))builds.Add(new EditorBuildSettingsScene(MapPath(count),true));
            EditorBuildSettings.scenes=builds.ToArray();
            EditorApplication.ExecuteMenuItem("File/Save Project");
            EditorSceneManager.OpenScene(MapPath(3),OpenSceneMode.Single);
            Debug.Log("[CarParty] All eight workshop layouts baked; the host now selects the baked scene by player count.");
        }
    }
}
