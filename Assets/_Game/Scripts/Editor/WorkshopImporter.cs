using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// <summary>Deterministic import of the evaluated WarmWorkshop_04 Blender modules.</summary>
    public static class WorkshopImporter
    {
        const string Root = "Assets/_Game";
        const string Art = Root + "/Art/Workshop";
        const string Prefabs = Root + "/Prefabs/Party/Workshop";
        const string Materials = Root + "/Materials/Workshop";
        const string Source = "ArtSource/Workshop/UnityExport";
        const string Map = Root + "/Scenes/Maps/Map_Dyno.unity";
        const string Playground = Root + "/Scenes/Playground.unity";
        public const string ReportFolder = "output/workshop-unity";

        [Serializable] class Manifest { public MaterialInfo[] materials; public ModuleInfo[] modules; }
        [Serializable] class ModuleInfo { public string name; public bool shadowOnly; }
        [Serializable] class MaterialInfo
        {
            public string name, texture;
            public float[] color, emissionColor;
            public float metallic, roughness, emission, alpha, tileSize, bump, roughMin, roughMax;
            public bool vertexAlpha;
        }
        [Serializable] class MeshInfo
        {
            public string name;
            public float[] vertices, normals, uv, colors;
            public SubmeshInfo[] submeshes;
        }
        [Serializable] class SubmeshInfo { public string material; public int[] triangles; }

        static string Safe(string value) => string.Concat(value.Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_'));
        static Color ColorOf(float[] v) => new(v[0], v[1], v[2], v.Length > 3 ? v[3] : 1);

        [MenuItem("Car Party/Maps/Workshop/Import Blender Modules and Build Dyno Scene", priority = 30)]
        public static void Import()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode before importing the workshop.");
            if (!File.Exists(Source + "/manifest.json")) throw new FileNotFoundException("Run ArtSource/Workshop/_build/export_unity.py in Blender first.");
            Directory.CreateDirectory(Art + "/Meshes");
            Directory.CreateDirectory(Materials);
            Directory.CreateDirectory(Prefabs);
            Directory.CreateDirectory(ReportFolder);
            AssetDatabase.Refresh();
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Source + "/manifest.json"));
            var materials = ImportMaterials(manifest.materials);
            foreach (var module in manifest.modules) ImportModule(module, materials);
            for (int i = 1; i <= 4; i++) BuildStation(i);
            BackupMap();
            BuildMap();
            AssetDatabase.SaveAssets();
            CaptureLayouts();
            File.WriteAllText(ReportFolder + "/import-result.txt", $"Imported {DateTime.UtcNow:O}\n{manifest.modules.Length} visual modules, {materials.Count} shared materials, 4 station variants.\nMap: {Map}\nLayouts: 1 through 8.\n");
            Debug.Log("[CarParty] Warm Workshop imported; Map_Dyno now uses fixed-size modules for 1–8 players.");
        }

        static Dictionary<string, Material> ImportMaterials(MaterialInfo[] infos)
        {
            var shader = Shader.Find("CarParty/Workshop Lit");
            if (!shader) throw new InvalidOperationException("Workshop Lit shader is missing.");
            var result = new Dictionary<string, Material>();
            foreach (var info in infos)
            {
                string path = Materials + "/" + Safe(info.name) + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
                material.shader = shader;
                material.name = Safe(info.name);
                var color = ColorOf(info.color);
                color.a = info.alpha;
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Metallic", info.metallic);
                material.SetFloat("_Smoothness", 1 - info.roughness);
                material.SetColor("_EmissionColor", ColorOf(info.emissionColor) * info.emission);
                material.globalIlluminationFlags=info.emission>0 ? MaterialGlobalIlluminationFlags.BakedEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                material.SetFloat("_VertexAlpha", info.vertexAlpha ? 1 : 0);
                material.SetFloat("_UseTexture", string.IsNullOrEmpty(info.texture) ? 0 : 1);
                material.SetFloat("_TileSize", info.tileSize);
                material.SetFloat("_BumpDistance", info.bump);
                material.SetFloat("_RoughMin", info.roughMin);
                material.SetFloat("_RoughMax", info.roughMax);
                if (!string.IsNullOrEmpty(info.texture))
                {
                    string texturePath = Art + "/Textures/" + info.texture;
                    var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                    if (importer)
                    {
                        importer.wrapMode = TextureWrapMode.Repeat;
                        importer.anisoLevel = 4;
                        importer.maxTextureSize = 2048;
                        importer.SaveAndReimport();
                    }
                    material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
                    if (!material.GetTexture("_BaseMap")) throw new InvalidOperationException("Missing texture: " + texturePath);
                }
                bool transparent = info.vertexAlpha || info.alpha < .99f;
                material.SetFloat("_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
                material.SetFloat("_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                material.SetFloat("_ZWrite", transparent ? 0 : 1);
                material.SetFloat("_Cull", (float)(transparent ? CullMode.Off : CullMode.Back));
                material.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
                material.renderQueue = transparent ? 3000 : 2000;
                EditorUtility.SetDirty(material);
                result.Add(info.name, material);
            }
            return result;
        }

        static void ImportModule(ModuleInfo module, Dictionary<string, Material> materials)
        {
            string name=module.name;
            var data = JsonUtility.FromJson<MeshInfo>(File.ReadAllText(Source + "/" + name + ".json"));
            var root = new GameObject(name);
            try
            {
                foreach (var part in data.submeshes)
                {
                    string meshPath = Art + "/Meshes/" + Safe(name + "_" + part.material) + ".asset";
                    var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if (!mesh) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, meshPath); }
                    mesh.Clear();
                    mesh.name = Safe(name + "_" + part.material);
                    var remap = new Dictionary<int, int>();
                    var vertices = new List<Vector3>();
                    var normals = new List<Vector3>();
                    var uv = new List<Vector2>();
                    var colors = new List<Color>();
                    var indices = new int[part.triangles.Length];
                    for (int j = 0; j < indices.Length; j++)
                    {
                        int old = part.triangles[j];
                        if (!remap.TryGetValue(old, out int index))
                        {
                            index = vertices.Count;
                            remap.Add(old, index);
                            vertices.Add(new Vector3(data.vertices[old*3], data.vertices[old*3+1], data.vertices[old*3+2]));
                            normals.Add(new Vector3(data.normals[old*3], data.normals[old*3+1], data.normals[old*3+2]));
                            uv.Add(new Vector2(data.uv[old*2], data.uv[old*2+1]));
                            colors.Add(new Color(data.colors[old*4], data.colors[old*4+1], data.colors[old*4+2], data.colors[old*4+3]));
                        }
                        indices[j] = index;
                    }
                    mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                    mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetColors(colors);
                    mesh.SetTriangles(indices, 0); mesh.RecalculateBounds();
                    UnwrapParam.SetDefaults(out var unwrap);
                    unwrap.packMargin=.004f;
                    Unwrapping.GenerateSecondaryUVSet(mesh,unwrap);
                    EditorUtility.SetDirty(mesh);
                    var node = new GameObject(part.material);
                    node.transform.SetParent(root.transform, false);
                    node.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = node.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = materials[part.material];
                    renderer.shadowCastingMode = module.shadowOnly ? ShadowCastingMode.ShadowsOnly : renderer.sharedMaterial.renderQueue >= 3000 ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    renderer.receiveShadows = true;
                    renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                }
                PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/" + name + ".prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static GameObject Instantiate(string name, Transform parent, Vector3 position = default)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "/" + name + ".prefab");
            if (!prefab) throw new InvalidOperationException("Missing workshop prefab: " + name);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = position;
            return go;
        }

        static void Collider(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.AddComponent<BoxCollider>().size = size;
        }

        static void BuildStation(int variant)
        {
            var go = new GameObject($"DynoStation_{variant:00}");
            try
            {
                var bay = go.AddComponent<DynoBayView>();
                Instantiate($"Station_{variant:00}", go.transform);
                bay.RearRoller = new GameObject("RearAxleRollers").transform;
                bay.FrontRoller = new GameObject("FrontAxleRollers").transform;
                bay.RearRoller.SetParent(go.transform,false);bay.RearRoller.localPosition=new Vector3(0,.38f,-1.25f);
                bay.FrontRoller.SetParent(go.transform,false);bay.FrontRoller.localPosition=new Vector3(0,.38f,1.25f);
                // Two independently spinning drums per axle; never orbit the pair around a shared pivot.
                foreach (var roller in new[] { bay.RearRoller, bay.FrontRoller })
                {
                    foreach(float z in new[]{-.23f,.23f})
                    {
                        var drum=Instantiate("Roller",roller,new Vector3(0,0,z));
                        var collider=drum.AddComponent<CapsuleCollider>();
                        collider.direction=0;collider.radius=.23f;collider.height=2.35f;
                    }
                }
                bay.FanRotor = Instantiate("FanRotor", go.transform, new Vector3(0,1.3f,3.65f)).transform;
                Collider(go.transform, "DeckCollision", new Vector3(0,.18f,-.15f), new Vector3(2.9f,.28f,5.8f));
                var ramp = new GameObject("ApproachRampCollision");
                ramp.transform.SetParent(go.transform, false);
                var mesh = new Mesh { name = "WorkshopRampCollision" };
                mesh.vertices = new[] { new Vector3(-1.45f,.06f,-3.8f), new Vector3(1.45f,.06f,-3.8f), new Vector3(-1.45f,.31f,-3), new Vector3(1.45f,.31f,-3), new Vector3(-1.45f,.06f,-3), new Vector3(1.45f,.06f,-3) };
                mesh.triangles = new[] {0,2,1,1,2,3,0,4,2,1,3,5,4,3,2,4,5,3,0,1,5,0,5,4};
                string rampPath = Art + "/Meshes/RampCollision.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(rampPath);
                if (!existing) { AssetDatabase.CreateAsset(mesh, rampPath); existing = mesh; }
                else Object.DestroyImmediate(mesh);
                ramp.AddComponent<MeshCollider>().sharedMesh = existing;
                bay.NameLabel = ArenaKit.Label(go.transform,"PlayerName",new Vector3(0,4f,7.10f),Quaternion.identity,CarParty.Localization.Loc.T("mode.dyno.bay", ("a", variant)),.032f,new Color(.72f,.84f,.78f));
                bay.HpLabel = ArenaKit.Label(go.transform,"LiveHP",new Vector3(0,3.62f,7.09f),Quaternion.identity,"—",.036f,new Color(.3f,.9f,.8f));
                var fill = ArenaKit.Box(go.transform,"MeterFill",new Vector3(0,3.3f,7.09f),new Vector3(1.2f,.08f,.025f),new Color(.2f,.8f,.7f),collider:false);
                bay.BarFill = fill.transform; bay.BarRenderer = fill.GetComponent<Renderer>();
                var peak = ArenaKit.Box(go.transform,"Peak",new Vector3(0,3.4f,7.08f),new Vector3(1.32f,.025f,.025f),new Color(1,.75f,.25f),collider:false);
                bay.PeakMarker = peak.transform; bay.PeakRenderer = peak.GetComponent<Renderer>();
                var left = ArenaKit.Box(go.transform,"StatusLeft",new Vector3(-1.5f,.07f,0),new Vector3(.04f,.02f,4.8f),Color.cyan,collider:false);
                var right = ArenaKit.Box(go.transform,"StatusRight",new Vector3(1.5f,.07f,0),new Vector3(.04f,.02f,4.8f),Color.cyan,collider:false);
                bay.StripLeft = left.GetComponent<Renderer>(); bay.StripRight = right.GetComponent<Renderer>();
                PersistTransientMaterials(go);
                PrefabUtility.SaveAsPrefabAsset(go, Prefabs + $"/DynoStation_{variant:00}.prefab");
            }
            finally { Object.DestroyImmediate(go); }
        }

        static void PersistTransientMaterials(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mat = r.sharedMaterial;
                if (!mat || AssetDatabase.Contains(mat)) continue;
                string path = Materials + "/" + Safe(mat.name) + ".mat";
                var saved = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!saved) { saved = new Material(mat); AssetDatabase.CreateAsset(saved,path); }
                r.sharedMaterial = saved;
            }
        }

        static void BackupMap()
        {
            const string backup = "ArtSource/Workshop/Backups/Map_Dyno_before_modular.unity";
            if (File.Exists(Map) && !File.Exists(backup))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                File.Copy(Map, backup);
            }
        }

        static void BuildMap()
        {
            var playground = SceneManager.GetSceneByPath(Playground);
            bool closePlayground = !playground.isLoaded;
            if (closePlayground) playground = EditorSceneManager.OpenScene(Playground,OpenSceneMode.Additive);
            var mode = playground.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<DynoMode>(true)).Single();
            var data = new SerializedObject(mode);
            var oldMap = SceneManager.GetSceneByPath(Map);
            if (oldMap.isLoaded) EditorSceneManager.CloseScene(oldMap,true);
            for(int i=SceneManager.sceneCount-1;i>=0;i--)
            {
                var generated=SceneManager.GetSceneAt(i);
                if(generated.path.StartsWith(Root+"/Scenes/Maps/DynoLayouts/",StringComparison.Ordinal))
                    EditorSceneManager.CloseScene(generated,true);
            }
            var map = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(map);
            var root = new GameObject("WarmWorkshop_Modular");
            root.transform.position = data.FindProperty("center").vector3Value;
            var hall = root.AddComponent<DynoHallView>();
            hall.Bays = new DynoBayView[8]; hall.StructureSlices = new Transform[8];
            hall.RearColumns = new Transform[9]; hall.FrontColumns = new Transform[9];
            for (int i=0;i<8;i++)
            {
                hall.Bays[i] = Instantiate($"DynoStation_{i%4+1:00}",root.transform).GetComponent<DynoBayView>();
                hall.Bays[i].name = $"Station_{i+1:00}";
                var structure = Instantiate($"Structure_{i%4+1:00}",root.transform).transform;
                hall.StructureSlices[i] = structure;
                Collider(structure,"FloorCollision",new Vector3(0,-.14f,0),new Vector3(4.6f,.28f,16));
                Collider(structure,"RearWallCollision",new Vector3(0,2.35f,7.9f),new Vector3(4.6f,4.7f,.3f));
                Instantiate("Conduit",structure);
                Instantiate($"RoofOccluder_{i%4+1:00}",structure);
                AddLight(structure,"WarmFront",new Vector3(0,6.0f,-3.5f),Mathf.CorrelatedColorTemperatureToRGB(3200).gamma,24f,11f);
                AddLight(structure,"WarmRear",new Vector3(0,6.0f,3.4f),Mathf.CorrelatedColorTemperatureToRGB(3200).gamma,24f,11f);
                AddLight(structure,"WorkbenchTask",new Vector3(0,2.85f,6.6f),Mathf.CorrelatedColorTemperatureToRGB(3500).gamma,3f,4f);
            }
            for(int i=0;i<=8;i++)
            {
                hall.RearColumns[i]=Instantiate("BoundaryRear",root.transform).transform;
                hall.FrontColumns[i]=Instantiate("BoundaryFront",root.transform).transform;
            }
            hall.OfficeEnd=Instantiate("Office_End",root.transform).transform;
            hall.StorageEnd=Instantiate("Storage_End",root.transform).transform;
            Instantiate("Office_End_Occluder",hall.OfficeEnd);
            Instantiate("Storage_End_Occluder",hall.StorageEnd);
            foreach(var end in new[]{hall.OfficeEnd,hall.StorageEnd})
            {
                Collider(end,"EndFloorCollision",new Vector3(0,-.14f,0),new Vector3(4,.28f,16));
                Collider(end,"EndWallCollision",new Vector3(end==hall.OfficeEnd?-1.9f:1.9f,3.8f,0),new Vector3(.24f,7.6f,16));
                Collider(end,"EndRearCollision",new Vector3(0,3.8f,7.9f),new Vector3(4,7.6f,.3f));
                AddLight(end,"EndWarmFill",new Vector3(0,5.4f,1),Mathf.CorrelatedColorTemperatureToRGB(3400).gamma,8f,10f);
            }
            AddLight(hall.OfficeEnd,"OfficeInterior",new Vector3(-.5f,2.6f,4.8f),new Color(1,.72f,.4f),2f,5f);
            var key = new GameObject("RearWindowSunlight").AddComponent<Light>();
            key.transform.SetParent(root.transform,false);
            key.type=LightType.Directional; key.color=Mathf.CorrelatedColorTemperatureToRGB(6500); key.intensity=1.5f;
            key.transform.rotation=Quaternion.LookRotation(new Vector3(-.22f,-.65f,-1f));
            key.shadows=LightShadows.Soft; key.shadowBias=.02f; key.shadowNormalBias=.08f;key.shadowAngle=3f;
            root.AddComponent<WorkshopLighting>();
            var reflection=new GameObject("WorkshopReflection").AddComponent<ReflectionProbe>();
            reflection.transform.SetParent(root.transform,false);reflection.transform.localPosition=new Vector3(0,3.5f,0);
            reflection.mode=ReflectionProbeMode.Realtime;reflection.refreshMode=ReflectionProbeRefreshMode.ViaScripting;
            reflection.timeSlicingMode=ReflectionProbeTimeSlicingMode.NoTimeSlicing;reflection.resolution=128;
            reflection.boxProjection=true;reflection.hdr=true;reflection.clearFlags=ReflectionProbeClearFlags.SolidColor;
            reflection.backgroundColor=new Color(.22f,.24f,.26f);reflection.blendDistance=1;
            hall.WorkshopReflection=reflection;
            // Branding is fixed-size and rear-mounted; it fits even a one-bay building and clears the cars.
            var sign=Instantiate("Sign",root.transform,new Vector3(0,1.2f,10.8f));
            sign.name="WorkshopBranding";
            var ui=new GameObject("RoundDisplay").transform;
            ui.SetParent(root.transform,false);
            // A fixed-size 4.2m display fits above a single bay's screen.
            ArenaKit.Box(ui,"RoundDisplayBacking",root.transform.position+new Vector3(0,6.25f,7.22f),new Vector3(4.2f,1.9f,.12f),new Color(.025f,.035f,.04f),collider:false);
            hall.QteLeft=ArenaKit.Label(ui,"QteLeft",root.transform.position+new Vector3(0,6.87f,7.1f),Quaternion.identity,"♥ ♥ ♥   ·   " + CarParty.Localization.Loc.T("hud.dyno.gear", ("a", 1)) + "   ·   " + CarParty.Localization.Loc.T("hud.dyno.streak", ("a", 0)),.027f,new Color(.6f,.9f,.85f));
            hall.QteRight=ArenaKit.Label(ui,"QteRight",root.transform.position+new Vector3(0,5.88f,7.1f),Quaternion.identity,CarParty.Localization.Loc.T("hud.dyno.now", ("a", 0)) + "   ·   " + CarParty.Localization.Loc.T("hud.dyno.peak", ("a", 0)),.025f,new Color(1,.8f,.45f));
            hall.QteKeys=ArenaKit.Label(ui,"QteKeys",root.transform.position+hall.QteKeyPosition,Quaternion.identity,CarParty.Localization.Loc.T("hud.dyno.ready"),.05f,Color.white);
            hall.TimerWidth=3.5f;
            var timer=ArenaKit.Box(ui,"QteTimerFill",root.transform.position+hall.TimerPosition,new Vector3(hall.TimerWidth,.08f,.025f),new Color(.3f,.95f,.48f),collider:false);
            hall.TimerFill=timer.transform;hall.TimerRenderer=timer.GetComponent<Renderer>();
            hall.Configure(4);
            var links=new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>{new() {target=HierarchyPath(mode.transform),component=$"{typeof(DynoMode).FullName}, {typeof(DynoMode).Assembly.GetName().Name}",field="hall",values=new Object[]{hall}}});
            PersistTransientMaterials(root);
            RenderSettings.fog=false;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.11f,.14f,.18f);
            RenderSettings.ambientEquatorColor=new Color(.065f,.055f,.045f);
            RenderSettings.ambientGroundColor=new Color(.025f,.022f,.018f);
            var ambient = new SphericalHarmonicsL2();
            ambient.AddAmbientLight(new Color(.07f,.065f,.06f));
            RenderSettings.ambientProbe=ambient;
            EditorSceneManager.SaveScene(map,Map);
            data.FindProperty("mapScene").stringValue="Map_Dyno";
            data.FindProperty("mapScenes").arraySize=0;
            data.FindProperty("bakedPlayerLayouts").boolValue=false;
            data.FindProperty("hall").objectReferenceValue=null;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(playground);
            var builds=EditorBuildSettings.scenes.ToList();
            if(!builds.Any(s=>s.path==Map)) builds.Add(new EditorBuildSettingsScene(Map,true));
            else builds.Find(s=>s.path==Map).enabled=true;
            EditorBuildSettings.scenes=builds.ToArray();
            EditorApplication.ExecuteMenuItem("File/Save Project");
            if(closePlayground) EditorSceneManager.CloseScene(playground,true);
            Selection.activeGameObject=root;
        }

        static string HierarchyPath(Transform t) => t.parent ? HierarchyPath(t.parent)+"/"+t.name : t.name;

        static void AddLight(Transform parent,string name,Vector3 position,Color color,float intensity,float range)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=position;
            var light=go.AddComponent<Light>();light.type=LightType.Point;light.color=color;
            light.intensity=intensity;light.range=range;
            bool downlight=name.StartsWith("Warm") || name=="WorkbenchTask" || name=="EndWarmFill";
            if(downlight)
            {
                light.type=LightType.Spot;light.spotAngle=name=="WorkbenchTask"?105:80;
                light.innerSpotAngle=light.spotAngle*.65f;
                go.transform.localRotation=Quaternion.Euler(90,0,0);
            }
            light.shadows=name=="WarmFront"?LightShadows.Soft:LightShadows.None;
            light.shadowBias=.025f;light.shadowNormalBias=.1f;light.shapeRadius=.25f;
            if(downlight)light.shadowCustomResolution=512;
            light.lightmapBakeType=LightmapBakeType.Realtime;
        }

        public static void CaptureLayouts()
        {
            var scene=SceneManager.GetSceneByPath(Map);
            if(!scene.isLoaded) scene=EditorSceneManager.OpenScene(Map,OpenSceneMode.Additive);
            var hall=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<DynoHallView>(true)).Single();
            Directory.CreateDirectory(ReportFolder);
            var previous=hall.ActiveCount>0?hall.ActiveCount:4;
            var go=new GameObject("WorkshopPreviewCamera");
            SceneManager.MoveGameObjectToScene(go,scene);
            var camera=go.AddComponent<Camera>();
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.1f,.12f,.14f);
            camera.nearClipPlane=.1f;camera.farClipPlane=150;
            var target=RenderTexture.GetTemporary(1440,900,24,RenderTextureFormat.ARGB32);
            var old=RenderTexture.active;
            var texture=new Texture2D(1440,900,TextureFormat.RGB24,false);
            try
            {
                foreach(int count in new[]{1,2,3,4,5,6,7,8})
                {
                    hall.Configure(count);
                    if(hall.Bays.Count(b=>b.gameObject.activeSelf)!=count || hall.StructureSlices.Count(s=>s.gameObject.activeSelf)!=count)
                        throw new InvalidOperationException("Incorrect layout count: "+count);
                    foreach(var t in hall.GetComponentsInChildren<Transform>(true))
                        if(t.GetComponent<MeshFilter>() && t.GetComponent<Renderer>().sharedMaterial.shader.name=="CarParty/Workshop Lit" && t.lossyScale!=Vector3.one)
                            throw new InvalidOperationException("Scaled workshop geometry: "+t.name);
                    float dist=Mathf.Max(21,hall.BuildingWidth*.83f);
                    camera.transform.position=hall.transform.position+new Vector3(dist*.12f,dist*.48f,-dist);
                    camera.transform.LookAt(hall.transform.position+new Vector3(0,2.2f,1));
                    camera.fieldOfView=48;
                    camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                    texture.ReadPixels(new Rect(0,0,1440,900),0,0);texture.Apply();
                    File.WriteAllBytes(ReportFolder+$"/layout-{count}.png",texture.EncodeToPNG());
                }
            }
            finally
            {
                hall.Configure(previous);camera.targetTexture=null;RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(texture);Object.DestroyImmediate(go);
            }
        }
    }
}
