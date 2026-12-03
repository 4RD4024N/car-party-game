using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CarParty.Core;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CarParty.EditorTools
{
    public static class ParkingImporter
    {
        const string Source="ArtSource/Parking/UnityExport";
        const string Art="Assets/_Game/Art/Parking";
        const string Map="Assets/_Game/Scenes/Maps/Map_Parking.unity";
        const string Playground="Assets/_Game/Scenes/Playground.unity";
        const string Report="output/parking-unity";
        [Serializable] class Manifest { public MaterialInfo[] materials; public GroupInfo[] groups; public BayInfo[] bays; public StartInfo[] starts; }
        [Serializable] class MaterialInfo { public string name,texture; public float[] color,emissionColor; public float metallic,roughness,emission,tileSize; }
        [Serializable] class GroupInfo { public string name; public int bayId; public bool collision; }
        [Serializable] class MeshInfo { public string name,material; public float[] vertices,normals; public int[] triangles; }
        [Serializable] class BayInfo { public int id; public float[] position,into; }
        [Serializable] class StartInfo { public float[] position,forward; }
        static Vector3 V(float[] f,int i=0)=>new(f[i],f[i+1],f[i+2]);
        static Color ColorOf(float[] v)=>new(v[0],v[1],v[2],v.Length>3?v[3]:1);
        static string Safe(string s)=>string.Concat(s.Select(c=>char.IsLetterOrDigit(c)||c=='_'||c=='-'?c:'_'));
        static string Hierarchy(Transform t)=>t.parent?Hierarchy(t.parent)+"/"+t.name:t.name;

        [MenuItem("Car Party/Maps/Parking/Import Mall and Open Scene", priority = 30)]
        public static void Import()
        {
            try { Build(); }
            catch(Exception e) {Directory.CreateDirectory(Report);File.WriteAllText(Report+"/error.txt",e.ToString());Debug.LogException(e);throw;}
        }
        static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play mode before importing.");
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Source+"/manifest.json"));
            if(manifest.bays.Length!=144 || manifest.bays.Select(b=>b.id).Distinct().Count()!=144)throw new InvalidOperationException("Expected 144 unique bays.");
            Directory.CreateDirectory(Art+"/Meshes");Directory.CreateDirectory(Art+"/Materials");Directory.CreateDirectory(Report);
            AssetDatabase.Refresh();
            var shader=Shader.Find("CarParty/Workshop Lit");if(!shader)throw new InvalidOperationException("Missing environment shader.");
            var mats=new Dictionary<string,Material>();
            foreach(var info in manifest.materials)
            {
                string path=Art+"/Materials/"+Safe(info.name)+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,path);}
                mat.shader=shader;mat.SetColor("_BaseColor",ColorOf(info.color));mat.SetFloat("_Metallic",info.metallic);
                mat.SetFloat("_Smoothness",1-info.roughness);mat.SetColor("_EmissionColor",ColorOf(info.emissionColor)*info.emission);
                mat.SetFloat("_TileSize",info.tileSize);mat.SetFloat("_UseTexture",string.IsNullOrEmpty(info.texture)?0:1);
                bool satinFloor=info.name=="Floor | satin concrete";
                mat.SetFloat("_RoughMin",satinFloor?.35f:.65f);mat.SetFloat("_RoughMax",satinFloor?.64f:.95f);mat.SetFloat("_BumpDistance",string.IsNullOrEmpty(info.texture)?0:.012f);
                mat.SetFloat("_Cull",(float)CullMode.Off);
                if(!string.IsNullOrEmpty(info.texture))
                {
                    string tp=Art+"/Textures/"+info.texture;
                    var ti=(TextureImporter)AssetImporter.GetAtPath(tp);ti.wrapMode=TextureWrapMode.Repeat;ti.anisoLevel=4;ti.SaveAndReimport();
                    mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
                    if(!mat.GetTexture("_BaseMap"))throw new InvalidOperationException("Missing texture "+tp);
                }
                EditorUtility.SetDirty(mat);mats.Add(info.name,mat);
            }
            var pg=SceneManager.GetSceneByPath(Playground);
            if(!pg.isLoaded)pg=EditorSceneManager.OpenScene(Playground,OpenSceneMode.Additive);
            var mode=pg.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ParkingMode>(true)).Single();
            var data=new SerializedObject(mode);var origin=data.FindProperty("center").vector3Value;
            var old=SceneManager.GetSceneByPath(Map);
            if(old.isLoaded && old.isDirty)throw new InvalidOperationException("Save the existing parking scene before regenerating it.");
            if(old.isLoaded)EditorSceneManager.CloseScene(old,true);
            for(int i=SceneManager.sceneCount-1;i>=0;i--)
            {
                var partial=SceneManager.GetSceneAt(i);
                if(string.IsNullOrEmpty(partial.path) && partial.GetRootGameObjects().Any(g=>g.name=="MallParking_144" && g.GetComponent<ParkingHallView>()))
                    EditorSceneManager.CloseScene(partial,true);
            }
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
            var root=new GameObject("MallParking_144");root.transform.position=origin;
            var hall=root.AddComponent<ParkingHallView>();hall.Bays=new ParkingHallView.Bay[manifest.bays.Length];
            var indicators=new List<Renderer>[manifest.bays.Length];for(int i=0;i<manifest.bays.Length;i++)indicators[i]=new List<Renderer>();
            int triangles=0;
            foreach(var group in manifest.groups)
            {
                var info=JsonUtility.FromJson<MeshInfo>(File.ReadAllText(Source+"/"+group.name+".json"));
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Art+"/Meshes/"+group.name+".asset");
                if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,Art+"/Meshes/"+group.name+".asset");}
                mesh.Clear();mesh.name=group.name;mesh.indexFormat=IndexFormat.UInt32;
                var positions=new Vector3[info.vertices.Length/3];var normals=new Vector3[positions.Length];
                for(int i=0;i<positions.Length;i++){positions[i]=V(info.vertices,i*3);normals[i]=V(info.normals,i*3);}
                mesh.vertices=positions;mesh.normals=normals;mesh.triangles=info.triangles;mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);triangles+=info.triangles.Length/3;
                var go=new GameObject(group.name);go.transform.SetParent(root.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=mats[info.material];
                r.shadowCastingMode=ShadowCastingMode.TwoSided;
                var props=new MaterialPropertyBlock();props.SetVector("_TextureOrigin",origin);r.SetPropertyBlock(props);
                if(group.bayId>=0)indicators[group.bayId].Add(r);
                if(group.collision)go.AddComponent<MeshCollider>().sharedMesh=mesh;
            }
            // A closed visual gate is also a solid gameplay barrier. The decorative ramp is inaccessible.
            Box(root.transform,"RampEntryCollision",new Vector3(67.8f,2,-11),new Vector3(.45f,4,8));
            foreach(var b in manifest.bays)
            {
                if(indicators[b.id].Count==0)throw new InvalidOperationException("Missing indicator "+b.id);
                hall.Bays[b.id]=new ParkingHallView.Bay{position=V(b.position),into=V(b.into),indicators=indicators[b.id].ToArray()};
            }
            hall.Starts=manifest.starts.Select(p=>new ParkingHallView.StartPose{position=V(p.position),forward=V(p.forward)}).ToArray();
            for(int i=0;i<hall.Bays.Length;i++)hall.ShowState(i,0);
            var lighting=root.AddComponent<ParkingLighting>();
            string skyPath=Art+"/Materials/ParkingSky.mat";var sky=AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if(!sky){sky=new Material(Shader.Find("Skybox/Procedural"));AssetDatabase.CreateAsset(sky,skyPath);}
            sky.SetColor("_SkyTint",new Color(.57f,.47f,.43f));sky.SetColor("_GroundColor",new Color(.32f,.34f,.36f));sky.SetFloat("_Exposure",1f);sky.SetFloat("_AtmosphereThickness",1.45f);
            lighting.Skybox=sky;
            var sun=new GameObject("LateAfternoonSun").AddComponent<Light>();sun.transform.SetParent(root.transform,false);
            sun.type=LightType.Directional;sun.color=new Color(1,.68f,.42f);sun.intensity=1.65f;sun.shadows=LightShadows.Soft;
            sun.transform.rotation=Quaternion.Euler(16,-35,0);sun.shadowBias=.03f;lighting.Sun=sun;
            foreach(float offset in new[]{0f,45f})foreach(float z in new[]{-57f,-35f,-11f,11f})foreach(float x in new[]{-12f,0f,12f})
            {
                var lamp=new GameObject("CeilingLight").AddComponent<Light>();lamp.transform.SetParent(root.transform,false);
                lamp.transform.localPosition=new Vector3(offset+x,5.05f,z);lamp.type=LightType.Point;lamp.intensity=4;lamp.range=14;
                lamp.color=new Color(.8f,.9f,1);lamp.shadows=LightShadows.None;
            }
            var lobbyLamp=new GameObject("LobbyWarmLight").AddComponent<Light>();
            lobbyLamp.transform.SetParent(root.transform,false);lobbyLamp.transform.localPosition=new Vector3(22.5f,4.6f,24);
            lobbyLamp.type=LightType.Point;lobbyLamp.color=new Color(1,.78f,.52f);lobbyLamp.intensity=5;lobbyLamp.range=10;
            BuildEntranceAccent(root.transform);
            lighting.Apply();
            var links=new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>{new(){target=Hierarchy(mode.transform),component=$"{typeof(ParkingMode).FullName}, {typeof(ParkingMode).Assembly.GetName().Name}",field="hall",values=new Object[]{hall}}});
            data.FindProperty("mapScene").stringValue="Map_Parking"; /* mapScenes kept: the mall is one of several (PrototypeBuilder.ParkMaps) */ data.FindProperty("hall").objectReferenceValue=null;data.ApplyModifiedPropertiesWithoutUndo();
            var camera=new GameObject("EditorPreviewCamera").AddComponent<Camera>();camera.gameObject.tag="EditorOnly";camera.enabled=false;
            camera.transform.position=origin+new Vector3(-17,2.7f,-8);camera.transform.LookAt(origin+new Vector3(12,2.5f,-20));camera.fieldOfView=74;camera.farClipPlane=400;camera.clearFlags=CameraClearFlags.Skybox;
            Validate(hall,origin);
            ParkingDecalBuilder.Build(root);
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,Map);EditorSceneManager.SaveScene(pg);
            var builds=EditorBuildSettings.scenes.ToList();var entry=builds.FirstOrDefault(b=>b.path==Map);
            if(entry==null)builds.Add(new EditorBuildSettingsScene(Map,true));else entry.enabled=true;EditorBuildSettings.scenes=builds.ToArray();
            EditorApplication.ExecuteMenuItem("File/Save Project");
            Capture(camera,Report+"/parking-unity.png");
            var savedPosition=camera.transform.position;var savedRotation=camera.transform.rotation;
            camera.transform.position=origin+new Vector3(22.5f,2.6f,12);camera.transform.LookAt(origin+new Vector3(22.5f,2.8f,25));
            Capture(camera,Report+"/parking-entrance.png");
            camera.transform.position=origin+new Vector3(20,2.4f,-65);camera.transform.LookAt(origin+new Vector3(10,-1,-110));
            Capture(camera,Report+"/parking-exterior.png");
            camera.transform.SetPositionAndRotation(savedPosition,savedRotation);
            Selection.activeGameObject=root;
            if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.LookAt(camera.transform.position+camera.transform.forward*18,camera.transform.rotation,18);
            File.WriteAllText(Report+"/import-result.txt",$"PASS {DateTime.UtcNow:O}\nScene loaded: {scene.name}\nParkingMode.MapScene: {mode.MapScene}\nBays: {hall.Bays.Length}\nSpawns: {hall.Starts.Length}\nMesh groups: {manifest.groups.Length}\nTriangles: {triangles}\nMaterials: {mats.Count}\nStatic floor, barrier and runtime binding validation: PASS\n");
            Debug.Log("[CarParty] Parking mall loaded and connected: 144 bays, 8 spawns, occupancy indicators, colliders and skybox.");
        }
        static void BuildEntranceAccent(Transform root)
        {
            var rig = new GameObject("EntranceLightingAccent").transform;
            rig.SetParent(root, false);
            foreach (float z in new[] { -11f, 10f })
                AccentLight(rig, "AisleSoftFill", new Vector3(22.5f, 4.4f, z), new Color(.76f,.86f,1f), 5f);
            AccentLight(rig, "EntranceWarmFill", new Vector3(22.5f, 3.8f, 21f), new Color(1f,.78f,.54f), 7f);

            var charcoal = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Materials/Rubber___charcoal.mat");
            var metal = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Materials/Galvanised_steel.mat");
            var teal = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Materials/Zone_A___signature.mat");
            AccentBox(rig, "EntranceWayfindingSign", new Vector3(22.5f,4.35f,15.5f), new Vector3(4.8f,.72f,.12f), charcoal);
            foreach (float x in new[] {20.7f,24.3f})
                AccentBox(rig, "SignHanger", new Vector3(x,5.05f,15.5f), new Vector3(.045f,.72f,.045f), metal);
            AccentBox(rig, "SignColorBand", new Vector3(22.5f,4.665f,15.425f), new Vector3(4.7f,.06f,.018f), teal);
            var label = new GameObject("EntranceLabel");
            label.transform.SetParent(rig, false);
            label.transform.localPosition = new Vector3(22.5f,4.35f,15.42f);
            var text = label.AddComponent<TextMesh>();
            label.AddComponent<CarParty.Localization.LocTextMesh>().Key = "sign.parking.entrance"; text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
            text.fontSize = 64; text.characterSize = .075f; text.color = new Color(1f,.95f,.8f);
        }
        static void AccentLight(Transform root, string name, Vector3 position, Color color, float intensity)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false);
            go.transform.localPosition = position; go.transform.localRotation = Quaternion.Euler(90f,0f,0f);
            var light = go.AddComponent<Light>(); light.type = LightType.Spot; light.spotAngle = 105f;
            light.innerSpotAngle = 60f; light.color = color; light.intensity = intensity; light.range = 8f;
            light.shadows = LightShadows.None; light.lightmapBakeType = LightmapBakeType.Realtime;
        }
        static void AccentBox(Transform root, string name, Vector3 position, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
            go.transform.SetParent(root, false); go.transform.localPosition = position; go.transform.localScale = size;
            Object.DestroyImmediate(go.GetComponent<Collider>()); go.GetComponent<Renderer>().sharedMaterial = material;
        }
        static void Box(Transform root,string name,Vector3 position,Vector3 size)
        {var go=new GameObject(name);go.transform.SetParent(root,false);go.transform.localPosition=position;go.AddComponent<BoxCollider>().size=size;}
        static void Validate(ParkingHallView hall,Vector3 origin)
        {
            Physics.SyncTransforms();
            foreach(var spawn in hall.Starts)
                if(!Physics.Raycast(origin+spawn.position+Vector3.up,Vector3.down,out var hit,3) || Mathf.Abs(hit.point.y-origin.y)>.06f)
                    throw new InvalidOperationException("Spawn has no floor: "+spawn.position);
            foreach(var bay in hall.Bays)
                if(!Physics.Raycast(origin+bay.position+Vector3.up*.5f,Vector3.down,out _,1))throw new InvalidOperationException("Bay floor missing.");
            if(!Physics.Raycast(origin+new Vector3(65,1,-11),Vector3.right,5))throw new InvalidOperationException("Ramp barrier is not solid.");
            foreach(float x in new[]{-18f,22.5f,63f})
            {
                if(!Physics.Raycast(origin+new Vector3(x,1,-23),Vector3.down,out _,2))throw new InvalidOperationException("Join floor missing.");
                if(Physics.Raycast(origin+new Vector3(x,1,-20),Vector3.back,6))throw new InvalidOperationException("Old perimeter blocks the join.");
            }
            var test=new GameObject("ParkingBindingValidation");
            try
            {
                var mode=test.AddComponent<ParkingMode>();
                typeof(ParkingMode).GetField("hall",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(mode,hall);
                mode.PrepareRound();
                for(int i=0;i<8;i++)if(Vector3.Distance(mode.GetSpawnPose(i).position,origin+hall.Starts[i].position)>.001f)throw new InvalidOperationException("Spawn binding mismatch.");
                var count=((System.Collections.ICollection)typeof(ParkingMode).GetField("bays",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(mode)).Count;
                if(count!=hall.Bays.Length)throw new InvalidOperationException("Runtime did not bind all 144 targets.");
            }
            finally
            {
                Object.DestroyImmediate(test);
                var marks=hall.transform.Find("ParkingRoundMarks");if(marks)Object.DestroyImmediate(marks.gameObject);
            }
        }
        static void Capture(Camera camera,string path)
        {
            var target=new RenderTexture(1440,900,24);var previous=RenderTexture.active;camera.targetTexture=target;
            try
            {
                camera.Render();RenderTexture.active=target;var image=new Texture2D(1440,900,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,1440,900),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());Object.DestroyImmediate(image);
            }
            finally {camera.targetTexture=null;RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);}
        }
    }
}
