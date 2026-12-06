#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    /// <summary>The labyrinth's modular kits (docs/MazeKitSpec.md): with a look's kit in, its maze is laid from the kit, exits and beacons in all eight regions,
    /// and a smashed wall leaves debris in all eight. A look without its kit is skipped (it keeps the old models).
    /// With MAZEKIT_CAPTURE=1 a still from the game camera goes to ArtSource/Renders/mazekit_&lt;theme&gt;_ingame.png.</summary>
    public class LabyrinthKitTests
    {
        GameManager gm;
        NetworkPlayer player;

        [UnitySetUp]
        public IEnumerator HostInPlayground()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.HostLocal();
            yield return WaitUntil(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "player spawn");
            gm = GameManager.Instance;
            player = NetworkPlayer.Local;
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                yield return WaitUntil(() => !NetworkManager.Singleton.IsListening, 5f, "shutdown");
            }
            SessionManager.LastError = null;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float timeout, string what)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Timed out waiting for {what}");
                yield return null;
            }
        }

        [UnityTest] public IEnumerator Garden_LaidFromKit() => LaidFromKit(0, "GDN", "garden");
        [UnityTest] public IEnumerator Corn_LaidFromKit() => LaidFromKit(1, "CRN", "corn");
        [UnityTest] public IEnumerator Temple_LaidFromKit() => LaidFromKit(2, "TPL", "temple");
        [UnityTest] public IEnumerator Library_LaidFromKit() => LaidFromKit(3, "LIB", "library");

        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        IEnumerator LaidFromKit(int arena, string code, string name)
        {
            if (!PartyArt.Instance || !PartyArt.Instance.Get($"MZ_{code}_WallA") || !PartyArt.Instance.Get($"MZ_{code}_NodeEnd"))
            {
                Assert.Ignore($"no {code} kit yet");
                yield break;
            }
            var mode = (LabyrinthMode)gm.Modes.First(m => m is LabyrinthMode);
            typeof(LabyrinthMode).GetField("onlyArena", Private).SetValue(mode, arena);
            int index = gm.Modes.ToList().IndexOf(mode);
            gm.SelectMode(index);
            player.ToggleReady();
            yield return WaitUntil(() => player.IsReady, 2f, "ready");
            gm.RequestStartMatch();
            yield return WaitUntil(() => gm.State == GameState.Playing, 20f, "playing");
            yield return new WaitForSeconds(0.5f);

            Assert.IsTrue((bool)typeof(LabyrinthMode).GetField("kitOn", Private).GetValue(mode), "the walls came from the kit");
            var walls = GameObject.Find("LabyrinthWalls");
            var arenaRoot = GameObject.Find("LabyrinthArena");
            Assert.IsTrue(walls && arenaRoot, "maze built");
            Dictionary<string, int> Count(GameObject root) => root.GetComponentsInChildren<Transform>()
                .Where(t => t.name.StartsWith($"MZ_{code}_")).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.Count());
            var pieces = Count(walls);
            var floor = Count(arenaRoot);
            Debug.Log($"[MazeKitTest] {code} walls: " + string.Join(", ", pieces.OrderBy(p => p.Key).Select(p => $"{p.Key.Substring(7)}={p.Value}")));
            Debug.Log($"[MazeKitTest] {code} floor/rim: " + string.Join(", ", floor.OrderBy(p => p.Key).Select(p => $"{p.Key.Substring(7)}={p.Value}")));
            int Of(Dictionary<string, int> d, string piece) => d.GetValueOrDefault($"MZ_{code}_{piece}");
            Assert.Greater(Of(pieces, "WallA"), 100, "wall segments");
            Assert.Greater(Of(pieces, "NodeEnd") + Of(pieces, "NodeStraight") + Of(pieces, "NodeCorner") + Of(pieces, "NodeTee") + Of(pieces, "NodeCross"), 100, "node pieces");
            if (PartyArt.Instance.Get($"MZ_{code}_ExitFloor")) Assert.AreEqual(8, Of(pieces, "ExitFloor"), "an exit floor per region");
            if (PartyArt.Instance.Get($"MZ_{code}_ExitBeacon")) Assert.AreEqual(16, Of(pieces, "ExitBeacon"), "two beacons per exit");
            if (PartyArt.Instance.Get($"MZ_{code}_FloorA")) Assert.AreEqual(361, Of(floor, "FloorA") + Of(floor, "FloorB"), "19 x 19 floor tiles");
            foreach (var r in walls.GetComponentsInChildren<Renderer>())
                Assert.IsFalse(r.name == "Wall" || r.name == "Block", "kit walls show no plain boxes");

            if (Environment.GetEnvironmentVariable("MAZEKIT_CAPTURE") == "1") Capture(name);

            // a smash: the wall goes in all eight regions, debris in its place, its end nodes picked again
            var wallPieces = (Dictionary<int, List<GameObject>>)typeof(LabyrinthMode).GetField("wallPieces", Private).GetValue(mode);
            var kitEdges = (System.Collections.IDictionary)typeof(LabyrinthMode).GetField("kitInnerEdges", Private).GetValue(mode);
            int wall = wallPieces.Keys.First(k => kitEdges.Contains(k) && wallPieces[k].Count == 8);
            int nodesBefore = CountNodes(walls, code);
            typeof(LabyrinthMode).GetMethod("ApplyBreak", Private).Invoke(mode, new object[] { wall });
            yield return null;
            int broken = Count(walls).GetValueOrDefault($"MZ_{code}_WallBroken");
            Debug.Log($"[MazeKitTest] {code} smashed wall {wall}: WallBroken={broken}, nodes {nodesBefore} -> {CountNodes(walls, code)}");
            Assert.AreEqual(8, broken, "debris in all eight regions");
            Assert.IsFalse(wallPieces.ContainsKey(wall), "the wall's pieces are gone");
        }

        static int CountNodes(GameObject root, string code) =>
            root.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith($"MZ_{code}_Node"));

        static void Capture(string name)
        {
            var cam = Camera.main;
            if (!cam) return;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var previous = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rt;
            var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = previous;
            string path = System.IO.Path.GetFullPath($"ArtSource/Renders/mazekit_{name}_ingame.png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
            UnityEngine.Object.Destroy(image);
            rt.Release();
            Debug.Log($"[MazeKitTest] capture {path}");
        }
    }
}
#endif
