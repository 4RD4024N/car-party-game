using System.IO;
using UnityEditor;
using UnityEngine;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>
    /// The floodlights every map places, as prefabs: the model in one draw, a lamp face that glows at night and a lamp that
    /// lights the ground (TrackFloodlight). Mast: 27 m, round a circuit. Stand: 7 m, beside a corner or a yard.
    /// </summary>
    public static class FloodlightKit
    {
        const string Folder = "Assets/_Game/TrackGen/Prefabs/Floodlights", Meshes = Folder + "/Floodlights.asset";
        public const string MastPath = Folder + "/FloodlightMast.prefab", StandPath = Folder + "/FloodlightStand.prefab";

        [MenuItem("Car Party/Track Generator/Build Floodlight Prefabs")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            Make("Assets/_Game/TrackGen/Biomes/GulfNight/Models/GV_Floodlight.fbx", MastPath, 0, new Vector3(0f, 26f, 0.9f), 48f,
                new Color(1f, 0.94f, 0.82f), 900f, 80f, 95f, 340f);
            Make("Assets/_Game/Art/Drift/Prefabs/Individual/Floodlight.prefab", StandPath, 900, new Vector3(0f, 6.5f, 0.35f), 62f,
                new Color(1f, 0.88f, 0.7f), 110f, 25f, 112f, 170f);
            AssetDatabase.SaveAssets();
        }

        public static GameObject Mast => Load(MastPath);
        public static GameObject Stand => Load(StandPath);

        static GameObject Load(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab) return prefab;
            Build();
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static void Make(string model, string path, int most, Vector3 lampAt, float down, Color colour, float intensity, float range, float angle, float seenTo)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            var (whole, materials) = CoatBaker.Whole(AssetDatabase.LoadAssetAtPath<GameObject>(model));
            // the stand's diffusers are plain cream paint: they are the lamp
            var (mesh, coat) = CoatBaker.Bake(whole, materials, CoatBaker.Coat(), glow: m => m.name.Contains("diffuser") ? 2.4f : 0f);
            if (most > 0 && CoatBaker.Thinned(mesh, most) is { } near) mesh = near;
            var root = new GameObject(name);
            try
            {
                mesh.name = name;
                var far = most > 0 ? CoatBaker.Thinned(mesh, 260) : null;
                root.AddComponent<MeshFilter>().sharedMesh = CoatBaker.Store(mesh, Meshes);
                var renderer = root.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = coat;
                if (far)
                {
                    far.name = name + "_Far";
                    var copy = new GameObject("Far");
                    copy.transform.SetParent(root.transform, false);
                    copy.AddComponent<MeshFilter>().sharedMesh = CoatBaker.Store(far, Meshes);
                    var farRenderer = copy.AddComponent<MeshRenderer>();
                    farRenderer.sharedMaterials = coat;
                    farRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var group = root.AddComponent<LODGroup>();
                    group.SetLODs(new[] { new LOD(0.5f, new Renderer[] { renderer }), new LOD(0f, new Renderer[] { farRenderer }) });
                    group.RecalculateBounds();
                    var lods = group.GetLODs();
                    lods[0].screenRelativeTransitionHeight = FarLook.At(group.size, 45f);
                    group.SetLODs(lods);
                    group.fadeMode = LODFadeMode.CrossFade;
                    group.animateCrossFading = true;
                }
                var lamp = new GameObject("Lamp").AddComponent<Light>();
                lamp.transform.SetParent(root.transform, false);
                lamp.transform.SetLocalPositionAndRotation(lampAt, Quaternion.Euler(down, 0f, 0f));
                lamp.type = LightType.Spot;
                lamp.color = colour;
                lamp.intensity = intensity;
                lamp.range = range;
                lamp.spotAngle = angle;
                lamp.innerSpotAngle = angle * 0.55f;
                lamp.shadows = LightShadows.None;
                lamp.enabled = false; // TrackFloodlight's, once it is dark
                root.AddComponent<TrackFloodlight>().Set(lamp, intensity, range, seenTo);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
