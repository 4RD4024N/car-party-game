#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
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
    /// <summary>Only the map in play is in memory: a mode's models come with its map and leave with it.</summary>
    public class MapMemoryTests
    {
        [UnitySetUp]
        public IEnumerator HostInPlayground()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.HostLocal();
            yield return WaitUntil(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "player spawn");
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

        [UnityTest]
        public IEnumerator ModelsComeWithTheMapAndLeaveWithIt()
        {
            var gm = GameManager.Instance;
            var player = NetworkPlayer.Local;
            Assert.IsEmpty(PartyArt.Instance.LoadedModels, "no party model is read for the room");

            int index = gm.Modes.ToList().FindIndex(m => m is SpleefMode);
            Assert.GreaterOrEqual(index, 0, "the spleef is in the Playground");
            gm.SelectMode(index);
            player.ToggleReady();
            yield return WaitUntil(() => player.IsReady, 2f, "ready");
            gm.RequestStartMatch();
            yield return WaitUntil(() => gm.State == GameState.Playing, 30f, "playing");

            string[] meshes = PartyArt.Instance.LoadedModels
                .SelectMany(m => m.GetComponentsInChildren<MeshFilter>(true))
                .Where(f => f.sharedMesh)
                .Select(f => f.sharedMesh.name)
                .Distinct().ToArray();
            int total = System.IO.Directory.GetFiles("Assets/_Game/Art/Resources/Party", "*.fbx").Length;
            int read = PartyArt.Instance.LoadedModels.Count();
            Debug.Log($"[MapMemory] {read} of {total} party models read for the spleef's map, {meshes.Length} meshes");
            Assert.Greater(read, 0, "the arena read its models");
            Assert.Less(read, total / 2, "only its own");

            gm.RequestEndMatch();
            yield return WaitUntil(() => gm.State == GameState.Lobby && !gm.LobbyLoading && player.IsInWorld, 30f, "the room");
            yield return null;

            Assert.IsEmpty(PartyArt.Instance.LoadedModels, "the models were let go with the map");
            var left = Resources.FindObjectsOfTypeAll<Mesh>().Select(m => m.name).Intersect(meshes).ToArray();
            Debug.Log($"[MapMemory] meshes of the spleef's map still in memory in the room: {left.Length}");
            Assert.IsEmpty(left, "the map's meshes left the memory");
        }

        [UnityTest]
        public IEnumerator EveryWeaponModelIsFoundByName()
        {
            yield return null;
            foreach (string file in CombatRaceNet.IconModels.Concat(CombatRaceNet.MountModels)
                         .Concat(new[] { "Icon_Mystery", "PickupBox", "Rocket", "HomingRocket", "Mine", "OilSlick", "ShieldBubble", "ShockRing" }))
                Assert.IsTrue(PartyArt.Instance.GetWeapon(file), file);
        }
    }
}
#endif
