using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>The football maps' place in the build and the mode; the pitches themselves are built by PitchGen</summary>
    public static partial class PrototypeBuilder
    {
        // water ripple and foam (also of other maps' water) and the lava Sumo's volcano copies
        const string FootballTexFolder = Root + "/Art/Arenas/FootballTex";
        // FootballMode's goal line, half mouth and mouth height
        const float FootballGoalLine = 41f, FootballGoalHalfWidth = 7f, FootballGoalHeight = 6f;
        // heavy enough that a tap nudges it and a hard hit goes about 1.3 times the car's speed (FootballBallPlaytest)
        const float FootballBallMass = 150f, FootballBallDrag = 0.25f, FootballBallAngularDrag = 0.5f;

        static string FootballMapPath(string scene) => $"{MapsFolder}/{scene}.unity";

        static string[] BuiltFootballScenes => FootballKitScenes.Where(s => File.Exists(FootballMapPath(s))).ToArray();

        /// <summary>Upkeep: lists the built pitches in the build and the mode</summary>
        public static void UpdateFootballMaps()
        {
            if (FootballMapsRegistered()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                RegisterFootballMaps();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        static bool FootballMapsRegistered()
        {
            var builds = EditorBuildSettings.scenes;
            var scenes = BuiltFootballScenes;
            if (scenes.Any(s => builds.All(b => b.path != FootballMapPath(s) || !b.enabled))) return false;
            return !File.Exists(PlaygroundScenePath) || (PlaygroundFootballScenes().SequenceEqual(scenes) && PlaygroundFootballGoalsMatch());
        }

        static List<string> PlaygroundFootballScenes()
        {
            var lines = File.ReadAllLines(PlaygroundScenePath);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim() != "mapScenes:") continue;
                var list = new List<string>();
                for (int j = i + 1; j < lines.Length && lines[j].TrimStart().StartsWith("- "); j++) list.Add(lines[j].Trim().Substring(2).Trim());
                if (list.Any(s => s.StartsWith("Map_Pitch_"))) return list;
            }
            return new List<string>();
        }

        // goal line as the Playground file has it
        static bool PlaygroundFootballGoalsMatch()
        {
            var match = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(PlaygroundScenePath), @"\n  goalLine: ([0-9.]+)");
            return match.Success && float.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float line)
                                 && Mathf.Abs(line - FootballGoalLine) < 0.01f;
        }

        static void RegisterFootballMaps()
        {
            var scenes = BuiltFootballScenes;
            var builds = EditorBuildSettings.scenes.ToList();
            foreach (string scene in scenes)
            {
                var entry = builds.FirstOrDefault(b => b.path == FootballMapPath(scene));
                if (entry == null) builds.Add(new EditorBuildSettingsScene(FootballMapPath(scene), true));
                else entry.enabled = true;
            }
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || (PlaygroundFootballScenes().SequenceEqual(scenes) && PlaygroundFootballGoalsMatch())) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            SetMapScenes(playground, typeof(FootballMode), scenes);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<FootballMode>(true))
                {
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    so.FindProperty("goalLine").floatValue = FootballGoalLine;
                    so.FindProperty("goalHalfWidth").floatValue = FootballGoalHalfWidth;
                    so.FindProperty("goalHeight").floatValue = FootballGoalHeight;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log("[CarParty] Football plays on: " + string.Join(", ", scenes) + ".");
        }

        static Rigidbody CreateFootballBall(Vector3 position)
        {
            var ballMaterial = CreateMaterial("Ball", new Color(1f, 0.95f, 0.85f), 0.5f);
            var ballObject = Solid(PrimitiveType.Sphere, "Ball", null, position, Vector3.zero, Vector3.one * 3f, ballMaterial);
            ballObject.GetComponent<SphereCollider>().sharedMaterial = GetBallPhysicsMaterial();
            AddBody(ballObject, FootballBallMass);
            var ball = ballObject.GetComponent<Rigidbody>();
            ball.linearDamping = FootballBallDrag;
            ball.angularDamping = FootballBallAngularDrag;
            ball.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            MakeNetworked(ballObject);
            DressBall(ballObject);
            return ball;
        }

        // world floor: trigger far under the pitch
        static void FootballKillVolume(Transform root, Vector3 centre)
        {
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root, false);
            kill.transform.position = centre + Vector3.down * 45f;
            kill.layer = 2; // Ignore Raycast
            var box = kill.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(700f, 10f, 700f);
        }

        static Texture2D FootballTex(string name, bool normal = false, bool linear = false, bool clamp = false, bool cutout = false, int max = 2048)
        {
            string path = $"{FootballTexFolder}/{name}.png";
            if (!File.Exists(path)) path = $"{FootballTexFolder}/{name}.jpg";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer)
            {
                Debug.LogWarning($"[CarParty] Football texture {name} is missing: run ArtSource/Arenas/_build/football_textures.py.");
                return null;
            }
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            var wrap = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (importer.textureType != type || (!normal && importer.sRGBTexture == linear) || importer.wrapMode != wrap || importer.maxTextureSize != max
                || importer.mipMapsPreserveCoverage != cutout || importer.anisoLevel != 8)
            {
                importer.textureType = type;
                if (!normal) importer.sRGBTexture = !linear;
                importer.wrapMode = wrap;
                importer.maxTextureSize = max;
                importer.mipMapsPreserveCoverage = cutout;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
