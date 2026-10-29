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
using Object=UnityEngine.Object;

namespace CarParty.Tests
{
    public class ParkingMallIntegrationTests
    {
        static IEnumerator Until(Func<bool> predicate,float seconds,string description)
        {
            float end=Time.realtimeSinceStartup+seconds;
            while(!predicate()){if(Time.realtimeSinceStartup>end)Assert.Fail("Timed out: "+description);yield return null;}
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                yield return Until(()=>!NetworkManager.Singleton || !NetworkManager.Singleton.IsListening,10,"host shutdown");
            }
            SessionManager.LastError=null;
        }
        [UnityTest] public IEnumerator EightPlayers_LoadMall_BindLamps_AndUnload()
        {
            yield return SceneManager.LoadSceneAsync("Playground");yield return null;
            var mode=GameManager.Instance.Modes.OfType<ParkingMode>().Single();
            Assert.AreEqual("Map_Parking",mode.MapScene);
            SessionManager.Instance.HostLocal();
            yield return Until(()=>NetworkPlayer.Local && GameManager.Instance.IsSpawned,10,"host spawn");
            for(int i=NetworkPlayer.All.Count;i<8;i++)SessionManager.Instance.AddBot();
            yield return Until(()=>NetworkPlayer.All.Count==8,10,"eight players");
            var gm=GameManager.Instance;gm.SelectMode(gm.Modes.ToList().IndexOf(mode));
            NetworkPlayer.Local.ToggleReady();yield return Until(()=>NetworkPlayer.Local.IsReady,3,"ready");
            gm.RequestStartMatch();yield return Until(()=>gm.State==GameState.Playing,35,"parking map and round");
            yield return new WaitForSeconds(.75f);
            var hall=Object.FindFirstObjectByType<ParkingHallView>();Assert.IsNotNull(hall);
            Assert.AreEqual("Map_Parking",hall.gameObject.scene.name);Assert.IsTrue(MapLinks.IsReady("Map_Parking"));
            Assert.AreEqual(144,hall.Bays.Length);Assert.AreEqual(8,hall.Starts.Length);
            Assert.IsNotNull(LightmapSettings.lightProbes, "Additive parking load must expose baked car lighting.");
            Assert.Greater(LightmapSettings.lightProbes.count, 0, "Cars need baked light samples after loading the map.");
            var reflections = hall.GetComponentsInChildren<ReflectionProbe>();
            Assert.IsTrue(reflections.All(p => p.texture != null), "Parking reflection captures must be available.");
            foreach (var bay in hall.Bays)
                Assert.IsTrue(reflections.Any(p => p.bounds.Contains(hall.transform.TransformPoint(bay.position) + Vector3.up)),
                    "Every parking bay must remain inside a local reflection volume.");
            Assert.AreEqual(144,PartyModeNet.Instance.CellCount);
            Assert.IsFalse(mode.MapShown,"The procedural fallback must not build over the authored mall.");
            Assert.Greater(Enumerable.Range(0,144).Count(i=>PartyModeNet.Instance.Cell(i)==1),0);
            foreach(var p in NetworkPlayer.All)
                Assert.That(p.transform.position.y,Is.InRange(hall.transform.position.y-.1f,hall.transform.position.y+2.5f),"Car must remain on the parking floor");
            var block=new MaterialPropertyBlock();
            for(int i=0;i<144;i++)
            {
                Assert.IsNotEmpty(hall.Bays[i].indicators);
                hall.Bays[i].indicators[0].GetPropertyBlock(block);
                if(PartyModeNet.Instance.Cell(i)==1)Assert.Greater(block.GetColor("_EmissionColor").g,1);
            }
            hall.ShowState(0,2);hall.Bays[0].indicators[0].GetPropertyBlock(block);
            Assert.Greater(block.GetColor("_EmissionColor").r,1,"Taken bay lamp must be red.");
            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(hall.transform.position+new Vector3(65,1,-11),Vector3.right,5),"Closed ramp blocks cars.");
            SessionManager.Instance.LeaveRoom();
            yield return Until(()=>!NetworkManager.Singleton || !NetworkManager.Singleton.IsListening,10,"leave room");
            yield return Until(()=>!SceneManager.GetSceneByName("Map_Parking").isLoaded,15,"parking unload");
            Assert.IsFalse(MapLinks.IsReady("Map_Parking"));
        }
    }
}
#endif
