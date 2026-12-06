using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The bomb's modelled arenas: scenes put together by hand in the editor from the project's prefabs and models (Map_Bomb_Fisekhane: <b>Fişekhane</b>,
    /// a fireworks works on a hilltop at golden hour, its yard's floor centre at <see cref="BombMode.FisekhaneCenter"/>). Nothing here builds them:
    /// <see cref="RegisterBombFisekhane"/> names the ones that exist BombMode's map scenes and puts them in the build, <see cref="CheckBombFisekhane"/>
    /// checks one against BombMode's contract (the scene's <see cref="MapLinks"/> give BombMode the bots' road points, MK_NAV_).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        public const string BombFisekhaneScene = "Map_Bomb_Fisekhane";

        /// <summary>BombMode's modelled arenas, in arena order (4, 5, ...): each one's scene goes in mapScenes once its file exists. Add new ones at the end.</summary>
        static readonly string[] BombModelledScenes = { BombFisekhaneScene };

        static string BombFisekhanePath => $"{MapsFolder}/{BombFisekhaneScene}.unity";

        [MenuItem("Car Party/Maps/Bomb/Check Fişekhane")]
        public static void CheckBombFisekhaneMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                bool ok = CheckBombFisekhane();
                Debug.Log($"[CarParty] Bomb Fişekhane check: {(ok ? "PASS" : "FAIL")}");
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        static string[] BombModeMapScenesInFile(string playgroundText)
        {
            var match = System.Text.RegularExpressions.Regex.Match(playgroundText.Replace("\r\n", "\n"),
                @"m_EditorClassIdentifier: CarParty\.Runtime::CarParty\.Modes\.BombMode\n(?:  (?!mapScenes:).*\n)*?  mapScenes:(?: \[\])?\n((?:  - .*\n)*)");
            if (!match.Success) return null;
            return match.Groups[1].Value.Split('\n').Where(l => l.StartsWith("  - ")).Select(l => l.Substring(4).Trim()).ToArray();
        }

        /// <summary>Names the modelled scenes that exist BombMode's map scenes (arenas 4+) and puts them in the build; no-op when both hold, so the upkeep calls it each time</summary>
        public static void RegisterBombFisekhane()
        {
            if (!File.Exists(PlaygroundScenePath)) return;
            var wanted = BombModelledScenes.Where(n => File.Exists($"{MapsFolder}/{n}.unity")).ToArray();
            if (wanted.Length == 0) return;
            var builds = EditorBuildSettings.scenes.ToList();
            bool buildsChanged = false;
            foreach (var name in wanted)
            {
                string path = $"{MapsFolder}/{name}.unity";
                if (builds.Any(b => b.path == path && b.enabled)) continue;
                var entry = builds.FirstOrDefault(b => b.path == path);
                if (entry == null) builds.Add(new EditorBuildSettingsScene(path, true));
                else entry.enabled = true;
                buildsChanged = true;
                Debug.Log($"[CarParty] {name} added to the build's scenes.");
            }
            if (buildsChanged) EditorBuildSettings.scenes = builds.ToArray();

            var listed = BombModeMapScenesInFile(File.ReadAllText(PlaygroundScenePath));
            if (listed != null && listed.SequenceEqual(wanted)) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
                var modes = playground.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BombMode>(true)).ToList();
                bool held = modes.Count > 0 && modes.All(mode =>
                {
                    var list = new SerializedObject(mode).FindProperty("mapScenes");
                    return list.arraySize == wanted.Length && Enumerable.Range(0, wanted.Length).All(i => list.GetArrayElementAtIndex(i).stringValue == wanted[i]);
                });
                if (modes.Count == 0 || held) return;
                SetMapScenes(playground, typeof(BombMode), wanted);
                EditorSceneManager.MarkSceneDirty(playground);
                EditorSceneManager.SaveScene(playground);
                Debug.Log($"[CarParty] The bomb's modelled arenas: BombMode.mapScenes = [{string.Join(", ", wanted)}].");
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (!Application.isBatchMode && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>
        /// Checks the built scene against BombMode's contract: the floor's top at the centre's height, no way out of the yard (rays from the start ring
        /// and the bots' points meet the shell within the yard), the start ring clear, the bots' points linked and on something solid.
        /// </summary>
        public static bool CheckBombFisekhane()
        {
            bool ok = true;
            void Fail(string what)
            {
                ok = false;
                Debug.LogError("[BombFisekhane] FAIL " + what);
            }
            Vector3 origin = BombMode.FisekhaneCenter;
            var scene = EditorSceneManager.OpenScene(BombFisekhanePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            Physics.SyncTransforms();

            float Top(Vector3 at)
            {
                float top = float.NegativeInfinity;
                foreach (var hit in Physics.RaycastAll(at + Vector3.up * 24f, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.point.y - origin.y < 20f) top = Mathf.Max(top, hit.point.y - origin.y);
                return top;
            }
            float middle = Top(origin + new Vector3(0f, 0f, -27f));
            if (Mathf.Abs(middle) > 0.02f) Fail($"the floor on the ring is {middle:F3} m off the centre's height");

            // the yard is closed: from the start ring, rays all round meet something within 76 m of the middle, at three heights
            int gaps = 0, casts = 0;
            float farthest = 0f;
            for (int k = 0; k < 72; k++)
            {
                var from = origin + Quaternion.Euler(0f, k * 5f, 0f) * Vector3.forward * 26f;
                for (int d = 0; d < 24; d++)
                foreach (float height in new[] { 0.6f, 3.5f, 10f })
                {
                    var direction = Quaternion.Euler(0f, d * 15f + 3f, 0f) * Vector3.forward;
                    casts++;
                    if (!Physics.Raycast(from + Vector3.up * height, direction, out var hit, 260f, ~0, QueryTriggerInteraction.Ignore)) { gaps++; continue; }
                    var at = hit.point - origin;
                    float reach = new Vector2(at.x, at.z).magnitude;
                    farthest = Mathf.Max(farthest, reach);
                    if (Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.z)) > 76f) gaps++;
                }
            }
            Debug.Log($"[BombFisekhane] Wall check: {casts} rays from the start ring, farthest hit {farthest:F1} m from the middle, gaps {gaps}");
            if (gaps > 0) Fail("the yard leaks");

            // the start ring (BombMode.GetSpawnPose: 26 m) is clear for a car all round
            int tight = 0;
            for (int a = 0; a < 360; a += 5)
            {
                var at = origin + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 26f + Vector3.up * 1.1f;
                if (Physics.CheckBox(at, new Vector3(1.6f, 0.6f, 2.8f), Quaternion.Euler(0f, a + 90f, 0f), ~0, QueryTriggerInteraction.Ignore)) tight++;
            }
            if (tight > 0) Fail($"{tight} bearings of the start ring are blocked");

            // the bots' points: on something solid, a car's room round them, linked
            var links = roots.SelectMany(r => r.GetComponentsInChildren<MapLinks>(true)).FirstOrDefault();
            var link = links ? links.Links.FirstOrDefault(l => l.field == "modelledNav") : null;
            if (link == null || link.values.Length < 40) Fail($"the map links give BombMode {(link == null ? 0 : link.values.Length)} road points");
            var points = link == null ? new List<Vector3>() : link.values.OfType<Transform>().Select(t => t.position).ToList();
            int floating = 0, buried = 0;
            foreach (var p in points)
            {
                if (!Physics.Raycast(p + Vector3.up * 0.2f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) || p.y - hit.point.y > 1.2f) floating++;
                if (Physics.CheckSphere(p + Vector3.up * 1.0f, 0.9f, ~0, QueryTriggerInteraction.Ignore)) buried++;
            }
            var graph = new BotNavGraph(points);
            Debug.Log($"[BombFisekhane] Bot roads: {graph.Count} points, {graph.LinkCount} links, {graph.IsolatedCount} isolated, {floating} not over ground, {buried} without room");
            if (graph.IsolatedCount > 0 || floating > 0 || buried > 0) Fail("the bots' road points");
            return ok;
        }
    }
}
