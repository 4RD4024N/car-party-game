using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Stills of the maps' water, falls, fires and lit things as the game lights them, into ArtSource/Renders/shaders.</summary>
    /// <c>-batchmode -executeMethod CarParty.EditorTools.ShaderShots.Capture -shotTag after [-shotMaps Golf,Pirate] [-shotOnly falls]</c> (needs a graphics device)
    public static class ShaderShots
    {
        const int Width = 1600, Height = 900;

        enum Frame { World, Inward }

        // where the camera stands and looks, from a target: a marker (MK_...), a renderer's middle (r:name part), or the map's root ("");
        // World: offsets along the scene's axes; Inward: z toward the map's middle, x to its right, so a thing at the rim is seen from the field
        readonly struct Shot
        {
            public readonly string name, target;
            public readonly Vector3 from, look;
            public readonly Frame frame;
            public readonly float fov;

            public Shot(string name, string target, Vector3 from, Vector3 look, Frame frame = Frame.World, float fov = 55f)
            {
                this.name = name;
                this.target = target;
                this.from = from;
                this.look = look;
                this.frame = frame;
                this.fov = fov;
            }
        }

        static readonly Dictionary<string, Shot[]> Maps = new()
        {
            ["Map_Paint_Factory"] = new[]
            {
                new Shot("overview", "", new Vector3(46f, 16f, -46f), new Vector3(0f, 4f, 0f), fov: 70f),
                new Shot("pool", "", new Vector3(-36f, 5f, -40f), new Vector3(-54.78f, 1f, -54.78f)),
                new Shot("tub", "", new Vector3(-8f, 4f, -10f), new Vector3(-19.5f, 1.5f, -19.5f)),
                new Shot("pours", "r:_gloss_pours", new Vector3(6f, 0f, 22f), Vector3.zero, Frame.Inward),
                new Shot("streams", "r:_gloss_streams", new Vector3(6f, 0f, 22f), Vector3.zero, Frame.Inward),
                new Shot("rays", "MK_DUST_1", new Vector3(8f, -6f, 26f), new Vector3(0f, 0f, 0f), Frame.Inward),
                new Shot("low", "", new Vector3(30f, 2f, -8f), new Vector3(0f, 5f, 6f), fov: 65f),
            },
            ["Map_Paint_IceLake"] = new[]
            {
                new Shot("overview", "", new Vector3(0f, 60f, -95f), Vector3.zero),
                new Shot("ice_low", "", new Vector3(16f, 1.8f, -30f), new Vector3(4f, 0f, 0f)),
                new Shot("ice_mid", "", new Vector3(-20f, 7f, -34f), new Vector3(0f, 0f, 4f)),
                new Shot("fire", "MK_FIRE", new Vector3(4f, 2f, -7.5f), new Vector3(0f, 0.6f, 0f)),
                new Shot("fall", "r:_gloss_fall", new Vector3(5f, -2f, 30f), Vector3.zero, Frame.Inward),
                new Shot("village", "r:_glow_village", new Vector3(6f, 2f, 34f), Vector3.zero, Frame.Inward),
                new Shot("smoke", "MK_SMOKE_cabin_1", new Vector3(6f, -2f, 22f), new Vector3(0f, 2f, 0f), Frame.Inward),
            },
            ["Map_Paint_Tulip"] = new[]
            {
                new Shot("overview", "", new Vector3(-24f, 30f, 84f), new Vector3(0f, 0f, -12f), fov: 65f),
                new Shot("low", "", new Vector3(14f, 2.2f, -30f), new Vector3(-6f, 3f, 40f), fov: 65f),
                new Shot("mill", "MK_MILL_HUB", new Vector3(10f, -18f, 46f), new Vector3(0f, -6f, 0f), Frame.Inward),
                new Shot("canal", "MK_LAMP_2", new Vector3(8f, 0f, 12f), new Vector3(0f, -3f, -6f), Frame.Inward),
            },
            ["Map_Paint_Graffiti"] = new[]
            {
                new Shot("overview", "", new Vector3(40f, 34f, -70f), new Vector3(0f, 2f, 0f), fov: 65f),
                new Shot("low", "", new Vector3(30f, 2.2f, -34f), new Vector3(0f, 4f, 10f), fov: 65f),
                new Shot("can", "MK_SPRAY", new Vector3(6f, -3f, 16f), new Vector3(0f, -2f, 0f)),
                new Shot("pool", "r:_gloss_pool", new Vector3(6f, 5f, 18f), Vector3.zero, Frame.Inward),
            },
        };

        /// <summary>Builds and checks the maps (all, or -shotMaps), then takes their stills: one editor start for a round of changes</summary>
        public static void RebuildAndCapture()
        {
            var wanted = (Argument("-shotMaps") ?? "").Split(',').Where(s => s.Length > 0).ToArray();
            bool Wanted(string map) => wanted.Length == 0 || wanted.Any(w => map.Equals(w, System.StringComparison.OrdinalIgnoreCase));
            if (Wanted("Factory")) PrototypeBuilder.BuildAndCheckPaintFactory();
            if (Wanted("IceLake")) PrototypeBuilder.BuildAndCheckPaintIceLake();
            if (Wanted("Tulip")) PrototypeBuilder.BuildAndCheckPaintTulip();
            if (Wanted("Graffiti")) PrototypeBuilder.BuildAndCheckPaintGraffiti();
            AssetDatabase.SaveAssets();
            Capture();
        }

        public static void Capture()
        {
            string tag = Argument("-shotTag") ?? "shot";
            string only = Argument("-shotOnly");
            var wanted = (Argument("-shotMaps") ?? "").Split(',').Where(s => s.Length > 0).ToArray();
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Renders", "shaders"));
            Directory.CreateDirectory(folder);
            CheckShaders();
            foreach (var (sceneName, shots) in Maps.Select(m => (m.Key, m.Value)))
            {
                if (wanted.Length > 0 && !wanted.Any(w => sceneName.EndsWith("_" + w, System.StringComparison.OrdinalIgnoreCase))) continue;
                string path = $"Assets/_Game/Scenes/Maps/{sceneName}.unity";
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[ShaderShots] no scene {path}");
                    continue;
                }
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var air = Object.FindObjectsByType<DriftAtmosphere>().FirstOrDefault();
                var root = air ? air.transform : null;
                if (!root)
                {
                    Debug.LogWarning($"[ShaderShots] {sceneName}: no atmosphere, skipped");
                    continue;
                }
                MapStill.Set(air, sceneName);
                foreach (var ps in Object.FindObjectsByType<ParticleSystem>())
                    if (!ps.transform.parent || !ps.transform.parent.GetComponentInParent<ParticleSystem>()) ps.Simulate(9f, true, true, true);

                var all = root.GetComponentsInChildren<Transform>(true);
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.sharedMaterial || !r.sharedMaterial.shader.name.StartsWith("CarParty/Map Water")) continue;
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    Debug.Log($"[ShaderShots] {sceneName} water {r.name}: {mesh.vertexCount} vertices, uv2 {mesh.uv2.Length}, colours {mesh.colors32.Length}, " +
                              $"flow keyword {r.sharedMaterial.IsKeywordEnabled("_FLOW")}, queue {r.sharedMaterial.renderQueue}");
                }
                foreach (var shot in shots)
                {
                    if (only != null && !shot.name.Contains(only)) continue;
                    Vector3 target = root.position;
                    if (shot.target.StartsWith("r:"))
                    {
                        var r = root.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x => x.name.Contains(shot.target.Substring(2)));
                        if (!r)
                        {
                            Debug.LogWarning($"[ShaderShots] {sceneName}/{shot.name}: no renderer {shot.target}");
                            continue;
                        }
                        target = r.bounds.center;
                    }
                    else if (shot.target.Length > 0)
                    {
                        var mark = all.FirstOrDefault(t => t.name == shot.target);
                        if (!mark)
                        {
                            Debug.LogWarning($"[ShaderShots] {sceneName}/{shot.name}: no marker {shot.target}");
                            continue;
                        }
                        target = mark.position;
                    }
                    Vector3 inward = Vector3.ProjectOnPlane(root.position - target, Vector3.up);
                    inward = inward.sqrMagnitude > 1f ? inward.normalized : Vector3.back;
                    var basis = shot.frame == Frame.Inward ? Quaternion.LookRotation(inward) : Quaternion.identity;
                    string file = Path.Combine(folder, $"{tag}_{sceneName.Substring(4)}_{shot.name}.png");
                    MapStill.Shoot(file, target + basis * shot.from, target + basis * shot.look, shot.fov, Width, Height);
                }
                Debug.Log($"[ShaderShots] {sceneName} done ({tag})");
            }
            Debug.Log($"[ShaderShots] stills in {folder}");
        }

        // a shader that fails to compile falls back without a word in a still: say so first
        static void CheckShaders()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/_Game/Shaders" }))
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                if (!shader || !shader.name.StartsWith("CarParty/Map ")) continue;
                var probe = new Material(shader);
                for (int pass = 0; pass < probe.passCount; pass++) ShaderUtil.CompilePass(probe, pass, true);
                Object.DestroyImmediate(probe);
                var messages = ShaderUtil.GetShaderMessages(shader);
                Debug.Log($"[ShaderShots] {shader.name}: supported {shader.isSupported}, {shader.passCount} passes, errors {ShaderUtil.ShaderHasError(shader)}, {messages.Length} messages");
                foreach (var message in messages) Debug.Log($"[ShaderShots] {shader.name} {message.severity}: {message.message} (line {message.line}, {message.file})");
            }
        }

        static string Argument(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
