using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Pictures of the maps with their surfaces on (ArtSource/Renders/maps_&lt;scene&gt;_far/near.png): a look over each
    /// map and one close to its ground, to check the surface textures without playing. Menu or command line:
    /// <c>-executeMethod CarParty.EditorTools.SurfacePreview.RenderFromCommandLine</c>.
    /// </summary>
    public static class SurfacePreview
    {
        static readonly string[] Scenes =
        {
            "Assets/_Game/Scenes/Maps/Map_City.unity", "Assets/_Game/Scenes/Maps/Map_Race_GrandPrix.unity",
            "Assets/_Game/Scenes/Maps/Map_Sumo_01_dohyo.unity", "Assets/_Game/Scenes/Maps/Map_Lobby.unity",
            "Assets/_Game/Scenes/Maps/Map_Football.unity",
        };

        public static void RenderFromCommandLine()
        {
            // The surface shader's own errors first (a shader that fails falls back and the maps look flat).
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Game/Shaders/SurfaceTriplanar.shader");
            if (shader)
            {
                Debug.Log($"[CarParty] Surface shader supported: {shader.isSupported}, passes {shader.passCount}, has errors: {ShaderUtil.ShaderHasError(shader)}");
                var probe = new Material(shader);
                for (int pass = 0; pass < probe.passCount; pass++) ShaderUtil.CompilePass(probe, pass, true);
                Object.DestroyImmediate(probe);
            }
            if (shader)
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    Debug.Log($"[CarParty] Surface shader {message.severity}: {message.message} (line {message.line}, {message.platform})");
            Render();
        }

        /// <summary>The surface textures built again (they build by themselves when their sources change), then every map rendered.</summary>
        [MenuItem("Car Party/Surfaces: Rebuild and Render Previews", priority = 22)]
        public static void RebuildAndRender()
        {
            SurfaceSetup.Build();
            Render();
        }

        public static void Render()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Renders"));
            Directory.CreateDirectory(folder);
            foreach (string path in Scenes.Where(File.Exists))
            {
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled).ToList();
                if (renderers.Count == 0) continue;
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                if (!Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Any(l => l.type == LightType.Directional))
                {
                    var sun = new GameObject("PreviewSun").AddComponent<Light>();
                    sun.type = LightType.Directional;
                    sun.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
                    sun.shadows = LightShadows.Soft;
                }
                // The ground near the middle: straight down from above it.
                Vector3 middle = bounds.center;
                // The lowest thing hit, not a roof on the way.
                var hits = Physics.RaycastAll(new Vector3(middle.x, bounds.max.y + 5f, middle.z), Vector3.down, bounds.size.y + 50f);
                Vector3 ground = hits.Length > 0 ? hits.OrderBy(h => h.point.y).First().point : new Vector3(middle.x, bounds.min.y, middle.z);
                string name = Path.GetFileNameWithoutExtension(path);
                Shoot(Path.Combine(folder, $"maps_{name}_far.png"), ground + new Vector3(-18f, 16f, -18f), ground);
                Shoot(Path.Combine(folder, $"maps_{name}_near.png"), ground + new Vector3(-4f, 2.2f, -4f), ground + new Vector3(2f, 0f, 2f));
                Shoot(Path.Combine(folder, $"maps_{name}_down.png"), ground + new Vector3(0f, 2.5f, -1.5f), ground + new Vector3(0f, 0f, 0.5f));
            }
            Debug.Log($"[CarParty] Map previews in {folder}");
        }

        static void Shoot(string file, Vector3 from, Vector3 at)
        {
            var go = new GameObject("PreviewCamera");
            var camera = go.AddComponent<Camera>();
            camera.transform.position = from;
            camera.transform.LookAt(at);
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 3000f;
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            File.WriteAllBytes(file, image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(go);
        }
    }
}
